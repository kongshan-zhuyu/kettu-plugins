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
        var target=new RenderTargetBitmap(800,930,192,192,PixelFormats.Pbgra32);
        var root=new DrawingVisual();
        using(var dc=root.RenderOpen()){
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(228,232,240)),null,new Rect(0,0,400,465));
            for(int i=0;i<4;i++){
                var cap=new Capsule{job=Pulse.Demo(i==3?2:i==2?1:0),expanded=i==1||i==2,ended=i==3,
                    active=i==3?0:i==2?2:1,waiting=i==2?1:0,tick=.1,now=1124000,notch=i==0};
                if(i==2){
                    cap.others=Pulse.DemoOthers();
                    cap.job.Number=1;cap.others[0].Number=2;cap.others[1].Number=3;
                }
                int w=(int)cap.CardWidth,h=(int)cap.CardHeight;
                cap.Measure(new Size(w,h));cap.Arrange(new Rect(0,0,w,h));cap.UpdateLayout();
                var part=new RenderTargetBitmap(2*w,2*h,192,192,PixelFormats.Pbgra32);
                part.Render(cap);part.Freeze();
                dc.DrawImage(part,new Rect((400-w)/2,new[]{0,48,174,418}[i],w,h));
            }
        }
        target.Render(root);
        var pixel=new byte[4];
        foreach(int y in new[]{10,56,182,429}){
            target.CopyPixels(new Int32Rect(300,y*2,1,1),pixel,4,0);
            Check(pixel[0]<150,"card rendered "+y);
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
            new[]{"gpt-6.3-astra","gpt-6.3-astra"},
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
            Check(cap.Subtitle(cap.job).Contains("Codex") && cap.Subtitle(cap.others[0]).Contains("gpt-6.3-astra"),"agent and model in subtitle");
            Check(cap.titles.Get(new Job{sessionId="one",hostId="remote"})==null &&
                  cap.titles.Get(new Job{sessionId="unused",hostId="local"})==null,"skip remote collision and unrelated titles");
            Check(!Draw(cap,1).SequenceEqual(hidden),"visible titles change render");
            var image=new RenderTargetBitmap(704,2*(int)cap.CardHeight,192,192,PixelFormats.Pbgra32);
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
        job.model="claude-3-7-sonnet-20250219";
        job.plan=new Plan{done=123,total=456};
        var rows=Enumerable.Range(0,6).Select(i=>{
            var j=Pulse.Demo(0);
            j.sessionId="row"+i;
            j.model=i%2==0?"gemini-2.5-flash-preview-05-20":"gpt-5.2-codex";
            if(i%2==0)j.hostId="remote";
            j.phase="compact";j.plan=job.plan;return j;
        }).ToArray();
        var cap=new Capsule{job=job,others=rows,expanded=true,waiting=1,active=6,unread=28,now=99888000};
        int w=(int)cap.CardWidth,h=(int)cap.CardHeight;
        cap.Measure(new Size(w,h));cap.Arrange(new Rect(0,0,w,h));cap.UpdateLayout();
        var png=new PngBitmapEncoder();
        var target=new RenderTargetBitmap(2*w,2*h,192,192,PixelFormats.Pbgra32);
        target.Render(cap);
        Check(cap.Pages==2 && cap.PageDirection(new Point(323,128))==1,"long labels and four visible rows");
        png.Frames.Add(BitmapFrame.Create(target));
        using(var stream=File.Create("list-preview.png"))png.Save(stream);
        cap.page=1;
        Check(cap.CardHeight==h,"short last page keeps the same window height");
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
        m.Next(Frame(true,run,ask),19,o);Check(m.until==0,"resumed task cancels end");
        m.Next(Frame(true,run),20,o);m.Next(Frame(true),21,o);m.Next(Frame(true,run),22,o);
        Check(!m.Pick(22,false,o,out end).Waiting&&!end,"quick restart");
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
        Check(remote.Details(o,1124000)=="远程   ·   gpt-5.2   ·   约 2 分 4 秒","source, model and estimated duration");
        remote.model="gpt-5-private-team";
        Check(remote.Details(o,1)=="远程   ·   gpt-5","custom model suffix suppressed");
        remote.model="private/name";remote.agentId="private";remote.plan.done=9;
        Check(remote.Details(o,1)=="远程" && remote.Agent=="Kettu" && !remote.HasPlan,"private text, future start, invalid plan suppressed");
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
    }
    static void Layout(){
        var screen=new Drawing.Rectangle(-1920,-300,1920,1080);
        var work=new Drawing.Rectangle(-1920,-300,1920,1020);
        var d=new Desktop.Display{screen=screen,work=work,dpi=144};
        var a=Desktop.Layout(d,238,38,1,"left",false,true);
        var b=Desktop.Layout(d,238,38,1,"right",true,true);
        Check(a.Left==work.Left+24 && a.Top==work.Top && a.Width==357 && b.Bottom==work.Bottom-12 &&
            b.Right==work.Right-24,"negative coordinates, 150% DPI, notch and bottom");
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
            && (int)extension["format"]==1 && settings.Count==19,"manifest identity, version and setting count");
        string file=Path.GetTempFileName();
        try{
            var gate=new PluginControl(file,Path.GetTempPath(),file+".binding");
            var values=new Map();
            var plugins=new Map();
            plugins[gate.GithubId]=new {id=gate.GithubId,source=new {kind="github",url=PluginControl.Github},
                contents=new {name=root["name"]},enabled=true,values};
            Func<Options> read=delegate{
                File.WriteAllText(file,json.Serialize(new {version=1,plugins}));
                return gate.Read();
            };
            var defaults=read();
            foreach(var pair in settings){
                string key=pair.Key;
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
            Checks.Check(reads==5 && window.state.current!=null && window.state.until==0 &&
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
                window.Opacity==.7 && window.ui.job.Details(o,1124000)=="" && window.listItem.Enabled,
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
            const string release="1.1.3";
            Checks.Check(PluginControl.Version==release,"community gate matches 1.1.3");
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
            record["revision"]=contents["version"]="1.1.2";save();
            paused("older plugin with 1.1.3 EXE");
            Checks.Check(!gate.Bind(line,accept),"cannot rebind an outdated community install");
            record["revision"]=release;save();paused("plugin contents not yet updated");
            contents["version"]=release;save();
            window.SyncPlugin(2);
            Checks.Check(reads==1 && window.options.Id==key && window.bottom && !window.options.ShowModel &&
                window.Present(2,false) && File.ReadAllText(binding)==json.Serialize(line),
                "upgrade to 1.1.3 resumes with original binding and settings");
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
            reject(record,"revision","1.1.2");
            reject(record,"revision","1.1.4");
            reject(record,"enabled","true");
            reject(record,"values",null);
            reject(record,"values",new object[0]);
            reject(record,"values",new {showModel="true"});
            reject(record,"values",new {opacity="20"});
            reject(source,"kind","github");
            reject(source,"id","abcdefgh24");
            reject(contents,"name","unrelated");
            reject(contents,"version","1.1.4");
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
        Checks.Check(Present(Now,false) && ui.expanded && ui.others.Length==0 && ui.job.Details(options,1124000).Contains("gpt-5.2"),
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
        Checks.Check(Present(25,false) && ui.expanded && ui.job.Waiting && ui.Pages==2 &&
            ui.PageDirection(new Point(310,129))==1 && ui.PageDirection(new Point(280,129))==-1,"waiting list and page hit regions");
        TurnPage(1);Checks.Check(ui.page==1,"list advances");TurnPage(1);
        Checks.Check(ui.page==0 && Present(29,false) && !ui.expanded && ui.job.Waiting,"waiting remains compact after timeout");
        hover=true;
        Checks.Check(Present(30,false) && ui.expanded && ui.others.Length==6,"hover expands list");
        hover=false;
        listItem.PerformClick();
        Checks.Check(Present(Now,false) && ui.expanded,"tray expands sessions");
        int awareness;
        Checks.Check(Desktop.GetProcessDpiAwareness(IntPtr.Zero,out awareness)==0 && awareness==2,
            "process is per-monitor DPI aware");
        var screens=System.Windows.Forms.Screen.AllScreens;
        // Exercise WPF layout as well as native positioning. Stay fully transparent and non-activating.
        Opacity=0;
        Position(Desktop.Target("primary"));
        Show();
        foreach(var screen in screens.Concat(new[]{System.Windows.Forms.Screen.PrimaryScreen})){
            var d=Desktop.At(screen.Bounds.Location);
            Position(d);
            Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(delegate{}));
            Position(d);
            var expected=Desktop.Layout(d,ui.CardWidth,ui.CardHeight,1,"center",false,false);
            Checks.Check(d.screen==screen.Bounds && Desktop.Actual(hwnd)==expected && d.work.Contains(expected) &&
                Opacity==0 && !ShowActivated && (GetWindowLong(hwnd,-20)&0x08000000)!=0,
                "hidden no-activate HWND positioned at "+d.dpi+" DPI");
            Checks.Check(Desktop.GetDpiForWindow(hwnd)==d.dpi,"window DPI matches target display");
            Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(delegate{}));
            UpdateLayout();
            var origin=ui.PointToScreen(new Point(0,0));
            var corner=ui.PointToScreen(new Point(ui.CardWidth,ui.CardHeight));
            Checks.Check(Math.Abs(origin.X-expected.Left)<=2 && Math.Abs(origin.Y-expected.Top)<=2 &&
                Math.Abs(corner.X-expected.Right)<=2 && Math.Abs(corner.Y-expected.Bottom)<=2,
                "WPF content covers physical window ("+(corner.X-origin.X)+" x "+(corner.Y-origin.Y)+")");
        }
        Hide();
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
        Checks.Check(Present(33,false) && ui.ended && ui.expanded && Present(37,false) &&
            ui.ended && !ui.expanded && !Present(39,false),"default end expands, contracts then hides");
        options.CollapseSeconds=10;
        state.Next(Checks.Frame(true,Demo(1)),40,options);
        Checks.Check(Present(49,false) && ui.expanded && Present(50,false) && !ui.expanded,
            "ten second timeout preserves pending request");
        options.ShowSessions=true;
        state=new MonitorState();
        state.Next(Checks.Frame(true,jobs),51,options);
        state.Next(Checks.Frame(true,jobs.Take(6).ToArray()),52,options);
        Checks.Check(Present(52,false) && ui.ended && ui.Pages==2,"end notice with remaining sessions");
        TurnPage(1);
        Checks.Check(Present(Now,false) && ui.ended && ui.page==1,"paging keeps end notice and page");
        state=new MonitorState();
    }
}
