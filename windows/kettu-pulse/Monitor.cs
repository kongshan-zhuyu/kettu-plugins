using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Input;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

class MonitorState {
    public static readonly string PathName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Kettu","state","island-snapshot.json");
    public static Snapshot Read(){
        using(var file=new FileStream(PathName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            if(file.Length>2097152)return null;
            using(var reader=new StreamReader(file)){
                var snap=new JavaScriptSerializer().Deserialize<Snapshot>(reader.ReadToEnd());
                return snap!=null && snap.Valid?snap:null;
            }
        }
    }
    public Snapshot current;
    public Job last;
    public int finished;
    public double until, expandUntil;
    public void Next(Snapshot s,double t){
        if(s==null || !s.Valid)return;
        var active=s.activeSessions;
        if(current!=null){
            var gone=current.activeSessions.Where(x=>s.hosts.Any(h=>h.id==x.hostId&&h.online)
                &&!active.Any(y=>y.Key==x.Key)).ToArray();
            if(gone.Length>0){last=gone[0];finished=gone.Length;until=t+6;}
            if(last!=null && (active.Any(x=>x.Key==last.Key)||!s.hosts.Any(h=>h.id==last.hostId&&h.online)))until=0;
        }
        if(s.summary.waiting>0 && (current==null || current.summary.waiting<s.summary.waiting ||
            active.Any(x=>x.Waiting&&!current.activeSessions.Any(y=>y.Waiting&&y.Key==x.Key&&y.waitingKind==x.waitingKind))))
            expandUntil=t+6;
        current=s;
    }
    public Job Pick(double t,out bool ended){
        ended=false;
        if(current==null)return null;
        if(current.summary.waiting>0) return current.activeSessions.FirstOrDefault(x=>x.Waiting)??new Job{status="waiting"};
        if(last!=null && t<until){ended=true;return last;}
        return current.activeSessions.FirstOrDefault();
    }
}

partial class Pulse : Window {
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
    readonly Capsule ui=new Capsule();
    readonly ScaleTransform scale=new ScaleTransform();
    readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
    readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
    MonitorState state=new MonitorState();
    readonly PluginControl control;
    readonly Action<double> pollSnapshot;
    readonly Forms.ToolStripMenuItem alertsItem, bottomItem, positionItem, demoItem;
    PluginControl.Options options;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly DispatcherTimer timer=new DispatcherTimer();
    double nextRead, nextMotion, nextProcess, demoUntil, hoverUntil, missingSince=-1;
    long stamp=-1;
    bool alive, onlyAlerts, bottom, menuOpen;
    int position;
    static readonly int session=Process.GetCurrentProcess().SessionId;
    readonly Forms.ToolStripMenuItem info;
    static Drawing.Icon IconForTray(){
        using(var b=new Drawing.Bitmap(32,32)){
            using(var g=Drawing.Graphics.FromImage(b)){
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillPolygon(Drawing.Brushes.Coral,new[]{new Drawing.Point(1,2),new Drawing.Point(10,8),new Drawing.Point(22,8),new Drawing.Point(31,2),new Drawing.Point(28,21),new Drawing.Point(16,31),new Drawing.Point(4,21)});
                g.FillPolygon(Drawing.Brushes.Bisque,new[]{new Drawing.Point(4,15),new Drawing.Point(16,22),new Drawing.Point(28,15),new Drawing.Point(27,21),new Drawing.Point(16,30),new Drawing.Point(5,21)});
                g.FillEllipse(Drawing.Brushes.Black,8,14,4,5);g.FillEllipse(Drawing.Brushes.Black,20,14,4,5);g.FillEllipse(Drawing.Brushes.Black,14,24,4,3);
            }
            var h=b.GetHicon();try{using(var ico=Drawing.Icon.FromHandle(h))return (Drawing.Icon)ico.Clone();}finally{DestroyIcon(h);}
        }
    }
    Forms.ToolStripMenuItem Item(string title,Action action){
        var m=new Forms.ToolStripMenuItem(title);
        if(action!=null)m.Click+=delegate{action();};else m.Enabled=false;
        menu.Items.Add(m);return m;
    }
    public Pulse() : this(PluginControl.Installed(), null) {}
    Pulse(PluginControl plugin, Action<double> testPoll){
        control=plugin;
        pollSnapshot=testPoll??Poll;
        Title="Kettu Pulse";ShowInTaskbar=false;WindowStyle=WindowStyle.None;
        AllowsTransparency=true;Background=Brushes.Transparent;Topmost=true;ShowActivated=false;Focusable=false;
        ResizeMode=ResizeMode.NoResize;SizeToContent=SizeToContent.Manual;Content=ui;
        ui.RenderTransform=scale;
        SourceInitialized+=delegate{
            var hwnd=new System.Windows.Interop.WindowInteropHelper(this).Handle;
            SetWindowLong(hwnd,-20,GetWindowLong(hwnd,-20)|0x08000000|0x80);
        };
        info=Item("Kettu Pulse",null);
        Item("打开 Kettu",OpenApp);
        menu.Items.Add(new Forms.ToolStripSeparator());
        alertsItem=Item("仅在待处理或结束时显示",delegate{onlyAlerts=!onlyAlerts;});
        alertsItem.CheckOnClick=true;
        bottomItem=Item("靠屏幕底部显示",delegate{bottom=!bottom;});
        bottomItem.CheckOnClick=true;
        positionItem=Item("切换位置   中 → 右 → 左",delegate{position=(position+1)%3;});
        demoItem=Item("演示通知（9 秒）",delegate{demoUntil=Now+9;});
        menu.Items.Add(new Forms.ToolStripSeparator());
        Item("退出 Kettu Pulse",delegate{Application.Current.Shutdown();});
        menu.Opening+=delegate{menuOpen=true;};
        menu.Closed+=delegate{menuOpen=false;};
        if(testPoll!=null)return;
        tray.Icon=IconForTray();tray.Text="Kettu Pulse";tray.ContextMenuStrip=menu;tray.Visible=true;
        tray.DoubleClick+=delegate{OpenApp();};
        MouseEnter+=delegate{hoverUntil=Now+.28;};
        MouseLeave+=delegate{hoverUntil=Now+.25;};
        MouseLeftButtonUp+=delegate{OpenApp();};
        MouseRightButtonUp+=delegate{menu.Show(Forms.Cursor.Position);};
        timer.Interval=TimeSpan.FromMilliseconds(50);timer.Tick+=delegate{Refresh();};timer.Start();Refresh();
    }
    public void Cleanup(){
        timer.Stop();tray.Visible=false;var icon=tray.Icon;tray.Dispose();if(icon!=null)icon.Dispose();menu.Dispose();
    }
    double Now{get{return clock.Elapsed.TotalSeconds;}}
    static bool FindApp(out IntPtr window, out string path){
        window=IntPtr.Zero;path=null;bool found=false;
        foreach(var p in Process.GetProcessesByName("Kettu")){
            using(p)try{
                if(p.SessionId!=session)continue;
                found=true;
                if(path==null)path=p.MainModule.FileName;
                if(p.MainWindowHandle!=IntPtr.Zero)window=p.MainWindowHandle;
            }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
        }
        return found;
    }
    void OpenApp(){
        IntPtr h;string path;
        if(!FindApp(out h,out path))return;
        if(h!=IntPtr.Zero){
            if(IsIconic(h))ShowWindowAsync(h,9);
            SetForegroundWindow(h);
        } else if(path!=null && File.Exists(path))Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
    }
    void Poll(double t){
        if(t>=nextProcess){
            nextProcess=t+3;
            IntPtr h;string path;alive=FindApp(out h,out path);
            if(!alive){state.current=null;state.until=0;stamp=-1;}
        }
        if(!alive){info.Text="Kettu Pulse   ·   等待 Kettu 启动";return;}
        try{
            long now=File.GetLastWriteTimeUtc(MonitorState.PathName).Ticks;
            if(now==stamp && state.current!=null){missingSince=-1;return;}
            var s=MonitorState.Read();
            if(s==null)throw new InvalidDataException();
            state.Next(s,t);stamp=now;missingSince=-1;
            info.Text=String.Format("Kettu   ·   {0} 运行   {1} 待处理   {2} 未读",s.summary.running,s.summary.waiting,s.summary.unread);
        }catch(Exception e){
            if(!(e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException || e is ArgumentException || e is FormatException || e is OverflowException))throw;
            if(missingSince<0)missingSince=t;
            if(t-missingSince>5){state.current=null;state.until=0;stamp=-1;info.Text="Kettu Pulse   ·   等待有效状态";}
        }
    }
    internal static Job Demo(int stage){
        return new Job{agentId="Codex",sessionId="sample",project="Windows 灵动岛",hostId="local",
            status=stage==1?"waiting":"running",waitingKind=stage==1?"permission":null,
            activity=stage==1?"工具请求权限":"验证桌面通知",plan=new Plan{done=stage==2?5:3,total=5}};
    }
    void ResetMonitor(){
        if(IsVisible)Hide();
        state=new MonitorState();
        ui.job=null;
        ui.active=ui.waiting=ui.unread=ui.removed=0;
        ui.demo=ui.ended=ui.expanded=false;
        ui.InvalidateVisual();
        alive=false;stamp=-1;missingSince=-1;
        demoUntil=hoverUntil=nextProcess=0;
        position=0;
    }
    void SyncPlugin(double t){
        var current=control.Read();
        bool enabled=current!=null;
        alertsItem.Enabled=bottomItem.Enabled=positionItem.Enabled=demoItem.Enabled=enabled;
        if(!enabled){
            if(options!=null)ResetMonitor();
            options=null;
            alertsItem.Checked=bottomItem.Checked=onlyAlerts=bottom=false;
            tray.Text=info.Text="Kettu Pulse   ·   已暂停，请检查市场插件";
            return;
        }
        bool fresh=options==null || options.Id!=current.Id;
        if(fresh){
            ResetMonitor();
            tray.Text=info.Text="Kettu Pulse";
        }
        // Tray overrides last until this setting changes or the plugin restarts.
        if(fresh || options.OnlyAlerts!=current.OnlyAlerts)
            alertsItem.Checked=onlyAlerts=current.OnlyAlerts;
        if(fresh || options.Bottom!=current.Bottom)
            bottomItem.Checked=bottom=current.Bottom;
        options=current;
        pollSnapshot(t);
    }
    void Refresh(){
        double t=Now;
        if(t>=nextRead){nextRead=t+.65;SyncPlugin(t);}
        if(options==null){timer.Interval=TimeSpan.FromMilliseconds(750);return;}
        bool ended;
        Job job=state.Pick(t,out ended);
        bool demo=t<demoUntil && (job==null||!job.Waiting);
        if(demo){int stage=demoUntil-t>6?0:demoUntil-t>3?1:2;job=Demo(stage);ended=stage==2;}
        bool show=job!=null && (demo || ended || job.Waiting || !onlyAlerts);
        timer.Interval=TimeSpan.FromMilliseconds(!show?350:job.Waiting||ended?100:50);
        if(!show){if(IsVisible)Hide();return;}
        bool expand=demo || IsMouseOver || menuOpen || t<hoverUntil || (job.Waiting && t<state.expandUntil) || (ended && t<state.until-2);
        ui.job=job;ui.ended=ended;ui.demo=demo;ui.removed=demo?1:state.finished;
        ui.active=demo?1:state.current.summary.running;
        ui.waiting=demo?(job.Waiting?1:0):state.current.summary.waiting;
        bool entering=!IsVisible || (expand&&!ui.expanded);
        ui.unread=demo?0:state.current.summary.unread;ui.expanded=expand;
        double w=expand?Capsule.Wide:Capsule.Slim,h=expand?(job.plan!=null?121:110):38;
        var area=SystemParameters.WorkArea;
        Width=w;Height=h;
        Left=Math.Round(position==0?area.Left+(area.Width-w)/2:position==1?area.Right-w-16:area.Left+16);
        Top=Math.Round(bottom?area.Bottom-h-8:area.Top+8);
        if(!IsVisible)Show();
        if(entering && SystemParameters.ClientAreaAnimation){
            ui.RenderTransformOrigin=new Point(.5,bottom?1:0);
            var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(.91,1,TimeSpan.FromMilliseconds(185)){EasingFunction=ease});
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(.8,1,TimeSpan.FromMilliseconds(185)){EasingFunction=ease});
        }
        if(t>=nextMotion || ended || job.Waiting){nextMotion=t+.046;ui.tick=SystemParameters.ClientAreaAnimation?t:0;ui.InvalidateVisual();}
    }
    [STAThread] public static int Main(string[] args){
        if(args.Length>0 && args[0]=="--test")return Checks.Run();
        bool first;
        using(var gate=new Mutex(true,@"Local\KettuPulse.Desktop.v1",out first)){
            if(!first)return 0;
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var pulse=new Pulse();
            try{app.Run();}finally{pulse.Cleanup();gate.ReleaseMutex();}
        }
        return 0;
    }
}
