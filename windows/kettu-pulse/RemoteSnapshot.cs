using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using System.Text;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Web.Script.Serialization;

// KettuAI/Kettu#5329. This is a projection of the desktop's v1 snapshot,
// not a source of transcripts, approvals, session titles or turn outcomes.
sealed class RemoteSnapshot {
    public int version {get;set;}
    public long updatedAt {get;set;}
    public HostInfo[] hosts {get;set;}
    public Row[] activeSessions {get;set;}

    public sealed class Row {
        public string hostId {get;set;}
        public string sessionId {get;set;}
        public string status {get;set;}
        public string phase {get;set;}
        public string waitingKind {get;set;}
        public long? startedAt {get;set;}
        public Plan plan {get;set;}
        public string project {get;set;}
        public string model {get;set;}
        public string agentId {get;set;}
    }

    const int MaxBytes=1024*1024;
    const int MaxHosts=64,MaxRows=512;
    string content;

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,
        uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern uint GetFinalPathNameByHandle(SafeFileHandle file,StringBuilder path,uint size,uint flags);
    [DllImport("kernel32.dll")]
    static extern uint GetFileType(SafeFileHandle file);
    [StructLayout(LayoutKind.Sequential)]
    struct FileInfoData {
        public uint attributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME created,accessed,written;
        public uint volume,high,low,links,indexHigh,indexLow;
    }
    [DllImport("kernel32.dll")]
    static extern bool GetFileInformationByHandle(SafeFileHandle file,out FileInfoData info);

