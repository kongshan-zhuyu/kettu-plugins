using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Options=PluginControl.Options;
using Drawing=System.Drawing;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

class Checks {
    static StringBuilder results=new StringBuilder();
    internal static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        results.AppendLine("PASS  "+name);
    }
    internal static Snapshot Frame(bool online,params Job[] jobs){
        int running=jobs.Count(x=>x.status=="running"),waiting=jobs.Count(x=>x.Waiting);
        var host=new Host{id="local",online=online,running=running,waiting=waiting,unread=0};
        var s=new Snapshot{version=1,updatedAt=1,hosts=new[]{host},activeSessions=jobs,
            summary=new Counts{running=running,waiting=waiting,unread=0}};
        var json=new JavaScriptSerializer();
        return json.Deserialize<Snapshot>(json.Serialize(s));
    }
    static void Render(){
        var target=new RenderTargetBitmap(960,1160,192,192,PixelFormats.Pbgra32);
        var root=new DrawingVisual();
        using(var dc=root.RenderOpen()){
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(18,21,30)),null,new Rect(0,0,480,580));
            for(int i=0;i<4;i++){
                var cap=new Capsule{job=Pulse.Demo(i==3?2:i==2?1:0),expanded=i==1||i==2,
                    active=i==3?0:i==2?2:1,waiting=i==2?1:0,tick=.1,now=1124000,notch=i==0,
                    approvalCount=i==2?1:0,bridgeLive=i==1||i==2,bridgeStatus=i==1||i==2?"本机已连接":"仅快照"};
                cap.job.Number=1;
                if(i==3){cap.job=cap.job.EndNotice(0,6);cap.removed=1;}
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
            new[]{"gpt-6.2-sol","gpt-6.2-sol"},new[]{"gpt-6.2-sol-private","gpt-6.2-sol"},
            new[]{"gpt-6.2-solar","gpt-6.2"},new[]{"gpt-6.3-astra","gpt-6.3-astra"},
            new[]{"gpt-6.3-astra-private-team","gpt-6.3-astra"},
            new[]{"gpt-6.3-astra_internal","gpt-6.3-astra"},
            new[]{"gpt-6.3-astral","gpt-6.3"},
            new[]{"o3-mini","o3-mini"},new[]{"gemini-2.5-pro","gemini-2.5-pro"},
            new[]{"gpt-5.2-2025-12-11","gpt-5.2-2025-12-11"},
            new[]{"claude-sonnet-4-5-20250929","claude-sonnet-4-5-20250929"},
            new[]{"gpt-5-12345678901","gpt-5"},new[]{"gpt-5-12345678","gpt-5"},
            new[]{"gpt-5.2-2025-02-29","gpt-5.2"},new[]{"gpt-5.2-private-team","gpt-5.2"},
            new[]{"gpt-5.2-codex_123456789","gpt-5.2-codex"},
            new[]{"gpt-12345678901",null},new[]{"gpt-5.12345678901",null},new[]{"private/name",null}
        };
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
    static void Counters(){
        var json=new JavaScriptSerializer();
        var o=new Options{Sound=true};
        var m=new MonitorState();
        var running=Frame(true,Pulse.Demo(0));
        m.Next(running,1,o);
        bool ended;
        var broken=json.Deserialize<Snapshot>(json.Serialize(new {version=1,updatedAt=2,summary=new {},
            hosts=new[]{new {id="local",online=true,running=1,waiting=0,unread=0}},activeSessions=new Job[0]}));
        Check(!broken.Valid && !m.Next(broken,2,o) && m.Pick(2,false,o,out ended)!=null && !ended &&
            m.Finished==0 && m.current==running,"empty summary cannot signal end or sound");
        foreach(string area in new[]{"summary","host"})
        foreach(string key in new[]{"running","waiting","unread"}){
            var input=(Map)json.DeserializeObject(json.Serialize(Frame(true)));
            var counts=(Map)(area=="summary"?input["summary"]:((object[])input["hosts"])[0]);
            counts.Remove(key);
            Check(!json.Deserialize<Snapshot>(json.Serialize(input)).Valid,"missing "+area+" "+key);
            foreach(object value in new object[]{null,"0",0.1,false,-1,1}){
                counts[key]=value;
                var frame=MonitorState.Parse(json.Serialize(input));
                Check(frame==null && !m.Next(frame,3,o) && m.current==running && m.Finished==0,
                    "reject invalid or mismatched "+area+" "+key+" "+(value??"null"));
            }
        }
        var swapped=Frame(true,Pulse.Demo(0));
        swapped.hosts[0].running=0;
        swapped.hosts=new[]{swapped.hosts[0],new Host{id="other",online=true,running=1,waiting=0,unread=0}};
        Check(!swapped.Valid,"host mismatch even with correct global totals");
        var starting=Pulse.Demo(0);starting.status=starting.phase="starting";
        Check(MonitorState.Parse(json.Serialize(Frame(true,starting)))!=null,"starting is active but not counted as running");
        var waiting=Frame(true,Pulse.Demo(1));
        waiting.hosts[0].waiting=waiting.summary.waiting=2;
        Check(MonitorState.Parse(json.Serialize(waiting))!=null,"workflow and session waiting may coexist");
        waiting.hosts[0].waiting=waiting.summary.waiting=0;
        Check(!waiting.Valid,"waiting count cannot be smaller than waiting rows");
        var offline=Frame(false);offline.summary.unread=offline.hosts[0].unread=1;
        Check(!offline.Valid && Frame(false).Valid,"offline hosts require zero counts");
        Check(m.Next(Frame(true),4,o) && m.Finished==1,"valid empty frame after malformed frames ends once");
    }
    static void SessionNames(){
        var m=new MonitorState();var opt=new Options();
        var one=Pulse.Demo(0);one.sessionId="one";one.model="gpt-6.3-astra";
        var two=Pulse.Demo(0);two.sessionId="two";two.model=one.model;two.startedAt=1110000;
        var third=Pulse.Demo(0);third.sessionId="third";third.model=one.model;third.phase="read";
        m.Next(Frame(true,one,two,third),0,opt);
        var cap=new Capsule{expanded=true,job=m.jobs[0],others=m.jobs.Skip(1).ToArray(),active=3,now=1229000,unread=1};
        var path=Path.GetTempFileName();
        try{
            Check(!SessionTitles.Enabled(path),"no session names by default");
            SessionTitles.Save(path,true);Check(SessionTitles.Enabled(path),"persist names on");
            SessionTitles.Save(path,false);Check(!SessionTitles.Enabled(path),"persist names off");
            var json=new JavaScriptSerializer();
            var index=json.Serialize(new {version=1,sessions=new[]{
                new {id="two",title="整理项目周报"},new {id="one",title="修复灵动岛\n会话标题"},
                new {id="third",title="检查深色主题和多屏缩放"},
                new {id="unused",title="unused"}}});
            File.WriteAllText(path,index);
            var hidden=Draw(cap,1);
            Check(cap.Heading(cap.job)=="Codex  #1" && cap.Heading(cap.others[0])=="Codex  #2","numbered private fallback");
            cap.titles.Update(path,0,cap.job,cap.others);
            Check(cap.Heading(cap.job)=="#1  修复灵动岛 会话标题" && cap.Heading(cap.others[0])=="#2  整理项目周报","match by ID, not array order");
            Check(!cap.Subtitle(cap.job).Contains("Codex") && cap.Subtitle(cap.job).Contains("本机") &&
                cap.Subtitle(cap.others[0]).Contains("gpt-6.3-astra"),"source and model in subtitle without repeating brand name");
            Check(cap.titles.Get(new Job{sessionId="one",hostId="remote"})==null &&
                  cap.titles.Get(new Job{sessionId="unused",hostId="local"})==null,"skip remote collision and unrelated titles");
            Check(!Draw(cap,1).SequenceEqual(hidden),"visible titles change render");
            var image=new RenderTargetBitmap(2*(int)cap.CardWidth,2*(int)cap.CardHeight,192,192,PixelFormats.Pbgra32);
            image.Render(cap);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
            using(var file=File.Create("title-preview.png"))png.Save(file);
            cap.titles.Clear();
            Check(Draw(cap,1).SequenceEqual(hidden),"clearing names restores private visual");
            cap.titles.Update(path,1,cap.job,new Job[0]);
            Check(cap.titles.Get(cap.others[0])==null,"list disabled removes row titles");
            File.WriteAllText(path,index.Replace("整理项目周报","修复灵动岛 会话标题"));
            cap.titles.Update(path,3,cap.job,cap.others);
            Check(cap.Heading(cap.others[0])=="#2  修复灵动岛 会话标题","same title with different number");
            File.WriteAllText(path,index.Replace("整理项目周报","重新命名"));
            File.SetLastWriteTimeUtc(path,DateTime.UtcNow.AddSeconds(-5));
            cap.titles.Update(path,5,cap.job,cap.others);
            Check(cap.titles.Get(cap.others[0])=="重新命名","refresh rename without new snapshot");
            var invalid=new[]{new {id="one",title="a"},new {id="one",title="b"},new {id="two",title="https://example.org"},
                new {id="third",title="   "}};
            File.WriteAllText(path,json.Serialize(new {version=1,sessions=invalid}));
            cap.titles.Update(path,7,cap.job,cap.others);
            Check(Draw(cap,1).SequenceEqual(hidden),"duplicate id, url and blank titles suppressed");
            foreach(var text in new[]{@"C:\example\notes","sample@example.org","token = example","bearer example",new string('x',1025)}){
                cap.titles.Clear();
                File.WriteAllText(path,json.Serialize(new {version=1,sessions=new[]{new {id="one",title=text}}}));
                cap.titles.Update(path,8,cap.job,cap.others);
                Check(Draw(cap,1).SequenceEqual(hidden),"sensitive or oversized title suppressed");
            }
            foreach(var bad in new[]{"{",index.Replace("\"version\":1","\"version\":2"),new string('x',4194305)}){
                cap.titles.Clear();File.WriteAllText(path,bad);cap.titles.Update(path,9,cap.job,cap.others);
                Check(Draw(cap,1).SequenceEqual(hidden),"invalid session index falls back");
            }
            two.status="waiting";two.waitingForUser=true;
            m.Next(Frame(true,two,third,one),10,opt);
            Check(m.jobs[0].sessionId=="two" && m.jobs[0].Number==2 && m.jobs[1].Number==1,"numbers survive waiting priority");
            m.Next(Frame(true,one),11,opt);
            var next=Pulse.Demo(0);next.sessionId="next";
            m.Next(Frame(true,one,next),12,opt);
            Check(m.jobs[1].Number!=2 && m.jobs[1].Number!=3,"no collision with pending end notice");
        }finally{File.Delete(path);}
    }
    static void RenderList(){
        var job=Pulse.Demo(1);
        job.Number=1;
        job.model="claude-3-7-sonnet-20250219";
        job.plan=new Plan{done=123,total=456};
        var rows=Enumerable.Range(0,7).Select(i=>{
            var j=Pulse.Demo(0);
            j.sessionId="row"+i;j.Number=i+2;
            j.model=i%2==0?"gemini-2.5-flash-preview-05-20":"gpt-5.2-codex";
            if(i%2==0)j.hostId="remote";
            j.phase="compact";j.plan=job.plan;return j;
        }).ToArray();
        var cap=new Capsule{job=job,others=rows,expanded=true,waiting=1,active=7,unread=28,now=99888000,bridgeLive=true,bridgeStatus="本机已连接"};
        int w=(int)cap.CardWidth,h=(int)cap.CardHeight;
        cap.Measure(new Size(w,h));cap.Arrange(new Rect(0,0,w,h));cap.UpdateLayout();
        var png=new PngBitmapEncoder();
        var target=new RenderTargetBitmap(2*w,2*h,192,192,PixelFormats.Pbgra32);
        target.Render(cap);
        Check(cap.CompactRows && cap.VisibleRowCount==6 && cap.OverflowCount==2 &&
            cap.HitMoreRow(new Point(80,h-20)) && cap.Row(0)==job && cap.Row(4)==rows[3],
            "adaptive list: >6 rows renders 6 compact single-line rows plus More row");
        png.Frames.Add(BitmapFrame.Create(target));
        using(var stream=File.Create("list-preview.png"))png.Save(stream);
        var fourCap=new Capsule{job=job,others=rows.Take(3).ToArray(),expanded=true,waiting=1,active=3,now=99888000};
        Check(!fourCap.CompactRows && fourCap.VisibleRowCount==4 && fourCap.OverflowCount==0,"1-4 sessions use two-line rows");
        var sixCap=new Capsule{job=job,others=rows.Take(5).ToArray(),expanded=true,waiting=1,active=5,now=99888000};
        Check(sixCap.CompactRows && sixCap.VisibleRowCount==6 && sixCap.OverflowCount==0,"5-6 sessions use compact one-line rows without More");
    }
    static void Transitions(){
        var m=new MonitorState();bool end;
        var o=new Options();
        var run=Pulse.Demo(0);var ask=Pulse.Demo(1);
        m.Next(Frame(true),0,o);Check(m.Pick(0,false,o,out end)==null,"idle hidden");
        o.HideIdle=false;
        Check(m.Pick(0,false,o,out end).status=="idle" && m.Pick(0,true,o,out end)==null,"idle optional, alerts only wins");
        o.HideIdle=true;
        m.Next(Frame(true,run),1,o);
        Check(!m.Pick(36001,false,o,out end).Waiting&&!end && m.Pick(36001,true,o,out end)==null,"long run never a stall");
        Check(!m.Next(Frame(true,ask),2,o) && m.Pick(2,true,o,out end).Waiting&&!end&&m.expandUntil==8,"waiting silent by default");
        o.Sound=true;
        Check(!m.Next(Frame(true,ask),2.5,o) && m.expandUntil==8,"no repeated sound or extension");
        m.Next(Frame(true,run),3,o);Check(m.Pick(3,false,o,out end)!=null&&!end,"resumed");
        Check(m.Next(Frame(true),4,o)&&m.Pick(5,true,o,out end)!=null&&end,"neutral end and sound");
        Check(m.Pick(10,false,o,out end)==null,"end timeout");
        m.Next(Frame(true,run),12,o);m.Next(Frame(false),13,o);
        Check(m.Pick(13,false,o,out end)==null,"host offline suppresses end");
        ask.sessionId="other";
        Check(m.Next(Frame(true,run,ask),14,o)&&m.Pick(14,false,o,out end).Waiting,"waiting first, sound once");
        m.Next(Frame(true,ask),15,o);Check(m.Pick(15,false,o,out end).Waiting&&!end,"waiting beats completion");
        m.Next(Frame(true,run),16,o);m.Next(Frame(true,run,ask),17,o);m.Next(Frame(true,run),18,o);
        m.Next(Frame(true,run,ask),19,o);Check(m.Finished==0,"resumed task cancels end");
        m.Next(Frame(true,run),20,o);m.Next(Frame(true),21,o);m.Next(Frame(true,run),22,o);
        Check(!m.Pick(22,false,o,out end).Waiting && !end && m.Finished==1 &&
            m.gone[0].Key==ask.Key,"quick restart removes only its own notice");
        m.Next(new Snapshot(),23,o);Check(m.Pick(23,false,o,out end)!=null,"invalid frame ignored");
        o.NotifyEnd=o.NotifyWaiting=false;
        Check(!m.Next(Frame(true,ask),24,o) && m.Pick(24,true,o,out end)==null && m.expandUntil==0,"both alerts disabled");
        Check(!m.Next(Frame(true),25,o) && m.Pick(25,false,o,out end)==null,"end off");
        o.NotifyEnd=o.NotifyWaiting=true;
        var remote=Pulse.Demo(0);remote.hostId="paired";
        var frame=Frame(true,run);
        frame.hosts=new[]{frame.hosts[0],new Host{id="paired",online=true,running=1,waiting=0,unread=0}};
        frame.activeSessions=new[]{run,remote};frame.summary.running=2;
        m.Next(frame,26,o);
        Check(m.jobs.Length==2 && remote.Key!=run.Key,"same session ID on different hosts");
        frame.activeSessions=new[]{remote,run};
        m.Next(frame,26.5,o);
        Check(m.jobs[0].Key==run.Key,"recent activity does not reorder visible rows");
        frame=Frame(true);frame.hosts=new[]{frame.hosts[0],new Host{id="paired",online=true,running=0,waiting=0,unread=0}};
        m.Next(frame,27,o);Check(m.Finished==2,"two online sessions ended together");
        m.Next(Frame(true,run),28,o);Check(m.Finished==0,"resumed plus disconnected host clears batch");
        Check(!Frame(true,run,run).Valid,"duplicate identity rejected");
        remote.agentId="codex~private";
        Check(remote.Agent=="Codex" && remote.Details(o)=="远程 · gpt-5.2" &&
            remote.Duration(1124000)=="运行约 2 分 4 秒","safe family, source, model and estimated duration");
        remote.model="gpt-5-private-team";
        Check(remote.Details(o)=="远程 · gpt-5","custom model suffix suppressed");
        remote.model="private/name";remote.agentId="private";remote.plan.done=9;
        Check(remote.Details(o)=="远程" && remote.Duration(1)==null && remote.AgentKey=="unknown" &&
            remote.Agent=="Agent" && remote.AgentInitial=="P" && !remote.HasPlan,
            "private text, future start, invalid plan suppressed");
        Check(Login.Match(null,"cmd")==false && Login.Match("cmd","cmd")==true && Login.Match("other","cmd")==null,
            "login disabled by default, exact command only");
        var partial=Frame(true);partial.summary.running=1;
        Check(!partial.Valid,"missing running rows cannot fabricate completion");
        var bad=Pulse.Demo(0);bad.status=null;
        Check(!Frame(true,bad).Valid && !Frame(false,run).Valid,"missing status or offline active job rejected");
        o.HideIdle=false;
        m.Next(Frame(false),29,o);
        Check(m.Pick(29,false,o,out end)==null,"offline snapshot is not idle");
        var pending=Frame(true,run);pending.hosts[0].waiting=pending.summary.waiting=1;
        Check(m.Next(pending,30,o) && m.Pick(30,true,o,out end).SummaryOnly &&
            !m.Next(pending,31,o) && m.jobs.Length==1,"aggregate workflow request, no invented session or repeated alert");
        Check(!m.Next(Frame(true,run),32,o) && m.Pick(32,true,o,out end)==null,"workflow request cleared without end");

        var early=Pulse.Demo(1);early.sessionId="early";early.startedAt=990000;
        var login=Pulse.Demo(1);login.sessionId="login";login.status="sign_in";login.waitingKind=null;
        var mixed=Frame(true,run,login,ask,early);
        mixed.summary.waiting=mixed.hosts[0].waiting=5;
        m.Next(mixed,33,o);
        var list=m.OtherRows(false);
        Check(m.Pick(33,false,o,out end).Key==early.Key && list[0].Key==ask.Key && list[1].Key==login.Key &&
            list[2].SummaryOnly && list[2].Requests==2 && list[3].Key==run.Key && list.Length==4,
            "oldest request first, undated login and unassigned requests precede the running row");
        Check(early.Duration(1050000)=="等待约 1 分 0 秒" && login.Duration(1050000)==null &&
            early.Duration(1)==null,"only valid request timestamps have waiting estimates");
        m.Next(Frame(true,run,ask),34,o);
        m.Next(Frame(true,run),35,o);
        Check(m.Finished==3 && m.Pick(40,false,o,out end).Key==run.Key && !end && m.Finished==1 &&
            m.gone[0].Key==ask.Key && !m.gone[0].HasPlan && m.gone[0].Duration(1124000)==null,
            "independent end timeouts leave running identity and no stale progress");
        run.plan=new Plan{total=3,done=0};
        Check(run.HasPlan,"zero of three visible");
        run.plan.done=1;Check(run.HasPlan,"one of three visible");
        run.plan.done=3;Check(!run.HasPlan,"completed plan hidden");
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
        var primary=Desktop.Target("primary");
        Check(primary.work.Width>0 && Desktop.At(new Drawing.Point(-100000,-100000)).work==primary.work,"missing monitor falls back to primary");
        Check(Desktop.Target("cursor").work.Width>0 && Desktop.Target("foreground").work.Width>0,"cursor and foreground targets");
    }
    // Load the shipped manifest, then exercise the actual GitHub reader for every setting.
    static void Manifest(string path){
        var json=new JavaScriptSerializer();
        var root=(Map)json.DeserializeObject(File.ReadAllText(path));
        var extension=(Map)((Map)root["extensions"])["sh.kettu"];
        var settings=((object[])extension["settings"]).Cast<Map>().ToDictionary(s=>(string)s["key"]);
        Check((string)root["name"]=="kettu-pulse" && (string)root["version"]==typeof(Pulse).Assembly.GetName().Version.ToString(3)
            && (int)extension["format"]==1 && settings.Count==26 && settings.Count<=64 &&
            (string)settings["endpoint"]["type"]=="url" && (string)settings["pairKey"]["type"]=="secret" &&
            (string)extension["script"]=="./main.js","manifest identity, version and setting count");
        string file=Path.GetTempFileName();
        try{
            var gate=new PluginControl(file,Path.GetTempPath(),file+".binding");
            var values=new Map();
            var plugins=new Map();
            plugins[gate.GithubId]=new {id=gate.GithubId,source=new {kind="github",url=PluginControl.Github},
                contents=new {name=root["name"],settings=extension["settings"]},enabled=true,values};
            Func<Options> read=delegate{
                File.WriteAllText(file,json.Serialize(new {version=1,plugins}));
                return gate.Read();
            };
            var defaults=read();
            foreach(var pair in settings){
                string key=pair.Key;
                if(key=="pairKey" || key=="endpoint")continue;
                var setting=pair.Value;
                var field=typeof(Options).GetField(Char.ToUpperInvariant(key[0])+key.Substring(1));
                Func<Options,object> value=o=>field.FieldType==typeof(int)?field.GetValue(o).ToString():field.GetValue(o);
                bool flag=(string)setting["type"]=="boolean";
                object[] choices=flag?new object[]{true,false}:((object[])setting["options"]).Cast<Map>().Select(c=>c["value"]).ToArray();
                Check(Object.Equals(value(defaults),setting["default"]) && (flag || ((string)setting["type"]=="select" &&
                    Object.Equals(choices[0],setting["default"]))),"market default "+key);
                foreach(object choice in choices){
                    values[key]=choice;
                    Check(Object.Equals(value(read()),choice),"market "+key+"="+choice);
                }
                values[key]=null;
                Check(read()==null,"explicit null pauses "+key);
                values.Clear();
            }
            foreach(bool? alerts in new bool?[]{null,false,true})
            foreach(bool? bottom in new bool?[]{null,false,true}){
                values.Clear();
                if(alerts.HasValue)values["onlyAlerts"]=alerts;
                if(bottom.HasValue)values["bottom"]=bottom;
                var o=read();
                Check(o.Bottom==(bottom??false) && o.OnlyAlerts==(alerts??false) && o.HideIdle && !o.Sound,
                    "legacy values alerts="+alerts+" bottom="+bottom);
            }
        }finally{File.Delete(file);}
    }
    public static int Run(string manifest){
        try{
            if(manifest!=null)Manifest(manifest);
            Pulse.CheckControl();
            Pulse.CheckCommunity();
            Check(Frame(true,Pulse.Demo(0)).Valid,"simulated schema v1");
            Transitions();Counters();ModelPrivacy();SessionNames();
            Layout();
            VisualSettings();RenderList();Render();Check(new FileInfo("preview.png").Length>2048,"WPF rendered");
            return 0;
        }catch(Exception e){results.AppendLine("FAIL  "+e.GetType().Name+" "+e.Message);return 1;}
        finally{File.WriteAllText("checks.txt",results.ToString());}
    }
}

