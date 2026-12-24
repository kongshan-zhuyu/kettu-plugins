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
            cap.HitMoreRow(new Point(80,h-20)) && cap.Row(0)==job && cap.Row(4)==rows[3],
            "demo list: >6 rows renders 6 compact single-line rows plus More row");
        png.Frames.Add(BitmapFrame.Create(target));
        using(var stream=File.Create("list-preview.png"))png.Save(stream);
        var fourCap=new Capsule{job=job,others=rows.Take(3).ToArray(),expanded=true,waiting=1,active=3,now=99888000};
        Check(!fourCap.CompactRows && fourCap.VisibleRowCount==4 && fourCap.OverflowCount==0,"1-4 sessions use two-line rows");
        var sixCap=new Capsule{job=job,others=rows.Take(5).ToArray(),expanded=true,waiting=1,active=5,now=99888000};
        Check(sixCap.CompactRows && sixCap.VisibleRowCount==6 && sixCap.OverflowCount==0,"5-6 sessions use compact one-line rows without More");
    }
    static void ScrollList(){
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
        Check(cap.HitBotHeader(new Point(80,60))=="dev" && cap.CanScroll,"scrollable Bot header");
        cap.ScrollBy(48);
        Check(cap.HitBotHeader(new Point(80,30))==null && cap.HitRowIndex(new Point(90,55))==0,
            "scrolled Bot header cannot overlap fixed header hit area");
        cap.ScrollBy(10000);
        bottom=Draw(cap,1);
        action=cap.WaitActionRect(15);
        point=new Point(action.Left+10,action.Top+10);
        Check(cap.HitRowIndex(point)==15 && cap.WaitActionAt(point)=="wait:"+rows[15].Key &&
            cap.RowIdentity(15)=="row:"+rows[15].Key && cap.HitDoneToggle(new Point(80,cap.CardHeight-26)),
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
        Check(cap.HitBotHeader(new Point(80,60))==null,"Bot without active children has no fold target");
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
            recentDone=new[]{new {id="done",sessionId="old",botId="b",botName="管家",title="已结束",outcome="end_turn",endedAt=now}},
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
                Check(state.Finished==1 && state.gone.Single().Completion.outcome=="end_turn","recentDone independent of active sessions");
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
            (string)ready["type"]=="ready" && (int)ready["protocol"]==1 && (string)ready["version"]=="1.5.0","ready, no BOM, LF and flush per frame");
        Check((string)choice["type"]=="approval_decision" && (string)choice["decision"]=="allow_once" &&
            (string)choice["id"]=="a" && (string)choice["token"]=="t" && (string)ping["type"]=="ping" &&
            (long)ping["at"]>=now,"ordered approval_decision and ping");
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
            Pulse.CheckNative();
            Layout();ScrollList();ModelPrivacy();VisualSettings();RenderList();Render();
            Check(new FileInfo("preview.png").Length>2048,"WPF rendered");
            return 0;
        }catch(Exception e){results.AppendLine("FAIL  "+e);return 1;}
        finally{File.WriteAllText("checks.txt",results.ToString());}
    }
}

