using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

// kettu-pulse-stdio-v1. Streams belong to the caller. One reader applies
// backpressure through the dispatcher, one writer serializes all output.
sealed class NativeStdio : IDisposable {
    internal const int MaxBytes=1024*1024;
    internal const string Version="1.5.0";
    static readonly Encoding Utf8=new UTF8Encoding(false,true);
    readonly Stream input,output;
    readonly BlockingCollection<byte[]> pending=new BlockingCollection<byte[]>(32);
    readonly Thread writer;
    readonly JavaScriptSerializer parser=new JavaScriptSerializer{MaxJsonLength=MaxBytes,RecursionLimit=32};
    internal event Action<PulseSync> Sync;
    internal event Action<ApprovalResult> Result;
    internal event Action Closed;
    int stopped;

    internal NativeStdio(Stream input,Stream output){
        this.input=input;
        this.output=output;
        writer=new Thread(WriteLoop){IsBackground=true,Name="Pulse stdout"};
        writer.Start();
    }
    internal void Start(){
        new Thread(ReadLoop){IsBackground=true,Name="Pulse stdin"}.Start();
    }
    internal static long NowMs {get{return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();}}
    internal bool Decide(string id,string token,string decision){
        if(String.IsNullOrWhiteSpace(id) || String.IsNullOrWhiteSpace(token) ||
            (decision!="allow_once" && decision!="deny"))return false;
        return Send(new {type="approval_decision",id,token,decision});
    }
    internal bool RequestClose(){return Send(new {type="close"});}
    internal bool Ping(){return Send(new {type="ping",at=NowMs});}
    bool Send(object frame){
        if(Volatile.Read(ref stopped)!=0)return false;
        try{
            byte[] bytes=Utf8.GetBytes(new JavaScriptSerializer().Serialize(frame)+"\n");
            return bytes.Length-1<=MaxBytes && pending.TryAdd(bytes);
        }catch(InvalidOperationException){return false;}
        catch(ArgumentException){return false;}
    }
    void WriteLoop(){
        try{
            foreach(byte[] bytes in pending.GetConsumingEnumerable()){
                output.Write(bytes,0,bytes.Length);
                output.Flush();
            }
        }catch(IOException){Stop();}
        catch(ObjectDisposedException){Stop();}
    }
    void Stop(){
        if(Interlocked.Exchange(ref stopped,1)!=0)return;
        pending.CompleteAdding();
        var closed=Closed;
        if(closed!=null)closed();
    }
    public void Dispose(){
        Stop();
        // Do not block the dispatcher forever if the parent stops draining stdout.
        if(Thread.CurrentThread!=writer)writer.Join(1000);
    }
    internal void ReadLoop(){
        try{
            if(!Send(new {type="ready",protocol=1,version=Version}))return;
            byte[] buffer=new byte[8192],line=new byte[MaxBytes];
            int n,length=0;
            bool skip=false;
            while(Volatile.Read(ref stopped)==0 && (n=input.Read(buffer,0,buffer.Length))>0){
                for(int i=0;i<n;i++){
                    if(buffer[i]==10){
                        if(!skip && length>0 && !Receive(line,length))return;
                        length=0;
                        skip=false;
                    }else if(length<MaxBytes)line[length++]=buffer[i];
                    else skip=true; // discard through LF without retaining the rest
                }
            }
        }catch(IOException){}
        catch(ObjectDisposedException){}
        finally{Stop();}
    }
    bool Receive(byte[] line,int length){
        PulseSync sync=null;
        ApprovalResult result=null;
        try{
            string json=Utf8.GetString(line,0,length);
            var map=parser.DeserializeObject(json) as Map;
            object type,value;
            if(map==null || !map.TryGetValue("type",out type))return true;
            switch(type as string){
                case "shutdown":return false;
                case "sync":
                    if(!map.TryGetValue("protocol",out value) || !Object.Equals(value,1))return true;
                    sync=PulseSync.Parse(parser,map);
                    break;
                case "approval_result":
                    if(!map.TryGetValue("ok",out value) || !(value is bool) ||
                        !map.TryGetValue("id",out value) || !(value is string) ||
                        !map.TryGetValue("token",out value) || !(value is string))return true;
                    result=parser.ConvertToType<ApprovalResult>(map);
                    if(String.IsNullOrWhiteSpace(result.id) || String.IsNullOrWhiteSpace(result.token))return true;
                    break;
            }
        }catch(Exception e){
            // JavaScriptSerializer type converters can wrap malformed values.
            if(e is OutOfMemoryException)throw;
            return true;
        }
        if(sync!=null && Sync!=null)Sync(sync);
        if(result!=null && Result!=null)Result(result);
        return true;
    }
}
