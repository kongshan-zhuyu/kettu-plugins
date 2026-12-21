using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Options = PluginControl.Options;

[assembly: System.Reflection.AssemblyVersion("1.4.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

public class Plan {
    public int done {get;set;} public int total {get;set;}
    // A missing count must not look like an explicit 0/N.
    public Plan(){done=-1;}
}
public class Counts {
    public int waiting {get;set;} public int running {get;set;} public int unread {get;set;}
    // Missing counters must not deserialize as a legitimate all-zero frame.
    public Counts(){waiting=running=unread=-1;}
    internal bool Complete {get{return waiting>=0 && running>=0 && unread>=0;}}
}
public class Host : Counts { public string id {get;set;} public bool? online {get;set;} }
public class Job {
    // Assigned locally, never trusted from the snapshot.
    internal int Number, Requests;
    internal long? observedWaitingAt;
    internal double endUntil;
    internal bool Ended {get{return endUntil>0;}}
    internal Job EndNotice(double t,int seconds){
        var copy=(Job)MemberwiseClone();
        copy.endUntil=t+seconds;
        return copy;
    }
    public string sessionId {get;set;} public string agentId {get;set;} public string hostId {get;set;}
    public string status {get;set;} public string model {get;set;} public string waitingKind {get;set;}
    public string phase {get;set;} public Plan plan {get;set;}
    public long? startedAt {get;set;} public bool waitingForUser {get;set;}
    public bool Waiting {get{return !Ended && (waitingForUser || status=="waiting" || status=="sign_in");}}
    internal bool NeedsAuthorization {get{return Waiting && status!="sign_in" &&
        (waitingKind=="permission" || waitingKind=="file_access" || waitingKind=="app" || waitingKind=="origin");}}
    public bool SummaryOnly {get{return hostId=="";}}
    public string Key {get{return hostId.Length+":"+hostId+sessionId;}}
    internal string AgentKey {
        get {
            if(SummaryOnly || String.IsNullOrWhiteSpace(agentId))return "kettu";
            int split=agentId.IndexOf('~');
            string raw=(split<0?agentId:agentId.Substring(0,split)).Trim().ToLowerInvariant();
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
                case "kettu":return "kettu";
                default:return "unknown";
            }
        }
    }
    internal string AgentInitial {
        get {
            if(String.IsNullOrWhiteSpace(agentId))return "?";
            int split=agentId.IndexOf('~');
            string raw=(split<0?agentId:agentId.Substring(0,split)).Trim();
            return raw.Length==0?"?":raw.Substring(0,1).ToUpperInvariant();
        }
    }
    public string Agent {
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
    // Capture a known model family and bounded version, never an arbitrary deployment suffix.
    static readonly System.Text.RegularExpressions.Regex PublicModel=new System.Text.RegularExpressions.Regex(
        @"\A(?<base>gpt-(?:6\.2-sol|(?:4o|[456](?:\.[0-9])?)(?:-astra)?)|o[134]|" +
        @"claude-(?:(?:opus|sonnet|haiku)-[345](?:[.-][0-9])?|[345](?:[.-][0-9])?-(?:opus|sonnet|haiku))|" +
        @"gemini-[123](?:\.[0-9])?-(?:pro|flash)|deepseek-(?:chat|reasoner|[vr][1-4](?:\.[0-9])?)|" +
        @"qwen[23](?:\.[0-9])?|grok-[234](?:\.[0-9])?)" +
        @"(?<variant>-(?:codex|mini|nano|pro|max|lite|preview|chat|coder|plus|latest|turbo|fast|thinking)){0,2}" +
        @"(?=$|[-_:/@ ])",System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    internal string ModelLabel(){
        if(String.IsNullOrEmpty(model) || model.Length>120)return null;
        var match=PublicModel.Match(model.ToLowerInvariant());
        if(!match.Success)return null;
        string label=match.Value;
        if(model.Length>label.Length && model[label.Length]=='-'){
            string suffix=model.Substring(label.Length+1);
            DateTime date;
            if((suffix.Length==8 || suffix.Length==10) &&
                DateTime.TryParseExact(suffix,new[]{"yyyyMMdd","yyyy-MM-dd"},CultureInfo.InvariantCulture,
                    DateTimeStyles.None,out date) && date.Year>=2020 && date.Year<=2029)
                return label+"-"+suffix;
        }
        return label;
    }
    internal long? Since(long now){
        if(Ended || !startedAt.HasValue || startedAt<=0 || startedAt>now)return null;
        if(!Waiting)return startedAt;
        if(status!="waiting" || waitingKind=="sign_in")return null;
        return observedWaitingAt??startedAt;
    }
    internal string Duration(long now){
        long? start=Since(now);
        if(!start.HasValue || start>now)return null;
        long seconds=(now-start.Value)/1000;
        return (Waiting?"等待约 ":"运行约 ")+(seconds>=3600 ? seconds/3600+" 小时 "+seconds/60%60+" 分" :
            seconds>=60 ? seconds/60+" 分 "+seconds%60+" 秒" : seconds+" 秒");
    }
    internal string ShortDuration(long now){
        long? start=Since(now);
        if(!start.HasValue || start>now)return null;
        long seconds=(now-start.Value)/1000;
        return seconds>=3600 ? seconds/3600+"h "+seconds/60%60+"m" :
            seconds>=60 ? seconds/60+"m" : seconds+"s";
    }
    internal string Details(Options options) {
        if(SummaryOnly)return "请在 Kettu 查看工作流请求";
        var fields=new List<string>();
        if(options.ShowSource)fields.Add(hostId=="local"?"本机":"远程");
        // Never render project names, host labels, raw activity, or arbitrary model aliases.
        string label=options.ShowModel?ModelLabel():null;
        if(label!=null)fields.Add(label);
        return String.Join(" · ",fields);
    }
    public string State {
        get {
            if(Ended)return "本轮已结束";
            if(status=="sign_in")return "需要登录";
            if(NeedsAuthorization)return "等待授权";
            if(Waiting) switch(waitingKind ?? status) {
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
public class Snapshot {
    public int version {get;set;} public long updatedAt {get;set;}
    public Host[] hosts {get;set;} public Job[] activeSessions {get;set;} public Counts summary {get;set;}
    public bool Online(Job job){return hosts.Any(h=>h.id==job.hostId && h.online==true);}
    public bool Valid {
        get {
            return version==1 && updatedAt>0 && summary!=null && hosts!=null && activeSessions!=null
                && summary.Complete
                && hosts.All(h=>h!=null && !String.IsNullOrWhiteSpace(h.id) && h.online.HasValue && h.Complete)
                && hosts.Select(h=>h.id).Distinct().Count()==hosts.Length
                && activeSessions.All(x=>x!=null && !String.IsNullOrWhiteSpace(x.sessionId)
                    && (x.status=="running" || x.status=="starting" || x.status=="waiting" || x.status=="sign_in")
                    && !String.IsNullOrWhiteSpace(x.hostId) && Online(x))
                && summary.running==hosts.Sum(h=>(long)h.running)
                && summary.waiting==hosts.Sum(h=>(long)h.waiting)
                && summary.unread==hosts.Sum(h=>(long)h.unread)
                && hosts.All(h=>h.online==true
                    ? h.running==activeSessions.Count(x=>x.hostId==h.id && x.status=="running")
                      && h.waiting>=activeSessions.Count(x=>x.hostId==h.id && x.Waiting)
                    : h.running==0 && h.waiting==0 && h.unread==0)
                && activeSessions.Select(x=>x.Key).Distinct().Count()==activeSessions.Length;
        }
    }
}

sealed class ToastNotice {
    internal string Id, SessionId, Kind, Title, Body;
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
    internal static readonly bool HasNoto=Installed.Contains("Noto Sans SC");
    internal static readonly FontFamily UiFamily=new FontFamily(
        (Installed.Contains("Segoe UI Variable Text")?"Segoe UI Variable Text, ":"")+
        (HasNoto?"Noto Sans SC, ":"")+"Microsoft YaHei UI, Segoe UI");
    internal static readonly FontFamily MonoFamily=new FontFamily(
        (Installed.Contains("Cascadia Mono")?"Cascadia Mono, ":Installed.Contains("Cascadia Code")?"Cascadia Code, ":"")+"Consolas");
    internal static readonly FontWeight MediumWeight=HasNoto?FontWeights.Medium:FontWeights.Normal;
    internal static readonly Typeface Regular=new Typeface(UiFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
    internal static readonly Typeface Medium=new Typeface(UiFamily,FontStyles.Normal,MediumWeight,FontStretches.Normal);
    internal static readonly Typeface Mono=new Typeface(MonoFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
}

partial class Capsule : FrameworkElement {
    internal PulseBridge bridge;
    internal PulseBridge.Row LiveRow(Job entry){
        return demo || bridge==null?null:bridge.Find(entry);
    }
    internal readonly SessionTitles titles=new SessionTitles();
    public Job job,recent,toastJob;
    public Job[] others=new Job[0];
    public Options options=new Options();
    public bool expanded, demo, notch, approvalOpen, bridgeLive, explicitPinned, dwellActive;
    public bool ended {get{return job!=null && job.Ended;}}
    public int active, waiting, unread, removed, page, approvalCount, toastQueued;
    string selectedKey;
    internal string RowIdentity(int index){
        if(!expanded || approvalOpen || index<0 || index>=VisibleRowCount)return null;
        return (demo?"demo:":"row:")+Row(index).Key;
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
    public string bridgeStatus, inlineWhisperKind, inlineWhisperText;
    public double approvalDrawerHeight=260;
    public ToastNotice activeToast;
    public Point? hoverPoint;
    public double tick;
    public long now;

    internal const int Rail=16, Header=40, ApprovalHeader=42, Section=20, RowTwoLine=50, RowOneLine=32, MoreRowHeight=32, GrownHeight=76, CompactHeight=32, SingleCardHeight=78, MaxRows=6;
    internal const double ExpandedWidth=408, GrownWidth=380, CompactWidth=228, ApprovalWidth=424, WaitBtnWidth=68;
    public bool IsGrown {get{return !expanded && !approvalOpen && activeToast!=null && (revealToast || (appearance.Mode!=PulseMode.Minimal && activeToast.Kind!="done" && activeToast.Kind!="ended"));}}
    public int TotalRows {get{return job==null || job.status=="idle"?0:1+others.Length;}}
    public int VisibleRowCount {get{return Math.Min(MaxRows,TotalRows);}}
    public int OverflowCount {get{return Math.Max(0,TotalRows-MaxRows);}}
    public bool CompactRows {get{return TotalRows>=5;}}
    public bool IsSingleExpanded {get{return expanded && !approvalOpen && !demo && TotalRows==1 && approvalCount==0;}}
    public bool ShowGroups {
        get{
            if(VisibleRowCount<=1)return false;
            string first=Group(Row(0));
            for(int i=1;i<VisibleRowCount;i++)
                if(Group(Row(i))!=first)return true;
            return false;
        }
    }
    internal Job Row(int index){return index==0?job:others[index-1];}
    static string Group(Job entry){
        return entry.Ended?"已结束":entry.Waiting?"待处理":entry.status=="idle"?"空闲":"运行中";
    }
    internal string Summary {
        get{
            if(ended)return removed+" 已结束";
            if(waiting==0)return active==0?"Kettu Pulse":active+" 运行";
            return waiting+" 待处理"+(active==0?"":" · "+active+" 运行");
        }
    }
    static string Identity(Job entry){
        if(entry.SummaryOnly)return "工作流请求";
        return entry.Agent+(entry.Number>0?"  #"+entry.Number:"");
    }
    internal string Heading(Job entry){
        if(entry.SummaryOnly)return "工作流请求 × "+entry.Requests;
        string title=titles.Get(entry);
        var live=LiveRow(entry);
        if(title==null && expanded && live!=null)title=live.title;
        if(title==null)return Identity(entry);
        if(entry.Number==0)return title;
        return "#"+entry.Number+"  "+title;
    }
    internal string Subtitle(Job entry){
        var live=LiveRow(entry);
        if(live!=null && expanded){
            string status=entry.Ended && live.at>=entry.startedAt.GetValueOrDefault() && now-live.at<=15000 && live.at<=now+1000 ? LocalizeOutcome(live.outcome,live.state=="error"?"error":"ended") :
                live.state=="error"?"出错":live.state=="permission" && entry.Waiting?"等待授权":null;
            if(!String.IsNullOrEmpty(live.preview))return (String.IsNullOrEmpty(status)?"":status+" · ")+live.preview;
            if(!String.IsNullOrEmpty(status))return status;
        }
        var details=entry.Details(options);
        if(entry.AgentKey=="unknown" && titles.Get(entry)!=null)
            return details.Length==0 ? entry.Agent : entry.Agent+" · "+details;
        return details;
    }
    internal static string LocalizeOutcome(string raw,string kind){
        if(String.IsNullOrEmpty(raw))return kind=="error"?"请在 Kettu 查看详细输出":kind=="limit"?"当前周期余量偏低":"";
        switch(raw.Trim().ToLowerInvariant()){
            case "end_turn":return "正常结束";
            case "cancelled":case "canceled":return "已取消";
            case "error":return "出错停下了";
            case "max_tokens":return "达到令牌上限";
            case "max_turn_requests":return "达到请求上限";
            case "refusal":return "模型拒绝";
            default:return raw;
        }
    }
    public double CardWidth {
        get{
            if(approvalOpen)return ApprovalWidth;
            if(!expanded)return IsGrown?GrownWidth:CompactWidth;
            return ExpandedWidth;
        }
    }
    public double CardHeight {
        get{
            if(!expanded && !approvalOpen)return IsGrown?GrownHeight:CompactHeight;
            if(approvalOpen)return ApprovalHeader+Math.Max(70,approvalDrawerHeight);
            double whisperH=String.IsNullOrEmpty(inlineWhisperText)?0:30;
            if(IsSingleExpanded)return SingleCardHeight+whisperH;
            if(TotalRows==0)return Header+52;
            int sections=0;
            if(ShowGroups){
                sections=1;
                for(int i=1;i<VisibleRowCount;i++)
                    if(Group(Row(i))!=Group(Row(i-1)))sections++;
            }
            double rowH=CompactRows?RowOneLine:RowTwoLine;
            double moreH=OverflowCount>0?MoreRowHeight+4:0;
            return Header+whisperH+sections*Section+VisibleRowCount*rowH+moreH+10;
        }
    }
    internal bool ShowApprovalTrigger {get{return (expanded || approvalOpen) && !demo && approvalCount>0;}}
    internal bool ShowHeaderTools {get{return false;}}
    internal bool ShowOverflowFooter {get{return expanded && !approvalOpen && OverflowCount>0;}}
    internal Rect OpenKettuRect {
        get{
            if(!expanded && !approvalOpen)return Rect.Empty;
            if(IsSingleExpanded){
                if(job!=null && job.NeedsAuthorization && !job.SummaryOnly && !demo)return Rect.Empty;
                double wy=String.IsNullOrEmpty(inlineWhisperText)?0:30;
                return new Rect(CardWidth-Rail-24,wy+42,24,24);
            }
            if(ShowOverflowFooter)return Rect.Empty;
            double h=approvalOpen?ApprovalHeader:Header;
            return new Rect(CardWidth-Rail-50,(h-24)/2,50,24);
        }
    }
    internal Rect PinButtonRect {
        get{return Rect.Empty;}
    }
    internal Rect ApprovalButtonRect {
        get{
            if(!ShowApprovalTrigger)return Rect.Empty;
            double h=approvalOpen?ApprovalHeader:Header;
            string btnText=approvalOpen?"收起审批":"审批 "+approvalCount;
            double bw=Math.Max(72,Math.Ceiling(Format(btnText,11.5,"FB8A55",true).Width)+34);
            double rightEdge=OpenKettuRect.IsEmpty?CardWidth-Rail:OpenKettuRect.Left-8;
            return new Rect(rightEdge-bw,(h-24)/2,bw,24);
        }
    }
    public bool HitApprovalButton(Point pt){return ShowApprovalTrigger && ApprovalButtonRect.Contains(pt);}
    public bool HitPinButton(Point pt){return false;}
    public bool HitOpenKettu(Point pt){return (expanded || approvalOpen) && !OpenKettuRect.IsEmpty && OpenKettuRect.Contains(pt);}
    internal Rect RowRect(int index){
        if(!expanded || approvalOpen || index<0 || index>=VisibleRowCount)return Rect.Empty;
        double wy=String.IsNullOrEmpty(inlineWhisperText)?0:30;
        if(IsSingleExpanded)return index==0?new Rect(6,wy+6,CardWidth-12,SingleCardHeight-12):Rect.Empty;
        double y=Header+wy+2;
        double rowH=CompactRows?RowOneLine:RowTwoLine;
        bool groups=ShowGroups;
        for(int i=0;i<=index;i++){
            if(groups && (i==0 || Group(Row(i))!=Group(Row(i-1))))y+=Section;
            if(i==index)return new Rect(10,y,CardWidth-20,rowH-2);
            y+=rowH;
        }
        return Rect.Empty;
    }
    double RightMetaWidth(Job entry){
        if(options.ShowPlan && entry.HasPlan && !entry.SummaryOnly){
            string frac=entry.plan.done+"/"+entry.plan.total;
            return Math.Ceiling(Format(frac,11,"CED8E9",false,true).Width)+26;
        }
        if(options.ShowDuration){
            string dur=entry.ShortDuration(now);
            if(!String.IsNullOrEmpty(dur))return Math.Ceiling(Format(dur,11,"A4AEC1",false,true).Width)+8;
        }
        return 0;
    }
    internal Rect WaitActionRect(int index){
        var row=RowRect(index);
        if(row.IsEmpty || demo || !Row(index).NeedsAuthorization || Row(index).SummaryOnly)return Rect.Empty;
        var entry=Row(index);
        if(IsSingleExpanded){
            double cy=row.Top+19;
            // Align cleanly left of the amber waiting halo dot (bottom duplicate arrow is removed).
            double rightEdge=CardWidth-Rail-22;
            return new Rect(rightEdge-WaitBtnWidth,cy-11,WaitBtnWidth,22);
        }
        double cy2=CompactRows?row.Top+row.Height/2:row.Top+14;
        // Align right of time + fixed 16px orange indicator slot so columns stay aligned.
        double rx=CardWidth-Rail-24-RightMetaWidth(entry);
        return new Rect(rx-WaitBtnWidth,cy2-11,WaitBtnWidth,22);
    }
    internal string WaitActionAt(Point pt){
        int index=HitRowIndex(pt);
        if(!WaitActionRect(index).Contains(pt))return null;
        // A row identifies the navigation target only. Never associate it with a command card.
        return "wait:"+index+":"+Row(index).State+":"+RowIdentity(index);
    }
    double DrawWaitAction(DrawingContext dc,int index,double right){
        var r=WaitActionRect(index);
        if(r.IsEmpty)return right;
        bool hot=hoverPoint.HasValue && r.Contains(hoverPoint.Value);
        dc.DrawRoundedRectangle(Ink(hot?"48FF903E":"24FF903E"),new Pen(Ink(hot?"B3FFAA64":"60FF903E"),.7),r,7,7);
        var label=Format("去处理 ↗",11.5,hot?"FFE5CC":"FFC18B",true);
        dc.DrawText(label,new Point(r.X+(r.Width-label.Width)/2,r.Y+(r.Height-label.Height)/2));
        return r.Left-8;
    }
    internal Rect MoreRowRect(){
        if(!expanded || approvalOpen || OverflowCount<=0)return Rect.Empty;
        double y=CardHeight-MoreRowHeight-6;
        return new Rect(10,y,CardWidth-20,MoreRowHeight);
    }
    public int HitRowIndex(Point pt){
        if(!expanded || approvalOpen)return -1;
        for(int i=0;i<VisibleRowCount;i++)if(RowRect(i).Contains(pt))return i;
        return -1;
    }
    public bool HitMoreRow(Point pt){return MoreRowRect().Contains(pt);}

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
            mono?UiFonts.Mono:(medium?UiFonts.Medium:UiFonts.Regular),size,Ink(hex),VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }
    void Text(DrawingContext dc,string text,double x,double y,double size,string hex,double maxWidth,bool medium,bool mono=false){
        if(maxWidth<=4 || String.IsNullOrEmpty(text))return;
        var ft=Format(text,size,hex,medium,mono);
        if(size==15 && medium)ft.SetFontWeight(FontWeights.SemiBold);
        ft.MaxTextWidth=maxWidth;ft.MaxLineCount=1;ft.Trimming=TextTrimming.CharacterEllipsis;
        dc.DrawText(ft,new Point(x,y-ft.Height/2));
    }
    static void Box(DrawingContext dc,double x,double y,double w,double h,double r,string hex){
        dc.DrawRoundedRectangle(Ink(hex),null,new Rect(x,y,w,h),r,r);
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
    internal double TargetRadius {
        get{return expanded?(IsSingleExpanded?20:22):IsGrown?18:(notch?13:16);}
    }
    internal bool canvasMode, morphing, morphBottom, morphExpanding;
    internal double morphCurW, morphCurH, morphCurR, morphTargetW, morphTargetH, morphGhostW, morphGhostH;
    internal double morphTargetAlpha=1, morphGhostAlpha, morphSlideY;
    internal string morphAlign="center";
    internal ImageSource morphGhost;
    Geometry ShellGeometry(Rect rect,double r){
        double rr=Math.Max(0,Math.Min(r,Math.Min(rect.Width,rect.Height)/2.0));
        if(!notch || morphBottom){
            var rg=new RectangleGeometry(rect,rr,rr);
            rg.Freeze();
            return rg;
        }
        var shape=new StreamGeometry();
        using(var path=shape.Open()){
            path.BeginFigure(new Point(rect.Left,rect.Top-1),true,true);
            path.LineTo(new Point(rect.Left,rect.Bottom-rr),true,false);
            path.QuadraticBezierTo(new Point(rect.Left,rect.Bottom),new Point(rect.Left+rr,rect.Bottom),true,false);
            path.LineTo(new Point(rect.Right-rr,rect.Bottom),true,false);
            path.QuadraticBezierTo(new Point(rect.Right,rect.Bottom),new Point(rect.Right,rect.Bottom-rr),true,false);
            path.LineTo(new Point(rect.Right,rect.Top-1),true,false);
        }
        shape.Freeze();
        return shape;
    }
    void BackgroundShape(DrawingContext dc,double w,double h){
        var rect=new Rect(.4,.4,Math.Max(1,w-.8),Math.Max(1,h-.8));
        DrawShell(dc,rect,TargetRadius);
    }
    void DrawShell(DrawingContext dc,Rect rect,double r){
        var fill=Ink("000000");
        string edgeHex=explicitPinned?"3CFFFFFF":dwellActive?"38FFFFFF":"1CFFFFFF";
        var edge=new Pen(Ink(edgeHex),0.8);
        if(!notch || morphBottom){
            dc.DrawRoundedRectangle(fill,edge,rect,r,r);
            double rr=Math.Min(r,rect.Width/2.0);
            if(rect.Width>rr*2+4)dc.DrawLine(new Pen(Ink("10FFFFFF"),1),new Point(rect.Left+rr,rect.Top+.6),new Point(rect.Right-rr,rect.Top+.6));
            return;
        }
        dc.DrawGeometry(fill,edge,ShellGeometry(rect,r));
    }
    string DotHex(Job entry){
        return entry.Ended?BandStart[(int)SignalFor(entry)]:entry.Waiting?"FF9C3E":entry.status=="idle"?"6E7687":"FF7E3E";
    }
    static string StateHex(Job entry){
        return entry.Ended?"8E8E93":entry.Waiting?"FFB26B":entry.status=="idle"?"8E8E93":"C7C7CC";
    }
    // Completion notifications may describe a different session or an older turn.
    // Keep the live snapshot authoritative until there are no active rows.
    internal bool LiveActivity {get{return job!=null && !job.Ended && job.status!="idle" &&
        (job.Waiting || active>0 || waiting>0);}}
    internal bool CompletionNotice {get{
        string kind=activeToast!=null?activeToast.Kind:inlineWhisperKind;
        return kind=="done" || kind=="ended";
    }}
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
    internal void DrawAgentMark(DrawingContext dc,Job entry,double cx,double cy,double size=15.0,bool halo=false){
        string key=entry==null?"kettu":entry.AgentKey;
        if(key=="kettu"){
            if(halo){
                double hs=size/20.0;
                dc.PushTransform(new TranslateTransform(cx-size/2,cy-size/2));
                dc.PushTransform(new ScaleTransform(hs,hs));
                dc.DrawGeometry(Ink("000000"),new Pen(Ink("000000"),3.8){LineJoin=PenLineJoin.Round},Ears);
                dc.Pop();dc.Pop();
            }
            Fox(dc,cx-size/2,cy-size/2,size);
            return;
        }
        if(key=="unknown"){
            var tile=new Rect(cx-size/2,cy-size/2,size,size);
            double rad=Math.Round(size*0.28,1);
            dc.DrawRoundedRectangle(Ink("232834"),new Pen(Ink(halo?"000000":"2CFFFFFF"),halo?1.8:0.7),tile,rad,rad);
            var initial=Format(entry.AgentInitial,Math.Max(8.5,size*0.64),"E5E7EB",true);
            dc.DrawText(initial,new Point(cx-initial.Width/2,cy-initial.Height/2));
            return;
        }
        var geo=MarkFor(key);
        double s=size/24.0;
        dc.PushTransform(new TranslateTransform(cx-size/2,cy-size/2));
        dc.PushTransform(new ScaleTransform(s,s));
        if(halo){
            dc.DrawGeometry(Ink("000000"),new Pen(Ink("000000"),3.6/s){LineJoin=PenLineJoin.Round},geo);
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
    void Badge(DrawingContext dc,Job entry,double cx,double cy){
        DrawAgentMark(dc,entry,cx,cy,15.5,false);
    }
    static readonly int[] RingPos={0,1,2,7,-1,3,6,5,4};
    static readonly double[] TwinkleOff={0,0.53,0.21,0.78,0.37,0.91,0.12,0.66,0.45};
    static readonly double[] TrailT={0,0.4,1.0}, TrailV={1.0,0.22,0.22};
    static readonly double[] TwinkleT={0,0.15,0.3,1.0}, TwinkleV={0.22,1.0,0.22,0.22};
    static readonly double[] SwapT={0,0.5,1.0}, SwapV={0.22,1.0,0.22};
    static readonly double[] FillT={0,0.55,0.62,1.0}, FillV={1.0,1.0,0.22,0.22};
    static readonly double[] SweepEdgeT={0,0.125,0.25,0.75,0.875,1.0}, SweepEdgeV={1.0,0.74,0.22,0.22,0.74,1.0};
    static readonly double[] SweepMidT={0,0.125,0.25,0.375,0.5,0.625,0.75,0.875,1.0}, SweepMidV={0.22,0.36,1.0,0.36,0.22,0.36,1.0,0.36,0.22};
    static double KeyVal(double[] times,double[] vals,double p,bool ease){
        double u=p%1.0;if(u<0)u+=1.0;
        for(int i=1;i<times.Length;i++){
            if(u<=times[i]){
                double span=times[i]-times[i-1];
                double f=span>0?(u-times[i-1])/span:0;
                if(ease)f=f*f*(3-2*f);
                return vals[i-1]+(vals[i]-vals[i-1])*f;
            }
        }
        return vals[vals.Length-1];
    }
    static string ResolveTurnPattern(PulseSignal signal,string phase){
        if(phase=="think" || phase=="read" || phase=="search" || phase=="edit" || phase=="fetch" || phase=="compact" || phase=="write")return phase;
        if(signal==PulseSignal.Thinking)return "think";
        if(signal==PulseSignal.Reply)return "write";
        return "chase";
    }
    static void DrawHaloDot(DrawingContext dc,double cx,double cy,string coreHex,string haloHex,double coreR,double haloR){
        dc.DrawEllipse(Ink(haloHex),null,new Point(cx,cy),haloR,haloR);
        dc.DrawEllipse(Ink(coreHex),null,new Point(cx,cy),coreR,coreR);
    }
    static void DrawDoneCheck(DrawingContext dc,double cx,double cy,double s){
        dc.DrawEllipse(Ink("2E4FD18B"),new Pen(Ink("4FD18B"),1.15*s),new Point(cx,cy),5.4*s,5.4*s);
        var g=new StreamGeometry();
        using(var p=g.Open()){
            p.BeginFigure(new Point(cx-2.4*s,cy+0.2*s),false,false);
            p.LineTo(new Point(cx-0.6*s,cy+2.0*s),true,false);
            p.LineTo(new Point(cx+2.6*s,cy-1.8*s),true,false);
        }
        g.Freeze();
        dc.DrawGeometry(null,new Pen(Ink("4FD18B"),1.35*s){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round},g);
    }
    static void DrawWarnTriangle(DrawingContext dc,double cx,double cy,double s){
        var g=new StreamGeometry();
        using(var p=g.Open()){
            p.BeginFigure(new Point(cx,cy-5.0*s),true,true);
            p.LineTo(new Point(cx+5.2*s,cy+4.2*s),true,false);
            p.LineTo(new Point(cx-5.2*s,cy+4.2*s),true,false);
        }
        g.Freeze();
        dc.DrawGeometry(null,new Pen(Ink("F27C73"),1.2*s){LineJoin=PenLineJoin.Round},g);
        dc.DrawLine(new Pen(Ink("F27C73"),1.2*s){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},
            new Point(cx,cy-1.8*s),new Point(cx,cy+1.2*s));
        dc.DrawEllipse(Ink("F27C73"),null,new Point(cx,cy+2.8*s),0.75*s,0.75*s);
    }
    static SolidColorBrush OrangeAlpha(double opacity,bool hotHead){
        if(opacity<0)opacity=0;else if(opacity>1)opacity=1;
        if(hotHead)return new SolidColorBrush(Color.FromRgb(0xFF,0xAD,0x75));
        return new SolidColorBrush(Color.FromArgb((byte)Math.Round(255*opacity),0xFF,0x7E,0x3E));
    }
    void Matrix(DrawingContext dc,double cx,double cy,PulseSignal signal,double scaleFactor=1.0,string phase=null){
        // Non-running semantic signals (Mac SignalView style: NO 3x3 dot matrix!)
        if(signal==PulseSignal.Waiting){
            double pulse=Animate?0.84+0.18*(0.5+0.5*Math.Cos(tick*appearance.Speed*0.01*Math.PI)):1.0;
            DrawHaloDot(dc,cx,cy,"FF9C3E","3DFF9C3E",3.3*scaleFactor,6.2*scaleFactor*pulse);
            return;
        }
        if(signal==PulseSignal.Success){DrawDoneCheck(dc,cx,cy,scaleFactor);return;}
        if(signal==PulseSignal.Error){DrawWarnTriangle(dc,cx,cy,scaleFactor);return;}
        if(signal==PulseSignal.Neutral){dc.DrawEllipse(Ink("6E7687"),null,new Point(cx,cy),2.6*scaleFactor,2.6*scaleFactor);return;}

        // Unified warm-orange 8-phase TurnDots for all running states.
        string pat=ResolveTurnPattern(signal,phase);
        double period=pat=="chase"?0.96:pat=="think"?2.0:pat=="read"?1.5:pat=="search"?1.6:
            pat=="edit"?1.4:pat=="write"?1.8:1.2;
        bool ease=pat=="think" || pat=="edit";
        bool moving=Animate;
        double loopPos=moving?((tick*appearance.Speed*0.01)/period)%1.0:(pat=="chase"?6.0/8.0:0.0);
        double stepX=4.6*scaleFactor, stepY=4.4*scaleFactor;
        for(int i=0;i<9;i++){
            int gx=i%3, gy=i/3;
            int x=gx-1, y=gy-1;
            double[] kt=TrailT, kv=TrailV;
            double at=0;
            bool skip=false;
            if(pat=="chase"){
                int place=RingPos[i];
                if(place<0)skip=true;
                else at=place/8.0;
            }else if(pat=="think"){
                kt=TwinkleT;kv=TwinkleV;at=(1.0-TwinkleOff[i])%1.0;
            }else if(pat=="read"){
                at=(gy*1.2+gx*0.3)/3.6;
            }else if(pat=="search"){
                if(gx==1){kt=SweepMidT;kv=SweepMidV;at=0;}
                else{kt=SweepEdgeT;kv=SweepEdgeV;at=gx/4.0;}
            }else if(pat=="edit"){
                kt=SwapT;kv=SwapV;at=((gx+gy)%2==1)?0.5:0.0;
            }else if(pat=="fetch"){
                double d=Math.Sqrt(x*x+y*y);
                at=d/2.6;
            }else if(pat=="compact"){
                double d=Math.Sqrt(x*x+y*y);
                at=(Math.Sqrt(2.0)-d)/2.6;
            }else if(pat=="write"){
                kt=FillT;kv=FillV;at=i*0.05;
            }
            double opacity=0.16;
            bool hot=false;
            if(!skip){
                double start=(1.0-at)%1.0;
                double ph=(start+loopPos)%1.0;
                opacity=KeyVal(kt,kv,ph,ease);
                if(pat=="chase" && ph<0.085)hot=true;
            }
            double r=(skip?0.95:(hot?1.45:1.12+0.26*opacity))*scaleFactor;
            dc.DrawEllipse(OrangeAlpha(skip?0.16:opacity,hot),null,new Point(cx+x*stepX,cy+y*stepY),r,r);
        }
    }
    Job FindToastJob(){
        if(activeToast==null || String.IsNullOrEmpty(activeToast.SessionId))return null;
        if(toastJob!=null && toastJob.sessionId==activeToast.SessionId)return toastJob;
        if(job!=null && job.sessionId==activeToast.SessionId)return job;
        for(int i=0;i<others.Length;i++)if(others[i].sessionId==activeToast.SessionId)return others[i];
        return recent!=null && recent.sessionId==activeToast.SessionId?recent:null;
    }
    void DrawCompact(DrawingContext dc,double w){
        double cy=CompactHeight/2.0;
        bool approval=!demo && approvalCount>0;
        bool notice=activeToast!=null && !LiveActivity && CompletionNotice && !approval;
        bool wait=approval || job.Waiting || waiting>0;
        int count=ended?removed:(int)Math.Min(3L,(long)active+waiting);
        int layers=options.ShowSessions && !notice?Math.Min(3,Math.Max(1,count)):1;
        // Shape-hugging stacked silhouettes when multiple concurrent sessions exist (max 3).
        for(int i=layers-1;i>0;i--)
            dc.DrawEllipse(Ink(i==1?"3E4656":"262B36"),new Pen(Ink("000000"),1.6),new Point(22+i*6.5,cy),7.2,7.2);
        if(notice || job.status=="idle")Fox(dc,14,cy-8,16);
        else DrawAgentMark(dc,job,22,cy,15.5,layers>1);
        string label,metric=null;
        if(approval){label="待审批";metric=approvalCount.ToString();}
        else if(notice)label=activeToast.Kind=="done"?"本轮完成":"本轮已结束";
        else if(wait){label=job.SummaryOnly?"工作流请求":waiting>1 || !job.Waiting?"待处理":job.State;metric=Math.Max(1,waiting).ToString();}
        else if(ended){label="本轮已结束";if(removed>1)metric=removed.ToString();}
        else if(job.status=="idle")label="Kettu · 空闲";
        else if(active>1){label="运行中";metric=active.ToString();}
        else{
            label=job.Agent+" · "+job.State;
            if(options.ShowPlan && job.HasPlan)metric=job.plan.done+"/"+job.plan.total;
        }
        double left=38+6.5*(layers-1),right=w-42;
        bool showCompactRing=!approval && !notice && !wait && !ended && active<=1 && options.ShowPlan && job.HasPlan && !job.SummaryOnly;
        if(showCompactRing){
            double afterRing=DrawPlan(dc,job,right,cy);
            if(right-afterRing>right-left-48){
                var pct=Format(Math.Floor(100.0*job.plan.done/job.plan.total)+"%",11.5,"B4C2D9",false,true);
                right-=pct.Width+8;
                dc.DrawText(pct,new Point(right+8-pct.Width,cy-pct.Height/2));
            }else{
                right=afterRing;
            }
        }else if(metric!=null){
            var number=Format(metric,11.5,wait?"FFBE6B":"B4C2D9",false,true);
            if(number.Width>right-left-68 && job.HasPlan && !wait && active<=1)
                number=Format(Math.Floor(100.0*job.plan.done/job.plan.total)+"%",11.5,"B4C2D9",false,true);
            right-=number.Width;
            dc.DrawText(number,new Point(right,cy-number.Height/2));
            right-=8;
        }
        if(Format(label,12,"FFFFFF",true).Width>right-left && !wait && !notice && !ended)label=job.State;
        Text(dc,label,left,cy,12,wait?"FFD29B":"F4F6FA",right-left,true);
        Matrix(dc,w-21,cy,wait?PulseSignal.Waiting:Signal,1.0,wait || notice || ended?null:job.phase);
    }
    void DrawGrown(DrawingContext dc,double w){
        var n=activeToast;
        string fg=n.Kind=="error"?"FF8A80":n.Kind=="limit"?"FFCB6B":n.Kind=="done"?"6CE0A0":"B0B8C7";
        string bg=n.Kind=="error"?"26FF6B63":n.Kind=="limit"?"24FFBC57":n.Kind=="done"?"2242D392":"1EFFFFFF";
        string rim=n.Kind=="error"?"48FF6B63":n.Kind=="limit"?"48FFBC57":n.Kind=="done"?"4442D392":"28FFFFFF";
        string tag=n.Kind=="error"?"执行出错":n.Kind=="limit"?"额度预警":n.Kind=="done"?"本轮完成":"本轮结束";
        var matched=FindToastJob();
        // Top band: Agent mark + status capsule + optional queue count / paused tag (no ticking timer!)
        if(matched!=null)DrawAgentMark(dc,matched,Rail+7.5,20,15,false);
        else Fox(dc,Rail,12.5,15);
        var tagFt=Format(tag,11,fg,true);
        var pillRect=new Rect(38,10.5,tagFt.Width+20,19);
        dc.DrawRoundedRectangle(Ink(bg),new Pen(Ink(rim),0.7),pillRect,9.5,9.5);
        Box(dc,pillRect.X+7,pillRect.Y+6.7,5.5,5.5,2.75,fg);
        dc.DrawText(tagFt,new Point(pillRect.X+15,pillRect.Y+(pillRect.Height-tagFt.Height)/2));
        double rx=w-Rail;
        if(n.Paused){
            var pFt=Format("已暂停",10.5,"8E8E93",false);
            rx-=pFt.Width;
            dc.DrawText(pFt,new Point(rx,20-pFt.Height/2));
            rx-=6;
        }
        if(toastQueued>0){
            string q="+"+toastQueued;
            var qFt=Format(q,10.5,"C7C7CC",false,true);
            double qW=qFt.Width+10;
            rx-=qW;
            Box(dc,rx,12,qW,16,8,"18FFFFFF");
            dc.DrawText(qFt,new Point(rx+5,20-qFt.Height/2));
        }
        // Bottom 2 lines aligned cleanly to unified 16px rail (no internal countdown bar)
        string title=String.IsNullOrEmpty(n.Title)?tag:n.Title;
        double titleMax=w-Rail*2;
        if(matched!=null && options.ShowSource && !matched.SummaryOnly){
            string src=matched.hostId=="local"?"本机":"远程";
            var srcFt=Format(src,10,"9EA7B8",false);
            double sw=srcFt.Width+10;
            var tFt=Format(title,12.5,"F2F2F7",true);
            double tx=Rail+Math.Min(tFt.Width,titleMax-sw-8)+6;
            Text(dc,title,Rail,42,12.5,"F2F2F7",titleMax-sw-8,true);
            Box(dc,tx,42-8,sw,16,5,"14FFFFFF");
            dc.DrawText(srcFt,new Point(tx+5,42-srcFt.Height/2));
        }else{
            Text(dc,title,Rail,42,12.5,"F2F2F7",titleMax,true);
        }
        string body=LocalizeOutcome(n.Body,n.Kind);
        if(!String.IsNullOrEmpty(body))Text(dc,body,Rail,60,11.5,"8E8E93",titleMax,false);
    }
    double DrawChip(DrawingContext dc,string text,double x,double cy,string bg="14FFFFFF",string fg="9EA7B8"){
        var ft=Format(text,10.5,fg,false);
        double cw=ft.Width+10;
        Box(dc,x,cy-8,cw,16,4.5,bg);
        dc.DrawText(ft,new Point(x+5,cy-ft.Height/2));
        return cw+5;
    }
    void DrawMetaChips(DrawingContext dc,Job entry,double x,double cy,double maxRight){
        double cx=x;
        var live=LiveRow(entry);
        if(live!=null && expanded){
            string status=entry.Ended && live.at>=entry.startedAt.GetValueOrDefault() && now-live.at<=15000 && live.at<=now+1000?
                LocalizeOutcome(live.outcome,live.state=="error"?"error":"ended"):
                live.state=="error"?"出错":live.state=="permission" && entry.Waiting?"等待授权":null;
            if(!String.IsNullOrEmpty(live.preview)){
                Text(dc,(String.IsNullOrEmpty(status)?"":status+" · ")+live.preview,cx,cy,11,"A4AEC1",maxRight-cx,false);
                return;
            }
            if(!String.IsNullOrEmpty(status)){
                cx+=DrawChip(dc,status,cx,cy,entry.Ended?"14FFFFFF":"24FF6B63",entry.Ended?"9EA7B8":"FF9A92");
            }
        }
        if(entry.SummaryOnly){
            Text(dc,"请在 Kettu 查看工作流请求",cx,cy,11,"9EA7B8",maxRight-cx,false);
            return;
        }
        if(entry.AgentKey=="unknown" && titles.Get(entry)!=null && maxRight-cx>48){
            cx+=DrawChip(dc,entry.Agent,cx,cy,"14FFFFFF","AEB6C4");
        }
        if(options.ShowSource && maxRight-cx>36){
            cx+=DrawChip(dc,entry.hostId=="local"?"本机":"远程",cx,cy,"12FFFFFF","96A0B2");
        }
        string model=options.ShowModel?entry.ModelLabel():null;
        if(model!=null && maxRight-cx>48){
            var mFt=Format(model,10.5,"8E97A8",false,true);
            double mw=Math.Min(mFt.Width+10,maxRight-cx);
            if(mw>=36){
                Box(dc,cx,cy-8,mw,16,4.5,"0EFFFFFF");
                Text(dc,model,cx+5,cy,10.5,"8E97A8",mw-10,false,true);
            }
        }
    }
    void DrawSingleSession(DrawingContext dc,double w){
        double wy=0;
        if(!String.IsNullOrEmpty(inlineWhisperText)){
            var wr=new Rect(12,6,w-24,24);
            dc.DrawRoundedRectangle(Ink("0CFFFFFF"),new Pen(Ink("14FFFFFF"),0.6),wr,8,8);
            string wd=inlineWhisperKind=="error"?"FF6B63":inlineWhisperKind=="limit"?"FFBC57":inlineWhisperKind=="done"?"42D392":"A0A7B6";
            Box(dc,wr.X+9,wr.Y+9.2,5.5,5.5,2.8,wd);
            Text(dc,inlineWhisperText,wr.X+20,wr.Y+12,11,"C7C7CC",wr.Width-28,false);
            wy=30;
        }
        var entry=job;
        bool hasWaitBtn=entry.NeedsAuthorization && !entry.SummaryOnly && !demo;
        double topY=wy+25,botY=wy+54;
        RowSurface(dc,RowRect(0),entry,0);
        DrawAgentMark(dc,entry,Rail+8,topY,16,false);
        if(hasWaitBtn){
            double btnLeft=DrawWaitAction(dc,0,w-Rail-22);
            DrawRowHeading(dc,entry,42,topY,btnLeft-42,true);
            Matrix(dc,w-Rail-7,topY,PulseSignal.Waiting,0.92,null);
        }else{
            var stateFt=Format(entry.State,12.5,entry.Waiting?"FFB26B":"E3E7F2",false);
            double stateX=w-Rail-stateFt.Width;
            DrawRowHeading(dc,entry,42,topY,stateX-62,true);
            if(!entry.Ended && entry.status!="idle")
                Matrix(dc,stateX-11,topY,SignalFor(entry),entry.Waiting?0.85:0.72,entry.Waiting?null:entry.phase);
            else
                Matrix(dc,stateX-11,topY,SignalFor(entry),0.78,null);
            dc.DrawText(stateFt,new Point(stateX,topY-stateFt.Height/2));
        }

        // Bottom line strictly aligned to x=42 (no duplicate ↗ when "去处理 ↗" is shown)
        bool showOpenArrow=ShowSingleTools && !OpenKettuRect.IsEmpty;
        double right=showOpenArrow?OpenKettuRect.Left-8:w-Rail;
        double afterPlan=DrawPlan(dc,entry,right,botY);
        if(afterPlan==right && options.ShowDuration){
            string dur=entry.ShortDuration(now);
            if(!String.IsNullOrEmpty(dur)){
                var dFt=Format(dur,11,hasWaitBtn?"FFBE78":"9EA7B8",false,true);
                right-=dFt.Width;
                dc.DrawText(dFt,new Point(right,botY-dFt.Height/2));
                right-=10;
            }
        }else{
            right=afterPlan;
        }
        DrawMetaChips(dc,entry,42,botY,right-4);
        if(!showOpenArrow)return;
        var open=OpenKettuRect;
        bool hot=hoverPoint.HasValue && open.Contains(hoverPoint.Value);
        if(hot)Box(dc,open.X,open.Y,open.Width,open.Height,7,"18FFFFFF");
        var pen=new Pen(Ink(hot?"FFFFFF":"9EA7B8"),1.4){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        var arrow=new Point(open.X+16.5,open.Y+7.5);
        dc.DrawLine(pen,new Point(arrow.X-9,arrow.Y+9),arrow);
        dc.DrawLine(pen,new Point(arrow.X-8,arrow.Y),arrow);
        dc.DrawLine(pen,new Point(arrow.X,arrow.Y+8),arrow);
    }
    void DrawHeader(DrawingContext dc,double w){
        double h=approvalOpen?ApprovalHeader:Header;
        double cy=h/2.0;
        if(demo || approvalOpen || TotalRows==0 || job==null || job.SummaryOnly)Fox(dc,Rail,cy-8,16);
        else DrawAgentMark(dc,job,Rail+8,cy,15.5,false);

        double leftUsed=Rail+22;
        if(demo){
            Text(dc,"模拟演示",40,cy,12.5,"F2F2F7",120,true);
            leftUsed=104;
        }else if(approvalOpen){
            Text(dc,"审批确认",40,cy,12.5,"F2F2F7",120,true);
            leftUsed=104;
        }else if(TotalRows==0){
            Text(dc,"Kettu Pulse",40,cy,12.5,"F2F2F7",120,true);
            leftUsed=124;
        }else{
            Matrix(dc,44,cy,Signal,0.78,job!=null && !job.Waiting && !job.Ended?job.phase:null);
            leftUsed=60;
        }

        double cursor=w-Rail;
        // Quiet borderless "Kettu ↗" link (omitted when overflow footer already shows "全部 ↗")
        var openR=OpenKettuRect;
        if(!openR.IsEmpty){
            bool hoverOpen=hoverPoint.HasValue && openR.Contains(hoverPoint.Value);
            if(hoverOpen)Box(dc,openR.X,openR.Y,openR.Width,openR.Height,7,"18FFFFFF");
            Text(dc,"Kettu ↗",openR.X+5,openR.Y+openR.Height/2,11.5,hoverOpen?"F2F2F7":"8E8E93",44,false);
            cursor=openR.Left-8;
        }
        // Interactive orange approval trigger when real approvals exist
        if(ShowApprovalTrigger){
            var btn=ApprovalButtonRect;
            bool hoverApp=hoverPoint.HasValue && btn.Contains(hoverPoint.Value);
            dc.DrawRoundedRectangle(Ink(hoverApp?"38FA6E28":"24FA6E28"),new Pen(Ink(hoverApp?"78FB8A55":"50FB8A55"),0.8),btn,12,12);
            Box(dc,btn.X+8,btn.Y+btn.Height/2-2.6,5.2,5.2,2.6,"FA6E28");
            string btnText=approvalOpen?"收起审批":"审批 "+approvalCount;
            Text(dc,btnText,btn.X+17,btn.Y+btn.Height/2,11.5,"FB8A55",btn.Width-30,true);
            Text(dc,approvalOpen?"▴":"▾",btn.Right-13,btn.Y+btn.Height/2,9.5,"FB8A55",11,false);
            cursor=btn.Left-8;
        }
        // Dynamic-width priority pills (max 2): waiting > running > unread (never truncates "28 未读"!)
        if(!approvalOpen && !demo && TotalRows>0){
            var pills=new List<Tuple<string,string,string,string>>();
            if(waiting>0)pills.Add(Tuple.Create(waiting+" 待处理","28FA8C3A","50FA8C3A","FFC285"));
            if(active>0)pills.Add(Tuple.Create(active+" 在跑","1E2028","1AFFFFFF","E5E7EB"));
            if(unread>0)pills.Add(Tuple.Create(unread+" 未读","1A2742","385B9AFF","82B4FF"));
            // Select up to 2 highest-priority pills, then draw right-to-left in reverse so reading order stays highest-first.
            var picked=new List<Tuple<string,string,string,string,double>>();
            double avail=cursor-leftUsed-4;
            for(int i=0;i<pills.Count && picked.Count<2;i++){
                var p=pills[i];
                var ft=Format(p.Item1,11,p.Item4,true);
                double pw=Math.Ceiling(ft.Width)+14;
                if(pw+(picked.Count>0?6:0)>avail)continue;
                picked.Add(Tuple.Create(p.Item1,p.Item2,p.Item3,p.Item4,pw));
                avail-=pw+(picked.Count>1?6:0);
            }
            for(int i=picked.Count-1;i>=0;i--){
                var p=picked[i];
                var ft=Format(p.Item1,11,p.Item4,true);
                cursor-=p.Item5;
                var pr=new Rect(cursor,cy-9.5,p.Item5,19);
                dc.DrawRoundedRectangle(Ink(p.Item2),new Pen(Ink(p.Item3),0.7),pr,9.5,9.5);
                dc.DrawText(ft,new Point(pr.X+(pr.Width-ft.Width)/2,cy-ft.Height/2));
                cursor-=6;
            }
        }
    }
    void DrawRowHeading(DrawingContext dc,Job entry,double x,double y,double maxWidth,bool single=false){
        string full=Heading(entry);
        if(full.StartsWith("#") && full.Contains("  ")){
            int sep=full.IndexOf("  ",StringComparison.Ordinal);
            string num=full.Substring(0,sep);
            string rest=full.Substring(sep+2);
            var nFt=Format(num,single?13:11.5,single?"8E97A8":"686870",false,true);
            if(nFt.Width+20<maxWidth){
                dc.DrawText(nFt,new Point(x,y-nFt.Height/2));
                Text(dc,rest,x+nFt.Width+5,y,single?14.5:12.5,single?"FAFBFF":"F2F2F7",maxWidth-nFt.Width-5,true);
                return;
            }
        }
        Text(dc,full,x,y,single?14.5:12.5,single?"FAFBFF":"F2F2F7",maxWidth,true);
    }
    int hotRow=-1;
    double hotSince;
    internal void UpdateHoverRow(Point? pt){
        hoverPoint=pt;
        int hit=expanded && !approvalOpen && pt.HasValue?HitRowIndex(pt.Value):-1;
        if(hit!=hotRow){hotRow=hit;hotSince=tick;}
    }
    void RowSurface(DrawingContext dc,Rect rect,Job entry,int index){
        bool selected=index==selectedIndex;
        if(selected){
            dc.DrawRoundedRectangle(Ink("245B9AFF"),new Pen(Ink("735B9AFF"),0.8),rect,10,10);
        }else if(entry.Waiting){
            dc.DrawRoundedRectangle(Ink("1CFF903E"),new Pen(Ink("4DFF903E"),0.7),rect,10,10);
        }else if(index==0){
            dc.DrawRoundedRectangle(Ink("151518"),new Pen(Ink("18FFFFFF"),0.6),rect,10,10);
        }
        if(hotRow==index && !selected){
            double t=Animate?Math.Max(0,Math.Min(1,(tick-hotSince)/.095)):1;
            dc.PushOpacity(1-.72*Math.Pow(1-t,3));
            dc.DrawRoundedRectangle(Ink("17171B"),null,rect,10,10);
            dc.Pop();
        }
    }
    double DrawPlan(DrawingContext dc,Job entry,double right,double cy){
        if(!options.ShowPlan || !entry.HasPlan || entry.SummaryOnly)return right;
        double ratio=(double)entry.plan.done/entry.plan.total;
        string tint=entry.Waiting?"FFBC57":"42D392";
        var ft=Format(entry.plan.done+"/"+entry.plan.total,11,"CED8E9",false,true);
        right-=ft.Width;
        dc.DrawText(ft,new Point(right,cy-ft.Height/2));
        double cx=right-11;
        dc.DrawEllipse(null,new Pen(Ink("2E3544"),1.8),new Point(cx,cy),5.5,5.5);
        if(ratio>0){
            double angle=ratio*2*Math.PI;
            var arc=new StreamGeometry();
            using(var path=arc.Open()){
                path.BeginFigure(new Point(cx,cy-5.5),false,false);
                path.ArcTo(new Point(cx+5.5*Math.Sin(angle),cy-5.5*Math.Cos(angle)),new Size(5.5,5.5),
                    0,ratio>.5,SweepDirection.Clockwise,true,false);
            }
            arc.Freeze();
            dc.DrawGeometry(null,new Pen(Ink(tint),1.8){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},arc);
        }
        return cx-14;
    }
    void DrawRow(DrawingContext dc,Job entry,int index,double y){
        var rect=RowRect(index);
        RowSurface(dc,rect,entry,index);
        double cy=rect.Top+rect.Height/2;
        DrawAgentMark(dc,entry,Rail+8,CompactRows?cy:y+16,15.5,false);
        double top=CompactRows?cy:y+15;
        double right=CardWidth-Rail;

        // Far-right fixed 16px signal slot (aligned across every row)
        double sigCx=right-8;
        bool running=!entry.Ended && !entry.Waiting && (entry.status=="running" || entry.status=="starting");
        if(entry.Waiting)Matrix(dc,sigCx,top,PulseSignal.Waiting,0.85,null);
        else if(running)Matrix(dc,sigCx,top,SignalFor(entry),0.72,entry.phase);
        else if(index==selectedIndex)DrawHaloDot(dc,sigCx,top,"5B9AFF","385B9AFF",3.1,5.6);
        else if(entry.Ended)Matrix(dc,sigCx,top,SignalFor(entry),0.72,null);
        right-=24;

        bool calm=!entry.Waiting && !running;
        if(CompactRows && hotRow==index && calm && !entry.NeedsAuthorization){
            var openFt=Format("打开 ↗",11,"E5E7EB",false);
            right-=openFt.Width;
            dc.DrawText(openFt,new Point(right,top-openFt.Height/2));
            DrawRowHeading(dc,entry,42,top,right-50);
            return;
        }

        // Mutually exclusive right slot: PlanRing+fraction OR ShortDuration
        double afterPlan=DrawPlan(dc,entry,right,top);
        if(afterPlan==right && options.ShowDuration){
            string dur=entry.ShortDuration(now);
            if(!String.IsNullOrEmpty(dur)){
                var tFt=Format(dur,11,"96A0B2",false,true);
                right-=tFt.Width;
                dc.DrawText(tFt,new Point(right,top-tFt.Height/2));
                right-=8;
            }
        }else{
            right=afterPlan;
        }

        // "去处理 ↗" sits cleanly to the left of aligned time & orange indicator!
        if(entry.NeedsAuthorization && !entry.SummaryOnly && !demo){
            right=DrawWaitAction(dc,index,right);
        }

        DrawRowHeading(dc,entry,42,top,right-48);
        if(!CompactRows){
            double bottom=y+35;
            DrawMetaChips(dc,entry,42,bottom,CardWidth-Rail-24);
        }
    }
    void DrawSessions(DrawingContext dc,double w,double h){
        double y=Header+2;
        if(!String.IsNullOrEmpty(inlineWhisperText)){
            var wr=new Rect(12,y,w-24,24);
            dc.DrawRoundedRectangle(Ink("0CFFFFFF"),new Pen(Ink("14FFFFFF"),0.6),wr,8,8);
            string wd=inlineWhisperKind=="error"?"FF6B63":inlineWhisperKind=="limit"?"FFBC57":inlineWhisperKind=="done"?"42D392":"A0A7B6";
            Box(dc,wr.X+9,wr.Y+9.2,5.5,5.5,2.8,wd);
            Text(dc,inlineWhisperText,wr.X+20,wr.Y+12,11,"C7C7CC",wr.Width-28,false);
            y+=30;
        }
        if(TotalRows==0){
            Text(dc,"暂无活动会话",Rail,y+16,12.5,"C7C7CC",w-Rail*2,true);
            Text(dc,"Kettu 在线空闲",Rail,y+34,11.5,"686870",w-Rail*2,false);
            return;
        }
        double rowH=CompactRows?RowOneLine:RowTwoLine;
        bool groups=ShowGroups;
        for(int i=0;i<VisibleRowCount;i++){
            var entry=Row(i);
            if(groups && (i==0 || Group(entry)!=Group(Row(i-1)))){
                int grpCount=entry.Ended?removed:entry.Waiting?waiting:active;
                Text(dc,Group(entry)+" "+grpCount,Rail,y+10,11,"7C8698",150,false);
                y+=Section;
            }
            DrawRow(dc,entry,i,y);
            y+=rowH;
        }
        if(OverflowCount>0){
            var mr=MoreRowRect();
            bool hm=hoverPoint.HasValue && mr.Contains(hoverPoint.Value);
            if(hm)Box(dc,mr.X,mr.Y,mr.Width,mr.Height,8,"17171B");
            Text(dc,"还有 "+OverflowCount+" 个活动会话",Rail,mr.Y+mr.Height/2,11.5,hm?"F2F2F7":"8E8E93",240,false);
            var allFt=Format("全部 ↗",11.5,hm?"F2F2F7":"9EA7B8",true);
            dc.DrawText(allFt,new Point(w-Rail-allFt.Width,mr.Y+(mr.Height-allFt.Height)/2));
        }
    }
    void RenderTargetContent(DrawingContext dc,double w,double h){
        if(!expanded && !approvalOpen){
            DrawBand(dc,w,h);
            if(IsGrown)DrawGrown(dc,w);
            else DrawCompact(dc,w);
            return;
        }
        if(IsSingleExpanded){
            DrawSingleSession(dc,w);
            DrawBand(dc,w,h);
            return;
        }
        DrawHeader(dc,w);
        if(approvalOpen){
            dc.DrawLine(new Pen(Ink("14FFFFFF"),0.6),new Point(0,ApprovalHeader),new Point(w,ApprovalHeader));
            return;
        }
        DrawSessions(dc,w,h);
        DrawBand(dc,w,h);
    }
    internal static double AlignOffsetX(double containerW,double itemW,string align){
        if(align=="left")return 0;
        if(align=="right")return Math.Max(0,containerW-itemW);
        return Math.Max(0,(containerW-itemW)/2.0);
    }
    internal void RenderCard(DrawingContext dc,double w,double h){
        if(w<24 || h<4 || (job==null && !IsGrown && !approvalOpen))return;
        double r=morphing?morphCurR:TargetRadius;
        var shellRect=new Rect(.4,.4,Math.Max(1,w-.8),Math.Max(1,h-.8));
        DrawShell(dc,shellRect,r);
        dc.PushClip(ShellGeometry(new Rect(0,0,w,h),r));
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
            double sx=AlignOffsetX(w,cw,morphAlign);
            double sy=morphBottom?Math.Max(0,h-ch):0;
            if(MinimalBar && !morphing){
                double bandH=6;
                double by=morphBottom?h-bandH:0;
                double bx=AlignOffsetX(w,CompactWidth,morphAlign);
                dc.PushTransform(new TranslateTransform(bx,by));
                DrawBand(dc,CompactWidth,bandH);
                dc.Pop();
                return;
            }
            var shellRect=new Rect(sx+.4,sy+.4,Math.Max(1,cw-.8),Math.Max(1,ch-.8));
            DrawShell(dc,shellRect,cr);
            var clip=ShellGeometry(new Rect(sx,sy,cw,ch),cr);
            dc.PushClip(clip);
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
            var shellRect=new Rect(sx+.4,sy+.4,Math.Max(1,curW-.8),Math.Max(1,curH-.8));
            DrawShell(dc,shellRect,morphCurR);
            var clip=ShellGeometry(new Rect(sx,sy,curW,curH),morphCurR);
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
