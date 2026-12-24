using System;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

sealed class PulseOptions {
    public string Style="pill",Size="normal",CapsuleMode="classic",Align="center",Monitor="primary";
    public int BandBrightness=100,FlowSpeed=100,Opacity=100,CollapseSeconds=6;
    public bool CapsuleMotion=true,HoverExpand=true,HideIdle=true,NotifyEnd=true,NotifyWaiting=true;
    public bool ShowModel=true,ShowDuration=true,ShowPlan=true,ShowSessions=true,ShowSource=true;
    public bool Bottom=false,HideFullscreen=false,OnlyAlerts=false,Sound=false,ShowTitles=true,Preview=false;
    // V27 size tiers (small/normal/large) are rendered natively in DIPs by Capsule.
    internal double Scale {get{return 1.0;}}
    internal void Normalize(){
        Opacity=Math.Max(1,Math.Min(100,Opacity));
        BandBrightness=Math.Max(1,Math.Min(150,BandBrightness));
        FlowSpeed=Math.Max(1,Math.Min(200,FlowSpeed));
        CollapseSeconds=Math.Max(1,Math.Min(600,CollapseSeconds));
    }
}

sealed class BotInfo {
    public string id {get;set;}
    public string name {get;set;}
    public string handle {get;set;}
    public string agent {get;set;}
    public string state {get;set;}
    public string sessionId {get;set;}
    public int working {get;set;}
    public int needsUser {get;set;}
}
sealed class Plan {
    public int done {get;set;}
    public int total {get;set;}
    public int? current {get;set;}
    public string step {get;set;}
    public Plan(){done=-1;}
}
sealed class SessionActivity {
    public string kind {get;set;}
    public string title {get;set;}
    public string detail {get;set;}
}
sealed partial class SessionRecord {
    public string id {get;set;}
    public string title {get;set;}
    public string origin {get;set;}
    public string parentId {get;set;}
    public string botId {get;set;}
    public string projectName {get;set;}
    public string agent {get;set;}
    public string model {get;set;}
    public string state {get;set;}
    public bool doing {get;set;}
    public bool attention {get;set;}
    public bool waiting {get;set;}
    public Plan plan {get;set;}
    public SessionActivity activity {get;set;}
    public string preview {get;set;}
    public long? turnStartedAt {get;set;}
    public long updatedAt {get;set;}
    public string hostId {get;set;}
    public string hostName {get;set;}
    internal string waitingKind;
    internal string phase {get{return activity==null?null:activity.kind;}}
    internal bool HasApproval;
    internal bool IsWaiting {get{return !Ended && (waiting || HasApproval || (attention && state!="closed") || state=="waiting" ||
        state=="awaiting_permission" || state=="auth_required" || state=="sign_in");}}
    internal bool Active {get{return (doing && state!="closed") || IsWaiting || state=="running" || state=="starting";}}
    internal bool NeedsAuthorization {get{return IsWaiting && (HasApproval || state=="awaiting_permission" ||
        waitingKind=="permission" || waitingKind=="file_access" || waitingKind=="app" || waitingKind=="origin");}}
    internal bool Local=true;
    internal static string KeyFor(string host,string id){
        if(String.IsNullOrEmpty(host))host="local";
        return host.Length+":"+host+id;
    }
    internal string Key {get{return Ended?"done:"+Completion.id:KeyFor(hostId,id);}}
    internal RecentDoneRecord Completion;
    internal bool Ended {get{return Completion!=null;}}
    internal int Number;
}

