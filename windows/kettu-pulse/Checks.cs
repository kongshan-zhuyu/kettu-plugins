using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Web.Script.Serialization;

class Checks {
    static StringBuilder results=new StringBuilder();
    internal static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        results.AppendLine("PASS  "+name);
    }
    internal static Snapshot Frame(bool online,params Job[] jobs){
        var s=new Snapshot{version=1,updatedAt=1,hosts=new[]{new Host{id="local",online=online}},activeSessions=jobs,
            summary=new Counts{running=jobs.Count(x=>!x.Waiting),waiting=jobs.Count(x=>x.Waiting)}};
        var json=new JavaScriptSerializer();
        return json.Deserialize<Snapshot>(json.Serialize(s));
    }
    static void Render(){
        var target=new RenderTargetBitmap(756,736,192,192,PixelFormats.Pbgra32);
        var root=new DrawingVisual();
        using(var dc=root.RenderOpen()){
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(228,232,240)),null,new Rect(0,0,378,368));
            for(int i=0;i<4;i++){
                var cap=new Capsule{job=Pulse.Demo(i==3?2:i==2?1:0),expanded=i==1||i==2,ended=i==3,active=1,waiting=i==2?1:0,tick=.1};
                int w=cap.expanded?336:238,h=cap.expanded?121:38;
                cap.Measure(new Size(w,h));cap.Arrange(new Rect(0,0,w,h));cap.UpdateLayout();
                var part=new RenderTargetBitmap(2*w,2*h,192,192,PixelFormats.Pbgra32);
                part.Render(cap);part.Freeze();
                dc.DrawImage(part,new Rect((378-w)/2,new[]{8,57,189,321}[i],w,h));
            }
        }
        target.Render(root);
        var pixel=new byte[4];
        foreach(int y in new[]{26,73,203,336}){
            target.CopyPixels(new Int32Rect(300,y*2,1,1),pixel,4,0);
            Check(pixel[0]<150,"pill background "+y);
        }
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(target));
        using(var stream=File.Create("preview.png"))png.Save(stream);
    }
    public static int Run(){
        try{
            Pulse.CheckControl();
            Check(Frame(true,Pulse.Demo(0)).Valid,"simulated schema v1");
            var m=new MonitorState();bool end;
            var run=Pulse.Demo(0);var ask=Pulse.Demo(1);
            m.Next(Frame(true),0);Check(m.Pick(0,out end)==null,"idle hidden");
            m.Next(Frame(true,run),1);Check(!m.Pick(1,out end).Waiting&&!end,"running");
            m.Next(Frame(true,ask),2);Check(m.Pick(2,out end).Waiting&&!end&&m.expandUntil>2,"running to waiting");
            m.Next(Frame(true,run),3);Check(m.Pick(3,out end)!=null&&!end,"resumed");
            m.Next(Frame(true),4);Check(m.Pick(5,out end)!=null&&end,"end banner");
            Check(m.Pick(11,out end)==null,"auto-hide");
            m.Next(Frame(true,run),12);m.Next(Frame(false),13);Check(m.Pick(13,out end)==null,"host offline suppresses end");
            ask.sessionId="other";m.Next(Frame(true,run,ask),14);Check(m.Pick(14,out end).Waiting,"waiting first");
            m.Next(Frame(true,ask),15);Check(m.Pick(15,out end).Waiting&&!end,"waiting beats completion");
            m.Next(Frame(true,run),16);m.Next(Frame(true,run,ask),17);m.Next(Frame(true,run),18);
            m.Next(Frame(true,run,ask),19);Check(m.until==0,"resumed task cancels end");
            m.Next(Frame(true,run),20);m.Next(Frame(true),21);m.Next(Frame(true,run),22);
            Check(!m.Pick(22,out end).Waiting&&!end,"quick restart");
            m.Next(new Snapshot(),23);Check(m.Pick(23,out end)!=null,"invalid frame ignored");
            Render();Check(new FileInfo("preview.png").Length>2048,"WPF rendered");
            return 0;
        }catch(Exception e){results.AppendLine("FAIL  "+e.GetType().Name+" "+e.Message);return 1;}
        finally{File.WriteAllText("checks.txt",results.ToString());}
    }
}

partial class Pulse {
    // Use the real gate and tray controls without starting a timer or showing a window.
    internal static void CheckControl(){
        string file=Path.GetTempFileName();
        Pulse window=null;
        try {
            var gate=new PluginControl(file,Path.Combine(Path.GetTempPath(),"PulseMock","plugin"));
            int reads=0;
            window=new Pulse(gate,delegate(double t){
                reads++;
                window.state.Next(Checks.Frame(true,Demo(0)),t);
            });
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
            window.ui.job=window.state.current.activeSessions[0];
            window.state.last=window.ui.job;window.demoUntil=100;window.stamp=9;
            entries[gate.LocalId]=record(false,defaults);
            save();window.SyncPlugin(5);window.SyncPlugin(6);
            Checks.Check(reads==4 && window.state.current==null && window.state.last==null &&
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
        } finally {
            File.Delete(file);
            if(window!=null){window.Cleanup();window.Close();}
        }
    }
}