partial class Pulse {
    void CheckTitleSwitch(){
        var first=Demo(0);
        var second=Demo(0);second.sessionId="another";
        var frame=Checks.Frame(true,first,second);
        var remote=Demo(0);remote.hostId="paired";
        frame.hosts=new[]{frame.hosts[0],new Host{id="paired",online=true,running=1,waiting=0,unread=0}};
        frame.activeSessions=new[]{first,second,remote};frame.summary.running=3;
        state.Next(frame,4,options);
        File.WriteAllText(titleIndex,new JavaScriptSerializer().Serialize(new {version=1,sessions=new[]{
            new {id=first.sessionId,title="整理周报"},new {id=second.sessionId,title="核对图表"}}}));
        hover=true;
        Checks.Check(!titlesItem.Checked && Present(4,false) && ui.expanded && ui.others.Length==2 &&
            ui.Heading(first)=="Codex  #1" && ui.Heading(second)=="Codex  #2","multiple Codex private by default");
        Func<byte[]> pixels=()=>{ui.now=1124000;ui.tick=0;return Checks.Draw(ui,1);};
        var hidden=pixels();
        titlesItem.PerformClick();
        Checks.Check(File.ReadAllText(titlePreference)=="on" && Present(4,false) &&
            ui.Heading(first)=="#1  整理周报" && ui.Heading(second)=="#2  核对图表" &&
            ui.Heading(remote)=="Codex  #3" && !pixels().SequenceEqual(hidden),"tray opt-in titles, remote collision stays private");
        titlesItem.PerformClick();
        Checks.Check(File.ReadAllText(titlePreference)=="off" && pixels().SequenceEqual(hidden) &&
            Present(4,false) && pixels().SequenceEqual(hidden),"tray off immediately restores private pixels and stays private");
        titlesItem.PerformClick();
        Present(4,false);
        using(File.Open(titlePreference,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
            Checks.Check(!SetTitles(false) && !titlesItem.Checked && pixels().SequenceEqual(hidden) &&
                Present(4,false) && pixels().SequenceEqual(hidden),"write failure clears titles for current process");
        }
        titlesItem.PerformClick();
        hover=false;
        Checks.Check(Present(4,false) && !ui.expanded && ui.titles.Get(first)==null,"collapse clears title cache");
        hover=true;
        Checks.Check(Present(4,false) && ui.titles.Get(first)!=null,"expanded titles restored before disable");
    }

    // Use the real gate and controls without starting timers or publishing a tray icon.
    internal static void CheckControl(){
        string file=Path.GetTempFileName();
        Pulse window=null;
        try {
            var gate=new PluginControl(file,Path.Combine(Path.GetTempPath(),"PulseMock","plugin"),file+".binding");
            int reads=0;
            window=new Pulse(gate,delegate(double t){
                reads++;
                window.state.Next(Checks.Frame(true,Demo(0)),t,window.options);
            },file+".index",file+".preference");
            var json=new JavaScriptSerializer();
            var entries=new System.Collections.Generic.Dictionary<string,object>();
            Action save=delegate{File.WriteAllText(file,json.Serialize(new {version=1,plugins=entries}));};
            var local=new {kind="local",path=gate.Local};
            var github=new {kind="github",url=PluginControl.Github};
            var contents=new {name="kettu-pulse"};
            Func<object,object,object> record=(enabled,values)=>new {id=gate.LocalId,source=local,contents,enabled,values};
            var defaults=new {onlyAlerts=false,bottom=false};
            Checks.Check(gate.GithubId=="p8fceb41f4bcf","GitHub source ID matches Kettu");
            entries["p000000000000"]=record(true,defaults);
            save();window.SyncPlugin(0);
            Checks.Check(reads==0 && !window.demoItem.Enabled,"other plugin ID ignored");
            entries.Clear();
            entries[gate.LocalId]=record(true,new {});
            save();window.SyncPlugin(1);
            Checks.Check(reads==1 && !window.bottom && !window.onlyAlerts && window.demoItem.Enabled,"local enabled with defaults");
            window.bottomItem.PerformClick();window.SyncPlugin(2);
            Checks.Check(window.bottom && window.bottomItem.Checked,"tray override survives polling");
            entries[gate.LocalId]=record(true,new {onlyAlerts=true,bottom=true});
            save();window.SyncPlugin(3);
            Checks.Check(window.onlyAlerts && window.bottom && window.alertsItem.Checked,"live settings applied");
            entries[gate.LocalId]=record(true,defaults);
            save();window.SyncPlugin(4);
            Checks.Check(!window.onlyAlerts && !window.bottom,"settings reset");
            window.CheckTitleSwitch();
            window.ui.job=window.state.current.activeSessions[0];
            window.ui.others=DemoOthers();window.demoUntil=100;window.stamp=9;
            entries[gate.LocalId]=record(false,defaults);
            save();window.SyncPlugin(5);window.SyncPlugin(6);
            Checks.Check(reads==4 && window.state.current==null && window.ui.others.Length==0 &&
                window.ui.titles.Get(Demo(0))==null &&
                window.ui.job==null && window.demoUntil==0 && window.stamp==-1 && !window.demoItem.Enabled,
                "repeated disable clears tasks and demo, no snapshot reads");
            entries[gate.LocalId]=record(true,new {onlyAlerts=true,bottom=true});
            save();window.SyncPlugin(7);
            Checks.Check(reads==5 && window.state.current!=null && window.state.Finished==0 &&
                window.onlyAlerts && window.bottom,"resume with fresh state");
            entries.Remove(gate.LocalId);save();window.SyncPlugin(8);
            Checks.Check(reads==5 && window.options==null && window.state.current==null,"uninstall pauses");
            entries[gate.GithubId]=new {id=gate.GithubId,source=github,contents,enabled=true,values=defaults};
            save();window.SyncPlugin(9);
            Checks.Check(reads==6 && window.options.Id==gate.GithubId,"GitHub enabled");
            entries[gate.LocalId]=record(true,defaults);save();window.SyncPlugin(10);
            Checks.Check(reads==6 && window.options==null,"ambiguous installs pause");
            entries.Remove(gate.GithubId);
            entries[gate.LocalId]=new {id=gate.LocalId,source=github,contents,enabled=true,values=defaults};
            save();window.SyncPlugin(11);
            entries[gate.LocalId]=new {id=gate.LocalId,source=local,contents=new {name="other"},enabled=true,values=defaults};
            save();window.SyncPlugin(12);
            entries[gate.LocalId]=record("true",defaults);save();window.SyncPlugin(13);
            entries[gate.LocalId]=record(true,new {bottom="false"});save();window.SyncPlugin(14);
            Checks.Check(reads==6,"wrong source, name and invalid booleans rejected");
            entries[gate.LocalId]=record(true,defaults);
            File.WriteAllText(file,json.Serialize(new {version=2,plugins=entries}));window.SyncPlugin(15);
            File.WriteAllText(file,"{");window.SyncPlugin(16);
            save();using(File.Open(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){window.SyncPlugin(17);}
            File.Delete(file);window.SyncPlugin(18);
            Checks.Check(reads==6 && window.options==null,"unknown version, broken, locked and missing state pause");
            save();window.SyncPlugin(19);
            Checks.Check(reads==7 && window.options!=null,"recovery after missing state");
            window.CheckDisplay();
            var changed=new {style="notch",size="large",opacity="70",align="right",monitor="cursor",
                hideIdle=false,hideFullscreen=true,sound=true,notifyEnd=false,notifyWaiting=false,
                showSource=false,showModel=false,showDuration=false,showSessions=false,showPlan=false,
                hoverExpand=false,collapseSeconds="3"};
            entries[gate.LocalId]=record(true,changed);
            save();window.SyncPlugin(20);
            var o=window.options;
            Checks.Check(o.Style=="notch" && o.Scale==1.2 && o.Opacity==70 && window.position=="right" &&
                o.Monitor=="cursor" && !o.HideIdle && o.HideFullscreen && o.Sound && !o.NotifyWaiting && !o.NotifyEnd &&
                !o.ShowPlan && !o.ShowSource && !o.ShowModel && !o.ShowDuration && !o.ShowSessions &&
                !o.HoverExpand && o.CollapseSeconds==3,"all new configuration fields load");
            window.hover=true;
            Checks.Check(!window.Present(20,true) && window.Present(20,false) && window.ui.notch && !window.ui.expanded &&
                window.Opacity==.7 && window.ui.job.Details(o)=="" && window.listItem.Enabled,
                "fullscreen hides then restores, hover and details disabled");
            window.listItem.PerformClick();
            Checks.Check(window.Present(window.Now,false) && window.ui.expanded && window.ui.others.Length==0,
                "tray opens a single card without hover or list");
            window.bottomItem.PerformClick();window.Present(21,false);
            Checks.Check(!window.ui.notch,"bottom always pill");
            entries[gate.LocalId]=record(true,new {opacity=85});
            save();window.SyncPlugin(22);
            Checks.Check(window.options==null,"invalid select type rejected");
            entries[gate.LocalId]=record(true,new {monitor="other"});
            save();window.SyncPlugin(23);
            Checks.Check(window.options==null,"invalid select value rejected");
            entries.Remove(gate.LocalId);
            entries[gate.GithubId]=new {id=gate.GithubId,source=github,contents,enabled=true,
                values=new {hoverExpand=false,collapseSeconds="10"}};
            save();window.SyncPlugin(24);
            window.CheckManual();
            entries.Clear();
            entries[gate.LocalId]=record(true,new {endpoint=PulseBridge.Origin,preview=false});
            save();window.SyncPlugin(25);
            window.CheckInlineApproval();
            CheckSetupPanel();
            window.CheckMarketAppearance((manifest,values)=>{
                entries[gate.LocalId]=new {id=gate.LocalId,source=local,contents=manifest,enabled=true,values};
                save();window.SyncPlugin(100);
            });
            entries.Clear();save();window.SyncPlugin(101);
            Checks.Check(gate.Problem.Contains("尚未安装"),"missing plugin diagnosis");
        } finally {
            File.Delete(file+".index");File.Delete(file+".preference");File.Delete(file);
            if(window!=null){window.Cleanup();window.Close();}
        }
    }

    // Synthetic listing only. Key computed independently with Node's crypto.createHash.
    internal static void CheckCommunity(){
        const string listing="abcdefgh23", key="p45c1cf6d0d18", origin="@test-only/kettu-pulse";
        const string line="kettu:"+listing+" "+origin;
        string file=Path.GetTempFileName(), binding=file+".binding";
        var gate=new PluginControl(file,Path.GetTempPath(),binding);
        int reads=0;
        Pulse window=null;
        try{
            window=new Pulse(gate,delegate(double t){
                reads++;
                window.state.Next(Checks.Frame(true,Demo(0)),t,window.options);
            },file+".index",file+".preference");
            var json=new JavaScriptSerializer();
            const string release="1.4.0";
            Checks.Check(PluginControl.Version==release,"community gate matches 1.4.0");
            var contents=new Map{{"name","kettu-pulse"},{"version",release}};
            var source=new Map{{"kind","kettu"},{"id",listing}};
            var record=new Map{{"id",key},{"source",source},{"development",false},{"enabled",true},
                {"origin",origin},{"revision",release},{"contents",contents},{"values",new {bottom=true,showModel=false}}};
            var plugins=new Map{{key,record}};
            Action save=delegate{File.WriteAllText(file,json.Serialize(new {version=1,plugins}));};
            Action<string> paused=reason=>{
                int before=reads;
                window.SyncPlugin(0);window.SyncPlugin(1);
                Checks.Check(reads==before && window.options==null && window.state.current==null &&
                    window.ui.job==null && window.ui.others.Length==0 && window.demoUntil==0 &&
                    !window.demoItem.Enabled && !window.IsVisible,"community pauses: "+reason);
            };
            Func<string,bool> accept=value=>true;
            save();
            paused("unbound despite exact name");
            Checks.Check(gate.Problem.Contains("来源"),"unbound source diagnosis");
            int prompts=0;
            foreach(string wrong in new[]{line+" extra",line+"\n",line.ToUpperInvariant(),"kettu:abcdefgh24 "+origin,
                "kettu:abcdefgh01 "+origin,line.Replace("test-only","wrong"),line.Replace("pulse","other")}){
                Checks.Check(!gate.Bind(wrong,value=>{prompts++;return true;}),"bad binding rejected "+wrong.Trim());
            }
            Checks.Check(prompts==0 && !gate.Bind(line,value=>false) && !File.Exists(binding),"no implicit trust or write on cancel");
            Checks.Check(!gate.Bind(line,value=>{record["enabled"]=false;save();return true;}) &&
                !File.Exists(binding) && !gate.Bind(line,accept),"disabled before or during confirmation");
            record["enabled"]=true;save();
            Checks.Check(gate.Bind(line,value=>value==line) && File.ReadAllText(binding)==json.Serialize(line),
                "confirmed binding saves only public source");
            record["revision"]=contents["version"]="1.1.3";save();
            paused("older plugin with 1.4.0 EXE");
            Checks.Check(gate.Problem.Contains("版本不匹配"),"community version diagnosis");
            Checks.Check(!gate.Bind(line,accept),"cannot rebind an outdated community install");
            record["revision"]=release;save();paused("plugin contents not yet updated");
            contents["version"]=release;save();
            window.SyncPlugin(2);
            Checks.Check(reads==1 && window.options.Id==key && window.bottom && !window.options.ShowModel &&
                window.Present(2,false) && File.ReadAllText(binding)==json.Serialize(line),
                "upgrade to 1.4.0 resumes with original binding and settings");
            window.demoUntil=30;
            record["enabled"]=false;save();paused("disabled clears active demo and task");
            record["enabled"]=true;save();window.SyncPlugin(3);
            Checks.Check(reads==2 && window.state.current!=null && window.demoUntil==0,"community resumes fresh");
            plugins.Clear();save();paused("uninstalled");
            plugins["p000000000000"]=record;save();paused("incorrect derived key");
            plugins.Clear();plugins[key]=record;
            Action<Map,string,object> reject=(map,field,bad)=>{
                object old=map[field];map[field]=bad;save();paused("invalid "+field+" "+bad);map[field]=old;
            };
            reject(record,"id","p000000000000");
            reject(record,"origin","@other/kettu-pulse");
            reject(record,"origin","@TEST-ONLY/kettu-pulse");
            reject(record,"origin",origin+"-fake");
            reject(record,"development",true);
            reject(record,"development","false");
            reject(record,"revision","1.1.3");
            reject(record,"revision","1.3.1");
            reject(record,"enabled","true");
            reject(record,"values",null);
            reject(record,"values",new object[0]);
            reject(record,"values",new {showModel="true"});
            reject(record,"values",new {opacity="20"});
            reject(source,"kind","github");
            reject(source,"id","abcdefgh24");
            reject(contents,"name","unrelated");
            reject(contents,"version","1.3.1");
            plugins[gate.GithubId]=new {id=gate.GithubId,source=new {kind="github",url=PluginControl.Github},
                enabled=true,contents,values=new {}};
            save();paused("GitHub plus community");
            Checks.Check(!gate.Bind(line,accept),"ambiguous rebind refused");
            record["enabled"]=false;save();paused("disabled community plus GitHub");
            File.Delete(binding);paused("unbound disabled community plus GitHub");
            plugins.Remove(gate.GithubId);
            record["enabled"]=true;save();
            Checks.Check(gate.Bind(line,accept),"bind after removing conflicting source");
            plugins[gate.LocalId]=new {id=gate.LocalId,source=new {kind="local",path=gate.Local},
                enabled=false,contents,values=new {}};
            save();paused("disabled local plus community");
            plugins.Remove(gate.LocalId);
            plugins["p000000000000"]=new {source=new {kind="kettu",id="abcdefgh24"},contents,enabled=false};
            save();paused("second lookalike even disabled");
            plugins["p000000000000"]=new {source=new {kind="github",url="https://github.com/example/fake"},contents,enabled=true};
            save();paused("unknown GitHub fork with identical package name");
            plugins["p000000000000"]=new {source=new {kind="kettu",id="abcdefgh24"},contents=new {name="unrelated"}};
            save();window.SyncPlugin(4);
            Checks.Check(reads==3 && window.options.Id==key,"unrelated community plugin ignored");
            using(File.Open(binding,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){paused("binding locked");}
            File.WriteAllText(binding,"{");paused("binding corrupt");
            File.WriteAllText(binding,new string('x',513));paused("binding too large");
            File.WriteAllText(binding,json.Serialize("kettu:abcdefgh24 "+origin));paused("different bound ID");
            Checks.Check(gate.Bind(line,accept) && gate.Read()!=null,"atomic replacement of stale binding");
            File.WriteAllBytes(file,new byte[]{0xff});paused("invalid UTF-8");
            File.WriteAllText(file,"{");paused("broken state");
            using(var output=File.Create(file)){output.SetLength(4194305);}
            paused("oversized state");
            save();window.SyncPlugin(5);
            Checks.Check(reads==4 && gate.Unbind() && !File.Exists(binding),"unbind removes only local binding");
            paused("unbound again");
            Checks.Check(File.Exists(file) && gate.Unbind(),"idempotent unbind preserves installer state");
        }finally{
            File.Delete(binding);File.Delete(file);
            if(window!=null){window.Cleanup();window.Close();}
        }
    }

    void CheckManual(){
        var running=Demo(0);
        var pending=Checks.Frame(true,running);
        pending.summary.waiting=pending.hosts[0].waiting=1;
        listItem.PerformClick();
        double t=Now;
        Checks.Check(Present(t,false) && ui.expanded && !ui.job.Waiting,"tray opens running job");
        state.Next(pending,t+1,options);
        Checks.Check(Present(t+1,false) && ui.expanded && ui.job.SummaryOnly && ui.waiting==1 &&
            ui.others.Length==1 && !ui.others[0].Waiting,"new workflow request preempts manual view");
        listUntil=0;
        onlyAlerts=true;
        listItem.PerformClick();
        Checks.Check(Present(Now,false) && ui.expanded && ui.job.SummaryOnly && ui.others.Length==1,
            "opening tray on pending workflow retains priority in alerts-only mode");
        options.ShowSessions=false;
        listItem.PerformClick();
        Checks.Check(Present(Now,false) && ui.expanded && ui.job.SummaryOnly && ui.others.Length==0,
            "hidden list keeps pending main card");
        onlyAlerts=false;
        var second=Demo(0);second.sessionId="second";
        state.Next(Checks.Frame(true,running,second),Now,options);
        listItem.PerformClick();
        Checks.Check(Present(Now,false) && ui.expanded && ui.others.Length==0 && ui.job.Details(options).Contains("gpt-5.2"),
            "manual details with both hover and extra rows disabled");
        Checks.Check(Present(listUntil+.1,false) && !ui.expanded,"manual details close on timer");
    }

    void CheckDisplay(){
        Checks.Check(options.HoverExpand && options.NotifyWaiting && options.NotifyEnd && options.HideIdle &&
            options.ShowModel && options.ShowPlan && options.ShowSessions && options.ShowSource && options.ShowDuration &&
            !options.Sound && !options.HideFullscreen && options.CollapseSeconds==6 && options.Opacity==100 &&
            options.Size=="normal" && options.Align=="center" && options.Monitor=="primary" && options.Style=="pill",
            "legacy settings preserve defaults");
        var jobs=Enumerable.Range(0,7).Select(i=>{var j=Demo(i==6?1:0);j.sessionId="demo"+i;return j;}).ToArray();
        options.CollapseSeconds=3;
        state.Next(Checks.Frame(true,jobs),25,options);
        Checks.Check(Present(25,false) && ui.expanded && ui.job.Waiting && ui.CompactRows && ui.VisibleRowCount==6 && ui.OverflowCount>=1 &&
            ui.HitMoreRow(new Point(100,ui.CardHeight-20)),
            "waiting list adapts to 6 compact rows plus overflow More row");
        Checks.Check(Present(29,false) && !ui.expanded && ui.job.Waiting,"waiting remains compact after timeout");
        hover=true;
        Checks.Check(Present(30,false) && ui.expanded && ui.others.Length==6,"hover expands list");
        hover=false;
        listItem.PerformClick();
        Checks.Check(Present(Now,false) && ui.expanded,"tray expands sessions");
        int awareness;
        Checks.Check(Desktop.GetProcessDpiAwareness(IntPtr.Zero,out awareness)==0 && awareness==2,
            "process is per-monitor DPI aware");
        VerifyWholeWindowDpi("expanded-offscreen");
        Checks.Check(!IsVisible && hwnd==IntPtr.Zero && !ShowActivated,"offline suite never shows or positions a window");
        listUntil=0;
        options.ShowSessions=false;
        hover=true;
        Checks.Check(Present(31,false) && ui.others.Length==0,"session list disabled");
        demoUntil=40;
        Checks.Check(Present(32,false) && !ui.demo && ui.job.Waiting,"real request beats demo");
        demoUntil=0;
        hover=false;
        options.CollapseSeconds=6;
        state.Next(Checks.Frame(true),33,options);
        Checks.Check(Present(33,false) && ui.ended && !ui.expanded && Present(37,false) &&
            ui.ended && !ui.expanded && !Present(39,false),"end stays compact then hides");
        options.CollapseSeconds=10;
        state.Next(Checks.Frame(true,Demo(1)),40,options);
        Checks.Check(Present(49,false) && ui.expanded && Present(50,false) && !ui.expanded,
            "ten second timeout preserves pending request");
        options.ShowSessions=true;
        state=new MonitorState();
        state.Next(Checks.Frame(true,jobs),51,options);
        state.Next(Checks.Frame(true,jobs.Take(6).ToArray()),52,options);
        Checks.Check(Present(52,false) && !ui.expanded && ui.removed==1,"one completion cannot expand the remaining sessions");
        hover=true;
        Checks.Check(Present(52,false) && !ui.ended && ui.VisibleRowCount==6 && ui.OverflowCount==1 && ui.active==6 && ui.removed==1 &&
            ui.others.Last().Ended && ui.others.Last().Number==1,"ended session follows all remaining sessions");
        state=new MonitorState();
    }

    static string SignTest(string key,string data){
        using(var h=new System.Security.Cryptography.HMACSHA256(Encoding.UTF8.GetBytes(key)))
            return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(data))).Replace("-","").ToLowerInvariant();
    }
    static string BridgeSync(PulseBridge link,string key,object[] cards,long helloDeltaMs,object ackResult=null){
        var json=new JavaScriptSerializer();
        string nonce=PulseBridge.RandomHex(24);
        string hBody=json.Serialize(new {at=PulseBridge.UtcNowMs+helloDeltaMs});
        string hRaw=json.Serialize(new {stage="hello",nonce,body=hBody,mac=SignTest(key,"in|hello|"+nonce+"|"+hBody)});
        var hRes=(Map)json.DeserializeObject(link.Handle(hRaw));
        var hData=(Map)json.DeserializeObject((string)hRes["body"]);
        string sBody=json.Serialize(new {challenge=(string)hData["challenge"],sessions=new object[0],cards,result=ackResult});
        string sRaw=json.Serialize(new {stage="sync",nonce,body=sBody,mac=SignTest(key,"in|sync|"+nonce+"|"+sBody)});
        return link.Handle(sRaw);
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
                Checks.Check(tl.X>=15 && tl.Y>=Capsule.Header && br.X<=ui.ActualWidth-15 && br.Y<=ui.ActualHeight+0.5,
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
            dc.DrawRectangle(new VisualBrush(root){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top},null,new Rect(0,0,lw,lh));
        }
        var bmp=new RenderTargetBitmap((int)Math.Round(lw*2),(int)Math.Round(lh*2),192,192,PixelFormats.Pbgra32);
        bmp.Render(dv);bmp.Freeze();
        return bmp;
    }
    void CheckAutoAuth(){
        // 1. Official RFC 7748 Section 6.1 X25519 test vector
        var aPriv=X25519.FromHex("a546e36bf0527c9d3b16154b82465edd62144c0ac1fc5a18506a2244ba449ac4");
        var bPub=X25519.FromHex("e6db6867583030db3594c1a424b15f7c726624ec26b3353b10a903a6d0ab1c4c");
        var expected="c3da55379de9c6908e94ea4df28d084f32eccf03491c71f754b4075577a28552";
        Checks.Check(X25519.Hex(X25519.ScalarMult(aPriv,bPub))==expected,"RFC 7748 X25519 test vector");

        // 2. DPAPI AutoIdentity create, reload, source isolation & unpair never resurrects
        string dir=Path.Combine(Path.GetTempPath(),"pulse-auth-"+Guid.NewGuid().ToString("N"));
        try{
            var id1=AutoIdentity.LoadOrCreate(dir,"p111111111111",true);
            var id1Reload=AutoIdentity.LoadOrCreate(dir,"p111111111111",false);
            Checks.Check(id1!=null && id1Reload!=null && id1.Fingerprint==id1Reload.Fingerprint && id1.PublicHex==id1Reload.PublicHex,
                "DPAPI auto identity persists stable fingerprint per source");
            // Source isolation: copying key file to another plugin ID must fail DPAPI entropy check.
            File.Copy(AutoIdentity.AutoKeyPath(dir,"p111111111111"),AutoIdentity.AutoKeyPath(dir,"p222222222222"));
            bool wrongSourceFailed=false;
            try{AutoIdentity.LoadOrCreate(dir,"p222222222222",false);}catch{wrongSourceFailed=true;}
            Checks.Check(wrongSourceFailed,"DPAPI auto identity enforces source isolation");
            // Mutual X25519 auth handshake + wrong fingerprint rejection
            var autoBridge=new PulseBridge(id1,0);
            autoBridge.Configure(true,true,true,false);
            var cPriv=X25519.Clamp(X25519.RandomBytes(32));
            string cPub=X25519.Hex(X25519.PublicKey(cPriv));
            string cFp=X25519.ClientFingerprint(cPub);
            var ePriv=X25519.Clamp(X25519.RandomBytes(32));
            string ePub=X25519.Hex(X25519.PublicKey(ePriv));
            var json=new JavaScriptSerializer();
            string nonce=PulseBridge.RandomHex(24);
            string aBody=json.Serialize(new {at=PulseBridge.UtcNowMs,pub=cPub,eph=ePub});
            string aRaw=json.Serialize(new {stage="auth",nonce,body=aBody,mac=""});
            // Wrong endpoint fingerprint rejected
            autoBridge.SetAutoPeer(new string('0',32),cFp);
            bool badEp=false;try{autoBridge.Handle(aRaw);}catch(InvalidDataException){badEp=true;}
            Checks.Check(badEp,"auto auth rejects mismatched endpoint fingerprint");
            // Wrong client fingerprint rejected
            autoBridge.SetAutoPeer(id1.Fingerprint,new string('f',32));
            bool badCli=false;try{autoBridge.Handle(aRaw);}catch(InvalidDataException){badCli=true;}
            Checks.Check(badCli,"auto auth rejects impersonating client without host status fingerprint");
            // Valid mutual auth -> derives ephemeral key -> hello confirms -> replay rejected
            autoBridge.SetAutoPeer(id1.Fingerprint,cFp);
            var aRes=(Map)json.DeserializeObject(autoBridge.Handle(aRaw));
            var srv=(Map)json.DeserializeObject((string)aRes["body"]);
            string sPub=(string)srv["pub"],sEph=(string)srv["eph"],aCh=(string)srv["challenge"];
            long sAt=Convert.ToInt64(srv["at"]);
            Checks.Check(X25519.ServerFingerprint(sPub)==id1.Fingerprint,"server proves pinned public fingerprint");
            var dh1=X25519.ScalarMult(ePriv,X25519.FromHex(sEph));
            var dh2=X25519.ScalarMult(ePriv,X25519.FromHex(sPub));
            var dh3=X25519.ScalarMult(cPriv,X25519.FromHex(sEph));
            string transcript="kettu-pulse-auth-v2|"+id1.Fingerprint+"|"+cFp+"|"+nonce+"|"+aCh+"|"+sPub+"|"+cPub+"|"+ePub+"|"+sEph+"|"+sAt;
            string ikm=X25519.Hex(dh1)+X25519.Hex(dh2)+X25519.Hex(dh3);
            string sessKey=SignTest(ikm,"key|"+transcript);
            Checks.Check((string)aRes["mac"]==SignTest(sessKey,"srv|"+transcript),"mutual X25519 server MAC verified");
            BridgeSync(autoBridge,sessKey,new object[0],0);
            Checks.Check(autoBridge.IsLive && autoBridge.Status=="本机已连接","3-way mutual auth activates ephemeral session key");
            bool replayAuth=false;try{autoBridge.Handle(aRaw);}catch(InvalidDataException){replayAuth=true;}
            Checks.Check(replayAuth,"replayed auth nonce rejected");
            // Legacy manual bridge strictly rejects stage=auth (no silent downgrade)
            var legacyBridge=new PulseBridge(PulseBridge.RandomHex(32),0);
            legacyBridge.Configure(true,true,true,false);
            bool legacyNoDowngrade=false;try{legacyBridge.Handle(aRaw);}catch(InvalidDataException){legacyNoDowngrade=true;}
            Checks.Check(legacyNoDowngrade,"legacy manual bridge rejects auto auth (no silent downgrade)");
            // Unpair persists flag and prevents auto-resurrection
            AutoIdentity.MarkUnpaired(dir,"p111111111111");
            Checks.Check(AutoIdentity.IsUnpaired(dir,"p111111111111") && AutoIdentity.LoadOrCreate(dir,"p111111111111",true)==null,
                "unpair persists and never auto-resurrects");
        }finally{try{Directory.Delete(dir,true);}catch{}}
    }
    static void CheckSetupPanel(){
        var guide=new SetupPanel();
        var config=new Options{NativeAppearance=true};
        guide.UpdateState(null,"请安装插件",false,false,false,false,false,false,false);
        Checks.Check(guide.CopyButton.Visibility==Visibility.Collapsed && guide.Heading.Contains("检查插件"),"missing plugin cannot create pairing");
        guide.UpdateState(config,null,true,true,false,false,false,false,false);
        Checks.Check(guide.CopyButton.Visibility==Visibility.Visible &&
            guide.Heading.Contains("尚未配对"),"offline guide offers optional connection without creating it");
        Action<string> render=name=>{
            guide.Measure(new Size(528,Double.PositiveInfinity));
            var h=Math.Ceiling(guide.DesiredSize.Height);
            guide.Arrange(new Rect(0,0,528,h));guide.UpdateLayout();
            var shot=new RenderTargetBitmap(660,(int)Math.Ceiling(h*1.25),120,120,PixelFormats.Pbgra32);
            shot.Render(guide);
            SaveAppearanceImage(shot,name);
        };
        render("setup-guide");
        guide.UpdateState(config,null,true,true,false,false,false,false,true);
        Checks.Check(guide.Heading.Contains("已复制"),"copy feedback waits for verified connection");
        guide.UpdateState(config,null,true,true,true,false,false,false,false);
        Checks.Check(guide.CopyButton.Visibility==Visibility.Collapsed && guide.Heading.Contains("旧版"),"guide leaves manual pairing alone");
        guide.UpdateState(config,null,true,true,false,false,false,true,false);
        Checks.Check(guide.Heading.Contains("已连接") && guide.CopyButton.Visibility==Visibility.Collapsed,"guide connection confirmed only when live");
        render("setup-connected");
        string dir=Path.Combine(Path.GetTempPath(),"pulse-guide-"+Guid.NewGuid().ToString("N"));
        Checks.Check(ShouldOfferSetup(dir),"first run offers setup");
        Directory.CreateDirectory(dir);
        try{
            foreach(var name in new[]{"setup-seen","auto-ptest.bin","pair-ptest.bin","unpaired-ptest.flag"}){
                string marker=Path.Combine(dir,name);
                File.WriteAllText(marker,"");
                Checks.Check(!ShouldOfferSetup(dir),"skip guide for "+name);
                File.Delete(marker);
            }
        }finally{Directory.Delete(dir);}
    }
    void CheckMarketAppearance(Action<object,object> publish){
        var declared=new[]{"capsuleMode","capsuleMotion","bandBrightness","flowSpeed"}.Select(key=>new {key}).ToArray();
        var current=new {name="kettu-pulse",version="1.4.0",settings=declared};
        var legacy=new {name="kettu-pulse",version="1.1.3",settings=new[]{new {key="style"}}};
        var edits=new {capsuleMode="flow",capsuleMotion=false,bandBrightness="70",flowSpeed="150",
            endpoint=PulseBridge.Origin,preview=true,bottom=true};
        try{
            appearanceMenu.DropDownItems[2].PerformClick();
            string preference=File.ReadAllText(appearancePath);
            publish(current,new {});
            Checks.Check(options.NativeAppearance && !appearanceMenu.Available && ui.appearance.Mode==PulseMode.Classic &&
                ui.appearance.Motion && ui.appearance.Speed==100 && ui.appearance.Brightness==100,"manifest defaults override old tray preference");
            publish(current,edits);
            Checks.Check(ui.appearance.Mode==PulseMode.Flow && !ui.Animate && ui.appearance.Brightness==70 &&
                ui.appearance.Speed==150 && options.BareLocalEndpoint && options.Preview && bottom,
                "same-source refresh applies all appearance fields and preserves connection settings");
            appearanceMenu.DropDownItems[0].PerformClick();
            Checks.Check(ui.appearance.Mode==PulseMode.Flow && File.ReadAllText(appearancePath)==preference,
                "stale tray callback cannot overwrite market or old preference");
            publish(legacy,edits);
            Checks.Check(!options.NativeAppearance && appearanceMenu.Available && ui.appearance.Mode==PulseMode.Minimal &&
                options.BareLocalEndpoint,"1.1.3 rollback ignores stale fields and restores tray preference");
            appearanceMenu.DropDownItems[0].PerformClick();
        }finally{File.Delete(appearancePath);}
    }
    void CheckAppearance(){
        var choices=appearanceMenu.DropDownItems;
        try{
            Checks.Check(ui.appearance.Mode==PulseMode.Classic && !File.Exists(appearancePath),"no migration or writes on first launch");
            choices[1].PerformClick();
            Checks.Check(Appearance.Load(appearancePath).Mode==PulseMode.Flow,"tray persists flow");
            choices[2].PerformClick();
            choices[4].PerformClick();
            ((System.Windows.Forms.ToolStripMenuItem)choices[5]).DropDownItems[1].PerformClick();
            ((System.Windows.Forms.ToolStripMenuItem)choices[6]).DropDownItems[3].PerformClick();
            var saved=Appearance.Load(appearancePath);
            Checks.Check(saved.Mode==PulseMode.Minimal && saved.Brightness==70 && saved.Speed==150 && !saved.Motion,
                "tray persists minimal, brightness, speed and motion");
            File.WriteAllText(appearancePath,"Flow|True|999|0");
            Checks.Check(Appearance.Load(appearancePath).Mode==PulseMode.Classic,"invalid preference falls back to classic");
            choices[0].PerformClick();choices[4].PerformClick();
            ((System.Windows.Forms.ToolStripMenuItem)choices[5]).DropDownItems[2].PerformClick();
            ((System.Windows.Forms.ToolStripMenuItem)choices[6]).DropDownItems[2].PerformClick();
        }finally{File.Delete(appearancePath);}

        var entry=Demo(0);
        entry.Number=1;entry.phase="write";entry.model="gpt-6.3-astra";entry.plan=null;
        var cap=new Capsule{job=entry,active=1,now=1004000,expanded=true};
        File.WriteAllText(titleIndex,new JavaScriptSerializer().Serialize(new {version=1,sessions=new[]{
            new {id=entry.sessionId,title="研发管家"}}}));
        cap.titles.Update(titleIndex,0,entry,new Job[0]);
        Checks.Check(cap.Heading(entry)=="#1  研发管家" && cap.Signal==PulseSignal.Reply && !cap.PlanFraction.HasValue,
            "single title and reply phase without invented progress");
        Checks.Check(!cap.ShowSingleTools,"tools hidden at rest");
        cap.keyboardFocus=true;
        Checks.Check(cap.ShowSingleTools,"keyboard focus reveals tools");
        cap.keyboardFocus=false;
        cap.hoverPoint=new Point(20,25);
        Checks.Check(cap.ShowSingleTools && cap.PinButtonRect.IsEmpty && !cap.HitPinButton(new Point(340,50)) &&
            cap.HitOpenKettu(new Point(cap.OpenKettuRect.Left+12,cap.OpenKettuRect.Top+12)),
            "hover reveals single Kettu target with header pin removed");
        cap.hoverPoint=null;
        cap.appearance.Mode=PulseMode.Flow;
        entry.phase="think";
        Checks.Check(cap.Signal==PulseSignal.Thinking,"think phase");
        entry.phase="edit";
        Checks.Check(cap.Signal==PulseSignal.Working,"execution phase");
        entry.waitingForUser=true;
        Checks.Check(cap.Signal==PulseSignal.Waiting,"waiting overrides activity");
        entry.waitingForUser=false;
        Checks.Check(Capsule.Outcome("end_turn")==PulseSignal.Success && Capsule.Outcome("error")==PulseSignal.Error &&
            Capsule.Outcome(null)==PulseSignal.Neutral && Capsule.Outcome("cancelled")==PulseSignal.Neutral &&
            cap.SignalFor(entry.EndNotice(1,5))==PulseSignal.Neutral,"only explicit outcomes signal success or failure");
        entry.plan=new Plan{total=8,done=0};
        Checks.Check(cap.PlanFraction==0,"explicit zero has no colored progress");
        entry.plan.done=8;Checks.Check(cap.PlanFraction==1,"full plan spans full band");
        entry.plan.done=9;Checks.Check(!cap.PlanFraction.HasValue,"reject excess plan count");
        entry.plan.done=3;Checks.Check(cap.PlanFraction==.375,"exact plan ratio");
        cap.active=2;Checks.Check(!cap.PlanFraction.HasValue,"no aggregate guessed from a single job");
        cap.active=1;cap.options.ShowPlan=false;
        Checks.Check(!cap.PlanFraction.HasValue,"plan visibility preference respected");
        cap.options.ShowPlan=true;
        cap.appearance.Motion=false;
        var still=Checks.Draw(cap,1.25);
        cap.tick=1;
        Checks.Check(still.SequenceEqual(Checks.Draw(cap,1.25)),"motion off remains static");
        cap.appearance.Motion=true;
        cap.tick=0;
        var start=Checks.Draw(cap,1.25);
        cap.tick=.7;
        var next=Checks.Draw(cap,1.25);
        if(cap.Animate)Checks.Check(!next.SequenceEqual(start),"flow changes over time");
        bool clipped=true;
        int wPx=(int)Math.Ceiling(cap.CardWidth*1.25);
        int bandStartY=(int)((cap.CardHeight-18)*1.25);
        int bandClipX=(int)Math.Ceiling((Math.Ceiling(cap.CardWidth*.10)+(cap.CardWidth-2*Math.Ceiling(cap.CardWidth*.10))*3.0/8.0)*1.25)+2;
        for(int i=0;i<next.Length;i++){
            int x=i/4%wPx,y=i/4/wPx;
            if(y>=bandStartY && x>bandClipX && next[i]!=start[i])clipped=false;
        }
        Checks.Check(clipped,"animated light stays within 3/8 at 125 percent");
        cap.appearance.Brightness=40;
        Checks.Check(!Checks.Draw(cap,1.25).SequenceEqual(next),"brightness changes band pixels");
        cap.appearance.Brightness=100;
        cap.appearance.Speed=200;
        if(cap.Animate)Checks.Check(!Checks.Draw(cap,1.25).SequenceEqual(next),"speed changes highlight position");
        cap.appearance.Speed=100;
        entry.phase="write";entry.plan=null;
        DrawAppearanceSheet(cap);
        foreach(PulseMode style in Enum.GetValues(typeof(PulseMode))){
            var busy=new Capsule{job=Demo(0),active=2,expanded=false};
            busy.job.plan=null;busy.appearance.Mode=style;busy.appearance.Motion=false;
            var expected=Checks.Draw(busy,1.25);
            foreach(string kind in new[]{"done","ended"}){
                busy.activeToast=new ToastNotice{SessionId="elsewhere",Kind=kind};
                Checks.Check(busy.Signal==PulseSignal.Working && expected.SequenceEqual(Checks.Draw(busy,1.25)),
                    style+" running summary survives unrelated "+kind);
                busy.activeToast=null;
                busy.inlineWhisperKind=kind;busy.inlineWhisperText="other";
                Checks.Check(busy.Signal==PulseSignal.Working,style+" live signal survives inline "+kind);
                busy.inlineWhisperKind=busy.inlineWhisperText=null;
            }
        }
        CheckMinimalBand();
        cap.activeToast=new ToastNotice{Kind="error",Title="模拟错误"};
        Checks.Check(cap.MinimalBar && cap.Signal==PulseSignal.Error,"minimal error is a red band");
        cap.revealToast=true;
        Checks.Check(cap.IsGrown && !cap.MinimalBar,"minimal notification details on dwell");
        cap.activeToast=null;
        cap.approvalCount=1;
        Checks.Check(!cap.MinimalBar && cap.Signal==PulseSignal.Waiting,"pending approval badge remains visible in minimal mode");
        cap.approvalOpen=true;
        var drawer=Checks.Draw(cap,1.25);
        cap.appearance.Mode=PulseMode.Classic;
        Checks.Check(drawer.SequenceEqual(Checks.Draw(cap,1.25)),"approval shell independent of appearance");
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
    void CheckWaitAction(){
        var waiting=Demo(1);waiting.Number=2;waiting.plan=null;waiting.model="gpt-6.3-astra";
        var running=Demo(0);running.Number=1;running.sessionId="working";running.phase="write";
        var cap=new Capsule{job=waiting,expanded=true,waiting=1,now=1095000};
        File.WriteAllText(titleIndex,new JavaScriptSerializer().Serialize(new {version=1,sessions=new[]{
            new {id=waiting.sessionId,title="运维管家"},new {id=running.sessionId,title="研发管家"}}}));
        cap.titles.Update(titleIndex,0,waiting,new[]{running});
        Func<Point> center=()=>new Point(cap.WaitActionRect(0).Left+cap.WaitActionRect(0).Width/2,cap.WaitActionRect(0).Top+cap.WaitActionRect(0).Height/2);
        var pt=center();
        var key=cap.WaitActionAt(pt);
        Checks.Check(key!=null && cap.IsSingleExpanded && cap.Heading(waiting)=="#2  运维管家" &&
            waiting.State=="等待授权" && cap.WaitActionAt(new Point(58,23))==null &&
            !cap.HitOpenKettu(pt) && !cap.HitPinButton(pt),"single authorization action separate from identity and tools");
        RenderAppearance(cap,"wait-single-125");
        cap.others=new[]{running};cap.active=1;
        pt=center();cap.hoverPoint=pt;
        Checks.Check(cap.WaitActionAt(pt)==key && cap.WaitActionRect(1).IsEmpty &&
            !cap.ShowApprovalTrigger && cap.RowRect(0).Contains(cap.WaitActionRect(0)),"multi authorization link independent of command cards");
        RenderAppearance(cap,"wait-multi-125");
        var replacement=Demo(1);replacement.sessionId="different";
        cap.others=new[]{waiting,running};cap.job=replacement;
        var moved=cap.WaitActionRect(1);
        Checks.Check(cap.WaitActionAt(new Point(moved.Left+10,moved.Top+10))!=key,
            "same session moved to another row cancels pending navigation");
        cap.others=new[]{running};
        cap.job=replacement;
        Checks.Check(cap.WaitActionAt(pt)!=key,"replacement in same row cancels pending navigation");
        cap.job=waiting;waiting.waitingKind="question";
        Checks.Check(cap.WaitActionAt(pt)==null,"changed reason invalidates navigation");
        waiting.waitingKind="permission";cap.approvalCount=1;
        Checks.Check(cap.ShowApprovalTrigger && cap.WaitActionAt(pt)==key && !cap.HitApprovalButton(pt),
            "verified card entry stays independent from waiting session link");
        cap.hoverPoint=null;
        RenderAppearance(cap,"wait-with-card-125");
        cap.others=Enumerable.Range(1,5).Select(i=>{var j=Demo(0);j.sessionId="other"+i;j.Number=i+2;return j;}).ToArray();
        cap.active=5;cap.approvalCount=0;
        Checks.Check(cap.CompactRows && cap.WaitActionAt(center())==key && cap.RowRect(0).Contains(cap.WaitActionRect(0)),
            "dense rows retain wait link inside row");
        RenderAppearance(cap,"wait-dense-125");
        cap.approvalOpen=true;
        Checks.Check(cap.WaitActionAt(pt)==null,"approval drawer suppresses row navigation");
    }
    void CheckMultiAppearance(){
        var first=Demo(0);first.Number=1;first.model="gpt-6.3-astra";
        first.plan=new Plan{done=2,total=3};
        var other=Demo(0);other.Number=2;other.phase="write";other.sessionId="another";
        other.plan=new Plan{done=1,total=5};other.startedAt=1050000;
        var cap=new Capsule{job=first,others=new[]{other},expanded=true,active=2,unread=7,now=1095000};
        Checks.Check(cap.PinButtonRect.IsEmpty && !cap.HitPinButton(new Point(cap.OpenKettuRect.Left-14,19)) &&
            cap.HitOpenKettu(new Point(cap.OpenKettuRect.Left+12,19)),
            "multi header removes pin button and preserves Kettu open target");
        cap.approvalCount=1;
        Checks.Check(cap.ApprovalButtonRect.Right<cap.OpenKettuRect.Left &&
            !cap.HitApprovalButton(new Point(cap.OpenKettuRect.Left+12,19)),
            "approval trigger separated from Kettu open target");
        cap.approvalCount=0;
        File.WriteAllText(titleIndex,new JavaScriptSerializer().Serialize(new {version=1,sessions=new[]{
            new {id=first.sessionId,title="研发管家"},new {id=other.sessionId,title="整理项目周报"}}}));
        cap.titles.Update(titleIndex,0,first,cap.others);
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
            int yMin=(int)Math.Floor(r0.Top*1.25),yMax=(int)Math.Ceiling((r0.Top+30)*1.25);
            int xMin=(int)Math.Floor((cap.CardWidth-Capsule.Rail-24-56)*1.25);
            int xMax=(int)Math.Ceiling((cap.CardWidth-Capsule.Rail-22)*1.25);
            bool ring=false,digit=false,localized=true;
            for(int i=0;i<before.Length;i++){
                if(before[i]==after[i])continue;
                int x=i/4%width,y=i/4/width;
                if(y>=yMin && y<=yMax && x>=xMin && x<xMin+44)ring=true;
                else if(y>=yMin && y<=yMax && x>=xMin+44 && x<=xMax)digit=true;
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
        pill.appearance.Mode=PulseMode.Flow;
        pill.appearance.Motion=false;
        pill.job.phase="think";
        RenderAppearance(pill,"compact-multi-125");
        var thinking=Checks.Draw(pill,1.25);
        pill.tick=.43;
        Checks.Check(thinking.SequenceEqual(Checks.Draw(pill,1.25)),"compact matrix static without motion");
        pill.job.phase="write";
        var reply=Checks.Draw(pill,1.25);
        Checks.Check(Enumerable.Range(0,reply.Length).Any(k=>k/4%285>=248 && k/4/285<31 && reply[k]!=thinking[k]),
            "static reply and thinking signals differ on right");
        pill.job=Demo(1);pill.active=1;pill.waiting=1;
        RenderAppearance(pill,"compact-wait-125");
        if(pill.options.ShowSessions){
            var mixed=Checks.Draw(pill,1.25);
            pill.active=0;
            var alone=Checks.Draw(pill,1.25);
            Checks.Check(Enumerable.Range(0,alone.Length).Any(k=>k/4%285<45 && alone[k]!=mixed[k]),
                "one running plus one waiting shows two layers");
        }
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
            var bj=new Job{agentId=bc.Item1,hostId="local",sessionId="b-"+bc.Item1,status="running",phase="edit"};
            Checks.Check(bj.AgentKey==bc.Item2 && bj.Agent==bc.Item3,"brand mapping "+bc.Item1+" -> "+bc.Item2+"/"+bc.Item3);
            var bcap=new Capsule{job=bj,active=1,expanded=false,now=1095000};
            var bpx=Checks.Draw(bcap,1.25);
            Checks.Check(bpx.Length>0,"brand renders "+bc.Item1);
        }
        var unknownJob=new Job{agentId="my-custom-agent",hostId="local",sessionId="unk",status="running",phase="edit"};
        Checks.Check(unknownJob.AgentKey=="unknown" && unknownJob.AgentInitial=="M","unknown agent uses initial letter, never Kettu");
        // Verify unified warm-orange 8-phase TurnDots animate and stay static with motion off
        var phases8=new[]{"chase","think","read","search","edit","fetch","compact","write"};
        var phaseStatic=new System.Collections.Generic.List<byte[]>();
        foreach(var ph in phases8){
            var pCap=new Capsule{job=Demo(0),active=1,expanded=false,notch=true};
            pCap.job.phase=ph;pCap.job.plan=null;
            pCap.appearance.Mode=PulseMode.Flow;pCap.appearance.Motion=false;
            pCap.tick=0;var ps0=Checks.Draw(pCap,1.25);
            pCap.tick=0.33;var ps1=Checks.Draw(pCap,1.25);
            Checks.Check(ps0.SequenceEqual(ps1),"TurnDots static with motion off: "+ph);
            phaseStatic.Add(ps0);
            pCap.appearance.Motion=true;
            if(pCap.Animate){
                pCap.tick=0;var pa0=Checks.Draw(pCap,1.25);
                pCap.tick=0.22;var pa1=Checks.Draw(pCap,1.25);
                Checks.Check(!pa0.SequenceEqual(pa1),"TurnDots animates: "+ph);
            }
        }
        Checks.Check(!phaseStatic[0].SequenceEqual(phaseStatic[1]) && !phaseStatic[4].SequenceEqual(phaseStatic[7]),
            "TurnDots static snapshots differ by phase");
        // Verify compact single-session with plan renders green PlanRing
        var compactPlanCap=new Capsule{job=Demo(0),active=1,expanded=false,notch=true};
        compactPlanCap.appearance.Mode=PulseMode.Flow;compactPlanCap.appearance.Motion=false;
        compactPlanCap.job.plan=new Plan{done=2,total=3};
        var withPlan=Checks.Draw(compactPlanCap,1.25);
        RenderAppearance(compactPlanCap,"compact-plan-125");
        compactPlanCap.job.plan=null;
        var noPlan=Checks.Draw(compactPlanCap,1.25);
        Checks.Check(!withPlan.SequenceEqual(noPlan),"compact solo session draws green PlanRing + count");
        // Verify single waiting authorization removes duplicate bottom OpenKettuRect
        var singleWaitCap=new Capsule{job=Demo(1),waiting=1,expanded=true,now=1095000};
        Checks.Check(singleWaitCap.IsSingleExpanded && singleWaitCap.OpenKettuRect.IsEmpty && !singleWaitCap.WaitActionRect(0).IsEmpty,
            "single waiting auth removes duplicate bottom arrow when 去处理 ↗ is shown");
        RenderAppearance(singleWaitCap,"wait-single-dedup-125");
        // Verify geometric morph frame rendering (compact -> expanded shell stays anchored & clips cleanly)
        var morphCap=new Capsule{job=Demo(0),active=1,expanded=true,notch=true,now=1095000};
        morphCap.morphing=true;morphCap.morphExpanding=true;morphCap.morphBottom=false;morphCap.morphAlign="center";
        morphCap.morphTargetW=408;morphCap.morphTargetH=78;morphCap.morphGhostW=228;morphCap.morphGhostH=32;
        morphCap.Width=408;morphCap.Height=78;
        morphCap.morphCurW=260;morphCap.morphCurH=42;morphCap.morphCurR=15;morphCap.morphTargetAlpha=0.35;morphCap.morphSlideY=4;
        var mMid=Checks.Draw(morphCap,1.25);
        morphCap.morphCurW=390;morphCap.morphCurH=74;morphCap.morphCurR=19;morphCap.morphTargetAlpha=0.92;morphCap.morphSlideY=0.5;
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
        var endedRow=Demo(0).EndNotice(10,5);endedRow.sessionId="ended-calm";endedRow.Number=6;
        var denseJobs=Enumerable.Range(0,4).Select(i=>{var j=Demo(0);j.sessionId="d"+i;j.Number=i+2;return j;}).Concat(new[]{endedRow}).ToArray();
        var denseCap=new Capsule{job=Demo(0),others=denseJobs,expanded=true,active=5,unread=28,now=1095000};
        denseCap.appearance.Motion=false;
        Checks.Check(denseCap.CompactRows && denseCap.CardWidth==408,"dense list locks to fixed 408px width");
        var calmCold=Checks.Draw(denseCap,1.25);
        var endedRect=denseCap.RowRect(5);
        denseCap.UpdateHoverRow(new Point(80,endedRect.Top+12));
        Checks.Check(!calmCold.SequenceEqual(Checks.Draw(denseCap,1.25)),"calm dense row changes on hover (打开 ↗)");
        denseCap.UpdateHoverRow(null);
        // Verify tray pin menu item toggles explicitPinned
        Checks.Check(pinItem!=null && pinItem.Text=="固定展开","tray menu includes 固定展开");
        // Verify non-approval Enter collapses selected session row
        state=new MonitorState();
        var enterJob=Demo(0);enterJob.sessionId="ent1";
        state.Next(Checks.Frame(true,enterJob),100,options);
        TogglePin();Present(100,false);
        ui.selectedIndex=0;
        Checks.Check(HandleKey(System.Windows.Input.Key.Enter) && !explicitPinned,"Enter on non-approval selected row triggers collapse/open");
        requireLeaveBeforeHover=false;
        state=new MonitorState();
    }
    static void CheckMinimalBand(){
        var entry=Demo(0);
        entry.waitingForUser=true;
        var cap=new Capsule{job=entry,active=2,waiting=1,others=new[]{Demo(0)}};
        cap.appearance.Mode=PulseMode.Minimal;
        cap.others[0].plan=new Plan{done=1,total=2};
        cap.appearance.Motion=false;
        var sheet=new DrawingVisual();
        using(var dc=sheet.RenderOpen()){
            dc.DrawRectangle(Brushes.White,null,new Rect(0,0,320,288));
            dc.DrawRectangle(Capsule.Ink("151E30"),null,new Rect(320,0,320,288));
            int row=0;
            foreach(int n in new[]{0,2,3,-1,-2}){
                entry.waitingForUser=n!=-2;
                entry.plan=n<0?null:new Plan{done=n,total=3};
                Checks.Check(n<0?!cap.PlanFraction.HasValue:cap.PlanFraction==n/3.0,"minimal uses only current plan "+n);
                Checks.Check((cap.Signal==PulseSignal.Waiting)==(n!=-2),"waiting and working colors "+n);
                var shot=RenderAppearance(cap,"edge-"+row);
                string label=n==-2?"执行中 · 无计划":n==-1?"等待 · 无计划":"等待 · "+n+" / 3";
                for(int col=0;col<2;col++){
                    double x=col*320+46,y=row*56+12;
                    var text=new FormattedText(label,System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),
                        FlowDirection.LeftToRight,UiFonts.Medium,13,col==0?Brushes.Black:Brushes.White,1.25);
                    dc.DrawText(text,new Point(x,y));
                    dc.DrawImage(shot,new Rect(x,y+24,228,32));
                }
                var pixels=Checks.Draw(cap,1.25);
                if(n>=0){
                    int blueLeft=pixels[(285*3+30)*4],blueRight=pixels[(285*3+230)*4];
                    Checks.Check((n==0?blueLeft>220:blueLeft<60) && (n==3?blueRight<60:blueRight>220),
                        "orange fill and pale remainder "+n);
                }
                if(n==2){
                    cap.tick=1;
                    Checks.Check(pixels.SequenceEqual(Checks.Draw(cap,1.25)),"minimal reduced motion");
                    cap.bandBottom=true;
                    var mirror=Checks.Draw(cap,1.25);
                    Checks.Check(pixels[403]>0 && mirror[403]==0 && mirror[(285*39+100)*4+3]>0 &&
                        pixels.Skip(285*8*4).All(b=>b==0),"top and bottom edge transparency");
                    cap.bandBottom=false;
                    cap.appearance.Motion=true;
                    cap.tick=1.6;
                    var animated=Checks.Draw(cap,1.25);
                    Checks.Check(Enumerable.Range(0,animated.Length).All(i=>i/4%285<191 || animated[i]==pixels[i]),
                        "minimal highlight stays inside two thirds");
                    cap.appearance.Motion=false;
                }
                row++;
            }
        }
        var image=new RenderTargetBitmap(800,360,120,120,PixelFormats.Pbgra32);
        image.Render(sheet);
        SaveAppearanceImage(image,"edge-125");
    }
    static void DrawAppearanceSheet(Capsule cap){
        var sheet=new DrawingVisual();
        using(var dc=sheet.RenderOpen()){
            dc.DrawRectangle(Capsule.Ink("20283B"),null,new Rect(0,0,780,520));
            Action<string,string,double,double> place=(name,label,x,y)=>{
                var shot=RenderAppearance(cap,name);
                var text=new FormattedText(label,System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
                    UiFonts.Medium,13,Capsule.Ink("CCD7ED"),1.25);
                dc.DrawText(text,new Point(x,y));
                dc.DrawImage(shot,new Rect(x,y+30,shot.Width,shot.Height));
            };
            cap.appearance.Mode=PulseMode.Classic;
            place("single-classic","经典黑",28,24);
            cap.hoverPoint=new Point(30,26);
            place("single-hover","悬停操作",402,24);
            cap.hoverPoint=null;
            cap.appearance.Mode=PulseMode.Flow;
            place("single-flow","流光 · 回复中",28,154);
            cap.job.phase="think";
            place("single-think","流光 · 思考中",402,154);
            cap.job.phase="edit";cap.job.plan=new Plan{total=8,done=3};
            place("single-plan","流光 · 计划 3 / 8",28,284);
            cap.job.plan=null;cap.job.waitingForUser=true;cap.job.waitingKind="permission";
            place("single-wait","流光 · 等待授权",402,284);
            cap.job.waitingForUser=false;cap.job.phase="write";cap.expanded=false;
            place("compact-flow","流光 · 收起",28,414);
            cap.appearance.Mode=PulseMode.Minimal;
            place("compact-minimal","极简 · 收起",402,414);
        }
        var image=new RenderTargetBitmap(975,650,120,120,PixelFormats.Pbgra32);
        image.Render(sheet);
        SaveAppearanceImage(image,"appearance-125");
    }
    void CheckInlineApproval(){
        CheckAppearance();
        CheckMultiAppearance();
        CheckWaitAction();
        CheckAutoAuth();
        string secret=PulseBridge.RandomHex(32);
        var link=new PulseBridge(secret,0);
        link.Configure(true,true,true,false);
        pairedId=options.Id;
        bridge=ui.bridge=link;
        titlesItem.Checked=true;
        state.Next(Checks.Frame(true,Demo(1)),60,options);
        // Handshake window must stay 4s, not extended to 5 minutes.
        bool staleRejected=false;
        try{BridgeSync(link,secret,new object[0],5000);}catch(InvalidDataException){staleRejected=true;}
        Checks.Check(staleRejected,"handshake window stays strict (4s)");
        // Zero-item state: main header hides "查看审批 0" when 0 pending; right-click backup shows compact "暂无待审批" with zero jargon & zero overflow.
        BridgeSync(link,secret,new object[0],0);
        state=new MonitorState();
        var singleRun=Demo(0);singleRun.sessionId="single-1";singleRun.agentId="codex";singleRun.model="gpt-6.3-astra";
        singleRun.startedAt=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-40000;
        singleRun.plan=null;
        var singleFrame=Checks.Frame(true,singleRun);singleFrame.summary.unread=3;singleFrame.hosts[0].unread=3;
        state.Next(singleFrame,60,options);
        hover=true;
        Checks.Check(Present(60,false) && ui.expanded && ui.approvalCount==0 && ui.bridgeLive &&
            !ui.ShowGroups && !ui.ShowApprovalTrigger && ui.CardWidth==408 && ui.CardHeight==78,
            "single running session hides footer, redundant group header, and zero-approval orange badge");
        VerifyWholeWindowDpi("single-running");
        var bmpSingleRun=CaptureWholeWindow(1.25);
        var firstKey=ui.RowIdentity(0);
        Checks.Check(SelectSessionRow(firstKey,new Point(60,22)) && Present(60,false) && ui.expanded &&
            ui.selectedIndex==0 && !explicitPinned && !mousePassThrough,"single click selects without pinning or dismissal");
        Checks.Check(!SelectSessionRow(firstKey,new Point(ui.OpenKettuRect.Left+10,ui.OpenKettuRect.Top+10)),"drag into open control is not a row click");
        ui.selectedIndex=-1;
        OpenApproval(false);
        Checks.Check(Present(60,false) && ui.approvalOpen && !approvalExpired && ui.CardHeight<=140,
            "right-click zero-item approval opens compact drawer");
        string emptyText=CollectText(approvalHost);
        Checks.Check(emptyText.Contains("暂无待审批") && !emptyText.Contains("execute") && !emptyText.Contains("无会话") && !emptyText.Contains("旧配对"),
            "zero-item approval shows brief clean text without dev jargon");
        VerifyWholeWindowDpi("zero-approval");
        var bmpEmptyApproval=CaptureWholeWindow(1.25);
        Checks.Check(!IsVisible && hwnd==IntPtr.Zero,"approval preview stays offscreen");
        CloseApproval(true);
        // Velocity-aware hover (fast swipe ignored, 180ms low-speed direct expand, 400ms leave grace, re-enter cancels)
        hover=false;openerMode=OpenerMode.None;ui.expanded=false;
        var winRect=new Drawing.Rectangle(500,10,256,34);
        StepHover(70.00,new Drawing.Point(510,20),70000,winRect);
        StepHover(70.05,new Drawing.Point(650,20),70050,winRect); // 140px / 50ms = 2.8 px/ms (fast swipe!)
        StepHover(70.14,new Drawing.Point(652,20),70140,winRect); // only 90ms since fast swipe
        Checks.Check(!hover,"fast swipe does not trigger expansion");
        StepHover(70.24,new Drawing.Point(652,20),70240,winRect); // >=180ms low-speed dwell -> direct expand!
        Checks.Check(hover && openerMode==OpenerMode.Hover,"low-speed 180ms dwell directly expands");
        ui.expanded=true;
        StepHover(70.25,new Drawing.Point(100,400),70250,winRect); // leave -> 400ms grace
        Checks.Check(hover && outsideSince==70.25,"leave starts 400ms grace");
        StepHover(70.45,new Drawing.Point(540,20),70450,winRect); // move back inside cancels grace!
        Checks.Check(outsideSince<0 && hover,"re-entering cancels leave collapse");
        var away=new Drawing.Point(100,400);
        StepHover(70.50,away,70500,winRect);
        StepHover(70.89,away,70890,winRect);
        Checks.Check(hover && !explicitPinned,"ordinary hover stays open during grace without pinning");
        StepHover(70.91,away,70910,winRect);
        Checks.Check(Present(70.91,false) && !ui.expanded && mousePassThrough,"400ms outside restores pass-through");
        ui.appearance.Mode=PulseMode.Minimal;
        Checks.Check(Present(70.91,false) && ui.MinimalBar && mousePassThrough,"minimal stays transparent with original hover area");
        ui.appearance.Mode=PulseMode.Classic;
        TogglePin();
        Present(70.92,false);
        StepHover(70.93,away,70930,winRect,true,true);
        Checks.Check(!explicitPinned && mousePassThrough,"outside click dismisses pin");
        // A pin belongs to the panel, including while finished rows age out.
        state=new MonitorState();
        var pinJobs=Enumerable.Range(1,5).Select(i=>{
            var j=Demo(0);j.sessionId="pin-"+i;return j;
        }).ToArray();
        TogglePin();
        double pinTime=71;
        foreach(int count in new[]{1,2,5,2,1}){
            var frame=Checks.Frame(true,pinJobs.Take(count).ToArray());
            frame.summary.unread=frame.hosts[0].unread=7;
            state.Next(frame,pinTime,options);
            Checks.Check(Present(pinTime,false) && ui.expanded && ui.explicitPinned && ui.active==count,
                "pinned snapshot refresh at "+count+" running");
            StepHover(pinTime,away,pinTime*1000,winRect);
            pinTime+=options.CollapseSeconds+1;
            StepHover(pinTime,away,pinTime*1000,winRect);
            Checks.Check(Present(pinTime,false) && ui.TotalRows==count && ui.IsSingleExpanded==(count==1) &&
                ui.expanded && explicitPinned && ui.explicitPinned && !mousePassThrough,
                "pin survives pointer leave and finished row expiry at "+count+" running");
        }
        TogglePin();
        Checks.Check(Present(pinTime,false) && !explicitPinned && !ui.expanded && mousePassThrough,
            "second pin click restores compact pass-through");
        // Click-pin + keyboard Up/Down/Esc (clean 4-session two-line showcase)
        state=new MonitorState();
        TogglePin();
        var agents4=new[]{"claude","codex","gemini","claude"};
        var models4=new[]{"claude-sonnet-4","gpt-5.4","gemini-2.5-pro","claude-opus-4"};
        long nowMs=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var fourJobs=Enumerable.Range(0,4).Select(i=>{var j=Demo(i==0?1:0);j.sessionId="k"+i;j.agentId=agents4[i];j.model=models4[i];j.startedAt=nowMs-(i+1)*95000;j.plan=new Plan{done=i+1,total=5};return j;}).ToArray();
        state.Next(Checks.Frame(true,fourJobs),71,options);
        Present(71,false);
        Checks.Check(HandleKey(System.Windows.Input.Key.Down) && ui.selectedIndex==0 &&
            HandleKey(System.Windows.Input.Key.Down) && ui.selectedIndex==1 &&
            HandleKey(System.Windows.Input.Key.Up) && ui.selectedIndex==0 &&
            ui.VisibleRowCount==4 && ui.OverflowCount==0 && ui.ShowGroups,"keyboard Up/Down selects 4-row two-line session list");
        var secondKey=ui.RowIdentity(1);
        var secondRow=ui.RowRect(1);
        var secondPoint=new Point(50,secondRow.Y+12);
        Checks.Check(SelectSessionRow(secondKey,secondPoint) && explicitPinned && ui.selectedIndex==1,
            "multi row click respects existing pin");
        var item=ui.others[0];ui.others[0]=ui.others[1];ui.others[1]=item;
        Checks.Check(!SelectSessionRow(secondKey,secondPoint) && ui.selectedIndex==2,
            "reorder cancels mismatched release and follows selected identity");
        string host=item.hostId;item.hostId="remote";
        ui.ReconcileSelection();
        item.hostId=host;
        Checks.Check(ui.selectedIndex==-1,"same session id on different host cannot inherit selection");
        item=ui.others[0];ui.others[0]=ui.others[1];ui.others[1]=item;
        ui.selectedIndex=0;
        VerifyWholeWindowDpi("open-4-rows");
        var bmpOpen4=CaptureWholeWindow(1.25);
        Checks.Check(HandleKey(System.Windows.Input.Key.Escape) && openerMode==OpenerMode.None,"Esc collapses click-pinned panel");
        var inside=new Drawing.Point(550,20);
        StepHover(71.1,inside,71100,winRect);
        StepHover(71.5,inside,71500,winRect);
        Checks.Check(Present(71.5,false) && !ui.expanded && requireLeaveBeforeHover,"Esc blocks same-frame and stationary re-open");
        StepHover(71.6,away,71600,winRect);
        Checks.Check(!requireLeaveBeforeHover,"leaving re-arms hover");
        ui.appearance.Mode=PulseMode.Minimal;
        var target=new Drawing.Point(620,20);
        StepHover(71.61,target,71610,winRect);
        StepHover(71.76,target,71760,winRect);
        Checks.Check(!hover,"minimal fast entry stays transparent until dwell");
        StepHover(71.80,target,71800,winRect);
        Checks.Check(Present(71.80,false) && ui.expanded && !mousePassThrough,"minimal dwell opens full details");
        var firstRow=ui.RowRect(0);
        Checks.Check(SelectSessionRow(ui.RowIdentity(0),new Point(30,firstRow.Y+10)) && Present(71.81,false) &&
            ui.selectedIndex==0 && !explicitPinned && ui.expanded,"unfixed multi selection keeps window open");
        RenderAppearance(ui,"row-selected");
        StepHover(71.82,away,71820,winRect);
        StepHover(72.23,away,72230,winRect);
        Checks.Check(!hover && ui.selectedIndex==-1 && mousePassThrough,"selected multi row closes after leave grace");
        ui.appearance.Mode=PulseMode.Classic;
        // Real-event notification queue (2s done, 4s limit, 6s error, priority preemption, hover pause, no disturb when open)
        state=new MonitorState();
        var runJob=Demo(0);runJob.sessionId="run-only";runJob.agentId="claude";runJob.model="claude-sonnet-4";runJob.startedAt=nowMs-45000;runJob.plan=new Plan{done=2,total=5};
        state.Next(Checks.Frame(true,runJob),72,options);
        hover=false;openerMode=OpenerMode.None;listUntil=0;ui.expanded=false;
        EnqueueToast("n1","s1","done","完成任务","已保存文件",72);
        Checks.Check(activeToast!=null && activeToast.DurationMs==2000,"done toast lasts 2s");
        EnqueueToast("n2","s2","error","Gemini #3 · 执行出错","网络请求超时，请检查本地配置",72.1);
        Checks.Check(activeToast.Kind=="error" && activeToast.DurationMs==6000 && toastQueue.Count==1,"error (6s) preempts done and queues it");
        EnqueueToast("n3","s1","limit","额度预警","剩余 12%",72.2);
        Checks.Check(toastQueue.Count==1 && toastQueue[0].Kind=="limit" && toastQueue[0].DurationMs==4000,"same-session replaces queued toast and limit lasts 4s");
        activeToast.Paused=true;double beforePause=activeToast.RemainingMs;TickToasts(72.5,500);
        Checks.Check(activeToast.RemainingMs==beforePause,"hover pauses toast countdown");
        Present(72.5,false);
        Checks.Check(!ui.expanded && ui.activeToast!=null && ui.CardWidth==380,"grown toast renders compact-plus notification without full list");
        VerifyWholeWindowDpi("grown-toast");
        var bmpGrown=CaptureWholeWindow(1.25);
        activeToast=null;toastQueue.Clear();
        // 6-row one-line & 8-row More previews (clean MonitorState for each)
        state=new MonitorState();
        var sixJobs=Enumerable.Range(0,6).Select(i=>{var j=Demo(i==0?1:0);j.sessionId="six"+i;j.agentId=agents4[i%4];j.model=models4[i%4];j.startedAt=nowMs-(i+1)*60000;j.plan=new Plan{done=(i%4)+1,total=5};return j;}).ToArray();
        state.Next(Checks.Frame(true,sixJobs),73,options);hover=true;Present(73,false);
        Checks.Check(ui.VisibleRowCount==6 && ui.OverflowCount==0,"6 sessions use compact single-line rows without overflow");
        VerifyWholeWindowDpi("open-6-rows");
        var bmpOpen6=CaptureWholeWindow(1.25);
        state=new MonitorState();
        var eightJobs=Enumerable.Range(0,8).Select(i=>{var j=Demo(i==0?1:0);j.sessionId="eight"+i;j.agentId=agents4[i%4];j.model=models4[i%4];j.startedAt=nowMs-(i+1)*60000;j.plan=new Plan{done=(i%4)+1,total=6};return j;}).ToArray();
        state.Next(Checks.Frame(true,eightJobs),74,options);hover=true;Present(74,false);
        Checks.Check(ui.VisibleRowCount==6 && ui.OverflowCount==2,"8 sessions show 6 compact rows plus 2 overflow");
        VerifyWholeWindowDpi("open-8-rows");
        var bmpOpen8=CaptureWholeWindow(1.25);
        // Quiet inline whisper when already open (no popup hijack!)
        EnqueueToast("n4","s9","done","静默完成","",74.5);
        Checks.Check(activeToast==null && ui.inlineWhisperText!=null && ui.inlineWhisperText.Contains("静默完成"),
            "open panel receives quiet inline whisper without popup disturbance");
        ui.inlineWhisperText=null;
        // 5-minute TTL accepted; >5-minute TTL rejected; auto-open single card!
        long now=PulseBridge.UtcNowMs;
        string longCmd="powershell.exe -NoProfile -Command \"Get-ChildItem -Recurse | Where-Object { $_.Length -gt 1024 } | Select-Object FullName, Length, LastWriteTime; Write-Output '"+new string('x',240)+"'\"";
        var cards=new object[]{
            new {id="req-alpha-001",title="本地脚本执行",tool="Shell",command=longCmd,paths=new[]{@"C:\work\a.ps1",@"C:\work\b.ps1"},expires=now+299000,token="tok1"},
            new {id="req-beta-002",title="构建检查",tool="Bash",command="npm run build --verbose",paths=new string[0],expires=now+180000,token="tok2"},
            new {id="req-too-long",title="超时限",tool="Shell",command="echo bad",paths=new string[0],expires=now+305000,token="tok3"}
        };
        BridgeSync(link,secret,cards,0);
        Checks.Check(link.PendingCount==2 && link.FindCard("tok1")!=null && link.FindCard("tok2")!=null && link.FindCard("tok3")==null,
            "5m TTL accepted and >5m TTL rejected");
        CheckAutoOpenApprovals();
        Checks.Check(Present(75,false) && ui.approvalOpen && openerMode==OpenerMode.Request && ui.approvalCount==2 && ui.CardWidth==424 &&
            ui.HitApprovalButton(new Point(ui.ApprovalButtonRect.X+20,ui.ApprovalButtonRect.Y+12)),
            "approval auto-expands single card with remaining count and active orange toggle");
        string drawerText=CollectText(approvalHost);
        Checks.Check(drawerText.Contains("请核对来源和命令") && !drawerText.Contains("无会话 ID") && !drawerText.Contains("execute") &&
            !drawerText.Contains("返回 Kettu") &&
            drawerText.Contains("1 / 2 条") && drawerText.Contains("req-alpha-001") &&
            !drawerText.Contains("req-beta-002") && drawerText.Contains("Shell") && drawerText.Contains(@"C:\work\a.ps1") &&
            drawerText.Contains(new string('x',240)),
            "single-card approval shows safety reminder, current request details only, remaining count, and no duplicate back link");
        VerifyWholeWindowDpi("single-card-approval");
        Checks.Check(!SelectSessionRow(firstKey,new Point(60,22)) && approvalOpen,"approval cannot select underlying row");
        StepHover(75.1,away,75100,winRect,true,true);
        HandleKey(System.Windows.Input.Key.Escape);
        Checks.Check(approvalOpen && !mousePassThrough && link.PendingCount==2,"outside click and Escape preserve pending requests");
        // Keyboard Enter/Space strictly blocked on approval!
        Checks.Check(HandleKey(System.Windows.Input.Key.Enter) && HandleKey(System.Windows.Input.Key.Space) && link.PendingCount==2,
            "keyboard Enter and Space cannot approve or deny");
        var bmpApproval=CaptureWholeWindow(1.25);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmpApproval));
        using(var fs=File.Create("approval-preview.png"))enc.Save(fs);
        // Anti-misclick arming guard rejects immediate click.
        Checks.Check(!CompleteApproval(link,"tok1","req-alpha-001","allow_once",approvalArmedAt+50) && approvalOpen,
            "anti-misclick guard blocks immediate press");
        // Mismatched id rejected.
        Checks.Check(!CompleteApproval(link,"tok1","wrong-id","allow_once",approvalArmedAt+500),
            "mismatched request id rejected");
        // A click must not reveal stale progress before an independent next request is actionable.
        ui.appearance.Mode=PulseMode.Minimal;
        state=new MonitorState();
        state.Next(Checks.Frame(true,Demo(0)),75.15,options);
        state.expandUntil=100;
        pointerInside=hover=true;
        var snapshotTexts=liveDetailTexts.ToArray();
        Checks.Check(CompleteApproval(link,"tok1","req-alpha-001","allow_once",approvalArmedAt+500) &&
            !approvalOpen && snapshotTexts.All(tb=>tb.Text=="") && Present(75.2,false) && ui.MinimalBar && mousePassThrough,
            "decision goes directly to minimal band without stale progress or a feedback window");
        Checks.Check(!link.Choose("tok1","allow_once") && !link.Choose("tok2","deny"),
            "one-shot decision blocks replay and concurrent overwrite");
        StepHover(75.3,inside,75300,winRect);
        StepHover(75.7,inside,75700,winRect);
        CheckAutoOpenApprovals();
        Checks.Check(Present(75.7,false) && ui.MinimalBar && !hover && !approvalOpen && requireLeaveBeforeHover,
            "stationary pointer and awaiting acknowledgement cannot reopen details");
        var pendingWait=Checks.Frame(true,Demo(1));
        pendingWait.updatedAt=approvalArmedAt+700;
        state.Next(pendingWait,75.71,options,approvalArmedAt+710);
        Checks.Check(Present(75.71,false) && ui.MinimalBar && mousePassThrough && !approvalOpen,
            "actual choice remains transparent during the first bridge round trip");
        // Host sync 1 + sync 2 acknowledge tok1, leaving tok2.
        BridgeSync(link,secret,cards,0);
        BridgeSync(link,secret,new object[]{
            new {id="req-beta-002",title="构建检查",tool="Bash",command="npm run build --verbose",paths=new string[0],expires=PulseBridge.UtcNowMs+180000,token="tok2"}
        },0,new {token="tok1",ok=true});
        Checks.Check(link.Status=="Kettu 已接收决定" && link.PendingCount==1,"host ack updates status and keeps remaining card");
        CheckAutoOpenApprovals();
        Present(76,false);
        Checks.Check(approvalOpen && CollectText(approvalHost).Contains("req-beta-002"),"next actionable approval opens despite the stationary pointer guard");
        var viewedTexts=liveDetailTexts.ToArray();
        // Sync empty cards (expired/removed) while panel is open -> clears details and shows expired notice.
        BridgeSync(link,secret,new object[0],0);
        Present(77,false);
        string expiredText=CollectText(approvalHost);
        Checks.Check(approvalOpen && approvalExpired && viewedTexts.All(tb=>tb.Text=="" && tb.Inlines.Count==0) &&
            !expiredText.Contains("req-beta-002") && !expiredText.Contains("无会话") && expiredText.Contains("已过期，返回 Kettu 处理") && expiredText.Contains("打开 Kettu"),
            "expiry clears details and shows expired notice with open Kettu action");
        VerifyWholeWindowDpi("expired-approval");
        var bmpExpired=CaptureWholeWindow(1.25);
        CloseApproval(false);
        var lastCard=new object[]{new {id="last-request",title="最后一条",tool="Shell",command="echo synthetic",
            paths=new string[0],expires=PulseBridge.UtcNowMs+180000,token="last-token"}};
        BridgeSync(link,secret,lastCard,0);
        state=new MonitorState();
        state.Next(Checks.Frame(true,Demo(1)),78,options);
        CheckAutoOpenApprovals();
        Checks.Check(Present(78,false) && ui.approvalOpen && ui.approvalCount==1,"new final card after expiry");
        pointerInside=true;hover=true;
        Checks.Check(CompleteApproval(link,"last-token","last-request","deny",approvalArmedAt+500) &&
            Present(78.01,false) && ui.MinimalBar && !ui.expanded && state.expandUntil==0 &&
            approvalHost.Visibility==Visibility.Collapsed && ui.approvalCount==0,"last decision suppresses stale waiting expansion on the same frame");
        BridgeSync(link,secret,lastCard,0);
        BridgeSync(link,secret,new object[0],0,new {token="last-token",ok=true});
        CheckAutoOpenApprovals();
        state.Next(Checks.Frame(true,Demo(1)),78.3,options);
        Checks.Check(Present(78.3,false) && ui.MinimalBar && mousePassThrough && !approvalOpen,
            "unchanged waiting snapshot after acknowledgement stays compact");
        StepHover(78.6,inside,78600,winRect);
        state.Next(Checks.Frame(true),78.7,options);
        EnqueueToast("last-end","sample","done","已结束","",78.7);
        Checks.Check(Present(78.7,false) && ui.MinimalBar && !ui.expanded && !approvalOpen &&
            requireLeaveBeforeHover,"approval ack plus end notice cannot reopen below a stationary cursor");
        StepHover(78.8,away,78800,winRect);
        StepHover(78.9,inside,78900,winRect);
        StepHover(79.2,inside,79200,winRect);
        Checks.Check(Present(79.2,false) && ui.IsGrown,"deliberate re-entry shows notification details");
        activeToast=null;toastQueue.Clear();
        StepHover(79.3,away,79300,winRect);
        ui.appearance.Mode=PulseMode.Classic;
        hover=false;explicitPinned=false;listUntil=0;
        ui.appearance.Mode=PulseMode.Minimal;
        state=new MonitorState();
        state.Next(Checks.Frame(true,Demo(0)),79.31,options);
        state.AfterDecision(PulseBridge.UtcNowMs);
        state.Next(Checks.Frame(true,Demo(1)),79.32,options);
        Checks.Check(Present(79.32,false) && ui.MinimalBar && mousePassThrough && ui.job.Waiting &&
            state.expandUntil==0,"first delayed permission snapshot preserves waiting without reopening");
        hover=true;
        Checks.Check(Present(79.33,false) && ui.expanded,"explicit hover after decision");
        hover=false;explicitPinned=true;
        Checks.Check(Present(79.34,false) && ui.expanded,"explicit pin after decision");
        explicitPinned=false;
        var unrelated=Demo(1);unrelated.sessionId="unrelated";
        state.Next(Checks.Frame(true,Demo(0)),79.35,options);
        state.AfterDecision(PulseBridge.UtcNowMs);
        state.Next(Checks.Frame(true,Demo(1),unrelated),79.36,options);
        Checks.Check(Present(79.36,false) && ui.expanded,"unrelated permission still expands");
        state=new MonitorState();
        const long decisionTime=1800000000000L;
        var receipt=new PulseBridge.DecisionReceipt();
        bool rang=false;
        Action<Job,int,int> deliver=(entry,created,received)=>{
            var frame=Checks.Frame(true,entry);
            frame.updatedAt=decisionTime+created;
            rang=state.Next(frame,79.37+received/1000.0,options,decisionTime+received);
        };
        deliver(Demo(0),-100,-50);
        state.AfterDecision(decisionTime,receipt);
        deliver(Demo(0),100,150);
        deliver(Demo(1),200,300);
        Checks.Check(Present(79.67,false) && ui.MinimalBar && mousePassThrough && state.expandUntil==0,
            "permission created after click but before host acknowledgement cannot intercept the mouse");
        deliver(Demo(0),450,500);
        receipt.Confirm(decisionTime+1000);
        deliver(Demo(1),800,1250);
        Checks.Check(Present(80.62,false) && ui.MinimalBar && mousePassThrough && state.expandUntil==0,
            "in-flight permission delivered after confirmation stays compact");
        deliver(Demo(0),1300,1400);
        deliver(Demo(1),900,1450);
        Checks.Check(Present(80.82,false) && ui.MinimalBar && mousePassThrough,
            "out-of-order pre-ack snapshot after resume stays compact");
        deliver(Demo(1),1500,1600);
        Checks.Check(Present(80.97,false) && ui.expanded && !mousePassThrough,
            "newer same-turn permission after confirmed resume inside four seconds is visible");
        state=new MonitorState();
        deliver(Demo(0),-100,-50);
        state.AfterDecision(decisionTime,new PulseBridge.DecisionReceipt());
        deliver(Demo(1),100,150);
        var nextTurn=Demo(1);nextTurn.startedAt=decisionTime+200;
        deliver(nextTurn,250,300);
        Checks.Check(Present(79.67,false) && ui.expanded,"a different turn cannot inherit stale permission suppression");
        bool savedSound=options.Sound;
        options.Sound=true; // Next returns the sound decision. No audio is played.
        foreach(int delay in new[]{4100,5000,30000}){
            state=new MonitorState();
            deliver(Demo(0),-100,-50);
            state.AfterDecision(decisionTime,receipt);
            deliver(Demo(1),200,delay);
            bool compact=Present(79.37+delay/1000.0,false) && ui.MinimalBar && mousePassThrough;
            Checks.Check(compact && !rang && state.expandUntil==0,
                "confirmed old wait first read at "+delay+"ms compact="+compact+" sound="+rang);
            deliver(Demo(1),delay+100,delay+150);
            Checks.Check(rang && Present(79.52+delay/1000.0,false) && ui.expanded,
                "new permission immediately after stale wait alerts at "+delay+"ms");
            deliver(Demo(1),delay+200,delay+250);
            Checks.Check(!rang,"continued new wait alerts only once at "+delay+"ms");
        }
        state=new MonitorState();
        deliver(Demo(0),-100,-50);
        state.AfterDecision(decisionTime,receipt);
        deliver(Demo(0),6000,6100);
        deliver(Demo(1),200,32000);
        Checks.Check(!rang && Present(111.37,false) && ui.MinimalBar && mousePassThrough,
            "late old permission after a newer running frame is quiet");
        deliver(Demo(1),6500,32100);
        Checks.Check(rang && Present(111.47,false) && ui.expanded,"post-resume wait after out-of-order delivery alerts");
        state=new MonitorState();
        deliver(Demo(0),-100,-50);
        state.AfterDecision(decisionTime,new PulseBridge.DecisionReceipt());
        deliver(Demo(1),200,4100);
        Checks.Check(!rang && state.expandUntil==0,"unconfirmed decision quiet during bridge timeout");
        deliver(Demo(1),5100,5200);
        Checks.Check(rang && Present(84.57,false) && ui.expanded,"unconfirmed wait alerts after five-second timeout");
        options.Sound=savedSound;
        state=new MonitorState();
        var primaryJob=Demo(0);primaryJob.plan=new Plan{done=1,total=4};
        var otherJob=Demo(0);otherJob.sessionId="second";otherJob.plan=new Plan{done=4,total=5};
        state.Next(Checks.Frame(true,primaryJob,otherJob),79.4,options);
        Present(79.4,false);
        Checks.Check(ui.PlanFraction==.25,"minimal uses selected plan across multiple jobs");
        state.Next(Checks.Frame(true,otherJob,primaryJob),79.5,options);
        Present(79.5,false);
        Checks.Check(ui.PlanFraction==.25,"snapshot order cannot switch visible progress");
        otherJob.status="waiting";otherJob.waitingKind="permission";
        state.Next(Checks.Frame(true,primaryJob,otherJob),79.6,options);state.expandUntil=0;
        Present(79.6,false);
        Checks.Check(ui.PlanFraction==.8 && ui.Signal==PulseSignal.Waiting,"waiting job owns minimal progress");
        otherJob.plan=null;
        state.Next(Checks.Frame(true,primaryJob,otherJob),79.7,options);
        Present(79.7,false);
        Checks.Check(!ui.PlanFraction.HasValue,"waiting job never borrows another plan");
        ui.appearance.Mode=PulseMode.Classic;
        // Compact preview
        state=new MonitorState();
        var compactJob=Demo(0);compactJob.sessionId="compact-1";compactJob.agentId="claude";compactJob.model="claude-sonnet-4";compactJob.plan=new Plan{done=3,total=5};
        state.Next(Checks.Frame(true,compactJob),80,options);
        CloseApproval(false);hover=false;openerMode=OpenerMode.None;listUntil=0;
        Present(80,false);
        Checks.Check(!ui.expanded && ui.CardHeight<=36,"compact pill renders single compact bar");
        VerifyWholeWindowDpi("compact-pill");
        var bmpCompact=CaptureWholeWindow(1.25);
        foreach(PulseMode mode in Enum.GetValues(typeof(PulseMode))){
            ui.appearance.Mode=mode;
            state=new MonitorState();
            state.Next(Checks.Frame(true,Demo(0)),81,options);
            state.Next(Checks.Frame(true),82,options);
            EnqueueToast("finished","sample","done","已结束","",82);
            Checks.Check(Present(82,false) && !ui.expanded && !ui.IsGrown && mousePassThrough &&
                ui.MinimalBar==(mode==PulseMode.Minimal),mode+" completion first frame stays compact");
            TickToasts(82.1,100);
            Checks.Check(Present(82.1,false) && !ui.expanded && !ui.IsGrown,mode+" completion next frame stays compact");
            activeToast=null;
            hover=true;
            Checks.Check(Present(82.3,false) && ui.expanded,mode+" intentional hover still works");
            hover=false;explicitPinned=true;
            Checks.Check(Present(82.4,false) && ui.expanded && ui.explicitPinned,mode+" explicit pin retained");
            CollapseToCompact(82.5,true);
            ui.expanded=false;
        }
        // Composite real whole-window (Viewbox+root+ui+approvalHost @ 125% DPI) multi-state showcase (v3-wpf-states.png)
        var labelBrush=new SolidColorBrush(Color.FromRgb(148,163,184));
        var labelFace=new Typeface(new FontFamily("Microsoft YaHei UI, Segoe UI"),FontStyles.Normal,FontWeights.Medium,FontStretches.Normal);
        var leftItems=new[]{
            Tuple.Create("1. 收起态（优先摘要）",bmpCompact),
            Tuple.Create("2. 单会话展开（去图钉 / 408px / 对齐副信息）",bmpSingleRun),
            Tuple.Create("3. 临时通知扩展（双段无进度条 / 本地化结果）",bmpGrown),
            Tuple.Create("4. 展开态 · 1–4 会话（双行 + 进度环 + 键盘选中）",bmpOpen4),
            Tuple.Create("5. 展开态 · 5–6 会话（紧凑单行）",bmpOpen6),
            Tuple.Create("6. 展开态 · 7+ 会话（6 行 + 全部 ↗）",bmpOpen8)
        };
        var rightItems=new[]{
            Tuple.Create("7. 右键备用零项审批（紧凑无越界 / 无开发术语）",bmpEmptyApproval),
            Tuple.Create("8. 独立单卡审批（自动展开 / 安全提示 / 长命令不越界）",bmpApproval),
            Tuple.Create("9. 审批过期态（清空详情 + 返回 Kettu 处理）",bmpExpired)
        };
        double leftH=20;foreach(var it in leftItems)leftH+=18+it.Item2.PixelHeight/2.0+18;
        double rightH=20;foreach(var it in rightItems)rightH+=18+it.Item2.PixelHeight/2.0+18;
        int sheetW=944,sheetH=(int)Math.Ceiling(Math.Max(leftH,rightH)+16);
        var sheet=new DrawingVisual();
        using(var dc=sheet.RenderOpen()){
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(16,19,28)),null,new Rect(0,0,sheetW,sheetH));
            Action<Tuple<string,RenderTargetBitmap>[],double> drawCol=(items,x)=>{
                double y=20;
                foreach(var it in items){
                    var ft=new FormattedText(it.Item1,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,labelFace,11,labelBrush,1.0);
                    dc.DrawText(ft,new Point(x+2,y));
                    y+=18;
                    double w=it.Item2.PixelWidth/2.0,h=it.Item2.PixelHeight/2.0;
                    dc.DrawImage(it.Item2,new Rect(x,y,w,h));
                    y+=h+18;
                }
            };
            drawCol(leftItems,24);
            drawCol(rightItems,484);
        }
        var sheetBmp=new RenderTargetBitmap(sheetW*2,sheetH*2,192,192,PixelFormats.Pbgra32);
        sheetBmp.Render(sheet);
        var sEnc=new PngBitmapEncoder();sEnc.Frames.Add(BitmapFrame.Create(sheetBmp));
        using(var fs=File.Create("v3-wpf-states.png"))sEnc.Save(fs);
        Checks.Check(new FileInfo("v3-wpf-states.png").Length>8192,"v3 WPF whole-window multi-state preview rendered");
        // Fixed transparent canvas + zero-gap morph crossfade + direct RenderCard ghost checks
        ui.appearance.Mode=PulseMode.Flow;
        state=new MonitorState();
        state.Next(Checks.Frame(true,compactJob),83,options);
        hover=false;explicitPinned=false;openerMode=OpenerMode.None;
        Present(83,false);
        var ghostDv=new DrawingVisual();
        using(var dc=ghostDv.RenderOpen())ui.RenderCard(dc,ui.CardWidth,ui.CardHeight);
        var ghostBmp=new RenderTargetBitmap((int)Math.Ceiling(ui.CardWidth*1.25),(int)Math.Ceiling(ui.CardHeight*1.25),120,120,PixelFormats.Pbgra32);
        ghostBmp.Render(ghostDv);
        var ghostPx=new byte[ghostBmp.PixelWidth*4*ghostBmp.PixelHeight];
        ghostBmp.CopyPixels(ghostPx,ghostBmp.PixelWidth*4,0);
        int solidGhost=0;for(int i=3;i<ghostPx.Length;i+=4)if(ghostPx[i]>200)solidGhost++;
        Checks.Check(solidGhost>ghostBmp.PixelWidth*ghostBmp.PixelHeight/2,"RenderCard captures solid compact pill ghost");
        ui.canvasMode=true;ui.Width=432;ui.Height=492;ui.morphAlign="center";ui.morphBottom=false;
        ui.Measure(new Size(432,492));ui.Arrange(new Rect(0,0,432,492));ui.UpdateLayout();
        var canvasCompact=new RenderTargetBitmap(540,615,120,120,PixelFormats.Pbgra32);
        canvasCompact.Render(ui);
        var cpx=new byte[540*4*615];canvasCompact.CopyPixels(cpx,540*4,0);
        int centerAlpha=cpx[(10*540+270)*4+3],outsideAlpha=cpx[(10*540+10)*4+3];
        Checks.Check(centerAlpha>200 && outsideAlpha==0,"canvasMode anchors compact pill with transparent click-through margin");
        morphStartW=228;morphStartH=32;morphStartR=13;
        ui.morphTargetW=408;ui.morphTargetH=78;morphTargetR=20;
        ui.morphGhost=ghostBmp;ui.morphGhostW=228;ui.morphGhostH=32;
        ui.morphExpanding=true;ui.morphing=true;
        for(int step=0;step<=20;step++){
            ApplyMorphProgress(step/20.0);
            Checks.Check(ui.morphGhostAlpha>0.01 || ui.morphTargetAlpha>0.01,"expand morph has no blank frame at step "+step);
        }
        ui.morphGhost=null;
        ApplyMorphProgress(0.02);
        Checks.Check(ui.morphTargetAlpha>=0.25,"expand morph without ghost never blinks below 0.25");
        morphStartW=408;morphStartH=78;morphStartR=20;
        ui.morphTargetW=228;ui.morphTargetH=32;morphTargetR=13;
        ui.morphGhost=ghostBmp;ui.morphGhostW=408;ui.morphGhostH=78;
        ui.morphExpanding=false;
        for(int step=0;step<=20;step++){
            ApplyMorphProgress(step/20.0);
            Checks.Check(ui.morphGhostAlpha>0.01 || ui.morphTargetAlpha>0.01,"collapse morph has no blank frame at step "+step);
        }
        ui.morphing=false;ui.morphGhost=null;ui.canvasMode=false;
        bridge=ui.bridge=null;pairedId=null;titlesItem.Checked=false;hover=false;
    }
}
