using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

[assembly: System.Reflection.AssemblyVersion("1.5.1.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.5.1.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

sealed partial class SessionRecord {
    internal string AgentKey {
        get {
            if(state=="idle" && !Ended)return "kettu";
            if(String.IsNullOrWhiteSpace(agent))return "unknown";
            int split=agent.IndexOf('~');
            string raw=(split<0?agent:agent.Substring(0,split)).Trim().ToLowerInvariant();
            switch(raw){
                case "codex":return "codex";
                case "claude":case "claude-code":return "claude";
                case "gemini":return "gemini";
                case "antigravity":return "antigravity";
                case "cursor":return "cursor";
                case "copilot":case "github-copilot":case "githubcopilot":return "copilot";
                case "opencode":return "opencode";
                case "deepseek":return "deepseek";
                case "qwen":return "qwen";
                case "kimi":return "kimi";
                case "glm":case "zhipu":return "zhipu";
                case "minimax":return "minimax";
                case "grok":return "grok";
                case "cline":return "cline";
                case "devin":return "devin";
                default:return "unknown";
            }
        }
    }
    internal string AgentInitial {
        get {
            if(String.IsNullOrWhiteSpace(agent))return "?";
            int split=agent.IndexOf('~');
            string raw=(split<0?agent:agent.Substring(0,split)).Trim();
            return raw.Length==0?"?":raw.Substring(0,1).ToUpperInvariant();
        }
    }
    internal string Agent {
        get {
            switch(AgentKey){
                case "codex":return "Codex";
                case "claude":return "Claude";
                case "gemini":return "Gemini";
                case "antigravity":return "Antigravity";
                case "cursor":return "Cursor";
                case "copilot":return "Copilot";
                case "opencode":return "OpenCode";
                case "deepseek":return "DeepSeek";
                case "qwen":return "Qwen";
                case "kimi":return "Kimi";
                case "zhipu":return "GLM";
                case "minimax":return "MiniMax";
                case "grok":return "Grok";
                case "cline":return "Cline";
                case "devin":return "Devin";
                case "kettu":return "Kettu";
                default:return "Agent";
            }
        }
    }
    public bool HasPlan {get{return !Ended && plan!=null && plan.total>0 && plan.done>=0 && plan.done<plan.total;}}
    internal bool HasAnyPlan {get{return !Ended && plan!=null && plan.total>0 && plan.done>=0 && plan.done<=plan.total;}}
    internal bool IsBotSession {
        get{return !String.IsNullOrEmpty(botId) || origin=="bot_main" || origin=="bot_work";}
    }
    static readonly Regex Credential=new Regex(
        @"(?:^|[/ .:_-])(?:sk-|gh[pousr]_|github_pat_|bearer |xox[baprs]-|AKIA|AIza)",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal string ModelLabel(){
        if(String.IsNullOrWhiteSpace(model) || model.Length>80 || model.Any(Char.IsControl) ||
            model.Contains(@"\") || model.Contains("://") || model.Contains("@") || Credential.IsMatch(model))return null;
        int start=model.LastIndexOf('/')+1;
        if(start>0 && !Regex.IsMatch(model.Substring(0,start),@"\A(?:[\p{L}\p{Nd}_-][\p{L}\p{Nd}._ -]*(?::[\p{L}\p{Nd}._-]+)?/)+\z"))return null;
        string name=model.Substring(start).Trim();
        if(!Regex.IsMatch(name,@"\A[\p{L}\p{Nd}][\p{L}\p{Nd}._ -]*\z"))return null;
        return name;
    }
    internal long? Since(long now){
        if(Ended || !turnStartedAt.HasValue || turnStartedAt<=0 || turnStartedAt>now)return null;
        return turnStartedAt;
    }
    internal string Duration(long now){
        long? start=Since(now);
        if(!start.HasValue || start>now)return null;
        long seconds=(now-start.Value)/1000;
        return (IsWaiting?"等待约 ":"运行约 ")+(seconds>=3600 ? seconds/3600+" 小时 "+seconds/60%60+" 分" :
            seconds>=60 ? seconds/60+" 分 "+seconds%60+" 秒" : seconds+" 秒");
    }
    internal string ShortDuration(long now){
        long? start=Since(now);
        if(!start.HasValue || start>now)return null;
        return ShortElapsed(now-start.Value);
    }
    internal string CompactDuration(long now){
        if(!IsWaiting)return ShortDuration(now);
        if(!waitObservedAt.HasValue || waitObservedAt>now)return null;
        return "等 "+ShortElapsed(now-waitObservedAt.Value);
    }
    static string ShortElapsed(long milliseconds){
        long seconds=milliseconds/1000;
        return seconds>=3600 ? seconds/3600+"h "+seconds/60%60+"m" :
            seconds>=60 ? seconds/60+"m" : seconds+"s";
    }
    internal string StateLabel {
        get {
            if(Ended)return Completion.Label;
            if(state=="sign_in")return "需要登录";
            if(NeedsAuthorization)return "等待授权";
            if(IsWaiting) switch(waitingKind ?? state) {
                case "sign_in":return "需要登录";
                case "summary":return "待处理";
                case "setup":return "需要设置";
                case "question":case "elicitation":return "等待回答";
                case "plan":return "确认计划";
                case "decision":case "step":return "等待选择";
                default:return "需要确认";
            }
            switch(phase) {
                case "starting":return "正在启动";
                case "think":return "思考中";
                case "read":return "读取中";
                case "edit":return "编辑中";
                case "fetch":case "search":return "检索中";
                case "write":return "回复中";
                case "compact":return "整理上下文";
                default:return "执行中";
            }
        }
    }
}
sealed class ToastNotice {
    internal bool Remote;
    internal string Kind, Title, Body;
    internal int Priority;
    internal double Started, DurationMs, RemainingMs;
    internal bool Paused;
    internal static int PriorityOf(string kind){
        return kind=="error"?3:kind=="limit"?2:1;
    }
    internal static double DurationOf(string kind){
        return kind=="error"?6000:kind=="limit"?4000:2000;
    }
}

static class UiFonts {
    static readonly HashSet<string> Installed=new HashSet<string>(
        Fonts.SystemFontFamilies.Select(f=>f.Source),StringComparer.OrdinalIgnoreCase);
    internal static readonly bool HasSegoeVar=Installed.Contains("Segoe UI Variable Text");
    internal static readonly bool HasNoto=Installed.Contains("Noto Sans SC");
    internal static readonly FontFamily UiFamily=new FontFamily(
        (HasSegoeVar?"Segoe UI Variable Text, ":"")+"Segoe UI, Microsoft YaHei UI"+
        (HasNoto?", Noto Sans SC":""));
    internal static readonly FontFamily MonoFamily=new FontFamily(
        (Installed.Contains("Cascadia Mono")?"Cascadia Mono, ":Installed.Contains("Cascadia Code")?"Cascadia Code, ":"")+"Consolas");
    internal static readonly FontWeight MediumWeight=HasSegoeVar || HasNoto?FontWeights.Medium:FontWeights.SemiBold;
    internal static readonly Typeface Regular=new Typeface(UiFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
    internal static readonly Typeface Medium=new Typeface(UiFamily,FontStyles.Normal,MediumWeight,FontStretches.Normal);
    internal static readonly Typeface SemiBold=new Typeface(UiFamily,FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
    internal static readonly Typeface Bold=new Typeface(UiFamily,FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
    internal static readonly Typeface Mono=new Typeface(MonoFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
    internal static readonly Typeface MonoMedium=new Typeface(MonoFamily,FontStyles.Normal,MediumWeight,FontStretches.Normal);
}

partial class Capsule : FrameworkElement {
    internal bool LocalTitles=true;
    internal bool TitlesVisible {get{return options.ShowTitles && LocalTitles;}}
    internal string VisibleTitle(SessionRecord entry){
        return expanded && TitlesVisible?SessionTitles.Clean(entry.title):null;
    }
    public SessionRecord job;
    public SessionRecord[] others=new SessionRecord[0];
    public SessionGroups groups;
    public RecentDoneRecord[] recentDone=new RecentDoneRecord[0];
    public ApprovalCard currentApproval;
    public PulseOptions options=new PulseOptions();
    public bool expanded, demo, notch, approvalOpen, explicitPinned, dwellActive;
    public bool waitFeedbackMode, waitFeedbackAuth;
    public string waitFeedbackHeaderTitle;
    public bool ended {get{return job!=null && job.Ended;}}
    public int active, waiting, removed, approvalCount, approvalIndex, approvalTotal, toastQueued;
    internal readonly HashSet<string> collapsedBots=new HashSet<string>(StringComparer.Ordinal);
    internal readonly HashSet<string> collapsedHistoryBots=new HashSet<string>(StringComparer.Ordinal);
    internal bool doneExpanded;
    readonly HashSet<string> collapsedHosts=new HashSet<string>(StringComparer.Ordinal);
    readonly HashSet<string> collapsedHistoryHosts=new HashSet<string>(StringComparer.Ordinal);
    internal void ToggleHost(string id,bool history){
        var set=history?collapsedHistoryHosts:collapsedHosts;
        if(!set.Add(id))set.Remove(id);
        ReconcileSelection();
    }
    bool Folded(SessionGroup g){return g.Remote?collapsedHosts.Contains(g.HostId):collapsedBots.Contains(g.Bot.id);}
    bool Folded(HistoryEntry e){return e.HostId!=null?collapsedHistoryHosts.Contains(e.HostId):collapsedHistoryBots.Contains(e.BotId);}
    string selectedKey;
    internal string RowIdentity(int index){
        if(!expanded || approvalOpen || index<0 || index>=VisibleRowCount)return null;
        SessionRecord session;
        if(HistoryOnly && HasHistoryGroups)session=HistoryFlatRows(HistoryOnlyEntries())[index];
        else if(HasStructuredGroups && !IsSingleExpanded){
            EnsureStructuredLayout();
            if(index>=structuredRows.Count)return null;
            session=structuredRows[index];
        }else session=Row(index);
        return (demo?"demo:":"row:")+session.Key;
    }
    internal int selectedIndex {
        get{
            if(selectedKey!=null)
                for(int i=0;i<VisibleRowCount;i++)if(RowIdentity(i)==selectedKey)return i;
            return -1;
        }
        set{selectedKey=RowIdentity(value);}
    }
    internal void ReconcileSelection(){
        if(selectedIndex<0)selectedKey=null;
    }
    public string inlineWhisperKind, inlineWhisperText;
    public double approvalDrawerHeight=260;
    public ToastNotice activeToast;
    public Point? hoverPoint;
    public double tick;
    public long now;

    // V27 size tier metrics (small / normal / large)
    internal int SizeTier {
        get{
            if(options==null)return 1;
            if(options.Size=="small")return 0;
            if(options.Size=="large")return 2;
            return 1;
        }
    }
    internal double SizeScale {get{return SizeTier==0?0.92:SizeTier==2?1.08:1.0;}}
    internal double CompactW {get{return SizeTier==0?232:SizeTier==2?280:252;}}
    internal double CompactH {get{return SizeTier==0?28:SizeTier==2?36:32;}}
    internal double ExpandedW {get{return SizeTier==0?364:SizeTier==2?420:396;}}
    internal double Pad {get{return SizeTier==0?14:SizeTier==2?18:16;}}
    internal double SlotW {get{return 24;}}
    internal double SlotCx {get{return Pad+SlotW/2.0;}}
    internal double TextX {get{return Pad+SlotW+10;}}
    internal double RightX {get{return CardWidth-Pad;}}
    internal double TitleSize {get{return SizeTier==0?12:SizeTier==2?14:13;}}
    internal double SubSize {get{return SizeTier==0?10.5:SizeTier==2?12.5:11.5;}}

    internal const int Rail=16, Header=40, ApprovalHeader=44, Section=20, RowTwoLine=52, RowOneLine=34, MoreRowHeight=32, GrownHeight=76, CompactHeight=32, SingleCardHeight=100, MaxRows=6;
    internal const double ExpandedWidth=396, GrownWidth=380, CompactWidth=252, ApprovalWidth=396, WaitBtnWidth=62;

    public bool IsGrown {get{return !expanded && !approvalOpen && activeToast!=null && (revealToast || (appearance.Mode!=PulseMode.Minimal && activeToast.Kind!="done" && activeToast.Kind!="ended"));}}
    public int TotalRows {get{return job==null || job.state=="idle"?0:1+others.Length;}}
    internal bool HistoryOnly {get{return ended && !demo;}}
    const int RecentLimit=3;
    double ListRowHeight {get{return CompactRows?RowOneLine:HistoryOnly?40:RowTwoLine;}}
    double HistoryTailHeight {
        get{
            if(HistoryOnly)return !doneExpanded && TotalRows>RecentLimit?36:0;
            if(DoneItems.Length==0)return 0;
            if(!doneExpanded)return 44;
            return 44+6+MeasureHistoryEntriesHeight(BuildHistoryEntries(DoneItems.Select(d=>d.AsSession())),RowOneLine,32);
        }
    }
    public int VisibleRowCount {
        get{
            if(HistoryOnly){
                var entries=HistoryOnlyEntries();
                return entries.Any(e=>e.IsGroup)?HistoryFlatRows(entries).Count:(doneExpanded?TotalRows:Math.Min(RecentLimit,TotalRows));
            }
            if(HasStructuredGroups && !IsSingleExpanded){
                EnsureStructuredLayout();
                return structuredRows.Count;
            }
            return demo?Math.Min(MaxRows,TotalRows):TotalRows;
        }
    }
    public int OverflowCount {get{return demo?Math.Max(0,TotalRows-MaxRows):0;}}
    public bool CompactRows {
        get{
            if(HistoryOnly)return doneExpanded && TotalRows>4;
            if(!HasStructuredGroups)return TotalRows>4;
            // Folding a group must never resize unrelated rows. The viewport scrolls.
            return groups.Independent.Count(s=>s.Active)>4;
        }
    }
    double ChildCardX {get{return SlotCx+12;}}
    const double ChildIconOffset=16,ChildTextOffset=32,ChildIconSize=16,ChildGap=5;
    static double ChildHeight(bool compact,bool waiting){return compact?RowOneLine:waiting?54:46;}
    static double SoloHeight(bool compact){return compact?RowOneLine:50;}

    internal bool HasActiveGroup(SessionGroup g){
        if(g==null || (!g.Remote && g.Bot==null))return false;
        if(g.Main!=null && g.Main.Active)return true;
        return g.Children.Any(c=>c.Active);
    }
    internal bool HasStructuredGroups {
        get{return !ended && !demo && groups!=null && groups.Trees.Any(HasActiveGroup);}
    }
    internal RecentDoneRecord[] DoneItems {
        get{return recentDone!=null && recentDone.Length>0?recentDone:new RecentDoneRecord[0];}
    }
    internal int ActiveGroupSessionCount {
        get{
            if(!HasStructuredGroups)return TotalRows;
            int n=0;
            foreach(var g in groups.Trees){
                if(!HasActiveGroup(g))continue;
                int ch=g.Children.Count(c=>c.Active);
                n+=ch+(g.MainTarget!=null || (g.Main!=null && g.Main.Active)?1:0);
            }
            n+=groups.Independent.Count(s=>s.Active);
            return n;
        }
    }
    public bool IsSingleExpanded {
        get{
            if(!expanded || approvalOpen || demo || HistoryOnly || approvalCount>0)return false;
            if(HasStructuredGroups)return ActiveGroupSessionCount==1 && !groups.Trees.Any(g=>g.Children.Any(c=>c.Active)) && DoneItems.Length==0 && waiting==0;
            return TotalRows==1 && DoneItems.Length==0;
        }
    }
    public bool ShowGroups {
        get{
            if(HistoryOnly || HasStructuredGroups || VisibleRowCount<=1)return false;
            string first=Group(Row(0));
            for(int i=1;i<VisibleRowCount;i++)
                if(Group(Row(i))!=first)return true;
            return false;
        }
    }
    internal SessionRecord Row(int index){return index==0?job:others[index-1];}
    static string Group(SessionRecord entry){
        return entry.Ended?"已结束":entry.IsWaiting?"待处理":entry.state=="idle"?"空闲":"运行中";
    }
    internal string Summary {
        get{
            if(ended)return removed+" 已结束";
            if(waiting==0)return active==0?"Kettu Pulse":active+" 运行";
            return waiting+" 待处理"+(active==0?"":" · "+active+" 运行");
        }
    }
    static string Identity(SessionRecord entry){
        return entry.Agent+(entry.Number>0?"  #"+entry.Number:"");
    }
    internal string Heading(SessionRecord entry){
        string title=VisibleTitle(entry);
        if(title==null)return Identity(entry);
        return entry.Number==0?title:"#"+entry.Number+"  "+title;
    }
    internal string CleanTitleOrAgent(SessionRecord entry){
        string title=TitlesVisible?SessionTitles.Clean(entry.title):null;
        if(!String.IsNullOrEmpty(title))return title;
        return Identity(entry);
    }
    internal string BotDisplayName(BotInfo bot,int index){
        if(!TitlesVisible)return index<=0?"Bot":"Bot "+(index+1);
        string name=bot==null?null:SessionTitles.Clean(bot.name);
        return String.IsNullOrEmpty(name)?"Bot":name;
    }
    internal string BotNameForSession(SessionRecord entry){
        if(entry==null || groups==null || groups.Bots==null)return null;
        for(int i=0;i<groups.Bots.Length;i++){
            var g=groups.Bots[i];
            if(g.Main==entry || g.Children.Contains(entry) ||
                (!String.IsNullOrEmpty(entry.botId) && g.Bot!=null && g.Bot.id==entry.botId))
                return BotDisplayName(g.Bot,i);
        }
        return null;
    }
    internal string Subtitle(SessionRecord entry){
        if(!expanded || !TitlesVisible)return null;
        if(options.ShowPlan && entry.plan!=null){
            string step=SessionTitles.Clean(entry.plan.step);
            if(step!=null)return step;
        }
        return options.Preview?SessionTitles.Clean(entry.preview):null;
    }
    internal static string LocalizeOutcome(string raw,string kind){
        if(String.IsNullOrEmpty(raw))return kind=="error"?"请在 Kettu 查看详细输出":kind=="limit"?"当前周期余量偏低":"";
        switch(raw.Trim().ToLowerInvariant()){
            case "end_turn":return "正常结束";
            case "cancelled":case "canceled":return "已取消";
            case "failed":case "error":return "出错停下了";
            case "max_tokens":return "达到令牌上限";
            case "max_turn_requests":return "达到请求上限";
            case "refusal":return "模型拒绝";
            default:return raw;
        }
    }
    internal bool ToggleBotCollapse(string botId){
        if(String.IsNullOrEmpty(botId))return false;
        if(!collapsedBots.Add(botId))collapsedBots.Remove(botId);
        return true;
    }
    internal bool ToggleHistoryBotCollapse(string botId){
        if(String.IsNullOrEmpty(botId))return false;
        if(!collapsedHistoryBots.Add(botId))collapsedHistoryBots.Remove(botId);
        ReconcileSelection();
        return true;
    }

    internal sealed class HistoryEntry {
        internal bool IsGroup;
        internal string HostId;
        internal string BotId;
        internal BotInfo Bot;
        internal string BotName;
        internal int BotIndex;
        internal SessionRecord Main;
        internal SessionRecord MainTarget;
        internal readonly List<SessionRecord> Children=new List<SessionRecord>();
        internal SessionRecord Solo;
    }
    internal string HistoryBotDisplayName(HistoryEntry entry){
        if(entry==null)return "Bot";
        if(!TitlesVisible)return entry.BotIndex<=0?"Bot":"Bot "+(entry.BotIndex+1);
        string name=entry.Bot!=null?SessionTitles.Clean(entry.Bot.name):null;
        if(String.IsNullOrEmpty(name))name=SessionTitles.Clean(entry.BotName);
        return String.IsNullOrEmpty(name)?"Bot":name;
    }
    List<HistoryEntry> BuildHistoryEntries(IEnumerable<SessionRecord> rows){
        var list=new List<HistoryEntry>();
        if(rows==null)return list;
        var knownBots=new Dictionary<string,SessionGroup>(StringComparer.Ordinal);
        var botIndices=new Dictionary<string,int>(StringComparer.Ordinal);
        var byMainSession=new Dictionary<string,SessionGroup>(StringComparer.Ordinal);
        var ambiguousMain=new HashSet<string>(StringComparer.Ordinal);
        if(groups!=null && groups.Bots!=null){
            for(int i=0;i<groups.Bots.Length;i++){
                var g=groups.Bots[i];
                if(g==null || g.Bot==null || String.IsNullOrEmpty(g.Bot.id))continue;
                knownBots[g.Bot.id]=g;
                botIndices[g.Bot.id]=i;
                if(!String.IsNullOrEmpty(g.Bot.sessionId)){
                    if(byMainSession.ContainsKey(g.Bot.sessionId))ambiguousMain.Add(g.Bot.sessionId);
                    else byMainSession[g.Bot.sessionId]=g;
                }
            }
        }
        int nextFallbackIdx=knownBots.Count;
        var hosts=new Dictionary<string,HistoryEntry>(StringComparer.Ordinal);
        var grouped=new Dictionary<string,HistoryEntry>(StringComparer.Ordinal);
        foreach(var row in rows){
            if(row==null || !row.Ended || row.Completion==null)continue;
            var rec=row.Completion;
            if(!row.TargetLocal && rec.snapshotEnd && !String.IsNullOrEmpty(row.TargetHost)){
                HistoryEntry host;
                if(!hosts.TryGetValue(row.TargetHost,out host)){
                    host=new HistoryEntry{IsGroup=true,HostId=row.TargetHost};
                    hosts.Add(row.TargetHost,host);
                    list.Add(host);
                }
                host.Children.Add(row);
                continue;
            }
            SessionGroup bg=null;
            string botId=null;
            if(row.TargetLocal && !String.IsNullOrEmpty(rec.botId)){
                if(knownBots.TryGetValue(rec.botId,out bg))botId=bg.Bot.id;
                else if(!String.IsNullOrEmpty(rec.botName))botId=rec.botId;
            }
            if(botId==null && row.TargetLocal && !String.IsNullOrEmpty(rec.sessionId) &&
                (rec.origin=="bot_main" || String.IsNullOrEmpty(rec.origin)) &&
                !ambiguousMain.Contains(rec.sessionId) && byMainSession.TryGetValue(rec.sessionId,out bg)){
                botId=bg.Bot.id;
            }
            if(botId==null){
                list.Add(new HistoryEntry{Solo=row});
                continue;
            }
            HistoryEntry entry;
            if(!grouped.TryGetValue(botId,out entry)){
                int idx;
                if(!botIndices.TryGetValue(botId,out idx))idx=nextFallbackIdx++;
                entry=new HistoryEntry{
                    IsGroup=true,
                    BotId=botId,
                    Bot=bg!=null?bg.Bot:null,
                    BotName=rec.botName,
                    BotIndex=idx,
                    MainTarget=bg!=null?bg.MainTarget:null
                };
                grouped[botId]=entry;
                list.Add(entry);
            }
            if(String.IsNullOrEmpty(entry.BotName) && !String.IsNullOrEmpty(rec.botName))entry.BotName=rec.botName;
            bool isMain=rec.origin=="bot_main" ||
                (String.IsNullOrEmpty(rec.origin) && row.TargetLocal && bg!=null && bg.Bot!=null &&
                !String.IsNullOrEmpty(bg.Bot.sessionId) && rec.sessionId==bg.Bot.sessionId);
            if(isMain && entry.Main==null){
                entry.Main=row;
                entry.MainTarget=row;
            }else{
                entry.Children.Add(row);
            }
        }
        return list;
    }
    IEnumerable<SessionRecord> HistorySliceRows(){
        int count=doneExpanded?TotalRows:Math.Min(RecentLimit,TotalRows);
        for(int i=0;i<count;i++)yield return Row(i);
    }
    List<HistoryEntry> HistoryOnlyEntries(){
        return HistoryOnly?BuildHistoryEntries(HistorySliceRows()):new List<HistoryEntry>();
    }
    bool HasHistoryGroups {
        get{return HistoryOnly && HistoryOnlyEntries().Any(e=>e.IsGroup);}
    }
    List<SessionRecord> HistoryFlatRows(List<HistoryEntry> entries){
        var rows=new List<SessionRecord>();
        foreach(var e in entries){
            if(!e.IsGroup){rows.Add(e.Solo);continue;}
            if(e.MainTarget!=null)rows.Add(e.MainTarget);
            if(!Folded(e))
                foreach(var c in e.Children)rows.Add(c);
        }
        return rows;
    }
    double MeasureHistoryEntriesHeight(List<HistoryEntry> entries,double rowH,double childH){
        double h=0;
        for(int i=0;i<entries.Count;i++){
            var e=entries[i];
            if(i>0 && (e.IsGroup || entries[i-1].IsGroup))h+=4;
            if(!e.IsGroup){
                h+=rowH;
                continue;
            }
            h+=rowH;
            if(e.Children.Count>0 && !Folded(e)){
                h+=2;
                for(int ci=0;ci<e.Children.Count;ci++){
                    h+=childH;
                    if(ci<e.Children.Count-1)h+=ChildGap;
                }
                h+=4;
            }
        }
        return h;
    }

    // Dynamic layout model for V27 Multi-Session & Single-Session hit testing
    sealed class LayoutItem {
        internal string Kind; // "bot_header", "bot_child", "solo", "done_toggle", "more"
        internal Rect Bounds;
        internal Rect ActionRect;
        internal string BotId,HostId;
        internal SessionRecord Session;
        internal int FlatIndex=-1;
        internal bool Waiting;
    }
    readonly List<SessionRecord> structuredRows=new List<SessionRecord>();
    readonly List<LayoutItem> structuredItems=new List<LayoutItem>();
    SessionGroups renderedGroups;
    RecentDoneRecord[] renderedHistory;
    SessionRecord renderedHistoryJob;
    SessionRecord[] renderedHistoryOthers;
    readonly List<LayoutItem> lastItems=new List<LayoutItem>();
    Rect lastCollapseRect=Rect.Empty, lastApprovalSummaryRect=Rect.Empty, lastDoneToggleRect=Rect.Empty;
    double cachedWaitDpi;
    readonly Dictionary<string,double> waitWidthCache=new Dictionary<string,double>(StringComparer.Ordinal);
    double WaitButtonWidth(string label){
        string key=label??"";
        double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if(Math.Abs(dpi-cachedWaitDpi)>0.001){waitWidthCache.Clear();cachedWaitDpi=dpi;}
        double w;
        if(!waitWidthCache.TryGetValue(key,out w)){
            var ft=FormatSemiBold(key,11.5,"261708");
            w=Math.Max(WaitBtnWidth,Math.Ceiling(ft.Width)+20);
            waitWidthCache[key]=w;
        }
        return w;
    }
    void EnsureStructuredLayout(){
        structuredItems.Clear();
        structuredRows.Clear();
        if(!HasStructuredGroups || IsSingleExpanded || groups==null)return;
        bool compact=CompactRows;
        double y=Header+4;
        if(!String.IsNullOrEmpty(inlineWhisperText))y+=30;
        int botRendered=0;
        if(groups.Trees!=null){
            for(int bi=0;bi<groups.Trees.Length;bi++){
                var g=groups.Trees[bi];
                if(!HasActiveGroup(g))continue;
                if(botRendered>0)y+=6;
                botRendered++;
                bool folded=Folded(g);
                int totalKids=g.Children.Count(c=>c.Active);
                var kids=OrderedChildren(g,folded);
                bool mainWaiting=g.Main!=null && g.Main.Active && g.Main.IsWaiting;
                double hMidY=y+22;
                var arrow=totalKids>0?(mainWaiting && !demo?new Rect(RightX-20,y,28,44):new Rect(RightX-26,y,34,44)):Rect.Empty;
                Rect mainActRect=Rect.Empty;
                if(mainWaiting && !demo){
                    double btnRight=totalKids>0?arrow.Left-4:RightX;
                    double bw=WaitButtonWidth(WaitButtonLabel(g.Main));
                    mainActRect=new Rect(btnRight-bw,hMidY-13,bw,26);
                }
                double mainRight=!mainActRect.IsEmpty?mainActRect.Left-4:(totalKids>0?arrow.Left:RightX+8);
                var mainText=new Rect(TextX-4,y,Math.Max(0,mainRight-(TextX-4)),44);
                if(g.Remote)structuredItems.Add(new LayoutItem{Kind="rhost",Bounds=new Rect(Pad-8,y,CardWidth-(Pad-8)*2,44),HostId=g.HostId});
                else if(totalKids>0)structuredItems.Add(new LayoutItem{Kind="bot_header",Bounds=arrow,BotId=g.Id});
                var mainSession=mainWaiting?g.Main:g.MainTarget;
                if(mainSession!=null || !mainActRect.IsEmpty){
                    structuredItems.Add(new LayoutItem{
                        Kind="bot_main",
                        Bounds=g.MainTarget!=null || mainWaiting?mainText:Rect.Empty,
                        ActionRect=mainActRect,
                        BotId=g.Id,
                        Session=mainSession??g.MainTarget,
                        Waiting=mainWaiting
                    });
                }
                y+=44;
                if(kids.Count>0){
                    y+=2;
                    double childCardLeft=ChildCardX;
                    for(int ci=0;ci<kids.Count;ci++){
                        var child=kids[ci];
                        bool isWait=child.IsWaiting;
                        double ch=ChildHeight(compact && !g.Remote,isWait);
                        var cRect=new Rect(childCardLeft,y,RightX+8-childCardLeft,ch);
                        double cMidY=y+ch/2.0;
                        Rect actRect=Rect.Empty;
                        if(isWait && !demo){
                            double bw=WaitButtonWidth(WaitButtonLabel(child));
                            actRect=new Rect(RightX-bw,cMidY-13,bw,26);
                        }
                        structuredItems.Add(new LayoutItem{
                            Kind="bot_child",Bounds=cRect,ActionRect=actRect,Session=child,
                            FlatIndex=structuredRows.Count,Waiting=isWait
                        });
                        structuredRows.Add(child);
                        y+=ch+(ci<kids.Count-1?ChildGap:0);
                    }
                    y+=6;
                }
            }
        }
        var solos=groups.Independent.Where(s=>s.Active).ToList();
        if(solos.Count>0){
            if(botRendered>0)y+=4;
            for(int si=0;si<solos.Count;si++){
                var s=solos[si];
                double sh=SoloHeight(compact);
                var sRect=new Rect(Pad-8,y,CardWidth-(Pad-8)*2,sh);
                double midY=y+sh/2.0;
                Rect actRect=Rect.Empty;
                if(s.IsWaiting && !demo){
                    double bw=WaitButtonWidth(WaitButtonLabel(s));
                    actRect=new Rect(RightX-bw,midY-13,bw,26);
                }
                structuredItems.Add(new LayoutItem{
                    Kind="solo",Bounds=sRect,ActionRect=actRect,Session=s,
                    FlatIndex=structuredRows.Count,Waiting=s.IsWaiting
                });
                structuredRows.Add(s);
                y+=sh+(si<solos.Count-1?4:0);
            }
        }
    }

    double MeasureStructuredMultiHeight(){
        bool compact=CompactRows;
        double y=Header+4;
        if(!String.IsNullOrEmpty(inlineWhisperText))y+=30;
        int botCount=0;
        if(groups!=null && groups.Trees!=null){
            foreach(var g in groups.Trees){
                if(!HasActiveGroup(g))continue;
                if(botCount>0)y+=6;
                botCount++;
                y+=44; // bot header
                bool folded=Folded(g);
                var kids=OrderedChildren(g,folded);
                if(kids.Count>0){
                    y+=2;
                    for(int i=0;i<kids.Count;i++){
                        y+=ChildHeight(compact && !g.Remote,kids[i].IsWaiting);
                        if(i<kids.Count-1)y+=ChildGap;
                    }
                    y+=6;
                }
            }
        }
        var solos=groups!=null?groups.Independent.Where(s=>s.Active).ToList():new List<SessionRecord>();
        if(solos.Count>0){
            if(botCount>0)y+=4;
            for(int i=0;i<solos.Count;i++){
                y+=SoloHeight(compact);
                if(i<solos.Count-1)y+=4;
            }
        }
        y+=HistoryTailHeight;
        return y+BottomPad;
    }
    List<SessionRecord> OrderedChildren(SessionGroup g,bool folded){
        var list=new List<SessionRecord>();
        foreach(var c in g.Children){
            if(!c.Active)continue;
            if(!folded || c.IsWaiting)list.Add(c);
        }
        return list.OrderByDescending(c=>c.IsWaiting).ToList();
    }
    double MeasureSingleHeight(){
        double wy=String.IsNullOrEmpty(inlineWhisperText)?0:30;
        double h=wy+84; // top bar + step row + bottom pad
        if(options.ShowPlan && job!=null && job.HasAnyPlan && !(job.NeedsAuthorization && !demo))h+=14;
        return h;
    }

    public double CardWidth {
        get{
            if(approvalOpen)return ExpandedW;
            if(!expanded)return IsGrown?GrownWidth:CompactW;
            return ExpandedW;
        }
    }
    internal const double MaxExpandedHeight=480, BottomPad=10, FooterHeight=44;
    internal double listHeightLimit=MaxExpandedHeight;
    internal double scrollOffset {get;private set;}
    internal double ContentHeight {get;private set;}
    internal double ViewportHeight {get;private set;}
    internal double MaxScroll {get{return Math.Max(0,ContentHeight-ViewportHeight);}}
    internal bool CanScroll {get{return MaxScroll>0;}}
    bool structuredView,historyView;
    internal void ScrollBy(double dy){
        scrollOffset=Math.Max(0,Math.Min(MaxScroll,scrollOffset+dy));
        InvalidateVisual();
    }
    public double CardHeight {
        get{
            double full=FullHeight;
            bool list=expanded && !approvalOpen && !IsSingleExpanded;
            bool structured=list && HasStructuredGroups;
            if(!list || structured!=structuredView || historyView!=HistoryOnly)scrollOffset=0;
            historyView=HistoryOnly;
            structuredView=structured;
            if(list)full+=FooterHeight;
            double height=list?Math.Min(full,Math.Min(MaxExpandedHeight,listHeightLimit)):full;
            // At the bottom of a long history, align the first visible row with the header.
            if(list && HistoryOnly && !HasHistoryGroups && full>height && height>Header+FooterHeight+BottomPad+HistoryTailHeight+ListRowHeight)
                height-=(height-Header-FooterHeight-BottomPad-HistoryTailHeight)%ListRowHeight;
            ContentHeight=list?Math.Max(0,full-Header-BottomPad-FooterHeight):0;
            ViewportHeight=list?Math.Max(0,height-Header-BottomPad-FooterHeight):0;
            scrollOffset=Math.Min(scrollOffset,MaxScroll);
            return height;
        }
    }
    // Layout stays in content coordinates. Translate once for painting and once for pointer tests.
    bool InViewport(Point pt){
        return expanded && !approvalOpen && (IsSingleExpanded ||
            (pt.Y>=Header && pt.Y<Header+ViewportHeight));
    }
    Point ContentPoint(Point pt){return new Point(pt.X,pt.Y+scrollOffset);}
    Rect ViewRect(Rect r){
        if(r.IsEmpty || !expanded || approvalOpen)return Rect.Empty;
        if(IsSingleExpanded)return r;
        r.Offset(0,-scrollOffset);
        r.Intersect(new Rect(0,Header,CardWidth,ViewportHeight));
        return r.Height>0?r:Rect.Empty;
    }
    bool ListHover(Rect r){
        return hoverPoint.HasValue && InViewport(hoverPoint.Value) && r.Contains(ContentPoint(hoverPoint.Value));
    }
    double FullHeight {
        get{
            if(!expanded && !approvalOpen)return IsGrown?GrownHeight:CompactH;
            if(approvalOpen)return ApprovalHeader+Math.Max(70,approvalDrawerHeight);
            if(IsSingleExpanded)return MeasureSingleHeight();
            if(HasStructuredGroups)return MeasureStructuredMultiHeight();
            double whisperH=String.IsNullOrEmpty(inlineWhisperText)?0:30;
            if(TotalRows==0 && DoneItems.Length==0)return Header+52+whisperH;
            if(HistoryOnly){
                var entries=HistoryOnlyEntries();
                return Header+2+whisperH+MeasureHistoryEntriesHeight(entries,ListRowHeight,CompactRows?32:34)+HistoryTailHeight+BottomPad;
            }
            int sections=0;
            if(ShowGroups){
                sections=1;
                for(int i=1;i<VisibleRowCount;i++)
                    if(Group(Row(i))!=Group(Row(i-1)))sections++;
            }
            double rowH=ListRowHeight;
            double moreH=OverflowCount>0?MoreRowHeight+4:0;
            double doneH=HistoryTailHeight;
            return Header+2+whisperH+sections*Section+VisibleRowCount*rowH+moreH+doneH+BottomPad;
        }
    }
    internal bool ShowApprovalTrigger {get{return (expanded || approvalOpen) && !demo && approvalCount>0;}}
    internal bool ShowHeaderTools {get{return false;}}
    internal bool ShowOverflowFooter {get{return expanded && !approvalOpen && !HasStructuredGroups && OverflowCount>0;}}

    internal Rect CollapseButtonRect {
        get{
            if(!expanded || approvalOpen)return Rect.Empty;
            if(IsSingleExpanded){
                double wy=String.IsNullOrEmpty(inlineWhisperText)?0:30;
                return new Rect(RightX-44,wy+10,48,24);
            }
            return new Rect(RightX-44,(Header-24)/2.0,48,24);
        }
    }
    bool HasListFooter {get{return expanded && !approvalOpen && !IsSingleExpanded;}}
    internal double FooterTop {get{return Header+ViewportHeight+BottomPad;}}
    internal Rect OpenKettuRect {get{return HasListFooter?new Rect(RightX-90,FooterTop+6,96,28):Rect.Empty;}}
    internal Rect PinButtonRect {get{return Rect.Empty;}}
    internal Rect ApprovalButtonRect {
        get{
            if(!ShowApprovalTrigger || approvalOpen)return Rect.Empty;
            if(!lastApprovalSummaryRect.IsEmpty)return lastApprovalSummaryRect;
            return new Rect(Pad-4,(Header-24)/2.0,96,24);
        }
    }
    public bool HitCollapseButton(Point pt){
        if(!expanded || approvalOpen)return false;
        var r=!lastCollapseRect.IsEmpty?lastCollapseRect:CollapseButtonRect;
        return !r.IsEmpty && r.Contains(pt);
    }
    public bool HitApprovalButton(Point pt){
        return expanded && !approvalOpen && !demo && approvalCount>0 && ApprovalButtonRect.Contains(pt);
    }
    public bool HitPinButton(Point pt){return false;}
    public bool HitOpenKettu(Point pt){return OpenKettuRect.Contains(pt);}
    internal Rect ApprovalBackRect {
        get{
            if(!approvalOpen)return Rect.Empty;
            double cy=ApprovalHeader/2.0;
            return new Rect(Pad-6,cy-13.0,26.0,26.0);
        }
    }
    public bool HitApprovalBack(Point pt){
        return approvalOpen && ApprovalBackRect.Contains(pt);
    }
    internal Rect ReturnRecentRect {
        get{
            if(!expanded || !HistoryOnly || !doneExpanded || TotalRows<=RecentLimit ||
                approvalOpen || approvalCount>0 || waiting>0 || active>0)return Rect.Empty;
            return new Rect(Pad-6,(Header-26)/2.0,70,26);
        }
    }
    internal void ReturnRecent(){
        doneExpanded=false;
        scrollOffset=0;
        selectedIndex=-1;
        UpdateHoverRow(null);
        InvalidateVisual();
    }
    public bool HitDoneToggle(Point pt){
        return expanded && !approvalOpen && HistoryTailHeight>0 && !lastDoneToggleRect.IsEmpty && InViewport(pt) && lastDoneToggleRect.Contains(ContentPoint(pt));
    }
    internal SessionRecord SessionAt(Point pt,out string scope){
        scope=null;
        if(!InViewport(pt) || demo || HitCollapseButton(pt) || HitApprovalButton(pt) ||
            HitDoneToggle(pt) || HitOpenKettu(pt) || HitMoreRow(pt) || HitHistoryBotHeader(pt)!=null || WaitActionAt(pt)!=null)return null;
        if(!IsSingleExpanded){
            var content=ContentPoint(pt);
            if(HasStructuredGroups){
                EnsureStructuredLayout();
                foreach(var item in structuredItems){
                    if(item.Kind=="bot_main" && !item.Bounds.IsEmpty && item.Bounds.Contains(content) && item.Session!=null){
                        scope="bot:"+item.BotId;
                        return item.Session;
                    }
                }
            }
            bool histOnlyMatch=HistoryOnly && renderedHistoryJob==job && renderedHistoryOthers==others && renderedGroups==groups;
            bool doneListMatch=!HistoryOnly && doneExpanded && renderedHistory==recentDone && renderedGroups==groups;
            foreach(var item in lastItems){
                if(histOnlyMatch && item.Bounds.Contains(content)){
                    if(item.Kind=="hist_bot_main"){scope="hbot:"+item.BotId;return item.Session;}
                    if(item.Kind=="hist_bot_child"){scope="hchild:"+item.BotId;return item.Session;}
                    if(item.Kind=="history"){scope="recent";return item.Session;}
                }
                if(doneListMatch && item.Bounds.Contains(content)){
                    if(item.Kind=="hist_bot_main"){scope="done_bot:"+item.BotId;return item.Session;}
                    if(item.Kind=="hist_bot_child"){scope="done_child:"+item.BotId;return item.Session;}
                    if(item.Kind=="history"){scope="history";return item.Session;}
                }
            }
            if(HistoryOnly && HasHistoryGroups)return null;
        }
        int index=HitRowIndex(pt);
        if(index<0)return null;
        scope=IsSingleExpanded?"single":HistoryOnly?"recent":"row";
        if(HasStructuredGroups && !IsSingleExpanded){
            EnsureStructuredLayout();
            return index<structuredRows.Count?structuredRows[index]:null;
        }
        return Row(index);
    }
    public string HitBotHeader(Point pt,bool zone=false){
        if(!InViewport(pt) || !HasStructuredGroups || IsSingleExpanded)return null;
        EnsureStructuredLayout();
        pt=ContentPoint(pt);
        for(int i=0;i<structuredItems.Count;i++){
            var it=structuredItems[i];
            if(!it.Bounds.Contains(pt))continue;
            if(it.Kind=="rhost")return zone?"rhost:"+it.HostId:null;
            if(it.Kind=="bot_header")return zone?"bot:"+it.BotId:it.BotId;
        }
        return null;
    }
    public string HitHistoryBotHeader(Point pt,bool zone=false){
        if(!InViewport(pt) || IsSingleExpanded || demo)return null;
        if(HistoryOnly){
            if(renderedHistoryJob!=job || renderedHistoryOthers!=others || renderedGroups!=groups)return null;
        }else{
            if(!doneExpanded || renderedHistory!=recentDone || renderedGroups!=groups)return null;
        }
        pt=ContentPoint(pt);
        for(int i=0;i<lastItems.Count;i++){
            var it=lastItems[i];
            if(!it.Bounds.Contains(pt))continue;
            if(it.Kind=="hrhost")return zone?"hrhost:"+it.HostId:null;
            if(it.Kind=="hist_bot_header")return zone?"hbot:"+it.BotId:it.BotId;
        }
        return null;
    }
    public bool HitCompactCapsule(Point pt){
        return !expanded && !approvalOpen && !MinimalBar && new Rect(0,0,CardWidth,CardHeight).Contains(pt);
    }

    internal Rect RowRect(int index){return ViewRect(ContentRowRect(index));}
    Rect ContentRowRect(int index){
        if(!expanded || approvalOpen || index<0 || index>=VisibleRowCount)return Rect.Empty;
        double wy=String.IsNullOrEmpty(inlineWhisperText)?0:30;
        if(IsSingleExpanded)return index==0?new Rect(Pad-8,wy+6,CardWidth-(Pad-8)*2,CardHeight-wy-12):Rect.Empty;
        if(HasStructuredGroups){
            EnsureStructuredLayout();
            for(int i=0;i<structuredItems.Count;i++){
                if(structuredItems[i].FlatIndex==index)return structuredItems[i].Bounds;
            }
            return Rect.Empty;
        }
        if(HistoryOnly && HasHistoryGroups){
            for(int i=0;i<lastItems.Count;i++){
                if(lastItems[i].FlatIndex==index)return lastItems[i].Bounds;
            }
            return Rect.Empty;
        }
        double y=Header+wy+2;
        double rowH=ListRowHeight;
        bool groupsFlag=ShowGroups;
        for(int i=0;i<=index;i++){
            if(groupsFlag && (i==0 || Group(Row(i))!=Group(Row(i-1))))y+=Section;
            if(i==index)return new Rect(Pad-8,y,CardWidth-(Pad-8)*2,rowH-2);
            y+=rowH;
        }
        return Rect.Empty;
    }
    internal Rect WaitActionRect(int index){return ViewRect(ContentWaitRect(index));}
    internal Rect BotMainWaitRect(string botId){
        if(!expanded || approvalOpen || demo || HistoryOnly || !HasStructuredGroups || IsSingleExpanded || String.IsNullOrEmpty(botId))return Rect.Empty;
        EnsureStructuredLayout();
        for(int i=0;i<structuredItems.Count;i++){
            var it=structuredItems[i];
            if(it.Kind=="bot_main" && it.BotId==botId && !it.ActionRect.IsEmpty)return ViewRect(it.ActionRect);
        }
        return Rect.Empty;
    }
    Rect ContentWaitRect(int index){
        if(index<0 || HistoryOnly)return Rect.Empty;
        if(HasStructuredGroups && !IsSingleExpanded){
            EnsureStructuredLayout();
            for(int i=0;i<structuredItems.Count;i++){
                if(structuredItems[i].FlatIndex==index && !structuredItems[i].ActionRect.IsEmpty)return structuredItems[i].ActionRect;
            }
            return Rect.Empty;
        }
        var row=ContentRowRect(index);
        if(row.IsEmpty || demo || index<0 || index>=VisibleRowCount)return Rect.Empty;
        var entry=Row(index);
        if(!entry.IsWaiting || (IsSingleExpanded && !entry.NeedsAuthorization))return Rect.Empty;
        if(IsSingleExpanded){
            double wy=String.IsNullOrEmpty(inlineWhisperText)?0:30;
            return new Rect(RightX-WaitBtnWidth,wy+40,WaitBtnWidth,26);
        }
        double cy=row.Top+row.Height/2.0;
        return new Rect(RightX-WaitBtnWidth,cy-13,WaitBtnWidth,26);
    }
    internal string WaitActionAt(Point pt){
        SessionRecord ignored;
        string ignoredScope;
        Rect ignoredRect;
        return WaitActionAt(pt,out ignored,out ignoredScope,out ignoredRect);
    }
    internal string WaitActionAt(Point pt,out SessionRecord target,out string scope){
        Rect ignoredRect;
        return WaitActionAt(pt,out target,out scope,out ignoredRect);
    }
    internal string WaitActionAt(Point pt,out SessionRecord target,out string scope,out Rect actionRect){
        target=null;scope=null;actionRect=Rect.Empty;
        if(!InViewport(pt) || demo || HistoryOnly)return null;
        if(HasStructuredGroups && !IsSingleExpanded){
            EnsureStructuredLayout();
            var content=ContentPoint(pt);
            for(int i=0;i<structuredItems.Count;i++){
                var it=structuredItems[i];
                if(!it.ActionRect.IsEmpty && it.ActionRect.Contains(content) && it.Session!=null){
                    target=it.Session;
                    scope=it.Kind;
                    actionRect=ViewRect(it.ActionRect);
                    return "wait:"+it.Session.Key;
                }
            }
            return null;
        }
        int index=HitRowIndex(pt);
        var wr=WaitActionRect(index);
        if(index<0 || !wr.Contains(pt))return null;
        target=Row(index);
        scope=IsSingleExpanded?"single":"row";
        actionRect=wr;
        return "wait:"+index+":"+target.StateLabel+":"+RowIdentity(index);
    }
    static string WaitButtonLabel(SessionRecord entry){
        return entry!=null && entry.HasUniqueApproval?"去审批":"去处理";
    }
    internal Rect MoreRowRect(){return ViewRect(ContentMoreRect());}
    Rect ContentMoreRect(){
        if(!expanded || approvalOpen || HasStructuredGroups || OverflowCount<=0)return Rect.Empty;
        double y=FullHeight-MoreRowHeight-BottomPad;
        y-=HistoryTailHeight;
        return new Rect(Pad-8,y,CardWidth-(Pad-8)*2,MoreRowHeight);
    }
    public int HitRowIndex(Point pt){
        if(!InViewport(pt))return -1;
        if(HasStructuredGroups && !IsSingleExpanded){
            EnsureStructuredLayout();
            pt=ContentPoint(pt);
            for(int i=0;i<structuredItems.Count;i++){
                var it=structuredItems[i];
                if((it.Kind=="bot_child" || it.Kind=="solo") && it.Bounds.Contains(pt))return it.FlatIndex;
            }
            return -1;
        }
        if(HistoryOnly && HasHistoryGroups && !IsSingleExpanded){
            pt=ContentPoint(pt);
            for(int i=0;i<lastItems.Count;i++){
                var it=lastItems[i];
                if(it.FlatIndex>=0 && (it.Kind=="hist_bot_main" || it.Kind=="hist_bot_child" || it.Kind=="history") && it.Bounds.Contains(pt))
                    return it.FlatIndex;
            }
            return -1;
        }
        for(int i=0;i<VisibleRowCount;i++)if(RowRect(i).Contains(pt))return i;
        return -1;
    }
    public bool HitMoreRow(Point pt){return InViewport(pt) && MoreRowRect().Contains(pt);}

    static readonly Dictionary<string,SolidColorBrush> palette=new Dictionary<string,SolidColorBrush>(StringComparer.OrdinalIgnoreCase);
    internal static SolidColorBrush Ink(string hex){
        SolidColorBrush b;
        if(!palette.TryGetValue(hex,out b)){
            b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));
            b.Freeze();
            palette.Add(hex,b);
        }
        return b;
    }
    FormattedText Format(string text,double size,string hex,bool medium,bool mono=false){
        return new FormattedText(text??"",CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
            mono?(medium?UiFonts.MonoMedium:UiFonts.Mono):(medium?UiFonts.Medium:UiFonts.Regular),
            size,Ink(hex),VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }
    FormattedText FormatBold(string text,double size,string hex){
        return new FormattedText(text??"",CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
            UiFonts.Bold,size,Ink(hex),VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }
    FormattedText FormatSemiBold(string text,double size,string hex){
        return new FormattedText(text??"",CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
            UiFonts.SemiBold,size,Ink(hex),VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }
    void Text(DrawingContext dc,string text,double x,double y,double size,string hex,double maxWidth,bool medium,bool mono=false){
        if(maxWidth<=4 || String.IsNullOrEmpty(text))return;
        var ft=Format(text,size,hex,medium,mono);
        ft.MaxTextWidth=maxWidth;ft.MaxLineCount=1;ft.Trimming=TextTrimming.CharacterEllipsis;
        dc.DrawText(ft,new Point(x,y-ft.Height/2.0));
    }
    static void Box(DrawingContext dc,double x,double y,double w,double h,double r,string hex){
        dc.DrawRoundedRectangle(Ink(hex),null,new Rect(x,y,w,h),r,r);
    }

    // V27 vector primitives
    static void DrawHostBadge(DrawingContext dc,double cx,double cy){
        dc.DrawRoundedRectangle(Ink("1A94A3B8"),new Pen(Ink("3D94A3B8"),1),new Rect(cx-12,cy-8,24,16),4.5,4.5);
        var pen=new Pen(Ink("A7B8CE"),1.25){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        dc.DrawRoundedRectangle(null,pen,new Rect(cx-5.3,cy-4.1,10.6,6.8),1.3,1.3);
        dc.DrawLine(pen,new Point(cx-6.5,cy+4.1),new Point(cx+6.5,cy+4.1));
    }
    internal string HostTitle(SessionRecord row){
        return TitlesVisible && options.ShowSource && !String.IsNullOrEmpty(row.deviceLabel)?row.deviceLabel:"远程主机";
    }
    internal bool HasHostRemoteTag(SessionRecord row){
        return TitlesVisible && options.ShowSource && !String.IsNullOrEmpty(row.deviceLabel);
    }
    void DrawRemoteHostHeaderTitle(DrawingContext dc,string title,bool showRemoteTag,string foldText,double x,double cy,double size,double rightLimit){
        double reserved=0;
        FormattedText tagFt=null;
        double tagW=0,tagH=15;
        if(showRemoteTag){
            tagFt=Format("远程",9.5,"7C899C",false);
            tagW=Math.Ceiling(tagFt.Width)+9;
            reserved+=6+tagW;
        }
        FormattedText foldFt=null;
        if(!String.IsNullOrEmpty(foldText)){
            foldFt=Format(foldText,11,"8994A5",false);
            reserved+=6+foldFt.Width;
        }
        double avail=Math.Max(20,rightLimit-x);
        double maxNameW=avail>reserved+24?avail-reserved:avail;
        var nameFt=Format(title,size,"EEF1F6",true);
        double drawnNameW=Math.Min(nameFt.Width,maxNameW);
        Text(dc,title,x,cy,size,"EEF1F6",maxNameW,true);
        double curX=x+drawnNameW;
        if(tagFt!=null && curX+6+tagW<=rightLimit){
            curX+=6;
            var tagRect=new Rect(curX,cy-tagH/2.0,tagW,tagH);
            dc.DrawRoundedRectangle(Ink("0DFFFFFF"),new Pen(Ink("12FFFFFF"),0.8),tagRect,4,4);
            dc.DrawText(tagFt,new Point(curX+(tagW-tagFt.Width)/2.0,cy-tagFt.Height/2.0-0.2));
            curX+=tagW;
        }
        if(foldFt!=null && curX+6+foldFt.Width<=rightLimit){
            dc.DrawText(foldFt,new Point(curX+6,cy-foldFt.Height/2.0));
        }
    }
    internal string[] HostChildTitles(List<SessionRecord> children){
        var names=children.Select(c=>(TitlesVisible?SessionTitles.Clean(c.projectName):null)??c.Agent).ToArray();
        var totals=names.GroupBy(n=>n,StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.OrdinalIgnoreCase);
        var counts=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for(int i=0;i<names.Length;i++){
            string name=names[i];
            int number;
            counts.TryGetValue(name,out number);
            if(!TitlesVisible || totals[name]>1 || used.Contains(name)){
                if(!TitlesVisible)number=i;
                do{names[i]=name+" #"+(++number);}while(used.Contains(names[i]) || totals.ContainsKey(names[i]));
            }
            counts[name]=number;
            used.Add(names[i]);
        }
        return names;
    }
    void DrawHostChildTitle(DrawingContext dc,string title,double x,double cy,double size,double width){
        // Keep the distinguishing number visible even when the project is ellipsized.
        int mark=title.LastIndexOf(" #",StringComparison.Ordinal);
        if(mark>0 && Format(title,size,"EEF1F6",true).Width>width){
            var suffix=Format(title.Substring(mark),size,"EEF1F6",true);
            if(suffix.Width<width/2){
                dc.DrawText(suffix,new Point(x+width-suffix.Width,cy-suffix.Height/2));
                title=title.Substring(0,mark);
                width-=suffix.Width+2;
            }
        }
        Text(dc,title,x,cy,size,"EEF1F6",Math.Max(1,width),true);
    }
    void DrawBotBadge(DrawingContext dc,double cx,double cy){
        double bw=24,bh=16;
        var rect=new Rect(cx-bw/2.0,cy-bh/2.0,bw,bh);
        dc.DrawRoundedRectangle(Ink("24A7A0F0"),new Pen(Ink("52B9B1FA"),1.0),rect,4.5,4.5);
        var ft=FormatBold("BOT",8.0,"DAD5FF");
        dc.DrawText(ft,new Point(cx-ft.Width/2.0,cy-ft.Height/2.0-0.2));
    }
    static void DrawChevron(DrawingContext dc,double rightEdge,double cy,bool up,string hex,double w=8.0,double h=4.5){
        double left=rightEdge-w;
        double mid=left+w/2.0;
        var g=new StreamGeometry();
        using(var p=g.Open()){
            if(up){
                p.BeginFigure(new Point(left,cy+h/2.0),false,false);
                p.LineTo(new Point(mid,cy-h/2.0),true,false);
                p.LineTo(new Point(rightEdge,cy+h/2.0),true,false);
            }else{
                p.BeginFigure(new Point(left,cy-h/2.0),false,false);
                p.LineTo(new Point(mid,cy+h/2.0),true,false);
                p.LineTo(new Point(rightEdge,cy-h/2.0),true,false);
            }
        }
        g.Freeze();
        var pen=new Pen(Ink(hex),1.4){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        dc.DrawGeometry(null,pen,g);
    }
    static void DrawLockIcon(DrawingContext dc,double cx,double cy,string hex){
        var pen=new Pen(Ink(hex),1.25){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        // shackle
        var arc=new StreamGeometry();
        using(var p=arc.Open()){
            p.BeginFigure(new Point(cx-2.6,cy-1.0),false,false);
            p.LineTo(new Point(cx-2.6,cy-3.0),true,false);
            p.ArcTo(new Point(cx+2.6,cy-3.0),new Size(2.6,2.6),0,false,SweepDirection.Clockwise,true,false);
            p.LineTo(new Point(cx+2.6,cy-1.0),true,false);
        }
        arc.Freeze();
        dc.DrawGeometry(null,pen,arc);
        // body
        dc.DrawRoundedRectangle(Ink("249EA8B8"),pen,new Rect(cx-4.3,cy-1.0,8.6,6.4),1.8,1.8);
    }
    static void DrawShieldIcon(DrawingContext dc,double cx,double cy,string hex){
        var g=new StreamGeometry();
        using(var p=g.Open()){
            p.BeginFigure(new Point(cx,cy-6.8),true,true);
            p.LineTo(new Point(cx+5.6,cy-4.6),true,false);
            p.LineTo(new Point(cx+5.6,cy+0.2),true,false);
            p.QuadraticBezierTo(new Point(cx+5.2,cy+4.6),new Point(cx,cy+6.8),true,false);
            p.QuadraticBezierTo(new Point(cx-5.2,cy+4.6),new Point(cx-5.6,cy+0.2),true,false);
            p.LineTo(new Point(cx-5.6,cy-4.6),true,false);
        }
        g.Freeze();
        dc.DrawGeometry(Ink("24F2BD83"),new Pen(Ink(hex),1.3){LineJoin=PenLineJoin.Round},g);
        dc.DrawLine(new Pen(Ink(hex),1.3){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},
            new Point(cx,cy-2.4),new Point(cx,cy+0.9));
        dc.DrawEllipse(Ink(hex),null,new Point(cx,cy+3.0),0.8,0.8);
    }
    static void DrawClockIcon(DrawingContext dc,double cx,double cy,string hex){
        var pen=new Pen(Ink(hex),1.25){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        dc.DrawEllipse(null,pen,new Point(cx,cy),5.2,5.2);
        dc.DrawLine(pen,new Point(cx,cy-2.6),new Point(cx,cy+0.2));
        dc.DrawLine(pen,new Point(cx,cy+0.2),new Point(cx+2.2,cy+1.4));
    }
    void DrawBreathDot(DrawingContext dc,double cx,double cy,string hex,bool breathe){
        if(breathe && Animate){
            double wave=0.5+0.5*Math.Cos(tick*appearance.Speed*0.01*Math.PI*1.3);
            var col=Ink(hex).Color;
            var halo=new SolidColorBrush(Color.FromArgb((byte)Math.Round(24+36*wave),col.R,col.G,col.B));
            dc.DrawEllipse(halo,null,new Point(cx,cy),4.4+1.2*wave,4.4+1.2*wave);
        }
        dc.DrawEllipse(Ink(hex),null,new Point(cx,cy),2.5,2.5);
    }
    // V26/V27 sleek 14x14 circular progress ring + bright/muted fraction (NO oval background!), right-aligned to rightEdge
    double DrawV27PlanRing(DrawingContext dc,int done,int total,double rightEdge,double cy,string arcHex="78D8C6"){
        var doneFt=Format(done.ToString(),12.0,"E6EDF5",true);
        var denFt=Format("/"+total,12.0,"7F8A9C",false);
        double denX=rightEdge-denFt.Width;
        double doneX=denX-doneFt.Width;
        dc.DrawText(denFt,new Point(denX,cy-denFt.Height/2.0));
        dc.DrawText(doneFt,new Point(doneX,cy-doneFt.Height/2.0));
        double ringD=14.0;
        double stroke=1.75;
        double r=(ringD-stroke)/2.0; // 6.125
        double cx=doneX-5.0-ringD/2.0;
        dc.DrawEllipse(null,new Pen(Ink("26FFFFFF"),stroke),new Point(cx,cy),r,r);
        double ratio=total>0?Math.Max(0,Math.Min(1,(double)done/total)):0;
        if(ratio>=0.999){
            dc.DrawEllipse(null,new Pen(Ink(arcHex),stroke),new Point(cx,cy),r,r);
        }else if(ratio>0){
            double angle=ratio*2.0*Math.PI;
            var arc=new StreamGeometry();
            using(var path=arc.Open()){
                path.BeginFigure(new Point(cx,cy-r),false,false);
                path.ArcTo(new Point(cx+r*Math.Sin(angle),cy-r*Math.Cos(angle)),new Size(r,r),
                    0,ratio>0.5,SweepDirection.Clockwise,true,false);
            }
            arc.Freeze();
            dc.DrawGeometry(null,new Pen(Ink(arcHex),stroke){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},arc);
        }
        return cx-ringD/2.0-8.0;
    }
    Rect DrawAmberPillButton(DrawingContext dc,string label,double rightEdge,double cy,bool hot){
        double h=26.0;
        var ft=FormatSemiBold(label,11.5,"261708");
        double bw=WaitButtonWidth(label);
        var rect=new Rect(rightEdge-bw,cy-h/2.0,bw,h);
        dc.DrawRoundedRectangle(Ink(hot?"F8C688":"F5B971"),null,rect,8,8);
        dc.DrawText(ft,new Point(rect.X+(rect.Width-ft.Width)/2.0,rect.Y+(rect.Height-ft.Height)/2.0));
        return rect;
    }
    Rect DrawCollapseButton(DrawingContext dc,double rightEdge,double cy){
        var ft=Format("收起",11.5,"9EA8B8",false);
        double chevW=8.0,gap=4.0;
        double totalW=ft.Width+gap+chevW;
        var hit=new Rect(rightEdge-totalW-6,cy-12,totalW+12,24);
        bool hot=hoverPoint.HasValue && hit.Contains(hoverPoint.Value);
        if(hot){
            dc.DrawRoundedRectangle(Ink("14FFFFFF"),null,hit,7,7);
            ft=Format("收起",11.5,"EEF1F6",false);
        }
        double textX=rightEdge-totalW;
        dc.DrawText(ft,new Point(textX,cy-ft.Height/2.0));
        DrawChevron(dc,rightEdge,cy,true,hot?"EEF1F6":"9EA8B8",chevW,4.2);
        return hit;
    }

    static readonly Geometry Ears=Geometry.Parse("M0,1 L6,5 Q10,4 14,5 L20,1 L18,13 L10,20 L2,13 Z");
    static readonly Geometry Mask=Geometry.Parse("M2,9 Q7,9 10,15 Q13,9 18,9 L17,13 L10,19 L3,13 Z");
    static void Fox(DrawingContext dc,double x,double y,double size=17){
        double s=size/20.0;
        dc.PushTransform(new TranslateTransform(x,y));
        dc.PushTransform(new ScaleTransform(s,s));
        dc.DrawGeometry(Ink("FF843C"),null,Ears);dc.DrawGeometry(Ink("FFE8CC"),null,Mask);
        Box(dc,5,9,2,2.7,1,"24180E");Box(dc,13,9,2,2.7,1,"24180E");Box(dc,8.5,15,3,2,1,"24180E");
        dc.Pop();dc.Pop();
    }
    internal const double NotchEar=13.0;
    internal double canvasPadL, canvasPadR, canvasPadT, canvasPadB;
    internal double TargetRadius {
        get{
            if(expanded || approvalOpen)return (notch && !morphBottom)?22.0:18.0;
            if(IsGrown)return (notch && !morphBottom)?18.0:16.0;
            return notch?15.0:(CompactH/2.0);
        }
    }
    internal bool canvasMode, morphing, morphBottom, morphExpanding;
    internal double morphCurW, morphCurH, morphCurR, morphTargetW, morphTargetH, morphGhostW, morphGhostH;
    internal double morphTargetAlpha=1, morphGhostAlpha, morphSlideY;
    internal string morphAlign="center";
    internal ImageSource morphGhost;
    internal double NotchEarFor(double h,double rr){
        if(!notch || morphBottom)return 0;
        return Math.Max(0,Math.Min(NotchEar,h-rr-1.5));
    }
    internal Geometry ShellGeometry(Rect rect,double r,bool includeEars=true){
        double rr=Math.Max(0,Math.Min(r,Math.Min(rect.Width,rect.Height)/2.0));
        if(!notch || morphBottom){
            var rg=new RectangleGeometry(rect,rr,rr);
            rg.Freeze();
            return rg;
        }
        double e=includeEars?NotchEarFor(rect.Height,rr):0;
        double topY=rect.Top;
        var shape=new StreamGeometry();
        using(var path=shape.Open()){
            path.BeginFigure(new Point(rect.Left-e,topY),true,true);
            if(e>0.5){
                path.ArcTo(new Point(rect.Left,topY+e),new Size(e,e),0,false,SweepDirection.Clockwise,true,false);
            }
            path.LineTo(new Point(rect.Left,rect.Bottom-rr),true,false);
            if(rr>0.2){
                path.ArcTo(new Point(rect.Left+rr,rect.Bottom),new Size(rr,rr),0,false,SweepDirection.Counterclockwise,true,false);
            }
            path.LineTo(new Point(rect.Right-rr,rect.Bottom),true,false);
            if(rr>0.2){
                path.ArcTo(new Point(rect.Right,rect.Bottom-rr),new Size(rr,rr),0,false,SweepDirection.Counterclockwise,true,false);
            }
            path.LineTo(new Point(rect.Right,topY+e),true,false);
            if(e>0.5){
                path.ArcTo(new Point(rect.Right+e,topY),new Size(e,e),0,false,SweepDirection.Clockwise,true,false);
            }
        }
        shape.Freeze();
        return shape;
    }
    Geometry NotchOutlineGeometry(Rect rect,double r){
        double rr=Math.Max(0,Math.Min(r,Math.Min(rect.Width,rect.Height)/2.0));
        double e=NotchEarFor(rect.Height,rr);
        double topY=rect.Top;
        var edge=new StreamGeometry();
        using(var path=edge.Open()){
            path.BeginFigure(new Point(rect.Left-e,topY),false,false);
            if(e>0.5){
                path.ArcTo(new Point(rect.Left,topY+e),new Size(e,e),0,false,SweepDirection.Clockwise,true,false);
            }
            path.LineTo(new Point(rect.Left,rect.Bottom-rr),true,false);
            if(rr>0.2){
                path.ArcTo(new Point(rect.Left+rr,rect.Bottom),new Size(rr,rr),0,false,SweepDirection.Counterclockwise,true,false);
            }
            path.LineTo(new Point(rect.Right-rr,rect.Bottom),true,false);
            if(rr>0.2){
                path.ArcTo(new Point(rect.Right,rect.Bottom-rr),new Size(rr,rr),0,false,SweepDirection.Counterclockwise,true,false);
            }
            path.LineTo(new Point(rect.Right,topY+e),true,false);
            if(e>0.5){
                path.ArcTo(new Point(rect.Right+e,topY),new Size(e,e),0,false,SweepDirection.Clockwise,true,false);
            }
        }
        edge.Freeze();
        return edge;
    }
    internal sealed class ShadowCacheEntry {
        internal string Key;
        internal BitmapSource Image;
        internal double PadX, PadTop, PadBottom, DipW, DipH;
    }
    readonly List<ShadowCacheEntry> shadowCache=new List<ShadowCacheEntry>();
    static Geometry ShadowSourceGeometry(Rect rect,double r,bool isNotchTop){
        double rr=Math.Max(0,Math.Min(r,Math.Min(rect.Width,rect.Height)/2.0));
        if(!isNotchTop){
            var rg=new RectangleGeometry(rect,rr,rr);
            rg.Freeze();
            return rg;
        }
        // Pure body silhouette without outward notch ears: ears are drawn only once by DrawShell at the top.
        var shape=new StreamGeometry();
        using(var path=shape.Open()){
            path.BeginFigure(new Point(rect.Left,rect.Top),true,true);
            path.LineTo(new Point(rect.Left,rect.Bottom-rr),true,false);
            if(rr>0.2){
                path.ArcTo(new Point(rect.Left+rr,rect.Bottom),new Size(rr,rr),0,false,SweepDirection.Counterclockwise,true,false);
            }
            path.LineTo(new Point(rect.Right-rr,rect.Bottom),true,false);
            if(rr>0.2){
                path.ArcTo(new Point(rect.Right,rect.Bottom-rr),new Size(rr,rr),0,false,SweepDirection.Counterclockwise,true,false);
            }
            path.LineTo(new Point(rect.Right,rect.Top),true,false);
        }
        shape.Freeze();
        return shape;
    }
    internal ShadowCacheEntry GetOrBuildShadow(double w,double h,double r,bool isNotchTop,bool isExpanded,bool isFloatingPill){
        double blur=isNotchTop || isExpanded?26.0:(isFloatingPill?16.0:20.0);
        double depth=isNotchTop || isExpanded?10.0:(isFloatingPill?5.0:7.0);
        double opacity=isNotchTop?0.25:(isExpanded?0.23:0.17);
        if(morphBottom){blur=18.0;depth=4.0;opacity=0.20;}
        int rw=Math.Max(1,(int)Math.Round(w)),rh=Math.Max(1,(int)Math.Round(h)),rr=(int)Math.Round(r*2);
        string key=rw+":"+rh+":"+rr+":"+(isNotchTop?1:0)+":"+(isExpanded?1:0)+":"+(isFloatingPill?1:0)+":"+(morphBottom?1:0);
        if(!morphing){
            for(int i=0;i<shadowCache.Count;i++){
                if(shadowCache[i].Key==key)return shadowCache[i];
            }
        }
        double padX=Math.Ceiling(blur)+8.0;
        double padTop=Math.Ceiling(blur)+6.0;
        double padBottom=Math.Ceiling(blur+depth)+8.0;
        double totalW=rw+padX*2,totalH=rh+padTop+padBottom;
        // Always render BlurEffect into a 96-DPI RenderTargetBitmap (never non-96 DPI + DropShadowEffect)
        // using a semi-transparent earless tint so opaque black source geometry can never leak out.
        double s=morphing?0.5:1.0;
        int pxW=Math.Max(1,(int)Math.Ceiling(totalW*s));
        int pxH=Math.Max(1,(int)Math.Ceiling(totalH*s));
        var dv=new DrawingVisual{
            Effect=new BlurEffect{
                Radius=blur*s,
                KernelType=KernelType.Gaussian,
                RenderingBias=RenderingBias.Quality
            }
        };
        var tint=new SolidColorBrush(Color.FromArgb((byte)Math.Round(opacity*255.0),0,0,0));
        tint.Freeze();
        using(var sdc=dv.RenderOpen()){
            var geo=ShadowSourceGeometry(new Rect(padX*s,(padTop+depth)*s,rw*s,rh*s),r*s,isNotchTop);
            sdc.DrawGeometry(tint,null,geo);
        }
        var rtb=new RenderTargetBitmap(pxW,pxH,96.0,96.0,PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        var entry=new ShadowCacheEntry{
            Key=key,Image=rtb,
            PadX=padX,PadTop=padTop,PadBottom=padBottom,
            DipW=pxW/s,DipH=pxH/s
        };
        if(!morphing){
            if(shadowCache.Count>=6)shadowCache.RemoveAt(0);
            shadowCache.Add(entry);
        }
        return entry;
    }
    void DrawSoftShadow(DrawingContext dc,Rect rect,double r){
        if(rect.Width<16 || rect.Height<6)return;
        bool isNotchTop=notch && !morphBottom;
        bool isExpanded=expanded || approvalOpen;
        bool isFloatingPill=!isExpanded && !IsGrown && !isNotchTop;
        var entry=GetOrBuildShadow(rect.Width,rect.Height,r,isNotchTop,isExpanded,isFloatingPill);
        if(entry==null || entry.Image==null)return;
        double padX=entry.PadX,padTop=entry.PadTop;
        var dest=new Rect(rect.Left-padX,rect.Top-padTop,entry.DipW,entry.DipH);
        if(isNotchTop){
            dc.PushClip(new RectangleGeometry(new Rect(dest.Left,rect.Top,dest.Width,Math.Max(0,dest.Bottom-rect.Top))));
        }
        dc.DrawImage(entry.Image,dest);
        if(isNotchTop)dc.Pop();
    }
    void BackgroundShape(DrawingContext dc,double w,double h){
        var rect=new Rect(.5,(notch && !morphBottom)?0:.5,Math.Max(1,w-1.0),Math.Max(1,h-((notch && !morphBottom)?.5:1.0)));
        DrawShell(dc,rect,TargetRadius,true);
    }
    void DrawShell(DrawingContext dc,Rect rect,double r,bool drawShadow=true,bool includeEars=true){
        if(drawShadow)DrawSoftShadow(dc,rect,r);
        // V27 dark translucent glass card: #FC12141A, 1px inner stroke #1EFFFFFF
        var fill=Ink("FC12141A");
        string edgeHex=explicitPinned?"38FFFFFF":dwellActive?"32FFFFFF":"1EFFFFFF";
        var edge=new Pen(Ink(edgeHex),1.0);
        if(!notch || morphBottom){
            dc.DrawRoundedRectangle(fill,edge,rect,r,r);
            double rr=Math.Min(r,rect.Width/2.0);
            if(rect.Width>rr*2+8)dc.DrawLine(new Pen(Ink("0EFFFFFF"),0.8),new Point(rect.Left+rr+2,rect.Top+.8),new Point(rect.Right-rr-2,rect.Top+.8));
            return;
        }
        dc.DrawGeometry(fill,null,ShellGeometry(rect,r,includeEars));
        if(includeEars)dc.DrawGeometry(null,edge,NotchOutlineGeometry(rect,r));
    }
    internal bool LiveActivity {get{return job!=null && !job.Ended && job.state!="idle" &&
        (job.IsWaiting || active>0 || waiting>0);}}
    internal bool CompletionNotice {get{
        string kind=activeToast!=null?activeToast.Kind:inlineWhisperKind;
        return kind=="done" || kind=="ended";
    }}

    // 15 AI brand vector icons (preserved verbatim)
    static Geometry FrozenGeo(string data){
        var g=Geometry.Parse(data);
        g.Freeze();
        return g;
    }
    static LinearGradientBrush MakeLinear(double x1,double y1,double x2,double y2,params GradientStop[] stops){
        var b=new LinearGradientBrush{
            MappingMode=BrushMappingMode.Absolute,
            StartPoint=new Point(x1,y1),
            EndPoint=new Point(x2,y2)
        };
        foreach(var s in stops)b.GradientStops.Add(s);
        b.Freeze();
        return b;
    }
    static RadialGradientBrush MakeRadial(double cx,double cy,double rx,double ry,byte r,byte g,byte bl,byte a0){
        var b=new RadialGradientBrush{
            MappingMode=BrushMappingMode.Absolute,
            Center=new Point(cx,cy),
            GradientOrigin=new Point(cx,cy),
            RadiusX=rx,
            RadiusY=ry
        };
        b.GradientStops.Add(new GradientStop(Color.FromArgb(a0,r,g,bl),0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0,r,g,bl),1));
        b.Freeze();
        return b;
    }
    static readonly Geometry CodexMark=FrozenGeo(
        "F0 M8.086.457a6.105 6.105 0 013.046-.415c1.333.153 2.521.72 3.564 1.7a.117.117 0 00.107.029"+
        "c1.408-.346 2.762-.224 4.061.366l.063.03.154.076c1.357.703 2.33 1.77 2.918 3.198.278.679.418 1.388.421 2.126"+
        "a5.655 5.655 0 01-.18 1.631.167.167 0 00.04.155 5.982 5.982 0 011.578 2.891c.385 1.901-.01 3.615-1.183 5.14"+
        "l-.182.22a6.063 6.063 0 01-2.934 1.851.162.162 0 00-.108.102c-.255.736-.511 1.364-.987 1.992"+
        "-1.199 1.582-2.962 2.462-4.948 2.451-1.583-.008-2.986-.587-4.21-1.736a.145.145 0 00-.14-.032"+
        "c-.518.167-1.04.191-1.604.185a5.924 5.924 0 01-2.595-.622 6.058 6.058 0 01-2.146-1.781"+
        "c-.203-.269-.404-.522-.551-.821a7.74 7.74 0 01-.495-1.283 6.11 6.11 0 01-.017-3.064.166.166 0 00.008-.074"+
        ".115.115 0 00-.037-.064 5.958 5.958 0 01-1.38-2.202 5.196 5.196 0 01-.333-1.589 6.915 6.915 0 01.188-2.132"+
        "c.45-1.484 1.309-2.648 2.577-3.493.282-.188.55-.334.802-.438.286-.12.573-.22.861-.304a.129.129 0 00.087-.087"+
        "A6.016 6.016 0 015.635 2.31C6.315 1.464 7.132.846 8.086.457zm-.804 7.85a.848.848 0 00-1.473.842l1.694 2.965"+
        "-1.688 2.848a.849.849 0 001.46.864l1.94-3.272a.849.849 0 00.007-.854l-1.94-3.393zm5.446 6.24"+
        "a.849.849 0 000 1.695h4.848a.849.849 0 000-1.696h-4.848z");
    static readonly Geometry ClaudeMark=FrozenGeo(
        "F1 M4.709 15.955l4.72-2.647.08-.23-.08-.128H9.2l-.79-.048-2.698-.073-2.339-.097-2.266-.122-.571-.121"+
        "L0 11.784l.055-.352.48-.321.686.06 1.52.103 2.278.158 1.652.097 2.449.255h.389l.055-.157-.134-.098-.103-.097"+
        "-2.358-1.596-2.552-1.688-1.336-.972-.724-.491-.364-.462-.158-1.008.656-.722.881.06.225.061.893.686"+
        " 1.908 1.476 2.491 1.833.365.304.145-.103.019-.073-.164-.274-1.355-2.446-1.446-2.49-.644-1.032-.17-.619"+
        "a2.97 2.97 0 01-.104-.729L6.283.134 6.696 0l.996.134.42.364.62 1.414 1.002 2.229 1.555 3.03.456.898.243.832"+
        ".091.255h.158V9.01l.128-1.706.237-2.095.23-2.695.08-.76.376-.91.747-.492.584.28.48.685-.067.444-.286 1.851"+
        "-.559 2.903-.364 1.942h.212l.243-.242.985-1.306 1.652-2.064.73-.82.85-.904.547-.431h1.033l.76 1.129-.34 1.166"+
        "-1.064 1.347-.881 1.142-1.264 1.7-.79 1.36.073.11.188-.02 2.856-.606 1.543-.28 1.841-.315.833.388.091.395"+
        "-.328.807-1.969.486-2.309.462-3.439.813-.042.03.049.061 1.549.146.662.036h1.622l3.02.225.79.522.474.638"+
        "-.079.485-1.215.62-1.64-.389-3.829-.91-1.312-.329h-.182v.11l1.093 1.068 2.006 1.81 2.509 2.33.127.578"+
        "-.322.455-.34-.049-2.205-1.657-.851-.747-1.926-1.62h-.128v.17l.444.649 2.345 3.521.122 1.08-.17.353-.608.213"+
        "-.668-.122-1.374-1.925-1.415-2.167-1.143-1.943-.14.08-.674 7.254-.316.37-.729.28-.607-.461-.322-.747"+
        ".322-1.476.389-1.924.315-1.53.286-1.9.17-.632-.012-.042-.14.018-1.434 1.967-2.18 2.945-1.726 1.845-.414.164"+
        "-.717-.37.067-.662.401-.589 2.388-3.036 1.44-1.882.93-1.086-.006-.158h-.055L4.132 18.56l-1.13.146-.487-.456"+
        ".061-.746.231-.243 1.908-1.312-.006.006z");
    static readonly Geometry GeminiMark=FrozenGeo(
        "F1 M20.616 10.835a14.147 14.147 0 01-4.45-3.001 14.111 14.111 0 01-3.678-6.452.503.503 0 00-.975 0"+
        " 14.134 14.134 0 01-3.679 6.452 14.155 14.155 0 01-4.45 3.001c-.65.28-1.318.505-2.002.678a.502.502 0 000 .975"+
        "c.684.172 1.35.397 2.002.677a14.147 14.147 0 014.45 3.001 14.112 14.112 0 013.679 6.453.502.502 0 00.975 0"+
        "c.172-.685.397-1.351.677-2.003a14.145 14.145 0 013.001-4.45 14.113 14.113 0 016.453-3.678.503.503 0 000-.975"+
        " 13.245 13.245 0 01-2.003-.678z");
    static readonly Geometry AntigravityMark=FrozenGeo(
        "F0 M21.751 22.607c1.34 1.005 3.35.335 1.508-1.508C17.73 15.74 18.904 1 12.037 1"+
        " 5.17 1 6.342 15.74.815 21.1c-2.01 2.009.167 2.511 1.507 1.506"+
        " 5.192-3.517 4.857-9.714 9.715-9.714 4.857 0 4.522 6.197 9.714 9.715z");
    static readonly Geometry CursorMark=FrozenGeo(
        "F0 M22.106 5.68L12.5.135a.998.998 0 00-.998 0L1.893 5.68a.84.84 0 00-.419.726v11.186c0 .3.16.577.42.727"+
        "l9.607 5.547a.999.999 0 00.998 0l9.608-5.547a.84.84 0 00.42-.727V6.407a.84.84 0 00-.42-.726zm-.603 1.176"+
        "L12.228 22.92c-.063.108-.228.064-.228-.061V12.34a.59.59 0 00-.295-.51l-9.11-5.26c-.107-.062-.063-.228.062-.228"+
        "h18.55c.264 0 .428.286.296.514z");
    static readonly Geometry CopilotMark=FrozenGeo(
        "F0 M19.245 5.364c1.322 1.36 1.877 3.216 2.11 5.817.622 0 1.2.135 1.592.654l.73.964c.21.278.323.61.323.955"+
        "v2.62c0 .339-.173.669-.453.868C20.239 19.602 16.157 21.5 12 21.5c-4.6 0-9.205-2.583-11.547-4.258-.28-.2"+
        "-.452-.53-.453-.868v-2.62c0-.345.113-.679.321-.956l.73-.963c.392-.517.974-.654 1.593-.654l.029-.297"+
        "c.25-2.446.81-4.213 2.082-5.52 2.461-2.54 5.71-2.851 7.146-2.864h.198c1.436.013 4.685.323 7.146 2.864z"+
        "m-7.244 4.328c-.284 0-.613.016-.962.05-.123.447-.305.85-.57 1.108-1.05 1.023-2.316 1.18-2.994 1.18"+
        "-.638 0-1.306-.13-1.851-.464-.516.165-1.012.403-1.044.996a65.882 65.882 0 00-.063 2.884l-.002.48"+
        "c-.002.563-.005 1.126-.013 1.69.002.326.204.63.51.765 2.482 1.102 4.83 1.657 6.99 1.657 2.156 0 4.504-.555 6.985-1.657"+
        "a.854.854 0 00.51-.766c.03-1.682.006-3.372-.076-5.053-.031-.596-.528-.83-1.046-.996-.546.333-1.212.464-1.85.464"+
        "-.677 0-1.942-.157-2.993-1.18-.266-.258-.447-.661-.57-1.108-.32-.032-.64-.049-.96-.05zm-2.525 4.013"+
        "c.539 0 .976.426.976.95v1.753c0 .525-.437.95-.976.95a.964.964 0 01-.976-.95v-1.752c0-.525.437-.951.976-.951z"+
        "m5 0c.539 0 .976.426.976.95v1.753c0 .525-.437.95-.976.95a.964.964 0 01-.976-.95v-1.752c0-.525.437-.951.976-.951z"+
        "M7.635 5.087c-1.05.102-1.935.438-2.385.906-.975 1.037-.765 3.668-.21 4.224.405.394 1.17.657 1.995.657h.09"+
        "c.649-.013 1.785-.176 2.73-1.11.435-.41.705-1.433.675-2.47-.03-.834-.27-1.52-.63-1.813-.39-.336-1.275-.482-2.265-.394z"+
        "m6.465.394c-.36.292-.6.98-.63 1.813-.03 1.037.24 2.06.675 2.47.968.957 2.136 1.104 2.776 1.11h.044"+
        "c.825 0 1.59-.263 1.995-.657.555-.556.765-3.187-.21-4.224-.45-.468-1.335-.804-2.385-.906-.99-.088-1.875.058-2.265.394z"+
        "M12 7.615c-.24 0-.525.015-.84.044.03.16.045.336.06.526l-.001.159a2.94 2.94 0 01-.014.25c.225-.022.425-.027.612-.028"+
        "h.366c.187 0 .387.006.612.028-.015-.146-.015-.277-.015-.409.015-.19.03-.365.06-.526a9.29 9.29 0 00-.84-.044z");
    static readonly Geometry OpenCodeMark=FrozenGeo("F0 M16 6H8v12h8V6zm4 16H4V2h16v20z");
    static readonly Geometry DeepSeekMark=FrozenGeo(
        "F1 M23.748 4.482c-.254-.124-.364.113-.512.234-.051.039-.094.09-.137.136-.372.397-.806.657-1.373.626"+
        "-.829-.046-1.537.214-2.163.848-.133-.782-.575-1.248-1.247-1.548-.352-.156-.708-.311-.955-.65-.172-.241-.219-.51-.305-.774"+
        "-.055-.16-.11-.323-.293-.35-.2-.031-.278.136-.356.276-.313.572-.434 1.202-.422 1.84.027 1.436.633 2.58 1.838 3.393"+
        ".137.093.172.187.129.323-.082.28-.18.552-.266.833-.055.179-.137.217-.329.14a5.526 5.526 0 01-1.736-1.18"+
        "c-.857-.828-1.631-1.742-2.597-2.458a11.365 11.365 0 00-.689-.471c-.985-.957.13-1.743.388-1.836.27-.098.093-.432-.779-.428"+
        "-.872.004-1.67.295-2.687.684a3.055 3.055 0 01-.465.137 9.597 9.597 0 00-2.883-.102c-1.885.21-3.39 1.102-4.497 2.623"+
        "C.082 8.606-.231 10.684.152 12.85c.403 2.284 1.569 4.175 3.36 5.653 1.858 1.533 3.997 2.284 6.438 2.14"+
        " 1.482-.085 3.133-.284 4.994-1.86.47.234.962.327 1.78.397.63.059 1.236-.03 1.705-.128.735-.156.684-.837.419-.961"+
        "-2.155-1.004-1.682-.595-2.113-.926 1.096-1.296 2.746-2.642 3.392-7.003.05-.347.007-.565 0-.845-.004-.17.035-.237.23-.256"+
        "a4.173 4.173 0 001.545-.475c1.396-.763 1.96-2.015 2.093-3.517.02-.23-.004-.467-.247-.588zM11.581 18"+
        "c-2.089-1.642-3.102-2.183-3.52-2.16-.392.024-.321.471-.235.763.09.288.207.486.371.739.114.167.192.416-.113.603"+
        "-.673.416-1.842-.14-1.897-.167-1.361-.802-2.5-1.86-3.301-3.307-.774-1.393-1.224-2.887-1.298-4.482-.02-.386.093-.522.477-.592"+
        "a4.696 4.696 0 011.529-.039c2.132.312 3.946 1.265 5.468 2.774.868.86 1.525 1.887 2.202 2.891.72 1.066 1.494 2.082 2.48 2.914"+
        ".348.292.625.514.891.677-.802.09-2.14.11-3.054-.614zm1-6.44a.306.306 0 01.415-.287.302.302 0 01.2.288"+
        ".306.306 0 01-.31.307.303.303 0 01-.304-.308zm3.11 1.596c-.2.081-.399.151-.59.16a1.245 1.245 0 01-.798-.254"+
        "c-.274-.23-.47-.358-.552-.758a1.73 1.73 0 01.016-.588c.07-.327-.008-.537-.239-.727-.187-.156-.426-.199-.688-.199"+
        "a.559.559 0 01-.254-.078c-.11-.054-.2-.19-.114-.358.028-.054.16-.186.192-.21.356-.202.767-.136 1.146.016"+
        ".352.144.618.408 1.001.782.391.451.462.576.685.914.176.265.336.537.445.848.067.195-.019.354-.25.452z");
    static readonly Geometry QwenMark=FrozenGeo(
        "F1 M19.713 2.825h-5.907c0-.251-.066-.503-.196-.728L12.819.728A1.46 1.46 0 0 0 11.559 0h-1.58"+
        "c-.52 0-1 .275-1.26.728l-2.42 4.19a1.45 1.45 0 0 0 0 1.453l.791 1.37c.26.448.74.727 1.26.727h11.36"+
        "c.52 0 1-.275 1.26-.728l.79-1.37a1.45 1.45 0 0 0 0-1.451l-.79-1.37a1.46 1.46 0 0 0-1.26-.728z"+
        "M.195 9.905l2.951 5.115a1.46 1.46 0 0 0-.531.531l-.791 1.37a1.45 1.45 0 0 0 0 1.452l.79 1.37"+
        "c.26.448.74.727 1.26.727h4.84c.52 0 1-.275 1.26-.728l.79-1.37a1.45 1.45 0 0 0 0-1.451L5.086 7.083"+
        "a1.46 1.46 0 0 0-1.26-.728h-1.58c-.52 0-1 .276-1.26.728l-.79 1.37a1.45 1.45 0 0 0 0 1.452"+
        "m15.888 13.367 2.951-5.115c.217.125.469.196.728.196h1.582c.52 0 1-.275 1.26-.728l.79-1.37"+
        "a1.45 1.45 0 0 0 0-1.451l-2.42-4.191a1.46 1.46 0 0 0-1.259-.728h-1.582c-.52 0-1 .276-1.259.728"+
        "l-5.678 9.838a1.45 1.45 0 0 0 0 1.452l.79 1.37c.26.448.74.727 1.26.727h1.582c.52 0 1-.275 1.26-.728z");
    static readonly Geometry KimiMark=FrozenGeo(
        "F0 M21.846 0a1.923 1.923 0 110 3.846H20.15a.226.226 0 01-.227-.226V1.923C19.923.861 20.784 0 21.846 0z"+
        " M11.065 11.199l7.257-7.2c.137-.136.06-.41-.116-.41H14.3a.164.164 0 00-.117.051l-7.82 7.756"+
        "c-.122.12-.302.013-.302-.179V3.82c0-.127-.083-.23-.185-.23H3.186c-.103 0-.186.103-.186.23V19.77"+
        "c0 .128.083.23.186.23h2.69c.103 0 .186-.102.186-.23v-3.25c0-.069.025-.135.069-.178l2.424-2.406"+
        "a.158.158 0 01.205-.023l6.484 4.772a7.677 7.677 0 003.453 1.283c.108.012.2-.095.2-.23v-3.06"+
        "c0-.117-.07-.212-.164-.227a5.028 5.028 0 01-2.027-.807l-5.613-4.064c-.117-.078-.132-.279-.028-.381z");
    static readonly Geometry ZhipuMark=FrozenGeo(
        "F1 M11.991 23.503a.24.24 0 00-.244.248.24.24 0 00.244.249.24.24 0 00.245-.249.24.24 0 00-.22-.247l-.025-.001z"+
        "M9.671 5.365a1.697 1.697 0 011.099 2.132l-.071.172-.016.04-.018.054c-.07.16-.104.32-.104.498"+
        "-.035.71.47 1.279 1.186 1.314h.366c1.309.053 2.338 1.173 2.286 2.523-.052 1.332-1.152 2.38-2.478 2.327"+
        "h-.174c-.715.018-1.274.64-1.239 1.368 0 .124.018.23.053.337.209.373.54.658.96.8.75.23 1.517-.125 1.9-.782"+
        "l.018-.035c.402-.64 1.17-.96 1.92-.711.854.284 1.378 1.226 1.099 2.167a1.661 1.661 0 01-2.077 1.102"+
        " 1.711 1.711 0 01-.907-.711l-.017-.035c-.2-.323-.463-.58-.851-.711l-.056-.018a1.646 1.646 0 00-1.954.746"+
        " 1.66 1.66 0 01-1.065.764 1.677 1.677 0 01-1.989-1.279c-.209-.906.332-1.83 1.257-2.043a1.51 1.51 0 01.296-.035"+
        "h.018c.68-.071 1.151-.622 1.116-1.333a1.307 1.307 0 00-.227-.693 2.515 2.515 0 01-.366-1.403"+
        " 2.39 2.39 0 01.366-1.208c.14-.195.21-.444.227-.693.018-.71-.506-1.261-1.186-1.332l-.07-.018"+
        "a1.43 1.43 0 01-.299-.07l-.05-.019a1.7 1.7 0 01-1.047-2.114 1.68 1.68 0 012.094-1.101zm-5.575 10.11"+
        "c.26-.264.639-.367.994-.27.355.096.633.379.728.74.095.362-.007.748-.267 1.013-.402.41-1.053.41-1.455 0"+
        "a1.062 1.062 0 010-1.482zm14.845-.294c.359-.09.738.024.992.297.254.274.344.665.237 1.025"+
        "-.107.36-.396.634-.756.718-.551.128-1.1-.22-1.23-.781a1.05 1.05 0 01.757-1.26zm-.064-4.39"+
        "c.314.32.49.753.49 1.206 0 .452-.176.886-.49 1.206-.315.32-.74.5-1.185.5-.444 0-.87-.18-1.184-.5"+
        "a1.727 1.727 0 010-2.412 1.654 1.654 0 012.369 0zm-11.243.163c.364.484.447 1.128.218 1.691"+
        "a1.665 1.665 0 01-2.188.923c-.855-.36-1.26-1.358-.907-2.228a1.68 1.68 0 011.33-1.038"+
        "c.593-.08 1.183.169 1.547.652zm11.545-4.221c.368 0 .708.2.892.524.184.324.184.724 0 1.048"+
        "a1.026 1.026 0 01-.892.524c-.568 0-1.03-.47-1.03-1.048 0-.579.462-1.048 1.03-1.048zm-14.358 0"+
        "c.368 0 .707.2.891.524.184.324.184.724 0 1.048a1.026 1.026 0 01-.891.524c-.569 0-1.03-.47-1.03-1.048"+
        " 0-.579.461-1.048 1.03-1.048zm10.031-1.475c.925 0 1.675.764 1.675 1.706s-.75 1.705-1.675 1.705"+
        "-1.674-.763-1.674-1.705c0-.942.75-1.706 1.674-1.706zm-2.626-.684c.362-.082.653-.356.761-.718"+
        "a1.062 1.062 0 00-.238-1.028 1.017 1.017 0 00-.996-.294c-.547.14-.881.7-.752 1.257.13.558.675.907 1.225.783z"+
        "m0 16.876c.359-.087.644-.36.75-.72a1.062 1.062 0 00-.237-1.019 1.018 1.018 0 00-.985-.301"+
        " 1.037 1.037 0 00-.762.717c-.108.361-.017.754.239 1.028.245.263.606.377.953.305l.043-.01z"+
        "M17.19 3.5a.631.631 0 00.628-.64c0-.355-.279-.64-.628-.64a.631.631 0 00-.628.64c0 .355.28.64.628.64z"+
        "m-10.38 0a.631.631 0 00.628-.64c0-.355-.28-.64-.628-.64a.631.631 0 00-.628.64c0 .355.279.64.628.64z"+
        "m-5.182 7.852a.631.631 0 00-.628.64c0 .354.28.639.628.639a.63.63 0 00.627-.606l.001-.034a.62.62 0 00-.628-.64z"+
        "m5.182 9.13a.631.631 0 00-.628.64c0 .355.279.64.628.64a.631.631 0 00.628-.64c0-.355-.28-.64-.628-.64z"+
        "m10.38.018a.631.631 0 00-.628.64c0 .355.28.64.628.64a.631.631 0 00.628-.64c0-.355-.279-.64-.628-.64z"+
        "m5.182-9.148a.631.631 0 00-.628.64c0 .354.279.639.628.639a.631.631 0 00.628-.64c0-.355-.28-.64-.628-.64z"+
        "m-.384-4.992a.24.24 0 00.244-.249.24.24 0 00-.244-.249.24.24 0 00-.244.249c0 .142.122.249.244.249z"+
        "M11.991.497a.24.24 0 00.245-.248A.24.24 0 0011.99 0a.24.24 0 00-.244.249c0 .133.108.236.223.247l.021.001z"+
        "M2.011 6.36a.24.24 0 00.245-.249.24.24 0 00-.244-.249.24.24 0 00-.244.249.24.24 0 00.244.249z"+
        "m0 11.263a.24.24 0 00-.243.248.24.24 0 00.244.249.24.24 0 00.244-.249.252.252 0 00-.244-.248z"+
        "m19.995-.018a.24.24 0 00-.245.248.24.24 0 00.245.25.24.24 0 00.244-.25.252.252 0 00-.244-.248z");
    static readonly Geometry MiniMaxMark=FrozenGeo(
        "F1 M16.278 2c1.156 0 2.093.927 2.093 2.07v12.501a.74.74 0 00.744.709.74.74 0 00.743-.709V9.099"+
        "a2.06 2.06 0 012.071-2.049A2.06 2.06 0 0124 9.1v6.561a.649.649 0 01-.652.645.649.649 0 01-.653-.645V9.1"+
        "a.762.762 0 00-.766-.758.762.762 0 00-.766.758v7.472a2.037 2.037 0 01-2.048 2.026 2.037 2.037 0 01-2.048-2.026"+
        "v-12.5a.785.785 0 00-.788-.753.785.785 0 00-.789.752l-.001 15.904A2.037 2.037 0 0113.441 22"+
        "a2.037 2.037 0 01-2.048-2.026V18.04c0-.356.292-.645.652-.645.36 0 .652.289.652.645v1.934"+
        "c0 .263.142.506.372.638.23.131.514.131.744 0a.734.734 0 00.372-.638V4.07c0-1.143.937-2.07 2.093-2.07z"+
        "m-5.674 0c1.156 0 2.093.927 2.093 2.07v11.523a.648.648 0 01-.652.645.648.648 0 01-.652-.645V4.07"+
        "a.785.785 0 00-.789-.78.785.785 0 00-.789.78v14.013a2.06 2.06 0 01-2.07 2.048 2.06 2.06 0 01-2.071-2.048V9.1"+
        "a.762.762 0 00-.766-.758.762.762 0 00-.766.758v3.8a2.06 2.06 0 01-2.071 2.049A2.06 2.06 0 010 12.9v-1.378"+
        "c0-.357.292-.646.652-.646.36 0 .653.29.653.646V12.9c0 .418.343.757.766.757s.766-.339.766-.757V9.099"+
        "a2.06 2.06 0 012.07-2.048 2.06 2.06 0 012.071 2.048v8.984c0 .419.343.758.767.758.423 0 .766-.339.766-.758V4.07"+
        "c0-1.143.937-2.07 2.093-2.07z");
    static readonly Geometry GrokMark=FrozenGeo(
        "F0 M9.27 15.29l7.978-5.897c.391-.29.95-.177 1.137.272.98 2.369.542 5.215-1.41 7.169-1.951 1.954-4.667 2.382-7.149 1.406"+
        "l-2.711 1.257c3.889 2.661 8.611 2.003 11.562-.953 2.341-2.344 3.066-5.539 2.388-8.42l.006.007"+
        "c-.983-4.232.242-5.924 2.75-9.383.06-.082.12-.164.179-.248l-3.301 3.305v-.01L9.267 15.292"+
        "M7.623 16.723c-2.792-2.67-2.31-6.801.071-9.184 1.761-1.763 4.647-2.483 7.166-1.425l2.705-1.25"+
        "a7.808 7.808 0 00-1.829-1A8.975 8.975 0 005.984 5.83c-2.533 2.536-3.33 6.436-1.962 9.764"+
        " 1.022 2.487-.653 4.246-2.34 6.022-.599.63-1.199 1.259-1.682 1.925l7.62-6.815");
    static readonly Geometry ClineMark=FrozenGeo(
        "F0 M17.035 3.991c2.75 0 4.98 2.24 4.98 5.003v1.667l1.45 2.896a1.01 1.01 0 01-.002.909l-1.448 2.864v1.668"+
        "c0 2.762-2.23 5.002-4.98 5.002H7.074c-2.751 0-4.98-2.24-4.98-5.002V17.33l-1.48-2.855a1.01 1.01 0 01-.003-.927"+
        "l1.482-2.887V8.994c0-2.763 2.23-5.003 4.98-5.003h9.962zM8.265 9.6a2.274 2.274 0 00-2.274 2.274v4.042"+
        "a2.274 2.274 0 004.547 0v-4.042A2.274 2.274 0 008.265 9.6zm7.326 0a2.274 2.274 0 00-2.274 2.274v4.042"+
        "a2.274 2.274 0 104.548 0v-4.042A2.274 2.274 0 0015.59 9.6z"+
        " M12.054 5.558a2.779 2.779 0 100-5.558 2.779 2.779 0 000 5.558z");
    static readonly Geometry DevinMark=FrozenGeo(
        "F0 M2.033 9.867l2.554 1.483a.589.589 0 00.592 0l2.554-1.483.01-.008a.608.608 0 00.11-.084l.013-.015"+
        "a.631.631 0 00.076-.1c.003-.005.008-.01.01-.016a.558.558 0 00.052-.125l.007-.028a.611.611 0 00.019-.14"+
        "V7.868c0-.572.307-1.105.8-1.392a1.595 1.595 0 011.598 0l1.277.742a.54.54 0 00.129.053l.028.01"+
        "c.044.01.088.015.133.016h.006l.013-.002a.587.587 0 00.27-.074l.011-.004 2.554-1.483a.596.596 0 00.297-.516"+
        "V2.253a.595.595 0 00-.297-.516L12.293.257a.587.587 0 00-.591 0L9.148 1.737l-.01.01a.609.609 0 00-.109.083"+
        "l-.014.015a.632.632 0 00-.076.1c-.003.005-.008.01-.01.016a.57.57 0 00-.052.124l-.007.028a.612.612 0 00-.018.14"+
        "v1.483c0 .572-.307 1.105-.8 1.393a1.597 1.597 0 01-1.599 0l-1.276-.742a.603.603 0 00-.13-.053l-.028-.008"+
        "a.658.658 0 00-.133-.018h-.02a.57.57 0 00-.269.074c-.003.002-.008.002-.012.005L2.033 5.872a.596.596 0 00-.297.515"+
        "v2.966c0 .213.113.41.297.515z"+
        " M15.943 10.607a1.596 1.596 0 011.599 0l1.276.74c.041.025.085.04.13.055l.028.008c.043.01.088.016.133.018"+
        "h.005c.005 0 .01-.002.014-.003a.474.474 0 00.122-.016l.021-.005a.616.616 0 00.126-.052c.004-.002.009-.002.013-.005"+
        "l2.554-1.482a.597.597 0 00.297-.516V6.383a.596.596 0 00-.297-.515l-2.552-1.483a.587.587 0 00-.592 0"+
        "l-2.553 1.482-.011.008a.61.61 0 00-.108.084l-.014.016a.637.637 0 00-.076.1c-.003.005-.008.01-.01.016"+
        "a.57.57 0 00-.052.124l-.007.029a.612.612 0 00-.018.14v1.482c0 .572-.307 1.105-.8 1.393a1.597 1.597 0 01-1.599 0"+
        "l-1.276-.742a.584.584 0 00-.13-.053l-.028-.008a.62.62 0 00-.133-.018h-.02a.587.587 0 00-.269.074l-.012.004"+
        "L9.15 10a.596.596 0 00-.296.516v2.966c0 .212.112.409.296.515l2.554 1.483s.008.002.012.005c.04.022.082.04.126.052"+
        "l.02.004a.57.57 0 00.123.017l.014.002h.006c.054 0 .108-.01.16-.025a.587.587 0 00.13-.054l1.277-.741"+
        "a1.597 1.597 0 012.398 1.392v1.482c0 .049.007.095.019.14l.007.028a.619.619 0 00.051.125c.004.006.008.01.01.016"+
        "a.6.6 0 00.076.1l.014.015c.033.032.069.06.108.084.004.002.006.006.011.008l2.554 1.483a.59.59 0 00.593 0"+
        "l2.554-1.483a.597.597 0 00.296-.516v-2.965a.595.595 0 00-.296-.516l-2.554-1.483s-.008-.002-.012-.005"+
        "a.54.54 0 00-.126-.051c-.007-.003-.013-.003-.02-.005a.635.635 0 00-.125-.017h-.018a.557.557 0 00-.16.026"+
        "a.588.588 0 00-.13.053l-1.276.742a1.595 1.595 0 01-1.598 0 1.615 1.615 0 010-2.785l-.005-.001z"+
        " M14.848 18.265l-2.554-1.482-.012-.005a.526.526 0 00-.126-.052c-.007-.002-.014-.002-.02-.005"+
        "a.64.64 0 00-.124-.017h-.02a.56.56 0 00-.16.026.588.588 0 00-.13.053l-1.276.742a1.594 1.594 0 01-1.598 0"+
        "c-.493-.286-.8-.82-.8-1.393V14.65a.563.563 0 00-.018-.14l-.008-.028a.604.604 0 00-.051-.124l-.01-.017"+
        "a.603.603 0 00-.076-.1l-.014-.015a.596.596 0 00-.109-.084c-.003-.002-.005-.006-.01-.008L5.178 12.65"+
        "a.587.587 0 00-.591 0l-2.554 1.483a.596.596 0 00-.297.516v2.965c0 .213.113.41.297.516l2.554 1.483"+
        ".012.004a.618.618 0 00.267.074l.016.002h.007a.55.55 0 00.16-.026.584.584 0 00.129-.053l1.277-.742"+
        "a1.597 1.597 0 012.398 1.393v1.482c0 .05.007.095.019.14l.007.028c.013.044.03.085.051.125l.01.016"+
        "c.022.036.047.07.076.1l.014.015c.032.032.069.06.109.084l.01.008 2.554 1.483a.587.587 0 00.593 0"+
        "l2.554-1.483a.596.596 0 00.296-.515v-2.966a.596.596 0 00-.296-.516h-.002z");
    static readonly LinearGradientBrush CodexBrush=MakeLinear(12,0,12,24,
        new GradientStop(Color.FromRgb(0xB1,0xA7,0xFF),0),
        new GradientStop(Color.FromRgb(0x7A,0x9D,0xFF),.5),
        new GradientStop(Color.FromRgb(0x39,0x41,0xFF),1));
    static readonly LinearGradientBrush MiniMaxBrush=MakeLinear(0,12,24,12,
        new GradientStop(Color.FromRgb(0xE2,0x16,0x7E),0),
        new GradientStop(Color.FromRgb(0xFE,0x60,0x3C),1));
    static readonly LinearGradientBrush GeminiGreenBrush=MakeLinear(7,15.5,11,12,
        new GradientStop(Color.FromRgb(0x08,0xB9,0x62),0),
        new GradientStop(Color.FromArgb(0,0x08,0xB9,0x62),1));
    static readonly LinearGradientBrush GeminiRedBrush=MakeLinear(8,5.5,11.5,11,
        new GradientStop(Color.FromRgb(0xF9,0x45,0x43),0),
        new GradientStop(Color.FromArgb(0,0xF9,0x45,0x43),1));
    static readonly LinearGradientBrush GeminiYellowBrush=MakeLinear(3.5,13.5,17.5,12,
        new GradientStop(Color.FromRgb(0xFA,0xBC,0x12),0),
        new GradientStop(Color.FromArgb(0,0xFA,0xBC,0x12),.46));
    static readonly RadialGradientBrush AgGreen=MakeRadial(3.5,9.0,11.0,10.0,0x00,0xB9,0x5C,255);
    static readonly RadialGradientBrush AgYellow=MakeRadial(5.5,2.2,7.5,6.8,0xFF,0xE4,0x32,255);
    static readonly RadialGradientBrush AgGold=MakeRadial(11.5,0.6,8.2,6.8,0xFB,0xBC,0x04,230);
    static readonly RadialGradientBrush AgRed=MakeRadial(19.2,4.2,9.8,9.2,0xFC,0x41,0x3D,245);
    static readonly RadialGradientBrush AgTint=MakeRadial(21.5,13.5,8.0,7.0,0x74,0x9B,0xFF,170);
    internal static void DrawAntigravity(DrawingContext dc){
        dc.PushClip(AntigravityMark);
        dc.DrawRectangle(Ink("3186FF"),null,new Rect(0,0,24,24));
        dc.DrawRectangle(AgGreen,null,new Rect(0,0,24,24));
        dc.DrawRectangle(AgYellow,null,new Rect(0,0,24,24));
        dc.DrawRectangle(AgGold,null,new Rect(0,0,24,24));
        dc.DrawRectangle(AgRed,null,new Rect(0,0,24,24));
        dc.DrawRectangle(AgTint,null,new Rect(0,0,24,24));
        dc.Pop();
    }
    static Geometry MarkFor(string key){
        switch(key){
            case "codex":return CodexMark;
            case "claude":return ClaudeMark;
            case "gemini":return GeminiMark;
            case "antigravity":return AntigravityMark;
            case "cursor":return CursorMark;
            case "copilot":return CopilotMark;
            case "opencode":return OpenCodeMark;
            case "deepseek":return DeepSeekMark;
            case "qwen":return QwenMark;
            case "kimi":return KimiMark;
            case "zhipu":return ZhipuMark;
            case "minimax":return MiniMaxMark;
            case "grok":return GrokMark;
            case "cline":return ClineMark;
            case "devin":return DevinMark;
            default:return null;
        }
    }
    static Brush FillFor(string key){
        switch(key){
            case "codex":return CodexBrush;
            case "claude":return Ink("D97757");
            case "deepseek":return Ink("4D6BFE");
            case "qwen":return Ink("4E6BFF");
            case "zhipu":return Ink("506EFF");
            case "minimax":return MiniMaxBrush;
            default:return Ink("E5E7EB");
        }
    }
    internal void DrawAgentMark(DrawingContext dc,SessionRecord entry,double cx,double cy,double size=16.0,bool halo=false){
        string key=entry==null?"unknown":entry.AgentKey;
        if(entry!=null && entry.Ended){
            bool branded=key!="unknown";
            if(branded)DrawBrand(dc,entry,key,cx-1,cy-1,size,false);
            double offset=branded?size*0.33:0;
            DrawOutcomeMark(dc,cx+offset,cy+offset,entry.Completion.outcome,branded?0.76:1);
            return;
        }
        DrawBrand(dc,entry,key,cx,cy,size,halo);
    }
    void DrawBrand(DrawingContext dc,SessionRecord entry,string key,double cx,double cy,double size,bool halo){
        if(key=="kettu"){
            if(halo){
                double hs=size/20.0;
                dc.PushTransform(new TranslateTransform(cx-size/2,cy-size/2));
                dc.PushTransform(new ScaleTransform(hs,hs));
                dc.DrawGeometry(Ink("12141A"),new Pen(Ink("12141A"),3.8){LineJoin=PenLineJoin.Round},Ears);
                dc.Pop();dc.Pop();
            }
            Fox(dc,cx-size/2,cy-size/2,size);
            return;
        }
        if(key=="unknown"){
            var tile=new Rect(cx-size/2,cy-size/2,size,size);
            double rad=Math.Round(size*0.28,1);
            dc.DrawRoundedRectangle(Ink("232834"),new Pen(Ink(halo?"12141A":"2CFFFFFF"),halo?1.8:0.7),tile,rad,rad);
            var initial=Format(entry==null?"?":entry.AgentInitial,Math.Max(8.5,size*0.64),"E5E7EB",true);
            dc.DrawText(initial,new Point(cx-initial.Width/2,cy-initial.Height/2));
            return;
        }
        var geo=MarkFor(key);
        double s=size/24.0;
        dc.PushTransform(new TranslateTransform(cx-size/2,cy-size/2));
        dc.PushTransform(new ScaleTransform(s,s));
        if(halo){
            dc.DrawGeometry(Ink("12141A"),new Pen(Ink("12141A"),3.6/s){LineJoin=PenLineJoin.Round},geo);
        }
        if(key=="antigravity"){
            DrawAntigravity(dc);
        }else if(key=="gemini"){
            dc.DrawGeometry(Ink("3186FF"),null,GeminiMark);
            dc.DrawGeometry(GeminiGreenBrush,null,GeminiMark);
            dc.DrawGeometry(GeminiRedBrush,null,GeminiMark);
            dc.DrawGeometry(GeminiYellowBrush,null,GeminiMark);
        }else{
            dc.DrawGeometry(FillFor(key),null,geo);
        }
        dc.Pop();dc.Pop();
    }

    static void DrawOutcomeMark(DrawingContext dc,double x,double y,string outcome,double scale){
        var center=new Point(x,y);
        dc.DrawEllipse(Ink("12141A"),null,center,8*scale,8*scale);
        if(outcome=="end_turn"){DrawDoneCheck(dc,x,y,scale);return;}
        bool failed=outcome=="error" || outcome=="failed";
        var pen=new Pen(Ink(failed?"FCA5A5":"A9B4C5"),1.35*scale){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        dc.DrawEllipse(Ink(failed?"26F87171":"169EA8B8"),pen,center,6.2*scale,6.2*scale);
        double dx=2.4*scale,dy=failed?dx:0;
        dc.DrawLine(pen,new Point(x-dx,y-dy),new Point(x+dx,y+dy));
        if(failed)dc.DrawLine(pen,new Point(x-dx,y+dy),new Point(x+dx,y-dy));
    }

    static void DrawDoneCheck(DrawingContext dc,double cx,double cy,double s){
        dc.DrawEllipse(Ink("264FD18B"),new Pen(Ink("52C48A"),1.15*s),new Point(cx,cy),6.2*s,6.2*s);
        var g=new StreamGeometry();
        using(var p=g.Open()){
            p.BeginFigure(new Point(cx-2.7*s,cy+0.2*s),false,false);
            p.LineTo(new Point(cx-0.6*s,cy+2.2*s),true,false);
            p.LineTo(new Point(cx+3.0*s,cy-2.0*s),true,false);
        }
        g.Freeze();
        dc.DrawGeometry(null,new Pen(Ink("65D8A0"),1.35*s){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round},g);
    }

    // View 1: V27 Collapsed Capsule / Notch
    void DrawCompact(DrawingContext dc,double w,double h){
        double cy=h/2.0;
        double padX=SizeTier==0?10:12;
        bool approval=!demo && approvalCount>0;
        bool notice=!ended && activeToast!=null && !LiveActivity && CompletionNotice && !approval;
        int todoCount=approval?Math.Max(approvalCount,waiting):waiting;
        int runCount=ended?0:active;
        bool idle=job==null || job.state=="idle";
        bool privacyMode=!TitlesVisible && !demo && !idle && !notice;

        // Right meta (.capMeta) drawn right-to-left so left title never overlaps
        double right=w-padX;
        bool hotCap=hoverPoint.HasValue && new Rect(0,0,w,h).Contains(hoverPoint.Value);
        // Far-right lightweight expand chevron v (#75FFFFFF, hover #DCFFFFFF)
        DrawChevron(dc,right,cy,false,hotCap?"DCFFFFFF":"75FFFFFF",7.5,4.0);
        right-=14;

        if(notice){
            var nFt=Format(activeToast.Kind=="done"?"完成":"结束",11.5,activeToast.Kind=="done"?"78D8C6":"9EA8B8",true);
            right-=nFt.Width;
            dc.DrawText(nFt,new Point(right,cy-nFt.Height/2.0));
            right-=8;
        }else if(ended && todoCount==0 && runCount==0){
            var eFt=Format(removed>1?removed+" 已结束":job.Completion.Label,11.5,removed>1?"9EA8B8":job.Completion.Color,true);
            right-=eFt.Width;
            dc.DrawText(eFt,new Point(right,cy-eFt.Height/2.0));
            right-=8;
        }else if(!idle){
            bool showSoloPlan=todoCount==0 && runCount<=1 && options.ShowPlan && job!=null && job.HasPlan;
            if(showSoloPlan){
                right=DrawV27PlanRing(dc,job.plan.done,job.plan.total,right,cy);
            }else{
                if(runCount>0){
                    var runFt=Format(runCount+" 运行",SizeTier==0?11.0:11.5,"78D8C6",true);
                    right-=runFt.Width;
                    dc.DrawText(runFt,new Point(right,cy-runFt.Height/2.0));
                    if(todoCount==0){
                        right-=6.5;
                        DrawBreathDot(dc,right,cy,"78D8C6",true);
                        right-=8;
                    }else{
                        right-=7;
                    }
                }
                if(todoCount>0 && runCount>0){
                    // Crisp 1x11px vertical divider #29FFFFFF
                    dc.DrawRectangle(Ink("29FFFFFF"),null,new Rect(right-0.5,cy-5.5,1.0,11.0));
                    right-=7;
                }
                if(todoCount>0){
                    var todoFt=Format(todoCount+" 待办",SizeTier==0?11.0:11.5,"F2BD83",true);
                    right-=todoFt.Width;
                    dc.DrawText(todoFt,new Point(right,cy-todoFt.Height/2.0));
                    right-=7;
                    DrawBreathDot(dc,right,cy,"F2BD83",false);
                    right-=8;
                }
            }
        }

        // Left lead (.capLead): focus icon/BOT badge + clean soft white #EEF1F6 name
        double left=padX;
        string focusText;
        if(privacyMode){
            DrawLockIcon(dc,left+7,cy,"9EA8B8");
            left+=20;
            focusText="隐私模式";
        }else if(notice || idle){
            if(notice)DrawOutcomeMark(dc,left+8,cy,activeToast.Kind=="done"?"end_turn":null,1);
            else Fox(dc,left,cy-8,16);
            left+=22;
            focusText=notice?(activeToast.Kind=="done"?"本轮完成":"本轮已结束"):"Kettu · 空闲";
        }else if(ended){
            DrawAgentMark(dc,job,left+8,cy);
            left+=22;
            string doneTitle=TitlesVisible && job!=null?SessionTitles.Clean(job.title):null;
            focusText=String.IsNullOrEmpty(doneTitle)?Identity(job):doneTitle;
        }else{
            // Determine whether focus is a Bot group or an independent session
            SessionGroup focusBot=null;
            int focusBotIdx=-1;
            if(HasStructuredGroups){
                for(int i=0;i<groups.Bots.Length;i++){
                    var g=groups.Bots[i];
                    if(!HasActiveGroup(g))continue;
                    if(focusBot==null || g.Children.Any(c=>c.IsWaiting) || (g.Main!=null && g.Main.IsWaiting)){
                        focusBot=g;focusBotIdx=i;
                        if(g.Children.Any(c=>c.IsWaiting) || (g.Main!=null && g.Main.IsWaiting))break;
                    }
                }
            }
            if(focusBot!=null || (job!=null && job.IsBotSession)){
                DrawBotBadge(dc,left+12,cy);
                left+=31;
                focusText=focusBot!=null?BotDisplayName(focusBot.Bot,focusBotIdx):(BotNameForSession(job)??CleanTitleOrAgent(job));
            }else{
                DrawAgentMark(dc,job,left+8,cy,16,false);
                left+=22;
                focusText=CleanTitleOrAgent(job);
            }
        }
        double avail=Math.Max(20,right-left);
        Text(dc,focusText,left,cy,SizeTier==0?11.5:12.5,"EEF1F6",avail,true);
    }

    // Toast grown card (kept crisp in V27 palette)
    void DrawGrown(DrawingContext dc,double w){
        var n=activeToast;
        string fg=n.Kind=="error"?"FCA5A5":n.Kind=="limit"?"F2BD83":n.Kind=="done"?"78D8C6":"9EA8B8";
        string bg=n.Kind=="error"?"26F87171":n.Kind=="limit"?"24F5B971":n.Kind=="done"?"2278D8C6":"1AFFFFFF";
        string rim=n.Kind=="error"?"48F87171":n.Kind=="limit"?"48F5B971":n.Kind=="done"?"4478D8C6":"24FFFFFF";
        string tag=n.Kind=="error"?"执行出错":n.Kind=="limit"?"额度预警":n.Kind=="done"?"本轮完成":"本轮结束";
        if(n.Kind=="limit")Fox(dc,Pad,12.5,15);
        else DrawOutcomeMark(dc,Pad+7.5,20,n.Kind=="done"?"end_turn":n.Kind,1);
        var tagFt=Format(tag,11,fg,true);
        var pillRect=new Rect(Pad+22,10.5,tagFt.Width+20,19);
        dc.DrawRoundedRectangle(Ink(bg),new Pen(Ink(rim),0.7),pillRect,9.5,9.5);
        Box(dc,pillRect.X+7,pillRect.Y+6.7,5.5,5.5,2.75,fg);
        dc.DrawText(tagFt,new Point(pillRect.X+15,pillRect.Y+(pillRect.Height-tagFt.Height)/2.0));
        double rx=w-Pad;
        if(n.Paused){
            var pFt=Format("已暂停",10.5,"8E97A8",false);
            rx-=pFt.Width;
            dc.DrawText(pFt,new Point(rx,20-pFt.Height/2.0));
            rx-=6;
        }
        if(toastQueued>0){
            string q="+"+toastQueued;
            var qFt=Format(q,10.5,"CBD5E1",false,true);
            double qW=qFt.Width+10;
            rx-=qW;
            Box(dc,rx,12,qW,16,8,"18FFFFFF");
            dc.DrawText(qFt,new Point(rx+5,20-qFt.Height/2.0));
        }
        string title=!TitlesVisible || String.IsNullOrEmpty(n.Title)?tag:n.Title;
        double titleMax=w-Pad*2;
        Text(dc,title,Pad,42,12.5,"EEF1F6",titleMax,true);
        string body=LocalizeOutcome(TitlesVisible?n.Body:null,n.Kind);
        if(!String.IsNullOrEmpty(body))Text(dc,body,Pad,60,11.5,"9EA8B8",titleMax,false);
    }

    const string RemotePrefix="远程 · ";
    internal string SourceLabel(SessionRecord entry){
        if(!options.ShowSource)return null;
        if(entry.TargetLocal)return entry.Ended?null:"本机";
        return TitlesVisible && entry.deviceLabel!=null?RemotePrefix+entry.deviceLabel:"远程";
    }
    internal string RowDetails(SessionRecord entry,double available,double size,bool hostChild=false){
        string source=hostChild?null:SourceLabel(entry);
        string model=options.ShowModel && TitlesVisible?entry.ModelLabel():null;
        string duration=options.ShowDuration?entry.CompactDuration(now):null;
        while(available>0){
            string text=String.Join(" · ",new[]{source,model,duration}.Where(p=>!String.IsNullOrEmpty(p)));
            if(text.Length==0)return null;
            if(Math.Ceiling(Format(text,size,"909BAD",false).Width)<=available)return text;
            if(source=="本机")source=null;
            else if(source!=null && !entry.TargetLocal){
                // Measure the whole line, preserving text elements and the duration when possible.
                int[] starts=System.Globalization.StringInfo.ParseCombiningCharacters(source);
                string suffix="…"+text.Substring(source.Length);
                string best=null;
                for(int lo=RemotePrefix.Length+1,hi=starts.Length-1;lo<=hi;){
                    int mid=(lo+hi)/2;
                    string candidate=source.Substring(0,starts[mid])+suffix;
                    if(Math.Ceiling(Format(candidate,size,"909BAD",false).Width)<=available){
                        best=candidate;
                        lo=mid+1;
                    }else hi=mid-1;
                }
                if(best!=null)return best;
                if(model!=null)model=null;
                else if(duration!=null)duration=null;
                else if(source!="远程")source="远程";
                else break;
            }
            else if(model!=null)model=null;
            else break;
        }
        return null;
    }
    double DrawDetails(DrawingContext dc,SessionRecord entry,double right,double cy,double available,double size,bool hostChild=false){
        string details=RowDetails(entry,available-10,size,hostChild);
        if(details==null)return right;
        var ft=Format(details,size,hostChild?"748094":"909BAD",false);
        dc.DrawText(ft,new Point(right-ft.Width,cy-ft.Height/2));
        return right-Math.Ceiling(ft.Width)-10;
    }
    void DrawSecondLine(DrawingContext dc,SessionRecord entry,double x,double right,double cy,bool single=false,bool hostChild=false){
        string status=hostChild || entry.IsWaiting?entry.StateLabel:Subtitle(entry)??entry.StateLabel;
        double limit=DrawDetails(dc,entry,right,cy,right-x-72,11,hostChild);
        Text(dc,status,x,cy,SubSize+(single?0.5:0),entry.IsWaiting?"EBB474":single?"D7DEE9":"9EA8B8",limit-x,false);
    }

    void DrawSingleSession(DrawingContext dc,double w){
        lastItems.Clear();
        lastApprovalSummaryRect=Rect.Empty;
        lastDoneToggleRect=Rect.Empty;
        double wy=0;
        if(!String.IsNullOrEmpty(inlineWhisperText)){
            var wr=new Rect(Pad-4,6,w-(Pad-4)*2,24);
            dc.DrawRoundedRectangle(Ink("0DFFFFFF"),new Pen(Ink("16FFFFFF"),0.8),wr,8,8);
            string wd=inlineWhisperKind=="error"?"FCA5A5":inlineWhisperKind=="limit"?"F2BD83":inlineWhisperKind=="done"?"78D8C6":"9EA8B8";
            Box(dc,wr.X+9,wr.Y+9.2,5.5,5.5,2.8,wd);
            Text(dc,inlineWhisperText,wr.X+20,wr.Y+12,11,"CBD5E1",wr.Width-28,false);
            wy=30;
        }
        var entry=job;
        bool hasWaitBtn=entry.NeedsAuthorization && !demo;
        double topY=wy+22;
        double stepY=wy+53;

        // Top bar right: [done/total] + [收起 ^] aligned strictly to RightX
        lastCollapseRect=DrawCollapseButton(dc,RightX,topY);
        double topRight=lastCollapseRect.Left-10;
        bool showPlan=options.ShowPlan && entry.HasAnyPlan && !hasWaitBtn;
        if(showPlan){
            var denFt=Format("/"+entry.plan.total,12.0,"7F8A9C",false);
            var numFt=Format(entry.plan.done.ToString(),12.0,"E6EDF5",true);
            double denX=topRight-denFt.Width;
            double numX=denX-numFt.Width;
            dc.DrawText(denFt,new Point(denX,topY-denFt.Height/2.0));
            dc.DrawText(numFt,new Point(numX,topY-numFt.Height/2.0));
            topRight=numX-10;
        }

        // Top bar left: BOT badge or 16x16 brand icon + task/Bot name (#EEF1F6)
        double nameX;
        if(entry.IsBotSession && !entry.Ended){
            DrawBotBadge(dc,Pad+12,topY);
            nameX=Pad+32;
        }else{
            DrawAgentMark(dc,entry,Pad+8,topY,16,false);
            nameX=Pad+24;
        }
        string title=TitlesVisible?SessionTitles.Clean(entry.title):null;
        if(String.IsNullOrEmpty(title))title=entry.IsBotSession?(BotNameForSession(entry)??Identity(entry)):Identity(entry);
        Text(dc,title,nameX,topY,TitleSize,"EEF1F6",Math.Max(20,topRight-nameX),true);

        double stepRight=RightX;
        if(hasWaitBtn){
            var button=DrawAmberPillButton(dc,WaitButtonLabel(entry),RightX,stepY,hoverPoint.HasValue && WaitActionRect(0).Contains(hoverPoint.Value));
            stepRight=button.Left-10;
        }
        if(!entry.Ended)DrawBreathDot(dc,Pad+2.5,stepY,entry.IsWaiting?"F2BD83":"78D8C6",!entry.IsWaiting && !entry.Ended && entry.state!="idle");
        DrawSecondLine(dc,entry,entry.Ended?Pad:Pad+13,stepRight,stepY,true);
        double curY=wy+72;
        // Bottom segmented rounded progress bar (ONLY when HasAnyPlan && ShowPlan)
        if(showPlan){
            double barY=curY+4;
            double barH=3.5, gap=4.0;
            int totalSegs=Math.Min(entry.plan.total,16);
            double totalW=RightX-Pad;
            double segW=(totalW-gap*(totalSegs-1))/totalSegs;
            int doneSegs=entry.plan.total<=16?entry.plan.done:(int)Math.Floor((double)entry.plan.done/entry.plan.total*totalSegs);
            int curSeg;
            if(entry.plan.current.HasValue && entry.plan.current.Value>=1 && entry.plan.current.Value<=entry.plan.total){
                curSeg=entry.plan.total<=16?entry.plan.current.Value-1:(int)Math.Min(totalSegs-1,Math.Floor((double)(entry.plan.current.Value-1)/entry.plan.total*totalSegs));
            }else{
                curSeg=Math.Min(totalSegs-1,doneSegs);
            }
            bool allDone=entry.plan.done>=entry.plan.total;
            for(int i=0;i<totalSegs;i++){
                double sx=Pad+i*(segW+gap);
                string hex=i<doneSegs?"66CCB9":(!allDone && i==curSeg?"92F0DE":"1CFFFFFF");
                dc.DrawRoundedRectangle(Ink(hex),null,new Rect(sx,barY,Math.Max(2,segW),barH),1.75,1.75);
            }
        }
    }

    // Approval header (View 4 Top Bar) & Multi-session header (View 2 Top Bar)
    void DrawHeader(DrawingContext dc,double w){
        if(approvalOpen){
            double cy=ApprovalHeader/2.0;
            var backRect=ApprovalBackRect;
            bool backHot=hoverPoint.HasValue && backRect.Contains(hoverPoint.Value);
            if(backHot)dc.DrawRoundedRectangle(Ink("16FFFFFF"),null,backRect,7,7);
            double bcx=backRect.X+backRect.Width/2.0;
            string backColor=backHot?"EEF1F6":"9EA8B8";
            var backPen=new Pen(Ink(backColor),1.45){
                StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round
            };
            dc.DrawLine(backPen,new Point(bcx+4.4,cy),new Point(bcx-3.8,cy));
            var arrowHead=new StreamGeometry();
            using(var p=arrowHead.Open()){
                p.BeginFigure(new Point(bcx-0.4,cy-3.5),false,false);
                p.LineTo(new Point(bcx-4.0,cy),true,false);
                p.LineTo(new Point(bcx-0.4,cy+3.5),true,false);
            }
            arrowHead.Freeze();
            dc.DrawGeometry(null,backPen,arrowHead);

            double shieldCx=backRect.Right+14.0;
            if(waitFeedbackMode){
                if(waitFeedbackAuth)DrawShieldIcon(dc,shieldCx,cy,"F2BD83");
                else DrawClockIcon(dc,shieldCx,cy,"F2BD83");
                string headTitle=String.IsNullOrEmpty(waitFeedbackHeaderTitle)?(waitFeedbackAuth?"等待授权":"待处理会话"):waitFeedbackHeaderTitle;
                var titleFt=Format(headTitle,TitleSize,"EEF1F6",true);
                double tx=shieldCx+12.5;
                dc.DrawText(titleFt,new Point(tx,cy-titleFt.Height/2.0));
                tx+=titleFt.Width+8;
                var tagFt=Format("需在 Kettu 处理",10.5,"F2BD83",false);
                var tagRect=new Rect(tx,cy-9.0,tagFt.Width+12,18.0);
                dc.DrawRoundedRectangle(Ink("18F5B971"),new Pen(Ink("38F5B971"),1.0),tagRect,5,5);
                dc.DrawText(tagFt,new Point(tagRect.X+6,cy-tagFt.Height/2.0));
                dc.DrawLine(new Pen(Ink("12FFFFFF"),1.0),new Point(Pad,ApprovalHeader-0.5),new Point(RightX,ApprovalHeader-0.5));
                return;
            }
            DrawShieldIcon(dc,shieldCx,cy,"F2BD83");
            var appTitleFt=Format("命令审批",TitleSize,"EEF1F6",true);
            double atx=shieldCx+12.5;
            dc.DrawText(appTitleFt,new Point(atx,cy-appTitleFt.Height/2.0));
            atx+=appTitleFt.Width+8;
            // Soft micro-tag (Shell / tool)
            string toolRaw=currentApproval!=null && !String.IsNullOrEmpty(currentApproval.tool)?currentApproval.tool:"Shell";
            string toolLabel=toolRaw.Equals("shell",StringComparison.OrdinalIgnoreCase)?"Shell":toolRaw;
            var toolTagFt=Format(toolLabel,10.5,"CBD5E1",false);
            var toolTagRect=new Rect(atx,cy-9.0,toolTagFt.Width+12,18.0);
            dc.DrawRoundedRectangle(Ink("14FFFFFF"),new Pen(Ink("1FFFFFFF"),1.0),toolTagRect,5,5);
            dc.DrawText(toolTagFt,new Point(toolTagRect.X+6,cy-toolTagFt.Height/2.0));
            int totalCards=Math.Max(approvalTotal,approvalCount);
            if(totalCards>1 && currentApproval!=null){
                atx=toolTagRect.Right+6;
                int shownIdx=Math.Max(1,Math.Min(totalCards,approvalIndex+1));
                var cntFt=Format(shownIdx+"/"+totalCards,10.5,"9EA8B8",false,true);
                dc.DrawText(cntFt,new Point(atx,cy-cntFt.Height/2.0));
            }
            // Right: Clock icon + countdown 剩余 MM:SS (#F2B46D)
            if(currentApproval!=null){
                long rem=Math.Max(0,(currentApproval.expiresAt-NativeStdio.NowMs+999)/1000);
                string cdText=String.Format("剩余 {0:D2}:{1:D2}",rem/60,rem%60);
                var cdFt=Format(cdText,11.5,"F2B46D",true,true);
                double cdX=RightX-cdFt.Width;
                dc.DrawText(cdFt,new Point(cdX,cy-cdFt.Height/2.0));
                DrawClockIcon(dc,cdX-10,cy,"F2B46D");
            }
            dc.DrawLine(new Pen(Ink("12FFFFFF"),1.0),new Point(Pad,ApprovalHeader-0.5),new Point(RightX,ApprovalHeader-0.5));
            return;
        }

        // View 2 Multi-Session Top Bar
        double h=Header;
        double mcy=h/2.0;
        lastCollapseRect=DrawCollapseButton(dc,RightX,mcy);

        double lx=Pad;
        lastApprovalSummaryRect=Rect.Empty;
        if(demo){
            Text(dc,"模拟演示",lx,mcy,12.0,"EEF1F6",160,true);
        }else if(approvalCount>0){
            double startX=lx;
            var todoFt=Format(approvalCount+" 待审批",12.0,"F2BD83",true);
            lastApprovalSummaryRect=new Rect(startX-4,mcy-12,10+todoFt.Width+8,24);
            if(hoverPoint.HasValue && lastApprovalSummaryRect.Contains(hoverPoint.Value))
                dc.DrawRoundedRectangle(Ink("16FFFFFF"),null,lastApprovalSummaryRect,7,7);
            DrawBreathDot(dc,lx+2.5,mcy,"F2BD83",false);
            lx+=10;
            dc.DrawText(todoFt,new Point(lx,mcy-todoFt.Height/2.0));
            lx+=todoFt.Width;
            if(waiting>approvalCount){
                lx+=6;
                var sepW=Format("·",12.0,"64748B",false);
                dc.DrawText(sepW,new Point(lx,mcy-sepW.Height/2.0));
                lx+=sepW.Width+6;
                var waitFt=Format(waiting+" 待处理",12.0,"EBB474",false);
                if(lx+waitFt.Width<=lastCollapseRect.Left-6){
                    dc.DrawText(waitFt,new Point(lx,mcy-waitFt.Height/2.0));
                    lx+=waitFt.Width;
                }
            }
            if(active>0){
                lx+=6;
                var sepFt=Format("·",12.0,"64748B",false);
                var runFt=Format(active+" 运行中",12.0,"9AA4B5",false);
                if(lx+sepFt.Width+6+runFt.Width<=lastCollapseRect.Left-6){
                    dc.DrawText(sepFt,new Point(lx,mcy-sepFt.Height/2.0));
                    lx+=sepFt.Width+6;
                    dc.DrawText(runFt,new Point(lx,mcy-runFt.Height/2.0));
                }
            }
        }else if(waiting>0){
            DrawBreathDot(dc,lx+2.5,mcy,"F2BD83",false);
            lx+=10;
            var waitFt=Format(waiting+" 待处理",12.0,"F2BD83",true);
            dc.DrawText(waitFt,new Point(lx,mcy-waitFt.Height/2.0));
            lx+=waitFt.Width;
            if(active>0){
                lx+=6;
                var sepFt=Format("·",12.0,"64748B",false);
                dc.DrawText(sepFt,new Point(lx,mcy-sepFt.Height/2.0));
                lx+=sepFt.Width+6;
                var runFt=Format(active+" 运行中",12.0,"9AA4B5",false);
                dc.DrawText(runFt,new Point(lx,mcy-runFt.Height/2.0));
            }
        }else if(active>0){
            DrawBreathDot(dc,lx+2.5,mcy,"78D8C6",true);
            lx+=10;
            var runFt=Format(active+" 运行中",12.0,"9AA4B5",true);
            dc.DrawText(runFt,new Point(lx,mcy-runFt.Height/2.0));
        }else if(HistoryOnly || DoneItems.Length>0){
            var back=ReturnRecentRect;
            if(!back.IsEmpty){
                bool hot=hoverPoint.HasValue && back.Contains(hoverPoint.Value);
                string color=hot?"EEF1F6":"9EA8B8";
                double chevW=4.2, chevH=8.0, gap=5.0;
                var g=new StreamGeometry();
                using(var p=g.Open()){
                    p.BeginFigure(new Point(lx+chevW,mcy-chevH/2.0),false,false);
                    p.LineTo(new Point(lx,mcy),true,false);
                    p.LineTo(new Point(lx+chevW,mcy+chevH/2.0),true,false);
                }
                g.Freeze();
                var pen=new Pen(Ink(color),1.4){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
                dc.DrawGeometry(null,pen,g);
                var labelFt=Format("返回最近",11.5,color,false);
                dc.DrawText(labelFt,new Point(lx+chevW+gap,mcy-labelFt.Height/2.0));
            }else{
                Text(dc,"最近会话",lx,mcy,12.0,"9AA4B5",160,true);
            }
        }else{
            Text(dc,"Kettu Pulse",lx,mcy,12.0,"EEF1F6",160,true);
        }
    }

    internal void UpdateHoverRow(Point? pt){
        // Keep the pointer in card coordinates so scrolling can change the hovered item.
        hoverPoint=pt;
    }

    internal string EndTime(RecentDoneRecord rec){
        if(rec.timeUnknown || rec.endedAt<=0 || rec.endedAt>253402300799999L)return "";
        var local=DateTimeOffset.FromUnixTimeMilliseconds(rec.endedAt).LocalDateTime;
        var today=now>0?DateTimeOffset.FromUnixTimeMilliseconds(now).LocalDateTime.Date:DateTime.Today;
        return local.ToString(local.Date==today?"HH:mm":local.Year==today.Year?"MM-dd HH:mm":"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture);
    }
    void DrawHistoryRow(DrawingContext dc,SessionRecord entry,double y,double height,int index,bool selectable){
        var rec=entry.Completion;
        double cy=y+height/2;
        var rect=new Rect(Pad-8,y,CardWidth-(Pad-8)*2,height-2);
        if((selectable && selectedIndex==index) || ListHover(rect))
            dc.DrawRoundedRectangle(Ink(selectable && selectedIndex==index?"245B9AFF":"0EFFFFFF"),null,rect,9,9);
        DrawAgentMark(dc,entry,SlotCx,cy);
        string title=TitlesVisible?SessionTitles.Clean(rec.title):null;
        if(String.IsNullOrEmpty(title))title=entry.AgentKey=="unknown"?"会话 "+(index+1):entry.Agent;
        if(!entry.TargetLocal)title=SourceLabel(entry)??title;
        var time=Format(EndTime(rec),11,"8994A5",false);
        var status=Format(rec.Label,11,rec.Color,false);
        double tx=RightX-time.Width;
        double sx=tx-(time.Width>0?12:0)-status.Width;
        dc.DrawText(time,new Point(tx,cy-time.Height/2));
        dc.DrawText(status,new Point(sx,cy-status.Height/2));
        Text(dc,title,TextX,cy,TitleSize-0.5,"EEF1F6",sx-TextX-10,true);
    }
    void DrawHistoryEntries(DrawingContext dc,List<HistoryEntry> entries,ref double y,double rowH,double childH,bool selectable){
        int flatIdx=0;
        int fallbackIdx=0;
        double viewTop=Header+scrollOffset;
        double viewBottom=viewTop+ViewportHeight;
        for(int i=0;i<entries.Count;i++){
            var e=entries[i];
            if(i>0 && (e.IsGroup || entries[i-1].IsGroup))y+=4;
            if(!e.IsGroup){
                var row=e.Solo;
                var rect=new Rect(Pad-8,y,CardWidth-(Pad-8)*2,rowH-2);
                int rowFlat=selectable?flatIdx:-1;
                lastItems.Add(new LayoutItem{Kind="history",Session=row,Bounds=rect,FlatIndex=rowFlat});
                if(y+rowH>viewTop && y<viewBottom)
                    DrawHistoryRow(dc,row,y,rowH,selectable?flatIdx:fallbackIdx,selectable);
                if(selectable)flatIdx++;
                fallbackIdx++;
                y+=rowH;
                continue;
            }
            bool hasKids=e.Children.Count>0;
            bool folded=Folded(e);
            bool remote=e.HostId!=null;
            var headerRect=new Rect(Pad-8,y,CardWidth-(Pad-8)*2,rowH-2);
            var arrow=hasKids?new Rect(RightX-24,y,32,rowH):Rect.Empty;
            var mainRect=hasKids?new Rect(Pad-8,y,arrow.Left-(Pad-8),rowH-2):headerRect;
            int mainFlat=selectable && e.MainTarget!=null?flatIdx:-1;
            if(remote)lastItems.Add(new LayoutItem{Kind="hrhost",Bounds=headerRect,HostId=e.HostId});
            else if(hasKids)lastItems.Add(new LayoutItem{Kind="hist_bot_header",Bounds=arrow,BotId=e.BotId});
            if(e.MainTarget!=null){
                lastItems.Add(new LayoutItem{Kind="hist_bot_main",Bounds=mainRect,BotId=e.BotId,Session=e.MainTarget,FlatIndex=mainFlat});
                if(selectable)flatIdx++;
            }
            double hMidY=y+rowH/2.0;
            double badgeBottom=hMidY+10;
            if(y+rowH>viewTop && y<viewBottom){
                bool selected=selectable && mainFlat>=0 && selectedIndex==mainFlat;
                bool hot=(remote && ListHover(headerRect)) || (hasKids && ListHover(arrow)) || (e.MainTarget!=null && ListHover(mainRect));
                if(selected)dc.DrawRoundedRectangle(Ink("245B9AFF"),null,headerRect,9,9);
                else if(hot)dc.DrawRoundedRectangle(Ink("0EFFFFFF"),null,headerRect,9,9);
                if(remote)DrawHostBadge(dc,SlotCx,hMidY);else DrawBotBadge(dc,SlotCx,hMidY);
                double rx=RightX;
                if(hasKids){
                    DrawChevron(dc,rx,hMidY,!folded,remote?"9AA8BC":"B7B2E8",8.0,4.3);
                    rx-=18;
                }
                var headerComp=e.Main!=null && e.Main.Completion!=null?e.Main.Completion:(remote && hasKids?e.Children[0].Completion:null);
                if(headerComp!=null){
                    var mTime=Format(EndTime(headerComp),11,"8994A5",false);
                    var mStatus=Format(headerComp.Label,11,headerComp.Color,false);
                    double tx=rx-mTime.Width;
                    double sx=tx-(mTime.Width>0?10:0)-mStatus.Width;
                    dc.DrawText(mTime,new Point(tx,hMidY-mTime.Height/2.0));
                    dc.DrawText(mStatus,new Point(sx,hMidY-mStatus.Height/2.0));
                    rx=sx-8;
                }else if(hasKids){
                    var cFt=Format(String.Format("{0} 项任务",e.Children.Count),11,"8994A5",false);
                    double cx=rx-cFt.Width;
                    dc.DrawText(cFt,new Point(cx,hMidY-cFt.Height/2.0));
                    rx=cx-8;
                }
                string bName=remote?HostTitle(e.Children[0]):HistoryBotDisplayName(e);
                if(remote){
                    string foldText=hasKids && folded?String.Format("· {0} 项",e.Children.Count):null;
                    DrawRemoteHostHeaderTitle(dc,bName,HasHostRemoteTag(e.Children[0]),foldText,TextX,hMidY,TitleSize-0.5,rx);
                }else if(hasKids && folded && e.Main!=null){
                    var foldFt=Format(String.Format("· {0} 项",e.Children.Count),11,"8994A5",false);
                    var nameFt=Format(bName,TitleSize-0.5,"EEF1F6",true);
                    double maxNameW=Math.Max(20,rx-TextX-foldFt.Width-6);
                    double drawnNameW=Math.Min(nameFt.Width,maxNameW);
                    Text(dc,bName,TextX,hMidY,TitleSize-0.5,"EEF1F6",maxNameW,true);
                    if(TextX+drawnNameW+6+foldFt.Width<=rx)
                        dc.DrawText(foldFt,new Point(TextX+drawnNameW+6,hMidY-foldFt.Height/2.0));
                }else{
                    Text(dc,bName,TextX,hMidY,TitleSize-0.5,"EEF1F6",Math.Max(20,rx-TextX),true);
                }
            }
            y+=rowH;
            if(hasKids && !folded){
                y+=2;
                double childCardLeft=ChildCardX;
                double childIconCx=childCardLeft+ChildIconOffset;
                double childTextX=childCardLeft+ChildTextOffset;
                double lastChildMidY=y;
                var names=remote?HostChildTitles(e.Children):null;
                for(int ci=0;ci<e.Children.Count;ci++){
                    var child=e.Children[ci];
                    var crec=child.Completion;
                    var cRect=new Rect(childCardLeft,y,RightX+8-childCardLeft,childH);
                    double cMidY=y+childH/2.0;
                    lastChildMidY=cMidY;
                    int childFlat=selectable?flatIdx:-1;
                    lastItems.Add(new LayoutItem{Kind="hist_bot_child",Bounds=cRect,BotId=e.BotId,Session=child,FlatIndex=childFlat});
                    if(y+childH>viewTop && y<viewBottom){
                        bool selected=selectable && childFlat>=0 && selectedIndex==childFlat;
                        bool hot=ListHover(cRect);
                        if(selected)dc.DrawRoundedRectangle(Ink("245B9AFF"),null,cRect,9,9);
                        else if(hot)dc.DrawRoundedRectangle(Ink("0EFFFFFF"),null,cRect,9,9);
                        DrawAgentMark(dc,child,childIconCx,cMidY,ChildIconSize,false);
                        string cTitle=TitlesVisible?SessionTitles.Clean(crec.title):null;
                        if(String.IsNullOrEmpty(cTitle))cTitle=child.AgentKey=="unknown"?"会话 "+(fallbackIdx+1):child.Agent;
                        var cTime=Format(EndTime(crec),10.5,"8994A5",false);
                        var cStatus=Format(crec.Label,10.5,crec.Color,false);
                        double tx=RightX-cTime.Width;
                        double sx=tx-(cTime.Width>0?10:0)-cStatus.Width;
                        dc.DrawText(cTime,new Point(tx,cMidY-cTime.Height/2.0));
                        dc.DrawText(cStatus,new Point(sx,cMidY-cStatus.Height/2.0));
                        if(remote){
                            double width=sx-childTextX-8;
                            double titleWidth=Format(names[ci],TitleSize-0.8,"EEF1F6",true).Width;
                            double limit=DrawDetails(dc,child,sx-8,cMidY,width-titleWidth,10.5,true);
                            DrawHostChildTitle(dc,names[ci],childTextX,cMidY,TitleSize-0.8,limit-childTextX);
                        }else Text(dc,cTitle,childTextX,cMidY,TitleSize-0.8,"EEF1F6",Math.Max(20,sx-childTextX-8),true);
                    }
                    if(selectable)flatIdx++;
                    fallbackIdx++;
                    y+=childH+(ci<e.Children.Count-1?ChildGap:0);
                }
                if(lastChildMidY>badgeBottom && lastChildMidY>viewTop && badgeBottom<viewBottom){
                    dc.DrawLine(new Pen(Ink(remote?"3394A3B8":"47B9B1FA"),1.5){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},
                        new Point(SlotCx,badgeBottom),new Point(SlotCx,lastChildMidY));
                }
                y+=4;
            }
        }
    }
    void DrawCompletedSection(DrawingContext dc,double w,ref double y){
        lastDoneToggleRect=Rect.Empty;
        if(HistoryTailHeight==0)return;
        bool more=HistoryOnly;
        var done=DoneItems;
        renderedHistory=recentDone;
        renderedGroups=groups;
        y+=more?2:10;
        dc.DrawLine(new Pen(Ink("12FFFFFF"),1),new Point(Pad,y-1),new Point(RightX,y-1));
        lastDoneToggleRect=new Rect(Pad-8,y,CardWidth-(Pad-8)*2,34);
        bool hot=ListHover(lastDoneToggleRect);
        if(hot)dc.DrawRoundedRectangle(Ink("0EFFFFFF"),null,lastDoneToggleRect,9,9);
        double cy=y+17;
        string label=more?"查看更早会话（"+(TotalRows-RecentLimit)+"）":"最近结束 · "+done.Length;
        Text(dc,label,Pad,cy,11.5,hot?"EEF1F6":"9EA8B8",RightX-Pad-60,false);
        if(!more)Text(dc,doneExpanded?"收起":"展开",RightX-41,cy,11.5,hot?"EEF1F6":"9EA8B8",30,false);
        DrawChevron(dc,RightX,cy,doneExpanded,hot?"EEF1F6":"9EA8B8",8,4.2);
        y+=34;
        if(more || !doneExpanded)return;
        y+=6;
        DrawHistoryEntries(dc,BuildHistoryEntries(done.Select(d=>d.AsSession())),ref y,RowOneLine,32,false);
    }

    // View 2 (Grouped): Bot groups + Independent sessions + Completed section
    void DrawCompactRowText(DrawingContext dc,SessionRecord entry,string title,double x,double right,double cy){
        double width=right-x;
        if(width<=4)return;
        double size=TitleSize-0.5;
        double titleWidth=Math.Ceiling(Format(title,size,"EEF1F6",true).WidthIncludingTrailingWhitespace);
        if(!entry.TargetLocal && options.ShowSource)titleWidth=Math.Min(titleWidth,56);
        width=DrawDetails(dc,entry,right,cy,width-titleWidth,10.5)-x;
        Text(dc,title,x,cy,size,"EEF1F6",width,true);
    }

    void DrawStructuredMulti(DrawingContext dc,double w){
        lastItems.Clear();
        EnsureStructuredLayout();
        bool compact=CompactRows;
        double y=Header+4;
        if(!String.IsNullOrEmpty(inlineWhisperText)){
            var wr=new Rect(Pad-4,y,w-(Pad-4)*2,24);
            dc.DrawRoundedRectangle(Ink("0DFFFFFF"),new Pen(Ink("16FFFFFF"),0.8),wr,8,8);
            string wd=inlineWhisperKind=="error"?"FCA5A5":inlineWhisperKind=="limit"?"F2BD83":inlineWhisperKind=="done"?"78D8C6":"9EA8B8";
            Box(dc,wr.X+9,wr.Y+9.2,5.5,5.5,2.8,wd);
            Text(dc,inlineWhisperText,wr.X+20,wr.Y+12,11,"CBD5E1",wr.Width-28,false);
            y+=30;
        }

        int botRendered=0;
        renderedGroups=groups;
        if(groups!=null && groups.Trees!=null){
            for(int bi=0;bi<groups.Trees.Length;bi++){
                var g=groups.Trees[bi];
                if(!HasActiveGroup(g))continue;
                if(botRendered>0)y+=6;
                botRendered++;
                bool folded=Folded(g);
                int totalKids=g.Children.Count(c=>c.Active);
                int waitKids=g.Children.Count(c=>c.Active && c.IsWaiting);
                int cardKids=g.Children.Count(c=>c.Active && c.HasUniqueApproval);
                var kids=OrderedChildren(g,folded);
                bool mainWaiting=g.Main!=null && g.Main.Active && g.Main.IsWaiting;

                // Bot group header row (height 44)
                var headerRect=new Rect(Pad-8,y,CardWidth-(Pad-8)*2,44);
                double hTopY=y+14, hSubY=y+31, hMidY=y+22;
                var arrow=totalKids>0?(mainWaiting && !demo?new Rect(RightX-20,y,28,44):new Rect(RightX-26,y,34,44)):Rect.Empty;
                Rect mainActRect=Rect.Empty;
                if(mainWaiting && !demo){
                    double btnRight=totalKids>0?arrow.Left-4:RightX;
                    double bw=WaitButtonWidth(WaitButtonLabel(g.Main));
                    mainActRect=new Rect(btnRight-bw,hMidY-13,bw,26);
                }
                double mainRight=!mainActRect.IsEmpty?mainActRect.Left-4:(totalKids>0?arrow.Left:RightX+8);
                var mainText=new Rect(TextX-4,y,Math.Max(0,mainRight-(TextX-4)),44);
                bool hotHeader=(g.Remote && ListHover(headerRect)) || (totalKids>0 && ListHover(arrow)) ||
                    ((g.MainTarget!=null || mainWaiting) && ListHover(mainText)) ||
                    (!mainActRect.IsEmpty && ListHover(mainActRect));
                if(mainWaiting){
                    dc.DrawRoundedRectangle(Ink(hotHeader?"1EF59E0B":"14F59E0B"),new Pen(Ink("29F5B971"),1.0),headerRect,10,10);
                }else if(hotHeader){
                    dc.DrawRoundedRectangle(Ink("0EFFFFFF"),null,headerRect,10,10);
                }

                if(g.Remote)DrawHostBadge(dc,SlotCx,hMidY);else DrawBotBadge(dc,SlotCx,hMidY);
                // Pure fold chevron ^/v on right (#B7B2E8 / #9AA8BC, NO text!), strictly aligned to RightX
                if(totalKids>0)DrawChevron(dc,RightX,hMidY,!folded,g.Remote?"9AA8BC":"B7B2E8",8.5,4.6);
                if(!mainActRect.IsEmpty){
                    double btnRight=totalKids>0?arrow.Left-4:RightX;
                    DrawAmberPillButton(dc,WaitButtonLabel(g.Main),btnRight,hMidY,ListHover(mainActRect));
                }

                double textLimit=!mainActRect.IsEmpty?mainActRect.Left-10:(totalKids>0?RightX-28:RightX);
                string bName=g.Remote?HostTitle(g.Children[0]):BotDisplayName(g.Bot,bi);
                if(g.Remote)DrawRemoteHostHeaderTitle(dc,bName,HasHostRemoteTag(g.Children[0]),null,TextX,hTopY,TitleSize,textLimit);
                else Text(dc,bName,TextX,hTopY,TitleSize,"EEF1F6",Math.Max(20,textLimit-TextX),true);
                double statusRight=textLimit;
                if(g.Remote){
                    int running=totalKids-waitKids;
                    string summary=running>0?running+" 项运行":"";
                    if(waitKids>0)summary+=(running>0?" · ":"")+waitKids+" 项待处理";
                    Text(dc,summary,TextX,hSubY,SubSize,waitKids>0?"EBB474":"9EA8B8",textLimit-TextX,false);
                }else if(mainWaiting){
                    if(totalKids==0){
                        statusRight=TextX+Format(g.Main.StateLabel,SubSize,"EBB474",false).Width;
                        Text(dc,g.Main.StateLabel,TextX,hSubY,SubSize,"EBB474",Math.Max(20,textLimit-TextX),false);
                    }else{
                        var mainFt=Format(g.Main.StateLabel,SubSize,"EBB474",false);
                        var dotFt=Format("·",SubSize,"64748B",false);
                        double sx=TextX;
                        if(sx+mainFt.Width<=textLimit){
                            dc.DrawText(mainFt,new Point(sx,hSubY-mainFt.Height/2.0));
                            sx+=mainFt.Width+5;
                            if(sx+dotFt.Width+14<textLimit){
                                dc.DrawText(dotFt,new Point(sx,hSubY-dotFt.Height/2.0));
                                sx+=dotFt.Width+5;
                                string restSub=waitKids>0
                                    ?(cardKids>0 && cardKids==waitKids?String.Format("另有 {0} 项待审批",cardKids):String.Format("另有 {0} 项待处理",waitKids))
                                    :String.Format("协调 {0} 项任务",totalKids);
                                statusRight=sx+Format(restSub,SubSize,"9EA8B8",false).Width;
                                Text(dc,restSub,sx,hSubY,SubSize,waitKids>0?"EBB474":"9EA8B8",Math.Max(20,textLimit-sx),false);
                            }
                        }else{
                            Text(dc,g.Main.StateLabel,TextX,hSubY,SubSize,"EBB474",Math.Max(20,textLimit-TextX),false);
                        }
                    }
                }else if(totalKids>0 && waitKids>0){
                    string leadSub=String.Format("协调 {0} 项任务",totalKids);
                    var leadFt=Format(leadSub,SubSize,"9EA8B8",false);
                    var dotFt=Format("·",SubSize,"64748B",false);
                    double sx=TextX;
                    dc.DrawText(leadFt,new Point(sx,hSubY-leadFt.Height/2.0));
                    sx+=leadFt.Width+5;
                    dc.DrawText(dotFt,new Point(sx,hSubY-dotFt.Height/2.0));
                    sx+=dotFt.Width+5;
                    string waitSub=cardKids>0 && cardKids==waitKids?String.Format("{0} 项待审批",cardKids):String.Format("{0} 项待处理",waitKids);
                    statusRight=sx+Format(waitSub,SubSize,"EBB474",false).Width;
                    Text(dc,waitSub,sx,hSubY,SubSize,"EBB474",Math.Max(20,textLimit-sx),false);
                }else{
                    string bSub=totalKids>0?String.Format("协调 {0} 项任务",totalKids):(g.Main!=null?g.Main.StateLabel:"运行中");
                    statusRight=TextX+Format(bSub,SubSize,"9EA8B8",false).Width;
                    Text(dc,bSub,TextX,hSubY,SubSize,"9EA8B8",Math.Max(20,textLimit-TextX),false);
                }

                if(g.Main!=null && statusRight<textLimit)
                    DrawDetails(dc,g.Main,textLimit,hSubY,textLimit-statusRight,11);
                double badgeBottom=hMidY+10;
                y+=44;

                if(kids.Count>0){
                    y+=2;
                    double childCardLeft=ChildCardX;
                    double childIconCx=childCardLeft+ChildIconOffset;
                    double childTextX=childCardLeft+ChildTextOffset;
                    double lastChildMidY=y;
                    var names=g.Remote?HostChildTitles(g.Children):null;
                    for(int ci=0;ci<kids.Count;ci++){
                        var child=kids[ci];
                        bool isWait=child.IsWaiting;
                        double ch=ChildHeight(compact && !g.Remote,isWait);
                        // Card spans childCardLeft .. RightX+8 so inner button/text right edge hits EXACTLY RightX!
                        var cRect=new Rect(childCardLeft,y,RightX+8-childCardLeft,ch);
                        bool hotChild=ListHover(cRect);
                        double cMidY=y+ch/2.0;
                        lastChildMidY=cMidY;

                        if(isWait){
                            dc.DrawRoundedRectangle(Ink(hotChild?"1EF59E0B":"14F59E0B"),new Pen(Ink("29F5B971"),1.0),cRect,10,10);
                        }else if(hotChild){
                            dc.DrawRoundedRectangle(Ink("0EFFFFFF"),null,cRect,10,10);
                        }

                        DrawAgentMark(dc,child,childIconCx,cMidY,ChildIconSize,false);

                        double textRight;
                        if(isWait && !demo){
                            double bw=WaitButtonWidth(WaitButtonLabel(child));
                            bool hotBtn=ListHover(new Rect(RightX-bw,cMidY-13,bw,26));
                            var actRect=DrawAmberPillButton(dc,WaitButtonLabel(child),RightX,cMidY,hotBtn);
                            textRight=actRect.Left-10;
                        }else if(g.Remote || !compact){
                            textRight=RightX;
                        }else{
                            var runFt=Format("运行中",SubSize,"78D8C6",true);
                            double rx=RightX-runFt.Width;
                            dc.DrawText(runFt,new Point(rx,cMidY-runFt.Height/2.0));
                            DrawBreathDot(dc,rx-7.5,cMidY,"78D8C6",true);
                            textRight=rx-18;
                        }

                        if(g.Remote){
                            DrawHostChildTitle(dc,names[ci],childTextX,y+ch*0.33,TitleSize-0.3,textRight-childTextX);
                            DrawSecondLine(dc,child,childTextX,textRight,y+ch*0.69,hostChild:true);
                        }else{
                            string cTitle=CleanTitleOrAgent(child);
                            if(compact)DrawCompactRowText(dc,child,cTitle,childTextX,textRight,cMidY);
                            else Text(dc,cTitle,childTextX,y+ch*0.33,TitleSize-0.3,"EEF1F6",Math.Max(20,textRight-childTextX),true);
                            if(!compact)DrawSecondLine(dc,child,childTextX,textRight,y+ch*0.69);
                        }

                        y+=ch+(ci<kids.Count-1?ChildGap:0);
                    }
                    // Left引导竖线 (1.5px #3394A3B8 / #47B9B1FA) precisely aligned to badge center SlotCx
                    dc.DrawLine(new Pen(Ink(g.Remote?"3394A3B8":"47B9B1FA"),1.5){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},
                        new Point(SlotCx,badgeBottom),new Point(SlotCx,lastChildMidY));
                    y+=6;
                }
            }
        }

        // Independent active sessions
        var solos=groups!=null?groups.Independent.Where(s=>s.Active).ToList():new List<SessionRecord>();
        if(solos.Count>0){
            if(botRendered>0)y+=4;
            for(int si=0;si<solos.Count;si++){
                var s=solos[si];
                double sh=SoloHeight(compact);
                var sRect=new Rect(Pad-8,y,CardWidth-(Pad-8)*2,sh);
                bool hot=ListHover(sRect);
                double midY=y+sh/2.0;
                if(s.IsWaiting){
                    dc.DrawRoundedRectangle(Ink(hot?"1EF59E0B":"14F59E0B"),new Pen(Ink("29F5B971"),1.0),sRect,10,10);
                }else if(hot){
                    dc.DrawRoundedRectangle(Ink("0EFFFFFF"),null,sRect,10,10);
                }
                // 24px icon slot aligned vertically with BOT badge & Completed check!
                DrawAgentMark(dc,s,SlotCx,midY,16,false);

                double textRight;
                if(s.IsWaiting && !demo){
                    double bw=WaitButtonWidth(WaitButtonLabel(s));
                    bool hotBtn=ListHover(new Rect(RightX-bw,midY-13,bw,26));
                    var actRect=DrawAmberPillButton(dc,WaitButtonLabel(s),RightX,midY,hotBtn);
                    textRight=actRect.Left-10;
                }else if(options.ShowPlan && s.HasPlan){
                    textRight=DrawV27PlanRing(dc,s.plan.done,s.plan.total,RightX,midY);
                }else if(!compact){
                    textRight=RightX;
                }else{
                    var runFt=Format("运行中",SubSize,"78D8C6",true);
                    double rx=RightX-runFt.Width;
                    dc.DrawText(runFt,new Point(rx,midY-runFt.Height/2.0));
                    DrawBreathDot(dc,rx-7.5,midY,"78D8C6",true);
                    textRight=rx-18;
                }

                string sTitle=CleanTitleOrAgent(s);
                if(compact)DrawCompactRowText(dc,s,sTitle,TextX,textRight,midY);
                else Text(dc,sTitle,TextX,y+sh*0.33,TitleSize,"EEF1F6",Math.Max(20,textRight-TextX),true);
                if(!compact)DrawSecondLine(dc,s,TextX,textRight,y+sh*0.69);

                y+=sh+(si<solos.Count-1?4:0);
            }
        }

        DrawCompletedSection(dc,w,ref y);
    }

    // View 2 (Flat fallback for direct independent lists & legacy unit tests)
    void DrawRow(DrawingContext dc,SessionRecord entry,int index,double y){
        var rect=ContentRowRect(index);
        bool selected=index==selectedIndex;
        bool hot=ListHover(rect);
        if(selected){
            dc.DrawRoundedRectangle(Ink("245B9AFF"),new Pen(Ink("735B9AFF"),0.9),rect,10,10);
        }else if(entry.IsWaiting){
            dc.DrawRoundedRectangle(Ink(hot?"1EF59E0B":"14F59E0B"),new Pen(Ink("29F5B971"),1.0),rect,10,10);
        }else if(hot){
            dc.DrawRoundedRectangle(Ink("0EFFFFFF"),null,rect,10,10);
        }

        double cy=rect.Top+rect.Height/2.0;
        // 24px icon slot aligned strictly to SlotCx
        DrawAgentMark(dc,entry,SlotCx,cy,16,false);

        double right=RightX;
        double textRight;
        bool running=!entry.Ended && !entry.IsWaiting && (entry.state=="running" || entry.state=="starting" || entry.doing);
        bool calm=!entry.IsWaiting && !running;
        if(CompactRows && hot && calm && !entry.NeedsAuthorization){
            var openFt=Format("打开 ↗",11,"EEF1F6",false);
            right-=openFt.Width;
            dc.DrawText(openFt,new Point(right,cy-openFt.Height/2.0));
            textRight=right-8;
        }else if(entry.IsWaiting && !demo){
            var wr=ContentWaitRect(index);
            bool hotBtn=ListHover(wr);
            DrawAmberPillButton(dc,WaitButtonLabel(entry),RightX,cy,hotBtn);
            textRight=wr.Left-10;
        }else if(options.ShowPlan && entry.HasPlan){
            textRight=DrawV27PlanRing(dc,entry.plan.done,entry.plan.total,RightX,CompactRows?cy:y+17);
        }else if(running && CompactRows){
            var runFt=Format("运行中",SubSize,"78D8C6",true);
            double rx=RightX-runFt.Width;
            double rcy=CompactRows?cy:y+17;
            dc.DrawText(runFt,new Point(rx,rcy-runFt.Height/2.0));
            DrawBreathDot(dc,rx-7.5,rcy,"78D8C6",true);
            textRight=rx-18;
        }else if(entry.Ended && CompactRows){
            var eFt=Format(entry.Completion.Label,11,entry.Completion.Color,false);
            double rx=RightX-eFt.Width;
            dc.DrawText(eFt,new Point(rx,cy-eFt.Height/2.0));
            textRight=rx-8;
        }else{
            textRight=RightX-4;
        }

        string title=Heading(entry);
        if(CompactRows){
            DrawCompactRowText(dc,entry,title,TextX,textRight,cy);
        }else{
            Text(dc,title,TextX,y+17,TitleSize,"EEF1F6",Math.Max(20,textRight-TextX),true);
            DrawSecondLine(dc,entry,TextX,entry.IsWaiting?textRight:RightX,y+36);
        }
    }
    void DrawSessions(DrawingContext dc,double w,double h){
        if(HasStructuredGroups){
            DrawStructuredMulti(dc,w);
            return;
        }
        lastItems.Clear();
        double y=Header+2;
        if(!String.IsNullOrEmpty(inlineWhisperText)){
            var wr=new Rect(Pad-4,y,w-(Pad-4)*2,24);
            dc.DrawRoundedRectangle(Ink("0DFFFFFF"),new Pen(Ink("16FFFFFF"),0.8),wr,8,8);
            string wd=inlineWhisperKind=="error"?"FCA5A5":inlineWhisperKind=="limit"?"F2BD83":inlineWhisperKind=="done"?"78D8C6":"9EA8B8";
            Box(dc,wr.X+9,wr.Y+9.2,5.5,5.5,2.8,wd);
            Text(dc,inlineWhisperText,wr.X+20,wr.Y+12,11,"CBD5E1",wr.Width-28,false);
            y+=30;
        }
        if(TotalRows==0 && DoneItems.Length==0){
            Text(dc,"暂无活动会话",Pad,y+16,TitleSize,"CBD5E1",w-Pad*2,true);
            Text(dc,"Kettu 在线空闲",Pad,y+35,SubSize,"7F8A9C",w-Pad*2,false);
            return;
        }
        if(HistoryOnly){
            renderedHistoryJob=job;
            renderedHistoryOthers=others;
            renderedGroups=groups;
            DrawHistoryEntries(dc,HistoryOnlyEntries(),ref y,ListRowHeight,CompactRows?32:34,true);
            DrawCompletedSection(dc,w,ref y);
            return;
        }
        double rowH=ListRowHeight;
        bool groupsFlag=ShowGroups;
        for(int i=0;i<VisibleRowCount;i++){
            var entry=Row(i);
            if(groupsFlag && (i==0 || Group(entry)!=Group(Row(i-1)))){
                int grpCount=entry.Ended?removed:entry.IsWaiting?waiting:active;
                Text(dc,Group(entry)+" "+grpCount,Pad,y+10,11,"7F8A9C",150,false);
                y+=Section;
            }
            if(y+rowH>Header+scrollOffset && y<Header+scrollOffset+ViewportHeight)DrawRow(dc,entry,i,y);
            y+=rowH;
        }
        if(OverflowCount>0){
            var mr=ContentMoreRect();
            bool hm=ListHover(mr);
            if(hm)Box(dc,mr.X,mr.Y,mr.Width,mr.Height,8,"0EFFFFFF");
            Text(dc,"还有 "+OverflowCount+" 个活动会话",Pad,mr.Y+mr.Height/2.0,SubSize,hm?"EEF1F6":"9EA8B8",240,false);
            var allFt=Format("全部 ↗",SubSize,hm?"EEF1F6":"9EA8B8",true);
            dc.DrawText(allFt,new Point(RightX-allFt.Width,mr.Y+(mr.Height-allFt.Height)/2.0));
            y=mr.Bottom+4;
        }
        DrawCompletedSection(dc,w,ref y);
    }

    void DrawListFooter(DrawingContext dc){
        dc.DrawLine(new Pen(Ink("20FFFFFF"),1),new Point(Pad,FooterTop+0.5),new Point(RightX,FooterTop+0.5));
        var bounds=OpenKettuRect;
        double cy=bounds.Top+bounds.Height/2;
        Text(dc,FooterCountText,Pad,cy,11,"8994A5",bounds.Left-Pad-8,false);
        bool hot=hoverPoint.HasValue && bounds.Contains(hoverPoint.Value);
        if(hot)dc.DrawRoundedRectangle(Ink("16FFFFFF"),null,bounds,8,8);
        var ft=Format("打开 Kettu ↗",12,hot?"F1F5F9":"ABB6C7",false);
        dc.DrawText(ft,new Point(RightX-ft.Width,cy-ft.Height/2));
    }
    internal string FooterCountText {get{return HistoryOnly?"":"共 "+(active+waiting)+" 个会话";}}

    void RenderTargetContent(DrawingContext dc,double w,double h){
        if(!expanded && !approvalOpen){
            DrawBand(dc,w,h);
            if(IsGrown)DrawGrown(dc,w);
            else DrawCompact(dc,w,h);
            return;
        }
        if(IsSingleExpanded){
            DrawSingleSession(dc,w);
            DrawBand(dc,w,h);
            return;
        }
        DrawHeader(dc,w);
        if(approvalOpen)return;
        var viewport=new Rect(0,Header,w,ViewportHeight);
        dc.PushClip(new RectangleGeometry(viewport));
        dc.PushTransform(new TranslateTransform(0,-scrollOffset));
        DrawSessions(dc,w,h);
        dc.Pop();
        if(CanScroll){
            if(scrollOffset<MaxScroll){
                var fade=new LinearGradientBrush(Color.FromArgb(0,18,20,26),Color.FromArgb(252,18,20,26),90);
                dc.DrawRectangle(fade,null,new Rect(0,viewport.Bottom-18,w,18));
            }
            double thumb=Math.Max(20,ViewportHeight*ViewportHeight/ContentHeight);
            double top=Header+(ViewportHeight-thumb)*scrollOffset/MaxScroll;
            dc.DrawRoundedRectangle(Ink("38FFFFFF"),null,new Rect(w-6,top,3,thumb),1.5,1.5);
        }
        dc.Pop();
        DrawListFooter(dc);
        DrawBand(dc,w,h);
    }
    internal static double AlignOffsetX(double containerW,double itemW,string align){
        if(align=="left")return 0;
        if(align=="right")return Math.Max(0,containerW-itemW);
        return Math.Max(0,(containerW-itemW)/2.0);
    }
    internal double CardOriginX(double containerW,double itemW,string align){
        if(!canvasMode)return AlignOffsetX(containerW,itemW,align);
        if(align=="left")return Math.Min(canvasPadL,Math.Max(0,containerW-itemW));
        if(align=="right")return Math.Max(0,containerW-canvasPadR-itemW);
        return Math.Max(0,(containerW-itemW)/2.0);
    }
    internal double CardOriginY(double containerH,double itemH,bool isBottom){
        if(!canvasMode)return isBottom?Math.Max(0,containerH-itemH):0;
        return isBottom?Math.Max(0,containerH-canvasPadB-itemH):Math.Min(canvasPadT,Math.Max(0,containerH-itemH));
    }
    protected override HitTestResult HitTestCore(PointHitTestParameters hitTestParameters){
        if(canvasMode){
            var pt=hitTestParameters.HitPoint;
            double cw=morphing?Math.Max(24,Math.Min(ActualWidth,morphCurW)):(MinimalBar?CompactW:CardWidth);
            double ch=morphing?Math.Max(4,Math.Min(ActualHeight,morphCurH)):(MinimalBar?CompactH:CardHeight);
            double sx=CardOriginX(ActualWidth,cw,morphAlign);
            double sy=CardOriginY(ActualHeight,ch,morphBottom);
            if(!new Rect(sx,sy,cw,ch).Contains(pt))return null;
        }
        return base.HitTestCore(hitTestParameters);
    }
    internal void RenderCard(DrawingContext dc,double w,double h){
        if(w<24 || h<4 || (job==null && !IsGrown && !approvalOpen))return;
        double r=morphing?morphCurR:TargetRadius;
        bool isNotchTop=notch && !morphBottom;
        var shellRect=new Rect(.5,isNotchTop?0:.5,Math.Max(1,w-1.0),Math.Max(1,h-(isNotchTop?.5:1.0)));
        DrawShell(dc,shellRect,r,false,false);
        dc.PushClip(ShellGeometry(new Rect(0,0,w,h),r,false));
        if(morphing){
            if(morphGhost!=null && morphGhostAlpha>0.01){
                double gx=AlignOffsetX(w,morphGhostW,morphAlign);
                double gy=morphBottom?h-morphGhostH:0;
                dc.PushOpacity(morphGhostAlpha);
                dc.DrawImage(morphGhost,new Rect(gx,gy,morphGhostW,morphGhostH));
                dc.Pop();
            }
            if(morphTargetAlpha>0.01 && !MinimalBar){
                double tx=AlignOffsetX(w,morphTargetW,morphAlign);
                double ty=(morphBottom?h-morphTargetH:0)+morphSlideY;
                dc.PushOpacity(morphTargetAlpha);
                dc.PushTransform(new TranslateTransform(tx,ty));
                RenderTargetContent(dc,morphTargetW,morphTargetH);
                dc.Pop();
                dc.Pop();
            }
        }else{
            RenderTargetContent(dc,w,h);
        }
        dc.Pop();
    }
    protected override void OnRender(DrawingContext dc){
        double w=ActualWidth,h=ActualHeight;
        if(w<100 || (job==null && !IsGrown && !approvalOpen))return;
        if(canvasMode){
            double cw=morphing?Math.Max(24,Math.Min(w,morphCurW)):CardWidth;
            double ch=morphing?Math.Max(4,Math.Min(h,morphCurH)):CardHeight;
            double cr=morphing?morphCurR:TargetRadius;
            double sx=CardOriginX(w,cw,morphAlign);
            double sy=CardOriginY(h,ch,morphBottom);
            if(MinimalBar && !morphing){
                double bandH=6;
                double by=CardOriginY(h,bandH,morphBottom);
                double bx=CardOriginX(w,CompactW,morphAlign);
                dc.PushTransform(new TranslateTransform(bx,by));
                DrawBand(dc,CompactW,bandH);
                dc.Pop();
                return;
            }
            bool isNotchTop=notch && !morphBottom;
            var shellRect=new Rect(sx+.5,isNotchTop?sy:sy+.5,Math.Max(1,cw-1.0),Math.Max(1,ch-(isNotchTop?.5:1.0)));
            DrawShell(dc,shellRect,cr,true);
            var clip=ShellGeometry(new Rect(sx,sy,cw,ch),cr,false);
            dc.PushClip(clip);
            if(morphing){
                if(morphGhost!=null && morphGhostAlpha>0.01){
                    double gx=CardOriginX(w,morphGhostW,morphAlign);
                    double gy=CardOriginY(h,morphGhostH,morphBottom);
                    dc.PushOpacity(morphGhostAlpha);
                    dc.DrawImage(morphGhost,new Rect(gx,gy,morphGhostW,morphGhostH));
                    dc.Pop();
                }
                if(morphTargetAlpha>0.01 && !MinimalBar){
                    double tx=CardOriginX(w,morphTargetW,morphAlign);
                    double ty=CardOriginY(h,morphTargetH,morphBottom)+morphSlideY;
                    dc.PushOpacity(morphTargetAlpha);
                    dc.PushTransform(new TranslateTransform(tx,ty));
                    RenderTargetContent(dc,morphTargetW,morphTargetH);
                    dc.Pop();
                    dc.Pop();
                }
            }else{
                dc.PushTransform(new TranslateTransform(sx,sy));
                RenderTargetContent(dc,cw,ch);
                dc.Pop();
            }
            dc.Pop();
            return;
        }
        if(MinimalBar && !morphing){DrawBand(dc,w,h);return;}
        if(morphing){
            double curW=Math.Max(24,Math.Min(w,morphCurW));
            double curH=Math.Max(8,Math.Min(h,morphCurH));
            double sx=AlignOffsetX(w,curW,morphAlign);
            double sy=morphBottom?Math.Max(0,h-curH):0;
            bool isNotchTop=notch && !morphBottom;
            var shellRect=new Rect(sx+.5,isNotchTop?sy:sy+.5,Math.Max(1,curW-1.0),Math.Max(1,curH-(isNotchTop?.5:1.0)));
            DrawShell(dc,shellRect,morphCurR,true);
            var clip=ShellGeometry(new Rect(sx,sy,curW,curH),morphCurR,false);
            dc.PushClip(clip);
            if(morphGhost!=null && morphGhostAlpha>0.01){
                double gx=AlignOffsetX(w,morphGhostW,morphAlign);
                double gy=morphBottom?h-morphGhostH:0;
                dc.PushOpacity(morphGhostAlpha);
                dc.DrawImage(morphGhost,new Rect(gx,gy,morphGhostW,morphGhostH));
                dc.Pop();
            }
            if(morphTargetAlpha>0.01 && !MinimalBar){
                double tx=AlignOffsetX(w,morphTargetW,morphAlign);
                double ty=(morphBottom?h-morphTargetH:0)+morphSlideY;
                dc.PushOpacity(morphTargetAlpha);
                dc.PushTransform(new TranslateTransform(tx,ty));
                RenderTargetContent(dc,morphTargetW,morphTargetH);
                dc.Pop();
                dc.Pop();
            }
            dc.Pop();
            return;
        }
        BackgroundShape(dc,w,h);
        RenderTargetContent(dc,w,h);
    }
}
