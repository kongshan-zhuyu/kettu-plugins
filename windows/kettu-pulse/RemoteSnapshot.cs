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
        public string agentId {get;set;}
    }

    const int MaxBytes=1024*1024;
    internal static RemoteSnapshot Read(string path,RemoteSnapshot previous){
        try{
            // The writer replaces the file atomically and only when content changes.
            // An old updatedAt alone does not mean a long-running task stopped.
            var stamp=File.GetLastWriteTimeUtc(path);
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                if(file.Length<=0 || file.Length>MaxBytes)return null;
                if(previous!=null && previous.stamp==stamp && previous.length==file.Length)return previous;
                using(var reader=new StreamReader(file)){
                    var json=new JavaScriptSerializer{MaxJsonLength=MaxBytes,RecursionLimit=16};
                    var data=json.Deserialize<RemoteSnapshot>(reader.ReadToEnd());
                    if(data==null || data.version!=1 || data.updatedAt<=0 || data.hosts==null ||
                        data.activeSessions==null || data.hosts.Any(h=>h==null || String.IsNullOrEmpty(h.id)) ||
                        data.activeSessions.Any(s=>s==null || String.IsNullOrWhiteSpace(s.sessionId) ||
                            String.IsNullOrWhiteSpace(s.hostId) || s.sessionId.Length>512 ||
                            (s.status!="waiting" && s.status!="sign_in" && s.status!="running" && s.status!="starting")))return null;
                    data.stamp=stamp;
                    data.length=file.Length;
                    return data;
                }
            }
        }catch(Exception e){
            // Missing files, incompatible JSON and conversion errors must not break local sync.
            if(e is OutOfMemoryException)throw;
            return null;
        }
    }
    DateTime stamp;
    long length;

    internal static bool Enabled(PulseSync frame){
        return frame!=null && frame.settings.RemoteSessions &&
            frame.hosts.Any(h=>!h.isSelf && !String.IsNullOrEmpty(h.id) && h.id!="local");
    }

    internal SessionRecord[] Rows(PulseSync frame){
        if(!Enabled(frame))return new SessionRecord[0];
        if(hosts.Any(h=>h.id=="local" && !h.online))return new SessionRecord[0];
        var online=new HashSet<string>(hosts.Where(h=>h.online && h.id!="local").Select(h=>h.id));
        // Only display peers previously supplied through remote.hosts.list.
        online.IntersectWith(frame.hosts.Where(h=>!h.isSelf).Select(h=>h.id));
        var seen=new HashSet<string>(frame.sessions.Select(s=>s.Key));
        var rows=new List<SessionRecord>();
        foreach(var item in activeSessions){
            if(!online.Contains(item.hostId) || !seen.Add(SessionRecord.KeyFor(item.hostId,item.sessionId)))continue;
            var row=new SessionRecord{
                id=item.sessionId,hostId=item.hostId,hostIsSelf=false,state=item.status,agent=item.agentId,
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

    // A disappearance is only an end hint, never confirmation of success.
    // No comparisons across missing snapshots, host disconnects or local settings changes.
    internal bool LeftActiveList(SessionRecord[] before,SessionRecord[] after){
        if(before.Length==0 || hosts.Any(h=>h.id=="local" && !h.online))return false;
        var live=new HashSet<string>(after.Select(s=>s.Key));
        return before.Any(s=>!live.Contains(s.Key) && hosts.Any(h=>h.id==s.hostId && h.online));
    }
}

partial class Pulse {
    readonly DispatcherTimer remoteTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
    PulseSync pluginFrame;
    RemoteSnapshot snapshot;
    SessionRecord[] remoteRows=new SessionRecord[0];
    bool readingSnapshot;
    string snapshotPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Kettu","state","island-snapshot.json");

    void ReceiveFrame(PulseSync frame){
        pluginFrame=frame;
        if(RemoteSnapshot.Enabled(frame))remoteTimer.Start();
        else{
            remoteTimer.Stop();
            snapshot=null;
        }
        remoteRows=snapshot==null?new SessionRecord[0]:snapshot.Rows(frame);
        ApplySync(frame.WithRemote(remoteRows));
    }

    async void PollRemote(object sender,EventArgs args){
        if(readingSnapshot || !remoteTimer.IsEnabled)return;
        readingSnapshot=true;
        var previous=snapshot;
        RemoteSnapshot next;
        try{
            next=await Task.Run(()=>RemoteSnapshot.Read(snapshotPath,previous));
        }finally{readingSnapshot=false;}
        // Always merge into the latest stdin frame, never the one before the await.
        if(!remoteTimer.IsEnabled || previous!=snapshot || previous==next)return;
        ApplySnapshot(next);
    }

    void ApplySnapshot(RemoteSnapshot next){
        var previous=snapshot;
        snapshot=next;
        var rows=next==null?new SessionRecord[0]:next.Rows(pluginFrame);
        if(rows.Length==0 && remoteRows.Length==0)return;
        bool ended=pluginFrame.settings.NotifyEnd && previous!=null && next!=null &&
            next.updatedAt>previous.updatedAt && next.LeftActiveList(remoteRows,rows);
        remoteRows=rows;
        ApplySync(pluginFrame.WithRemote(rows));
        if(ended)EnqueueToast("ended","远程会话已离开活跃列表",null,Now);
    }
}
