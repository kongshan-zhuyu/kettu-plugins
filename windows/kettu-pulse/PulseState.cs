using System;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

sealed class PulseOptions {
    public string Style="pill",Size="normal",CapsuleMode="classic",Align="center",Monitor="primary";
    public int BandBrightness=100,FlowSpeed=100,Opacity=100,CollapseSeconds=6;
    public bool CapsuleMotion=true,HoverExpand=true,IdleHoverWake=true,HideIdle=true,NotifyEnd=true,NotifyWaiting=true;
    public bool ShowModel=true,ShowDuration=true,ShowPlan=true,ShowSessions=true,ShowSource=true;
    public bool RemoteSessions=false;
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
    internal long? waitObservedAt;
    internal string phase {get{return activity==null?null:activity.kind;}}
    internal bool HasApproval;
    internal bool HasUniqueApproval;
    internal bool IsSubSession {get{return !Ended && (origin=="subagent" || origin=="bot_work" || !String.IsNullOrEmpty(parentId));}}
    internal bool IsWaiting {get{return !Ended && (waiting || HasApproval || (attention && state!="closed") || state=="waiting" ||
        state=="awaiting_permission" || state=="auth_required" || state=="sign_in");}}
    internal bool Active {get{return (doing && state!="closed") || IsWaiting || state=="running" || state=="starting";}}
    internal bool NeedsAuthorization {get{return IsWaiting && (HasApproval || state=="awaiting_permission" ||
        waitingKind=="permission" || waitingKind=="file_access" || waitingKind=="app" || waitingKind=="origin");}}
    internal bool? hostIsSelf;
    internal bool Local {get{return hostIsSelf??(String.IsNullOrEmpty(hostId) || hostId=="local");}}
    internal string deviceLabel;
    internal static string KeyFor(string host,string id){
        if(String.IsNullOrEmpty(host))host="local";
        return host.Length+":"+host+id;
    }
    internal string Key {get{return Ended?"done:"+Completion.id:KeyFor(hostId,id);}}
    internal RecentDoneRecord Completion;
    internal bool Ended {get{return Completion!=null;}}
    internal string TargetId {get{return Ended?Completion.sessionId:id;}}
    internal string TargetHost {get{return Ended?Completion.hostId:hostId;}}
    internal bool TargetLocal {get{
        if(!Ended)return Local;
        return Completion.hostIsSelf??(TargetHost==hostId?Local:TargetHost==null || TargetHost=="local");
    }}
    internal int Number;
}

