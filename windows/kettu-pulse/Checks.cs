using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using Options=PulseOptions;
using Drawing=System.Drawing;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

class Checks {
    static StringBuilder results=new StringBuilder();
    internal static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        results.AppendLine("PASS  "+name);
    }
    static void Render(){
        var target=new RenderTargetBitmap(960,1160,192,192,PixelFormats.Pbgra32);
        var root=new DrawingVisual();
        using(var dc=root.RenderOpen()){
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(18,21,30)),null,new Rect(0,0,480,580));
            for(int i=0;i<4;i++){
                var cap=new Capsule{job=Pulse.Demo(i==3?2:i==2?1:0),expanded=i==1||i==2,
                    active=i==3?0:i==2?2:1,waiting=i==2?1:0,tick=.1,now=1124000,notch=i==0,
                    approvalCount=i==2?1:0};
                cap.job.Number=1;
                if(i==3){cap.job.Completion=new RecentDoneRecord();cap.removed=1;}
                if(i==2){
                    cap.others=Pulse.DemoOthers();
                    cap.others[0].Number=2;cap.others[1].Number=3;
                }
                int w=(int)cap.CardWidth,h=(int)cap.CardHeight;
                cap.Measure(new Size(w,h));cap.Arrange(new Rect(0,0,w,h));cap.UpdateLayout();
                var part=new RenderTargetBitmap(2*w,2*h,192,192,PixelFormats.Pbgra32);
                part.Render(cap);part.Freeze();
                dc.DrawImage(part,new Rect((480-w)/2,new[]{0,48,220,520}[i],w,h));
            }
        }
        target.Render(root);
        var pixel=new byte[4];
        foreach(int y in new[]{10,56,228,530}){
            target.CopyPixels(new Int32Rect(480,y*2,1,1),pixel,4,0);
            Check(pixel[0]<80,"card rendered "+y);
        }
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(target));
        using(var stream=File.Create("preview.png"))png.Save(stream);
    }
    internal static byte[] Draw(Capsule cap,double scale){
        int w=(int)cap.CardWidth,h=(int)cap.CardHeight;
        cap.Width=w;cap.Height=h;
        cap.Measure(new Size(w,h));cap.Arrange(new Rect(0,0,w,h));
        cap.InvalidateVisual();cap.UpdateLayout();
        int width=(int)Math.Ceiling(w*scale),height=(int)Math.Ceiling(h*scale);
        var image=new RenderTargetBitmap(width,height,96*scale,96*scale,PixelFormats.Pbgra32);
        image.Render(cap);
        var pixels=new byte[width*height*4];
        image.CopyPixels(pixels,width*4,0);
        return pixels;
    }
    static void VisualSettings(){
        var cap=new Capsule{job=Pulse.Demo(0),expanded=true,active=3,others=Pulse.DemoOthers(),now=1124000};
        foreach(double scale in new[]{.86,1.0,1.2}){
            var baseline=Draw(cap,scale);
            foreach(string field in new[]{"ShowModel","ShowSource","ShowPlan","ShowDuration"}){
                var flag=typeof(Options).GetField(field);
                flag.SetValue(cap.options,false);
                Check(!Draw(cap,scale).SequenceEqual(baseline),"render changes "+field+" scale "+scale);
                flag.SetValue(cap.options,true);
            }
            cap.notch=true;
            Check(!Draw(cap,scale).SequenceEqual(baseline),"notch changes silhouette scale "+scale);
            cap.notch=false;
        }
    }
    static void ModelPrivacy(){
        var cap=new Capsule{job=Pulse.Demo(0),expanded=true,active=2,others=new[]{Pulse.DemoOthers()[0]},now=1124000};
        var samples=new[]{
            new[]{"gpt-5.2-codex","gpt-5.2-codex"},new[]{"gpt-4o-mini","gpt-4o-mini"},
            new[]{"gpt-7-nova","gpt-7-nova"},new[]{"kimi-k3","kimi-k3"},
            new[]{"gateway/v2/gemini-5-argon-latest","gemini-5-argon-latest"},
            new[]{"kettu-provider:1111/gpt-6.2-astra","gpt-6.2-astra"},
            new[]{"howtofix/deepseek-v4.1-flash-1214","deepseek-v4.1-flash-1214"},
            new[]{"gemini-4-neon","gemini-4-neon"},new[]{"o3-mini","o3-mini"},
            new[]{"gpt-5.2-2025-12-11-preview","gpt-5.2-2025-12-11-preview"},
            new[]{"claude-sonnet-4-5-20250929","claude-sonnet-4-5-20250929"},
            new[]{"provider/Model_X-20261214","Model_X-20261214"},
            new[]{"new_model 2.0","new_model 2.0"},new[]{"provider/",null}
        };
        foreach(string raw in new[]{"","  ","provider/","a\nb",@"dir\file","https://gateway/model","a@b/model",
            "sk-example","provider/ghp_example","gho_example","github_pat_example","Bearer secret",
            "/tmp/name","../name","C:/dir/model","provider/../name","bad!name","bad:name",new string('a',81)})
            Check(new SessionRecord{model=raw}.ModelLabel()==null,"invalid model suppressed");
        foreach(string name in new[]{"gpt-7-nova","gemini-5-argon","claude-opus-5-5-latest","deepseek-v4.1-flash-1214",
            "Model_X-20261214","Claude-Sonnet-4-5-2025-09-29-preview"}){
            var row=new SessionRecord{model="gateway/provider/"+name};
            Check(cap.RowDetails(row,500,11)=="本机 · "+name,"verbatim model in details "+name);
        }
        var main=new SessionRecord{id="lead",botId="dev",origin="bot_main",state="running"};
        var child=new SessionRecord{id="task",botId="dev",origin="bot_work",state="running"};
        var grouped=new Capsule{expanded=true,active=2,job=main,others=new[]{child},
            groups=new SessionGroups(new PulseSync{bots=new[]{new BotInfo{id="dev",sessionId="lead"}},sessions=new[]{main,child}})};
        var baseline=Draw(grouped,1);
        main.model="kimi-k3";
        Check(!baseline.SequenceEqual(Draw(grouped,1)),"Bot header shows main model alongside coordination status");
        grouped.options.ShowModel=false;
        Check(baseline.SequenceEqual(Draw(grouped,1)),"Bot header respects model toggle");
        cap.job.model=cap.others[0].model=null;
        foreach(var target in new[]{cap.job,cap.others[0]}){
            string where=target==cap.job?"main":"row";
            target.model=null;
            var hidden=Draw(cap,1);
            foreach(var pair in samples){
                target.model=pair[1];
                var expected=Draw(cap,1);
                target.model=pair[0];
                Check(target.ModelLabel()==pair[1] && Draw(cap,1).SequenceEqual(expected) &&
                    (pair[1]==null || !expected.SequenceEqual(hidden)),"safe model "+where+" "+pair[0]);
                cap.options.ShowModel=false;
                Check(Draw(cap,1).SequenceEqual(hidden),"hide model "+where+" "+pair[0]);
                cap.options.ShowModel=true;
            }
            target.model=null;
        }
    }
    static void RenderList(){
        var job=Pulse.Demo(1);
        job.Number=1;
        job.model="claude-3-7-sonnet-20250219";
        job.plan=new Plan{done=123,total=456};
        var rows=Enumerable.Range(0,7).Select(i=>{
            var j=Pulse.Demo(0);
            j.id="row"+i;j.Number=i+2;
            j.model=i%2==0?"gemini-2.5-flash-preview-05-20":"gpt-5.2-codex";
            if(i%2==0)j.hostId="remote";
            j.activity.kind="compact";j.plan=job.plan;return j;
        }).ToArray();
        var cap=new Capsule{job=job,others=rows,expanded=true,demo=true,waiting=1,active=7,now=99888000};
        int w=(int)cap.CardWidth,h=(int)cap.CardHeight;
        cap.Measure(new Size(w,h));cap.Arrange(new Rect(0,0,w,h));cap.UpdateLayout();
        var png=new PngBitmapEncoder();
        var target=new RenderTargetBitmap(2*w,2*h,192,192,PixelFormats.Pbgra32);
        target.Render(cap);
        Check(cap.CompactRows && cap.VisibleRowCount==6 && cap.OverflowCount==2 &&
            cap.HitMoreRow(new Point(80,cap.FooterTop-20)) && cap.Row(0)==job && cap.Row(4)==rows[3],
            "demo list: >6 rows renders 6 compact single-line rows plus More row");
        png.Frames.Add(BitmapFrame.Create(target));
        using(var stream=File.Create("list-preview.png"))png.Save(stream);
        var fourCap=new Capsule{job=job,others=rows.Take(3).ToArray(),expanded=true,waiting=1,active=3,now=99888000};
        Check(!fourCap.CompactRows && fourCap.VisibleRowCount==4 && fourCap.OverflowCount==0,"1-4 sessions use two-line rows");
        var fiveCap=new Capsule{job=job,others=rows.Take(4).ToArray(),expanded=true,waiting=1,active=4};
        Draw(fourCap,1);Draw(fiveCap,1);
        Check(fourCap.RowRect(3).Height==Capsule.RowTwoLine-2 && fiveCap.CompactRows &&
            fiveCap.RowRect(4).Height==Capsule.RowOneLine-2,"flat four to five switches row density");
        var sixCap=new Capsule{job=job,others=rows.Take(5).ToArray(),expanded=true,waiting=1,active=5,now=99888000};
        Check(sixCap.CompactRows && sixCap.VisibleRowCount==6 && sixCap.OverflowCount==0,"5-6 sessions use compact one-line rows without More");
    }
    static void DeviceLabels(){
        var json=new JavaScriptSerializer();
        Func<string,string,bool,SessionRecord> parse=(id,name,multi)=>{
            var hosts=new List<HostInfo>{new HostInfo{id="self",name="工作站",isSelf=true}};
            if(multi)hosts.Add(new HostInfo{id="remote-id",name=name});
            var raw=json.Serialize(new {at=120000,hosts=hosts,sessions=new[]{new {
                id="row",hostId=id,hostName="private@10.1.2.3",state="running",model="gemini-4-neon",turnStartedAt=10000
            }}});
            return PulseSync.Parse(json,(Map)json.DeserializeObject(raw)).sessions.Single();
        };
        var cap=new Capsule{expanded=true,active=1,now=120000};
        Check(cap.SourceLabel(new SessionRecord{hostId="paired"})=="远程","unresolved remote never defaults to local");
        var local=parse("self","",false);
        var remote=parse("remote-id","MacBook Pro",true);
        Check(cap.SourceLabel(local)=="本机" && cap.SourceLabel(parse("self","Laptop",true))=="本机" &&
            cap.SourceLabel(remote)=="远程 · MacBook Pro" && cap.SourceLabel(parse("unknown","",false))=="远程",
            "device directory resolves local, paired and unknown remote");
        foreach(string name in new[]{"remote-id","SELF.local","工作站.local","bad\nname","本机","",".local",new string('x',65)})
            Check(cap.SourceLabel(parse("remote-id",name,true))=="远程","invalid or ambiguous host label suppressed");
        foreach(string name in new[]{"10.1.2.3","Alice-PC","张三的电脑","me@example.com"})
            Check(cap.SourceLabel(parse("remote-id",name,true))=="远程 · "+name,"paired custom host name");
        remote=parse("remote-id","kongshandeMacBook-Pro.local",true);
        Check(cap.SourceLabel(remote)=="远程 · kongshandeMacBook-Pro" &&
            cap.SourceLabel(parse("remote-id","  My   Mac.LOCAL ",true))=="远程 · My Mac","normalized paired names");
        string medium=cap.RowDetails(remote,205,11);
        Check(medium!=null && medium.StartsWith("远程 · k") && medium.Contains("… · gemini-4-neon"),"long host shares space with remote model");
        string narrow=cap.RowDetails(remote,90,11);
        Check(narrow!=null && narrow.StartsWith("远程 · k") && narrow.EndsWith("… · 1m"),"remote source elided before dropping duration");
        Check(cap.RowDetails(remote,30,11)=="远程","extremely narrow remote source remains intact");
        Check(cap.RowDetails(local,300,11)=="本机 · gemini-4-neon · 1m" &&
            Enumerable.Range(40,100).Any(w=>cap.RowDetails(local,w,11)=="gemini-4-neon · 1m"),"drop local label before model or duration");
        cap.job=remote;
        foreach(int count in new[]{1,3,5}){
            cap.others=Enumerable.Range(1,count-1).Select(n=>new SessionRecord{id="s"+n,state="running"}).ToArray();
            var shown=Draw(cap,1);
            double height=cap.CardHeight;
            cap.options.ShowSource=false;
            Check(!shown.SequenceEqual(Draw(cap,1)) && cap.CardHeight==height && cap.SourceLabel(remote)==null,
                "source switch without resize "+count);
            cap.options.ShowSource=true;
            cap.LocalTitles=false;
            Check(cap.RowDetails(remote,300,11)=="远程 · 1m" && !shown.SequenceEqual(Draw(cap,1)),"local privacy "+count);
            cap.LocalTitles=true;cap.options.ShowTitles=false;
            Check(cap.RowDetails(remote,300,11)=="远程 · 1m","plugin privacy "+count);
            cap.options.ShowTitles=true;
        }
    }
    static void CompactDetails(){
        var state=new MonitorState();
        Func<bool,SessionRecord> sample=wait=>new SessionRecord{id="w",state="running",waiting=wait,turnStartedAt=1000};
        foreach(long t in new long[]{121000,130000})
            state.Next(new PulseSync{sessions=new[]{sample(true)}},0,t);
        Check(state.jobs[0].CompactDuration(131000)=="等 10s","waiting clock survives snapshots and excludes running time");
        state.Next(new PulseSync{sessions=new[]{sample(false)}},0,132000);
        Check(state.jobs[0].CompactDuration(132000)=="2m","running duration uses turn start");
        state.Next(new PulseSync{sessions=new[]{sample(true)}},0,140000);
        Check(state.jobs[0].CompactDuration(141000)=="等 1s" && sample(true).CompactDuration(141000)==null,
            "new wait resets clock and missing wait timestamp never uses turn start");

        var rows=Enumerable.Range(0,6).Select(i=>new SessionRecord{id="s"+i,title="任务"+i,state="running",
            origin=i==0?"bot_work":"user",botId=i==0?"dev":null}).ToArray();
        var cap=new Capsule{expanded=true,active=5,waiting=1,job=rows[0],others=rows.Skip(1).ToArray(),now=141000};
        rows[0].waiting=true;
        cap.groups=new SessionGroups(new PulseSync{bots=new[]{new BotInfo{id="dev",name="Dev"}},sessions=rows});
        foreach(string kind in new[]{"child","solo","flat"}){
            if(kind=="flat")cap.groups=null;
            var row=rows[kind=="child"?0:1];
            var plain=Draw(cap,1);
            double height=cap.CardHeight;
            row.model="gateway/kimi-k3-1214";
            Check(row.ModelLabel()=="kimi-k3-1214" && !plain.SequenceEqual(Draw(cap,1)),kind+" compact public model");
            row.model="proxy/sk-example";
            Check(row.ModelLabel()==null && plain.SequenceEqual(Draw(cap,1)),kind+" reject credential suffix");
            row.model="gemini-4-neon";
            Check(row.ModelLabel()=="gemini-4-neon" && !plain.SequenceEqual(Draw(cap,1)),kind+" compact gemini-4-neon visible");
            cap.options.ShowModel=false;
            Check(plain.SequenceEqual(Draw(cap,1)),kind+" compact hide model");
            cap.options.ShowModel=true;
            cap.LocalTitles=false;
            var hidden=Draw(cap,1);
            row.model="gpt-5.2";row.title="隐藏";
            Check(hidden.SequenceEqual(Draw(cap,1)),kind+" compact privacy");
            cap.LocalTitles=true;
            row.title="短标题";
            row.model=null;
            var noClock=Draw(cap,1);
            row.turnStartedAt=1000;
            if(row.IsWaiting)row.waitObservedAt=130000;
            Check(!noClock.SequenceEqual(Draw(cap,1)) && cap.CardHeight==height,kind+" compact clock without height change");
            cap.options.ShowDuration=false;
            Check(noClock.SequenceEqual(Draw(cap,1)),kind+" compact hide duration");
            cap.options.ShowDuration=true;
            row.title=new string('长',80);
            var crowded=Draw(cap,1);
            row.model="gpt-5.2";
            Check(crowded.SequenceEqual(Draw(cap,1)) && !cap.WaitActionRect(0).IsEmpty,kind+" long title drops model and keeps action");
            row.title="任务";row.model=null;row.turnStartedAt=null;row.waitObservedAt=null;
        }
    }
    static void CheckListFooter(){
        var rows=Enumerable.Range(0,5).Select(i=>new SessionRecord{
            id="s"+i,state="running",title="Private "+i,waiting=i==0,
            origin=i<2?"bot_work":"user",botId=i<2?"dev":null
        }).ToArray();
        var frame=new PulseSync{bots=new[]{new BotInfo{id="dev",name="Dev"}},sessions=rows};
        var cap=new Capsule{job=rows[0],others=rows.Skip(1).ToArray(),groups=new SessionGroups(frame),
            expanded=true,active=4,waiting=1,approvalCount=1};
        var normal=Draw(cap,1);
        Check(!cap.CompactRows && cap.RowRect(0).Height==54 &&
            cap.RowRect(4).Height==50,"fifth visible Bot row keeps independent rows at full height");
        var left=new Point(cap.Pad+12,cap.FooterTop+20);
        var right=new Point(cap.OpenKettuRect.Right-12,left.Y);
        Check(cap.FooterCountText=="共 5 个会话" && !cap.HitCollapseButton(left) && !cap.HitOpenKettu(left) && cap.HitOpenKettu(right) &&
            !cap.HitCollapseButton(right) && !cap.HitOpenKettu(new Point(cap.CardWidth/2,left.Y)) &&
            cap.HitRowIndex(right)<0 && cap.WaitActionAt(right)==null && !cap.HitApprovalButton(left) &&
            !cap.HitDoneToggle(left) && cap.HitBotHeader(left)==null,"footer targets isolated from content and approvals");
        cap.UpdateHoverRow(left);
        Check(normal.SequenceEqual(Draw(cap,1)) && cap.HitRowIndex(left)<0 && cap.WaitActionAt(left)==null,
            "session count has no hover or row action");
        cap.UpdateHoverRow(right);
        Check(!normal.SequenceEqual(Draw(cap,1)),"open Kettu footer hover renders feedback");
        cap.UpdateHoverRow(null);
        cap.approvalOpen=true;
        Check(!cap.HitOpenKettu(right) && !cap.HitCollapseButton(left) && cap.OpenKettuRect.IsEmpty,"approval drawer disables footer");
        cap.approvalOpen=false;
        cap.ToggleBotCollapse("dev");
        Draw(cap,1);
        Check(cap.FooterCountText=="共 5 个会话" && !cap.CompactRows && cap.VisibleRowCount==4 && cap.RowRect(0).Height==54 &&
            cap.RowRect(3).Height==50 && !cap.WaitActionRect(0).IsEmpty,"fold retains waiting child without resizing other rows");
    }
    static void ScrollList(){
        CheckListFooter();DeviceLabels();CompactDetails();
        var rows=Enumerable.Range(0,16).Select(i=>new SessionRecord{
            id="task"+i,state="running",title="Session "+i,waiting=i==15
        }).ToArray();
        var cap=new Capsule{job=rows[0],others=rows.Skip(1).ToArray(),expanded=true,active=15,waiting=1};
        var top=Draw(cap,1);
        Check(cap.CardHeight<=Capsule.MaxExpandedHeight && cap.MaxScroll>0 && cap.RowRect(15).IsEmpty,
            "long independent list fits canvas and clips offscreen rows");
        cap.ScrollBy(10000);
        var bottom=Draw(cap,1);
        var action=cap.WaitActionRect(15);
        var point=new Point(action.Left+10,action.Top+10);
        int footerStart=(int)cap.FooterTop*(int)cap.CardWidth*4;
        Check(cap.FooterTop==cap.CardHeight-Capsule.FooterHeight && top.Skip(footerStart).SequenceEqual(bottom.Skip(footerStart)) &&
            cap.RowRect(15).Bottom<=cap.FooterTop-Capsule.BottomPad && cap.RowRect(15).Height==Capsule.RowOneLine-2,
            "footer pixels fixed and last flat row fully visible at scroll end");
        Check(cap.scrollOffset==cap.MaxScroll && !top.SequenceEqual(bottom) && cap.HitRowIndex(point)==15 &&
            cap.WaitActionAt(point)!=null && cap.RowRect(0).IsEmpty,"bottom row and wait action follow scroll");
        cap.others=rows.Skip(1).Take(13).ToArray();
        Draw(cap,1);
        Check(cap.scrollOffset==cap.MaxScroll && cap.CanScroll,"shorter scrollable content clamps at new end");
        cap.others=rows.Skip(1).ToArray();
        cap.ScrollBy(-10000);
        Check(cap.scrollOffset==0 && cap.HitRowIndex(new Point(80,20))<0 &&
            cap.HitRowIndex(new Point(80,cap.CardHeight-4))<0,"header and padding reject list input");
        rows[0].origin="bot_work";rows[0].botId="dev";
        cap.groups=new SessionGroups(new PulseSync{bots=new[]{new BotInfo{id="dev",name="Dev"}},sessions=rows});
        cap.recentDone=new[]{new RecentDoneRecord{id="done",title="Done"}};
        top=Draw(cap,1);
        Check(cap.HitBotHeader(new Point(cap.RightX-5,60))=="dev" && cap.CanScroll,"scrollable Bot header");
        cap.ScrollBy(48);
        Check(cap.HitBotHeader(new Point(80,30))==null && cap.HitRowIndex(new Point(90,55))==0,
            "scrolled Bot header cannot overlap fixed header hit area");
        cap.ScrollBy(10000);
        bottom=Draw(cap,1);
        action=cap.WaitActionRect(15);
        point=new Point(action.Left+10,action.Top+10);
        Check(cap.RowRect(15).Height==Capsule.RowOneLine && cap.RowRect(15).Bottom<cap.FooterTop &&
            cap.HitRowIndex(new Point(90,cap.FooterTop+10))<0,"last structured row clears footer");
        Check(cap.HitRowIndex(point)==15 && cap.WaitActionAt(point)=="wait:"+rows[15].Key &&
            cap.RowIdentity(15)=="row:"+rows[15].Key && cap.HitDoneToggle(new Point(80,cap.FooterTop-26)),
            "structured wait action, row identity and completed toggle scroll together");
        Check(top.Take(Capsule.Header*(int)cap.CardWidth*4).SequenceEqual(bottom.Take(Capsule.Header*(int)cap.CardWidth*4)),
            "scrolling leaves header pixels fixed");
        cap.expanded=false;
        Check(cap.CardHeight<Capsule.MaxExpandedHeight && cap.scrollOffset==0,"collapse resets scroll");
        cap.expanded=true;
        Draw(cap,1);
        cap.ScrollBy(300);
        cap.groups=null;cap.others=rows.Skip(1).Take(2).ToArray();
        Draw(cap,1);
        Check(!cap.CanScroll && cap.scrollOffset==0,"shorter list clears offset");
        rows[0].origin="bot_main";
        cap.groups=new SessionGroups(new PulseSync{bots=new[]{new BotInfo{id="dev",name="Dev"}},sessions=rows});
        Draw(cap,1);
        Check(cap.HitBotHeader(new Point(cap.RightX-5,60))==null,"Bot without active children has no fold target");
    }
    static void Layout(){
        var screen=new Drawing.Rectangle(-1920,-300,1920,1080);
        var work=new Drawing.Rectangle(-1920,-300,1920,1020);
        var d=new Desktop.Display{screen=screen,work=work,dpi=144};
        var a=Desktop.Layout(d,238,38,1,"left",false,true);
        var b=Desktop.Layout(d,238,38,1,"right",true,true);
        Check(a.Left==work.Left+24 && a.Top==work.Top && a.Width==358 && b.Bottom==work.Bottom-12 &&
            b.Right==work.Right-24,"negative coordinates, 150% DPI, notch and bottom (even width)");
        d.dpi=120;
        var top=Desktop.Layout(d,228,32,1,"center",false,true,true);
        var bottom=Desktop.Layout(d,228,32,1,"center",true,false,true);
        Check(top.Top==work.Top+2 && bottom.Bottom==work.Bottom-2 && top.Width==286 && top.Height==40 &&
            bottom.Size==top.Size,"minimal edge is two physical pixels at 125 percent with full hover area");
        d.work=new Drawing.Rectangle(100,50,203,125);d.dpi=192;
        Check(d.work.Contains(Desktop.Layout(d,352,322,1.2,"center",true,false)),"tiny work area fits expanded list");
        Check(Desktop.Covers(screen,screen,"Game") && !Desktop.Covers(screen,work,"App") &&
            !Desktop.Covers(screen,screen,"WorkerW") && !Desktop.Covers(screen,screen,"Progman"),"full screen excludes desktop and maximized work area");
    }
    sealed class RecordedOutput : MemoryStream {
        internal int flushes;
        public override void Flush(){flushes++;base.Flush();}
    }
    static void Protocol(){
        var json=new JavaScriptSerializer();
        var cycle=new PulseSync{sessions=new[]{
            new SessionRecord{id="1",origin="subagent",parentId="2"},
            new SessionRecord{id="2",origin="subagent",parentId="1"}
        }};
        Check(new SessionGroups(cycle).Independent.Count==2,"cyclic parents remain independent");
        long now=NativeStdio.NowMs;
        var history=from status in new[]{"ready","closed","failed"}
                    from reason in new[]{"unread","error","none","false","","unknown"}
                    select new {id=status+":"+reason,state=status,attention=reason,waiting=0};
        var signals=new[]{
            new {id="permit",state="ready",attention="permission",waiting=0},
            new {id="count",state="ready",attention="unread",waiting=1},
            new {id="auth",state="auth_required",attention="none",waiting=0}
        };
        var payload=json.Serialize(new {at=now,sessions=history.Concat(signals).ToArray()});
        var parsed=PulseSync.Parse(json,(Map)json.DeserializeObject(payload));
        Check(parsed.sessions.Take(history.Count()).All(r=>!r.attention && r.waitingKind==null && !r.IsWaiting && !r.Active),
            "unread, error and unknown attention never activate historical sessions");
        var pending=parsed.sessions.Where(r=>r.Active).ToArray();
        Check(pending.Length==3 && pending.All(r=>r.IsWaiting) && pending[0].waitingKind=="permission" &&
            pending[1].waiting && pending[1].waitingKind==null && pending[2].state=="auth_required",
            "permission, numeric waiting and auth_required remain actionable");
        var historyState=new MonitorState();
        var identity=new PulseSync{sessions=new[]{new SessionRecord{id="same",hostId="a",state="running"}},
            recentDone=new[]{
                new RecentDoneRecord{id="x1",sessionId="same",hostId="a",title="same",endedAt=now},
                new RecentDoneRecord{id="x2",sessionId="same",hostId="b",title="same",endedAt=now-2},
                new RecentDoneRecord{id="x3",sessionId="same",hostId="b",title="same",endedAt=now-1},
                new RecentDoneRecord{id="x4",title="same",endedAt=now-3},
                new RecentDoneRecord{id="x5",title="same",endedAt=now-4}}};
        historyState.Next(identity,0,now);
        Check(historyState.History.Select(j=>j.id).SequenceEqual(new[]{"x3","x4","x5"}),
            "latest per device and session, unknown ids never merged by title");
        historyState.Next(new PulseSync{recentDone=identity.recentDone},1,now+1);
        Check(historyState.History[0].id=="x1","end event preceding inactive snapshot is retained");
        historyState.Next(identity,2,now+2);
        historyState.Next(new PulseSync{recentDone=identity.recentDone},3,now+3);
        Check(historyState.History.All(s=>s.id!="x1"),"resumed session cannot resurrect its previous turn");
        var defaults=new PulseOptions();
        Check(defaults.ShowTitles && defaults.ShowSessions && !defaults.Preview,"titles and sessions on, reply previews off by default");
        var countFrames=new List<string>();
        foreach(int count in new[]{2,0}){
            countFrames.Add(json.Serialize(new {
                type="sync",protocol=1,at=now,
                bots=new[]{new {id="b",working=count,needsUser=count>0?1:0}},
                sessions=new[]{new {id="work",waiting=count}}
            }));
        }
        var received=new List<PulseSync>();
        var inputBytes=Encoding.UTF8.GetBytes(String.Join("\n",countFrames)+"\n");
        using(var reader=new NativeStdio(new MemoryStream(inputBytes),Stream.Null)){
            reader.Sync+=received.Add;
            reader.ReadLoop();
        }
        Check(received.Count==2 && received[0].bots.Single().working==2 && received[0].bots.Single().needsUser==1 &&
            received[1].bots.Single().working==0 && received[1].bots.Single().needsUser==0,"native Bot counts retain both frames");
        Check(received[0].sessions.Single().IsWaiting && !received[1].sessions.Single().IsWaiting,"numeric session waiting counts");
        string frame=json.Serialize(new {
            type="sync",protocol=1,at=now,
            settings=new {showTitles=true,preview=true,capsuleMode="flow",flowSpeed="150",opacity=85,bottom=true},
            bots=new[]{new {id="b",name="管家",sessionId="main",working=2,needsUser=1}},
            sessions=new object[]{
                new {id="child",origin="subagent",parentId="work",state="running"},
                new {id="main",origin="bot_main",botId="b",agent="codex",state="running"},
                new {id="work",origin="bot_work",botId="b",waiting="permission",state="waiting"},
                new {id="solo",title="同名",doing=true,attention=false,waiting=false,hostId="h",projectName="项目",
                    plan=new {done=1,total=3,current=2,step="第二步"},activity=new {kind="edit",title="编辑",detail="正文"},preview="预览"}
            },
            approvals=new object[]{
                new {id="a",token="t",title="同名",verifiedSession=false,sessionId="solo",expiresAt=now+30000},
                new {id="b",token="u",verifiedSession=true,sessionId="child",expiresAt=now+30000}
            },
            recentDone=new[]{new {id="done",sessionId="old",agent="codex",botId="b",botName="管家",title="已结束",outcome="end_turn",endedAt=now}},
            notices=new[]{new {id="n",kind="done",title="完成",body="结束",at=now}},
            hosts=new[]{new {id="h",name="本机",platform="windows",online=true,isSelf=true}}
        });
        string ack=json.Serialize(new {type="approval_result",id="a",token="t",ok=true});
        string junk="bad json\n{\n[]\n{\"type\":\"sync\",\"protocol\":2,\"at\":1}\n"+
            "{\"type\":\"sync\",\"protocol\":1,\"at\":1,\"sessions\":[null]}\n";
        junk+=json.Serialize(new {type="sync",protocol=1,at=1,settings=new {showTitles="true"}})+"\n";
        junk+=json.Serialize(new {type="approval_result",id="a",token="t",ok="true"})+"\n";
        string oversized=frame.PadRight(NativeStdio.MaxBytes+1);
        string exact=frame.PadRight(NativeStdio.MaxBytes-Encoding.UTF8.GetByteCount(frame)+frame.Length);
        var data=Encoding.UTF8.GetBytes(junk+oversized+"\n"+exact+"\n"+ack+"\r\n{\"type\":\"shutdown\"}\n"+frame+"\n");
        data[0]=255;
        int closed=0,syncs=0,resultsReceived=0;
        var output=new RecordedOutput();
        using(var channel=new NativeStdio(new MemoryStream(data),output)){
            channel.Sync+=s=>{
                syncs++;
                Check(s.settings.ShowTitles && s.settings.Bottom && s.settings.Preview && s.settings.ShowPlan &&
                    s.settings.FlowSpeed==150 && s.settings.Opacity==85 && s.settings.CapsuleMode=="flow","settings and defaults");
                var state=new MonitorState();
                state.Next(s,0,now);
                var group=state.Groups.Bots.Single();
                Check(group.Main.id=="main" && group.Main.agent=="codex" && group.Bot.name=="管家" &&
                    group.Visible(false).Count()==3 && state.Groups.Independent.Single().id=="solo","Bot main, work, nested agent and independent session");
                Check(group.Visible(true).Count()==3 && group.Children[0].HasApproval &&
                    group.Children[1].NeedsAuthorization,"collapsed group retains verified and waiting children");
                var row=state.Groups.Independent.Single();
                Check(s.approvals[0].sessionId==null && !row.HasApproval && !row.IsWaiting,"unverified card never attributed by title or claimed ID");
                Check(row.plan.step=="第二步" && row.plan.current==2 && row.activity.detail=="正文" &&
                    s.notices[0].title=="完成" && row.Local && s.hosts[0].online,"plan, activity, host and notice UTF-8");
                Check(state.Finished==1 && state.gone.Single().AgentKey=="codex" && state.gone.Single().Completion.outcome=="end_turn","recentDone independent of active sessions");
                bool ended;
                state.Pick(false,s.settings,now+7000,out ended);
                Check(state.Finished==0 && state.Current.recentDone.Length==1,"recent banner expires without discarding summary");
                s.approvals=new ApprovalCard[0];
                state.Next(s,1,now);
                Check(state.Groups.Bots.Single().Visible(true).Select(r=>r.id).SequenceEqual(new[]{"main","work"}),"fold hides ordinary subagent");
                Check(channel.Decide("a","t","allow_once") && !channel.Decide("a","t","allow") && channel.Ping(),"decision whitelist and ping");
            };
            channel.Result+=r=>{if(r.ok && r.id=="a" && r.token=="t")resultsReceived++;};
            channel.Closed+=()=>closed++;
            channel.ReadLoop();
        }
        Check(syncs==1 && closed==1 && resultsReceived==1,"bad UTF-8, malformed JSON, invalid flags, byte limit, result and shutdown");
        byte[] bytes=output.ToArray();
        string[] lines=Encoding.UTF8.GetString(bytes).Split('\n');
        var ready=(Map)json.DeserializeObject(lines[0]);
        var choice=(Map)json.DeserializeObject(lines[1]);
        var ping=(Map)json.DeserializeObject(lines[2]);
        Check(bytes[0]=='{' && lines.Length==4 && lines[3]=="" && output.flushes==3 &&
            (string)ready["type"]=="ready" && (int)ready["protocol"]==1 && (string)ready["version"]=="1.5.2","ready, no BOM, LF and flush per frame");
        Check((string)choice["type"]=="approval_decision" && (string)choice["decision"]=="allow_once" &&
            (string)choice["id"]=="a" && (string)choice["token"]=="t" && (string)ping["type"]=="ping" &&
            (long)ping["at"]>=now,"ordered approval_decision and ping");
        var closeOutput=new RecordedOutput();
        using(var channel=new NativeStdio(Stream.Null,closeOutput)){
            Check(Pulse.TestMenu(channel),"dark menu, outside close, pin and native exit");
        }
        Check(Encoding.UTF8.GetString(closeOutput.ToArray())=="{\"type\":\"close\"}\n" && closeOutput.flushes==1,
            "tray exit sends and flushes close");
        var concurrent=new RecordedOutput();
        using(var channel=new NativeStdio(Stream.Null,concurrent)){
            System.Threading.Tasks.Parallel.For(0,24,i=>{
                if(!channel.Decide("测试"+i,"令牌"+i,"deny"))throw new Exception("decision not queued");
            });
        }
        var ids=Encoding.UTF8.GetString(concurrent.ToArray()).Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries)
            .Select(line=>(string)((Map)json.DeserializeObject(line))["id"]);
        Check(concurrent.flushes==24 && ids.Distinct().Count()==24 && ids.Contains("测试0"),"concurrent UTF-8 sends stay line atomic");
        using(var eof=new System.Threading.ManualResetEvent(false))
        using(var channel=new NativeStdio(new MemoryStream(),new MemoryStream())){
            channel.Closed+=()=>eof.Set();
            channel.Start();
            Check(eof.WaitOne(3000),"background stdin EOF signals exit");
        }
    }
    static void Manifest(string path){
        var root=(Map)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(path));
        var extension=(Map)((Map)root["extensions"])["sh.kettu"];
        var native=(Map)extension["native"];
        var programs=native["programs"] as System.Collections.ICollection;
        Check((string)root["name"]=="kettu-pulse" && (string)root["version"]==NativeStdio.Version &&
            programs!=null && programs.Count>0,"1.5 native.programs manifest");
        var keys=((object[])extension["settings"]).Cast<Map>().Select(v=>(string)v["key"]).ToArray();
        foreach(var field in typeof(PulseOptions).GetFields())
            Check(keys.Contains(Char.ToLowerInvariant(field.Name[0])+field.Name.Substring(1)),"manifest setting "+field.Name);
    }
    public static int Run(string manifest){
        try{
            Protocol();
            if(manifest!=null)Manifest(manifest);
            Pulse.CheckRemote();
            Pulse.CheckHostTrees();
            Pulse.CheckNative();
            Layout();ScrollList();ModelPrivacy();VisualSettings();RenderList();Render();
            Check(new FileInfo("preview.png").Length>2048,"WPF rendered");
            return 0;
        }catch(Exception e){results.AppendLine("FAIL  "+e);return 1;}
        finally{File.WriteAllText("checks.txt",results.ToString());}
    }
}

