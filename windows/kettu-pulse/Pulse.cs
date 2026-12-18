using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Options = PluginControl.Options;

[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]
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
    public string Agent {
        get {
            int split=agentId==null?-1:agentId.IndexOf('~');
            switch(split<0?agentId:agentId.Substring(0,split)){
                case "codex":return "Codex";
                case "claude":return "Claude";
                case "gemini":return "Gemini";
                default:return "Kettu";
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
    public Job job,recent;
    public Job[] others=new Job[0];
    public Options options=new Options();
    public bool expanded, demo, notch, approvalOpen, bridgeLive, explicitPinned;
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

    internal const int Header=38, ApprovalHeader=42, Section=20, RowTwoLine=48, RowOneLine=30, MoreRowHeight=30, GrownHeight=80, CompactHeight=32, SingleCardHeight=76, MaxRows=6;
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
            string status=entry.Ended && live.at>=entry.startedAt.GetValueOrDefault() && now-live.at<=15000 && live.at<=now+1000 ? live.Reason :
                live.state=="error"?"出错":live.state=="permission" && entry.Waiting?"等待授权":null;
            if(!String.IsNullOrEmpty(live.preview))return (status==null?"":status+" · ")+live.preview;
            if(status!=null)return status;
        }
        var details=entry.Details(options);
        if(titles.Get(entry)==null)return details;
        return details.Length==0 ? entry.Agent : entry.Agent+" · "+details;
    }
    public double CardWidth {
        get{
            if(approvalOpen)return 424;
            if(!expanded)return IsGrown?352:228;
            if(IsSingleExpanded)return 350;
            if(TotalRows==0)return 312;
            if(TotalRows<=3)return 352;
            return 400;
        }
    }
    public double CardHeight {
        get{
            if(!expanded && !approvalOpen)return IsGrown?GrownHeight:CompactHeight;
            if(approvalOpen)return ApprovalHeader+Math.Max(70,approvalDrawerHeight);
            double whisperH=String.IsNullOrEmpty(inlineWhisperText)?0:30;
            if(IsSingleExpanded)return SingleCardHeight+whisperH;
            if(TotalRows==0)return Header+48;
            int sections=0;
            if(ShowGroups){
                sections=1;
                for(int i=1;i<VisibleRowCount;i++)
                    if(Group(Row(i))!=Group(Row(i-1)))sections++;
            }
            double rowH=CompactRows?RowOneLine:RowTwoLine;
            double moreH=OverflowCount>0?MoreRowHeight+4:0;
            return Header+whisperH+sections*Section+VisibleRowCount*rowH+moreH+8;
        }
    }
    internal bool ShowApprovalTrigger {get{return (expanded || approvalOpen) && !demo && approvalCount>0;}}
    internal bool ShowHeaderTools {get{return expanded && !approvalOpen;}}
    internal Rect OpenKettuRect {
        get{
            if(!expanded && !approvalOpen)return Rect.Empty;
            if(IsSingleExpanded){
                double wy=String.IsNullOrEmpty(inlineWhisperText)?0:30;
                return new Rect(CardWidth-39,wy+39,27,27);
            }
            double h=approvalOpen?ApprovalHeader:Header;
            return new Rect(CardWidth-64,(h-24)/2,52,24);
        }
    }
    internal Rect DodgeButtonRect {
        get{
            if(!ShowHeaderTools)return Rect.Empty;
            if(IsSingleExpanded){
                double wy=String.IsNullOrEmpty(inlineWhisperText)?0:30;
                return new Rect(CardWidth-69,wy+39,27,27);
            }
            return new Rect(OpenKettuRect.Left-25,(Header-24)/2,22,24);
        }
    }
    internal Rect PinButtonRect {
        get{
            if(!ShowHeaderTools)return Rect.Empty;
            if(IsSingleExpanded){
                double wy=String.IsNullOrEmpty(inlineWhisperText)?0:30;
                return new Rect(CardWidth-99,wy+39,27,27);
            }
            return new Rect(DodgeButtonRect.Left-24,(Header-24)/2,22,24);
        }
    }
    internal Rect ApprovalButtonRect {
        get{
            if(!ShowApprovalTrigger)return Rect.Empty;
            if(approvalOpen)return new Rect(OpenKettuRect.Left-92,(ApprovalHeader-26)/2,86,26);
            return new Rect(PinButtonRect.Left-80,(Header-24)/2,76,24);
        }
    }
    public bool HitApprovalButton(Point pt){return ShowApprovalTrigger && ApprovalButtonRect.Contains(pt);}
    public bool HitPinButton(Point pt){return ShowHeaderTools && PinButtonRect.Contains(pt);}
    public bool HitDodgeButton(Point pt){return ShowHeaderTools && DodgeButtonRect.Contains(pt);}
    public bool HitOpenKettu(Point pt){return (expanded || approvalOpen) && OpenKettuRect.Contains(pt);}
    internal Rect RowRect(int index){
        if(!expanded || approvalOpen || index<0 || index>=VisibleRowCount)return Rect.Empty;
        double wy=String.IsNullOrEmpty(inlineWhisperText)?0:30;
        if(IsSingleExpanded)return index==0?new Rect(6,wy+6,CardWidth-12,SingleCardHeight-12):Rect.Empty;
        double y=Header+wy+2;
        double rowH=CompactRows?RowOneLine:RowTwoLine;
        bool groups=ShowGroups;
        for(int i=0;i<=index;i++){
            if(groups && (i==0 || Group(Row(i))!=Group(Row(i-1))))y+=Section;
            if(i==index)return new Rect(8,y,CardWidth-16,rowH-2);
            y+=rowH;
        }
        return Rect.Empty;
    }
    internal Rect WaitActionRect(int index){
        var row=RowRect(index);
        if(row.IsEmpty || demo || !Row(index).NeedsAuthorization || Row(index).SummaryOnly)return Rect.Empty;
        double cy=row.Top+(IsSingleExpanded?17:14);
        return new Rect(CardWidth-112,cy-11,98,22);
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
        var label=Format("去 Kettu 处理 ↗",11.5,hot?"FFE5CC":"FFC18B",true);
        dc.DrawText(label,new Point(r.X+(r.Width-label.Width)/2,r.Y+(r.Height-label.Height)/2));
        return r.Left-9;
    }
    internal Rect MoreRowRect(){
        if(!expanded || approvalOpen || OverflowCount<=0)return Rect.Empty;
        double y=CardHeight-MoreRowHeight-6;
        return new Rect(8,y,CardWidth-16,MoreRowHeight);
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
    void BackgroundShape(DrawingContext dc,double w,double h){
        var fill=Ink("050507");
        var edge=new Pen(Ink("18FFFFFF"),0.8);
        double r=IsSingleExpanded?21:(expanded || approvalOpen)?22:IsGrown?19:16;
        if(!notch){
            dc.DrawRoundedRectangle(fill,edge,new Rect(.4,.4,w-.8,h-.8),r,r);
            // Whisper-quiet top glass highlight
            dc.DrawLine(new Pen(Ink("10FFFFFF"),1),new Point(r,1),new Point(w-r,1));
            return;
        }
        var shape=new StreamGeometry();
        using(var path=shape.Open()){
            path.BeginFigure(new Point(.4,-1),true,true);
            path.LineTo(new Point(.4,h-r),true,false);
            path.QuadraticBezierTo(new Point(.4,h-.4),new Point(r,h-.4),true,false);
            path.LineTo(new Point(w-r,h-.4),true,false);
            path.QuadraticBezierTo(new Point(w-.4,h-.4),new Point(w-.4,h-r),true,false);
            path.LineTo(new Point(w-.4,-1),true,false);
        }
        dc.DrawGeometry(fill,edge,shape);
    }
    string DotHex(Job entry){
        return entry.Ended?BandStart[(int)SignalFor(entry)]:entry.Waiting?"FA6E28":entry.status=="idle"?"686870":"5B9AFF";
    }
    static string StateHex(Job entry){
        return entry.Ended?"8E8E93":entry.Waiting?"FB8A55":entry.status=="idle"?"8E8E93":"C7C7CC";
    }
    void DrawPinButton(DrawingContext dc,Rect r){
        bool hov=hoverPoint.HasValue && r.Contains(hoverPoint.Value);
        if(explicitPinned){
            dc.DrawRoundedRectangle(Ink("245B9AFF"),new Pen(Ink("555B9AFF"),0.7),r,7,7);
        }else if(hov){
            Box(dc,r.X,r.Y,r.Width,r.Height,7,"16FFFFFF");
        }
        string col=explicitPinned?"5B9AFF":hov?"F2F2F7":IsSingleExpanded?"C6CBD8":"7A7A84";
        var pen=new Pen(Ink(col),1.25){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        double cx=r.X+r.Width/2, cy=r.Y+r.Height/2;
        if(IsSingleExpanded)dc.PushTransform(new ScaleTransform(1.25,1.25,cx,cy));
        dc.DrawLine(pen,new Point(cx-3.2,cy-4.0),new Point(cx+3.2,cy-4.0));
        dc.DrawLine(pen,new Point(cx-2.2,cy-4.0),new Point(cx-2.6,cy+0.6));
        dc.DrawLine(pen,new Point(cx+2.2,cy-4.0),new Point(cx+2.6,cy+0.6));
        dc.DrawLine(pen,new Point(cx-4.2,cy+0.6),new Point(cx+4.2,cy+0.6));
        dc.DrawLine(pen,new Point(cx,cy+0.6),new Point(cx,cy+4.8));
        if(IsSingleExpanded)dc.Pop();
    }
    void DrawDodgeButton(DrawingContext dc,Rect r){
        bool hov=hoverPoint.HasValue && r.Contains(hoverPoint.Value);
        if(hov)Box(dc,r.X,r.Y,r.Width,r.Height,7,"16FFFFFF");
        string col=hov?"F2F2F7":IsSingleExpanded?"C6CBD8":"7A7A84";
        var pen=new Pen(Ink(col),1.35){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        double cx=r.X+r.Width/2, cy=r.Y+r.Height/2;
        // Upward chevron (collapse / dodge)
        if(IsSingleExpanded)dc.PushTransform(new ScaleTransform(1.3,1.3,cx,cy));
        dc.DrawLine(pen,new Point(cx-3.8,cy+1.6),new Point(cx,cy-2.2));
        dc.DrawLine(pen,new Point(cx,cy-2.2),new Point(cx+3.8,cy+1.6));
        if(IsSingleExpanded)dc.Pop();
    }
    // Completion notifications may describe a different session or an older turn.
    // Keep the live snapshot authoritative until there are no active rows.
    internal bool LiveActivity {get{return job!=null && !job.Ended && job.status!="idle" &&
        (job.Waiting || active>0 || waiting>0);}}
    internal bool CompletionNotice {get{
        string kind=activeToast!=null?activeToast.Kind:inlineWhisperKind;
        return kind=="done" || kind=="ended";
    }}
    void DrawCompact(DrawingContext dc,double w){
        double cy=CompactHeight/2.0;
        Fox(dc,10,cy-8,16);
        bool hasApproval=!demo && approvalCount>0;
        bool idle=job.status=="idle";
        if(hasApproval){
            string label=waiting>0?Summary:"待审批";
            Text(dc,label,34,cy,12,"F2F2F7",w-74,true);
            Box(dc,w-34,cy-3,6,6,3,"FA6E28");
            Text(dc,approvalCount.ToString(),w-23,cy,11.5,"FB8A55",18,true,true);
            return;
        }
        if(activeToast!=null && !LiveActivity && CompletionNotice){
            bool success=activeToast.Kind=="done";
            Text(dc,success?"本轮完成":"本轮已结束",34,cy,12,"F2F2F7",w-64,true);
            Box(dc,w-23,cy-3,6,6,3,success?"6FBF8F":"909AAE");
            return;
        }
        if(!ended && (long)active+waiting>1){
            Text(dc,Summary,34,cy,12,"F2F2F7",w-72,true);
        }else if(idle){
            Text(dc,"Kettu · 空闲",34,cy,12,"C7C7CC",w-62,false);
        }else if(ended){
            Text(dc,Identity(job)+" · "+(removed>1?"已结束 +"+(removed-1):"本轮已结束"),34,cy,12,"F2F2F7",w-64,true);
        }else{
            string head=Identity(job)+" · "+job.State;
            var planFt=options.ShowPlan && job.HasPlan && !job.Waiting
                ?Format(job.plan.done+"/"+job.plan.total,11,"8E8E93",false,true):null;
            double reserve=planFt!=null?planFt.Width+44:38;
            Text(dc,head,34,cy,12,"F2F2F7",Math.Max(60,w-34-reserve),true);
            if(planFt!=null)dc.DrawText(planFt,new Point(w-34-planFt.Width-6,cy-planFt.Height/2));
        }
        if(job.Waiting){
            Box(dc,w-32,cy-3,6,6,3,"FA6E28");
            Text(dc,Math.Max(1,waiting).ToString(),w-21,cy,11.5,"FB8A55",16,true,true);
        }else if(ended){
            dc.DrawEllipse(null,new Pen(Ink(DotHex(job)),1.4),new Point(w-18,cy),6,6);
            Box(dc,w-20,cy-2,4,4,2,DotHex(job));
        }else if(idle){
            Box(dc,w-20,cy-3,6,6,3,"686870");
        }else{
            for(int i=0;i<4;i++){
                double bh=3.6+7.4*(1+Math.Sin(tick*5.5+i*1.35))/2;
                Box(dc,w-29+i*4.4,cy-bh/2,2,bh,1,"5B9AFF");
            }
        }
    }
    void DrawGrown(DrawingContext dc,double w){
        var n=activeToast;
        string dot=n.Kind=="error"?"EA8A7D":n.Kind=="limit"?"D9B463":n.Kind=="done"?"6FBF8F":"A0A7B6";
        string tag=n.Kind=="error"?"执行出错":n.Kind=="limit"?"额度预警":n.Kind=="done"?"本轮完成":"本轮结束";
        Fox(dc,12,10,16);
        Box(dc,36,15.5,6,6,3,dot);
        Text(dc,tag,47,18.5,12,dot,130,true);
        string timer=n.Paused?"已暂停":(n.RemainingMs/1000.0).ToString("0.0",CultureInfo.InvariantCulture)+"s";
        var tFt=Format(timer,11,"8E8E93",false,true);
        double rightX=w-14-tFt.Width;
        dc.DrawText(tFt,new Point(rightX,18.5-tFt.Height/2));
        if(toastQueued>0){
            string q="+"+toastQueued;
            var qFt=Format(q,10.5,"C7C7CC",false,true);
            double qW=qFt.Width+10;
            Box(dc,rightX-qW-6,10.5,qW,16,8,"14FFFFFF");
            dc.DrawText(qFt,new Point(rightX-qW-1,18.5-qFt.Height/2));
        }
        Text(dc,String.IsNullOrEmpty(n.Title)?tag:n.Title,36,39,12.5,"F2F2F7",w-50,true);
        if(!String.IsNullOrEmpty(n.Body))Text(dc,n.Body,36,56,11.5,"8E8E93",w-50,false);
        double trackW=w-48;
        Box(dc,36,70,trackW,2,1,"12FFFFFF");
        double ratio=n.DurationMs>0?Math.Max(0,Math.Min(1,n.RemainingMs/n.DurationMs)):0;
        if(ratio>0)Box(dc,36,70,trackW*ratio,2,1,dot);
    }
    void DrawSingleSession(DrawingContext dc,double w){
        double wy=0;
        if(!String.IsNullOrEmpty(inlineWhisperText)){
            var wr=new Rect(10,6,w-20,24);
            dc.DrawRoundedRectangle(Ink("0AFFFFFF"),new Pen(Ink("10FFFFFF"),0.6),wr,8,8);
            string wd=inlineWhisperKind=="error"?"EA8A7D":inlineWhisperKind=="limit"?"D9B463":inlineWhisperKind=="done"?"6FBF8F":"A0A7B6";
            Box(dc,wr.X+9,wr.Y+9.2,5.5,5.5,2.8,wd);
            Text(dc,inlineWhisperText,wr.X+20,wr.Y+12,11,"C7C7CC",wr.Width-28,false);
            wy=30;
        }
        var entry=job;
        double topY=wy+23,botY=wy+53;
        if(selectedIndex==0)Box(dc,6,wy+22,3,32,1.5,"76A9FF");
        Fox(dc,16,topY-9.5,19);
        var stateFt=Format(entry.State,13,entry.Waiting?"FFAC75":"E3E7F2",false);
        double stateX=DrawWaitAction(dc,0,w-16)-stateFt.Width;
        DrawRowHeading(dc,entry,42,topY,stateX-65,true);
        Box(dc,stateX-13,topY-3.5,7,7,3.5,DotHex(entry));
        dc.DrawText(stateFt,new Point(stateX,topY-stateFt.Height/2));

        var facts=new List<string>();
        if(options.ShowDuration)facts.Add(entry.ShortDuration(now));
        if(options.ShowPlan && entry.HasPlan)facts.Add(entry.plan.done+"/"+entry.plan.total);
        facts.Add(Subtitle(entry));
        double right=ShowSingleTools?PinButtonRect.Left-6:w-16;
        Text(dc,String.Join("  ·  ",facts.Where(f=>!String.IsNullOrEmpty(f))),16,botY,12.5,"C2C8D6",right-16,false);
        if(!ShowSingleTools)return;
        DrawPinButton(dc,PinButtonRect);
        DrawDodgeButton(dc,DodgeButtonRect);
        var open=OpenKettuRect;
        bool hot=hoverPoint.HasValue && open.Contains(hoverPoint.Value);
        if(hot)Box(dc,open.X,open.Y,open.Width,open.Height,8,"16FFFFFF");
        var pen=new Pen(Ink(hot?"FFFFFF":"C6CBD8"),1.5);
        var arrow=new Point(open.X+18.5,open.Y+8.5);
        dc.DrawLine(pen,new Point(arrow.X-10,arrow.Y+10),arrow);
        dc.DrawLine(pen,new Point(arrow.X-9,arrow.Y),arrow);
        dc.DrawLine(pen,new Point(arrow.X,arrow.Y+9),arrow);
    }
    void DrawHeader(DrawingContext dc,double w){
        double h=approvalOpen?ApprovalHeader:Header;
        double cy=h/2.0;
        Fox(dc,14,cy-8,16);
        string heading=demo?"模拟演示":TotalRows==0?"Kettu Pulse":Summary;
        var hFt=Format(heading,12.5,"F2F2F7",true);
        double rightBound=ShowApprovalTrigger?ApprovalButtonRect.Left:(ShowHeaderTools?PinButtonRect.Left:OpenKettuRect.Left);
        double maxHead=rightBound-44;
        bool showUnread=!demo && unread>0 && TotalRows>0 && maxHead>100;
        if(showUnread)maxHead-=52;
        Text(dc,heading,36,cy,12.5,"F2F2F7",Math.Max(52,maxHead),true);
        if(showUnread){
            double ux=36+Math.Min(hFt.Width,Math.Max(52,maxHead))+6;
            Text(dc,"· "+unread+" 未读",ux,cy,11.5,"5B9AFF",52,false,true);
        }
        // Only show orange approval badge when real approvals exist
        if(ShowApprovalTrigger){
            var btn=ApprovalButtonRect;
            bool hoverApp=hoverPoint.HasValue && btn.Contains(hoverPoint.Value);
            string bgHex=hoverApp?"38FA6E28":"24FA6E28";
            string rimHex=hoverApp?"70FB8A55":"48FB8A55";
            dc.DrawRoundedRectangle(Ink(bgHex),new Pen(Ink(rimHex),0.8),btn,12,12);
            Box(dc,btn.X+8,btn.Y+btn.Height/2-2.6,5.2,5.2,2.6,"FA6E28");
            string btnText=approvalOpen?"收起审批":"审批 "+approvalCount;
            Text(dc,btnText,btn.X+17,btn.Y+btn.Height/2,11.5,"FB8A55",btn.Width-30,true);
            Text(dc,approvalOpen?"▴":"▾",btn.Right-13,btn.Y+btn.Height/2,9.5,"FB8A55",11,false);
        }
        if(ShowHeaderTools){
            DrawPinButton(dc,PinButtonRect);
            DrawDodgeButton(dc,DodgeButtonRect);
        }

        // Quiet borderless "Kettu ↗" link (illuminates only on hover)
        var openR=OpenKettuRect;
        bool hoverOpen=hoverPoint.HasValue && openR.Contains(hoverPoint.Value);
        if(hoverOpen)Box(dc,openR.X,openR.Y,openR.Width,openR.Height,7,"16FFFFFF");
        Text(dc,"Kettu ↗",openR.X+5,openR.Y+openR.Height/2,11.5,hoverOpen?"F2F2F7":"8E8E93",44,false);
    }
    void DrawRowHeading(DrawingContext dc,Job entry,double x,double y,double maxWidth,bool single=false){
        string full=Heading(entry);
        if(full.StartsWith("#") && full.Contains("  ")){
            int sep=full.IndexOf("  ",StringComparison.Ordinal);
            string num=full.Substring(0,sep);
            string rest=full.Substring(sep+2);
            var nFt=Format(num,single?13:12,single?"A8ADBC":"686870",false,true);
            if(nFt.Width+20<maxWidth){
                dc.DrawText(nFt,new Point(x,y-nFt.Height/2));
                Text(dc,rest,x+nFt.Width+5,y,single?15:12.5,single?"FAFBFF":"F2F2F7",maxWidth-nFt.Width-5,true);
                return;
            }
        }
        Text(dc,full,x,y,single?15:12.5,single?"FAFBFF":"F2F2F7",maxWidth,true);
    }
    void DrawRow(DrawingContext dc,Job entry,int index,double y){
        bool oneLine=CompactRows;
        double h=oneLine?RowOneLine-2:RowTwoLine-2;
        var rect=new Rect(8,y,CardWidth-16,h);
        bool isFocus=index==0 && entry.Waiting;
        bool isSelected=index==selectedIndex;
        bool isHovered=hoverPoint.HasValue && rect.Contains(hoverPoint.Value);
        if(isSelected){
            dc.DrawRoundedRectangle(Ink("1B1C22"),new Pen(Ink("4D5B9AFF"),0.8),rect,10,10);
        }else if(isHovered){
            dc.DrawRoundedRectangle(Ink("17171B"),new Pen(Ink("14FFFFFF"),0.6),rect,10,10);
        }else if(isFocus){
            dc.DrawRoundedRectangle(Ink("121215"),new Pen(Ink("0EFFFFFF"),0.6),rect,10,10);
        }
        string stateText=entry.State;
        var stateFt=Format(stateText,11.5,StateHex(entry),false);
        double rightEdge=CardWidth-14;
        double stateX=DrawWaitAction(dc,index,rightEdge)-stateFt.Width;
        double dotX=stateX-9;

        if(oneLine){
            double cy=y+h/2;
            string fact=options.ShowPlan && entry.HasPlan?entry.plan.done+"/"+entry.plan.total:
                options.ShowDuration?entry.ShortDuration(now):null;
            double titleMax=dotX-22;
            if(!String.IsNullOrEmpty(fact)){
                var fFt=Format(fact,11,"8E8E93",false,true);
                dc.DrawText(fFt,new Point(dotX-fFt.Width-9,cy-fFt.Height/2));
                titleMax=dotX-fFt.Width-26;
            }
            DrawRowHeading(dc,entry,14,cy,Math.Max(70,titleMax));
            Box(dc,dotX,cy-2.5,5,5,2.5,DotHex(entry));
            dc.DrawText(stateFt,new Point(stateX,cy-stateFt.Height/2));
            return;
        }
        // Two-line row (2-4 sessions)
        double topY=y+14;
        DrawRowHeading(dc,entry,14,topY,Math.Max(80,dotX-22));
        Box(dc,dotX,topY-2.5,5,5,2.5,DotHex(entry));
        dc.DrawText(stateFt,new Point(stateX,topY-stateFt.Height/2));

        double botY=y+33;
        double x=14;
        bool hasPrev=false;
        if(options.ShowPlan && entry.HasPlan){
            var pFt=Format(entry.plan.done+"/"+entry.plan.total,11,"C7C7CC",false,true);
            dc.DrawText(pFt,new Point(x,botY-pFt.Height/2));
            x+=pFt.Width+7;
            hasPrev=true;
        }
        string dur=options.ShowDuration?entry.Duration(now):null;
        if(!String.IsNullOrEmpty(dur) && x<rightEdge-40){
            if(hasPrev){Text(dc,"·",x,botY,11,"686870",8,false);x+=8;}
            var dFt=Format(dur,11,"8E8E93",false);
            dc.DrawText(dFt,new Point(x,botY-dFt.Height/2));
            x+=dFt.Width+7;
            hasPrev=true;
        }
        string info=Subtitle(entry);
        if(!String.IsNullOrEmpty(info) && x<rightEdge-20){
            if(hasPrev){Text(dc,"·",x,botY,11,"686870",8,false);x+=8;}
            Text(dc,info,x,botY,11,"8E8E93",rightEdge-x,false);
        }
    }
    void DrawSessions(DrawingContext dc,double w,double h){
        double y=Header+2;
        if(!String.IsNullOrEmpty(inlineWhisperText)){
            var wr=new Rect(14,y,w-28,24);
            dc.DrawRoundedRectangle(Ink("0AFFFFFF"),new Pen(Ink("10FFFFFF"),0.6),wr,8,8);
            string wd=inlineWhisperKind=="error"?"EA8A7D":inlineWhisperKind=="limit"?"D9B463":inlineWhisperKind=="done"?"6FBF8F":"A0A7B6";
            Box(dc,wr.X+9,wr.Y+9.2,5.5,5.5,2.8,wd);
            Text(dc,inlineWhisperText,wr.X+20,wr.Y+12,11,"C7C7CC",wr.Width-28,false);
            y+=30;
        }
        if(TotalRows==0){
            Text(dc,"暂无活动会话",14,y+15,12.5,"C7C7CC",w-28,true);
            Text(dc,"Kettu 在线空闲",14,y+33,11.5,"686870",w-28,false);
            return;
        }
        double rowH=CompactRows?RowOneLine:RowTwoLine;
        bool groups=ShowGroups;
        for(int i=0;i<VisibleRowCount;i++){
            var entry=Row(i);
            if(groups && (i==0 || Group(entry)!=Group(Row(i-1)))){
                int grpCount=entry.Ended?removed:entry.Waiting?waiting:active;
                Text(dc,Group(entry)+" "+grpCount,14,y+10,11,"686870",150,false);
                y+=Section;
            }
            DrawRow(dc,entry,i,y);
            y+=rowH;
        }
        if(OverflowCount>0){
            var mr=MoreRowRect();
            bool hm=hoverPoint.HasValue && mr.Contains(hoverPoint.Value);
            if(hm)Box(dc,mr.X,mr.Y,mr.Width,mr.Height,8,"17171B");
            Text(dc,"还有 "+OverflowCount+" 个活动会话",14,mr.Y+mr.Height/2,11.5,hm?"F2F2F7":"8E8E93",210,false);
            Text(dc,"打开 Kettu ↗",w-80,mr.Y+mr.Height/2,11.5,hm?"F2F2F7":"8E8E93",68,false);
        }
    }
    protected override void OnRender(DrawingContext dc){
        double w=ActualWidth,h=ActualHeight;
        if(w<100 || (job==null && !IsGrown && !approvalOpen))return;
        if(MinimalBar){DrawBand(dc,w,h);return;}
        BackgroundShape(dc,w,h);
        DrawBand(dc,w,h);
        if(!expanded && !approvalOpen){
            if(IsGrown)DrawGrown(dc,w);
            else DrawCompact(dc,w);
            return;
        }
        if(IsSingleExpanded){
            DrawSingleSession(dc,w);
            return;
        }
        DrawHeader(dc,w);
        if(approvalOpen){
            dc.DrawLine(new Pen(Ink("10FFFFFF"),0.6),new Point(0,ApprovalHeader),new Point(w,ApprovalHeader));
            return;
        }
        DrawSessions(dc,w,h);
    }
}
