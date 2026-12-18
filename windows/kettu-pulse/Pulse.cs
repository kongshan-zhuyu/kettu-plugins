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
    internal double endUntil, endExpandedUntil;
    internal bool Ended {get{return endUntil>0;}}
    internal Job EndNotice(double t,int seconds){
        var copy=(Job)MemberwiseClone();
        copy.endUntil=t+seconds;
        copy.endExpandedUntil=copy.endUntil-Math.Min(2,seconds/3.0);
        return copy;
    }
    public string sessionId {get;set;} public string agentId {get;set;} public string hostId {get;set;}
    public string status {get;set;} public string model {get;set;} public string waitingKind {get;set;}
    public string phase {get;set;} public Plan plan {get;set;}
    public long? startedAt {get;set;} public bool waitingForUser {get;set;}
    public bool Waiting {get{return !Ended && (waitingForUser || status=="waiting" || status=="sign_in");}}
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
            if(Waiting) switch(waitingKind ?? status) {
                case "sign_in":return "需要登录";
                case "summary":return "待处理";
                case "setup":return "需要设置";
                case "question":case "elicitation":return "等待回答";
                case "plan":return "确认计划";
                case "decision":case "step":return "等待选择";
                case "permission":case "file_access":case "app":case "origin":return "等待授权";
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
    internal double DurationMs, RemainingMs;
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

class Capsule : FrameworkElement {
    internal PulseBridge bridge;
    internal PulseBridge.Row LiveRow(Job entry){
        return demo || bridge==null?null:bridge.Find(entry);
    }
    internal readonly SessionTitles titles=new SessionTitles();
    public Job job,recent;
    public Job[] others=new Job[0];
    public Options options=new Options();
    public bool expanded, demo, notch, approvalOpen, bridgeLive, clickPinned;
    public bool ended {get{return job!=null && job.Ended;}}
    public int active, waiting, unread, removed, page, approvalCount, selectedIndex=-1, toastQueued;
    public string bridgeStatus, inlineWhisperKind, inlineWhisperText;
    public double approvalDrawerHeight=260;
    public ToastNotice activeToast;
    public Point? hoverPoint;
    public double tick;
    public long now;

    internal const int Header=44, Section=22, RowTwoLine=52, RowOneLine=32, MoreRowHeight=32, GrownHeight=84, MaxRows=6;
    public bool IsGrown {get{return !expanded && !approvalOpen && activeToast!=null;}}
    public int TotalRows {get{return job==null || job.status=="idle"?0:1+others.Length;}}
    public int VisibleRowCount {get{return Math.Min(MaxRows,TotalRows);}}
    public int OverflowCount {get{return Math.Max(0,TotalRows-MaxRows);}}
    public bool CompactRows {get{return TotalRows>=5;}}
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
    public double CardWidth {get{return expanded || approvalOpen?424:IsGrown?384:256;}}
    public double CardHeight {
        get{
            if(!expanded && !approvalOpen)return IsGrown?GrownHeight:34;
            if(approvalOpen)return Header+Math.Max(70,approvalDrawerHeight);
            if(TotalRows==0)return Header+56;
            int sections=0;
            if(ShowGroups){
                sections=1;
                for(int i=1;i<VisibleRowCount;i++)
                    if(Group(Row(i))!=Group(Row(i-1)))sections++;
            }
            double whisperH=String.IsNullOrEmpty(inlineWhisperText)?0:32;
            double rowH=CompactRows?RowOneLine:RowTwoLine;
            double moreH=OverflowCount>0?MoreRowHeight+4:0;
            return Header+whisperH+sections*Section+VisibleRowCount*rowH+moreH+10;
        }
    }
    internal bool ShowApprovalTrigger {get{return (expanded || approvalOpen) && !demo && approvalCount>0;}}
    internal Rect ApprovalButtonRect {
        get{
            if(!ShowApprovalTrigger)return Rect.Empty;
            return new Rect(CardWidth-172,9,90,26);
        }
    }
    internal Rect OpenKettuRect {get{return new Rect(CardWidth-74,9,58,26);}}
    public bool HitApprovalButton(Point pt){return ShowApprovalTrigger && ApprovalButtonRect.Contains(pt);}
    public bool HitOpenKettu(Point pt){return (expanded || approvalOpen) && OpenKettuRect.Contains(pt);}
    internal Rect RowRect(int index){
        if(!expanded || approvalOpen || index<0 || index>=VisibleRowCount)return Rect.Empty;
        double y=Header+(String.IsNullOrEmpty(inlineWhisperText)?0:32)+2;
        double rowH=CompactRows?RowOneLine:RowTwoLine;
        bool groups=ShowGroups;
        for(int i=0;i<=index;i++){
            if(groups && (i==0 || Group(Row(i))!=Group(Row(i-1))))y+=Section;
            if(i==index)return new Rect(8,y,CardWidth-16,rowH-2);
            y+=rowH;
        }
        return Rect.Empty;
    }
    internal Rect MoreRowRect(){
        if(!expanded || approvalOpen || OverflowCount<=0)return Rect.Empty;
        double y=CardHeight-MoreRowHeight-8;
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
        double r=expanded || approvalOpen?25:IsGrown?21:17;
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
    static string DotHex(Job entry){
        return entry.Ended?"6FBF8F":entry.Waiting?"FA6E28":entry.status=="idle"?"686870":"5B9AFF";
    }
    static string StateHex(Job entry){
        return entry.Ended?"8E8E93":entry.Waiting?"FB8A55":entry.status=="idle"?"8E8E93":"C7C7CC";
    }
    void DrawCompact(DrawingContext dc,double w){
        Fox(dc,12,8.5,17);
        bool hasApproval=!demo && approvalCount>0;
        bool idle=job.status=="idle";
        if(hasApproval){
            string label=waiting>0?Summary:"待审批";
            Text(dc,label,38,17,12.5,"F2F2F7",w-80,true);
            Box(dc,w-36,14,6,6,3,"FA6E28");
            Text(dc,approvalCount.ToString(),w-25,17,12,"FB8A55",18,true,true);
            return;
        }
        if(!ended && (long)active+waiting>1){
            Text(dc,Summary,38,17,12.5,"F2F2F7",w-78,true);
        }else if(idle){
            Text(dc,"Kettu · 空闲",38,17,12.5,"C7C7CC",w-68,false);
        }else if(ended){
            Text(dc,Identity(job)+" · "+(removed>1?"已结束 +"+(removed-1):"本轮已结束"),38,17,12.5,"F2F2F7",w-70,true);
        }else{
            string head=Identity(job)+" · "+job.State;
            var planFt=options.ShowPlan && job.HasPlan && !job.Waiting
                ?Format(job.plan.done+"/"+job.plan.total,11.5,"8E8E93",false,true):null;
            double reserve=planFt!=null?planFt.Width+48:42;
            Text(dc,head,38,17,12.5,"F2F2F7",w-38-reserve,true);
            if(planFt!=null)dc.DrawText(planFt,new Point(w-38-planFt.Width-6,17-planFt.Height/2));
        }
        if(job.Waiting){
            Box(dc,w-34,14,6,6,3,"FA6E28");
            Text(dc,Math.Max(1,waiting).ToString(),w-23,17,12,"FB8A55",16,true,true);
        }else if(ended){
            dc.DrawEllipse(null,new Pen(Ink("6FBF8F"),1.5),new Point(w-20,17),6.5,6.5);
            Box(dc,w-22.2,14.8,4.4,4.4,2.2,"6FBF8F");
        }else if(idle){
            Box(dc,w-22,14,6,6,3,"686870");
        }else{
            for(int i=0;i<4;i++){
                double bh=4+8*(1+Math.Sin(tick*5.5+i*1.35))/2;
                Box(dc,w-32+i*4.6,17-bh/2,2.1,bh,1.1,"5B9AFF");
            }
        }
    }
    void DrawGrown(DrawingContext dc,double w){
        var n=activeToast;
        string dot=n.Kind=="error"?"EA8A7D":n.Kind=="limit"?"D9B463":"6FBF8F";
        string tag=n.Kind=="error"?"执行出错":n.Kind=="limit"?"额度预警":"本轮完成";
        Fox(dc,14,11,17);
        Box(dc,39,16.5,6,6,3,dot);
        Text(dc,tag,50,19.5,12,dot,140,true);
        string timer=n.Paused?"已暂停":(n.RemainingMs/1000.0).ToString("0.0",CultureInfo.InvariantCulture)+"s";
        var tFt=Format(timer,11.5,"8E8E93",false,true);
        double rightX=w-15-tFt.Width;
        dc.DrawText(tFt,new Point(rightX,19.5-tFt.Height/2));
        if(toastQueued>0){
            string q="+"+toastQueued;
            var qFt=Format(q,11,"C7C7CC",false,true);
            double qW=qFt.Width+10;
            Box(dc,rightX-qW-7,11.5,qW,16,8,"14FFFFFF");
            dc.DrawText(qFt,new Point(rightX-qW-2,19.5-qFt.Height/2));
        }
        Text(dc,String.IsNullOrEmpty(n.Title)?tag:n.Title,39,41,13,"F2F2F7",w-56,true);
        if(!String.IsNullOrEmpty(n.Body))Text(dc,n.Body,39,59,12,"8E8E93",w-56,false);
        double trackW=w-54;
        Box(dc,39,74,trackW,2,1,"12FFFFFF");
        double ratio=n.DurationMs>0?Math.Max(0,Math.Min(1,n.RemainingMs/n.DurationMs)):0;
        if(ratio>0)Box(dc,39,74,trackW*ratio,2,1,dot);
    }
    void DrawHeader(DrawingContext dc,double w){
        Fox(dc,16,13.5,17);
        bool singleRunning=!demo && !ended && waiting==0 && active==1;
        string heading=demo?"模拟演示":(TotalRows==0 || singleRunning)?"Kettu Pulse":Summary;
        var hFt=Format(heading,13,"F2F2F7",true);
        double rightBound=ShowApprovalTrigger?ApprovalButtonRect.Left:OpenKettuRect.Left;
        double maxHead=rightBound-50;
        bool showUnread=!demo && unread>0 && TotalRows>0;
        if(showUnread)maxHead-=56;
        Text(dc,heading,42,22,13,"F2F2F7",Math.Max(60,maxHead),true);
        if(showUnread){
            double ux=42+Math.Min(hFt.Width,Math.Max(60,maxHead))+7;
            Text(dc,"· "+unread+" 未读",ux,22,12,"5B9AFF",58,false,true);
        }
        // Only show orange approval badge when real approvals exist; when opened manually with 0 items, show quiet "返回".
        if(ShowApprovalTrigger){
            var btn=ApprovalButtonRect;
            bool hoverApp=hoverPoint.HasValue && btn.Contains(hoverPoint.Value);
            if(approvalCount>0){
                string bgHex=hoverApp?"38FA6E28":"24FA6E28";
                string rimHex=hoverApp?"70FB8A55":"48FB8A55";
                dc.DrawRoundedRectangle(Ink(bgHex),new Pen(Ink(rimHex),0.8),btn,13,13);
                Box(dc,btn.X+10,btn.Y+10.2,5.5,5.5,2.8,"FA6E28");
                string btnText=approvalOpen?"收起审批":"审批 "+approvalCount;
                Text(dc,btnText,btn.X+20,btn.Y+13,11.5,"FB8A55",54,true);
                Text(dc,approvalOpen?"▴":"▾",btn.Right-15,btn.Y+13,10,"FB8A55",12,false);
            }else{
                if(hoverApp)Box(dc,btn.X,btn.Y,btn.Width,btn.Height,8,"16FFFFFF");
                Text(dc,"返回",btn.X+10,btn.Y+13,12,hoverApp?"F2F2F7":"8E8E93",28,false);
            }
        }

        // Quiet borderless "Kettu ↗" link (illuminates only on hover)
        var openR=OpenKettuRect;
        bool hoverOpen=hoverPoint.HasValue && openR.Contains(hoverPoint.Value);
        if(hoverOpen)Box(dc,openR.X,openR.Y,openR.Width,openR.Height,8,"16FFFFFF");
        Text(dc,"Kettu ↗",openR.X+7,openR.Y+13,12,hoverOpen?"F2F2F7":"8E8E93",48,false);
    }
    void DrawRowHeading(DrawingContext dc,Job entry,double x,double y,double maxWidth){
        string full=Heading(entry);
        if(full.StartsWith("#") && full.Contains("  ")){
            int sep=full.IndexOf("  ",StringComparison.Ordinal);
            string num=full.Substring(0,sep);
            string rest=full.Substring(sep+2);
            var nFt=Format(num,12.5,"686870",false,true);
            if(nFt.Width+24<maxWidth){
                dc.DrawText(nFt,new Point(x,y-nFt.Height/2));
                Text(dc,rest,x+nFt.Width+6,y,13,"F2F2F7",maxWidth-nFt.Width-6,true);
                return;
            }
        }
        Text(dc,full,x,y,13,"F2F2F7",maxWidth,true);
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
        var stateFt=Format(stateText,12,StateHex(entry),false);
        double rightEdge=CardWidth-16;
        double stateX=rightEdge-stateFt.Width;
        double dotX=stateX-10;

        if(oneLine){
            double cy=y+h/2;
            string fact=options.ShowPlan && entry.HasPlan?entry.plan.done+"/"+entry.plan.total:
                options.ShowDuration?entry.ShortDuration(now):null;
            double titleMax=dotX-24;
            if(!String.IsNullOrEmpty(fact)){
                var fFt=Format(fact,11.5,"8E8E93",false,true);
                dc.DrawText(fFt,new Point(dotX-fFt.Width-10,cy-fFt.Height/2));
                titleMax=dotX-fFt.Width-28;
            }
            DrawRowHeading(dc,entry,16,cy,Math.Max(80,titleMax));
            Box(dc,dotX,cy-2.5,5,5,2.5,DotHex(entry));
            dc.DrawText(stateFt,new Point(stateX,cy-stateFt.Height/2));
            return;
        }
        // Two-line row (1-4 sessions)
        double topY=y+15;
        DrawRowHeading(dc,entry,16,topY,Math.Max(100,dotX-24));
        Box(dc,dotX,topY-2.5,5,5,2.5,DotHex(entry));
        dc.DrawText(stateFt,new Point(stateX,topY-stateFt.Height/2));

        double botY=y+36;
        double x=16;
        bool hasPrev=false;
        if(options.ShowPlan && entry.HasPlan){
            Box(dc,x,botY-1.8,30,3.6,1.8,"1EFFFFFF");
            double fillW=Math.Max(3,30.0*entry.plan.done/entry.plan.total);
            Box(dc,x,botY-1.8,fillW,3.6,1.8,entry.Waiting?"FB8A55":"6FBF8F");
            x+=36;
            var pFt=Format(entry.plan.done+"/"+entry.plan.total,11.5,"C7C7CC",false,true);
            dc.DrawText(pFt,new Point(x,botY-pFt.Height/2));
            x+=pFt.Width+8;
            hasPrev=true;
        }
        string dur=options.ShowDuration?entry.Duration(now):null;
        if(!String.IsNullOrEmpty(dur)){
            if(hasPrev){Text(dc,"·",x,botY,11.5,"686870",10,false);x+=9;}
            var dFt=Format(dur,11.5,"8E8E93",false);
            dc.DrawText(dFt,new Point(x,botY-dFt.Height/2));
            x+=dFt.Width+8;
            hasPrev=true;
        }
        string info=Subtitle(entry);
        if(!String.IsNullOrEmpty(info) && x<rightEdge-24){
            if(hasPrev){Text(dc,"·",x,botY,11.5,"686870",10,false);x+=9;}
            Text(dc,info,x,botY,11.5,"8E8E93",rightEdge-x,false);
        }
    }
    void DrawSessions(DrawingContext dc,double w,double h){
        double y=Header+2;
        if(!String.IsNullOrEmpty(inlineWhisperText)){
            var wr=new Rect(16,y,w-32,26);
            dc.DrawRoundedRectangle(Ink("0AFFFFFF"),new Pen(Ink("10FFFFFF"),0.6),wr,9,9);
            string wd=inlineWhisperKind=="error"?"EA8A7D":inlineWhisperKind=="limit"?"D9B463":"6FBF8F";
            Box(dc,wr.X+10,wr.Y+10,5.5,5.5,2.8,wd);
            Text(dc,inlineWhisperText,wr.X+22,wr.Y+13,11.5,"C7C7CC",wr.Width-32,false);
            y+=32;
        }
        if(TotalRows==0){
            Text(dc,"暂无活动会话",16,y+18,13,"C7C7CC",w-32,true);
            Text(dc,"Kettu 在线空闲",16,y+38,12,"686870",w-32,false);
            return;
        }
        double rowH=CompactRows?RowOneLine:RowTwoLine;
        bool groups=ShowGroups;
        for(int i=0;i<VisibleRowCount;i++){
            var entry=Row(i);
            if(groups && (i==0 || Group(entry)!=Group(Row(i-1)))){
                int grpCount=entry.Ended?removed:entry.Waiting?waiting:active;
                Text(dc,Group(entry)+" "+grpCount,16,y+11,11.5,"686870",160,false);
                y+=Section;
            }
            DrawRow(dc,entry,i,y);
            y+=rowH;
        }
        if(OverflowCount>0){
            var mr=MoreRowRect();
            bool hm=hoverPoint.HasValue && mr.Contains(hoverPoint.Value);
            if(hm)Box(dc,mr.X,mr.Y,mr.Width,mr.Height,9,"17171B");
            Text(dc,"还有 "+OverflowCount+" 个活动会话",16,mr.Y+mr.Height/2,12,hm?"F2F2F7":"8E8E93",240,false);
            Text(dc,"打开 Kettu ↗",w-88,mr.Y+mr.Height/2,12,hm?"F2F2F7":"8E8E93",74,false);
        }
    }
    protected override void OnRender(DrawingContext dc){
        double w=ActualWidth,h=ActualHeight;
        if(w<100 || (job==null && !IsGrown && !approvalOpen))return;
        BackgroundShape(dc,w,h);
        if(!expanded && !approvalOpen){
            if(IsGrown)DrawGrown(dc,w);
            else DrawCompact(dc,w);
            return;
        }
        DrawHeader(dc,w);
        if(approvalOpen){
            dc.DrawLine(new Pen(Ink("10FFFFFF"),0.6),new Point(0,Header),new Point(w,Header));
            return;
        }
        DrawSessions(dc,w,h);
    }
}