partial class Pulse {
    [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.U1)]
    static extern bool CreateSymbolicLink(string link,string target,int flags);
    internal static bool TestMenu(NativeStdio channel){
        var window=new Pulse(channel,true);
        try{return window.TestMenu();}
        finally{window.Cleanup();}
    }
    bool TestMenu(){
        if(menu.Items.Count==0 || menu.Items[menu.Items.Count-1].Text!="停止灵动岛")return false;
        if(ProtectPanel(true))return false;
        panelMenu=true;
        if(!ProtectPanel(true) || ProtectPanel(false))return false;
        panelMenu=false;
        ui.expanded=hover=true;
        RecheckMenuClose(true,false);
        if(!hover || !(menu.Renderer is PulseMenuRenderer) || !Topmost)return false;
        explicitPinned=true;
        RecheckMenuClose(false,true);
        if(!hover || !explicitPinned)return false;
        explicitPinned=false;
        RecheckMenuClose(false,false);
        menu.Items[menu.Items.Count-1].PerformClick();
        return !hover && listUntil==0 && !PanelMenuOpen;
    }
    internal static void CheckHostTrees(){
        using(var transport=new NativeStdio(Stream.Null,Stream.Null)){
            string launched=null;
            var pulse=new Pulse(transport,true,uri=>launched=uri,()=>launched="fallback");
            try{
                var cap=pulse.ui;
                var frame=new PulseSync{hosts=new[]{new HostInfo{id="local",isSelf=true,online=true},
                    new HostInfo{id="peer",name="kongshandeMacBook-Pro.local",online=true},
                    new HostInfo{id="other",name="Studio",online=true}}};
                frame.settings.RemoteSessions=true;
                frame.settings.NotifyEnd=false;
                pulse.ReceiveFrame(frame);
                var rows=Enumerable.Range(1,10).Select(i=>new RemoteSnapshot.Row{
                    hostId="peer",sessionId="s"+i,agentId="codex",project=i==3?null:"kettu-plugins",
                    model="gateway/gpt-6.3-astra",status=i==2?"waiting":"running",phase="edit",
                    startedAt=NativeStdio.NowMs-60000}).ToArray();
                var other=new RemoteSnapshot.Row{hostId="other",sessionId="s1",status="running",agentId="claude"};
                Action<long,RemoteSnapshot.Row[]> apply=(at,active)=>pulse.ApplySnapshot(new RemoteSnapshot{
                    updatedAt=at,hosts=frame.hosts,activeSessions=active});
                apply(1,rows.Concat(new[]{other}).ToArray());
                pulse.TogglePin();
                pulse.Present(1,false);
                cap.LocalTitles=true;
                Action draw=()=>Checks.Draw(cap,1);
                Action<Point> click=pt=>{pulse.PressAt(pt,1);pulse.ReleaseAt(pt);draw();};
                draw();
                var tree=cap.groups.Trees.First();
                Checks.Check(cap.groups.Trees.Length==2 && tree.HostId=="peer" && tree.Children.Count==10 &&
                    cap.VisibleRowCount==11 && cap.CanScroll,"active remote hosts grouped independently by ID");
                Checks.Check(cap.HostTitle(tree.Children[0])=="kongshandeMacBook-Pro" &&
                    cap.HasHostRemoteTag(tree.Children[0]) &&
                    cap.HostChildTitles(tree.Children).Take(3).SequenceEqual(new[]{"kettu-plugins #1","kettu-plugins #2","Codex"}),
                    "remote host deduplicated title, tag, project numbering and agent fallback");
                string detail=cap.RowDetails(tree.Children[1],300,11,true);
                Checks.Check(detail.Contains("gpt-6.3-astra") && !detail.Contains("远程"),"host child details omit repeated source");
                SaveAppearanceImage(RenderOnBackdrop(cap),"remote-host-active");
                var head=new Point(80,Capsule.Header+20);
                click(head);
                Checks.Check(cap.VisibleRowCount==2 && !cap.WaitActionRect(0).IsEmpty && launched==null,
                    "remote header fold retains waiting row and separate host");
                click(new Point(cap.RightX-4,head.Y));
                Checks.Check(cap.VisibleRowCount==11,"remote arrow expands group");
                cap.LocalTitles=false;
                var hidden=Checks.Draw(cap,1);
                Checks.Check(cap.HostTitle(tree.Children[0])=="远程主机" &&
                    !cap.HasHostRemoteTag(tree.Children[0]) &&
                    cap.HostChildTitles(tree.Children)[1]=="Codex #2" &&
                    !cap.RowDetails(tree.Children[1],300,11,true).Contains("gpt"),"remote active privacy labels");
                tree.Children[0].deviceLabel="secret";tree.Children[0].projectName="secret";tree.Children[0].model="secret";
                Checks.Check(hidden.SequenceEqual(Checks.Draw(cap,1)),"remote active privacy unchanged pixels");
                cap.LocalTitles=true;
                cap.ScrollBy(10000);draw();
                click(new Point(80,cap.RowRect(10).Top+12));
                Checks.Check(launched=="kettu://session/other/s1","scrolled remote child navigates to correct peer");
                apply(2,rows);
                apply(3,new RemoteSnapshot.Row[0]);
                pulse.Present(2,false);draw();
                Checks.Check(cap.HistoryOnly && cap.VisibleRowCount==3 && cap.job.Completion.outcome=="ended" &&
                    cap.job.projectName=="kettu-plugins" && cap.job.ModelLabel()=="gpt-6.3-astra","recent remote group preserves project and model");
                click(head);
                Checks.Check(cap.VisibleRowCount==0,"recent remote header folds all children");
                click(head);
                Checks.Check(cap.VisibleRowCount==3,"recent remote header reopens");
                click(new Point(70,cap.FooterTop-26));
                Checks.Check(cap.doneExpanded && cap.VisibleRowCount==10 && cap.CanScroll,"older remote history groups all children");
                SaveAppearanceImage(RenderOnBackdrop(cap),"remote-host-history");
                cap.options.ShowTitles=false;
                hidden=Checks.Draw(cap,1);
                cap.job.projectName="private history";cap.job.deviceLabel="private host";cap.job.model="private model";
                Checks.Check(cap.HostTitle(cap.job)=="远程主机" && !cap.HasHostRemoteTag(cap.job) &&
                    hidden.SequenceEqual(Checks.Draw(cap,1)),
                    "remote history privacy unchanged pixels");
                cap.options.ShowTitles=true;
                cap.ScrollBy(10000);draw();
                var last=cap.RowRect(9);
                click(new Point(80,last.Top+last.Height/2));
                Checks.Check(launched=="kettu://session/peer/s1","scrolled older remote history child navigation");
            }finally{pulse.Cleanup();}
        }
    }
    internal static void CheckRemote(){
        string path=Path.GetTempFileName();
        using(var transport=new NativeStdio(Stream.Null,Stream.Null)){
            string launched=null;
            var pulse=new Pulse(transport,true,uri=>launched=uri,()=>launched="fallback");
            try{
                var local=new SessionRecord{id="same",hostId="local",state="running"};
                var peer=new HostInfo{id="peer",online=true,name="Linux"};
                var frame=new PulseSync{hosts=new[]{new HostInfo{id="local",isSelf=true},peer},sessions=new[]{local}};
                var json=new JavaScriptSerializer();
                Func<long,bool,object[],RemoteSnapshot> read=(at,online,rows)=>{
                    File.WriteAllText(path,json.Serialize(new {version=1,updatedAt=at,
                        hosts=new[]{new {id="local",online=true},new {id="peer",online=online},new {id="unknown",online=true}},
                        activeSessions=rows}));
                    return RemoteSnapshot.Read(path,null);
                };
                var job=new {hostId="peer",sessionId="same",status="running",phase="execute",startedAt=1,
                    agentId="codex~private",model="gateway/gpt-7-nova-preview",activity="private",project="private",plan=new {done=1,total=3,step="private"}};
                var active=read(10,true,new object[]{job,job,new {hostId="local",sessionId="other",status="running"},
                    new {hostId="unknown",sessionId="other",status="running"}});
                pulse.ReceiveFrame(frame);
                Checks.Check(!pulse.remoteTimer.IsEnabled && active.Rows(frame).Length==0,"remote disabled by default");
                frame.settings.RemoteSessions=true;
                pulse.snapshotPath=path;
                pulse.ReceiveFrame(frame);
                // No stdin event after opting in: let the real polling path deliver the row.
                // No periodic poll handler: the first read must be immediate.
                pulse.remoteTimer.Interval=TimeSpan.FromMilliseconds(25);
                var loop=new DispatcherFrame();
                var timeout=System.Diagnostics.Stopwatch.StartNew();
                EventHandler check=(sender,args)=>{
                    if(pulse.snapshot!=null || timeout.ElapsedMilliseconds>4000)loop.Continue=false;
                };
                pulse.remoteTimer.Tick+=check;
                try{Dispatcher.PushFrame(loop);}
                finally{pulse.remoteTimer.Tick-=check;}
                Checks.Check(pulse.snapshot!=null && RemoteSnapshot.Read(path,pulse.snapshot)==pulse.snapshot,
                    "remote updates without stdin and reuses unchanged snapshot");
                var state=pulse.state;
                var remote=state.jobs.Single(s=>!s.Local);
                Checks.Check(pulse.remoteTimer.IsEnabled && state.Running==2 && frame.sessions.Length==1 &&
                    remote.Key!=local.Key && SessionUri(remote)=="kettu://session/peer/same","paired only, dedup, host-scoped routing");
                Checks.Check(remote.phase=="execute" && remote.plan.done==1 && remote.plan.total==3 &&
                    remote.plan.step==null && remote.agent=="codex" && remote.title==null && remote.activity.title==null &&
                    remote.projectName=="private" && remote.deviceLabel=="Linux","remote project without activity text or plan step");
                var cap=new Capsule();
                Checks.Check(cap.RowDetails(remote,400,11).Contains("远程 · Linux · gpt-7-nova-preview"),"remote model and paired label");
                cap.options.ShowModel=false;
                Checks.Check(!cap.RowDetails(remote,400,11).Contains("gpt"),"remote model switched off");
                cap.options.ShowModel=true;cap.LocalTitles=false;
                Checks.Check(cap.RowDetails(remote,400,11)=="远程","remote model and host privacy");
                Checks.Check(active.Rows(state.Current).Length==0,"plugin sessions take precedence");
                pulse.ReceiveFrame(frame);
                Checks.Check(state.Running==2,"local sync preserves remote jobs");
                var before=state.Current;
                using(File.Open(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
                    var held=RemoteSnapshot.Read(path,pulse.snapshot);
                    Checks.Check(held==pulse.snapshot,"exclusive lock preserves last valid snapshot");
                    pulse.ApplyPolled(pulse.remoteGeneration,pulse.snapshot,held);
                }
                Checks.Check(RemoteSnapshot.Read(path+".missing",active)==null,"missing snapshot clears even with cache");
                var unchanged=read(11,true,new object[]{job});
                pulse.ApplySnapshot(unchanged);
                Checks.Check(state.Current==before && pulse.snapshot==unchanged && pulse.latestSnapshotAt==11 &&
                    state.Running==2,"timestamp-only change advances cache without sync");
                var changed=read(11,true,new object[]{job});
                changed.activeSessions[0].model="provider/kimi-k3";
                pulse.ApplySnapshot(changed);
                Checks.Check(state.jobs.Single(s=>!s.Local).ModelLabel()=="kimi-k3","model-only change refreshes remote row");
                changed=read(11,true,new object[]{job});
                changed.activeSessions[0].model="provider/kimi-k3";
                changed.activeSessions[0].project="new project";
                pulse.ApplySnapshot(changed);
                Checks.Check(state.jobs.Single(s=>!s.Local).projectName=="new project","project-only snapshot change refreshes host child");
                var wait=read(11,true,new object[]{new {hostId="peer",sessionId="same",status="waiting",waitingKind="permission"}});
                pulse.ApplySnapshot(wait);
                Checks.Check(state.Waiting==1 && state.jobs[0].NeedsAuthorization && !state.jobs[0].HasApproval &&
                    state.VerifiedCardFor(state.jobs[0],11)==null,"remote wait without local approval access");
                pulse.ApplySnapshot(read(12,false,new object[]{job}));
                Checks.Check(state.jobs.Length==1 && pulse.activeToast==null,"offline removes rows without end alert");
                pulse.ApplySnapshot(active);
                pulse.ApplySnapshot(null);
                Checks.Check(state.Running==1 && pulse.activeToast==null,"unreadable snapshot never implies completion");
                pulse.ApplySnapshot(active);
                Checks.Check(state.Running==1 && pulse.snapshot==null,"rollback after damage cannot revive a job");
                pulse.ApplySnapshot(read(13,true,new object[]{job}));
                Checks.Check(state.Running==2,"new snapshot after rollback recovers");
                pulse.ApplySnapshot(read(14,true,new object[0]));
                Checks.Check(state.Running==1 && pulse.activeToast!=null && pulse.activeToast.Kind=="ended" &&
                    state.Finished==0,"online disappearance yields neutral alert without synthetic outcome");
                var ended=state.History.Single();
                Checks.Check(ended.Completion.outcome=="ended" && ended.Completion.Label=="已结束" &&
                    ended.Completion.Color=="9EA8B8" && !ended.TargetLocal && ended.agent=="codex" &&
                    cap.SourceLabel(ended)=="远程","neutral remote history with privacy");
                cap.LocalTitles=true;
                Checks.Check(cap.SourceLabel(ended)=="远程 · Linux" && pulse.NavigationUri(ended)=="kettu://session/peer/same",
                    "remote history label and host-scoped navigation");
                pulse.listUntil=100;
                pulse.Present(1,false);
                pulse.ui.doneExpanded=true;
                Checks.Draw(pulse.ui,1);
                for(int y=1;y<pulse.ui.CardHeight;y++){
                    var pt=new Point(80,y);
                    SessionRecord target;
                    pulse.ClickZone(pt,out target);
                    if(target==null || !target.Ended)continue;
                    pulse.PressAt(pt,1);pulse.ReleaseAt(pt);break;
                }
                Checks.Check(launched=="kettu://session/peer/same","remote history click opens paired session");
                pulse.listUntil=0;
                pulse.ApplySnapshot(active);
                Checks.Check(state.Running==1,"older active snapshot cannot undo completion");
                long now=NativeStdio.NowMs;
                frame.recentDone=new[]{new RecentDoneRecord{id="finished",sessionId="another",endedAt=now}};
                pulse.ReceiveFrame(frame);
                Checks.Check(state.Finished==1 && pulse.activeToast!=null && pulse.activeToast.Remote,"local finish preserves remote neutral hint");
                frame.bots=new[]{new BotInfo{id="b",sessionId="same"}};
                var approval=new ApprovalCard{id="a",token="t",sessionId="same",verifiedSession=true,expiresAt=now+60000};
                frame.approvals=new[]{approval};
                frame.sessions=new[]{local,new SessionRecord{id="same",hostId="peer",state="idle",updatedAt=5}};
                pulse.ReceiveFrame(frame);
                pulse.ApplySnapshot(read(15,true,new object[]{job}));
                Checks.Check(state.Running+state.Waiting==2 && state.VerifiedSessionFor(approval)==local &&
                    local.HasUniqueApproval && !state.jobs.Single(s=>!s.Local).HasApproval,"stale idle replaced and approval unique locally");
                Checks.Check(state.Groups.Bots.Single().MainTarget==local &&
                    new SessionGroups(new PulseSync{bots=frame.bots,sessions=new[]{remote}}).Bots.Single().MainTarget.Local,
                    "remote collision cannot capture local Bot main");
                Checks.Check(pulse.remoteDone.Count==0,"resumed remote session removes stale history");
                frame.settings.NotifyEnd=false;
                pulse.ApplySnapshot(read(16,true,new object[0]));
                Checks.Check(pulse.remoteDone.Count==1 && state.History.Length==2,"remote history independent of toast setting");
                pulse.ApplySnapshot(read(16,false,new object[]{job}));
                Checks.Check(pulse.remoteDone.Count==0 && state.History.All(h=>h.TargetLocal),"snapshot offline clears history without active rows");
                Checks.Check(pulse.NavigationUri(remote)==null,"snapshot offline blocks even a listed plugin row");
                long pendingGeneration=pulse.remoteGeneration;
                peer.online=false;
                pulse.ReceiveFrame(frame);
                Checks.Check(!pulse.remoteTimer.IsEnabled && pulse.NavigationUri(remote)==null && pulse.remoteRows.Length==0,
                    "plugin offline overrides snapshot and blocks URI");
                peer.online=true;
                frame.sessions=new[]{local};
                pulse.ReceiveFrame(frame);
                pulse.ApplyPolled(pendingGeneration,null,read(17,true,new object[]{job}));
                Checks.Check(pulse.snapshot==null && pulse.NavigationUri(remote)==null,"poll across disable and re-enable discarded");
                pulse.ApplySnapshot(read(17,true,new object[]{job}));
                pulse.ApplySnapshot(null);
                Checks.Check(pulse.remoteDone.Count==0,"missing snapshot does not fabricate history");
                pulse.ApplySnapshot(read(18,true,Enumerable.Range(0,12).Select(i=>(object)new {
                    hostId="peer",sessionId="remote"+i,status="running"}).ToArray()));
                pulse.ApplySnapshot(read(19,true,new object[0]));
                Checks.Check(pulse.remoteDone.Count==10 && state.History.Count(h=>!h.TargetLocal)==10,"ten remote history records maximum");
                peer.online=false;
                pulse.ReceiveFrame(frame);
                Checks.Check(state.History.All(h=>h.TargetLocal) && pulse.remoteDone.Count==0,"plugin peer offline clears history");
                peer.online=true;
                pulse.ReceiveFrame(frame);
                pulse.ApplySnapshot(read(20,true,new object[]{job}));
                pulse.ApplySnapshot(read(21,true,new object[0]));
                Checks.Check(pulse.remoteDone.Count==1,"reconnected peer can record a new departure");
                frame.approvals=new ApprovalCard[0];
                frame.settings.RemoteSessions=false;
                pulse.ReceiveFrame(frame);
                Checks.Check(!pulse.remoteTimer.IsEnabled && state.Running==1 && pulse.snapshot==null && pulse.remoteDone.Count==0,"disable clears snapshot and history");
                var cached=read(20,true,new object[]{job});
                var stamp=File.GetLastWriteTimeUtc(path);
                string replacement=path+".new";
                try{
                    File.WriteAllText(replacement,File.ReadAllText(path).Replace("execute","changed"));
                    File.SetLastWriteTimeUtc(replacement,stamp);
                    File.Replace(replacement,path,null);
                    Checks.Check(RemoteSnapshot.Read(path,cached).activeSessions.Single().phase=="changed","equal size and timestamp atomic replacement");
                }finally{File.Delete(replacement);}
                string link=path+".link";
                if(CreateSymbolicLink(link,path,2) || CreateSymbolicLink(link,path,0)){
                    try{Checks.Check(RemoteSnapshot.Read(link,null)==null,"file symlink rejected");}
                    finally{File.Delete(link);}
                }
                string dirLink=path+".dir";
                if(CreateSymbolicLink(dirLink,Path.GetDirectoryName(path),3) || CreateSymbolicLink(dirLink,Path.GetDirectoryName(path),1)){
                    try{Checks.Check(RemoteSnapshot.Read(Path.Combine(dirLink,Path.GetFileName(path)),null)==null,"directory symlink rejected");}
                    finally{Directory.Delete(dirLink);}
                }
                File.WriteAllText(path,json.Serialize(new {version=1,updatedAt=21,
                    hosts=Enumerable.Range(0,65).Select(i=>new {id="p"+i}).ToArray(),activeSessions=new object[0]}));
                Checks.Check(RemoteSnapshot.Read(path,null)==null,"snapshot host count bounded");
                foreach(string bad in new[]{"bad\nproject",new string('x',129)})
                    Checks.Check(read(21,true,new object[]{new {hostId="peer",sessionId="x",status="running",project=bad}})==null,
                        "invalid remote project rejected");
                Checks.Check(read(21,true,new object[]{new {hostId="peer",sessionId="x",status="running",model=new string('x',121)}})==null,
                    "oversize snapshot model rejected");
                Checks.Check(read(21,true,Enumerable.Repeat<object>(job,513).ToArray())==null &&
                    read(21,true,new object[]{new {hostId="peer",sessionId="x",status="running",agentId=new string('a',257)}})==null,
                    "oversized row count and abnormal fields rejected");
                File.WriteAllText(path,new string(' ',1048577));
                Checks.Check(RemoteSnapshot.Read(path,null)==null,"snapshot byte cap");
                File.WriteAllText(path,new string('[',32)+new string(']',32));
                Checks.Check(RemoteSnapshot.Read(path,null)==null,"deep JSON rejected");
                File.WriteAllText(path,"{");
                Checks.Check(RemoteSnapshot.Read(path,cached)==null,"malformed snapshot ignored");
                File.WriteAllText(path,"{\"version\":2,\"updatedAt\":1,\"hosts\":[],\"activeSessions\":[]}");
                Checks.Check(RemoteSnapshot.Read(path,null)==null,"unknown snapshot version ignored");
            }finally{pulse.Cleanup();File.Delete(path);}
        }
    }
    static void CheckDispatch(bool shutdown){
        string sync="{\"type\":\"sync\",\"protocol\":1,\"at\":1,\"settings\":{\"hideIdle\":false}}\n";
        string data=sync+(shutdown?"{\"type\":\"shutdown\"}\n":"");
        using(var channel=new NativeStdio(new MemoryStream(Encoding.UTF8.GetBytes(data)),new MemoryStream())){
            var window=new Pulse(channel,true);
            var loop=new DispatcherFrame();
            bool closed=false;
            var timeout=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
            timeout.Tick+=delegate{loop.Continue=false;};
            try{
                timeout.Start();
                window.StartNative(delegate{closed=true;loop.Continue=false;});
                Dispatcher.PushFrame(loop);
                Checks.Check(closed && window.options!=null && !window.options.HideIdle && !window.IsVisible &&
                    window.hwnd==IntPtr.Zero && !window.tray.Visible,"WPF dispatcher applies sync before "+(shutdown?"shutdown":"EOF"));
            }finally{timeout.Stop();window.Cleanup();}
        }
    }
    static void CheckNavigation(){
        const string prefix="kettu://session/";
        foreach(string bad in new[]{""," x","x ",".","a..b","a/b","a\\b","a\nb","a\u007fb","\uFEFFx","\uD800"}){
            Checks.Check(SessionUri(new SessionRecord{id=bad})==null &&
                SessionUri(new SessionRecord{id="ok",hostId=bad})==null,"reject invalid navigation segments");
        }
        Checks.Check(SessionUri(new SessionRecord{id=new string('x',200),hostId=new string('y',128)})!=null &&
            SessionUri(new SessionRecord{id=new string('x',201)})==null &&
            SessionUri(new SessionRecord{id="ok",hostId=new string('y',129)})==null &&
            SessionUri(new SessionRecord{id="ok",hostIsSelf=false})==null,"strict link lengths and remote host required");
        var launches=new List<string>();
        int fallback=0;
        bool fail=false;
        using(var transport=new NativeStdio(Stream.Null,Stream.Null)){
            var window=new Pulse(transport,true,uri=>{
                if(fail)throw new System.ComponentModel.Win32Exception();
                launches.Add(uri);
            },()=>fallback++);
            try{
                var cap=window.ui;
                window.options=cap.options;
                var local=new SessionRecord{id="a b?#%中文",hostId="self-id",hostIsSelf=true,state="running"};
                cap.job=local;cap.expanded=true;cap.active=1;
                Action draw=()=>{Checks.Draw(cap,1);};
                Action<Point> click=pt=>{window.PressAt(pt,1);window.ReleaseAt(pt);};
                Func<int,Point> point=i=>new Point(90,cap.RowRect(i).Top+12);
                draw();
                var title=point(0);
                window.PressAt(title,1);
                Checks.Check(launches.Count==0,"mouse down never launches");
                window.ReleaseAt(title);
                window.PressAt(title,2);window.ReleaseAt(title);
                Checks.Check(launches.Single()==prefix+"a%20b%3F%23%25%E4%B8%AD%E6%96%87","encoded single local URI, double click opens once");
                cap.demo=true;draw();click(point(0));cap.demo=false;
                var remote=new SessionRecord{id="remote#1",hostId="pc 2?",state="running"};
                window.state.Next(new PulseSync{sessions=new[]{remote},hosts=new[]{new HostInfo{id="pc 2?",online=true}}},0,1);
                cap.others=new[]{remote};draw();
                click(point(1));
                Checks.Check(launches.Count==2 && launches.Last()==prefix+"pc%202%3F/remote%231","ordinary remote link and demo isolation");
                var first=point(0);
                window.PressAt(first,1);
                cap.job=remote;cap.others[0]=local;draw();window.ReleaseAt(first);
                window.PressAt(first,1);remote.hostId="other";window.ReleaseAt(first);
                window.PressAt(first,1);window.ReleaseAt(new Point(cap.RightX-5,20));
                window.PressAt(first,1);cap.approvalOpen=true;window.ReleaseAt(first);
                cap.approvalOpen=false;
                window.PressAt(first,1);remote.hostIsSelf=true;window.ReleaseAt(first);remote.hostIsSelf=false;
                Checks.Check(launches.Count==2 && fallback==0,"refresh, host change, collapse and approval conflicts cancel click");
                remote.id="bad/path";click(first);
                remote.id="ok";fail=true;click(first);fail=false;
                Checks.Check(launches.Count==2 && fallback==2,"invalid target and simulated dispatch failure open app only");
                cap.others=Enumerable.Range(1,16).Select(i=>new SessionRecord{id="row"+i,state="running"}).ToArray();
                draw();cap.ScrollBy(10000);draw();click(point(16));
                Checks.Check(launches.Last()==prefix+"row16","scrolled compact row target");
                var main=new SessionRecord{id="main",botId="dev",origin="bot_main",hostId="peer",state="running"};
                var work=new SessionRecord{id="work",botId="dev",origin="bot_work",hostId="peer",state="running"};
                main.hostIsSelf=work.hostIsSelf=true;
                window.state.Next(new PulseSync{sessions=new[]{main,work},hosts=new[]{new HostInfo{id="peer",isSelf=true,online=true}}},0,1);
                var bot=new BotInfo{id="dev",sessionId="main",name="Dev"};
                cap.groups=new SessionGroups(new PulseSync{bots=new[]{bot},sessions=new[]{work,main}});
                cap.job=work;cap.others=new[]{main};draw();
                click(new Point(85,60));click(point(0));
                Checks.Check(launches.Count==5 && launches[3]==prefix+"main" && launches[4]==prefix+"work",
                    "Bot main text and child row route independently");
                var arrow=new Point(cap.RightX-4,60);
                click(arrow);draw();
                Checks.Check(cap.collapsedBots.Contains("dev") && launches.Count==5,"Bot arrow only folds");
                click(arrow);draw();
                bot.sessionId=null;
                cap.groups=new SessionGroups(new PulseSync{bots=new[]{bot},sessions=new[]{work,main}});
                draw();click(new Point(85,60));
                Checks.Check(launches.Count==5 && fallback==2,"no Bot id substitution");
                main.hostIsSelf=work.hostIsSelf=false;
                window.state.Next(new PulseSync{sessions=new[]{main,work},hosts=new[]{new HostInfo{id="peer",online=true}}},0,1);
                cap.groups=new SessionGroups(new PulseSync{bots=new[]{bot},sessions=new[]{work,main}});
                draw();click(new Point(85,60));draw();
                Checks.Check(cap.VisibleRowCount==0 && launches.Count==5 && !cap.collapsedBots.Contains("dev"),
                    "remote Bot sessions fold under their own host without launching a local Bot");
                click(new Point(85,60));draw();
                cap.groups=null;cap.job=work;cap.others=Empty;
                work.waiting=true;work.waitingKind="permission";draw();
                var wait=cap.WaitActionRect(0);
                var action=new Point(wait.Left+4,wait.Top+5);
                window.PressAt(point(0),1);window.ReleaseAt(action);
                click(action);
                Checks.Check(launches.Count==6 && launches.Last()==prefix+"peer/work" && fallback==2 &&
                    window.approvalOpen && window.waitFeedbackRow==work,
                    "wait button without verified card navigates directly to row session with visible feedback and cancels row drag");
                window.CloseApproval(true);
                work.id="bad/wait";draw();
                click(action);
                Checks.Check(launches.Count==6 && fallback==3 && window.approvalOpen &&
                    window.waitFeedbackOutcome==WaitNavOutcome.OpenedAppFallback,
                    "wait button with invalid URI falls back to app and keeps feedback visible");
                window.CloseApproval(true);
                work.id="work";
                var state=new MonitorState();
                var history=Enumerable.Range(0,12).Select(i=>new RecentDoneRecord{id="turn"+i,sessionId="s"+i,
                    hostId=i==0?"self-id":"peer",endedAt=100000-i,outcome="end_turn"}).ToArray();
                state.Next(new PulseSync{recentDone=history,hosts=new[]{new HostInfo{id="self-id",isSelf=true}}},0,100000);
                window.state.Next(new PulseSync{sessions=history.Skip(1).Select(h=>new SessionRecord{id=h.sessionId,hostId="peer"}).ToArray(),
                    hosts=new[]{new HostInfo{id="peer",online=true}}},0,1);
                cap.active=0;cap.waiting=0;
                cap.job=state.History[0];cap.others=state.OtherRows(true);draw();
                click(point(0));click(point(1));
                Checks.Check(launches[6]==prefix+"s0" && launches[7]==prefix+"peer/s1","history uses original local and remote session ids");
                var second=point(1);
                window.PressAt(second,1);history[1].sessionId="different";window.ReleaseAt(second);
                history[1].sessionId=null;click(second);
                Checks.Check(launches.Count==8 && fallback==4,"changed historical identity cancels and missing session never uses turn id");
                click(new Point(70,cap.FooterTop-26));draw();cap.ScrollBy(10000);draw();click(point(11));
                Checks.Check(launches.Count==9 && launches.Last()==prefix+"peer/s11","older history scroll target");
                var backBtn=cap.ReturnRecentRect;
                Checks.Check(!backBtn.IsEmpty && backBtn.Right<cap.CollapseButtonRect.Left-40 &&
                    !cap.HitDoneToggle(new Point(70,cap.FooterTop-26)),"fixed header ReturnRecent replaces bottom collapse");
                click(new Point(backBtn.Left+10,backBtn.Top+10));draw();
                Checks.Check(!cap.doneExpanded && cap.scrollOffset==0 && cap.VisibleRowCount==3 && cap.expanded &&
                    launches.Count==9,"ReturnRecent collapses older history to top without launching or closing capsule");
                cap.active=1;cap.job=local;cap.others=Empty;cap.recentDone=history;cap.doneExpanded=true;
                draw();cap.ScrollBy(10000);draw();
                click(new Point(80,cap.FooterTop-Capsule.BottomPad-16));
                Checks.Check(launches.Count==10 && launches.Last()==prefix+"peer/s11","expanded bottom history uses scrolled row");
                click(new Point(cap.RightX-10,cap.FooterTop+20));
                Checks.Check(fallback==5 && launches.Count==10 && !window.IsVisible && window.hwnd==IntPtr.Zero,
                    "footer opens app only, no live window");
                cap.expanded=false;draw();click(new Point(30,15));
                Checks.Check(window.explicitPinned && launches.Count==10,"collapsed click pins without navigation");
                cap.expanded=true;cap.doneExpanded=false;cap.approvalCount=1;draw();
                var summary=cap.ApprovalButtonRect;
                click(new Point(summary.Left+6,summary.Top+6));
                Checks.Check(window.approvalOpen && launches.Count==10 && fallback==5,"approval header opens drawer only");
                window.CloseApproval(false);
                cap.approvalCount=0;cap.recentDone=new RecentDoneRecord[0];
                bot.sessionId="main";work.waiting=false;work.waitingKind=null;work.hostId="local";work.hostIsSelf=true;
                cap.groups=new SessionGroups(new PulseSync{bots=new[]{bot},sessions=new[]{work}});
                cap.job=work;draw();click(new Point(85,60));
                Checks.Check(launches.Last()==prefix+"main","WorkspaceBot session id works without listed local main");
                work.hostId="peer";work.hostIsSelf=false;
                cap.groups=new SessionGroups(new PulseSync{bots=new[]{bot},sessions=new[]{work,remote}});
                cap.others=new[]{remote};draw();click(point(0));
                Checks.Check(launches.Count==11 && fallback==6,"unresolved remote Bot host falls back to app only");
            }finally{window.Cleanup();}
        }
    }
    void CheckIdleWake(List<string> launches){
        var d=new Desktop.Display{work=new Drawing.Rectangle(-1920,-60,1920,1020),dpi=144};
        foreach(string align in new[]{"left","center","right"})foreach(bool lower in new[]{false,true}){
            var r=Desktop.IdleEdge(d,252,32,1,align,lower);
            Checks.Check(r.Width==378 && r.Height==60 && r.X==(align=="left"?-1896:align=="right"?-402:-1149) &&
                r.Y==(lower?900:-60) && !r.Contains(r.Right,r.Top) && !r.Contains(r.Left,r.Bottom),
                "idle edge 150% work area "+align+" bottom="+lower);
        }
        long at=NativeStdio.NowMs;
        var json=new JavaScriptSerializer();
        var frame=PulseSync.Parse(json,(Map)json.DeserializeObject(
            "{\"at\":1,\"settings\":{\"idleHoverWake\":false,\"hoverExpand\":false,\"notifyEnd\":false,\"showTitles\":false}}"));
        ApplySync(frame);
        Checks.Check(new PulseOptions().IdleHoverWake && !options.IdleHoverWake,"idle wake default and native opt out");
        options.IdleHoverWake=true;
        Checks.Check(!IdleEligible(0,d),"no history no wake");
        frame.hosts=new[]{new HostInfo{id="peer",online=true}};
        frame.sessions=new[]{new SessionRecord{id="real",hostId="peer",state="idle"}};
        frame.recentDone=new[]{new RecentDoneRecord{id="turn",sessionId="real",hostId="peer",endedAt=at-60000,outcome="end_turn"}};
        ApplySync(frame);
        options.IdleHoverWake=false;
        Checks.Check(!IdleEligible(0,d),"disabled edge with history");
        options.IdleHoverWake=true;options.ShowSessions=false;
        Checks.Check(!IdleEligible(0,d),"list disabled suppresses edge");
        options.ShowSessions=true;options.HideIdle=false;
        Checks.Check(!IdleEligible(0,d),"visible idle retains normal hover");
        options.HideIdle=true;onlyAlerts=true;
        Checks.Check(!IdleEligible(0,d),"only alerts suppresses edge");
        onlyAlerts=false;approvalOpen=true;
        Checks.Check(!IdleEligible(0,d),"approval has priority over edge");
        approvalOpen=false;options.HideFullscreen=true;d.fullscreen=true;
        Checks.Check(!IdleEligible(0,d),"fullscreen hiding suppresses edge");
        d.fullscreen=false;
        var edge=new Drawing.Point(-960,-60);
        var away=new Drawing.Point(-960,500);
        var card=new Drawing.Rectangle(-1257,-48,594,200);
        Action<double,Drawing.Point> sample=(t,p)=>StepIdle(t,d,p,false,false,()=>false);
        Action<double> dwell=t=>{sample(t,edge);sample(t+.11,edge);sample(t+.22,edge);};
        Checks.Check(!Present(0,false,at) && mousePassThrough && !interactiveFocused,"idle hidden and passive");
        sample(0,edge);sample(.1,away);sample(.2,edge);sample(.31,edge);
        Checks.Check(!idleAwake && idleSince==.2,"pass through resets dwell");
        sample(.42,new Drawing.Point(-900,-60));
        Checks.Check(!idleAwake,"lateral movement restarts dwell");
        StepIdle(.5,d,edge,false,false,()=>true);
        dwell(.6);
        Checks.Check(!idleAwake && idleBlocked,"drag or key blocks until exit");
        sample(.9,away);dwell(1);
        Checks.Check(Present(1.22,false,at) && ui.expanded && ui.HistoryOnly && !ui.TitlesVisible &&
            !mousePassThrough && !interactiveFocused && !options.HoverExpand,"independent private history wake");
        Checks.Draw(ui,1);
        StepHover(1.3,edge,1300,card);
        StepHover(1.8,new Drawing.Point(-960,-50),1800,card);
        Checks.Check(hover && outsideSince<0,"edge to card gap retains hover");
        StepHover(2,away,2000,card);StepHover(2.39,away,2390,card);
        Checks.Check(idleAwake && Present(2.39,false,at),"idle leave grace");
        StepHover(2.41,away,2410,card);
        Checks.Check(!idleAwake && !Present(2.41,false,at),"idle leave hides after 400ms");
        dwell(3);Present(3.22,false,at);
        HandleKey(System.Windows.Input.Key.Escape);dwell(4);
        Checks.Check(!idleAwake && !Present(4.22,false,at),"escape prevents stationary reopen");
        sample(5,away);dwell(5.1);Present(5.32,false,at);
        TogglePin();StepHover(6,away,6000,card);StepHover(7,away,7000,card);
        Checks.Check(Present(7,false,at) && ui.explicitPinned && ui.HistoryOnly,"pinned wake stays open");
        TogglePin();dwell(8);
        Checks.Check(!idleAwake && !Present(8.22,false,at),"manual collapse requires exit");
        sample(9,away);dwell(9.1);Present(9.32,false,at);
        options.IdleHoverWake=false;
        StepIdle(9.4,d,edge,true,false,()=>false);
        Checks.Check(!idleAwake && !Present(9.4,false,at),"live disable ends idle hover");
        options.IdleHoverWake=true;
        sample(10,edge);sample(10.1,edge);
        d.dpi=96;sample(10.21,edge);
        Checks.Check(!idleAwake && idleSince==10.21,"DPI change restarts edge dwell");
        bottom=true;edge.Y=d.work.Bottom-1;
        sample(10.32,edge);sample(10.43,edge);
        Checks.Check(!idleAwake && idleEdge.Height==40,"switch to bottom resets edge dwell");
        sample(10.54,edge);
        card.Y=d.work.Bottom-card.Height-8;
        Checks.Check(Present(10.54,false,at) && ui.HistoryOnly,"bottom edge wake");
        StepHover(10.6,new Drawing.Point(edge.X,edge.Y-6),10600,card);
        Checks.Check(hover && outsideSince<0,"bottom gap retains hover");
        Checks.Draw(ui,1);
        var row=new Point(90,ui.RowRect(0).Top+12);
        PressAt(row,1);ReleaseAt(row);
        Checks.Check(launches.SequenceEqual(new[]{"kettu://session/peer/real"}) && !IsVisible,"idle history simulated remote click");
        navigationUntil=0;
        frame.sessions=new[]{new SessionRecord{id="new",state="running"}};
        ApplySync(frame);
        StepIdle(11,d,edge,true,false,()=>false);
        Checks.Check(!idleAwake && Present(11,false,at) && !ui.expanded && ui.job.id=="new",
            "active session resumes normal presentation without stale edge hover");
    }
    static void CheckRefreshPath(PulseMode mode){
        using(var input=new NativeStdio(Stream.Null,Stream.Null)){
            var f=new FrameSample{now=NativeStdio.NowMs,
                display=new Desktop.Display{work=new Drawing.Rectangle(-1920,30,1920,1000),dpi=144},
                bounds=new Drawing.Rectangle(-1149,42,378,48)};
            var edge=new Drawing.Point(-960,30);
            var away=new Drawing.Point(-960,500);
            var calls=new List<string>();
            Action<string> record=uri=>{
                calls.Add(uri);
            };
            var w=new Pulse(input,true,uri=>{
                record(uri);
                if(uri.EndsWith("/fail"))throw new InvalidOperationException();
            },()=>{
                Checks.Check(!f.visible,mode+" entire window hidden before fallback");
                record("fallback");
            });
            try{
                w.simulatedFrame=f;
                long at=f.now;
                Action<double,Drawing.Point> tick=(t,p)=>{
                    f.time=t;f.now=at+(long)(1000*t);f.cursor=p;w.Refresh();
                };
                var frame=new PulseSync{settings=new PulseOptions{CapsuleMode=mode.ToString().ToLowerInvariant(),CollapseSeconds=3},
                    sessions=new[]{new SessionRecord{id="live",state="running"}},
                    recentDone=new[]{new RecentDoneRecord{id="turn",sessionId="history",hostId="peer",endedAt=at,outcome="end_turn",restored=true}}};
                var empty=new PulseSync();
                w.ApplySync(empty);tick(0,edge);tick(.21,edge);
                Checks.Check(!f.visible && w.idleSince<0,mode+" no empty popup");
                frame.settings.HoverExpand=false;
                w.ApplySync(frame);
                tick(.25,edge);tick(.5,edge);
                Checks.Check(f.visible && !w.ui.expanded && !w.hover,mode+" disabled active edge");
                frame.settings.HoverExpand=true;
                tick(.55,away);
                Checks.Check(f.visible && !w.ui.expanded && w.state.Finished==0,mode+" restored history silent with active capsule");
                tick(.6,edge);tick(.63,away);tick(.66,edge);
                f.held=true;tick(.69,edge);f.held=false;tick(.79,edge);
                Checks.Check(!w.ui.expanded,mode+" quick pass and held input do not expand");
                tick(.8,away);tick(.9,edge);tick(1.01,edge);tick(1.12,edge);
                Checks.Check(w.ui.expanded && f.visible && !w.interactiveFocused,mode+" active expands across gap without focus");
                w.OnFocusLost();tick(1.6,edge);
                Checks.Check(w.ui.expanded && w.pointerInside,mode+" no flicker at top edge");
                w.ui.doneExpanded=true;
                Checks.Draw(w.ui,1);
                var liveRow=new Point(80,w.ui.RowRect(0).Top+12);
                w.PressAt(liveRow,1);w.ReleaseAt(liveRow);
                w.OnFocusLost();tick(1.65,edge);
                Checks.Check(f.visible && w.ui.expanded && w.ui.doneExpanded && w.navigationUntil==0 &&
                    calls.SequenceEqual(new[]{"kettu://session/live"}),
                    mode+" confirmed active session stays expanded with history open and no focus flicker");
                Checks.Draw(w.ui,1);
                var history=new Point(80,w.ui.FooterTop-Capsule.BottomPad-16);
                w.PressAt(history,1);w.ReleaseAt(history);
                Checks.Check(!f.visible && w.mousePassThrough && calls.SequenceEqual(new[]{"kettu://session/live","fallback"}),
                    mode+" unconfirmed remote history opens app without URI");
                tick(4.64,edge);
                Checks.Check(!f.visible,mode+" navigation suppression covers 2.99 seconds");
                tick(4.66,edge);tick(4.77,edge);tick(5.05,edge);
                Checks.Check(f.visible && !w.ui.expanded,mode+" compact restored without stationary reopen");
                tick(5.1,away);tick(5.2,edge);tick(5.42,edge);
                Checks.Check(w.ui.expanded,mode+" reentry enables hover again");
                w.StepHover(5.43,away,5430,f.bounds,buttonsDown:true,outsideClick:true);
                Checks.Check(!w.ui.expanded,mode+" unpinned outside click still collapses");
                w.listUntil=6;tick(5.431,away);
                Checks.Check(w.ui.expanded,mode+" temporary list opens before global Escape");
                f.escapeDown=true;tick(5.432,away);
                Checks.Check(!w.ui.expanded && w.listUntil==0,mode+" global Escape closes temporary list");
                f.escapeDown=false;
                w.TogglePin();tick(5.44,edge);
                Checks.Check(w.HandleKey(System.Windows.Input.Key.Escape) && w.explicitPinned && w.ui.expanded &&
                    w.openerMode==OpenerMode.Pinned,mode+" window Escape preserves pin");
                w.OnFocusLost();tick(5.45,away);
                Checks.Check(w.explicitPinned && w.ui.expanded && w.ui.explicitPinned && !w.interactiveFocused &&
                    w.openerMode==OpenerMode.Pinned,mode+" focus loss releases focus without unpinning");
                f.escapeDown=true;tick(5.451,away);
                Checks.Check(w.lastEscDown && w.explicitPinned && w.ui.expanded && w.ui.explicitPinned &&
                    w.openerMode==OpenerMode.Pinned,mode+" global Escape after focus loss preserves pin");
                f.escapeDown=false;tick(5.452,away);
                w.StepHover(5.46,away,5460,f.bounds,buttonsDown:true,outsideClick:true);
                tick(5.47,away);
                Checks.Check(w.explicitPinned && w.ui.expanded && w.openerMode==OpenerMode.Pinned,
                    mode+" pinned outside click stays expanded");
                Checks.Draw(w.ui,1);
                var collapse=w.ui.CollapseButtonRect;
                var caret=new Point(collapse.Left+collapse.Width/2,collapse.Top+collapse.Height/2);
                w.PressAt(caret,1);w.ReleaseAt(caret);
                tick(5.5,away);tick(5.95,away);
                Checks.Check(!w.ui.expanded && !w.explicitPinned && !w.ui.explicitPinned,
                    mode+" collapse button clears pin");
                w.TogglePin();tick(5.96,away);
                w.DodgeNow(5.96,10);tick(5.97,away);
                Checks.Check(!w.explicitPinned && !w.ui.expanded,mode+" dodge clears pin");
                w.TogglePin();tick(5.98,away);
                frame.settings.HideFullscreen=true;f.display.fullscreen=true;tick(5.99,away);
                Checks.Check(!f.visible && !w.explicitPinned && !w.ui.explicitPinned && !w.ui.expanded,
                    mode+" fullscreen hide clears pin");
                f.display.fullscreen=false;
                var confirmedHistory=Enumerable.Range(0,12).Select(i=>new RecentDoneRecord{
                    id="h"+i,sessionId="local-"+i,hostId="self-id",endedAt=at+5000-i*1000,outcome="end_turn",restored=true
                }).ToArray();
                var syncedReady=Enumerable.Range(0,12).Select(i=>new SessionRecord{
                    id="local-"+i,hostId="self-id",hostIsSelf=true,state="ready"
                }).ToArray();
                var historyFrame=new PulseSync{
                    settings=new PulseOptions{CapsuleMode=mode.ToString().ToLowerInvariant(),CollapseSeconds=3,HoverExpand=false},
                    hosts=new[]{new HostInfo{id="self-id",isSelf=true,online=true},new HostInfo{id="peer",online=false}},
                    sessions=syncedReady,
                    recentDone=confirmedHistory
                };
                w.ApplySync(historyFrame);
                tick(6.0,away);
                Checks.Check(!f.visible,mode+" restored confirmed history starts hidden");
                var oldPill=new Drawing.Point(-960,70);
                tick(6.05,oldPill);tick(6.16,oldPill);tick(6.27,oldPill);
                Checks.Check(f.visible && w.ui.HistoryOnly && w.ui.expanded,mode+" idle wake opens confirmed history");
                w.TogglePin();
                Checks.Check(w.explicitPinned && w.interactiveFocused,mode+" pinned history acquires focus");
                Checks.Draw(w.ui,1);
                var morePt=new Point(70,w.ui.FooterTop-26);
                w.PressAt(morePt,1);w.ReleaseAt(morePt);
                Checks.Draw(w.ui,1);
                w.ui.ScrollBy(10000);
                Checks.Draw(w.ui,1);
                double savedScroll=w.ui.scrollOffset;
                Checks.Check(w.ui.doneExpanded && savedScroll>0,mode+" expanded history scrolled before click");
                var row11=w.ui.RowRect(11);
                var target11=new Point(80,row11.Top+12);
                w.PressAt(target11,1);w.ReleaseAt(target11);
                w.OnFocusLost();
                tick(6.35,oldPill);
                w.ApplySync(historyFrame);
                tick(6.40,oldPill);
                Checks.Check(f.visible && w.ui.expanded && w.explicitPinned && w.ui.explicitPinned && !w.interactiveFocused &&
                    w.openerMode==OpenerMode.Pinned && !w.navHoverRetain &&
                    w.ui.doneExpanded && Math.Abs(w.ui.scrollOffset-savedScroll)<0.5 &&
                    calls.Last()=="kettu://session/local-11",
                    mode+" confirmed history switch keeps expanded, scroll and older state across focus loss and sync");
                var backRect=w.ui.ReturnRecentRect;
                var backPt=new Point(backRect.Left+12,backRect.Top+12);
                w.PressAt(backPt,1);w.ReleaseAt(backPt);
                tick(6.45,oldPill);
                Checks.Check(f.visible && w.ui.expanded && !w.ui.doneExpanded && w.ui.scrollOffset==0 &&
                    w.ui.VisibleRowCount==3,mode+" ReturnRecent resets scroll and older state while staying open");
                tick(6.5,away);tick(6.95,away);
                Checks.Check(f.visible && w.ui.expanded && w.explicitPinned,
                    mode+" pinned session switch survives pointer leave grace");
                w.TogglePin();tick(6.96,away);
                Checks.Check(!f.visible && !w.ui.expanded && !w.explicitPinned && !w.ui.explicitPinned,
                    mode+" unchecking pin collapses history");
                // Unconfirmed remote offline target still avoids
                var offlineRemote=new SessionRecord{id="r1",hostId="peer",hostIsSelf=false,state="ready"};
                historyFrame.sessions=syncedReady.Concat(new[]{offlineRemote}).ToArray();
                w.ApplySync(historyFrame);
                Checks.Check(!w.state.IsConfirmedTarget(offlineRemote),mode+" offline remote host is not confirmed");
                historyFrame.hosts[1].online=true;
                w.ApplySync(historyFrame);
                Checks.Check(w.state.IsConfirmedTarget(offlineRemote),mode+" online listed remote session is confirmed");
                // Fresh completion reminder + invalid / failing / approval preemption paths
                frame.sessions=new SessionRecord[0];
                var recent=frame.recentDone[0];
                recent.restored=false;recent.endedAt=at+7000;
                w.ApplySync(frame);tick(7.0,away);
                Checks.Check(f.visible && w.ui.ended && !w.ui.expanded,mode+" fresh completion reminder");
                tick(10.1,away);
                Checks.Check(!f.visible && w.ui.job==null && w.mousePassThrough,mode+" timeout really resets hidden frame");
                frame.settings.IdleHoverWake=false;
                tick(10.13,oldPill);tick(10.35,oldPill);
                Checks.Check(!f.visible && w.idleSince<0,mode+" disabled hidden edge");
                frame.settings.IdleHoverWake=true;
                tick(10.36,oldPill);tick(10.47,oldPill);tick(10.58,oldPill);
                Checks.Check(f.visible && w.ui.HistoryOnly && w.ui.expanded && !w.interactiveFocused,
                    mode+" hidden to shown on former pill via dispatcher path");
                w.OnFocusLost();tick(10.59,away);tick(11.0,away);
                Checks.Check(!f.visible,mode+" idle history hides on leave");
                tick(11.01,edge);tick(11.11,edge);tick(11.23,edge);
                recent.sessionId="invalid/path";
                int beforeInvalid=calls.Count;
                w.NavigateSession(w.ui.job);
                Checks.Check(!f.visible && calls.Count==beforeInvalid+1 && calls.Last()=="fallback",mode+" invalid history fallback unobscured");
                tick(14.24,away);tick(14.3,edge);tick(14.41,edge);tick(14.52,edge);
                recent.sessionId="fail";
                frame.hosts=new[]{new HostInfo{id="peer",online=true}};
                frame.sessions=new[]{new SessionRecord{id="fail",hostId="peer",hostIsSelf=false,state="ready"}};
                w.ApplySync(frame);
                int beforeFail=calls.Count;
                w.NavigateSession(w.ui.job);
                Checks.Check(!f.visible && calls.Last()=="fallback" && calls.Count==beforeFail+2,mode+" launch exception on confirmed target hides before fallback");
                frame.sessions=new SessionRecord[0];
                frame.approvals=new[]{new ApprovalCard{id="id",token="token",command="test",paths=new string[0],expiresAt=at+60000}};
                w.ApplySync(frame);tick(14.6,edge);
                Checks.Check(f.visible && w.approvalOpen && w.ui.approvalOpen && w.PendingApprovalCount()==1,
                    mode+" approval preempts navigation without answering");
            }finally{w.Cleanup();}
        }
    }
    static void CheckHiddenTimer(){
        Checks.Check(AnyButtonDown(k=>k==VK_LBUTTON) && AnyButtonDown(k=>k==0x12) &&
            AnyButtonDown(k=>k==0x41) && !AnyButtonDown(k=>k==0x16 || k==0xE7),
            "held mouse, modifier and letter block dwell, IME state alone does not");
        using(var input=new NativeStdio(Stream.Null,Stream.Null)){
            var w=new Pulse(input,true);
            long at=NativeStdio.NowMs;
            var away=new Drawing.Point(-700,520);
            var edge=new Drawing.Point(-700,24);
            var f=new FrameSample{now=at,cursor=away,display=new Desktop.Display{
                work=new Drawing.Rectangle(-1400,24,1400,900),dpi=120},bounds=new Drawing.Rectangle(-858,34,316,40)};
            w.simulatedFrame=f;
            var options=new PulseOptions{CollapseSeconds=3,HoverExpand=false};
            w.ApplySync(new PulseSync{settings=options,sessions=new[]{new SessionRecord{id="only",state="running"}}});
            var loop=new DispatcherFrame();
            var timeout=new DispatcherTimer{Interval=TimeSpan.FromSeconds(6)};
            timeout.Tick+=delegate{loop.Continue=false;};
            int ticks=0,clean=0;
            bool running=false,ended=false,blocked=false,started=false,opened=false,closed=false,again=false;
            // Observe the production Tick handler after it has run. Only the next input and clock
            // are simulated. No calls to StepIdle, Present or Refresh from this test.
            w.timer.Tick+=delegate{
                ticks++;
                if(!f.visible && w.ui.job==null && !w.hover && !w.pointerInside && !w.ui.expanded &&
                    w.mousePassThrough && w.timer.IsEnabled && w.state.History.Length==1)clean++;
                switch(ticks){
                    case 1:
                        running=f.visible && w.state.Running==1;
                        w.ApplySync(new PulseSync{settings=options,recentDone=new[]{new RecentDoneRecord{
                            id="event",sessionId="only",endedAt=at,outcome="end_turn"}}});
                        break;
                    case 2:
                        ended=f.visible && w.ui.ended;
                        f.time=3.1;
                        break;
                    case 6:f.cursor=edge;f.held=true;break;
                    case 7:f.held=false;break;
                    case 8:blocked=w.idleBlocked && !f.visible;f.cursor=away;break;
                    case 9:f.cursor=edge;break;
                    case 10:started=w.idleSince>=0 && !f.visible && w.timer.Interval.TotalMilliseconds==40;break;
                    case 16:
                        opened=f.visible && w.ui.HistoryOnly && w.ui.expanded && !w.interactiveFocused;
                        w.HandleKey(System.Windows.Input.Key.Escape);
                        break;
                    case 19:
                        closed=!f.visible && w.idleBlocked;
                        f.cursor=away;
                        break;
                    case 20:f.cursor=edge;break;
                    case 21:f.time+=.3;break; // one delayed hidden tick
                    case 22:
                        again=f.visible && w.ui.expanded && w.ui.HistoryOnly;
                        loop.Continue=false;
                        break;
                }
                f.time+=w.timer.Interval.TotalSeconds;
                f.now=at+(long)(1000*f.time);
            };
            try{
                timeout.Start();w.timer.Start();Dispatcher.PushFrame(loop);
                Checks.Check(ticks==22 && running && ended && clean>=12 && !w.IsVisible && w.hwnd==IntPtr.Zero,
                    "real DispatcherTimer survives completion and repeated hidden cleanup without native window");
                Checks.Check(blocked && started && opened,"hidden timer rearms after drag exit and opens original edge");
                Checks.Check(closed && again,"Escape latch survives hidden cleanup and delayed stationary reentry wakes");
            }finally{timeout.Stop();w.Cleanup();}
        }
    }
    int IdlePaintedPixels(){
        var box=(System.Windows.Controls.Viewbox)Content;
        var size=new Size(CanvasW,CanvasH);
        box.Measure(size);box.Arrange(new Rect(size));box.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)CanvasW,(int)CanvasH,96,96,PixelFormats.Pbgra32);
        bmp.Render(box);
        var pixels=new int[bmp.PixelWidth*bmp.PixelHeight];
        bmp.CopyPixels(pixels,bmp.PixelWidth*4,0);
        return pixels.Count(p=>p!=0);
    }
    static void CheckIdleMotion(bool lower){
        using(var input=new NativeStdio(Stream.Null,Stream.Null)){
            var w=new Pulse(input,true,uri=>{});
            try{
                long at=NativeStdio.NowMs;
                var f=new FrameSample{display=new Desktop.Display{work=new Drawing.Rectangle(0,0,1600,900),dpi=96},
                    bounds=new Drawing.Rectangle(602,lower?692:8,396,200)};
                w.simulatedFrame=f;
                var cap=w.ui;
                cap.canvasMode=true;
                w.root.Width=cap.Width=CanvasW;w.root.Height=cap.Height=CanvasH;
                var cfg=new PulseOptions{Bottom=lower,HideFullscreen=true,Opacity=70,ShowTitles=false,
                    CapsuleMode=lower?"minimal":"classic"};
                var frame=new PulseSync{settings=cfg,recentDone=new[]{new RecentDoneRecord{
                    id="turn",sessionId="one",hostId="local",outcome="end_turn",endedAt=at-60000}}};
                w.ApplySync(frame);
                string side=lower?"bottom":"top";
                Action<double,bool> tick=(t,edge)=>{
                    f.time=t;f.now=at+(long)(1000*t);
                    f.cursor=edge?new Drawing.Point(800,lower?899:0):new Drawing.Point(50,450);
                    w.Refresh();
                };
                Action<double> wake=t=>{tick(t,true);tick(t+.11,true);tick(t+.22,true);};
                wake(0);
                Checks.Check(f.visible && w.idleDirection==1 && w.mousePassThrough && w.root.Opacity==0 &&
                    w.IdlePaintedPixels()==0 && w.shift.Y*(lower?1:-1)>0,side+" invisible first frame and mirrored slide");
                tick(.26,true);
                int pill=w.IdlePaintedPixels();
                Checks.Check(pill>0 && w.scale.ScaleX<1 && w.root.Opacity<1 && cap.morphTargetAlpha==0 &&
                    cap.morphCurH==cap.CompactH,side+" pill before content");
                tick(.38,true);
                Checks.Check(cap.morphTargetAlpha>0 && cap.morphTargetAlpha<1 && w.IdlePaintedPixels()>pill,
                    side+" expanding clipped list fades in");
                tick(.447,true);
                Checks.Check(cap.morphCurH>cap.CardHeight && cap.morphCurH<cap.CardHeight*1.02,side+" bounded rebound");
                tick(.51,true);
                Checks.Check(!cap.morphing && !w.mousePassThrough && w.root.Opacity==1 && w.shift.Y==0 &&
                    w.scale.ScaleX==1 && Math.Abs(w.Opacity-.7)<.001 && cap.HistoryOnly,side+" settled interactive opacity");
                tick(.6,false);tick(1.01,false);tick(1.05,false);
                Checks.Check(cap.morphCurH<cap.CardHeight && w.root.Opacity==1,side+" exit shrinks before fade");
                tick(1.17,false);
                double before=w.root.Opacity,height=cap.morphCurH;
                Checks.Check(w.idleDirection==-1 && w.mousePassThrough && before<1 && before>0 &&
                    height<cap.CompactH+3 && cap.morphTargetAlpha==0,side+" shrinks then fades without intercepting clicks");
                tick(1.18,true);
                Checks.Check(w.idleDirection==1 && Math.Abs(w.root.Opacity-before)<.001 &&
                    Math.Abs(cap.morphCurH-height)<.001,side+" reversal keeps rendered pose");
                tick(1.45,true);tick(1.5,false);tick(1.91,false);tick(2.14,false);
                Checks.Check(!f.visible && !cap.morphing && w.mousePassThrough && w.root.Opacity==1 &&
                    w.shift.Y==0 && w.scale.ScaleX==1,side+" exit clears transforms and hides");
                wake(2.2);f.display.fullscreen=true;tick(2.48,true);
                Checks.Check(!f.visible && w.idleDirection==0 && !cap.morphing,side+" fullscreen cuts entry immediately");
                f.display.fullscreen=false;f.systemMotion=false;wake(2.6);
                Checks.Check(f.visible && !cap.morphing && !w.mousePassThrough,side+" system reduced motion skips entry");
                tick(3,false);tick(3.41,false);
                Checks.Check(!f.visible,side+" reduced motion skips exit");
                f.systemMotion=true;cfg.CapsuleMotion=false;w.ApplySync(frame);wake(3.5);
                Checks.Check(f.visible && !cap.morphing && !w.mousePassThrough,side+" plugin switch skips motion");
                tick(4,false);tick(4.41,false);
                cfg.CapsuleMotion=true;w.ApplySync(frame);wake(4.5);
                w.NavigateSession(cap.job);
                Checks.Check(!f.visible && !cap.morphing && w.mousePassThrough,side+" navigation interrupts immediately");
                tick(7.8,false);wake(8);
                frame.approvals=new[]{new ApprovalCard{id="a",token="k",command="test",paths=new string[0],expiresAt=at+60000}};
                w.ApplySync(frame);tick(8.25,true);
                Checks.Check(f.visible && cap.approvalOpen && !cap.morphing && !w.mousePassThrough &&
                    w.root.Opacity==1 && w.shift.Y==0 && w.PendingApprovalCount()==1,side+" approval interrupts with full visibility");
            }finally{w.Cleanup();}
        }
    }
    internal static void CheckNative(){
        CheckIdleMotion(false);CheckIdleMotion(true);
        CheckHiddenTimer();
        using(var input=new NativeStdio(Stream.Null,Stream.Null)){
            var launches=new List<string>();
            var sample=new Pulse(input,true,launches.Add);
            try{sample.CheckIdleWake(launches);}finally{sample.Cleanup();}
        }
        foreach(PulseMode mode in Enum.GetValues(typeof(PulseMode))){
            CheckRefreshPath(mode);
            using(var input=new NativeStdio(Stream.Null,Stream.Null)){
                var sample=new Pulse(input,true);
                try{sample.CheckHistoryLifetime(mode);}finally{sample.Cleanup();}
            }
        }
        CheckNavigation();
        CheckDispatch(true);
        CheckDispatch(false);
        var output=new MemoryStream();
        using(var channel=new NativeStdio(Stream.Null,output)){
            var window=new Pulse(channel,true);
            try{
                bool dpiChanged=false;
                window.DpiChanged+=(sender,e)=>dpiChanged=e.OldDpi.PixelsPerInchX==120 && e.NewDpi.PixelsPerInchX==96;
                window.lastPlacedDpi=120;
                window.OnDpiChanged(new DpiScale(1.25,1.25),new DpiScale(1,1));
                Checks.Check(dpiChanged && window.lastPlacedDpi==0 && window.hwnd==IntPtr.Zero,
                    "DPI change raises the WPF event and invalidates placement without creating a window");
                window.CheckWheel();
                window.CheckMultiAppearance();
                CheckMinimalBand();
                window.CheckPrivacy();
                window.CheckCards();
                Checks.Check(!window.IsVisible && window.hwnd==IntPtr.Zero && !window.tray.Visible,"offline only, no window handle or tray");
            }finally{window.Cleanup();}
        }
        Checks.Check(Encoding.UTF8.GetString(output.ToArray()).Contains("\"decision\":\"deny\""),"deny sent to native channel");
    }
    void CheckHistoryLifetime(PulseMode mode){
        long at=NativeStdio.NowMs;
        var recent=Enumerable.Range(0,12).Select(i=>new RecentDoneRecord{
            id="event"+i,sessionId="session"+i,hostId="home",agent=i%2==0?"codex":"gemini",
            title=i==0?"你知道吗":"整理任务 "+i,outcome=i==2?"cancelled":i==4?"error":"end_turn",
            endedAt=at-i*67000L
        }).ToArray();
        var frame=new PulseSync{recentDone=recent.Take(2).ToArray(),settings=new PulseOptions{
            CollapseSeconds=3,HideIdle=true,CapsuleMotion=false,HoverExpand=true},
            notices=new[]{new PulseNotice{id="notice",kind="ended",title="你知道吗",at=at}}};
        ApplySync(frame);
        ui.appearance.Mode=mode;
        Checks.Check(Present(0,false,at) && !ui.expanded && !ui.IsGrown && ui.ended &&
            activeToast==null && ui.inlineWhisperText==null,mode+" short end reminder without toast detail");
        var bounds=new Drawing.Rectangle(0,0,260,36);
        var inside=new Drawing.Point(20,15);
        var outside=new Drawing.Point(500,300);
        StepHover(2.95,inside,2950,bounds);
        Checks.Check(Present(3.05,false,at+3050) && !ui.expanded && !ui.IsGrown,mode+" dwell survives timeout");
        StepHover(3.2,inside,3200,bounds);
        Checks.Check(Present(3.2,false,at+3200) && ui.expanded && ui.HistoryOnly && ui.VisibleRowCount==2 &&
            !ui.IsSingleExpanded && !ui.IsGrown,mode+" history retained on hover after expiry");
        Checks.Check(ui.EndTime(recent[0])==DateTimeOffset.FromUnixTimeMilliseconds(at).LocalDateTime.ToString("HH:mm",System.Globalization.CultureInfo.InvariantCulture) &&
            ui.EndTime(new RecentDoneRecord{endedAt=at,timeUnknown=true})=="",mode+" end time is from host only");
        EnqueueToast("ended","你知道吗","",3.3);
        Checks.Draw(ui,1);
        Checks.Check(ui.inlineWhisperText==null && !ui.HitDoneToggle(new Point(60,ui.FooterTop-24)) &&
            ui.HitOpenKettu(new Point(ui.RightX-10,ui.FooterTop+20)),mode+" no repeated summary or whisper");
        if(mode==PulseMode.Classic)SaveAppearanceImage(RenderOnBackdrop(ui),"history-two");
        StepHover(4,outside,4000,bounds);
        StepHover(4.5,outside,4500,bounds);
        Checks.Check(!Present(4.5,false,at+4500) && !hover,mode+" leave restores hide idle");
        explicitPinned=true;
        Checks.Check(Present(5,false,at+5000) && ui.expanded && ui.VisibleRowCount==2,mode+" pinned history survives timeout");
        frame.recentDone=recent;
        ApplySync(frame);
        ui.appearance.Mode=mode;
        Present(6,false,at+6000);
        Checks.Draw(ui,1);
        Checks.Check(ui.VisibleRowCount==3 && ui.ReturnRecentRect.IsEmpty && ui.HitDoneToggle(new Point(60,ui.FooterTop-25)),mode+" three most recent by default");
        if(mode==PulseMode.Classic)SaveAppearanceImage(RenderOnBackdrop(ui),"history-three");
        ui.doneExpanded=true;
        var expandedTop=Checks.Draw(ui,1);
        var backRect=ui.ReturnRecentRect;
        Checks.Check(!backRect.IsEmpty && backRect.Right<ui.CollapseButtonRect.Left-40 &&
            !ui.HitCollapseButton(new Point(backRect.Left+10,backRect.Top+10)),
            mode+" ReturnRecent shown in fixed header distinct from collapse");
        foreach(string sz in new[]{"small","normal","large"}){
            ui.options.Size=sz;
            Checks.Check(!ui.ReturnRecentRect.IsEmpty && ui.ReturnRecentRect.Right<ui.CollapseButtonRect.Left-40,
                mode+" ReturnRecent clears collapse in size "+sz);
        }
        ui.options.Size="normal";
        ui.ScrollBy(10000);
        var expandedBottom=Checks.Draw(ui,1);
        var last=ui.RowRect(11);
        Checks.Check(ui.CanScroll && ui.CompactRows && ui.VisibleRowCount==12 &&
            ui.HitRowIndex(new Point(90,last.Top+12))==11 && !ui.HitDoneToggle(new Point(60,ui.FooterTop-25)) &&
            ui.HitRowIndex(new Point(90,ui.FooterTop+6))<0 &&
            expandedTop.Take(Capsule.Header*(int)ui.CardWidth*4).SequenceEqual(expandedBottom.Take(Capsule.Header*(int)ui.CardWidth*4)),
            mode+" scroll to oldest with fixed header ReturnRecent, no duplicate bottom collapse and isolated footer");
        if(mode==PulseMode.Classic)SaveAppearanceImage(RenderOnBackdrop(ui),"history-older");
        ui.UpdateHoverRow(new Point(backRect.Left+12,backRect.Top+12));
        Checks.Check(!expandedBottom.SequenceEqual(Checks.Draw(ui,1)),mode+" ReturnRecent hover renders feedback");
        ui.UpdateHoverRow(null);
        var backClick=new Point(backRect.Left+12,backRect.Top+12);
        PressAt(backClick,1);ReleaseAt(backClick);
        Checks.Draw(ui,1);
        Checks.Check(!ui.doneExpanded && ui.scrollOffset==0 && ui.VisibleRowCount==3 && ui.expanded &&
            ui.ReturnRecentRect.IsEmpty && ui.HitDoneToggle(new Point(60,ui.FooterTop-25)),
            mode+" ReturnRecent folds to recent top without collapsing capsule");
        frame.sessions=new[]{new SessionRecord{id="session0",hostId="home",agent="codex",state="running",title="你知道吗"},
            new SessionRecord{id="wait",state="waiting",agent="gemini",title="检查输出"}};
        ApplySync(frame);
        ui.appearance.Mode=mode;
        Present(7,false,at+7000);
        Checks.Draw(ui,1);
        Checks.Check(!ui.HistoryOnly && ui.VisibleRowCount==2 && ui.others.All(r=>!r.Ended) &&
            ui.recentDone.Length==11 && !ui.doneExpanded && ui.WaitActionRect(0).IsEmpty &&
            !ui.WaitActionRect(1).IsEmpty && ui.RowIdentity(1)=="row:"+frame.sessions[1].Key,
            mode+" resumed remote session excluded and independent waiting action retained below host");
        if(mode==PulseMode.Classic)SaveAppearanceImage(RenderOnBackdrop(ui),"history-active");
        ui.doneExpanded=true;
        Checks.Draw(ui,1);
        Checks.Check(ui.CanScroll && ui.VisibleRowCount==2 && ui.HitDoneToggle(new Point(80,ui.RowRect(1).Bottom+25)),
            mode+" mixed history opens below active rows without duplicate hit targets");
        if(mode==PulseMode.Classic)SaveAppearanceImage(RenderOnBackdrop(ui),"history-active-open");
        ui.ScrollBy(9999);
        Checks.Draw(ui,1);
        Checks.Check(ui.HitRowIndex(new Point(80,ui.FooterTop-24))<0 && ui.WaitActionAt(new Point(ui.RightX-10,ui.FooterTop-24))==null,
            mode+" history bottom never targets an active row");
        EnqueueToast("error","重要错误","",7);
        EnqueueToast("ended","结束","",7);
        Checks.Check(ui.inlineWhisperKind=="error",mode+" ending cannot overwrite important notice");
        CollapseToCompact(8);
        frame.sessions=new SessionRecord[0];
        frame.settings.HideIdle=false;
        ApplySync(frame);
        Checks.Check(Present(9,false,at+9000) && ui.job.state=="idle" && !ui.expanded && !ui.ended,mode+" expired unpinned history returns to idle");
    }
    void CheckWheel(){
        ui.expanded=true;
        ui.job=Demo(0);
        ui.others=Enumerable.Range(0,16).Select(i=>Demo(0)).ToArray();
        bool handled=false;
        Checks.Check(ui.CardHeight==Capsule.MaxExpandedHeight && ui.CanScroll,"wheel test list overflows");
        var down=new IntPtr(-120<<16);
        mousePassThrough=true;
        WheelHook(IntPtr.Zero,0x020A,down,IntPtr.Zero,ref handled);
        Checks.Check(!handled && ui.scrollOffset==0,"pass-through ignores wheel");
        mousePassThrough=false;
        WheelHook(IntPtr.Zero,0x020A,down,IntPtr.Zero,ref handled);
        Checks.Check(handled && ui.scrollOffset==48,"negative wheel delta consumes one notch");
        handled=false;
        WheelHook(IntPtr.Zero,0x020A,new IntPtr(120<<16),IntPtr.Zero,ref handled);
        Checks.Check(handled && ui.scrollOffset==0,"positive wheel delta returns to top");
        ui.UpdateHoverRow(null);
        ui.expanded=false;ui.job=null;ui.others=Empty;
    }
    void CheckPrivacy(){
        var row=Demo(0);
        row.title="内部标题";row.preview="内部预览";row.plan.step="内部步骤";
        var frame=new PulseSync{sessions=new[]{row},settings=new PulseOptions{ShowTitles=true,Preview=true,CapsuleMotion=false}};
        ApplySync(frame);
        listUntil=500;
        Checks.Check(Present(1,false) && ui.Heading(row).Contains(row.title) && ui.Subtitle(row)==row.plan.step,"single task plan.step");
        var shown=Checks.Draw(ui,1.25);
        options.ShowPlan=false;
        Checks.Check(ui.Subtitle(row)==row.preview,"preview when enabled");
        options.ShowPlan=true;
        EnqueueToast("done","内部标题","内部预览",1);
        SetLocalTitles(false);
        var hidden=Checks.Draw(ui,1.25);
        Checks.Check(!shown.SequenceEqual(hidden) && ui.Subtitle(row)==null && !ui.Heading(row).Contains(row.title) &&
            ui.inlineWhisperText==null && ui.morphGhost==null,"local privacy hides title, step, preview and cached text");
        frame.settings=new PulseOptions{Preview=true,ShowTitles=false,CapsuleMotion=false};
        SetLocalTitles(true);
        ApplySync(frame);
        Present(2,false);
        Checks.Check(hidden.SequenceEqual(Checks.Draw(ui,1.25)) && ui.Subtitle(row)==null,"sync privacy overrides tray and matches hidden bitmap");
        EnqueueToast("done","内部标题","内部预览",2);
        Checks.Check(ui.inlineWhisperText==null,"expanded card suppresses duplicate end notices");
        EnqueueToast("limit","内部标题","内部预览",2);
        Checks.Check(ui.inlineWhisperText=="额度预警","important private notice contains only status");
        ui.inlineWhisperText=ui.inlineWhisperKind=null;
        row.title=row.preview=row.plan.step="另一段隐私文本";
        Checks.Check(hidden.SequenceEqual(Checks.Draw(ui,1.25)),"private text cannot affect pixels");
    }
    void CheckCards(){
        var card=new ApprovalCard{id="a",token="one",title="秘密标题",command="echo 1",tool="shell",
            paths=new[]{"src"},expiresAt=NativeStdio.NowMs+60000};
        var frame=new PulseSync{settings=new PulseOptions{ShowTitles=false},approvals=new[]{card}};
        ApplySync(frame);
        CheckAutoOpenApprovals();
        Checks.Check(Present(3,false) && approvalOpen && !CollectText(approvalHost).Contains(card.title),"inline approval respects title privacy");
        VerifyWholeWindowDpi("approval");
        SaveAppearanceImage(CaptureWholeWindow(),"approval");
        Checks.Check(HandleKey(System.Windows.Input.Key.Enter) && HandleKey(System.Windows.Input.Key.Space) &&
            PendingApprovalCount()==1,"Enter/Space blocked");
        Checks.Check(!CompleteApproval(card,"allow_once",approvalArmedAt+299) && Armed(card,approvalArmedAt+300),"300 ms arming boundary");
        Checks.Check(!CompleteApproval(card,"allow_always",approvalArmedAt+300) && PendingApprovalCount()==1,
            "allow_always is never accepted");
        var allow=MakeDecisionButton(card,"允许一次","allow_once",true);
        var deny=MakeDecisionButton(card,"拒绝","deny",false);
        pressedButton=allow;pressedId=card.id;pressedToken=card.token;pressedDecision="allow_once";
        Checks.Check(!allow.Focusable && !deny.Focusable && MatchesPress(allow,card,"allow_once") &&
            !MatchesPress(deny,card,"allow_once") && !MatchesPress(allow,card,"deny"),"same non-focusable mouse target and decision required");
        var changed=new ApprovalCard{id=card.id,token=card.token,title=card.title,tool=card.tool,
            paths=card.paths,expiresAt=card.expiresAt,command="echo changed"};
        frame.approvals=new[]{changed};
        ApplySync(frame);
        Checks.Check(pressedButton==null && !Armed(card,approvalArmedAt+300) && !Armed(changed,approvalArmedAt+299),
            "changed content with same ID and token clears mouse press and rearms");
        var next=new ApprovalCard{id="b",token="two",command="echo 2",paths=new string[0],expiresAt=card.expiresAt};
        frame.approvals=new[]{next};
        ApplySync(frame);
        Checks.Check(!Armed(card,approvalArmedAt+300) && !Armed(next,approvalArmedAt+299),"replacement rejects stale click and rearms");
        Checks.Check(CompleteApproval(next,"deny",approvalArmedAt+300) && PendingApprovalCount()==0,"decision pending receipt");
        ApplyResult(new ApprovalResult{id="wrong",token="two",ok=false});
        Checks.Check(PendingApprovalCount()==0,"mismatched receipt ignored");
        ApplyResult(new ApprovalResult{id="b",token="two",ok=false});
        Checks.Check(PendingApprovalCount()==1,"failed receipt enables retry");
        state.Sent(next);
        ApplyResult(new ApprovalResult{id="b",token="two",ok=true});
        ApplySync(frame);
        Checks.Check(PendingApprovalCount()==0,"matching receipt suppresses stale repeat");
        // Valid unverified execute card accepts allow_once once after 300ms and rejects duplicate without claiming verifiedSession
        var unvAllow=new ApprovalCard{id="u1",token="tok-u1",title="执行 Get-Command",command="Get-Command Get-FileHash",tool="shell",
            paths=new string[0],verifiedSession=false,expiresAt=NativeStdio.NowMs+60000};
        frame.approvals=new[]{unvAllow};
        ApplySync(frame);
        OpenApproval();
        Present(3.5,false);
        Checks.Check(!state.IsVerifiedApproval(unvAllow) && !CollectText(approvalHost).Contains("执行 Get-Command") &&
            CollectText(approvalHost).Contains("允许一次") && CollectText(approvalHost).Contains("拒绝") &&
            CollectText(approvalHost).Contains("Kettu ↗") && !CollectText(approvalHost).Contains("涉及路径"),
            "unverified card with ShowTitles=false hides title and empty path block while keeping 允许一次, 拒绝 and Kettu ↗");
        Checks.Check(!CompleteApproval(unvAllow,"allow_once",approvalArmedAt+299) &&
            CompleteApproval(unvAllow,"allow_once",approvalArmedAt+300) && PendingApprovalCount()==0 &&
            !CompleteApproval(unvAllow,"allow_once",approvalArmedAt+400),
            "unverified valid execute card allows allow_once once after 300 ms and rejects duplicate");
        // Verified local unique session also hides real session/project under ShowTitles=false and allows allow_once once
        var verCard=new ApprovalCard{id="v1",token="tok-v1",title="通知标题",command="echo ok",tool="shell",
            paths=new string[0],verifiedSession=true,sessionId="local-s",expiresAt=NativeStdio.NowMs+60000};
        frame.sessions=new[]{new SessionRecord{id="local-s",hostId="local",hostIsSelf=true,title="真实会话",projectName="my-proj",state="awaiting_permission",waiting=true}};
        frame.approvals=new[]{verCard};
        ApplySync(frame);
        OpenApproval();
        Present(4,false);
        Checks.Check(state.IsVerifiedApproval(verCard) && !CollectText(approvalHost).Contains("真实会话") && !CollectText(approvalHost).Contains("my-proj") &&
            CollectText(approvalHost).Contains("已核验会话（隐私模式）") && !CollectText(approvalHost).Contains("涉及路径"),
            "verified card with ShowTitles=false hides real session/project and hides empty path block");
        Checks.Check(!CompleteApproval(verCard,"allow_once",approvalArmedAt+299) &&
            CompleteApproval(verCard,"allow_once",approvalArmedAt+300) && PendingApprovalCount()==0 &&
            !CompleteApproval(verCard,"allow_once",approvalArmedAt+400),
            "verified card allows allow_once once after 300 ms and rejects duplicate");
        card.expiresAt=NativeStdio.NowMs-1;
        frame.sessions=new SessionRecord[0];
        frame.approvals=new[]{card};
        ApplySync(frame);
        Checks.Check(PendingApprovalCount()==0,"expired approval excluded");
    }

    static string CollectText(DependencyObject node){
        var sb=new StringBuilder();
        Action<DependencyObject> walk=null;
        walk=cur=>{
            if(cur==null)return;
            var tb=cur as System.Windows.Controls.TextBlock;
            if(tb!=null){
                if(!String.IsNullOrEmpty(tb.Text))sb.AppendLine(tb.Text);
                else if(tb.Inlines.Count>0){
                    var line=new StringBuilder();
                    foreach(var inl in tb.Inlines){
                        var run=inl as System.Windows.Documents.Run;
                        if(run!=null)line.Append(run.Text);
                    }
                    if(line.Length>0)sb.AppendLine(line.ToString());
                }
            }
            int count=VisualTreeHelper.GetChildrenCount(cur);
            for(int i=0;i<count;i++)walk(VisualTreeHelper.GetChild(cur,i));
            var b=cur as System.Windows.Controls.Border;
            if(b!=null && b.Child!=null && count==0)walk(b.Child);
            var cc=cur as System.Windows.Controls.ContentControl;
            if(cc!=null && cc.Content is DependencyObject && count==0)walk((DependencyObject)cc.Content);
            var sv=cur as System.Windows.Controls.ScrollViewer;
            if(sv!=null && sv.Content is DependencyObject && count==0)walk((DependencyObject)sv.Content);
            var p=cur as System.Windows.Controls.Panel;
            if(p!=null && count==0)foreach(UIElement ch in p.Children)walk(ch);
        };
        walk(node);
        return sb.ToString();
    }
    void VerifyWholeWindowDpi(string stateName){
        var box=(UIElement)Content;
        foreach(double dpiScale in new[]{1.0,1.25,1.5}){
            double w=ui.CardWidth*dpiScale,h=ui.CardHeight*dpiScale;
            box.Measure(new Size(w,h));
            box.Arrange(new Rect(0,0,w,h));
            root.UpdateLayout();
            Checks.Check(Math.Abs(root.DesiredSize.Width-ui.CardWidth)<=0.5 &&
                Math.Abs(root.DesiredSize.Height-ui.CardHeight)<=0.5,
                stateName+" @"+(int)(dpiScale*100)+"% root stays locked to ("+ui.CardWidth+"x"+ui.CardHeight+") got ("+
                Math.Round(root.DesiredSize.Width,1)+"x"+Math.Round(root.DesiredSize.Height,1)+")");
            Checks.Check(Math.Abs(ui.ActualWidth-ui.CardWidth)<=0.5 && Math.Abs(ui.ActualHeight-ui.CardHeight)<=0.5,
                stateName+" @"+(int)(dpiScale*100)+"% shell size matches CardWidth/Height");
            if(approvalHost.Visibility==Visibility.Visible){
                var tl=approvalHost.TranslatePoint(new Point(0,0),ui);
                var br=approvalHost.TranslatePoint(new Point(approvalHost.ActualWidth,approvalHost.ActualHeight),ui);
                double minPad=ui.Pad-1;
                Checks.Check(tl.X>=minPad && tl.Y>=Capsule.Header && br.X<=ui.ActualWidth-minPad && br.Y<=ui.ActualHeight+0.5,
                    stateName+" @"+(int)(dpiScale*100)+"% approvalHost stays inside black shell ["+
                    Math.Round(tl.X,1)+","+Math.Round(tl.Y,1)+".."+Math.Round(br.X,1)+","+Math.Round(br.Y,1)+"] in "+ui.ActualWidth+"x"+ui.ActualHeight);
                bool allFit=true;
                Action<DependencyObject> checkTree=null;
                checkTree=node=>{
                    var fe=node as FrameworkElement;
                    if(fe!=null && fe.Visibility==Visibility.Visible && fe.ActualWidth>0 && fe.ActualHeight>0){
                        var p0=fe.TranslatePoint(new Point(0,0),ui);
                        var p1=fe.TranslatePoint(new Point(fe.ActualWidth,fe.ActualHeight),ui);
                        if(p0.X<-0.5 || p1.X>ui.ActualWidth+0.5)allFit=false;
                    }
                    int n=VisualTreeHelper.GetChildrenCount(node);
                    for(int i=0;i<n;i++)checkTree(VisualTreeHelper.GetChild(node,i));
                };
                checkTree(approvalHost);
                Checks.Check(allFit,stateName+" @"+(int)(dpiScale*100)+"% all approval descendants fit inside shell width");
            }
        }
    }
    RenderTargetBitmap CaptureWholeWindow(double dpiScale=1.25){
        var box=(System.Windows.Controls.Viewbox)Content;
        double lw=ui.CardWidth,lh=ui.CardHeight;
        double sw=lw*dpiScale,sh=lh*dpiScale;
        box.Measure(new Size(sw,sh));
        box.Arrange(new Rect(0,0,sw,sh));
        root.UpdateLayout();
        // Render the real root after Viewbox measured & arranged it at dpiScale (never mutating root.Width/Height!)
        var dv=new DrawingVisual();
        using(var dc=dv.RenderOpen()){
            dc.DrawRectangle(new VisualBrush(root){
                Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,
                ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,lw,lh)
            },null,new Rect(0,0,lw,lh));
        }
        var bmp=new RenderTargetBitmap((int)Math.Round(lw*2),(int)Math.Round(lh*2),192,192,PixelFormats.Pbgra32);
        bmp.Render(dv);bmp.Freeze();
        return bmp;
    }
    static void SaveAppearanceImage(BitmapSource image,string name){
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));
        using(var file=File.Create(name+".png"))enc.Save(file);
    }
    static RenderTargetBitmap RenderAppearance(Capsule cap,string name){
        cap.Width=cap.CardWidth;cap.Height=cap.CardHeight;
        cap.Measure(new Size(cap.Width,cap.Height));cap.Arrange(new Rect(0,0,cap.Width,cap.Height));
        cap.InvalidateVisual();cap.UpdateLayout();
        var shot=new RenderTargetBitmap((int)Math.Ceiling(cap.CardWidth*1.25),(int)Math.Ceiling(cap.CardHeight*1.25),120,120,PixelFormats.Pbgra32);
        shot.Render(cap);shot.Freeze();
        SaveAppearanceImage(shot,name);
        return shot;
    }
    static void CheckCompletionIcons(){
        var json=new JavaScriptSerializer();
        long at=NativeStdio.NowMs;
        var payload=json.Serialize(new {at=at,recentDone=new object[]{
            new {id="d1",sessionId="s",agent="codex",title="整理项目周报",outcome="end_turn",endedAt=at},
            new {id="d2",sessionId="g",agent="gemini",title="检查构建日志",outcome="error",endedAt=at-100},
            new {id="d3",sessionId="c",agent="claude",title="同步文档",outcome="cancelled",endedAt=at-200},
            new {id="d4",sessionId="old",title="旧版任务",outcome="end_turn",endedAt=at-300}
        }});
        var state=new MonitorState();
        var live=new SessionRecord{id="s",agent="codex",state="running"};
        state.Next(new PulseSync{sessions=new[]{live}},0,at);
        var frame=PulseSync.Parse(json,(Map)json.DeserializeObject(payload));
        state.Next(frame,1,at);
        bool ended;
        var job=state.Pick(false,frame.settings,at,out ended);
        Checks.Check(ended && job.AgentKey==live.AgentKey && job.Completion.Success &&
            state.gone[1].AgentKey=="gemini" && state.gone[2].AgentKey=="claude","preserve public marks through end and archival");
        Checks.Check(state.gone[3].AgentKey=="unknown" && new SessionRecord().AgentKey=="unknown" &&
            new SessionRecord{state="idle"}.AgentKey=="kettu","legacy and missing agents do not become Kettu");
        Checks.Check(state.gone[1].Completion.Failed && !state.gone[2].Completion.Success &&
            state.gone[2].Completion.Label=="已取消" && !new RecentDoneRecord().Success,"only normal turn stop is successful");
        var cap=new Capsule{job=job,expanded=true,removed=4,others=state.OtherRows(true),
            recentDone=frame.recentDone,doneExpanded=true,now=at};
        cap.appearance.Motion=false;
        var full=Checks.Draw(cap,2);
        SaveAppearanceImage(RenderOnBackdrop(cap),"v27-completed");
        job.agent=null;
        Checks.Check(!full.SequenceEqual(Checks.Draw(cap,2)),"completed main row paints its original agent");
        job.agent="codex";
        cap.LocalTitles=false;
        var hidden=Checks.Draw(cap,2);
        job.title="私人标题";frame.recentDone[0].title="私人标题";
        Checks.Check(hidden.SequenceEqual(Checks.Draw(cap,2)),"completed main and recent list respect privacy");
        cap.LocalTitles=true;
        job.title=frame.recentDone[0].title="整理项目周报";
        cap.others=state.OtherRows(true).Concat(new[]{new RecentDoneRecord{id="d5",agent="antigravity",
            title="校对清单",outcome="end_turn"}.AsSession()}).ToArray();
        cap.removed=5;
        Checks.Check(cap.CompactRows,"completed dense list");
        SaveAppearanceImage(RenderOnBackdrop(cap),"v27-completed-dense");
        cap.others=new SessionRecord[0];cap.recentDone=new RecentDoneRecord[0];cap.removed=1;
        Checks.Check(!cap.IsSingleExpanded && cap.VisibleRowCount==1 && cap.FooterCountText=="","one completion uses the same history list");
        SaveAppearanceImage(RenderOnBackdrop(cap),"v27-completed-single");
        cap.recentDone=new[]{job.Completion};
        SaveAppearanceImage(RenderOnBackdrop(cap),"v27-completed-main");
        cap.expanded=false;
        cap.activeToast=new ToastNotice{Kind="ended"};
        var compact=Checks.Draw(cap,2);
        cap.activeToast=null;
        Checks.Check(compact.SequenceEqual(Checks.Draw(cap,2)),"generic end notice cannot replace the session icon");
        SaveAppearanceImage(RenderOnBackdrop(cap),"v27-completed-compact");
    }
    void CheckMultiAppearance(){
        CheckCompletionIcons();
        var first=Demo(0);first.Number=1;first.model="gpt-6.3-astra";
        first.plan=new Plan{done=2,total=3};
        var other=Demo(0);other.Number=2;other.activity.kind="write";other.id="another";
        other.plan=new Plan{done=1,total=5};other.turnStartedAt=1050000;
        var cap=new Capsule{job=first,others=new[]{other},expanded=true,active=2,now=1095000};
        Checks.Check(cap.PinButtonRect.IsEmpty && !cap.HitPinButton(new Point(cap.CollapseButtonRect.Left-14,19)) &&
            cap.HitCollapseButton(new Point(cap.CollapseButtonRect.Left+12,19)),
            "multi header removes pin button and preserves collapse target");
        cap.approvalCount=1;
        Checks.Check(cap.ApprovalButtonRect.Right<cap.CollapseButtonRect.Left &&
            !cap.HitApprovalButton(new Point(cap.CollapseButtonRect.Left+12,19)),
            "approval trigger separated from collapse target");
        cap.approvalCount=0;
        first.title="研发管家";other.title="整理项目周报";cap.options.ShowTitles=true;
        foreach(PulseMode mode in Enum.GetValues(typeof(PulseMode))){
            cap.appearance.Mode=mode;
            Checks.Check(!cap.PlanFraction.HasValue && !cap.CompactRows && cap.VisibleRowCount==2,
                mode+" two rows never borrow a session plan for the whole band");
            RenderAppearance(cap,"multi-"+mode.ToString().ToLowerInvariant()+"-125");
            var before=Checks.Draw(cap,1.25);
            first.plan.done=1;
            var after=Checks.Draw(cap,1.25);
            first.plan.done=2;
            // Compare all BGRA channels at 120 DPI, including the entire bottom band.
            int width=(int)Math.Ceiling(cap.CardWidth*1.25);
            var r0=cap.RowRect(0);
            int yMin=(int)Math.Floor(r0.Top*1.25),yMax=(int)Math.Ceiling((r0.Top+34)*1.25);
            int xMin=(int)Math.Floor((cap.RightX-62)*1.25);
            int xMax=(int)Math.Ceiling((cap.RightX+2)*1.25);
            int splitX=(int)Math.Floor((cap.RightX-28)*1.25);
            bool ring=false,digit=false,localized=true;
            for(int i=0;i<before.Length;i++){
                if(before[i]==after[i])continue;
                int x=i/4%width,y=i/4/width;
                if(y>=yMin && y<=yMax && x>=xMin && x<splitX)ring=true;
                else if(y>=yMin && y<=yMax && x>=splitX && x<=xMax)digit=true;
                else localized=false;
            }
            Checks.Check(ring,mode+" first row progress arc changes");
            Checks.Check(digit,mode+" first row completed count changes");
            Checks.Check(localized,mode+" all other pixels including global band stay unchanged");
        }
        cap.appearance.Motion=false;
        cap.appearance.Mode=PulseMode.Flow;
        var cold=Checks.Draw(cap,1.25);
        cap.UpdateHoverRow(new Point(55,cap.RowRect(1).Top+12));
        Checks.Check(!cold.SequenceEqual(Checks.Draw(cap,1.25)),"second row hover feedback at 125 percent");
        cap.UpdateHoverRow(null);
        cap.options.ShowPlan=false;
        var hidden=Checks.Draw(cap,1.25);
        first.plan.done=0;
        Checks.Check(hidden.SequenceEqual(Checks.Draw(cap,1.25)),"hidden row plan changes no pixels");
        var pill=new Capsule{job=Demo(0),active=2,notch=true};
        pill.options.ShowTitles=true;
        pill.appearance.Mode=PulseMode.Flow;
        pill.appearance.Motion=false;
        pill.job.activity.kind="think";
        RenderAppearance(pill,"compact-multi-125");
        var thinking=Checks.Draw(pill,1.25);
        pill.tick=.43;
        Checks.Check(thinking.SequenceEqual(Checks.Draw(pill,1.25)),"compact capsule static without motion");
        pill.job=Demo(1);pill.active=1;pill.waiting=1;
        RenderAppearance(pill,"compact-wait-125");
        var mixed=Checks.Draw(pill,1.25);
        pill.active=0;
        var alone=Checks.Draw(pill,1.25);
        Checks.Check(!alone.SequenceEqual(mixed),"compact waiting+running differs from waiting-only");
        // Verify privacy mode on collapsed capsule hides focus name
        pill.job.title="绝密内部项目";pill.active=2;pill.waiting=1;
        pill.options.ShowTitles=false;
        var privA=Checks.Draw(pill,1.25);
        pill.job.title="完全不同的秘密名字";
        var privB=Checks.Draw(pill,1.25);
        Checks.Check(privA.SequenceEqual(privB),"compact privacy mode hides task name completely");
        pill.options.ShowTitles=true;
        // Verify 15 brand icons + aliases + unknown initial fallback
        var brandCases=new[]{
            Tuple.Create("codex","codex","Codex"),
            Tuple.Create("claude","claude","Claude"),
            Tuple.Create("claude-code~1","claude","Claude"),
            Tuple.Create("gemini","gemini","Gemini"),
            Tuple.Create("antigravity","antigravity","Antigravity"),
            Tuple.Create("cursor","cursor","Cursor"),
            Tuple.Create("copilot","copilot","Copilot"),
            Tuple.Create("github-copilot","copilot","Copilot"),
            Tuple.Create("opencode","opencode","OpenCode"),
            Tuple.Create("deepseek","deepseek","DeepSeek"),
            Tuple.Create("qwen","qwen","Qwen"),
            Tuple.Create("kimi","kimi","Kimi"),
            Tuple.Create("glm","zhipu","GLM"),
            Tuple.Create("zhipu","zhipu","GLM"),
            Tuple.Create("minimax","minimax","MiniMax"),
            Tuple.Create("grok","grok","Grok"),
            Tuple.Create("cline","cline","Cline"),
            Tuple.Create("devin","devin","Devin"),
            Tuple.Create("my-custom-agent~2","unknown","Agent")
        };
        foreach(var bc in brandCases){
            var bj=new SessionRecord{agent=bc.Item1,hostId="local",id="b-"+bc.Item1,state="running",activity=new SessionActivity{kind="edit"}};
            Checks.Check(bj.AgentKey==bc.Item2 && bj.Agent==bc.Item3,"brand mapping "+bc.Item1+" -> "+bc.Item2+"/"+bc.Item3);
            var bcap=new Capsule{job=bj,active=1,expanded=false,now=1095000};
            bcap.options.ShowTitles=true;
            var bpx=Checks.Draw(bcap,1.25);
            Checks.Check(bpx.Length>0,"brand renders "+bc.Item1);
        }
        var unknownJob=new SessionRecord{agent="my-custom-agent",hostId="local",id="unk",state="running",activity=new SessionActivity{kind="edit"}};
        Checks.Check(unknownJob.AgentKey=="unknown" && unknownJob.AgentInitial=="M","unknown agent uses initial letter, never Kettu");
        // Verify compact single-session with plan renders V27 mint PlanRing + fraction
        var compactPlanCap=new Capsule{job=Demo(0),active=1,expanded=false,notch=true};
        compactPlanCap.options.ShowTitles=true;
        compactPlanCap.appearance.Mode=PulseMode.Flow;compactPlanCap.appearance.Motion=false;
        compactPlanCap.job.plan=new Plan{done=2,total=3};
        var withPlan=Checks.Draw(compactPlanCap,1.25);
        RenderAppearance(compactPlanCap,"compact-plan-125");
        compactPlanCap.job.plan=null;
        var noPlan=Checks.Draw(compactPlanCap,1.25);
        Checks.Check(!withPlan.SequenceEqual(noPlan),"compact solo session draws V27 PlanRing + count");
        // Verify single waiting authorization removes duplicate bottom OpenKettuRect
        var singleWaitCap=new Capsule{job=Demo(1),waiting=1,expanded=true,now=1095000};
        Checks.Check(singleWaitCap.IsSingleExpanded && singleWaitCap.OpenKettuRect.IsEmpty && !singleWaitCap.WaitActionRect(0).IsEmpty,
            "single waiting auth removes duplicate bottom arrow when 去处理 is shown");
        RenderAppearance(singleWaitCap,"wait-single-dedup-125");
        // Verify geometric morph frame rendering (compact -> expanded shell stays anchored & clips cleanly)
        var morphCap=new Capsule{job=Demo(0),active=1,expanded=true,notch=true,now=1095000};
        morphCap.morphing=true;morphCap.morphExpanding=true;morphCap.morphBottom=false;morphCap.morphAlign="center";
        morphCap.morphTargetW=396;morphCap.morphTargetH=98;morphCap.morphGhostW=252;morphCap.morphGhostH=32;
        morphCap.Width=396;morphCap.Height=98;
        morphCap.morphCurW=270;morphCap.morphCurH=48;morphCap.morphCurR=16;morphCap.morphTargetAlpha=0.35;morphCap.morphSlideY=4;
        var mMid=Checks.Draw(morphCap,1.25);
        morphCap.morphCurW=382;morphCap.morphCurH=92;morphCap.morphCurR=18;morphCap.morphTargetAlpha=0.92;morphCap.morphSlideY=0.5;
        var mEnd=Checks.Draw(morphCap,1.25);
        Checks.Check(mMid.Length>0 && !mMid.SequenceEqual(mEnd),"morph transition smoothly grows clipped shell");
        morphCap.morphing=false;
        // Verify Chinese outcome localization
        Checks.Check(Capsule.LocalizeOutcome("end_turn","done")=="正常结束" &&
            Capsule.LocalizeOutcome("cancelled","ended")=="已取消" &&
            Capsule.LocalizeOutcome("error","error")=="出错停下了" &&
            Capsule.LocalizeOutcome("max_tokens","limit")=="达到令牌上限" &&
            Capsule.LocalizeOutcome("max_turn_requests","limit")=="达到请求上限" &&
            Capsule.LocalizeOutcome("refusal","ended")=="模型拒绝","outcome strings localized to Chinese");
        // Verify calm dense row hover swap ("打开 ↗")
        var endedRow=Demo(0);endedRow.Completion=new RecentDoneRecord();endedRow.id="ended-calm";endedRow.Number=6;
        var denseJobs=Enumerable.Range(0,4).Select(i=>{var j=Demo(0);j.id="d"+i;j.Number=i+2;return j;}).Concat(new[]{endedRow}).ToArray();
        var denseCap=new Capsule{job=Demo(0),others=denseJobs,expanded=true,active=5,now=1095000};
        denseCap.appearance.Motion=false;
        Checks.Check(denseCap.CompactRows && denseCap.CardWidth==396,"dense list locks to V27 normal 396px width");
        var calmCold=Checks.Draw(denseCap,1.25);
        var endedRect=denseCap.RowRect(5);
        denseCap.UpdateHoverRow(new Point(80,endedRect.Top+12));
        Checks.Check(!calmCold.SequenceEqual(Checks.Draw(denseCap,1.25)),"calm dense row changes on hover (打开 ↗)");
        denseCap.UpdateHoverRow(null);
        // Verify tray pin menu item toggles explicitPinned
        Checks.Check(pinItem!=null && pinItem.Text=="固定展开","tray menu includes 固定展开");
        // Verify non-approval Enter collapses selected session row
        var enterJob=Demo(0);enterJob.id="ent1";
        ApplySync(new PulseSync{sessions=new[]{enterJob}});
        TogglePin();Present(100,false);
        ui.selectedIndex=0;
        Checks.Check(HandleKey(System.Windows.Input.Key.Enter) && !explicitPinned,"Enter on non-approval selected row triggers collapse/open");
        requireLeaveBeforeHover=false;
        CheckV27Views();
    }
    static RenderTargetBitmap RenderOnBackdrop(Capsule cap,double pad=24){
        double w=cap.CardWidth,h=cap.CardHeight;
        cap.Width=w;cap.Height=h;
        cap.Measure(new Size(w,h));cap.Arrange(new Rect(0,0,w,h));
        cap.InvalidateVisual();cap.UpdateLayout();
        var part=new RenderTargetBitmap((int)Math.Round(w*2),(int)Math.Round(h*2),192,192,PixelFormats.Pbgra32);
        part.Render(cap);part.Freeze();
        double tw=w+pad*2,th=h+pad*2;
        var dv=new DrawingVisual();
        using(var dc=dv.RenderOpen()){
            var bg=new LinearGradientBrush(Color.FromRgb(24,29,42),Color.FromRgb(14,17,24),90);
            dc.DrawRectangle(bg,null,new Rect(0,0,tw,th));
            dc.DrawImage(part,new Rect(pad,pad,w,h));
        }
        var bmp=new RenderTargetBitmap((int)Math.Round(tw*2),(int)Math.Round(th*2),192,192,PixelFormats.Pbgra32);
        bmp.Render(dv);bmp.Freeze();
        return bmp;
    }
    RenderTargetBitmap RenderWindowOnBackdrop(double pad=24){
        var shot=CaptureWholeWindow(1.0);
        double w=ui.CardWidth,h=ui.CardHeight;
        double tw=w+pad*2,th=h+pad*2;
        var dv=new DrawingVisual();
        using(var dc=dv.RenderOpen()){
            var bg=new LinearGradientBrush(Color.FromRgb(24,29,42),Color.FromRgb(14,17,24),90);
            dc.DrawRectangle(bg,null,new Rect(0,0,tw,th));
            dc.DrawImage(shot,new Rect(pad,pad,w,h));
        }
        var bmp=new RenderTargetBitmap((int)Math.Round(tw*2),(int)Math.Round(th*2),192,192,PixelFormats.Pbgra32);
        bmp.Render(dv);bmp.Freeze();
        return bmp;
    }
    void CheckV27Views(){
        long now=NativeStdio.NowMs;
        // 1. Verify three size tiers (small / normal / large) exact DIP dimensions
        var sizeCap=new Capsule{job=Demo(0),active=1,expanded=false};
        sizeCap.options.Size="small";
        Checks.Check(sizeCap.CardWidth==232 && sizeCap.CardHeight==28,"V27 small collapsed 232x28");
        sizeCap.expanded=true;
        Checks.Check(sizeCap.CardWidth==364,"V27 small expanded width 364");
        sizeCap.options.Size="normal";sizeCap.expanded=false;
        Checks.Check(sizeCap.CardWidth==252 && sizeCap.CardHeight==32,"V27 normal collapsed 252x32");
        sizeCap.expanded=true;
        Checks.Check(sizeCap.CardWidth==396,"V27 normal expanded width 396");
        sizeCap.options.Size="large";sizeCap.expanded=false;
        Checks.Check(sizeCap.CardWidth==280 && sizeCap.CardHeight==36,"V27 large collapsed 280x36");
        sizeCap.expanded=true;
        Checks.Check(sizeCap.CardWidth==420,"V27 large expanded width 420");

        // 2. Build realistic V27 Multi-Session fixture (Bot group 研发管家 + independent session + recentDone)
        var multiFrame=new PulseSync{
            at=now,
            settings=new PulseOptions{ShowTitles=true,ShowPlan=true,ShowModel=true,ShowSource=true,ShowDuration=true,CapsuleMotion=false},
            bots=new[]{new BotInfo{id="bot-dev",name="研发管家",handle="@dev",agent="codex",sessionId="s-main",working=1,needsUser=1}},
            sessions=new[]{
                new SessionRecord{id="s-main",origin="bot_main",botId="bot-dev",agent="codex",model="gpt-5.2-codex",
                    title="研发管家",state="running",doing=true,turnStartedAt=now-180000},
                new SessionRecord{id="s-wait",origin="bot_work",botId="bot-dev",parentId="s-main",agent="claude",
                    model="claude-sonnet-4",projectName="kettu-plugins",title="部署脚本权限确认",
                    state="awaiting_permission",waiting=true,waitingKind="permission",turnStartedAt=now-45000},
                new SessionRecord{id="s-run",origin="bot_work",botId="bot-dev",parentId="s-main",agent="antigravity",
                    model="gemini-2.5-pro",projectName="kettu-plugins",title="升级 Windows V27 灵动岛样式",
                    state="running",doing=true,activity=new SessionActivity{kind="edit"},turnStartedAt=now-125000},
                new SessionRecord{id="s-solo",origin="user",agent="codex",model="gpt-5.2-codex",
                    projectName="gas-assistant",title="整理气田问答检索索引",
                    state="running",doing=true,activity=new SessionActivity{kind="read"},
                    plan=new Plan{done=3,total=5,current=4,step="写入向量分片并校验召回"},turnStartedAt=now-95000}
            },
            recentDone=new[]{
                new RecentDoneRecord{id="d1",sessionId="old1",agent="codex",botId="bot-dev",botName="研发管家",title="修复 stdio 帧分包边界",outcome="end_turn",endedAt=now-120000},
                new RecentDoneRecord{id="d2",sessionId="old2",agent="gemini",botId="bot-dev",botName="研发管家",title="核对 0.1.98 插件清单",outcome="end_turn",endedAt=now-360000}
            },
            approvals=new[]{
                new ApprovalCard{id="req_8f2a1c",token="tok-v27-1",title="部署脚本权限确认",tool="shell",
                    command="powershell -NoProfile -File .\\scripts\\deploy.ps1 -Env staging --dry-run",
                    paths=new[]{"F:\\Desktop\\personal\\project\\kettu-plugins\\scripts\\deploy.ps1"},
                    verifiedSession=false,expiresAt=now+115000}
            }
        };
        var multiState=new MonitorState();
        multiState.Next(multiFrame,10,now);

        // View 1: V27 Collapsed Capsule showcase (normal Bot + todo/run, solo plan, privacy mode, notch, 3 sizes)
        var capSheet=new DrawingVisual();
        using(var dc=capSheet.RenderOpen()){
            var bg=new LinearGradientBrush(Color.FromRgb(24,29,42),Color.FromRgb(14,17,24),90);
            dc.DrawRectangle(bg,null,new Rect(0,0,460,340));
            var variants=new Tuple<string,Capsule>[]{
                Tuple.Create("标准 · Bot 焦点（待办 | 运行）",new Capsule{
                    job=multiState.jobs[0],groups=multiState.Groups,active=2,waiting=1,approvalCount=1,
                    options=new PulseOptions{ShowTitles=true,Size="normal",CapsuleMotion=false},now=now}),
                Tuple.Create("标准 · 贴顶刘海（Notch）",new Capsule{
                    job=multiState.jobs[0],groups=multiState.Groups,active=2,waiting=1,approvalCount=1,notch=true,
                    options=new PulseOptions{ShowTitles=true,Size="normal",Style="notch",CapsuleMotion=false},now=now}),
                Tuple.Create("隐私模式（隐藏任务名）",new Capsule{
                    job=multiState.jobs[0],groups=multiState.Groups,active=2,waiting=1,approvalCount=1,
                    options=new PulseOptions{ShowTitles=false,Size="normal",CapsuleMotion=false},now=now}),
                Tuple.Create("轻巧（small 232×28）· 单任务计划",new Capsule{
                    job=multiFrame.sessions[3],active=1,waiting=0,
                    options=new PulseOptions{ShowTitles=true,Size="small",ShowPlan=true,CapsuleMotion=false},now=now}),
                Tuple.Create("大字（large 280×36）· Bot 焦点",new Capsule{
                    job=multiState.jobs[0],groups=multiState.Groups,active=2,waiting=1,approvalCount=1,
                    options=new PulseOptions{ShowTitles=true,Size="large",CapsuleMotion=false},now=now})
            };
            double vy=18;
            foreach(var v in variants){
                var lbl=new FormattedText(v.Item1,System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),
                    FlowDirection.LeftToRight,UiFonts.Regular,11,Capsule.Ink("9EA8B8"),2.0);
                dc.DrawText(lbl,new Point(22,vy));
                var c=v.Item2;
                double cw=c.CardWidth,ch=c.CardHeight;
                c.Width=cw;c.Height=ch;c.Measure(new Size(cw,ch));c.Arrange(new Rect(0,0,cw,ch));c.UpdateLayout();
                var bmp=new RenderTargetBitmap((int)Math.Round(cw*2),(int)Math.Round(ch*2),192,192,PixelFormats.Pbgra32);
                bmp.Render(c);bmp.Freeze();
                dc.DrawImage(bmp,new Rect(22,vy+16,cw,ch));
                vy+=16+ch+14;
            }
        }
        var capImg=new RenderTargetBitmap(920,680,192,192,PixelFormats.Pbgra32);
        capImg.Render(capSheet);capImg.Freeze();
        SaveAppearanceImage(capImg,"v27-capsule");
        Checks.Check(new FileInfo("v27-capsule.png").Length>2048,"V27 capsule preview rendered");

        // View 2: V27 Multi-Session (default expanded)
        var multiCap=new Capsule{
            job=multiState.jobs[0],others=multiState.OtherRows(false),groups=multiState.Groups,
            recentDone=multiFrame.recentDone,expanded=true,active=2,waiting=1,approvalCount=1,
            options=multiFrame.settings,now=now
        };
        multiCap.appearance.Motion=false;
        var multiImg=RenderOnBackdrop(multiCap,24);
        SaveAppearanceImage(multiImg,"v27-multi");
        Checks.Check(new FileInfo("v27-multi.png").Length>4096,"V27 multi-session preview rendered");
        // Verify Bot collapse hides running child while preserving waiting child, and Completed toggle expands 2-col grid
        double hOpen=multiCap.CardHeight;
        string hitBot=multiCap.HitBotHeader(new Point(multiCap.RightX-5,62));
        Checks.Check(hitBot=="bot-dev","V27 bot header hit test detects bot-dev");
        multiCap.ToggleBotCollapse(hitBot);
        double hFolded=multiCap.CardHeight;
        Checks.Check(hFolded<hOpen && multiCap.WaitActionAt(new Point(multiCap.RightX-20,115))!=null,
            "V27 collapsed bot hides running child while keeping waiting child + 去处理 visible");
        multiCap.doneExpanded=true;
        var multiDoneImg=RenderOnBackdrop(multiCap,24);
        SaveAppearanceImage(multiDoneImg,"v27-multi-states");
        Checks.Check(multiCap.CardHeight>hFolded,"V27 completed section expands history rows");

        // View 3: Single task with inline details and progress
        var singleJob=multiFrame.sessions[3];
        var singleCap=new Capsule{
            job=singleJob,expanded=true,active=1,waiting=0,
            options=new PulseOptions{ShowTitles=true,ShowPlan=true,ShowModel=true,ShowSource=true,ShowDuration=true,CapsuleMotion=false},
            now=now
        };
        singleCap.appearance.Motion=false;
        Checks.Check(singleCap.IsSingleExpanded && singleCap.CardWidth==396,"V27 single task card width 396");
        double hSingleCompact=singleCap.CardHeight;
        var singleImg=RenderOnBackdrop(singleCap,24);
        Checks.Check(singleCap.RowDetails(singleJob,300,11)=="本机 · gpt-5.2-codex · 1m","single task inline details");
        var noPlanJob=new SessionRecord{id="np",agent="codex",model="gpt-5.2-codex",title="普通对话任务",state="running",doing=true,activity=new SessionActivity{kind="think"}};
        singleCap.job=noPlanJob;
        Checks.Check(singleCap.CardHeight<hSingleCompact,"V27 single task without plan omits progress bar");

        SaveAppearanceImage(singleImg,"v27-single");
        Checks.Check(new FileInfo("v27-single.png").Length>3072,"V27 single task preview rendered");

        // View 4: V27 Command Approval Card (unverified with/without paths, verified Bot, verified solo & narrow small tier)
        Action<string> verifyApprovalLayout=tag=>{
            VerifyWholeWindowDpi("approval-"+tag);
            var backRect=ui.ApprovalBackRect;
            Checks.Check(!backRect.IsEmpty && backRect.Width>=24 && backRect.Height>=24 &&
                ui.HitApprovalBack(new Point(backRect.X+backRect.Width/2.0,backRect.Y+backRect.Height/2.0)),
                "approval "+tag+" header back arrow has sufficient hit area");
            var coldHeader=Checks.Draw(ui,1.25);
            ui.UpdateHoverRow(new Point(backRect.X+backRect.Width/2.0,backRect.Y+backRect.Height/2.0));
            var hotHeader=Checks.Draw(ui,1.25);
            ui.UpdateHoverRow(null);
            ui.InvalidateVisual();
            Checks.Check(!coldHeader.SequenceEqual(hotHeader),"approval "+tag+" header back arrow renders hover feedback");
            Func<DependencyObject,string,System.Windows.Controls.Border> findBorderByText=null;
            findBorderByText=(node,needle)=>{
                if(node==null)return null;
                var bd=node as System.Windows.Controls.Border;
                var tb=bd!=null?bd.Child as System.Windows.Controls.TextBlock:null;
                if(tb!=null && tb.Text==needle)return bd;
                int n=VisualTreeHelper.GetChildrenCount(node);
                for(int i=0;i<n;i++){
                    var found=findBorderByText(VisualTreeHelper.GetChild(node,i),needle);
                    if(found!=null)return found;
                }
                return null;
            };
            var openLink=findBorderByText(approvalHost,"打开 Kettu ↗");
            var denyBtn=findBorderByText(approvalHost,"拒绝");
            var allowBtn=findBorderByText(approvalHost,"允许一次");
            Checks.Check(openLink!=null && denyBtn!=null && allowBtn!=null && !CollectText(approvalHost).Contains("< 返回"),
                "approval "+tag+" separates header back, title-row 打开 Kettu ↗, and bottom 拒绝/允许一次");
            var openPt=openLink.TranslatePoint(new Point(0,0),ui);
            var denyPt=denyBtn.TranslatePoint(new Point(0,0),ui);
            var allowPt=allowBtn.TranslatePoint(new Point(0,0),ui);
            var bottomPanel=VisualTreeHelper.GetParent(denyBtn) as System.Windows.Controls.Panel;
            Checks.Check(bottomPanel!=null && bottomPanel.Children.Count==2 &&
                openPt.Y<Capsule.ApprovalHeader+36 && openPt.X>ui.CardWidth*0.55 &&
                denyPt.Y>openPt.Y+60 && Math.Abs(denyPt.Y-allowPt.Y)<0.5 &&
                Math.Abs(denyBtn.ActualHeight-allowBtn.ActualHeight)<0.5 &&
                denyBtn.ActualHeight>=30 && allowPt.X>denyPt.X+denyBtn.ActualWidth+6 &&
                allowBtn.ActualWidth<=125 && allowPt.X+allowBtn.ActualWidth<=ui.RightX+1,
                "approval "+tag+" aligns equal-height compact 拒绝/允许一次 at bottom and 打开 Kettu ↗ on title row right");
        };
        var unverifiedCard=multiFrame.approvals[0];
        ApplySync(multiFrame);
        OpenApproval();
        Present(200,false);
        string unvText=CollectText(approvalHost);
        Checks.Check(unvText.Contains("会话标题") && unvText.Contains(unverifiedCard.title) &&
            !unvText.Contains("仅收到会话标题") && !unvText.Contains("无法确认所属会话") &&
            !unvText.Contains("BOT") && !state.IsVerifiedApproval(unverifiedCard) &&
            unvText.Contains("涉及路径") && unvText.Contains("打开 Kettu ↗") &&
            unvText.Contains("拒绝") && unvText.Contains("允许一次") &&
            !unvText.Contains("始终允许") && unvText.Contains("复制"),
            "V27 unverified approval shows 会话标题 without redundant warning, keeps 拒绝, 允许一次 and 打开 Kettu ↗");
        verifyApprovalLayout("withpath");
        SaveAppearanceImage(RenderWindowOnBackdrop(24),"v27-approval");
        Checks.Check(new FileInfo("v27-approval.png").Length>4096,"V27 unverified approval preview rendered");
        // Clicking header back arrow closes approval drawer without consuming pending approval
        var backCenter=new Point(ui.ApprovalBackRect.X+ui.ApprovalBackRect.Width/2.0,ui.ApprovalBackRect.Y+ui.ApprovalBackRect.Height/2.0);
        PressAt(backCenter,1);
        Checks.Check(approvalOpen,"approval back arrow ignores mouse down");
        ReleaseAt(backCenter);
        Checks.Check(!approvalOpen && ui.ApprovalBackRect.IsEmpty && PendingApprovalCount()==1,
            "approval header back arrow closes drawer without approving or denying");

        // Unverified card with empty paths (matches user screenshot scenario) hides entire paths block
        var noPathFrame=new PulseSync{
            at=now+500,
            settings=multiFrame.settings,
            bots=multiFrame.bots,
            sessions=multiFrame.sessions,
            approvals=new[]{
                new ApprovalCard{id="req_7a1c09",token="tok-v27-nopath",title="执行 Get-Command Get-FileHash",tool="shell",
                    command="Get-Command Get-FileHash | Select-Object Name, Source",
                    paths=new string[0],verifiedSession=false,expiresAt=now+175000}
            }
        };
        ApplySync(noPathFrame);
        OpenApproval();
        Present(200.5,false);
        string noPathText=CollectText(approvalHost);
        Checks.Check(noPathText.Contains("会话标题") && noPathText.Contains("执行 Get-Command Get-FileHash") &&
            !noPathText.Contains("仅收到会话标题") && !noPathText.Contains("无法确认所属会话") &&
            !noPathText.Contains("涉及路径") && !noPathText.Contains("未提供路径") &&
            noPathText.Contains("req_7a1c09") && noPathText.Contains("拒绝") &&
            noPathText.Contains("允许一次") && noPathText.Contains("打开 Kettu ↗") && !noPathText.Contains("始终允许"),
            "V27 unverified no-path approval hides path block and redundant warning while showing 拒绝, 允许一次 and 打开 Kettu ↗");
        verifyApprovalLayout("nopath");
        SaveAppearanceImage(RenderWindowOnBackdrop(24),"v27-approval-nopath");
        Checks.Check(new FileInfo("v27-approval-nopath.png").Length>4096,"V27 unverified no-path approval preview rendered");

        // Narrow (small 364px) approval card with long title ellipsis, countdown and paths
        var narrowFrame=new PulseSync{
            at=now+750,
            settings=new PulseOptions{Size="small",ShowTitles=true,ShowPlan=true,ShowModel=true,ShowSource=true,ShowDuration=true,CapsuleMotion=false},
            bots=multiFrame.bots,
            sessions=multiFrame.sessions,
            approvals=new[]{
                new ApprovalCard{id="req_narrow1",token="tok-v27-narrow",
                    title="这是一个非常长的会话标题用来验证窄版审批卡在右侧打开链接存在时正确省略不挤压",tool="shell",
                    command="powershell -NoProfile -Command \"Get-FileHash .\\windows\\kettu-pulse\\out\\KettuPulse.exe\"",
                    paths=new[]{"F:\\Desktop\\personal\\project\\kettu-plugins\\windows\\kettu-pulse\\PulseActions.cs"},
                    verifiedSession=false,expiresAt=now+95000}
            }
        };
        ApplySync(narrowFrame);
        OpenApproval();
        Present(200.75,false);
        Checks.Check(ui.CardWidth==364,"V27 narrow approval card uses small 364px width");
        verifyApprovalLayout("narrow");
        SaveAppearanceImage(RenderWindowOnBackdrop(24),"v27-approval-narrow");
        Checks.Check(new FileInfo("v27-approval-narrow.png").Length>4096,"V27 narrow approval preview rendered");

        // Verified Bot session shows real session title, dynamic Bot name, real project name, 拒绝, 允许一次 & 打开 Kettu ↗
        var verifiedFrame=new PulseSync{
            at=now+1000,
            settings=multiFrame.settings,
            bots=multiFrame.bots,
            sessions=multiFrame.sessions,
            approvals=new[]{
                new ApprovalCard{id="req_9c4b2e",token="tok-v27-2",title="运行全量单元测试",tool="shell",
                    command="powershell -NoProfile -ExecutionPolicy Bypass -File .\\windows\\kettu-pulse\\build.ps1",
                    paths=new[]{"F:\\Desktop\\personal\\project\\kettu-plugins\\windows\\kettu-pulse"},
                    verifiedSession=true,sessionId="s-run",expiresAt=now+175000}
            }
        };
        ApplySync(verifiedFrame);
        OpenApproval();
        Present(201,false);
        string verText=CollectText(approvalHost);
        Checks.Check(!verText.Contains("无法确认所属会话") && !verText.Contains("研发管家派发") &&
            verText.Contains("升级 Windows V27 灵动岛样式") && verText.Contains("研发管家") &&
            verText.Contains("kettu-plugins") && verText.Contains("允许一次") &&
            verText.Contains("拒绝") && verText.Contains("打开 Kettu ↗") && verText.Contains("复制"),
            "V27 verified Bot approval shows real session, dynamic Bot, project, 拒绝, 允许一次 and 打开 Kettu ↗");
        verifyApprovalLayout("verified");
        SaveAppearanceImage(RenderWindowOnBackdrop(24),"v27-approval-verified");
        Checks.Check(new FileInfo("v27-approval-verified.png").Length>4096,"V27 verified approval preview rendered");

        // Verified ordinary non-Bot session with empty paths shows real session & project without BOT badge or path block
        var verifiedSoloFrame=new PulseSync{
            at=now+1500,
            settings=multiFrame.settings,
            bots=multiFrame.bots,
            sessions=multiFrame.sessions,
            approvals=new[]{
                new ApprovalCard{id="req_5b8e11",token="tok-v27-3",title="通知标题不替代真实会话",tool="shell",
                    command="Get-Command Get-FileHash",
                    paths=new string[0],verifiedSession=true,sessionId="s-solo",expiresAt=now+175000}
            }
        };
        ApplySync(verifiedSoloFrame);
        OpenApproval();
        Present(201.5,false);
        string soloVerText=CollectText(approvalHost);
        Checks.Check(soloVerText.Contains("整理气田问答检索索引") && soloVerText.Contains("gas-assistant") &&
            !soloVerText.Contains("BOT") && !soloVerText.Contains("研发管家") &&
            !soloVerText.Contains("涉及路径") && !soloVerText.Contains("未提供路径") &&
            soloVerText.Contains("允许一次") && soloVerText.Contains("拒绝") && soloVerText.Contains("打开 Kettu ↗"),
            "V27 verified ordinary session shows real session & project without BOT badge or empty path block");
        verifyApprovalLayout("verified-solo");
        SaveAppearanceImage(RenderWindowOnBackdrop(24),"v27-approval-verified-solo");
        Checks.Check(new FileInfo("v27-approval-verified-solo.png").Length>4096,"V27 verified solo approval preview rendered");
        CloseApproval(false);
        CheckNotchGeometryAndShadow(multiFrame,multiState,now);

        // View 5: In-place reused sidebar project sessions (origin="user", parentId=null) nested under their Bots
        var reusedFrame=new PulseSync{
            at=now,
            settings=new PulseOptions{ShowTitles=true,ShowPlan=true,ShowModel=true,ShowSource=true,ShowDuration=true,CapsuleMotion=false},
            bots=new[]{
                new BotInfo{id="bot-dev",name="研发管家",handle="@dev",agent="codex",sessionId="main-dev",working=2,needsUser=0},
                new BotInfo{id="bot-ops",name="运维助手",handle="@ops",agent="claude",sessionId="main-ops",working=1,needsUser=1}
            },
            sessions=new[]{
                new SessionRecord{id="main-dev",origin="bot_main",botId="bot-dev",agent="codex",title="研发管家",state="ready"},
                new SessionRecord{id="proj-reused",origin="user",parentId=null,botId="bot-dev",agent="antigravity",
                    model="gemini-4-neon",projectName="kettu-plugins",title="修复 Bot 复用项目会话树形归属",
                    state="running",doing=true,activity=new SessionActivity{kind="edit"},turnStartedAt=now-85000},
                new SessionRecord{id="sub-under-reused",origin="subagent",parentId="proj-reused",botId=null,agent="codex",
                    model="gpt-5.2-codex",title="核对 0.1.101 插件接口与测试",
                    state="running",doing=true,activity=new SessionActivity{kind="read"},turnStartedAt=now-40000},
                new SessionRecord{id="ops-reused",origin="user",parentId=null,botId="bot-ops",agent="claude",
                    model="claude-sonnet-4",projectName="infra",title="核验发布前权限清单",
                    state="awaiting_permission",waiting=true,waitingKind="permission",turnStartedAt=now-30000},
                new SessionRecord{id="solo-user",origin="user",parentId=null,botId=null,agent="gemini",
                    model="gemini-2.5-pro",projectName="notes",title="普通独立用户会话",
                    state="running",doing=true,activity=new SessionActivity{kind="write"},turnStartedAt=now-65000},
                new SessionRecord{id="unknown-bot",origin="user",parentId=null,botId="stale-bot",agent="codex",
                    title="未知 Bot 归属回退独立",state="running",doing=true,turnStartedAt=now-20000}
            }
        };
        var reusedState=new MonitorState();
        reusedState.Next(reusedFrame,20,now);
        var devGroup=reusedState.Groups.Bots.Single(b=>b.Bot.id=="bot-dev");
        var opsGroup=reusedState.Groups.Bots.Single(b=>b.Bot.id=="bot-ops");
        Checks.Check(devGroup.Children.Select(c=>c.id).SequenceEqual(new[]{"proj-reused","sub-under-reused"}),
            "in-place reused project session and its subagent nest under bot-dev");
        Checks.Check(opsGroup.Children.Select(c=>c.id).SequenceEqual(new[]{"ops-reused"}),
            "second Bot reused project session nests under bot-ops");
        Checks.Check(reusedState.Groups.Independent.Select(s=>s.id).SequenceEqual(new[]{"solo-user","unknown-bot"}),
            "ordinary independent and unknown-bot sessions remain outside Bot groups");
        var reusedCap=new Capsule{
            job=reusedState.jobs[0],others=reusedState.OtherRows(false),groups=reusedState.Groups,
            expanded=true,active=4,waiting=1,options=reusedFrame.settings,now=now
        };
        reusedCap.appearance.Motion=false;
        Checks.Check(reusedCap.HasStructuredGroups && !reusedCap.IsSingleExpanded,"reused project sessions render as structured Bot tree");
        SaveAppearanceImage(RenderOnBackdrop(reusedCap,24),"v27-bot-reused-tree");
        Checks.Check(new FileInfo("v27-bot-reused-tree.png").Length>4096,"V27 bot reused tree preview rendered");
        // Single active reused child under a Bot with idle main still renders tree (not flattened single card)
        var singleReusedFrame=new PulseSync{
            at=now,settings=reusedFrame.settings,
            bots=new[]{new BotInfo{id="bot-dev",name="研发管家",sessionId=null,working=1}},
            sessions=new[]{reusedFrame.sessions[1]}
        };
        var singleReusedState=new MonitorState();
        singleReusedState.Next(singleReusedFrame,21,now);
        var singleReusedCap=new Capsule{
            job=singleReusedState.jobs[0],groups=singleReusedState.Groups,expanded=true,active=1,waiting=0,
            options=reusedFrame.settings,now=now
        };
        Checks.Check(singleReusedCap.HasStructuredGroups && !singleReusedCap.IsSingleExpanded,
            "single active reused Bot child keeps Bot tree view even when Bot has no main sessionId");
        CheckHistoryBotTree(now);
        CheckWaitActionDispatch(now);
    }
    static RenderTargetBitmap RenderOnLightBackdrop(Capsule cap,double padX=48,double padTop=0,double padBottom=48){
        double w=cap.CardWidth,h=cap.CardHeight;
        cap.Width=w;cap.Height=h;
        cap.Measure(new Size(w,h));cap.Arrange(new Rect(0,0,w,h));
        cap.InvalidateVisual();cap.UpdateLayout();
        double tw=w+padX*2,th=h+padTop+padBottom;
        var host=new System.Windows.Controls.Grid{
            Width=tw,Height=th,
            Background=new LinearGradientBrush(Color.FromRgb(234,240,247),Color.FromRgb(218,227,238),90)
        };
        cap.HorizontalAlignment=HorizontalAlignment.Left;
        cap.VerticalAlignment=VerticalAlignment.Top;
        cap.Margin=new Thickness(padX,padTop,0,0);
        host.Children.Add(cap);
        host.Measure(new Size(tw,th));host.Arrange(new Rect(0,0,tw,th));host.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)Math.Round(tw*2),(int)Math.Round(th*2),192,192,PixelFormats.Pbgra32);
        bmp.Render(host);bmp.Freeze();
        host.Children.Clear();
        cap.Margin=new Thickness(0);
        return bmp;
    }
    RenderTargetBitmap RenderWindowOnLightBackdrop(double padX=48,double padTop=0,double padBottom=48){
        double w=ui.CardWidth,h=ui.CardHeight;
        var box=(System.Windows.Controls.Viewbox)Content;
        box.Measure(new Size(w,h));box.Arrange(new Rect(0,0,w,h));
        root.UpdateLayout();
        double tw=w+padX*2,th=h+padTop+padBottom;
        var dv=new DrawingVisual();
        using(var dc=dv.RenderOpen()){
            var bg=new LinearGradientBrush(Color.FromRgb(234,240,247),Color.FromRgb(218,227,238),90);
            dc.DrawRectangle(bg,null,new Rect(0,0,tw,th));
            dc.PushTransform(new TranslateTransform(padX,padTop));
            // Render ui directly (preserving outward concave ears and soft shadow beyond 0..w, 0..h)
            var uiShot=new DrawingVisual();
            using(var udc=uiShot.RenderOpen()){
                var vb=new VisualBrush(ui){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,
                    ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(-padX,-padTop,tw,th)};
                udc.DrawRectangle(vb,null,new Rect(-padX,-padTop,tw,th));
            }
            dc.DrawDrawing(uiShot.Drawing);
            if(approvalHost!=null && approvalHost.Visibility==Visibility.Visible && approvalHost.ActualWidth>1){
                var ahb=new VisualBrush(approvalHost){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top};
                dc.DrawRectangle(ahb,null,new Rect(ui.Pad,Capsule.ApprovalHeader+8,approvalHost.ActualWidth,approvalHost.ActualHeight));
            }
            dc.Pop();
        }
        var bmp=new RenderTargetBitmap((int)Math.Round(tw*2),(int)Math.Round(th*2),192,192,PixelFormats.Pbgra32);
        bmp.Render(dv);bmp.Freeze();
        return bmp;
    }
    void CheckNotchGeometryAndShadow(PulseSync multiFrame,MonitorState multiState,long now){
        // 1. Concave top shoulders for notch vs no shoulders for floating pill and bottom
        var cap=new Capsule{
            job=multiState.jobs[0],others=multiState.OtherRows(false),groups=multiState.Groups,
            recentDone=multiFrame.recentDone,expanded=true,active=2,waiting=1,approvalCount=1,
            notch=true,options=new PulseOptions{Style="notch",ShowTitles=true,ShowPlan=true,ShowModel=true,ShowSource=true,ShowDuration=true,CapsuleMotion=false},
            now=now
        };
        cap.appearance.Motion=false;
        var gNotch=cap.ShellGeometry(new Rect(0,0,396,280),cap.TargetRadius,true);
        Checks.Check(cap.TargetRadius==22.0 && cap.NotchEarFor(280,22.0)==13.0 &&
            Math.Abs(gNotch.Bounds.Left+13.0)<0.2 && Math.Abs(gNotch.Bounds.Right-409.0)<0.2 &&
            gNotch.FillContains(new Point(-5.0,1.0)) && !gNotch.FillContains(new Point(-5.0,5.0)) &&
            gNotch.FillContains(new Point(401.0,1.0)) && !gNotch.FillContains(new Point(401.0,5.0)),
            "top notch ShellGeometry has 13 DIP concave outward shoulders and 22 DIP bottom radius");
        // Compact notch & morph continuity
        cap.expanded=false;
        Checks.Check(cap.TargetRadius==15.0 && cap.NotchEarFor(32,15.0)==13.0 && cap.NotchEarFor(120,18.5)==13.0,
            "notch shoulders stay continuous across collapsed, morphing, and expanded states");
        // Floating pill (!notch) and bottom (morphBottom) never get top shoulders
        cap.notch=false;cap.expanded=true;
        var gFloat=cap.ShellGeometry(new Rect(0,0,396,280),cap.TargetRadius,true);
        Checks.Check(cap.NotchEarFor(280,cap.TargetRadius)==0 && Math.Abs(gFloat.Bounds.Left)<0.1 && Math.Abs(gFloat.Bounds.Right-396.0)<0.1,
            "floating capsule has no top shoulders");
        cap.notch=true;cap.morphBottom=true;
        var gBot=cap.ShellGeometry(new Rect(0,0,396,280),cap.TargetRadius,true);
        Checks.Check(cap.NotchEarFor(280,cap.TargetRadius)==0 && Math.Abs(gBot.Bounds.Left)<0.1 && Math.Abs(gBot.Bounds.Right-396.0)<0.1,
            "bottom mode has no top shoulders");
        cap.morphBottom=false;

        // 2. Render top-attached notch expanded list & collapsed notch on light blue-gray backdrop and verify shoulder + shadow pixels
        var expLight=RenderOnLightBackdrop(cap,48,0,48);
        SaveAppearanceImage(expLight,"v27-notch-expanded-light");
        Checks.Check(new FileInfo("v27-notch-expanded-light.png").Length>4096,"top notch expanded light-backdrop preview rendered");
        Func<RenderTargetBitmap,double,double,byte> lumAt=(bmp,dx,dy)=>{
            var px=new byte[4];
            bmp.CopyPixels(new Int32Rect((int)Math.Round(dx*2),(int)Math.Round(dy*2),1,1),px,4,0);
            return px[2]; // R channel on grayscale/blue-gray backdrop
        };
        double w=cap.CardWidth,h=cap.CardHeight;
        byte bgRef=lumAt(expLight,4,4);
        byte earTip=lumAt(expLight,48-5,1);
        byte earConcaveOut=lumAt(expLight,48-5,6);
        byte leftShadow=lumAt(expLight,48-10,h/2);
        byte rightShadow=lumAt(expLight,48+w+10,h/2);
        byte bottomShadow=lumAt(expLight,48+w/2,h+10);
        byte farBottom=lumAt(expLight,48+w/2,h+42);
        Checks.Check(earTip<45 && earConcaveOut>160 &&
            leftShadow<bgRef-6 && rightShadow<bgRef-6 && bottomShadow<bgRef-10 && farBottom>bottomShadow+8,
            "top notch light-backdrop render shows concave shoulders and soft fading side/bottom shadow");

        cap.expanded=false;
        var compactLight=RenderOnLightBackdrop(cap,48,0,40);
        SaveAppearanceImage(compactLight,"v27-notch-compact-light");
        Checks.Check(new FileInfo("v27-notch-compact-light.png").Length>2048,"top notch compact light-backdrop preview rendered");

        // 3. Render top-attached notch approval card (with paths + no paths) on light blue-gray backdrop
        var notchSettings=new PulseOptions{Style="notch",ShowTitles=true,ShowPlan=true,ShowModel=true,ShowSource=true,ShowDuration=true,CapsuleMotion=false};
        var notchAppFrame=new PulseSync{
            at=now+2000,settings=notchSettings,bots=multiFrame.bots,sessions=multiFrame.sessions,
            approvals=multiFrame.approvals
        };
        ApplySync(notchAppFrame);
        OpenApproval();
        Present(202,false);
        Checks.Check(ui.notch && ui.TargetRadius==22.0 && ui.NotchEarFor(ui.CardHeight,ui.TargetRadius)==13.0,
            "top notch approval card uses 13 DIP shoulders and 22 DIP bottom radius");
        var appLight=RenderWindowOnLightBackdrop(48,0,48);
        SaveAppearanceImage(appLight,"v27-notch-approval-light");
        Checks.Check(new FileInfo("v27-notch-approval-light.png").Length>4096,"top notch approval light-backdrop preview rendered");
        byte appEar=lumAt(appLight,48-5,1);
        byte appConcave=lumAt(appLight,48-5,6);
        byte appBotShadow=lumAt(appLight,48+ui.CardWidth/2,ui.CardHeight+10);
        Checks.Check(appEar<45 && appConcave>160 && appBotShadow<bgRef-10,
            "top notch approval light-backdrop render shows concave shoulders and bottom shadow");
        CloseApproval(false);

        // 4. Verify pure-blur shadow cache contains NO solid black source pixels & uses 96 DPI
        var expShadow=cap.GetOrBuildShadow(395,310,22,true,true,false);
        Checks.Check(expShadow!=null && expShadow.Image!=null &&
            Math.Abs(expShadow.Image.DpiX-96.0)<0.1 && Math.Abs(expShadow.Image.DpiY-96.0)<0.1,
            "shadow cache renders at exact 96 DPI without non-96 DPI Effect offset");
        {
            var sbmp=expShadow.Image;
            int sw=sbmp.PixelWidth,sh=sbmp.PixelHeight;
            var spx=new byte[sw*sh*4];
            sbmp.CopyPixels(spx,sw*4,0);
            byte maxShadowAlpha=0;
            for(int i=3;i<spx.Length;i+=4)if(spx[i]>maxShadowAlpha)maxShadowAlpha=spx[i];
            Checks.Check(maxShadowAlpha>20 && maxShadowAlpha<=80,
                "pure-blur shadow cache has soft shadow without baked opaque black body ("+maxShadowAlpha+")");
        }

        // 5. Real canvasMode (500x564) notch light-backdrop pixel regression across 100%/125%/150% DPI,
        //    scrolled list, and expand/collapse morph progress (with pre-warmed compact/expanded cache + ghost)
        Func<Capsule,double,RenderTargetBitmap> renderCanvasLight=(target,dpiScale)=>{
            double cw=target.Width,ch=target.Height;
            target.Measure(new Size(cw,ch));target.Arrange(new Rect(0,0,cw,ch));
            target.InvalidateVisual();target.UpdateLayout();
            var host=new System.Windows.Controls.Grid{
                Width=cw,Height=ch,
                Background=new LinearGradientBrush(Color.FromRgb(234,240,247),Color.FromRgb(218,227,238),90)
            };
            target.HorizontalAlignment=HorizontalAlignment.Left;
            target.VerticalAlignment=VerticalAlignment.Top;
            target.Margin=new Thickness(0);
            host.Children.Add(target);
            host.Measure(new Size(cw,ch));host.Arrange(new Rect(0,0,cw,ch));host.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)Math.Round(cw*dpiScale),(int)Math.Round(ch*dpiScale),
                96.0*dpiScale,96.0*dpiScale,PixelFormats.Pbgra32);
            bmp.Render(host);bmp.Freeze();
            host.Children.Clear();
            return bmp;
        };
        Action<RenderTargetBitmap,Capsule,double,double,double,double,string> assertCleanNotchOutside=(bmp,target,dpiScale,cw,ch,r,tag)=>{
            int bw=bmp.PixelWidth,bh=bmp.PixelHeight;
            var px=new byte[bw*bh*4];
            bmp.CopyPixels(px,bw*4,0);
            Func<double,double,byte> sampleR=(dx,dy)=>{
                int ix=Math.Max(0,Math.Min(bw-1,(int)Math.Floor(dx*dpiScale)));
                int iy=Math.Max(0,Math.Min(bh-1,(int)Math.Floor(dy*dpiScale)));
                return px[(iy*bw+ix)*4+2];
            };
            double sx=target.CardOriginX(target.Width,cw,target.morphAlign);
            double sy=target.CardOriginY(target.Height,ch,target.morphBottom);
            var shell=target.ShellGeometry(new Rect(sx+.5,sy,Math.Max(1,cw-1.0),Math.Max(1,ch-.5)),r,true);
            byte refBg=sampleR(4,4);
            // Verify single top concave shoulders are present at top edge (y=0.5) and concave out at y=6
            byte lEar=sampleR(sx-5,0.5), rEar=sampleR(sx+cw+5,0.5);
            byte lOut=sampleR(sx-5,6.5), rOut=sampleR(sx+cw+5,6.5);
            Checks.Check(lEar<55 && rEar<55 && lOut>160 && rOut>160,
                tag+" keeps single top pair of outward concave shoulders (lEar="+lEar+",rEar="+rEar+",lOut="+lOut+",rOut="+rOut+")");
            // Verify soft shadow on sides and bottom
            byte lSh=sampleR(sx-10,Math.Min(ch-4,Math.Max(18,ch/2))), rSh=sampleR(sx+cw+10,Math.Min(ch-4,Math.Max(18,ch/2)));
            byte bSh=sampleR(sx+cw/2,ch+10), farB=sampleR(sx+cw/2,Math.Min(target.Height-4,ch+44));
            Checks.Check(lSh<refBg-4 && rSh<refBg-4 && bSh<refBg-8 && farB>bSh+6,
                tag+" preserves soft fading side and bottom shadow");
            // Scan EVERY pixel outside the single shell silhouette (+2.5 DIP AA guard): ZERO dark/black spikes or stray ears!
            byte minOutsideR=255;
            double worstX=0,worstY=0;
            for(int iy=0;iy<bh;iy++){
                double dy=(iy+0.5)/dpiScale;
                for(int ix=0;ix<bw;ix++){
                    double dx=(ix+0.5)/dpiScale;
                    if(dx>=sx-16 && dx<=sx+cw+16 && dy<=ch+3){
                        if(shell.FillContains(new Point(dx,dy)) ||
                            shell.FillContains(new Point(dx-2.5,dy)) || shell.FillContains(new Point(dx+2.5,dy)) ||
                            shell.FillContains(new Point(dx,dy-2.5)) || shell.FillContains(new Point(dx,dy+2.5)))
                            continue;
                    }
                    byte rVal=px[(iy*bw+ix)*4+2];
                    if(rVal<minOutsideR){minOutsideR=rVal;worstX=dx;worstY=dy;}
                }
            }
            Checks.Check(minOutsideR>=145,
                tag+" has zero stray dark/black triangles or lines outside notch body (minOutsideR="+minOutsideR+" at "+worstX.ToString("F1")+","+worstY.ToString("F1")+")");
        };

        var canvasCap=new Capsule{
            job=multiState.jobs[0],others=multiState.OtherRows(false),groups=multiState.Groups,
            recentDone=multiState.HistoryItems,expanded=false,active=2,waiting=1,approvalCount=1,
            notch=true,canvasMode=true,morphAlign="center",Width=500,Height=564,
            options=notchSettings,now=now
        };
        canvasCap.appearance.Motion=false;
        // Pre-warm shadowCache with compact notch first (exact real Windows startup sequence!)
        var compactCanvas125=renderCanvasLight(canvasCap,1.25);
        assertCleanNotchOutside(compactCanvas125,canvasCap,1.25,canvasCap.CompactW,canvasCap.CompactH,canvasCap.TargetRadius,"canvas-compact-125");
        // Capture compact ghost via RenderCard (same as Monitor.CaptureGhost)
        BitmapSource compactGhost;
        {
            double gw=canvasCap.CompactW,gh=canvasCap.CompactH;
            var gdv=new DrawingVisual();
            using(var gdc=gdv.RenderOpen())canvasCap.RenderCard(gdc,gw,gh);
            var grtb=new RenderTargetBitmap((int)Math.Ceiling(gw*1.25),(int)Math.Ceiling(gh*1.25),120,120,PixelFormats.Pbgra32);
            grtb.Render(gdv);grtb.Freeze();compactGhost=grtb;
        }
        // Switch to expanded notch and verify across 100%, 125%, 150% DPI
        canvasCap.expanded=true;
        double expW=canvasCap.CardWidth,expH=canvasCap.CardHeight,expR=canvasCap.TargetRadius;
        foreach(double sc in new[]{1.0,1.25,1.5}){
            var expCanvas=renderCanvasLight(canvasCap,sc);
            assertCleanNotchOutside(expCanvas,canvasCap,sc,expW,expH,expR,"canvas-expanded-"+(int)(sc*100));
            if(Math.Abs(sc-1.25)<0.01)SaveAppearanceImage(expCanvas,"v27-notch-canvas-125");
        }
        // Expanding morph (compact -> expanded) at u = 0.20, 0.45, 0.75 (where old shadowCache stretch bled at y≈34 DIP!)
        canvasCap.morphing=true;canvasCap.morphExpanding=true;
        canvasCap.morphTargetW=expW;canvasCap.morphTargetH=expH;
        canvasCap.morphGhost=compactGhost;canvasCap.morphGhostW=canvasCap.CompactW;canvasCap.morphGhostH=canvasCap.CompactH;
        foreach(double u in new[]{0.20,0.45,0.75}){
            canvasCap.morphCurW=canvasCap.CompactW+(expW-canvasCap.CompactW)*u;
            canvasCap.morphCurH=canvasCap.CompactH+(expH-canvasCap.CompactH)*u;
            canvasCap.morphCurR=15.0+(expR-15.0)*u;
            canvasCap.morphGhostAlpha=Math.Max(0,1.0-u/0.24);
            canvasCap.morphTargetAlpha=u;
            var morphBmp=renderCanvasLight(canvasCap,1.25);
            assertCleanNotchOutside(morphBmp,canvasCap,1.25,canvasCap.morphCurW,canvasCap.morphCurH,canvasCap.morphCurR,"canvas-morph-expand-"+(int)(u*100));
            if(Math.Abs(u-0.45)<0.01)SaveAppearanceImage(morphBmp,"v27-notch-morph-125");
        }
        // Collapsing morph (expanded -> compact) at u = 0.25, 0.55, 0.85
        canvasCap.morphExpanding=false;canvasCap.morphGhost=null;canvasCap.morphGhostAlpha=0;
        foreach(double u in new[]{0.25,0.55,0.85}){
            canvasCap.morphCurW=expW+(canvasCap.CompactW-expW)*u;
            canvasCap.morphCurH=expH+(canvasCap.CompactH-expH)*u;
            canvasCap.morphCurR=expR+(15.0-expR)*u;
            canvasCap.morphTargetAlpha=1.0-u*0.5;
            var colBmp=renderCanvasLight(canvasCap,1.25);
            assertCleanNotchOutside(colBmp,canvasCap,1.25,canvasCap.morphCurW,canvasCap.morphCurH,canvasCap.morphCurR,"canvas-morph-collapse-"+(int)(u*100));
        }
        canvasCap.morphing=false;canvasCap.morphTargetAlpha=1;

        // Scrolled tall expanded list on canvasMode at 125% DPI
        var scrollRows=Enumerable.Range(0,14).Select(i=>new SessionRecord{
            id="scroll-"+i,hostId="self",hostIsSelf=true,origin="user",agent="codex",
            title="滚动刘海回归会话 "+i,state=i==12?"awaiting_permission":"running",
            doing=i!=12,waiting=i==12,waitingKind=i==12?"permission":null,turnStartedAt=now-10000-i*1000
        }).ToArray();
        canvasCap.groups=null;canvasCap.job=scrollRows[0];canvasCap.others=scrollRows.Skip(1).ToArray();
        canvasCap.recentDone=new RecentDoneRecord[0];canvasCap.active=13;canvasCap.waiting=1;canvasCap.approvalCount=0;
        double scrollW=canvasCap.CardWidth,scrollH=canvasCap.CardHeight;
        Checks.Check(canvasCap.CanScroll,"notch scroll regression list is scrollable");
        canvasCap.ScrollBy(140);
        var scrolledBmp=renderCanvasLight(canvasCap,1.25);
        assertCleanNotchOutside(scrolledBmp,canvasCap,1.25,scrollW,scrollH,canvasCap.TargetRadius,"canvas-scrolled-125");

        // 6. Verify canvasMode HitTestCore excludes transparent margin and drop shadow, and preserves body placement across alignments
        var hitCap=new Capsule{
            job=multiState.jobs[0],expanded=true,active=2,waiting=1,notch=true,
            canvasMode=true,morphAlign="center",Width=500,Height=564,
            options=notchSettings,now=now
        };
        hitCap.Measure(new Size(500,564));hitCap.Arrange(new Rect(0,0,500,564));hitCap.UpdateLayout();
        double ox=hitCap.CardOriginX(500,hitCap.CardWidth,"center");
        double oy=hitCap.CardOriginY(564,hitCap.CardHeight,false);
        Checks.Check(Math.Abs(ox-(500-hitCap.CardWidth)/2.0)<0.1 && oy==0 && ox>=40 &&
            VisualTreeHelper.HitTest(hitCap,new Point(ox-10,hitCap.CardHeight/2))==null &&
            VisualTreeHelper.HitTest(hitCap,new Point(ox+hitCap.CardWidth+10,hitCap.CardHeight/2))==null &&
            VisualTreeHelper.HitTest(hitCap,new Point(ox+hitCap.CardWidth/2,hitCap.CardHeight+12))==null &&
            VisualTreeHelper.HitTest(hitCap,new Point(ox+hitCap.CardWidth/2,hitCap.CardHeight/2))!=null,
            "canvasMode HitTestCore passes through shadow/margins and only hits main card body");
        hitCap.canvasPadL=16;hitCap.canvasPadR=16;hitCap.canvasPadT=8;hitCap.canvasPadB=8;
        Checks.Check(hitCap.CardOriginX(500,hitCap.CardWidth,"left")==16 &&
            hitCap.CardOriginX(500,hitCap.CardWidth,"right")==500-16-hitCap.CardWidth &&
            hitCap.CardOriginY(564,hitCap.CardHeight,false)==8 &&
            hitCap.CardOriginY(564,hitCap.CardHeight,true)==564-8-hitCap.CardHeight,
            "canvas padding preserves exact body placement for left/right/top-float/bottom without clipping shoulders");
    }
    static void CheckHistoryBotTree(long now){
        var launches=new List<string>();
        int fallback=0;
        using(var input=new NativeStdio(Stream.Null,Stream.Null)){
            var w=new Pulse(input,true,launches.Add,()=>fallback++);
            try{
                var devBot=new BotInfo{id="bot-dev",name="研发管家",handle="@dev",agent="codex",sessionId="main-dev",working=0,needsUser=0};
                var opsBot=new BotInfo{id="bot-ops",name="运维助手",handle="@ops",agent="claude",sessionId="main-ops",working=0,needsUser=0};
                var history=new[]{
                    new RecentDoneRecord{id="d-main",sessionId="main-dev",hostId="self",origin="bot_main",botId="bot-dev",botName="研发管家",
                        agent="codex",title="Pulse 1.5 修复",outcome="end_turn",endedAt=now-2000,restored=true},
                    new RecentDoneRecord{id="d-child",sessionId="proj-reused",hostId="self",origin="user",botId="bot-dev",botName="研发管家",
                        agent="antigravity",title="Pulse 1.5 修复",outcome="end_turn",endedAt=now-12000,restored=true},
                    new RecentDoneRecord{id="d-solo-1",sessionId="solo-a",hostId="self",origin="user",botId=null,
                        agent="gemini",title="整理项目周报",outcome="end_turn",endedAt=now-180000,restored=true},
                    new RecentDoneRecord{id="d-solo-2",sessionId="solo-b",hostId="self",origin="user",botId=null,
                        agent="claude",title="整理项目周报",outcome="cancelled",endedAt=now-185000,restored=true},
                    new RecentDoneRecord{id="d-ops-child",sessionId="ops-child",hostId="self",origin="user",botId="bot-ops",botName="运维助手",
                        agent="claude",title="核验发布前权限清单",outcome="error",endedAt=now-600000,restored=true},
                    new RecentDoneRecord{id="d-dev-old",sessionId="dev-old",hostId="self",origin="bot_work",botId="bot-dev",botName="研发管家",
                        agent="codex",title="历史回归检查",outcome="end_turn",endedAt=now-900000,restored=true}
                };
                var readySessions=new[]{
                    new SessionRecord{id="main-dev",hostId="self",hostIsSelf=true,origin="bot_main",botId="bot-dev",agent="codex",state="ready"},
                    new SessionRecord{id="main-ops",hostId="self",hostIsSelf=true,origin="bot_main",botId="bot-ops",agent="claude",state="ready"},
                    new SessionRecord{id="proj-reused",hostId="self",hostIsSelf=true,origin="user",agent="antigravity",state="ready"},
                    new SessionRecord{id="solo-a",hostId="self",hostIsSelf=true,origin="user",agent="gemini",state="ready"},
                    new SessionRecord{id="solo-b",hostId="self",hostIsSelf=true,origin="user",agent="claude",state="ready"},
                    new SessionRecord{id="ops-child",hostId="self",hostIsSelf=true,origin="user",agent="claude",state="ready"},
                    new SessionRecord{id="dev-old",hostId="self",hostIsSelf=true,origin="bot_work",parentId="main-dev",botId="bot-dev",agent="codex",state="ready"}
                };
                var frame=new PulseSync{
                    at=now,
                    settings=new PulseOptions{ShowTitles=true,ShowSessions=true,ShowPlan=true,ShowModel=true,ShowSource=true,ShowDuration=true,CapsuleMotion=false},
                    hosts=new[]{new HostInfo{id="self",name="本机",platform="win32",online=true,isSelf=true}},
                    bots=new[]{devBot,opsBot},
                    sessions=readySessions,
                    recentDone=history
                };
                w.ApplySync(frame);
                w.TogglePin();
                Checks.Check(w.Present(10,false,now) && w.ui.expanded && w.ui.HistoryOnly && !w.ui.doneExpanded,
                    "history bot tree recent-3 opens pinned");
                Action draw=()=>Checks.Draw(w.ui,1);
                Action<Point> click=pt=>{w.PressAt(pt,1);w.ReleaseAt(pt);};
                draw();
                Checks.Check(w.ui.VisibleRowCount==3 && w.ui.ReturnRecentRect.IsEmpty &&
                    w.ui.HitDoneToggle(new Point(70,w.ui.FooterTop-25)),
                    "recent-3 renders bot main, child and solo with older toggle");
                SaveAppearanceImage(RenderOnBackdrop(w.ui,24),"history-bot-recent");
                Checks.Check(new FileInfo("history-bot-recent.png").Length>4096,"history-bot-recent preview rendered");

                // Click main, child and solo separately -> exact session URIs
                var rMain=w.ui.RowRect(0);
                var rChild=w.ui.RowRect(1);
                var rSolo=w.ui.RowRect(2);
                Checks.Check(rChild.Left>rMain.Left+16,"history bot child is indented under bot main");
                click(new Point(rMain.Left+24,rMain.Top+rMain.Height/2));
                click(new Point(rChild.Left+24,rChild.Top+rChild.Height/2));
                click(new Point(rSolo.Left+24,rSolo.Top+rSolo.Height/2));
                Checks.Check(launches.SequenceEqual(new[]{"kettu://session/main-dev","kettu://session/proj-reused","kettu://session/solo-a"}),
                    "recent-3 bot main, child and independent rows navigate to their own session IDs");

                // Keyboard up/down walks visible tree rows
                Checks.Check(w.HandleKey(System.Windows.Input.Key.Down) && w.ui.selectedIndex==0 &&
                    w.HandleKey(System.Windows.Input.Key.Down) && w.ui.selectedIndex==1 &&
                    w.HandleKey(System.Windows.Input.Key.Down) && w.ui.selectedIndex==2 &&
                    w.HandleKey(System.Windows.Input.Key.Up) && w.ui.selectedIndex==1,
                    "keyboard navigation traverses history bot tree rows");

                // Fold and unfold via chevron arrow without triggering navigation
                double hOpen=w.ui.CardHeight;
                var arrowPt=new Point(w.ui.RightX-4,rMain.Top+rMain.Height/2);
                Checks.Check(w.ui.HitHistoryBotHeader(arrowPt)=="bot-dev","history bot chevron hit test matches bot-dev");
                click(arrowPt);draw();
                double hFolded=w.ui.CardHeight;
                Checks.Check(hFolded<hOpen && w.ui.VisibleRowCount==2 && launches.Count==3 && w.ui.selectedIndex==-1,
                    "history bot chevron folds child without navigation and reconciles selection");
                SaveAppearanceImage(RenderOnBackdrop(w.ui,24),"history-bot-folded");
                Checks.Check(new FileInfo("history-bot-folded.png").Length>4096,"history-bot-folded preview rendered");
                click(arrowPt);draw();
                Checks.Check(Math.Abs(w.ui.CardHeight-hOpen)<0.5 && w.ui.VisibleRowCount==3 && launches.Count==3,
                    "second chevron click re-expands history bot child");

                // Dynamic Bot name changes rendered pixels (not hardcoded)
                var beforeRename=Checks.Draw(w.ui,1.25);
                devBot.name="自定义协作助手";
                history[0].botName=history[1].botName=history[5].botName="自定义协作助手";
                var afterRename=Checks.Draw(w.ui,1.25);
                Checks.Check(!beforeRename.SequenceEqual(afterRename),"history bot header reflects dynamic Bot name");
                devBot.name="研发管家";
                history[0].botName=history[1].botName=history[5].botName="研发管家";

                // Privacy: ShowTitles=false and LocalTitles=false hide Bot name and all task titles completely
                frame.settings.ShowTitles=false;
                w.ApplySync(frame);
                w.Present(11,false,now);
                var privA=Checks.Draw(w.ui,1.25);
                devBot.name="机密Bot名称";
                history[0].botName=history[1].botName="机密Bot名称";
                history[0].title="机密主标题";history[1].title="机密子标题";history[2].title="机密独立标题";
                var privB=Checks.Draw(w.ui,1.25);
                Checks.Check(privA.SequenceEqual(privB),"ShowTitles=false hides history bot name and child/solo titles pixel-identically");
                frame.settings.ShowTitles=true;
                w.ApplySync(frame);
                w.Present(12,false,now);
                w.SetLocalTitles(false);
                var localPrivA=Checks.Draw(w.ui,1.25);
                devBot.name="研发管家";
                history[0].botName=history[1].botName="研发管家";
                history[0].title=history[1].title="Pulse 1.5 修复";history[2].title="整理项目周报";
                var localPrivB=Checks.Draw(w.ui,1.25);
                Checks.Check(localPrivA.SequenceEqual(localPrivB),"LocalTitles=false hides history bot name and titles pixel-identically");
                w.SetLocalTitles(true);

                // Expand to older history ("查看更早") with fixed ReturnRecent header
                draw();
                click(new Point(70,w.ui.FooterTop-25));draw();
                Checks.Check(w.ui.doneExpanded && !w.ui.ReturnRecentRect.IsEmpty && w.ui.VisibleRowCount==7,
                    "older history expands all grouped bot trees and keeps separate identical-title solos (7 navigable rows)");
                SaveAppearanceImage(RenderOnBackdrop(w.ui,24),"history-bot-older");
                Checks.Check(new FileInfo("history-bot-older.png").Length>4096,"history-bot-older preview rendered");
                // Order in older: 0=main-dev, 1=proj-reused, 2=dev-old, 3=solo-a, 4=solo-b, 5=main-ops (synthetic), 6=ops-child
                var rDevOld=w.ui.RowRect(2);
                var rSoloA=w.ui.RowRect(3);
                var rSoloB=w.ui.RowRect(4);
                var rOpsMain=w.ui.RowRect(5);
                var rOpsChild=w.ui.RowRect(6);
                Checks.Check(rSoloA.Left==rSoloB.Left && rSoloA.Top<rSoloB.Top && rOpsChild.Left>rOpsMain.Left+16,
                    "identical-title independent rows stay separate and second bot nests its child");
                int beforeOlderClicks=launches.Count;
                click(new Point(rDevOld.Left+20,rDevOld.Top+rDevOld.Height/2));
                click(new Point(rSoloA.Left+20,rSoloA.Top+rSoloA.Height/2));
                click(new Point(rSoloB.Left+20,rSoloB.Top+rSoloB.Height/2));
                click(new Point(rOpsMain.Left+20,rOpsMain.Top+rOpsMain.Height/2));
                click(new Point(rOpsChild.Left+20,rOpsChild.Top+rOpsChild.Height/2));
                Checks.Check(launches.Skip(beforeOlderClicks).SequenceEqual(new[]{
                    "kettu://session/dev-old","kettu://session/solo-a","kettu://session/solo-b",
                    "kettu://session/main-ops","kettu://session/ops-child"
                }),"older history navigates accurately to each bot main, child and identical-title independent row");
                // Fold bot-ops independently of bot-dev
                var opsArrow=new Point(w.ui.RightX-4,rOpsMain.Top+rOpsMain.Height/2);
                Checks.Check(w.ui.HitHistoryBotHeader(opsArrow)=="bot-ops","second bot chevron hit test matches bot-ops");
                click(opsArrow);draw();
                Checks.Check(w.ui.VisibleRowCount==6,"folding bot-ops hides only bot-ops child");
                click(opsArrow);draw();
                Checks.Check(w.ui.VisibleRowCount==7,"unfolding bot-ops restores child");
                // Click fixed ReturnRecent -> collapses back to recent-3 and resets scroll
                var backRect=w.ui.ReturnRecentRect;
                int beforeBack=launches.Count;
                click(new Point(backRect.Left+12,backRect.Top+12));draw();
                Checks.Check(!w.ui.doneExpanded && w.ui.scrollOffset==0 && w.ui.VisibleRowCount==3 && launches.Count==beforeBack,
                    "ReturnRecent restores recent-3 bot tree cleanly without launching");

                // Active sessions running + expanded "最近结束" section also uses Bot tree visual
                var activeSessions=new[]{
                    new SessionRecord{id="main-dev",hostId="self",hostIsSelf=true,origin="bot_main",botId="bot-dev",agent="codex",title="研发管家",state="ready"},
                    new SessionRecord{id="live-work",hostId="self",hostIsSelf=true,origin="user",botId="bot-dev",agent="antigravity",
                        model="gemini-4-neon",title="正在执行的新任务",state="running",doing=true,activity=new SessionActivity{kind="edit"},turnStartedAt=now-35000},
                    new SessionRecord{id="live-solo",hostId="self",hostIsSelf=true,origin="user",agent="codex",
                        model="gpt-5.2-codex",title="普通进行中任务",state="running",doing=true,activity=new SessionActivity{kind="read"},turnStartedAt=now-20000}
                }.Concat(readySessions.Where(s=>s.id!="main-dev")).ToArray();
                frame.sessions=activeSessions;
                devBot.working=1;
                w.ApplySync(frame);
                Checks.Check(w.explicitPinned && w.openerMode==OpenerMode.Pinned,"history navigation preserves pin across active sync");
                Checks.Check(w.Present(20,false,now) && w.ui.expanded && !w.ui.HistoryOnly,"active mode opens with completed section");
                w.ui.doneExpanded=true;
                draw();
                double contentActiveDoneOpen=w.ui.ContentHeight;
                SaveAppearanceImage(RenderOnBackdrop(w.ui,24),"history-bot-active-done");
                Checks.Check(new FileInfo("history-bot-active-done.png").Length>4096,"history-bot-active-done preview rendered");
                // Locate bot-dev chevron inside the "最近结束" area (below the active list) and fold it independently of active bot-dev
                double activeDoneY=0;
                for(double probeY=Capsule.Header+140;probeY<w.ui.FooterTop-10;probeY+=4){
                    if(w.ui.HitHistoryBotHeader(new Point(w.ui.RightX-4,probeY))=="bot-dev"){activeDoneY=probeY;break;}
                }
                Checks.Check(activeDoneY>0,"active mode recentDone section exposes history bot chevron");
                click(new Point(w.ui.RightX-4,activeDoneY));draw();
                Checks.Check(w.ui.ContentHeight<contentActiveDoneOpen && !w.ui.collapsedBots.Contains("bot-dev") &&
                    w.ui.collapsedHistoryBots.Contains("bot-dev"),
                    "folding bot in active recentDone does not collapse running bot group");
                click(new Point(w.ui.RightX-4,activeDoneY));draw();
                // Click main-dev and proj-reused inside active recentDone section
                int beforeActiveDoneClicks=launches.Count;
                click(new Point(80,activeDoneY));
                click(new Point(90,activeDoneY+34));
                Checks.Check(launches.Skip(beforeActiveDoneClicks).SequenceEqual(new[]{
                    "kettu://session/main-dev","kettu://session/proj-reused"
                }),"active recentDone bot main and child navigate accurately");
                Checks.Check(fallback==0,"all history bot tree clicks resolved without fallback");
            }finally{w.Cleanup();}
        }
    }
    static void CheckWaitActionDispatch(long now){
        const string prefix="kettu://session/";
        var launches=new List<string>();
        var failIds=new HashSet<string>(StringComparer.Ordinal);
        int fallback=0;
        var outStream=new MemoryStream();
        using(var channel=new NativeStdio(Stream.Null,outStream)){
            var w=new Pulse(channel,true,uri=>{
                if(failIds.Any(id=>uri.EndsWith("/"+id,StringComparison.Ordinal)))
                    throw new System.ComponentModel.Win32Exception();
                launches.Add(uri);
            },()=>fallback++);
            try{
                Action draw=()=>Checks.Draw(w.ui,1);
                Action<Point> click=pt=>{w.PressAt(pt,1);w.ReleaseAt(pt);};
                Func<int,Point> waitPt=idx=>{
                    var wr=w.ui.WaitActionRect(idx);
                    return new Point(wr.Left+wr.Width/2.0,wr.Top+wr.Height/2.0);
                };
                var devBot=new BotInfo{id="bot-dev",name="研发管家",handle="@dev",agent="codex",sessionId="main-dev",working=3,needsUser=2};
                var parentSess=new SessionRecord{
                    id="parent-audit",hostId="self",hostIsSelf=true,origin="user",botId="bot-dev",
                    agent="antigravity",model="gemini-4-neon",projectName="kettu-plugins",
                    title="Pulse 1.5 发布前代码审查",state="running",doing=true,turnStartedAt=now-120000
                };
                var subWpf=new SessionRecord{
                    id="sub-wpf",hostId="self",hostIsSelf=true,origin="subagent",parentId="parent-audit",botId="bot-dev",
                    agent="codex",model="gpt-5.2-codex",projectName="kettu-plugins",
                    title="WPF and build auditor",state="awaiting_permission",waiting=true,waitingKind="permission",turnStartedAt=now-45000
                };
                var subPrivacy=new SessionRecord{
                    id="sub-privacy",hostId="self",hostIsSelf=true,origin="subagent",parentId="parent-audit",botId="bot-dev",
                    agent="claude",model="claude-sonnet-4",projectName="kettu-plugins",
                    title="Privacy and Bot auditor",state="awaiting_permission",waiting=true,waitingKind="permission",turnStartedAt=now-35000
                };
                var questionSess=new SessionRecord{
                    id="solo-question",hostId="self",hostIsSelf=true,origin="user",
                    agent="gemini",model="gemini-2.5-pro",projectName="notes",
                    title="确认发版说明语气",state="waiting",waiting=true,waitingKind="question",turnStartedAt=now-20000
                };
                var baseSettings=new PulseOptions{ShowTitles=true,ShowSessions=true,ShowPlan=true,ShowModel=true,ShowSource=true,ShowDuration=true,CapsuleMotion=false};
                var hosts=new[]{new HostInfo{id="self",name="本机",platform="win32",online=true,isSelf=true}};

                // 1. Two waiting review sub-sessions with NO approval cards (exact user pre-release scenario):
                var noCardFrame=new PulseSync{
                    at=now,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{parentSess,subWpf,subPrivacy,questionSess},
                    approvals=new ApprovalCard[0]
                };
                w.ApplySync(noCardFrame);
                w.TogglePin();
                Checks.Check(w.Present(10,false,now) && w.ui.expanded && w.ui.approvalCount==0 && w.ui.waiting==3,
                    "wait-nocard scenario opens with 3 waiting rows and 0 approval cards");
                draw();
                Checks.Check(w.ui.ApprovalButtonRect.IsEmpty && !w.ui.HitApprovalButton(new Point(40,20)),
                    "header does not expose clickable approval trigger when approvalCount==0");
                SaveAppearanceImage(RenderOnBackdrop(w.ui,24),"v27-wait-subagent-list");
                Checks.Check(new FileInfo("v27-wait-subagent-list.png").Length>4096,"v27-wait-subagent-list rendered");

                // Click 去处理 on subWpf (row 0 in bot children)
                var wpfBtn=waitPt(0);
                click(wpfBtn);
                w.Present(10.1,false,now+100);
                string fbText=CollectText(w.approvalHost);
                Checks.Check(w.approvalOpen && w.ui.waitFeedbackMode && w.waitFeedbackRow==subWpf &&
                    w.waitFeedbackOutcome==WaitNavOutcome.OpenedSession &&
                    launches.Count==1 && launches[0]==prefix+"sub-wpf" && fallback==0 &&
                    fbText.Contains("WPF and build auditor") && fbText.Contains("已尝试定位到该会话") &&
                    fbText.Contains("当前未收到可与此会话关联的命令审批卡") &&
                    !fbText.Contains("Kettu 未向灵动岛下发") &&
                    fbText.Contains("进入会话 ↗") && fbText.Contains("父会话 ↗") &&
                    fbText.Contains("Pulse 1.5 发布前代码审查") &&
                    !fbText.Contains("允许一次") && !fbText.Contains("拒绝"),
                    "clicking 去处理 on sub-wpf jumps directly to sub-wpf and renders accurate no-card feedback without overclaiming or fake Allow/Deny");
                // P2 ④: clicking parent session entry in drawer updates feedback to 尝试定位到父会话
                w.NavigateFromDrawer(parentSess,null,true);
                w.Present(10.15,false,now+120);
                string directParentText=CollectText(w.approvalHost);
                Checks.Check(w.approvalOpen && w.ui.waitFeedbackMode &&
                    w.waitFeedbackOutcome==WaitNavOutcome.OpenedParentDirect &&
                    launches.Count==2 && launches.Last()==prefix+"parent-audit" &&
                    directParentText.Contains("已尝试定位到父会话") &&
                    !directParentText.Contains("已尝试定位到该会话"),
                    "parent session entry in wait feedback drawer updates copy to 已尝试定位到父会话");
                w.NavigateFromDrawer(subWpf,parentSess,false);
                w.Present(10.18,false,now+130);
                Checks.Check(w.waitFeedbackOutcome==WaitNavOutcome.OpenedSession &&
                    CollectText(w.approvalHost).Contains("已尝试定位到该会话"),
                    "retrying child session from feedback drawer restores 已尝试定位到该会话");
                w.VerifyWholeWindowDpi("wait-subagent-nocard");
                SaveAppearanceImage(w.RenderWindowOnBackdrop(24),"v27-wait-subagent-nocard");
                Checks.Check(new FileInfo("v27-wait-subagent-nocard.png").Length>4096,"v27-wait-subagent-nocard rendered");
                Checks.Check(w.HandleKey(System.Windows.Input.Key.Enter) && w.HandleKey(System.Windows.Input.Key.Space) &&
                    w.approvalOpen && w.CanDismissApprovalDrawer,
                    "wait feedback drawer blocks Enter/Space and remains dismissible");
                Checks.Check(w.HandleKey(System.Windows.Input.Key.Escape) && !w.approvalOpen && !w.ui.waitFeedbackMode,
                    "Escape closes wait feedback drawer cleanly");

                // 2. Sub-session cannot open independently (launch throws OR invalid/unconfirmed id): locates parent session!
                w.TogglePin();
                w.Present(11,false,now+200);
                draw();
                failIds.Add("sub-privacy");
                click(waitPt(1)); // row 1 = subPrivacy
                w.Present(11.1,false,now+300);
                string parentFbText=CollectText(w.approvalHost);
                Checks.Check(w.approvalOpen && w.waitFeedbackRow==subPrivacy &&
                    w.waitFeedbackOutcome==WaitNavOutcome.OpenedParent &&
                    launches.Last()==prefix+"parent-audit" && fallback==0 &&
                    parentFbText.Contains("Privacy and Bot auditor") &&
                    parentFbText.Contains("子会话不可独立打开，已尝试定位到父会话") &&
                    !parentFbText.Contains("允许一次") && !parentFbText.Contains("拒绝"),
                    "when subagent launch fails, 去处理 accurately locates parent session and displays clear feedback");
                w.VerifyWholeWindowDpi("wait-parent-fallback");
                SaveAppearanceImage(w.RenderWindowOnBackdrop(24),"v27-wait-parent-fallback");
                Checks.Check(new FileInfo("v27-wait-parent-fallback.png").Length>4096,"v27-wait-parent-fallback rendered");
                failIds.Clear();
                var backPt=new Point(w.ui.ApprovalBackRect.X+w.ui.ApprovalBackRect.Width/2.0,
                    w.ui.ApprovalBackRect.Y+w.ui.ApprovalBackRect.Height/2.0);
                w.pointerInside=true;
                click(backPt);
                w.Present(11.2,false,now+350);
                Checks.Check(!w.approvalOpen && w.ui.expanded,"back arrow returns from wait feedback to expanded list");

                var badSub=new SessionRecord{
                    id="bad/sub",hostId="self",hostIsSelf=true,origin="subagent",parentId="parent-audit",botId="bot-dev",
                    agent="codex",title="损坏子会话ID",state="awaiting_permission",waiting=true,waitingKind="permission",turnStartedAt=now-10000
                };
                w.ApplySync(new PulseSync{at=now+400,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{parentSess,badSub},approvals=new ApprovalCard[0]});
                w.Present(11.3,false,now+400);draw();
                click(waitPt(0));
                w.Present(11.4,false,now+450);
                Checks.Check(w.approvalOpen && w.waitFeedbackOutcome==WaitNavOutcome.OpenedParent &&
                    launches.Last()==prefix+"parent-audit" && fallback==0 &&
                    CollectText(w.approvalHost).Contains("进入父会话 ↗"),
                    "invalid sub-session URI routes directly to accurate parent session and offers 进入父会话 ↗");
                w.CloseApproval(true);

                // 3. Non-authorization waiting row (question) clearly distinguishes from waiting-for-authorization
                w.ApplySync(noCardFrame);
                w.TogglePin();
                w.Present(12,false,now+500);draw();
                click(waitPt(3));
                w.Present(12.1,false,now+550);
                string qText=CollectText(w.approvalHost);
                Checks.Check(w.approvalOpen && w.ui.waitFeedbackMode && !w.ui.waitFeedbackAuth &&
                    w.ui.waitFeedbackHeaderTitle=="待处理会话" && launches.Last()==prefix+"solo-question" &&
                    qText.Contains("等待回答") && qText.Contains("不属于可直接在灵动岛答复的命令审批卡") &&
                    !qText.Contains("允许一次") && !qText.Contains("拒绝"),
                    "non-authorization waiting session shows distinct 待处理会话 header and copy without Allow/Deny");
                w.CloseApproval(true);

                // 4. Wrong card & unverified same-title card isolation + Global entry preservation + Multi-row verified card exact matching
                var unvSameTitle=new ApprovalCard{
                    id="req-unv-same",token="tok-unv-same",title="WPF and build auditor",tool="shell",
                    command="git status",paths=new string[0],verifiedSession=false,sessionId=null,expiresAt=now+120000
                };
                var verCardA=new ApprovalCard{
                    id="req-ver-a",token="tok-ver-a",title="通知标题A",tool="shell",
                    command="node --test",paths=new[]{"plugins/kettu-pulse/main.test.js"},
                    verifiedSession=true,sessionId="sub-privacy",expiresAt=now+120000
                };
                var verCardB=new ApprovalCard{
                    id="req-ver-b",token="tok-ver-b",title="通知标题B",tool="shell",
                    command="git diff --stat",paths=new string[0],
                    verifiedSession=true,sessionId="solo-verified",expiresAt=now+120000
                };
                var soloVerified=new SessionRecord{
                    id="solo-verified",hostId="self",hostIsSelf=true,origin="user",
                    agent="codex",projectName="kettu-plugins",title="独立验证会话B",
                    state="awaiting_permission",waiting=true,waitingKind="permission",turnStartedAt=now-15000
                };
                var mixedFrame=new PulseSync{
                    at=now+600,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{parentSess,subWpf,subPrivacy,soloVerified},
                    approvals=new[]{unvSameTitle,verCardA,verCardB}
                };
                w.ApplySync(mixedFrame);
                w.TogglePin();
                w.Present(13,false,now+600);draw();
                Checks.Check(!subWpf.HasUniqueApproval && subPrivacy.HasUniqueApproval && soloVerified.HasUniqueApproval,
                    "only uniquely verified sessions get HasUniqueApproval; same-title unverified card never attaches");
                int launchesBeforeUnmatched=launches.Count;
                click(waitPt(0));
                w.Present(13.1,false,now+650);
                string unmatchedText=CollectText(w.approvalHost);
                Checks.Check(w.approvalOpen && w.ui.waitFeedbackMode && w.displayedCard==null &&
                    launches.Count==launchesBeforeUnmatched+1 && launches.Last()==prefix+"sub-wpf" &&
                    unmatchedText.Contains("未能与此会话完成唯一核验") && unmatchedText.Contains("待审批 (3)") &&
                    !unmatchedText.Contains("git status") && !unmatchedText.Contains("node --test") &&
                    !unmatchedText.Contains("允许一次") && !unmatchedText.Contains("拒绝"),
                    "unmatched row refuses same-title unverified card and other-session cards, navigates to row and offers global pending link");
                SaveAppearanceImage(w.RenderWindowOnBackdrop(24),"v27-wait-unmatched-cards");
                Checks.Check(new FileInfo("v27-wait-unmatched-cards.png").Length>4096,"v27-wait-unmatched-cards rendered");
                Checks.Check(w.CanDismissApprovalDrawer && w.HandleKey(System.Windows.Input.Key.Escape) && !w.approvalOpen,
                    "wait feedback drawer remains dismissible even when unrelated pending approval cards exist");

                // Click 去审批 on soloVerified (index 3) -> MUST open verCardB (card 3/3), NOT global first card unvSameTitle!
                w.TogglePin();
                w.Present(13.2,false,now+700);draw();
                int launchesBeforeVerB=launches.Count;
                click(waitPt(3));
                w.Present(13.3,false,now+750);
                string verBText=CollectText(w.approvalHost);
                Checks.Check(w.approvalOpen && !w.ui.waitFeedbackMode && w.displayedCard!=null &&
                    w.displayedCard.id=="req-ver-b" && w.ui.approvalIndex==2 && w.ui.approvalTotal==3 &&
                    launches.Count==launchesBeforeVerB &&
                    verBText.Contains("独立验证会话B") && verBText.Contains("git diff --stat") &&
                    verBText.Contains("允许一次") && verBText.Contains("拒绝"),
                    "clicking 去审批 on row B opens exact verified card B (3/3), never global first card");
                mixedFrame.approvals=new[]{unvSameTitle,verCardA};
                w.ApplySync(mixedFrame);
                w.Present(13.4,false,now+800);
                Checks.Check(w.approvalOpen && w.approvalExpired && w.displayedCard==null &&
                    CollectText(w.approvalHost).Contains("已过期"),
                    "targeted card expiry never silently switches to another session's card");
                w.CloseApproval(true);

                // Restore 3 cards: clicking 去审批 on subPrivacy (index 1) opens exact verCardA (2/3) and allows Mac-style allow_once after 300ms
                mixedFrame.approvals=new[]{unvSameTitle,verCardA,verCardB};
                w.ApplySync(mixedFrame);
                w.TogglePin();
                w.Present(13.5,false,now+850);draw();
                click(waitPt(1));
                w.Present(13.6,false,now+900);
                Checks.Check(w.approvalOpen && w.displayedCard!=null && w.displayedCard.id=="req-ver-a" &&
                    w.ui.approvalIndex==1 && CollectText(w.approvalHost).Contains("Privacy and Bot auditor") &&
                    CollectText(w.approvalHost).Contains("node --test"),
                    "clicking 去审批 on subPrivacy opens exact verified card A (2/3)");
                Checks.Check(!w.CompleteApproval(verCardA,"allow_once",w.approvalArmedAt+299) &&
                    w.CompleteApproval(verCardA,"allow_once",w.approvalArmedAt+300),
                    "targeted verified card preserves 300ms arming and Mac-style allow_once");

                // Global header trigger opens remaining valid unattributed notification (unvSameTitle) and allows deny/allow_once!
                w.TogglePin();
                w.Present(14,false,now+1000);draw();
                var headerTrigger=w.ui.ApprovalButtonRect;
                Checks.Check(!headerTrigger.IsEmpty,"global header trigger stays visible for remaining unattributed notification");
                click(new Point(headerTrigger.Left+8,headerTrigger.Top+headerTrigger.Height/2.0));
                w.Present(14.1,false,now+1050);
                Checks.Check(w.approvalOpen && !w.ui.waitFeedbackMode && w.displayedCard!=null &&
                    w.displayedCard.id=="req-unv-same" && CollectText(w.approvalHost).Contains("git status") &&
                    CollectText(w.approvalHost).Contains("允许一次") && CollectText(w.approvalHost).Contains("拒绝") &&
                    w.CompleteApproval(unvSameTitle,"deny",w.approvalArmedAt+300),
                    "valid unattributed notification remains accessible from global header trigger with Mac-style Allow/Deny");

                // 5. P1 ①: Unrelated same-layout sync between MouseDown and MouseUp (before & after OnRender)
                //    MUST keep downZone & WaitActionAt steady; row swap, state change & card change MUST intercept!
                var shiftFrame=new PulseSync{
                    at=now+1100,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{parentSess,subWpf,subPrivacy},approvals=new ApprovalCard[0]
                };
                w.ApplySync(shiftFrame);
                w.TogglePin();
                w.Present(15,false,now+1100);draw();
                var row0Wait=waitPt(0);

                // 5a. Same-layout unrelated sync BEFORE OnRender -> WaitActionAt non-empty, downZone preserved, ReleaseAt succeeds before OnRender
                int launchesBeforeUnrelated=launches.Count;
                w.ui.UpdateHoverRow(row0Wait);
                w.PressAt(row0Wait,1);
                var unrelatedParent=new SessionRecord{
                    id=parentSess.id,hostId="self",hostIsSelf=true,origin="user",botId="bot-dev",
                    agent=parentSess.agent,model=parentSess.model,projectName=parentSess.projectName,
                    title=parentSess.title,state="running",doing=true,
                    activity=new SessionActivity{kind="edit",title="editing"},turnStartedAt=now-120000
                };
                w.ApplySync(new PulseSync{
                    at=now+1110,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{unrelatedParent,subWpf,subPrivacy},approvals=new ApprovalCard[0]
                });
                // Do NOT call draw() yet: ui.groups != ui.renderedGroups!
                w.Present(15.02,false,now+1110);
                SessionRecord liveHit;string liveScope;Rect liveRect;
                Checks.Check(w.ui.WaitActionAt(row0Wait,out liveHit,out liveScope,out liveRect)!=null &&
                    liveHit!=null && liveHit.id=="sub-wpf" && !liveRect.IsEmpty && w.downZone!=null,
                    "same-layout unrelated sync before OnRender keeps WaitActionAt and downZone steady without tooltip flicker");
                w.ReleaseAt(row0Wait);
                w.Present(15.03,false,now+1115);
                Checks.Check(w.approvalOpen && w.ui.waitFeedbackMode && w.waitFeedbackRow.id=="sub-wpf" &&
                    launches.Count==launchesBeforeUnrelated+1 && launches.Last()==prefix+"sub-wpf",
                    "wait click succeeds on MouseUp even when unrelated sync arrived and OnRender has not run yet");
                w.CloseApproval(true);

                // 5b. Same-layout unrelated sync AFTER OnRender -> ReleaseAt succeeds cleanly
                w.ApplySync(shiftFrame);
                if(!w.explicitPinned)w.TogglePin();
                w.Present(15.05,false,now+1120);draw();
                int launchesBeforeAfterRender=launches.Count;
                w.ui.UpdateHoverRow(row0Wait);
                w.PressAt(row0Wait,1);
                w.ApplySync(new PulseSync{
                    at=now+1125,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{unrelatedParent,subWpf,subPrivacy},approvals=new ApprovalCard[0]
                });
                w.Present(15.06,false,now+1125);draw();
                Checks.Check(w.downZone!=null,"same-layout unrelated sync after OnRender keeps downZone");
                w.ReleaseAt(row0Wait);
                w.Present(15.07,false,now+1130);
                Checks.Check(w.approvalOpen && w.ui.waitFeedbackMode && w.waitFeedbackRow.id=="sub-wpf" &&
                    launches.Count==launchesBeforeAfterRender+1 && launches.Last()==prefix+"sub-wpf",
                    "wait click succeeds cleanly after unrelated sync + OnRender");
                w.CloseApproval(true);

                // 5c. Row swap BEFORE OnRender -> immediately clears downZone and intercepts ReleaseAt!
                w.ApplySync(shiftFrame);
                if(!w.explicitPinned)w.TogglePin();
                w.Present(15.08,false,now+1140);draw();
                int launchesBeforeShift=launches.Count;
                w.ui.UpdateHoverRow(row0Wait);
                w.PressAt(row0Wait,1);
                w.ApplySync(new PulseSync{
                    at=now+1145,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{parentSess,subPrivacy,subWpf},approvals=new ApprovalCard[0]
                });
                w.Present(15.09,false,now+1145); // NO draw()
                Checks.Check(w.downZone==null,"row swap before OnRender immediately clears downZone");
                w.ReleaseAt(row0Wait);
                Checks.Check(!w.approvalOpen && launches.Count==launchesBeforeShift,
                    "row swap before OnRender intercepts stale wait click cleanly");

                // 5d. State change (permission -> question) BEFORE OnRender -> intercepts ReleaseAt!
                w.ApplySync(shiftFrame);
                w.Present(15.10,false,now+1150);draw();
                w.ui.UpdateHoverRow(row0Wait);
                w.PressAt(row0Wait,1);
                var subWpfQuestion=new SessionRecord{
                    id="sub-wpf",hostId="self",hostIsSelf=true,origin="subagent",parentId="parent-audit",botId="bot-dev",
                    agent="codex",model="gpt-5.2-codex",projectName="kettu-plugins",
                    title="WPF and build auditor",state="waiting",waiting=true,waitingKind="question",turnStartedAt=now-45000
                };
                w.ApplySync(new PulseSync{
                    at=now+1155,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{parentSess,subWpfQuestion,subPrivacy},approvals=new ApprovalCard[0]
                });
                w.Present(15.11,false,now+1155); // NO draw()
                Checks.Check(w.downZone==null,"waiting state change before OnRender clears downZone");
                w.ReleaseAt(row0Wait);
                Checks.Check(!w.approvalOpen && launches.Count==launchesBeforeShift,
                    "waiting state change before OnRender intercepts stale wait click");

                // 5e. Row removal + card arrival between MouseDown and MouseUp (before & after OnRender) cancels cleanly
                w.ApplySync(shiftFrame);
                w.Present(15.12,false,now+1160);draw();
                w.ui.UpdateHoverRow(row0Wait);
                w.PressAt(row0Wait,1);
                shiftFrame.sessions=new[]{parentSess,subPrivacy};
                w.ApplySync(shiftFrame);
                w.Present(15.13,false,now+1170);draw();
                w.ReleaseAt(row0Wait);
                Checks.Check(!w.approvalOpen && launches.Count==launchesBeforeShift,
                    "refresh row shift between MouseDown and MouseUp cancels wait click cleanly");

                w.PressAt(row0Wait,1);
                shiftFrame.approvals=new[]{new ApprovalCard{id="req-late",token="tok-late",title="晚到卡片",tool="shell",
                    command="echo late",paths=new string[0],verifiedSession=true,sessionId="sub-privacy",expiresAt=now+180000}};
                w.ApplySync(shiftFrame);
                w.Present(15.2,false,now+1200); // NO draw()
                Checks.Check(w.downZone==null,"card arrival before OnRender clears stale wait downZone");
                w.ReleaseAt(row0Wait);
                Checks.Check(!w.approvalOpen && launches.Count==launchesBeforeShift,
                    "card arrival between MouseDown and MouseUp cancels stale wait click cleanly");
                w.ui.UpdateHoverRow(null);

                // 5f. P1 ②: Clicking row 3 or a scrolled lower row shrinks drawer height so stationary cursor falls outside;
                //     wait feedback drawer MUST NOT auto-close after 0.4s, while < 返回, Esc & outsideClick still work!
                var longSessions=new List<SessionRecord>{parentSess,subWpf,subPrivacy};
                for(int si=0;si<10;si++){
                    longSessions.Add(new SessionRecord{
                        id="extra-"+si,hostId="self",hostIsSelf=true,origin="user",
                        agent="codex",title="扩展会话 "+si,
                        state=si==2 || si==9?"awaiting_permission":"running",
                        doing=si!=2 && si!=9,waiting=si==2 || si==9,waitingKind=si==2 || si==9?"permission":null,
                        turnStartedAt=now-10000-si*1000
                    });
                }
                w.ApplySync(new PulseSync{
                    at=now+1210,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=longSessions.ToArray(),approvals=new ApprovalCard[0]
                });
                if(!w.explicitPinned)w.TogglePin();
                w.Present(15.3,false,now+1210);draw();
                double expandedTallH=w.ui.CardHeight;
                Checks.Check(w.ui.CanScroll && expandedTallH>360,"long wait list is tall and scrollable");
                w.ui.ScrollBy(10000);
                draw();
                int lastIdx=w.ui.VisibleRowCount-1;
                var bottomWaitRect=w.ui.WaitActionRect(lastIdx);
                Checks.Check(!bottomWaitRect.IsEmpty && bottomWaitRect.Bottom>300,"scrolled bottom row wait button sits low in list");
                var bottomWaitPt=new Point(bottomWaitRect.Left+bottomWaitRect.Width/2.0,bottomWaitRect.Top+bottomWaitRect.Height/2.0);
                click(bottomWaitPt);
                w.Present(15.35,false,now+1220);
                double feedbackH=w.ui.CardHeight;
                Checks.Check(w.approvalOpen && w.ui.waitFeedbackMode && feedbackH<bottomWaitPt.Y,
                    "feedback drawer shrinks shorter than scrolled click Y");
                var shrunkBounds=new Drawing.Rectangle(100,10,(int)Math.Ceiling(w.ui.CardWidth),(int)Math.Ceiling(feedbackH));
                var stationaryOutside=new Drawing.Point(100+(int)bottomWaitPt.X,10+(int)bottomWaitPt.Y);
                Checks.Check(!shrunkBounds.Contains(stationaryOutside),"stationary click cursor now lies below shrunk feedback drawer");
                w.StepHover(15.40,stationaryOutside,15400,shrunkBounds);
                w.StepHover(15.90,stationaryOutside,15900,shrunkBounds);
                w.StepHover(17.50,stationaryOutside,17500,shrunkBounds);
                Checks.Check(w.approvalOpen && w.ui.waitFeedbackMode,
                    "wait feedback drawer stays open past 0.4s and 2s when stationary cursor falls outside shrunk height");
                // < 返回 still returns cleanly when hovering inside header
                var insideHeader=new Drawing.Point(100+20,10+20);
                w.StepHover(17.60,insideHeader,17600,shrunkBounds);
                var backBtnPt=new Point(w.ui.ApprovalBackRect.X+w.ui.ApprovalBackRect.Width/2.0,
                    w.ui.ApprovalBackRect.Y+w.ui.ApprovalBackRect.Height/2.0);
                click(backBtnPt);
                w.Present(17.65,false,now+1230);
                Checks.Check(!w.approvalOpen && w.ui.expanded,"< 返回 closes wait feedback and returns to expanded list");
                // Re-open on row 3 (index 3 without scrolling) -> Esc and outsideClick still close cleanly
                w.ApplySync(noCardFrame);
                w.Present(17.70,false,now+1235);draw();
                click(waitPt(3));
                w.Present(17.72,false,now+1240);
                Checks.Check(w.approvalOpen && w.ui.waitFeedbackMode && w.HandleKey(System.Windows.Input.Key.Escape) && !w.approvalOpen,
                    "Esc still closes wait feedback drawer");
                w.TogglePin();
                w.Present(17.75,false,now+1245);draw();
                click(waitPt(3));
                w.Present(17.77,false,now+1250);
                w.StepHover(17.80,stationaryOutside,17800,shrunkBounds,buttonsDown:true,outsideClick:true);
                Checks.Check(!w.approvalOpen,"outsideClick still closes wait feedback drawer");

                // 5g. P2 ③: CheckAutoOpenApprovals MUST NOT silently consume new cards while on wait-feedback or expired pages;
                //     late verified card for current wait-feedback row is reachable without grabbing wrong card!
                w.ApplySync(noCardFrame);
                w.TogglePin();
                w.Present(18.0,false,now+1260);draw();
                click(waitPt(0)); // open wait feedback for subWpf (0 cards)
                w.Present(18.02,false,now+1265);
                var unvLateOther=new ApprovalCard{
                    id="req-late-other",token="tok-late-other",title="其他会话通知",tool="shell",
                    command="echo other",paths=new string[0],verifiedSession=false,sessionId=null,expiresAt=now+180000
                };
                w.ApplySync(new PulseSync{
                    at=now+1270,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{parentSess,subWpf,subPrivacy,questionSess},
                    approvals=new[]{unvLateOther}
                });
                w.CheckAutoOpenApprovals();
                w.Present(18.05,false,now+1270);
                Checks.Check(w.approvalOpen && w.ui.waitFeedbackMode && w.displayedCard==null,
                    "unrelated card arriving during wait feedback does not hijack drawer");
                w.CloseApproval(false);
                w.CheckAutoOpenApprovals();
                w.Present(18.08,false,now+1275);
                Checks.Check(w.approvalOpen && !w.ui.waitFeedbackMode && w.displayedCard!=null && w.displayedCard.id=="req-late-other",
                    "unrelated card was not silently consumed by CheckAutoOpenApprovals during wait feedback");
                w.CloseApproval(false);

                // Late verified card for THIS row arrives behind another card while user is on wait feedback drawer
                w.TogglePin();
                w.Present(18.10,false,now+1280);draw();
                click(waitPt(0)); // subWpf still has no verified card (only unvLateOther exists)
                w.Present(18.12,false,now+1285);
                var lateSelfCard=new ApprovalCard{
                    id="req-late-self",token="tok-late-self",title="本行晚到核验卡",tool="shell",
                    command="git status --short",paths=new string[0],verifiedSession=true,sessionId="sub-wpf",expiresAt=now+180000
                };
                w.ApplySync(new PulseSync{
                    at=now+1290,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{parentSess,subWpf,subPrivacy,questionSess},
                    approvals=new[]{unvLateOther,lateSelfCard}
                });
                w.CheckAutoOpenApprovals();
                w.Present(18.15,false,now+1290);
                string lateSelfFb=CollectText(w.approvalHost);
                Checks.Check(w.approvalOpen && w.ui.waitFeedbackMode && w.displayedCard==null &&
                    lateSelfFb.Contains("已收到此会话的命令审批卡") && lateSelfFb.Contains("查看审批卡") &&
                    !lateSelfFb.Contains("允许一次") && !lateSelfFb.Contains("拒绝"),
                    "late verified card for current feedback row surfaces explicit 查看审批卡 entry without abruptly swapping Allow/Deny");
                // Opening the verified card targets lateSelfCard (2/2), NOT unvLateOther (1/2)
                var verifiedForRow=w.state.VerifiedCardFor(subWpf,NativeStdio.NowMs);
                Checks.Check(verifiedForRow!=null && verifiedForRow.id=="req-late-self","state resolves late verified card for subWpf");
                w.OpenApprovalFor(verifiedForRow);
                w.Present(18.18,false,now+1295);
                Checks.Check(w.approvalOpen && !w.ui.waitFeedbackMode && w.displayedCard!=null &&
                    w.displayedCard.id=="req-late-self" && w.ui.approvalIndex==1 && w.ui.approvalTotal==2,
                    "late verified card entry opens exact card (2/2) without grabbing wrong card");

                // Expire lateSelfCard -> expired page stays on expired page when another fresh card arrives, and does not consume it!
                var freshAfterExpire=new ApprovalCard{
                    id="req-after-expire",token="tok-after-expire",title="过期后新卡",tool="shell",
                    command="echo fresh",paths=new string[0],verifiedSession=false,sessionId=null,expiresAt=now+180000
                };
                w.ApplySync(new PulseSync{
                    at=now+1300,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{parentSess,subWpf,subPrivacy,questionSess},
                    approvals=new[]{unvLateOther,freshAfterExpire}
                });
                w.CheckAutoOpenApprovals();
                w.Present(18.20,false,now+1300);
                string expText=CollectText(w.approvalHost);
                Checks.Check(w.approvalOpen && w.approvalExpired && w.displayedCard==null &&
                    expText.Contains("已过期") && expText.Contains("待审批 (2)"),
                    "new card arriving on expired card page never hijacks expired page and exposes 待审批 link");
                w.CloseApproval(false);
                w.CheckAutoOpenApprovals();
                w.Present(18.22,false,now+1305);
                Checks.Check(w.approvalOpen && !w.approvalExpired && w.displayedCard!=null,
                    "new card arriving on expired card page was not silently consumed by CheckAutoOpenApprovals");
                w.CloseApproval(false);

                // 5h. P2 ⑤: Bot main session itself waiting MUST have inline entry + amber highlight (alone, with children, and with verified card)
                var botMainWaiting=new SessionRecord{
                    id="main-dev",hostId="self",hostIsSelf=true,origin="bot_main",botId="bot-dev",
                    agent="codex",model="gpt-5.2-codex",projectName="kettu-plugins",
                    title="研发管家主会话",state="awaiting_permission",waiting=true,waitingKind="permission",turnStartedAt=now-25000
                };
                var botMainRunning=new SessionRecord{
                    id="main-dev",hostId="self",hostIsSelf=true,origin="bot_main",botId="bot-dev",
                    agent="codex",model="gpt-5.2-codex",projectName="kettu-plugins",
                    title="研发管家主会话",state="running",doing=true,turnStartedAt=now-25000
                };
                var botMainRunFrame=new PulseSync{
                    at=now+1310,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{botMainRunning},approvals=new ApprovalCard[0]
                };
                w.ApplySync(botMainRunFrame);
                w.TogglePin();
                w.Present(19.0,false,now+1310);
                var botMainRunPx=Checks.Draw(w.ui,1);
                Checks.Check(w.ui.BotMainWaitRect("bot-dev").IsEmpty,"running Bot main has no inline wait button");

                var botMainWaitFrame=new PulseSync{
                    at=now+1315,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{botMainWaiting},approvals=new ApprovalCard[0]
                };
                w.ApplySync(botMainWaitFrame);
                w.Present(19.05,false,now+1315);
                var botMainWaitPx=Checks.Draw(w.ui,1);
                var botMainBtn=w.ui.BotMainWaitRect("bot-dev");
                Checks.Check(!botMainBtn.IsEmpty && !botMainRunPx.SequenceEqual(botMainWaitPx),
                    "waiting Bot main renders inline wait button and amber highlight");
                SaveAppearanceImage(RenderOnBackdrop(w.ui,24),"v27-wait-bot-main");
                Checks.Check(new FileInfo("v27-wait-bot-main.png").Length>4096,"v27-wait-bot-main rendered");
                var botMainPt=new Point(botMainBtn.Left+botMainBtn.Width/2.0,botMainBtn.Top+botMainBtn.Height/2.0);
                SessionRecord bmHit;string bmScope;Rect bmRect;
                Checks.Check(w.ui.WaitActionAt(botMainPt,out bmHit,out bmScope,out bmRect)!=null &&
                    bmHit!=null && bmHit.id=="main-dev" && bmScope=="bot_main" && !bmRect.IsEmpty,
                    "WaitActionAt resolves waiting Bot main inline button cleanly");
                int launchesBeforeBotMain=launches.Count;
                click(botMainPt);
                w.Present(19.08,false,now+1320);
                Checks.Check(w.approvalOpen && w.ui.waitFeedbackMode && w.waitFeedbackRow.id=="main-dev" &&
                    launches.Count==launchesBeforeBotMain+1 && launches.Last()==prefix+"main-dev",
                    "clicking Bot main 去处理 opens wait feedback and navigates to Bot main session");
                w.CloseApproval(true);

                // Bot main waiting WITH active children + verified card for Bot main -> non-overlapping chevron + 去审批 opens exact card
                var botMainCard=new ApprovalCard{
                    id="req-bot-main",token="tok-bot-main",title="Bot主会话审批",tool="shell",
                    command="git status",paths=new string[0],verifiedSession=true,sessionId="main-dev",expiresAt=now+180000
                };
                w.ApplySync(new PulseSync{
                    at=now+1325,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{botMainWaiting,parentSess,subWpf},approvals=new[]{botMainCard}
                });
                if(!w.explicitPinned)w.TogglePin();
                w.Present(19.10,false,now+1325);draw();
                var botMainCardBtn=w.ui.BotMainWaitRect("bot-dev");
                var chevronPt=new Point(w.ui.RightX-4,botMainCardBtn.Top+botMainCardBtn.Height/2.0);
                Checks.Check(!botMainCardBtn.IsEmpty && botMainWaiting.HasUniqueApproval &&
                    w.ui.HitBotHeader(chevronPt)=="bot-dev" && botMainCardBtn.Right<chevronPt.X-6,
                    "waiting Bot main with children separates inline 去审批 button from fold chevron");
                var bmCardPt=new Point(botMainCardBtn.Left+botMainCardBtn.Width/2.0,botMainCardBtn.Top+botMainCardBtn.Height/2.0);
                click(bmCardPt);
                w.Present(19.12,false,now+1330);
                Checks.Check(w.approvalOpen && !w.ui.waitFeedbackMode && w.displayedCard!=null &&
                    w.displayedCard.id=="req-bot-main" && CollectText(w.approvalHost).Contains("研发管家"),
                    "clicking verified Bot main 去审批 opens exact Bot main approval card");
                w.CloseApproval(false);

                // 6. Privacy protection in Wait Feedback drawer (ShowTitles=false and LocalTitles=false)
                var privSettings=new PulseOptions{ShowTitles=false,ShowSessions=true,CapsuleMotion=false};
                w.ApplySync(new PulseSync{at=now+1340,settings=privSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{parentSess,subWpf},approvals=new ApprovalCard[0]});
                if(!w.explicitPinned)w.TogglePin();
                w.Present(16,false,now+1340);draw();
                click(waitPt(0));
                w.Present(16.1,false,now+1350);
                string privFb=CollectText(w.approvalHost);
                Checks.Check(w.approvalOpen && !privFb.Contains("WPF and build auditor") &&
                    !privFb.Contains("Pulse 1.5 发布前代码审查") && !privFb.Contains("研发管家") &&
                    privFb.Contains("当前会话（隐私模式）") && privFb.Contains("父会话 · 已隐藏（隐私模式）") &&
                    privFb.Contains("已关闭标题显示") && !privFb.Contains("Kettu 未向灵动岛下发"),
                    "ShowTitles=false hides session, parent and Bot names and explains titles-off accurately without overclaiming");
                w.CloseApproval(true);

                w.ApplySync(new PulseSync{at=now+1400,settings=baseSettings,hosts=hosts,bots=new[]{devBot},
                    sessions=new[]{parentSess,subWpf},approvals=new ApprovalCard[0]});
                w.SetLocalTitles(false);
                if(!w.explicitPinned)w.TogglePin();
                w.Present(16.2,false,now+1400);draw();
                click(waitPt(0));
                w.Present(16.3,false,now+1450);
                string localPrivFb=CollectText(w.approvalHost);
                Checks.Check(w.approvalOpen && !localPrivFb.Contains("WPF and build auditor") &&
                    !localPrivFb.Contains("Pulse 1.5 发布前代码审查") && !localPrivFb.Contains("研发管家"),
                    "LocalTitles=false hides session, parent and Bot names in wait feedback drawer");
                w.SetLocalTitles(true);
                w.CloseApproval(false);
            }finally{w.Cleanup();}
        }
        string wireOut=Encoding.UTF8.GetString(outStream.ToArray());
        Checks.Check(wireOut.Contains("\"id\":\"req-ver-a\"") && wireOut.Contains("\"decision\":\"allow_once\"") &&
            wireOut.Contains("\"id\":\"req-unv-same\"") && wireOut.Contains("\"decision\":\"deny\"") &&
            !wireOut.Contains("req-ver-b"),
            "only explicitly armed target/global cards emitted decisions; no fake or wrong-card decision sent");
    }
    static void CheckMinimalBand(){
        var entry=Demo(0);
        entry.waiting=true;
        var cap=new Capsule{job=entry,active=2,waiting=1,others=new[]{Demo(0)}};
        cap.appearance.Mode=PulseMode.Minimal;
        cap.others[0].plan=new Plan{done=1,total=2};
        cap.appearance.Motion=false;
        int stride=(int)Math.Ceiling(cap.CardWidth*1.25);
        int hPx=(int)Math.Ceiling(cap.CardHeight*1.25);
        var sheet=new DrawingVisual();
        using(var dc=sheet.RenderOpen()){
            dc.DrawRectangle(Brushes.White,null,new Rect(0,0,340,288));
            dc.DrawRectangle(Capsule.Ink("151E30"),null,new Rect(340,0,340,288));
            int row=0;
            foreach(int n in new[]{0,2,3,-1,-2}){
                entry.waiting=n!=-2;
                entry.plan=n<0?null:new Plan{done=n,total=3};
                Checks.Check(n<0?!cap.PlanFraction.HasValue:cap.PlanFraction==n/3.0,"minimal uses only current plan "+n);
                Checks.Check((cap.Signal==PulseSignal.Waiting)==(n!=-2),"waiting and working colors "+n);
                var shot=RenderAppearance(cap,"edge-"+row);
                string label=n==-2?"执行中 · 无计划":n==-1?"等待 · 无计划":"等待 · "+n+" / 3";
                for(int col=0;col<2;col++){
                    double x=col*340+44,y=row*56+12;
                    var text=new FormattedText(label,System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),
                        FlowDirection.LeftToRight,UiFonts.Medium,13,col==0?Brushes.Black:Brushes.White,1.25);
                    dc.DrawText(text,new Point(x,y));
                    dc.DrawImage(shot,new Rect(x,y+24,cap.CardWidth,cap.CardHeight));
                }
                var pixels=Checks.Draw(cap,1.25);
                if(n>=0){
                    int leftX=(int)(stride*0.12), rightX=(int)(stride*0.84);
                    int blueLeft=pixels[(stride*3+leftX)*4],blueRight=pixels[(stride*3+rightX)*4];
                    Checks.Check((n==0?blueLeft>220:blueLeft<60) && (n==3?blueRight<60:blueRight>220),
                        "orange fill and pale remainder "+n);
                }
                if(n==2){
                    cap.tick=1;
                    Checks.Check(pixels.SequenceEqual(Checks.Draw(cap,1.25)),"minimal reduced motion");
                    cap.bandBottom=true;
                    var mirror=Checks.Draw(cap,1.25);
                    Checks.Check(pixels[403]>0 && mirror[403]==0 && mirror[(stride*(hPx-1)+100)*4+3]>0 &&
                        pixels.Skip(stride*8*4).All(b=>b==0),"top and bottom edge transparency");
                    cap.bandBottom=false;
                    cap.appearance.Motion=true;
                    cap.tick=1.6;
                    var animated=Checks.Draw(cap,1.25);
                    int twoThirds=(int)Math.Ceiling(stride*2.0/3.0)+1;
                    Checks.Check(Enumerable.Range(0,animated.Length).All(i=>i/4%stride<twoThirds || animated[i]==pixels[i]),
                        "minimal highlight stays inside two thirds");
                    cap.appearance.Motion=false;
                }
                row++;
            }
        }
        var image=new RenderTargetBitmap(850,360,120,120,PixelFormats.Pbgra32);
        image.Render(sheet);
        SaveAppearanceImage(image,"edge-125");
    }
}