sealed class RecentDoneRecord {
    public string id {get;set;}
    public string sessionId {get;set;}
    public string botId {get;set;}
    public string botName {get;set;}
    public string title {get;set;}
    public string outcome {get;set;}
    public long endedAt {get;set;}
}
sealed class ApprovalCard {
    public string id {get;set;}
    public string token {get;set;}
    public string title {get;set;}
    public string tool {get;set;}
    public string kind {get;set;}
    public string command {get;set;}
    public string[] paths {get;set;}
    public bool verifiedSession {get;set;}
    public string sessionId {get;set;}
    public long expiresAt {get;set;}
    public ApprovalCard(){paths=new string[0];}
    internal bool Same(ApprovalCard c){
        return c!=null && c.id==id && c.token==token && c.title==title && c.tool==tool &&
            c.kind==kind && c.command==command && c.expiresAt==expiresAt && c.sessionId==sessionId &&
            c.verifiedSession==verifiedSession && (paths==c.paths || paths.SequenceEqual(c.paths));
    }
}
sealed class ApprovalResult {
    public string id {get;set;}
    public string token {get;set;}
    public bool ok {get;set;}
}
sealed class PulseNotice {
    public string id {get;set;}
    public string kind {get;set;}
    public string title {get;set;}
    public string body {get;set;}
    public long at {get;set;}
}
sealed class HostInfo {
    public string id {get;set;}
    public string name {get;set;}
    public string platform {get;set;}
    public bool online {get;set;}
    public bool isSelf {get;set;}
}

sealed class PulseSync {
    public long at {get;set;}
    public PulseOptions settings {get;set;}
    public BotInfo[] bots {get;set;}
    public SessionRecord[] sessions {get;set;}
    public RecentDoneRecord[] recentDone {get;set;}
    public ApprovalCard[] approvals {get;set;}
    public PulseNotice[] notices {get;set;}
    public HostInfo[] hosts {get;set;}
    public PulseSync(){
        settings=new PulseOptions();
        bots=new BotInfo[0];sessions=new SessionRecord[0];recentDone=new RecentDoneRecord[0];
        approvals=new ApprovalCard[0];notices=new PulseNotice[0];hosts=new HostInfo[0];
    }
    // Hosts can supply a reason string in place of a bare status flag.
    static string Flag(Map row,string name){
        object raw;
        if(!row.TryGetValue(name,out raw) || raw is bool)return null;
        if(name=="waiting" && (raw is int || raw is long || raw is double || raw is decimal)){
            row[name]=Convert.ToDouble(raw)>0;
            return null;
        }
        var kind=raw as string;
        if(name=="attention"){
            switch(kind){
                case "permission":case "question":case "elicitation":case "file_access":
                case "app":case "origin":case "waiting":case "auth_required":case "sign_in":
                case "plan":case "decision":case "step":
                    row[name]=true;
                    return kind;
                default:
                    row[name]=false;
                    return null;
            }
        }
        row[name]=!String.IsNullOrEmpty(kind) && kind!="none" && kind!="false";
        return kind;
    }
    internal static PulseSync Parse(JavaScriptSerializer json,Map map){
        object raw;
        if(map.TryGetValue("settings",out raw)){
            var settings=raw as Map;
            object show;
            if(settings==null || (settings.TryGetValue("showTitles",out show) && !(show is bool)))return null;
        }
        var kinds=new List<string>();
        if(map.TryGetValue("sessions",out raw)){
            foreach(Map row in (object[])raw){
                Flag(row,"doing");
                string attention=Flag(row,"attention");
                kinds.Add(Flag(row,"waiting")??attention);
            }
        }
        if(map.TryGetValue("approvals",out raw)){
            foreach(Map card in (object[])raw){
                object flag;
                if(!card.TryGetValue("token",out flag) || !(flag is string) ||
                    !card.TryGetValue("id",out flag) || !(flag is string))return null;
                if(!card.TryGetValue("verifiedSession",out flag) || !Object.Equals(flag,true)){
                    card["verifiedSession"]=false;
                    card["sessionId"]=null;
                }
            }
        }
        var frame=json.ConvertToType<PulseSync>(map);
        if(frame.at<=0 || frame.settings==null)return null;
        frame.settings.Normalize();
        var local=new HashSet<string>(frame.hosts.Where(h=>h.isSelf).Select(h=>h.id));
        for(int i=0;i<frame.sessions.Length;i++){
            var s=frame.sessions[i];
            if(String.IsNullOrWhiteSpace(s.id))return null;
            s.waitingKind=kinds[i];
            s.Local=String.IsNullOrEmpty(s.hostId) || s.hostId=="local" || local.Contains(s.hostId);
        }
        frame.bots=frame.bots.Where(b=>!String.IsNullOrWhiteSpace(b.id)).GroupBy(b=>b.id).Select(g=>g.First()).ToArray();
        frame.sessions=frame.sessions.GroupBy(s=>s.Key).Select(g=>g.First()).ToArray();
        frame.recentDone=frame.recentDone.Where(r=>!String.IsNullOrWhiteSpace(r.id) && r.endedAt>0)
            .OrderByDescending(r=>r.endedAt).GroupBy(r=>r.id).Select(g=>g.First()).ToArray();
        frame.notices=frame.notices.Where(n=>!String.IsNullOrWhiteSpace(n.id)).ToArray();
        frame.approvals=frame.approvals.Where(c=>!String.IsNullOrWhiteSpace(c.token) && !String.IsNullOrWhiteSpace(c.id))
            .GroupBy(c=>c.token).Where(g=>g.Count()==1).Select(g=>g.First()).ToArray();
        foreach(var card in frame.approvals)if(card.paths==null)card.paths=new string[0];
        return frame;
    }
}

