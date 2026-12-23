using System;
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
        var cap=new Capsule{job=job,others=rows,expanded=true,waiting=1,active=7,now=99888000};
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
        string frame=json.Serialize(new {
            type="sync",protocol=1,at=now,
            settings=new {showTitles=true,preview=true,capsuleMode="flow",flowSpeed="150",opacity=85,bottom=true},
            bots=new[]{new {id="b",name="管家",sessionId="main",working=true,needsUser=false}},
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
            Layout();ModelPrivacy();VisualSettings();RenderList();Render();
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
                window.CheckMultiAppearance();
                CheckMinimalBand();
                window.CheckPrivacy();
                window.CheckCards();
                Checks.Check(!window.IsVisible && window.hwnd==IntPtr.Zero && !window.tray.Visible,"offline only, no window handle or tray");
            }finally{window.Cleanup();}
        }
        Checks.Check(Encoding.UTF8.GetString(output.ToArray()).Contains("\"decision\":\"deny\""),"deny sent to native channel");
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
        var frame=new PulseSync{approvals=new[]{card}};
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
        Checks.Check(cap.PinButtonRect.IsEmpty && !cap.HitPinButton(new Point(cap.OpenKettuRect.Left-14,19)) &&
            cap.HitOpenKettu(new Point(cap.OpenKettuRect.Left+12,19)),
            "multi header removes pin button and preserves Kettu open target");
        cap.approvalCount=1;
        Checks.Check(cap.ApprovalButtonRect.Right<cap.OpenKettuRect.Left &&
            !cap.HitApprovalButton(new Point(cap.OpenKettuRect.Left+12,19)),
            "approval trigger separated from Kettu open target");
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
        pill.job.activity.kind="think";
        RenderAppearance(pill,"compact-multi-125");
        var thinking=Checks.Draw(pill,1.25);
        pill.tick=.43;
        Checks.Check(thinking.SequenceEqual(Checks.Draw(pill,1.25)),"compact matrix static without motion");
        pill.job.activity.kind="write";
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
            var bj=new SessionRecord{agent=bc.Item1,hostId="local",id="b-"+bc.Item1,state="running",activity=new SessionActivity{kind="edit"}};
            Checks.Check(bj.AgentKey==bc.Item2 && bj.Agent==bc.Item3,"brand mapping "+bc.Item1+" -> "+bc.Item2+"/"+bc.Item3);
            var bcap=new Capsule{job=bj,active=1,expanded=false,now=1095000};
            var bpx=Checks.Draw(bcap,1.25);
            Checks.Check(bpx.Length>0,"brand renders "+bc.Item1);
        }
        var unknownJob=new SessionRecord{agent="my-custom-agent",hostId="local",id="unk",state="running",activity=new SessionActivity{kind="edit"}};
        Checks.Check(unknownJob.AgentKey=="unknown" && unknownJob.AgentInitial=="M","unknown agent uses initial letter, never Kettu");
        // Verify unified warm-orange 8-phase TurnDots animate and stay static with motion off
        var phases8=new[]{"chase","think","read","search","edit","fetch","compact","write"};
        var phaseStatic=new System.Collections.Generic.List<byte[]>();
        foreach(var ph in phases8){
            var pCap=new Capsule{job=Demo(0),active=1,expanded=false,notch=true};
            pCap.job.activity.kind=ph;pCap.job.plan=null;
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
        var endedRow=Demo(0);endedRow.Completion=new RecentDoneRecord();endedRow.id="ended-calm";endedRow.Number=6;
        var denseJobs=Enumerable.Range(0,4).Select(i=>{var j=Demo(0);j.id="d"+i;j.Number=i+2;return j;}).Concat(new[]{endedRow}).ToArray();
        var denseCap=new Capsule{job=Demo(0),others=denseJobs,expanded=true,active=5,now=1095000};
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
        var enterJob=Demo(0);enterJob.id="ent1";
        ApplySync(new PulseSync{sessions=new[]{enterJob}});
        TogglePin();Present(100,false);
        ui.selectedIndex=0;
        Checks.Check(HandleKey(System.Windows.Input.Key.Enter) && !explicitPinned,"Enter on non-approval selected row triggers collapse/open");
        requireLeaveBeforeHover=false;
    }
    static void CheckMinimalBand(){
        var entry=Demo(0);
        entry.waiting=true;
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
                entry.waiting=n!=-2;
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
}