partial class Pulse {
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
    internal static void CheckNative(){
        CheckDispatch(true);
        CheckDispatch(false);
        var output=new MemoryStream();
        using(var channel=new NativeStdio(Stream.Null,output)){
            var window=new Pulse(channel,true);
            try{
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
        Checks.Check(ui.inlineWhisperText=="完成","private notice contains only status");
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
        card.expiresAt=NativeStdio.NowMs-1;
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
    void CheckMultiAppearance(){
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
                new RecentDoneRecord{id="d1",sessionId="old1",botId="bot-dev",botName="研发管家",title="修复 stdio 帧分包边界",outcome="end_turn",endedAt=now-120000},
                new RecentDoneRecord{id="d2",sessionId="old2",botId="bot-dev",botName="研发管家",title="核对 0.1.98 插件清单",outcome="end_turn",endedAt=now-360000}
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
        string hitBot=multiCap.HitBotHeader(new Point(80,62));
        Checks.Check(hitBot=="bot-dev","V27 bot header hit test detects bot-dev");
        multiCap.ToggleBotCollapse(hitBot);
        double hFolded=multiCap.CardHeight;
        Checks.Check(hFolded<hOpen && multiCap.WaitActionAt(new Point(multiCap.RightX-20,115))!=null,
            "V27 collapsed bot hides running child while keeping waiting child + 去处理 visible");
        multiCap.doneExpanded=true;
        var multiDoneImg=RenderOnBackdrop(multiCap,24);
        SaveAppearanceImage(multiDoneImg,"v27-multi-states");
        Checks.Check(multiCap.CardHeight>hFolded,"V27 completed section expands 2-column grid");

        // View 3: V27 Single Task with Plan (default + expanded meta strip)
        var singleJob=multiFrame.sessions[3];
        var singleCap=new Capsule{
            job=singleJob,expanded=true,active=1,waiting=0,
            options=new PulseOptions{ShowTitles=true,ShowPlan=true,ShowModel=true,ShowSource=true,ShowDuration=true,CapsuleMotion=false},
            now=now
        };
        singleCap.appearance.Motion=false;
        Checks.Check(singleCap.IsSingleExpanded && singleCap.CardWidth==396,"V27 single task card width 396");
        double hSingleCompact=singleCap.CardHeight;
        var sPart1=new RenderTargetBitmap((int)Math.Round(singleCap.CardWidth*2),(int)Math.Round(hSingleCompact*2),192,192,PixelFormats.Pbgra32);
        singleCap.Width=singleCap.CardWidth;singleCap.Height=hSingleCompact;
        singleCap.Measure(new Size(singleCap.Width,singleCap.Height));singleCap.Arrange(new Rect(0,0,singleCap.Width,singleCap.Height));singleCap.UpdateLayout();
        sPart1.Render(singleCap);sPart1.Freeze();

        singleCap.singleMetaExpanded=true;
        double hSingleMeta=singleCap.CardHeight;
        Checks.Check(hSingleMeta>hSingleCompact,"V27 single task meta strip expands height");
        var sPart2=new RenderTargetBitmap((int)Math.Round(singleCap.CardWidth*2),(int)Math.Round(hSingleMeta*2),192,192,PixelFormats.Pbgra32);
        singleCap.Width=singleCap.CardWidth;singleCap.Height=hSingleMeta;
        singleCap.Measure(new Size(singleCap.Width,singleCap.Height));singleCap.Arrange(new Rect(0,0,singleCap.Width,singleCap.Height));singleCap.UpdateLayout();
        sPart2.Render(singleCap);sPart2.Freeze();

        // Also check no plan shrinks height and never fabricates bar
        singleCap.singleMetaExpanded=false;
        var noPlanJob=new SessionRecord{id="np",agent="codex",model="gpt-5.2-codex",title="普通对话任务",state="running",doing=true,activity=new SessionActivity{kind="think"}};
        singleCap.job=noPlanJob;
        Checks.Check(singleCap.CardHeight<hSingleCompact,"V27 single task without plan omits progress bar");

        var singleSheet=new DrawingVisual();
        double shW=396+48, shH=hSingleCompact+hSingleMeta+88;
        using(var dc=singleSheet.RenderOpen()){
            var bg=new LinearGradientBrush(Color.FromRgb(24,29,42),Color.FromRgb(14,17,24),90);
            dc.DrawRectangle(bg,null,new Rect(0,0,shW,shH));
            var l1=new FormattedText("单任务默认态（带分段计划条）",System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),
                FlowDirection.LeftToRight,UiFonts.Regular,11,Capsule.Ink("9EA8B8"),2.0);
            dc.DrawText(l1,new Point(24,14));
            dc.DrawImage(sPart1,new Rect(24,32,396,hSingleCompact));
            var l2=new FormattedText("展开「设备信息」元信息条",System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),
                FlowDirection.LeftToRight,UiFonts.Regular,11,Capsule.Ink("9EA8B8"),2.0);
            dc.DrawText(l2,new Point(24,32+hSingleCompact+18));
            dc.DrawImage(sPart2,new Rect(24,32+hSingleCompact+36,396,hSingleMeta));
        }
        var singleImg=new RenderTargetBitmap((int)Math.Round(shW*2),(int)Math.Round(shH*2),192,192,PixelFormats.Pbgra32);
        singleImg.Render(singleSheet);singleImg.Freeze();
        SaveAppearanceImage(singleImg,"v27-single");
        Checks.Check(new FileInfo("v27-single.png").Length>3072,"V27 single task preview rendered");

        // View 4: V27 Command Approval Card (both unverified default & verifiedSession=true)
        var unverifiedCard=multiFrame.approvals[0];
        ApplySync(multiFrame);
        OpenApproval();
        Present(200,false);
        string unvText=CollectText(approvalHost);
        Checks.Check(unvText.Contains("仅收到会话标题，请在 Kettu 核对来源") && unvText.Contains("去 Kettu 核对 ↗") &&
            unvText.Contains("复制") && !unvText.Contains("允许一次"),
            "V27 unverified approval shows warning strip, copy button and 去 Kettu 核对 ↗");
        SaveAppearanceImage(RenderWindowOnBackdrop(24),"v27-approval");
        Checks.Check(new FileInfo("v27-approval.png").Length>4096,"V27 unverified approval preview rendered");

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
        Checks.Check(!verText.Contains("仅收到会话标题") && verText.Contains("研发管家派发") &&
            verText.Contains("允许一次") && verText.Contains("拒绝") && verText.Contains("复制"),
            "V27 verified approval shows BOT source, copy button, 拒绝 and 允许一次 without warning strip");
        SaveAppearanceImage(RenderWindowOnBackdrop(24),"v27-approval-verified");
        Checks.Check(new FileInfo("v27-approval-verified.png").Length>4096,"V27 verified approval preview rendered");
        CloseApproval(false);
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