sealed class BotGroup {
    internal BotInfo Bot;
    internal SessionRecord Main;
    internal readonly List<SessionRecord> Children=new List<SessionRecord>();
    internal IEnumerable<SessionRecord> Visible(bool collapsed){
        if(Main!=null)yield return Main;
        foreach(var s in Children)
            if(!collapsed || s.IsWaiting)yield return s;
    }
}

sealed class SessionGroups {
    internal readonly BotGroup[] Bots;
    internal readonly List<SessionRecord> Independent=new List<SessionRecord>();
    internal SessionGroups(PulseSync frame){
        Bots=frame.bots.Select(b=>new BotGroup{Bot=b}).ToArray();
        var byBot=Bots.ToDictionary(b=>b.Bot.id);
        var byMain=Bots.Where(b=>!String.IsNullOrEmpty(b.Bot.sessionId)).ToLookup(b=>b.Bot.sessionId);
        var byKey=frame.sessions.ToDictionary(s=>s.Key);
        var owners=new Dictionary<SessionRecord,BotGroup>();
        foreach(var s in frame.sessions){
            if(s.origin!="bot_main" && s.origin!="bot_work" && s.origin!="subagent")continue;
            BotGroup g;
            if(!byBot.TryGetValue(s.botId??"",out g) && s.origin=="bot_main")g=byMain[s.id].FirstOrDefault();
            if(g!=null)owners[s]=g;
        }
        // Resolve nested agents independently of input order, break parent cycles.
        foreach(var s in frame.sessions){
            BotGroup group;
            var path=new HashSet<SessionRecord>();
            var cursor=s;
            while(!owners.TryGetValue(cursor,out group) && path.Add(cursor) &&
                (cursor.origin=="subagent" || cursor.origin=="bot_work") && !String.IsNullOrEmpty(cursor.parentId)){
                if(!byKey.TryGetValue(SessionRecord.KeyFor(cursor.hostId,cursor.parentId),out cursor))break;
            }
            foreach(var child in path)owners[child]=group;
            if(group==null){Independent.Add(s);continue;}
            if(s.origin=="bot_main" && group.Main==null)group.Main=s;
            else group.Children.Add(s);
        }
    }
}

