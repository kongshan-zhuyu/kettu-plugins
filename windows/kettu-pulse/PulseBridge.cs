using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Collections.Generic;

// Shared by the WPF monitor and the isolated bridge harness.
sealed partial class SessionTitles {
    internal static string Clean(string text){
        if(String.IsNullOrWhiteSpace(text) || text.Length>1024)return null;
        var clean=Regex.Replace(text,@"[\s\p{Cc}\p{Cf}]+"," ").Trim();
        if(clean.Length==0 || Regex.IsMatch(clean,
            @"(?i)https?://|[a-z]:[\\/]|\\\\|[\w.+-]+@[\w.-]+\.|(?:sk-|ghp_|github_pat_)[a-z0-9_-]{8,}|(?:token|secret|password|api[_-]?key)\s*[:=]|bearer\s+"))return null;
        return clean;
    }
}

// One short-lived challenge at a time. Supports legacy manual HMAC pairing (priority, no downgrade)
// and automatic X25519 mutual authentication (DPAPI desktop private key + host-bound client status fingerprint).
sealed class PulseBridge {
    internal const int DefaultPort=49371;
    internal const string Origin="http://127.0.0.1:49371";
    internal const long CardTtlMs=300000;
    #pragma warning disable 0649 // Deserialized wire fields
    internal class Row {
        public string id,title,preview,state,outcome;
        public long at;
        internal string Reason {
            get {
                switch(outcome){
                    case "end_turn":return "正常结束";
                    case "max_tokens":return "达到令牌上限";
                    case "max_turn_requests":return "达到请求上限";
                    case "refusal":return "模型拒绝";
                    case "cancelled":return "已取消";
                    case "error":return "出错";
                    default:return null;
                }
            }
        }
    }
    internal class Card {
        public string id,title,tool,command,token;
        public string[] paths;
        public long expires;
    }
    internal class Notice {
        public string id,sessionId,kind,title,body;
        public long at;
    }
    class Packet { public string stage,nonce,body,mac; }
    class Result { public string token; public bool ok; }
    class Payload {
        public long at;
        public string challenge,pub,eph;
        public Row[] sessions;
        public Card[] cards;
        public Notice[] notices;
        public Result result;
    }
    #pragma warning restore 0649
    static long Now { get{return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();} }
    internal static long UtcNowMs { get{return Now;} }
    static string Hex(byte[] data){return BitConverter.ToString(data).Replace("-","").ToLowerInvariant();}
    internal static string RandomHex(int size){
        var bytes=new byte[size];
        using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);
        return Hex(bytes);
    }
    readonly object gate=new object();
    readonly string manualKey;
    readonly AutoIdentity autoIdentity;
    readonly bool manualMode;
    readonly int listenPort;
    readonly string expectedHost;
    readonly Func<int,bool> peerCheck;
    readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=262144,RecursionLimit=12};
    TcpListener server;
    readonly Queue<string> recentNonces=new Queue<string>();
    readonly Queue<Notice> pendingNotices=new Queue<Notice>();
    string[] visible=new string[0];
    internal void VisibleRows(Capsule ui){
        lock(gate){
            if(!show)return;
            visible=new[]{ui.job}.Concat(ui.others).Take(6)
                .Where(x=>x!=null && x.hostId=="local" && !x.SummaryOnly && !String.IsNullOrEmpty(x.sessionId)).Select(x=>x.sessionId).ToArray();
        }
    }
    bool enabled,titles,show,preview,endpointMatched;
    string expectedClientFp,activeSessionKey,pendingSessionKey;
    long pendingSessionUntil;
    string challenge,nonce,choice,decision,awaiting,helloKey;
    long issued,last,clicked;
    Row[] rows=new Row[0];
    Card[] cards=new Card[0];
    internal string Message {get;private set;}
    internal bool IsAutoMode {get{return !manualMode;}}
    internal int Port {get{return listenPort;}}

    // Legacy manual pairing mode: strictly refuses auto auth (no silent downgrade).
    internal PulseBridge(string secret,int port=DefaultPort,Func<int,bool> peerVerifier=null){
        manualKey=secret;manualMode=true;listenPort=port;expectedHost="127.0.0.1:"+port;peerCheck=peerVerifier;
    }
    // Background automatic mutual authentication mode.
    internal PulseBridge(AutoIdentity identity,int port=DefaultPort,Func<int,bool> peerVerifier=null){
        if(identity==null)throw new ArgumentNullException("identity");
        autoIdentity=identity;manualMode=false;listenPort=port;expectedHost="127.0.0.1:"+port;peerCheck=peerVerifier;
    }

    internal void SetAutoPeer(string endpointFp,string clientFp){
        lock(gate){
            if(manualMode)return;
            bool match=endpointFp!=null && Equal(endpointFp,autoIdentity.Fingerprint);
            if(endpointMatched!=match || !String.Equals(expectedClientFp,clientFp,StringComparison.Ordinal)){
                if(!match || expectedClientFp!=null)Clear();
                endpointMatched=match;
                expectedClientFp=clientFp;
            }
        }
    }
    internal void Start(){
        server=new TcpListener(IPAddress.Loopback,listenPort);
        server.ExclusiveAddressUse=true;
        server.Start(4);
        new Thread(Serve){IsBackground=true}.Start();
    }
    internal void Stop(){
        Configure(false,false,false,false);
        if(server!=null)server.Stop();
    }
    void Clear(){
        rows=new Row[0];cards=new Card[0];
        pendingNotices.Clear();
        challenge=choice=awaiting=decision=helloKey=null;receipt=null;
        activeSessionKey=pendingSessionKey=null;pendingSessionUntil=0;
        last=0;Message=null;
    }
    internal void Configure(bool active,bool allowTitles,bool expanded,bool allowPreview){
        lock(gate){
            if(!active || titles!=allowTitles)Clear();
            if(!allowPreview)foreach(var row in rows)row.preview=null;
            enabled=active;titles=allowTitles;preview=allowPreview;
            show=titles && expanded;
            if(!show && visible.Length!=0)visible=new string[0];
            if(!show)foreach(var row in rows)row.title=row.preview=null;
        }
    }
    bool Live {
        get{
            if(!enabled || Now<last || Now-last>3500){
                if(last!=0)Clear();
                return false;
            }
            return last!=0;
        }
    }
    internal Row Find(Job job){
        lock(gate){
            if(job==null || job.hostId!="local" || !Live)return null;
            return rows.FirstOrDefault(x=>x.id==job.sessionId);
        }
    }
    internal Notice[] DrainNotices(){
        lock(gate){
            if(pendingNotices.Count==0)return new Notice[0];
            var list=pendingNotices.ToArray();
            pendingNotices.Clear();
            return list;
        }
    }
    internal bool IsLive {
        get{lock(gate){return Live;}}
    }
    internal Card Current {
        get{lock(gate){
            return Live && titles && awaiting==null ? cards.FirstOrDefault(c=>c.expires>Now) : null;
        }}
    }
    internal Card[] Pending {
        get{lock(gate){
            if(!Live || !titles || awaiting!=null)return new Card[0];
            return cards.Where(c=>c.expires>Now && c.token!=awaiting).ToArray();
        }}
    }
    internal int PendingCount {
        get{lock(gate){
            if(!Live || !titles || awaiting!=null)return 0;
            return cards.Count(c=>c.expires>Now && c.token!=awaiting);
        }}
    }
    internal Card FindCard(string token){
        lock(gate){
            if(!Live || !titles || awaiting!=null || String.IsNullOrEmpty(token))return null;
            return cards.FirstOrDefault(c=>c.token==token && c.expires>Now);
        }
    }
    internal string Status {
        get{lock(gate){
            if(!Live){
                if(!manualMode && !endpointMatched)return "待填入本机地址";
                if(!manualMode && expectedClientFp==null)return "等待插件就绪";
                return "仅快照";
            }
            if(awaiting!=null)return Now-clicked>5000?"结果未知，请回 Kettu 核实":"等待 Kettu 确认";
            if(!titles)return "已连接（未开标题）";
            return Message ?? (manualMode?"本机已连接（旧配对）":"本机已连接");
        }}
    }
    // One instance per click. A later choice cannot acknowledge an earlier turn.
    internal sealed class DecisionReceipt {
        long confirmed;
        internal long ConfirmedAt {get{return Interlocked.Read(ref confirmed);}}
        internal void Confirm(long at){Interlocked.CompareExchange(ref confirmed,at,0);}
    }
    DecisionReceipt receipt;
    internal bool Choose(string token,string answer,DecisionReceipt target=null){
        lock(gate){
            if(!Live || !titles || awaiting!=null || String.IsNullOrEmpty(token) || (answer!="allow_once" && answer!="deny"))return false;
            var c=cards.FirstOrDefault(x=>x.token==token && x.expires>Now);
            if(c==null)return false;
            receipt=target;
            choice=awaiting=token;decision=answer;clicked=Now;Message=null;
            return true;
        }
    }
    static string Sign(string secret,string data){
        using(var h=new HMACSHA256(Encoding.UTF8.GetBytes(secret)))return Hex(h.ComputeHash(Encoding.UTF8.GetBytes(data)));
    }
    static bool Equal(string a,string b){
        if(a==null || b==null || a.Length!=b.Length)return false;
        int diff=0;
        for(int i=0;i<a.Length;i++)diff|=a[i]^b[i];
        return diff==0;
    }
    string HandleAuth(Packet p,Payload data){
        if(manualMode || autoIdentity==null || !endpointMatched || String.IsNullOrEmpty(expectedClientFp))
            throw new InvalidDataException();
        if(Math.Abs(Now-data.at)>4000 || recentNonces.Contains(p.nonce))throw new InvalidDataException();
        if(data.pub==null || data.eph==null || data.pub.Length!=64 || data.eph.Length!=64)throw new InvalidDataException();
        var clientPub=X25519.FromHex(data.pub);
        var clientEph=X25519.FromHex(data.eph);
        if(clientPub==null || clientEph==null)throw new InvalidDataException();
        if(!Equal(X25519.ClientFingerprint(data.pub),expectedClientFp))throw new InvalidDataException();
        recentNonces.Enqueue(p.nonce);
        if(recentNonces.Count>64)recentNonces.Dequeue();
        var serverEphPriv=X25519.Clamp(X25519.RandomBytes(32));
        var serverEphPub=X25519.PublicKey(serverEphPriv);
        var dh1=X25519.ScalarMult(serverEphPriv,clientEph);
        var dh2=X25519.ScalarMult(autoIdentity.PrivateKey,clientEph);
        var dh3=X25519.ScalarMult(serverEphPriv,clientPub);
        if(X25519.IsAllZero(dh1) || X25519.IsAllZero(dh2) || X25519.IsAllZero(dh3))throw new InvalidDataException();
        string ephHex=X25519.Hex(serverEphPub);
        long at=Now;
        string authChallenge=RandomHex(24);
        string transcript="kettu-pulse-auth-v2|"+autoIdentity.Fingerprint+"|"+expectedClientFp+"|"+p.nonce+"|"+
            authChallenge+"|"+autoIdentity.PublicHex+"|"+data.pub+"|"+data.eph+"|"+ephHex+"|"+at;
        string ikm=X25519.Hex(dh1)+X25519.Hex(dh2)+X25519.Hex(dh3);
        string derived=Sign(ikm,"key|"+transcript);
        string serverMac=Sign(derived,"srv|"+transcript);
        pendingSessionKey=derived;
        pendingSessionUntil=at+4000;
        string body=json.Serialize(new {pub=autoIdentity.PublicHex,eph=ephHex,challenge=authChallenge,at});
        return json.Serialize(new {body,mac=serverMac});
    }
    string ResolveHelloKey(string prefix,string rawBody,string mac){
        if(manualMode){
            if(manualKey!=null && Equal(Sign(manualKey,"in|"+prefix+rawBody),mac))return manualKey;
            throw new InvalidDataException();
        }
        if(!endpointMatched || String.IsNullOrEmpty(expectedClientFp))throw new InvalidDataException();
        if(pendingSessionKey!=null && Now<=pendingSessionUntil && Equal(Sign(pendingSessionKey,"in|"+prefix+rawBody),mac)){
            activeSessionKey=pendingSessionKey;
            pendingSessionKey=null;pendingSessionUntil=0;
            return activeSessionKey;
        }
        if(activeSessionKey!=null && Equal(Sign(activeSessionKey,"in|"+prefix+rawBody),mac))return activeSessionKey;
        throw new InvalidDataException();
    }
    internal string Handle(string raw){
        lock(gate){
            var p=json.Deserialize<Packet>(raw);
            if(p==null || !enabled || p.nonce==null || !Regex.IsMatch(p.nonce,@"\A[a-f0-9]{48}\z"))throw new InvalidDataException();
            if(p.stage=="auth"){
                var authData=json.Deserialize<Payload>(p.body);
                if(authData==null)throw new InvalidDataException();
                return HandleAuth(p,authData);
            }
            var prefix=p.stage+"|"+p.nonce+"|";
            string body,signKey;
            if(p.stage=="hello"){
                signKey=ResolveHelloKey(prefix,p.body,p.mac);
                var data=json.Deserialize<Payload>(p.body);
                if(data==null || Math.Abs(Now-data.at)>4000 || recentNonces.Contains(p.nonce))throw new InvalidDataException();
                recentNonces.Enqueue(p.nonce);
                if(recentNonces.Count>64)recentNonces.Dequeue();
                issued=Now;nonce=p.nonce;challenge=RandomHex(24);helloKey=signKey;
                body=json.Serialize(new {challenge,at=issued,titles,show,visible});
            }else{
                if(p.stage!="sync" || challenge==null || helloKey==null || p.nonce!=nonce ||
                    Now<issued || Now-issued>4000)throw new InvalidDataException();
                if(!Equal(Sign(helloKey,"in|"+prefix+p.body),p.mac))throw new InvalidDataException();
                var data=json.Deserialize<Payload>(p.body);
                if(data==null || data.challenge!=challenge)throw new InvalidDataException();
                signKey=helloKey;
                challenge=null;helloKey=null;
                if(last!=0 && !Live)Clear();
                rows=data.sessions ?? new Row[0];
                foreach(var row in rows){
                    row.title=show?SessionTitles.Clean(row.title):null;
                    if(!show || !preview || !visible.Contains(row.id))row.preview=null;
                }
                cards=titles && data.cards!=null?data.cards.Where(c=>c!=null && c.expires>Now && c.expires<=Now+CardTtlMs &&
                    !String.IsNullOrWhiteSpace(c.id) && !String.IsNullOrWhiteSpace(c.token) &&
                    !String.IsNullOrWhiteSpace(c.tool) && !String.IsNullOrWhiteSpace(c.command) && c.paths!=null &&
                    SessionTitles.Clean(c.title)==c.title && !String.IsNullOrWhiteSpace(c.title)).ToArray():new Card[0];
                // Report only rejected tokens from this authenticated batch.
                // Rejection frees a queue slot and must never become a host decision.
                var rejected=(data.cards??new Card[0]).Where(c=>c!=null && !cards.Contains(c) &&
                    !String.IsNullOrWhiteSpace(c.token)).Select(c=>c.token).ToArray();
                if(data.notices!=null){
                    foreach(var n in data.notices){
                        if(n==null || String.IsNullOrWhiteSpace(n.id) || (n.kind!="done" && n.kind!="limit" && n.kind!="error"))continue;
                        if(Math.Abs(Now-n.at)>20000)continue;
                        pendingNotices.Enqueue(new Notice{
                            id=n.id,sessionId=n.sessionId??"",kind=n.kind,
                            title=SessionTitles.Clean(n.title)??"",body=SessionTitles.Clean(n.body)??"",at=n.at
                        });
                        while(pendingNotices.Count>16)pendingNotices.Dequeue();
                    }
                }
                last=Now;
                if(awaiting!=null && data.result!=null && data.result.token==awaiting){
                    if(data.result.ok && receipt!=null)receipt.Confirm(last);
                    receipt=null;
                    Message=data.result.ok?"Kettu 已接收决定":"转达失败，请回 Kettu 核实";
                    awaiting=null;
                }
                if(awaiting!=null && Now-clicked>5000){
                    Message="结果未知，请回 Kettu 核实";awaiting=null;choice=null;
                }
                if(choice!=null && (!cards.Any(c=>c.token==choice) || Now-clicked>3500 || Now<clicked)){
                    choice=awaiting=null;Message="请求已失效，请回 Kettu 核实";
                }
                body=json.Serialize(new {data.challenge,token=choice,decision,rejected});
                choice=decision=null;
            }
            return json.Serialize(new {body,mac=Sign(signKey,"out|"+prefix+body)});
        }
    }
    void Serve(){
        while(true){
            TcpClient client;
            try{client=server.AcceptTcpClient();}
            catch(SocketException){return;}
            catch(ObjectDisposedException){return;}
            catch(InvalidOperationException){return;}
            using(client)try{
                if(peerCheck!=null){
                    var ep=client.Client.RemoteEndPoint as IPEndPoint;
                    if(ep==null || !IPAddress.IsLoopback(ep.Address) || !peerCheck(ep.Port))continue;
                }
                client.ReceiveTimeout=client.SendTimeout=1600;
                var stream=client.GetStream();
                var response=Encoding.UTF8.GetBytes(Handle(ReadPost(stream,expectedHost)));
                var header=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nCache-Control: no-store\r\nConnection: close\r\nContent-Length: "+response.Length+"\r\n\r\n");
                stream.Write(header,0,header.Length);stream.Write(response,0,response.Length);
            }catch(Exception ex){if(ex is OutOfMemoryException)throw;}
        }
    }
    internal static string ReadPost(Stream stream,string hostHeader){
        var header=new StringBuilder();
        long start=Now;
        while(true){
            int ch=stream.ReadByte();
            if(ch<0 || ch>127 || header.Length>=4096 || Now-start>2000)throw new InvalidDataException();
            header.Append((char)ch);
            if(ch==10 && header.ToString().EndsWith("\r\n\r\n",StringComparison.Ordinal))break;
        }
        var lines=header.ToString().Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries);
        if(lines[0]!="POST /pulse HTTP/1.1")throw new InvalidDataException();
        var fields=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string line in lines.Skip(1)){
            int colon=line.IndexOf(':');
            if(colon<=0 || !Regex.IsMatch(line.Substring(0,colon),@"\A[a-zA-Z0-9-]+\z"))throw new InvalidDataException();
            fields.Add(line.Substring(0,colon),line.Substring(colon+1).Trim());
        }
        int size;
        if(fields["Host"]!=hostHeader || fields.ContainsKey("Origin") || fields.ContainsKey("Transfer-Encoding") ||
            fields["Content-Type"]!="application/json" || !Int32.TryParse(fields["Content-Length"],out size) ||
            size<=0 || size>262144)throw new InvalidDataException();
        var bytes=new byte[size];
        for(int offset=0;offset<size;){
            int count=stream.Read(bytes,offset,size-offset);
            if(count==0 || Now-start>2500)throw new InvalidDataException();
            offset+=count;
        }
        return new UTF8Encoding(false,true).GetString(bytes);
    }
}
