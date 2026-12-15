using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Input;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

public class Plan { public int done {get;set;} public int total {get;set;} }
public class Counts { public int waiting {get;set;} public int running {get;set;} public int unread {get;set;} }
public class Host { public string id {get;set;} public bool online {get;set;} }
public class Job {
    public string sessionId {get;set;} public string agentId {get;set;} public string hostId {get;set;}
    public string status {get;set;} public string project {get;set;} public string waitingKind {get;set;}
    public string phase {get;set;} public string activity {get;set;} public Plan plan {get;set;}
    public long? startedAt {get;set;} public bool waitingForUser {get;set;}
    public bool Waiting {get{return waitingForUser || status=="waiting" || status=="sign_in";}}
    public string Key {get{return hostId+"/"+sessionId;}}
    public string Agent {get{return String.IsNullOrEmpty(agentId)?"Kettu":agentId=="codex"?"Codex":agentId;}}
    public string State {
        get {
            if(Waiting) switch(waitingKind ?? status) {
                case "sign_in":return "需要登录";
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
    public bool Valid {get{return version==1 && updatedAt>0 && summary!=null && hosts!=null && activeSessions!=null
        && hosts.All(h=>h!=null) && activeSessions.All(x=>x!=null && !String.IsNullOrWhiteSpace(x.sessionId));}}
}

public class Capsule : FrameworkElement {
    public Job job; public bool expanded, ended, demo; public int active, waiting, unread, removed;
    public double tick;
    public const int Slim=238, Wide=336;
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
    protected override void OnRender(DrawingContext dc){
        double w=ActualWidth,h=ActualHeight;
        if(w<100 || job==null)return;
        bool ask=job.Waiting && !ended;
        string accent=ask?"FFC16B":ended?"9BC5FF":"63E7C3";
        string name=demo?"演示":job.Agent;
        string state=ended?(removed>1?removed+" 轮已结束":"本轮已结束"):job.State;
        double y=expanded?25:19;
        double radius=expanded?22:19;
        dc.DrawRoundedRectangle(Ink("111317"),new Pen(Ink(ask?"846038":"3A3D45"),1),new Rect(.5,.5,w-1,h-1),radius,radius);
        Fox(dc,14,y-10);
        Label(dc,name,43,y,13,"F6F7F9",expanded?116:65,true);
        double sx=expanded?165:111;
        if(expanded) {
            Box(dc,sx-8,13,Math.Min(99,21+state.Length*12.5),24,12,ask?"382B1D":ended?"1D2D40":"17332E");
            sx+=2;
        }
        Label(dc,state,sx,y,12,accent,82,true);
        if(ask){
            Box(dc,w-36,y-10,20,20,10,"543D20"); Label(dc,"!",w-28.5,y,14,accent,12,true);
        }else if(ended){
            dc.DrawEllipse(null,new Pen(Ink(accent),1.6),new Point(w-26,y),8,8);
            Box(dc,w-29,y-3,6,6,1,accent);
        }else {
            for(int i=0;i<4;i++){double bh=4+10*(1+Math.Sin(tick*6+i*1.35))/2;Box(dc,w-36+i*5,y-bh/2,2.6,bh,1.3,accent);}
        }
        bool hasPlan=job.plan!=null && job.plan.total>0;
        if(!expanded){
            if(hasPlan&&!ask&&!ended&&active<=1)Label(dc,job.plan.done+"/"+job.plan.total,w-75,y,11,"B9C1CD",38,false);
            if(active>1)Label(dc,"+"+(active-1),w-57,y,10,"B9C1CD",22,false);
            return;
        }
        string subject=String.IsNullOrWhiteSpace(job.project)?"Kettu 会话":job.project;
        string detail=job.activity;
        switch(detail){
            case "Working":detail="处理中";break; case "Run command":detail="运行命令";break;
            case "Thinking":detail="分析问题";break;case "Writing":detail="生成回复";break;
            case "Searching":detail="搜索中";break;case "Question":detail="有问题需要你回答";break;
            case "Tool approval":detail="工具请求权限";break;case "Plan approval":detail="请查看计划";break;
        }
        if(ended) detail="查看本轮结果";
        Label(dc,subject+(String.IsNullOrEmpty(detail)?"":"   ·   "+detail),17,55,12,"D6DBE3",w-34,false);
        string meter=hasPlan?"计划 "+job.plan.done+" / "+job.plan.total:"";
        if(waiting>0)meter+=(meter==""?"":"   ·   ")+waiting+" 待处理";
        else if(active>1)meter+=(meter==""?"":"   ·   ")+active+" 进行中";
        if(unread>0)meter+=(meter==""?"":"   ·   ")+unread+" 未读";
        if(meter=="")meter="Kettu Pulse";
        Label(dc,meter,17,86,11,"A7AFBF",199,false);
        Box(dc,w-124,73,108,26,13,accent);
        Label(dc,ask?"去 Kettu 处理":"打开 Kettu",w-(ask?112:108),86,11,"0C1719",73,true);
        Label(dc,"↗",w-37,85,13,"0C1719",18,true);
        if(hasPlan){
            Box(dc,18,108,w-36,3,1.5,"353942");
            double f=Math.Max(0,Math.Min(1,job.plan.done/(double)job.plan.total));
            if(f>0)Box(dc,18,108,(w-36)*f,3,1.5,accent);
        }
    }
}