sealed class RecentDoneRecord {
    internal bool snapshotEnd;
    internal string projectName,model;
    internal string deviceLabel;
    internal bool? hostIsSelf;
    public string hostId {get;set;}
    public string agent {get;set;}
    internal bool Success {get{return outcome=="end_turn";}}
    internal bool Failed {get{return outcome=="error" || outcome=="failed";}}
    internal string Color {get{return Success?"78D8C6":Failed?"FCA5A5":"9EA8B8";}}
    internal string Label {get{
        if(Success)return "已完成";
        if(Failed)return "失败";
        if(outcome=="cancelled" || outcome=="canceled")return "已取消";
        return "已结束";
    }}
    internal SessionRecord AsSession(){
        return new SessionRecord{id=id,hostId=hostId,hostIsSelf=hostIsSelf,title=title,origin=origin,botId=botId,agent=agent,
            deviceLabel=deviceLabel,projectName=projectName,model=model,Completion=this};
    }
    public string id {get;set;}
    public string sessionId {get;set;}
    public string origin {get;set;}
    public string botId {get;set;}
    public string botName {get;set;}
    public string title {get;set;}
    public string outcome {get;set;}
    public bool restored {get;set;}
    public bool timeUnknown {get;set;}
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
    internal bool OnlinePeer(string id){
        if(String.IsNullOrEmpty(id) || id=="local")return false;
        var matches=hosts.Where(h=>h.id==id).Take(2).ToArray();
        return matches.Length==1 && !matches[0].isSelf && matches[0].online;
    }
    internal PulseSync WithRemote(SessionRecord[] extra,List<RecentDoneRecord> history){
        if(extra.Length==0 && history.Count==0)return this;
        var copy=(PulseSync)MemberwiseClone();
        var keys=new HashSet<string>(extra.Select(s=>s.Key));
        copy.sessions=sessions.Where(s=>!keys.Contains(s.Key)).Concat(extra).ToArray();
        if(history.Count>0){
            var seen=new HashSet<string>();
            copy.recentDone=recentDone.Concat(history).OrderByDescending(d=>d.endedAt)
                .Where(d=>String.IsNullOrWhiteSpace(d.sessionId) || seen.Add(SessionRecord.KeyFor(d.hostId,d.sessionId))).ToArray();
        }
        return copy;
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
    static string DeviceName(string raw){
        if(String.IsNullOrWhiteSpace(raw) || raw.Length>64 || raw.Any(Char.IsControl))return null;
        string name=System.Text.RegularExpressions.Regex.Replace(raw.Trim(),@"\s+"," ");
        if(name.EndsWith(".local",StringComparison.OrdinalIgnoreCase))name=name.Substring(0,name.Length-6).TrimEnd();
        return name.Length==0?null:name;
    }
    internal static void ResolveDevice(SessionRecord row,HostInfo[] hosts){
        row.deviceLabel=null;
        var matches=hosts.Where(h=>String.IsNullOrEmpty(row.hostId)?h.isSelf:h.id==row.hostId).ToArray();
        var host=matches.Length==1?matches[0]:null;
        if(host!=null)row.hostIsSelf=host.isSelf;
        if(host==null || hosts.Length<2 || String.IsNullOrWhiteSpace(host.id))return;
        string name=DeviceName(host.name);
        var cmp=StringComparer.OrdinalIgnoreCase;
        if(name==null || (!host.isSelf && name=="本机") ||
            hosts.Any(h=>cmp.Equals(h.id,name) || cmp.Equals(h.id,host.name.Trim()) ||
                (h!=host && cmp.Equals(DeviceName(h.name),name))))return;
        row.deviceLabel=name;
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
                object flag,sid;
                if(!card.TryGetValue("token",out flag) || !(flag is string) ||
                    !card.TryGetValue("id",out flag) || !(flag is string))return null;
                bool hasSid=card.TryGetValue("sessionId",out sid) && sid is string && !String.IsNullOrWhiteSpace((string)sid);
                if(!card.TryGetValue("verifiedSession",out flag) || !Object.Equals(flag,true) || !hasSid){
                    card["verifiedSession"]=false;
                    card["sessionId"]=null;
                }
            }
        }
        var frame=json.ConvertToType<PulseSync>(map);
        if(frame.at<=0 || frame.settings==null)return null;
        frame.settings.Normalize();
        for(int i=0;i<frame.sessions.Length;i++){
            var s=frame.sessions[i];
            if(String.IsNullOrWhiteSpace(s.id))return null;
            s.waitingKind=kinds[i];
            ResolveDevice(s,frame.hosts);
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

sealed class SessionGroup {
    internal string HostId;
    internal bool Remote {get{return HostId!=null;}}
    internal string Id {get{return HostId??Bot.id;}}
    internal BotInfo Bot;
    internal SessionRecord Main;
    internal SessionRecord MainTarget;
    internal readonly List<SessionRecord> Children=new List<SessionRecord>();
    internal IEnumerable<SessionRecord> Visible(bool collapsed){
        if(Main!=null)yield return Main;
        foreach(var s in Children)
            if(!collapsed || s.IsWaiting)yield return s;
    }
}

sealed class SessionGroups {
    internal readonly SessionGroup[] Bots;
    internal readonly SessionGroup[] Trees;
    internal readonly List<SessionRecord> Independent=new List<SessionRecord>();
    internal SessionGroups(PulseSync frame){
        Bots=frame.bots.Select(b=>new SessionGroup{Bot=b}).ToArray();
        // Keep host groups out of Bot ownership, parent routing and approval lookup.
        var remote=frame.sessions.Where(s=>!s.Local && !String.IsNullOrEmpty(s.hostId) && s.Active)
            .GroupBy(s=>s.hostId).Select(rows=>{
                var tree=new SessionGroup{HostId=rows.Key};
                tree.Children.AddRange(rows.OrderByDescending(s=>s.IsWaiting));
                return tree;
            });
        Trees=Bots.Concat(remote).ToArray();
        var byBot=Bots.ToDictionary(b=>b.Bot.id);
        var byMain=Bots.Where(b=>!String.IsNullOrEmpty(b.Bot.sessionId)).ToLookup(b=>b.Bot.sessionId);
        var byKey=frame.sessions.ToDictionary(s=>s.Key);
        var owners=new Dictionary<SessionRecord,SessionGroup>();
        foreach(var s in frame.sessions){
            if(!s.Local)continue;
            SessionGroup g;
            if(!String.IsNullOrEmpty(s.botId) && byBot.TryGetValue(s.botId,out g)){
                owners[s]=g;
                continue;
            }
            if(s.Local && s.origin=="bot_main"){
                g=byMain[s.id].FirstOrDefault();
                if(g!=null)owners[s]=g;
            }
        }
        // Resolve nested agents independently of input order, break parent cycles.
        foreach(var s in frame.sessions){
            if(!s.Local && !String.IsNullOrEmpty(s.hostId))continue;
            SessionGroup group;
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
        foreach(var g in Bots){
            string id=g.Bot.sessionId;
            if(String.IsNullOrWhiteSpace(id))continue;
            var matches=frame.sessions.Where(s=>s.id==id && (g.Main!=null && !g.Main.Local ?
                s.hostId==g.Main.hostId : s.Local)).ToArray();
            if(matches.Length==1 && (g.Main==null || matches[0]==g.Main) && matches[0].origin!="bot_work" &&
                matches[0].origin!="subagent" && (matches[0].botId==null || matches[0].botId==g.Bot.id))
                g.MainTarget=matches[0];
            else{
                // A missing or ambiguous remote origin must not produce a local session URI.
                bool local=matches.Length==0 && g.Main==null && g.Children.All(c=>c.Local);
                g.MainTarget=new SessionRecord{id=id,hostIsSelf=local};
            }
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
    internal SessionRecord[] History=new SessionRecord[0];
    internal RecentDoneRecord[] HistoryItems=new RecentDoneRecord[0];
    readonly HashSet<string> resumed=new HashSet<string>();
    void UpdateHistory(PulseSync frame){
        var self=frame.hosts.FirstOrDefault(h=>h.isSelf);
        string local=self==null?"local":self.id;
        Func<string,string> host=h=>String.IsNullOrEmpty(h) || h=="local"?local:h;
        var active=new HashSet<string>(jobs.Select(j=>SessionRecord.KeyFor(host(j.hostId),j.id)));
        var seen=new HashSet<string>();
        var rows=new List<SessionRecord>();
        var displayed=new HashSet<string>(History.Select(s=>s.Completion.id));
        resumed.IntersectWith(frame.recentDone.Select(d=>d.id));
        foreach(var d in frame.recentDone.OrderByDescending(d=>d.endedAt)){
            if(!String.IsNullOrWhiteSpace(d.sessionId)){
                string key=SessionRecord.KeyFor(host(d.hostId),d.sessionId);
                if(!seen.Add(key))continue;
                if(active.Contains(key)){
                    // A just-ended event can arrive ahead of the matching inactive snapshot.
                    if(displayed.Contains(d.id))resumed.Add(d.id);
                    continue;
                }
            }
            if(!String.IsNullOrEmpty(d.hostId)){
                var origin=frame.hosts.FirstOrDefault(h=>h.id==d.hostId);
                d.hostIsSelf=origin==null?(bool?)null:origin.isSelf;
            }
            if(!resumed.Contains(d.id))rows.Add(d.AsSession());
        }
        History=rows.ToArray();
        HistoryItems=History.Select(s=>s.Completion).ToArray();
    }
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
        RefreshApprovalFlags(NativeStdio.NowMs);
    }
    internal bool Acknowledge(ApprovalResult result){
        ApprovalCard card;
        if(!sent.TryGetValue(result.token,out card) || card.id!=result.id || confirmed.Contains(result.token))return false;
        if(result.ok)confirmed.Add(result.token);
        else sent.Remove(result.token);
        RefreshApprovalFlags(NativeStdio.NowMs);
        return true;
    }

    internal SessionRecord VerifiedSessionFor(ApprovalCard card){
        if(card==null || !card.verifiedSession || String.IsNullOrWhiteSpace(card.sessionId) ||
            Current==null || Current.sessions==null)return null;
        SessionRecord match=null;
        foreach(var s in Current.sessions){
            if(s==null || s.id!=card.sessionId)continue;
            if(!s.Local)continue;
            if(match!=null)return null;
            match=s;
        }
        return match;
    }
    internal bool IsVerifiedApproval(ApprovalCard card){
        return VerifiedSessionFor(card)!=null;
    }
    internal ApprovalCard VerifiedCardFor(SessionRecord row,long now){
        if(row==null || row.Ended || !row.Local || String.IsNullOrWhiteSpace(row.id) || Current==null)return null;
        ApprovalCard match=null;
        foreach(var card in Pending(now)){
            if(card==null || !card.verifiedSession || card.sessionId!=row.id)continue;
            var verified=VerifiedSessionFor(card);
            if(verified==null || verified.Key!=row.Key)continue;
            if(match!=null)return null;
            match=card;
        }
        return match;
    }
    internal SessionRecord FindSessionByKey(string key){
        if(String.IsNullOrEmpty(key) || Current==null || Current.sessions==null)return null;
        foreach(var s in Current.sessions)if(s!=null && s.Key==key)return s;
        return null;
    }
    internal SessionRecord ParentSessionFor(SessionRecord row){
        if(row==null || Current==null || Current.sessions==null)return null;
        var hosts=Current.hosts??new HostInfo[0];
        var self=hosts.FirstOrDefault(h=>h.isSelf);
        string local=self==null?"local":self.id;
        Func<string,string> normHost=h=>String.IsNullOrEmpty(h) || h=="local"?local:h;
        string rowHost=normHost(row.TargetHost);
        var byKey=new Dictionary<string,SessionRecord>(StringComparer.Ordinal);
        foreach(var s in Current.sessions){
            if(s==null || String.IsNullOrWhiteSpace(s.id))continue;
            byKey[SessionRecord.KeyFor(normHost(s.hostId),s.id)]=s;
        }
        var visited=new HashSet<string>(StringComparer.Ordinal);
        if(!String.IsNullOrWhiteSpace(row.id))visited.Add(SessionRecord.KeyFor(rowHost,row.id));
        string curParent=row.parentId;
        SessionRecord firstSubParent=null;
        while(!String.IsNullOrWhiteSpace(curParent)){
            string pKey=SessionRecord.KeyFor(rowHost,curParent);
            if(!visited.Add(pKey))break;
            SessionRecord parent;
            if(!byKey.TryGetValue(pKey,out parent))break;
            if(IsConfirmedTarget(parent) && Pulse.SessionUri(parent)!=null){
                if(parent.origin!="subagent")return parent;
                if(firstSubParent==null)firstSubParent=parent;
            }
            curParent=parent.parentId;
        }
        if(firstSubParent!=null)return firstSubParent;
        if(!String.IsNullOrWhiteSpace(row.botId) && Groups!=null && Groups.Bots!=null){
            var bg=Groups.Bots.FirstOrDefault(g=>g!=null && g.Bot!=null && g.Bot.id==row.botId);
            if(bg!=null && bg.MainTarget!=null && bg.MainTarget.id!=row.id &&
                bg.MainTarget.TargetLocal==row.TargetLocal &&
                (bg.MainTarget.TargetLocal || normHost(bg.MainTarget.TargetHost)==rowHost) &&
                Pulse.SessionUri(bg.MainTarget)!=null &&
                (IsConfirmedTarget(bg.MainTarget) || bg.MainTarget.TargetLocal)){
                return bg.MainTarget;
            }
        }
        return null;
    }
    void ApplyApprovalFlags(PulseSync frame,long now){
        if(frame==null || frame.sessions==null)return;
        var verifiedCounts=new Dictionary<string,int>(StringComparer.Ordinal);
        if(frame.approvals!=null){
            foreach(var c in frame.approvals){
                if(c==null || c.expiresAt<=now || !c.verifiedSession || String.IsNullOrEmpty(c.sessionId) ||
                    sent.ContainsKey(c.token))continue;
                int n;
                verifiedCounts.TryGetValue(c.sessionId,out n);
                verifiedCounts[c.sessionId]=n+1;
            }
        }
        var ids=frame.sessions.Where(s=>s.Local).ToLookup(s=>s.id);
        foreach(var s in frame.sessions){
            int count=0;
            bool ok=s.Local && verifiedCounts.TryGetValue(s.id,out count) && ids[s.id].Count()==1;
            s.HasApproval=ok;
            s.HasUniqueApproval=ok && count==1;
        }
    }
    void RefreshApprovalFlags(long now){
        if(Current!=null)ApplyApprovalFlags(Current,now);
    }

    internal bool Next(PulseSync frame,double t,long now){
        var o=frame.settings;
        var previous=jobs.ToDictionary(s=>s.Key);
        var tokens=new HashSet<string>(frame.approvals.Select(c=>c.token));
        foreach(string token in sent.Keys.Where(k=>!tokens.Contains(k) || sent[k].expiresAt<=now).ToArray()){
            sent.Remove(token);
            confirmed.Remove(token);
        }
        ApplyApprovalFlags(frame,now);
        Groups=new SessionGroups(frame);
        jobs=frame.sessions.Where(s=>s.Active).OrderByDescending(s=>s.IsWaiting).ToArray();
        int next=1;
        var used=new HashSet<int>(previous.Values.Select(s=>s.Number));
        foreach(var s in jobs){
            SessionRecord old;
            bool known=previous.TryGetValue(s.Key,out old);
            // SessionInfo has no wait timestamp. Only count time observed in this wait.
            if(s.IsWaiting){
                bool sameWait=known && old.IsWaiting && old.waitingKind==s.waitingKind &&
                    old.turnStartedAt==s.turnStartedAt && old.waitObservedAt.HasValue;
                s.waitObservedAt=sameWait?old.waitObservedAt:now;
            }else s.waitObservedAt=null;
            if(known)s.Number=old.Number;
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
        UpdateHistory(frame);
        gone=History.Where(s=>o.NotifyEnd && !s.Completion.restored && s.Completion.endedAt>now-1000L*o.CollapseSeconds).ToArray();
        bool sound=Current!=null && o.Sound && (ask || gone.Any(s=>!prior.Contains(s.id)));
        Current=frame;
        return sound;
    }
    internal SessionRecord[] OtherRows(bool ended){
        return (ended?History:jobs).Skip(1).ToArray();
    }
    internal bool IsConfirmedTarget(SessionRecord row){
        if(row==null || Current==null || Current.sessions==null)return false;
        string id=row.TargetId;
        if(String.IsNullOrWhiteSpace(id))return false;
        var hosts=Current.hosts??new HostInfo[0];
        var self=hosts.FirstOrDefault(h=>h.isSelf);
        string local=self==null?"local":self.id;
        Func<string,string> host=h=>String.IsNullOrEmpty(h) || h=="local"?local:h;
        bool rowLocal=row.TargetLocal || (!String.IsNullOrEmpty(row.TargetHost) && row.TargetHost==local);
        string targetHost=rowLocal?local:row.TargetHost;
        if(!rowLocal){
            if(String.IsNullOrEmpty(targetHost))return false;
            if(!Current.OnlinePeer(targetHost))return false;
            // Only locally observed departures still in the live history can stand in for an active row.
            if(row.Ended && row.Completion.snapshotEnd)
                return Current.settings.RemoteSessions && History.Any(h=>h.Completion==row.Completion);
        }
        foreach(var s in Current.sessions){
            if(s==null || s.id!=id)continue;
            bool sLocal=s.hostIsSelf??(String.IsNullOrEmpty(s.hostId) || s.hostId=="local" || s.hostId==local);
            if(sLocal!=rowLocal)continue;
            if(rowLocal || host(s.hostId)==targetHost)return true;
        }
        return false;
    }
    internal SessionRecord Pick(bool onlyAlerts,PulseOptions o,long now,out bool ended,bool retain=false){
        ended=false;
        if(Current==null)return null;
        if(gone.Length>0 && gone[gone.Length-1].Completion.endedAt<=now-1000L*o.CollapseSeconds)
            gone=gone.Where(s=>s.Completion.endedAt>now-1000L*o.CollapseSeconds).ToArray();
        if(jobs.Length>0 && (!onlyAlerts || (o.NotifyWaiting && Waiting>0)))return jobs[0];
        if(jobs.Length==0 && History.Length>0 && (gone.Length>0 || retain)){
            ended=true;return History[0];
        }
        return onlyAlerts || o.HideIdle?null:new SessionRecord{state="idle"};
    }
}