// All mutations run on the WPF dispatcher. A sync replaces the whole snapshot.
sealed class MonitorState {
    internal PulseSync Current {get;private set;}
    internal SessionGroups Groups {get;private set;}
    internal SessionRecord[] jobs=new SessionRecord[0],gone=new SessionRecord[0];
    internal int Waiting {get;private set;}
    internal int Running {get{return jobs.Length-Waiting;}}
    internal int Finished {get{return gone.Length;}}
    internal double expandUntil;
    readonly Dictionary<string,ApprovalCard> sent=new Dictionary<string,ApprovalCard>();
    readonly HashSet<string> confirmed=new HashSet<string>();
    internal ApprovalCard[] Pending(long now){
        if(Current==null)return new ApprovalCard[0];
        return Current.approvals.Where(c=>c.expiresAt>now && !sent.ContainsKey(c.token)).ToArray();
    }
    internal void Sent(ApprovalCard card){
        sent[card.token]=card;
        expandUntil=0;
    }
    internal bool Acknowledge(ApprovalResult result){
        ApprovalCard card;
        if(!sent.TryGetValue(result.token,out card) || card.id!=result.id || confirmed.Contains(result.token))return false;
        if(result.ok)confirmed.Add(result.token);
        else sent.Remove(result.token);
        return true;
    }

    internal bool Next(PulseSync frame,double t,long now){
        var o=frame.settings;
        var previous=jobs.ToDictionary(s=>s.Key);
        var tokens=new HashSet<string>(frame.approvals.Select(c=>c.token));
        foreach(string token in sent.Keys.Where(k=>!tokens.Contains(k) || sent[k].expiresAt<=now).ToArray()){
            sent.Remove(token);
            confirmed.Remove(token);
        }
        var verified=new HashSet<string>(frame.approvals.Where(c=>c.expiresAt>now &&
            c.verifiedSession && !String.IsNullOrEmpty(c.sessionId)).Select(c=>c.sessionId));
        var ids=frame.sessions.ToLookup(s=>s.id);
        foreach(var s in frame.sessions)s.HasApproval=verified.Contains(s.id) && ids[s.id].Count()==1;
        Groups=new SessionGroups(frame);
        jobs=frame.sessions.Where(s=>s.Active).OrderByDescending(s=>s.IsWaiting).ToArray();
        int next=1;
        var used=new HashSet<int>(previous.Values.Select(s=>s.Number));
        foreach(var s in jobs){
            SessionRecord old;
            if(previous.TryGetValue(s.Key,out old))s.Number=old.Number;
            else{
                while(used.Contains(next))next++;
                s.Number=next++;
            }
        }
        Waiting=jobs.Count(s=>s.IsWaiting);
        bool ask=o.NotifyWaiting && jobs.Any(s=>s.IsWaiting && (!previous.ContainsKey(s.Key) ||
            !previous[s.Key].IsWaiting || previous[s.Key].waitingKind!=s.waitingKind));
        if(ask)expandUntil=t+o.CollapseSeconds;
        if(!o.NotifyWaiting || Waiting==0)expandUntil=0;
        var prior=new HashSet<string>(Current==null?Enumerable.Empty<string>():Current.recentDone.Select(d=>d.id));
        gone=frame.recentDone.Where(d=>o.NotifyEnd && d.endedAt>now-1000L*o.CollapseSeconds)
            .Select(d=>new SessionRecord{id=d.id,title=d.title,botId=d.botId,Completion=d}).ToArray();
        bool sound=Current!=null && o.Sound && (ask || gone.Any(s=>!prior.Contains(s.id)));
        Current=frame;
        return sound;
    }
    internal SessionRecord[] OtherRows(bool ended){
        return ended?gone.Skip(1).ToArray():jobs.Skip(1).Concat(gone).ToArray();
    }
    internal SessionRecord Pick(bool onlyAlerts,PulseOptions o,long now,out bool ended){
        ended=false;
        if(Current==null)return null;
        if(gone.Length>0 && gone[gone.Length-1].Completion.endedAt<=now-1000L*o.CollapseSeconds)
            gone=gone.Where(s=>s.Completion.endedAt>now-1000L*o.CollapseSeconds).ToArray();
        if(jobs.Length>0 && (!onlyAlerts || (o.NotifyWaiting && Waiting>0)))return jobs[0];
        if(gone.Length>0){ended=true;return gone[0];}
        return onlyAlerts || o.HideIdle?null:new SessionRecord{state="idle"};
    }
}