    internal static bool PlainPath(string path){
        for(string part=path;part!=null;part=Path.GetDirectoryName(part))
            if((File.GetAttributes(part)&FileAttributes.ReparsePoint)!=0)return false;
        return true;
    }
    static bool ValidFile(SafeFileHandle handle,string path){
        FileInfoData info;
        if(handle.IsInvalid || GetFileType(handle)!=1 || !GetFileInformationByHandle(handle,out info) ||
            info.links!=1 || (info.attributes & (uint)(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)return false;
        var actual=new StringBuilder(32768);
        uint n=GetFinalPathNameByHandle(handle,actual,(uint)actual.Capacity,0);
        return n>0 && n<actual.Capacity && String.Equals(actual.ToString(),@"\\?\"+path,StringComparison.OrdinalIgnoreCase)
            && PlainPath(path);
    }
    static bool Field(string value,int limit){
        return value==null || (value.Length<=limit && !value.Any(Char.IsControl));
    }
    static bool Identifier(string value,int limit){
        return !String.IsNullOrWhiteSpace(value) && Field(value,limit);
    }
    internal static RemoteSnapshot Read(string path,RemoteSnapshot previous){
        for(int attempt=0;;attempt++){
            try{return ReadOnce(path,previous);}
            catch(Exception e){
                if(e is OutOfMemoryException)throw;
                var win=e as System.ComponentModel.Win32Exception;
                if(win==null && !(e is IOException) && !(e is UnauthorizedAccessException))return null;
                int code=win!=null?win.NativeErrorCode:Marshal.GetHRForException(e)&0xffff;
                bool busy=code==5 || code==32 || code==33;
                // A rename gap can briefly report FILE/PATH_NOT_FOUND.
                if(!busy && code!=2 && code!=3)return null;
                if(attempt==2)return busy?previous:null;
                System.Threading.Thread.Sleep(25);
            }
        }
    }
    static RemoteSnapshot ReadOnce(string path,RemoteSnapshot previous){
        path=Path.GetFullPath(path);
        if(path.StartsWith(@"\\") || !PlainPath(path))return null;
        // OPEN_REPARSE_POINT prevents a swapped final link from being followed.
        using(var handle=CreateFile(path,0x80000000,7,IntPtr.Zero,3,0x00200000,IntPtr.Zero)){
            if(handle.IsInvalid)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            if(!ValidFile(handle,path))return null;
            using(var file=new FileStream(handle,FileAccess.Read)){
                long length=file.Length;
                if(length<=0 || length>MaxBytes)return null;
                using(var reader=new BinaryReader(file)){
                    byte[] bytes=reader.ReadBytes((int)length);
                    if(bytes.Length!=length || file.Length!=length)return null;
                    string content=new UTF8Encoding(false,true).GetString(bytes);
                    if(previous!=null && previous.content==content)return previous;
                    var json=new JavaScriptSerializer{MaxJsonLength=MaxBytes,RecursionLimit=16};
                    var data=json.Deserialize<RemoteSnapshot>(content);
                    if(data==null || data.version!=1 || data.updatedAt<=0 || data.hosts==null ||
                        data.activeSessions==null || data.hosts.Length>MaxHosts || data.activeSessions.Length>MaxRows ||
                        data.hosts.Any(h=>h==null || !Identifier(h.id,128) || !Field(h.name,256) || !Field(h.platform,64)) ||
                        data.hosts.Select(h=>h.id).Distinct().Count()!=data.hosts.Length ||
                        data.activeSessions.Any(s=>s==null || !Identifier(s.sessionId,200) || !Identifier(s.hostId,128) ||
                            !Field(s.phase,128) || !Field(s.waitingKind,64) || !Field(s.agentId,256) || !Field(s.model,120) || !Field(s.project,128) ||
                            s.startedAt<0 || (s.plan!=null && (s.plan.done<0 || s.plan.total<0 || !Field(s.plan.step,1024))) ||
                            (s.status!="waiting" && s.status!="sign_in" && s.status!="running" && s.status!="starting")))return null;
                    data.content=content;
                    return data;
                }
            }
        }
    }

    internal static bool Enabled(PulseSync frame){
        return frame!=null && frame.settings.RemoteSessions &&
            frame.hosts.Length<=MaxHosts && frame.hosts.Any(h=>h.online && !h.isSelf && !String.IsNullOrEmpty(h.id) && h.id!="local");
    }

    internal SessionRecord[] Rows(PulseSync frame){
        if(!Enabled(frame))return new SessionRecord[0];
        if(hosts.Any(h=>h.id=="local" && !h.online))return new SessionRecord[0];
        var online=new HashSet<string>(hosts.Where(h=>h.online && h.id!="local").Select(h=>h.id));
        // Only display peers previously supplied through remote.hosts.list.
        online.RemoveWhere(id=>!frame.OnlinePeer(id));
        var seen=new HashSet<string>(frame.sessions.Where(s=>s.Local || s.updatedAt>updatedAt ||
            (s.Active && s.updatedAt==updatedAt)).Select(s=>s.Key));
        var rows=new List<SessionRecord>();
        foreach(var item in activeSessions){
            if(!online.Contains(item.hostId) || !seen.Add(SessionRecord.KeyFor(item.hostId,item.sessionId)))continue;
            var row=new SessionRecord{
                id=item.sessionId,hostId=item.hostId,hostIsSelf=false,state=item.status,agent=item.agentId,model=item.model,projectName=item.project,
                waiting=item.status=="waiting" || item.status=="sign_in",waitingKind=item.waitingKind,
                turnStartedAt=item.startedAt,updatedAt=updatedAt,
                activity=new SessionActivity{kind=item.phase},
                plan=item.plan==null?null:new Plan{done=item.plan.done,total=item.plan.total}
            };
            row.agent=row.AgentKey=="unknown"?null:row.AgentKey;
            PulseSync.ResolveDevice(row,frame.hosts);
            rows.Add(row);
        }
        return rows.ToArray();
    }

    internal bool Online(string id){
        return !hosts.Any(h=>h.id=="local" && !h.online) && hosts.Any(h=>h.id==id && h.online);
    }
}

partial class Pulse {
    readonly DispatcherTimer remoteTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
    PulseSync pluginFrame;
    RemoteSnapshot snapshot;
    SessionRecord[] remoteRows=new SessionRecord[0];
    readonly List<RecentDoneRecord> remoteDone=new List<RecentDoneRecord>();
    bool readingSnapshot;
    long latestSnapshotAt,remoteGeneration;
    string snapshotPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Kettu","state","island-snapshot.json");

    void ReceiveFrame(PulseSync frame){
        pluginFrame=frame;
        if(RemoteSnapshot.Enabled(frame)){
            if(!remoteTimer.IsEnabled){
                remoteTimer.Start();
                remoteTimer.Dispatcher.BeginInvoke(new Action(()=>PollRemote(null,EventArgs.Empty)));
            }
        }
        else{
            remoteTimer.Stop();
            remoteGeneration++;
            snapshot=null;
        }
        remoteRows=snapshot==null?new SessionRecord[0]:snapshot.Rows(frame);
        PruneRemoteHistory();
        foreach(var item in remoteDone){
            var row=item.AsSession();
            PulseSync.ResolveDevice(row,frame.hosts);
            item.deviceLabel=row.deviceLabel;
        }
        ApplySync(frame.WithRemote(remoteRows,remoteDone));
    }

    bool PruneRemoteHistory(){
        if(remoteDone.Count==0)return false;
        var active=new HashSet<string>(pluginFrame.sessions.Where(s=>s.Active).Select(s=>s.Key));
        if(snapshot!=null)
            active.UnionWith(snapshot.activeSessions.Select(s=>SessionRecord.KeyFor(s.hostId,s.sessionId)));
        return remoteDone.RemoveAll(d=>!remoteTimer.IsEnabled || !pluginFrame.OnlinePeer(d.hostId) ||
            (snapshot!=null && !snapshot.Online(d.hostId)) || active.Contains(SessionRecord.KeyFor(d.hostId,d.sessionId)))>0;
    }

    // Compare actual snapshot membership, not rows hidden by a newer plugin frame.
    bool RecordDepartures(RemoteSnapshot next){
        if(remoteRows.Length==0)return false;
        var active=new HashSet<string>(next.activeSessions.Select(s=>SessionRecord.KeyFor(s.hostId,s.sessionId)));
        active.UnionWith(pluginFrame.sessions.Where(s=>s.Active).Select(s=>s.Key));
        long now=NativeStdio.NowMs;
        bool added=false;
        foreach(var row in remoteRows){
            if(active.Contains(row.Key) || !next.Online(row.hostId) || !pluginFrame.OnlinePeer(row.hostId) ||
                SessionUri(row)==null)continue;
            remoteDone.RemoveAll(d=>d.hostId==row.hostId && d.sessionId==row.id);
            remoteDone.Insert(0,new RecentDoneRecord{
                id="snapshot:"+next.updatedAt+":"+row.Key,hostId=row.hostId,hostIsSelf=false,sessionId=row.id,
                agent=row.agent,deviceLabel=row.deviceLabel,projectName=row.projectName,model=row.model,
                endedAt=now,outcome="ended",snapshotEnd=true,
                // The separate neutral toast handles notification, never a local completion.
                restored=true
            });
            if(remoteDone.Count>10)remoteDone.RemoveAt(10);
            added=true;
        }
        return added;
    }

    async void PollRemote(object sender,EventArgs args){
        if(readingSnapshot || !remoteTimer.IsEnabled)return;
        readingSnapshot=true;
        var previous=snapshot;
        long generation=remoteGeneration;
        RemoteSnapshot next;
        try{
            next=await Task.Run(()=>RemoteSnapshot.Read(snapshotPath,previous));
        }finally{readingSnapshot=false;}
        ApplyPolled(generation,previous,next);
    }

    void ApplyPolled(long generation,RemoteSnapshot previous,RemoteSnapshot next){
        // Always merge into the latest stdin frame, never the one before the await.
        if(generation!=remoteGeneration || !remoteTimer.IsEnabled || previous!=snapshot || previous==next)return;
        ApplySnapshot(next);
    }

    static bool SameRemoteRow(SessionRecord a,SessionRecord b){
        return a.hostId==b.hostId && a.id==b.id && a.state==b.state && a.phase==b.phase &&
            a.waitingKind==b.waitingKind && a.turnStartedAt==b.turnStartedAt && a.agent==b.agent &&
            a.model==b.model && a.projectName==b.projectName &&
            a.deviceLabel==b.deviceLabel && (a.plan==b.plan || (a.plan!=null && b.plan!=null &&
                a.plan.done==b.plan.done && a.plan.total==b.plan.total));
    }

    void ApplySnapshot(RemoteSnapshot next){
        var previous=snapshot;
        if(next!=null && next.updatedAt<latestSnapshotAt)next=null;
        if(next!=null)latestSnapshotAt=next.updatedAt;
        snapshot=next;
        var rows=next==null?new SessionRecord[0]:next.Rows(pluginFrame);
        bool pruned=PruneRemoteHistory();
        bool ended=previous!=null && next!=null && next.updatedAt>previous.updatedAt && RecordDepartures(next);
        if(!ended && !pruned && rows.Length==remoteRows.Length && rows.Zip(remoteRows,SameRemoteRow).All(equal=>equal))return;
        remoteRows=rows;
        ApplySync(pluginFrame.WithRemote(rows,remoteDone));
        if(ended && pluginFrame.settings.NotifyEnd)EnqueueToast("ended","远程会话已离开活跃列表",null,Now,true);
    }
}
