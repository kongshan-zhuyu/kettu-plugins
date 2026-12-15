using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Options = PluginControl.Options;

[assembly: System.Reflection.AssemblyVersion("1.1.1.1")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

public class Plan { public int done {get;set;} public int total {get;set;} }
public class Counts {
    public int waiting {get;set;} public int running {get;set;} public int unread {get;set;}
    // Missing counters must not deserialize as a legitimate all-zero frame.
    public Counts(){waiting=running=unread=-1;}
    internal bool Complete {get{return waiting>=0 && running>=0 && unread>=0;}}
}
public class Host : Counts { public string id {get;set;} public bool? online {get;set;} }
public class Job {
    // Assigned locally, never trusted from the snapshot.
    internal int Number;
    public string sessionId {get;set;} public string agentId {get;set;} public string hostId {get;set;}
    public string status {get;set;} public string model {get;set;} public string waitingKind {get;set;}
    public string phase {get;set;} public Plan plan {get;set;}
    public long? startedAt {get;set;} public bool waitingForUser {get;set;}
    public bool Waiting {get{return waitingForUser || status=="waiting" || status=="sign_in";}}
    public bool SummaryOnly {get{return hostId=="";}}
    public string Key {get{return hostId.Length+":"+hostId+sessionId;}}
    public string Agent {
        get {
            switch(agentId){
                case "codex":return "Codex";
                case "claude":return "Claude";
                case "gemini":return "Gemini";
                default:return "Kettu";
            }
        }
    }
    public bool HasPlan {get{return plan!=null && plan.total>0 && plan.done>=0 && plan.done<=plan.total;}}
    // Capture a known model family and bounded version, never an arbitrary deployment suffix.
    static readonly System.Text.RegularExpressions.Regex PublicModel=new System.Text.RegularExpressions.Regex(
        @"\A(?<base>gpt-(?:4o|[456](?:\.[0-9])?)(?:-astra)?|o[134]|" +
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
    internal string Details(Options options,long now) {
        if(SummaryOnly)return "请在 Kettu 查看待处理请求";
        var fields=new List<string>();
        if(options.ShowSource)fields.Add(hostId=="local"?"本机":"远程");
        // Never render project names, host labels, raw activity, or arbitrary model aliases.
        string label=options.ShowModel?ModelLabel():null;
        if(label!=null)fields.Add(label);
        if(options.ShowDuration && startedAt.HasValue && startedAt.Value>0 && startedAt.Value<=now){
            long seconds=(now-startedAt.Value)/1000;
            fields.Add("约 "+(seconds>=3600 ? seconds/3600+" 小时 "+seconds/60%60+" 分" :
                       seconds>=60 ? seconds/60+" 分 "+seconds%60+" 秒" : seconds+" 秒"));
        }
        bool compact=label!=null && label.Length>16;
        return String.Join(compact?" · ":"   ·   ",fields);
    }
    public string State {
        get {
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

class Capsule : FrameworkElement {
    internal readonly SessionTitles titles=new SessionTitles();
    public Job job;
    public Job[] others=new Job[0];
    public Options options=new Options();
    public bool expanded, ended, demo, notch;
    public int active, waiting, unread, removed, page;
    public double tick;
    public long now;
    const int PerPage=4;
    public int Pages {get{return (others.Length+PerPage-1)/PerPage;}}
    internal string Heading(Job entry){
        string title=titles.Get(entry);
        if(entry.Number==0 || (others.Length==0 && active+waiting<=1))return title??entry.Agent;
        // A short number stays visible even when two long titles have the same prefix.
        return title==null ? entry.Agent+"  #"+entry.Number : "#"+entry.Number+"  "+title;
    }
    internal string Subtitle(Job entry){
        var details=entry.Details(options,now);
        if(titles.Get(entry)==null)return details;
        return details.Length==0 ? entry.Agent : entry.Agent+"  ·  "+details;
    }
    public double CardWidth {get{return expanded?352:238;}}
    public double CardHeight {get{return !expanded?38:116+(others.Length==0?0:30+44*Math.Min(others.Length,PerPage));}}
    public int PageDirection(Point point){
        if(!expanded || Pages<2 || point.Y<115 || point.Y>144 || point.X<266)return 0;
        return point.X<306?-1:1;
    }
    static readonly Typeface Regular=new Typeface("Microsoft YaHei UI");
    static readonly Typeface Bold=new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
    static readonly Dictionary<string,SolidColorBrush> palette=new Dictionary<string,SolidColorBrush>();
    static SolidColorBrush Ink(string hex){
        SolidColorBrush b;
        if(!palette.TryGetValue(hex,out b)){b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));b.Freeze();palette.Add(hex,b);}
        return b;
    }
    void Label(DrawingContext dc,string text,double x,double y,double size,string color,double width,bool bold){
        var ft=new FormattedText(text??"",CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
            bold?Bold:Regular,size,Ink(color),VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if(ft.Width>width)ft.SetFontSize(Math.Max(size*.88,size*(width-1)/ft.Width));
        if(ft.Width>width && ft.Width<=width*1.25){
            dc.PushTransform(new ScaleTransform((width-1)/ft.Width,1,x,y));
            dc.DrawText(ft,new Point(x,y-ft.Height/2));
            dc.Pop();
            return;
        }
        ft.MaxTextWidth=width; ft.MaxLineCount=1; ft.Trimming=TextTrimming.CharacterEllipsis;
        dc.DrawText(ft,new Point(x,y-ft.Height/2));
    }
    static void Box(DrawingContext dc,double x,double y,double w,double h,double r,string color){
        dc.DrawRoundedRectangle(Ink(color),null,new Rect(x,y,w,h),r,r);
    }
    static readonly Geometry Ears=Geometry.Parse("M0,1 L6,5 Q10,4 14,5 L20,1 L18,13 L10,20 L2,13 Z");
    static readonly Geometry Mask=Geometry.Parse("M2,9 Q7,9 10,15 Q13,9 18,9 L17,13 L10,19 L3,13 Z");
    static void Fox(DrawingContext dc,double x,double y){
        dc.PushTransform(new TranslateTransform(x,y));
        dc.DrawGeometry(Ink("FF843C"),null,Ears);dc.DrawGeometry(Ink("FFE8CC"),null,Mask);
        Box(dc,5,9,2,2.7,1,"24180E");Box(dc,13,9,2,2.7,1,"24180E");Box(dc,8.5,15,3,2,1,"24180E");dc.Pop();
    }
    void BackgroundShape(DrawingContext dc,double w,double h,bool ask){
        var edge=new Pen(Ink(ask?"846038":"3A3D45"),1);
        double r=expanded?22:19;
        if(!notch){
            dc.DrawRoundedRectangle(Ink("111317"),edge,new Rect(.5,.5,w-1,h-1),r,r);
            return;
        }
        var shape=new StreamGeometry();
        using(var path=shape.Open()){
            path.BeginFigure(new Point(.5,-1),true,true);
            path.LineTo(new Point(.5,h-r),true,false);
            path.QuadraticBezierTo(new Point(.5,h-.5),new Point(r,h-.5),true,false);
            path.LineTo(new Point(w-r,h-.5),true,false);
            path.QuadraticBezierTo(new Point(w-.5,h-.5),new Point(w-.5,h-r),true,false);
            path.LineTo(new Point(w-.5,-1),true,false);
        }
        dc.DrawGeometry(Ink("111317"),edge,shape);
    }
    void Rows(DrawingContext dc){
        if(others.Length==0)return;
        Label(dc,(ended || job.SummaryOnly?"当前会话":"其他会话")+"   "+others.Length,18,129,11,"A7AFBF",190,true);
        if(Pages>1){
            Label(dc,(page+1)+" / "+Pages,213,129,11,"D6DBE3",53,false);
            for(int i=0;i<2;i++){
                Box(dc,268+i*38,118,30,22,10,"292D34");
                Label(dc,i==0?"‹":"›",280+i*38,128,17,"E4EBF5",16,true);
            }
        }
        int index=page*PerPage;
        foreach(var entry in others.Skip(index).Take(PerPage)){
            double y=154+44*(index%PerPage);
            Box(dc,18,y-13,316,1,0,"292D34");
            var color=entry.Waiting?"FFC16B":"63E7C3";
            Box(dc,19,y-3,6,6,3,color);
            bool plan=options.ShowPlan && entry.HasPlan;
            Label(dc,Heading(entry),34,y,12,"EDF1F8",plan?161:231,true);
            Label(dc,entry.State,plan?203:275,y,11,color,58,true);
            if(plan)Label(dc,"计划 "+entry.plan.done+" / "+entry.plan.total,265,y,11,"B9C1CD",70,false);
            Label(dc,Subtitle(entry),34,y+17,11,"A7AFBF",300,false);
            index++;
        }
    }
    protected override void OnRender(DrawingContext dc){
        double w=ActualWidth,h=ActualHeight;
        if(w<100 || job==null)return;
        bool ask=job.Waiting && !ended, idle=job.status=="idle";
        string accent=ask?"FFC16B":ended?"9BC5FF":idle?"BCC5D2":"63E7C3";
        string name=demo?"模拟演示":expanded?Heading(job):job.Agent;
        string state=ended?(removed>1?removed+" 轮已结束":"本轮已结束"):idle?"空闲":job.State;
        double y=expanded?25:19;
        BackgroundShape(dc,w,h,ask);
        Fox(dc,14,y-10);
        double sx=expanded?(ended?218:244):103;
        Label(dc,name,43,y,13,"F6F7F9",expanded?sx-60:58,true);
        if(expanded)
            Box(dc,sx-10,13,Math.Min(106,20+state.Length*12.5),24,12,ask?"382B1D":ended?"1D2D40":idle?"292D34":"17332E");
        Label(dc,state,sx,y,12,accent,expanded?89:63,true);
        if(ask){
            Box(dc,w-36,y-10,20,20,10,"543D20");Label(dc,"!",w-28.5,y,14,accent,12,true);
        }else if(ended || idle){
            dc.DrawEllipse(null,new Pen(Ink(accent),1.6),new Point(w-26,y),8,8);
            if(ended)Box(dc,w-29,y-3,6,6,1,accent);
        }else {
            for(int i=0;i<4;i++){double bh=4+10*(1+Math.Sin(tick*6+i*1.35))/2;Box(dc,w-36+i*5,y-bh/2,2.6,bh,1.3,accent);}
        }
        bool hasPlan=options.ShowPlan && job.HasPlan && !ended;
        if(!expanded){
            int rest=active+waiting-(ended?0:1);
            if(rest>0)Label(dc,"+"+rest,170,y,11,"B9C1CD",30,false);
            else if(hasPlan&&!ask)Label(dc,job.plan.done+"/"+job.plan.total,166,y,11,"B9C1CD",34,false);
            return;
        }
        string line=idle?"暂无活动会话":ended?"请在 Kettu 查看本轮结果":Subtitle(job);
        Label(dc,line==""?"Kettu 会话":line,18,55,12,"D6DBE3",w-36,false);
        var stats=new List<string>();
        if(hasPlan)stats.Add("计划 "+job.plan.done+" / "+job.plan.total);
        if(waiting>0)stats.Add(waiting+" 待处理");
        else if(active>1)stats.Add(active+" 进行中");
        if(unread>0)stats.Add(unread+" 未读");
        Label(dc,stats.Count==0?"Kettu Pulse":String.Join("   ·   ",stats),18,86,11,"A7AFBF",202,false);
        Box(dc,w-124,73,108,26,13,accent);
        Label(dc,ask?"去 Kettu 处理":"打开 Kettu",w-(ask?112:108),86,11,"0C1719",73,true);
        Label(dc,"↗",w-37,85,13,"0C1719",18,true);
        if(hasPlan){
            Box(dc,18,106,w-36,3,1.5,"353942");
            double f=job.plan.done/(double)job.plan.total;
            if(f>0)Box(dc,18,106,(w-36)*f,3,1.5,accent);
        }
        Rows(dc);
    }
}
