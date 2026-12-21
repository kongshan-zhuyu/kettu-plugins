using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Options = PluginControl.Options;
using System.Windows.Threading;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

// Never use a remote session id to look up a local title. Keep only the selected
// titles in memory and discard them on collapse, failure or a change of source.
sealed partial class SessionTitles {
    internal static readonly string IndexPath=Path.Combine(Path.GetDirectoryName(MonitorState.PathName),"sessions.json");
    static readonly string BotsRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Kettu","bots");
    static readonly Regex BotWorkspace=new Regex(@"\A"+Regex.Escape(BotsRoot)+
        @"\\(bot-[a-z0-9_-]+)\\workspace\\?\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static readonly string Preference=Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KettuPulse","show-titles.txt");
    readonly Dictionary<string,string> names=new Dictionary<string,string>(StringComparer.Ordinal);
    readonly Dictionary<string,string> botIds=new Dictionary<string,string>(StringComparer.Ordinal);
    HashSet<string> requested=new HashSet<string>();
    long stamp=-1;
    double nextCheck;
    internal static bool Enabled(string path){
        try{return new FileInfo(path).Length<=8 && File.ReadAllText(path)=="on";}
        catch(IOException){return false;}
        catch(UnauthorizedAccessException){return false;}
    }
    internal static void Save(string path,bool enabled){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path,enabled?"on":"off");
    }
    internal void Clear(){
        names.Clear();botIds.Clear();requested.Clear();stamp=-1;nextCheck=0;
    }
    internal string Get(Job j){
        string title;
        return j.hostId=="local" && !String.IsNullOrEmpty(j.sessionId) &&
            names.TryGetValue(j.sessionId,out title)?title:null;
    }
    static string ReadBotName(string botId){
        const int limit=256*1024;
        if(botId.Length>64)return null;
        try{
            string directory=Path.Combine(BotsRoot,botId);
            string file=Path.Combine(directory,"bot.json");
            if((File.GetAttributes(BotsRoot)&FileAttributes.ReparsePoint)!=0 ||
                (File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0 ||
                (File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return null;
            using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                if(stream.Length>limit)return null;
                using(var reader=new StreamReader(stream,new System.Text.UTF8Encoding(false,true))){
                    var json=new JavaScriptSerializer{MaxJsonLength=limit,RecursionLimit=32};
                    var bot=json.DeserializeObject(reader.ReadToEnd()) as Dictionary<string,object>;
                    object id,name;
                    if(bot==null || !bot.TryGetValue("id",out id) ||
                        !String.Equals(id as string,botId,StringComparison.OrdinalIgnoreCase) ||
                        !bot.TryGetValue("name",out name))return null;
                    return Clean(name as string);
                }
            }
        }catch(Exception e){
            if(e is OutOfMemoryException)throw;
            return null;
        }
    }
    // A rename can change bot.json without touching sessions.json.
    void RefreshBotNames(){
        foreach(var group in botIds.GroupBy(pair=>pair.Value,StringComparer.OrdinalIgnoreCase)){
            string name=ReadBotName(group.Key)??"Bot 对话";
            foreach(var pair in group)names[pair.Key]=name;
        }
    }
    internal void Update(string file,double t,Job main,Job[] others){
        if(t<nextCheck && requested.Count>0 && requested.SetEquals(LocalIds(main,others)))return;
        var ids=new HashSet<string>(LocalIds(main,others));
        if(ids.Count==0){Clear();return;}
        nextCheck=t+1;
        try{
            long changed=File.GetLastWriteTimeUtc(file).Ticks;
            if(stamp==changed && requested.SetEquals(ids)){RefreshBotNames();return;}
            names.Clear();botIds.Clear();requested=ids;stamp=-1;
            const int limit=4*1024*1024;
            using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                if(stream.Length>limit)return;
                using(var reader=new StreamReader(stream,new System.Text.UTF8Encoding(false,true))){
                    var json=new JavaScriptSerializer{MaxJsonLength=limit,RecursionLimit=64};
                    var root=json.DeserializeObject(reader.ReadToEnd()) as Dictionary<string,object>;
                    object version,rows;
                    if(root==null || !root.TryGetValue("version",out version) || !Object.Equals(version,1) ||
                        !root.TryGetValue("sessions",out rows) || !(rows is object[]))return;
                    var seen=new HashSet<string>();
                    foreach(var item in (object[])rows){
                        var row=item as Dictionary<string,object>;
                        object key,value;
                        if(row==null || !row.TryGetValue("id",out key) || !ids.Contains(key as string))continue;
                        string id=(string)key;
                        if(!seen.Add(id)){names.Remove(id);botIds.Remove(id);continue;}
                        // Bot sessions reuse their workspace and can retain an earlier topic.
                        if(row.TryGetValue("projectPath",out value) && value is string){
                            var match=BotWorkspace.Match(((string)value).Replace('/',Path.DirectorySeparatorChar));
                            if(match.Success){botIds.Add(id,match.Groups[1].Value);continue;}
                        }
                        if(row.TryGetValue("title",out value)){
                            var title=Clean(value as string);
                            if(title!=null)names.Add(id,title);
                        }
                    }
                    stamp=changed;
                }
            }
            RefreshBotNames();
        }catch(Exception e){
            if(e is OutOfMemoryException)throw;
            names.Clear();botIds.Clear();stamp=-1;
        }
    }
    static IEnumerable<string> LocalIds(Job main,Job[] others){
        if(main.hostId=="local" && !String.IsNullOrEmpty(main.sessionId))yield return main.sessionId;
        foreach(var j in others)
            if(j.hostId=="local" && !String.IsNullOrEmpty(j.sessionId))yield return j.sessionId;
    }
}

class MonitorState {
    // JavaScriptSerializer otherwise coerces strings and fractional numbers into counters.
    static bool CounterTypes(Dictionary<string,object> record){
        if(record==null)return false;
        object value;
        return record.TryGetValue("running",out value) && value is int &&
            record.TryGetValue("waiting",out value) && value is int &&
            record.TryGetValue("unread",out value) && value is int;
    }
    internal static Snapshot Parse(string text){
        var json=new JavaScriptSerializer();
        var root=json.DeserializeObject(text) as Dictionary<string,object>;
        object summary,hosts;
        if(root==null || !root.TryGetValue("summary",out summary) ||
            !CounterTypes(summary as Dictionary<string,object>) ||
            !root.TryGetValue("hosts",out hosts) || !(hosts is object[]))return null;
        foreach(var item in (object[])hosts){
            var host=item as Dictionary<string,object>;
            object online;
            if(!CounterTypes(host) || !host.TryGetValue("online",out online) || !(online is bool))return null;
        }
        // Optional data must not fabricate a timestamp or a zero-step plan through coercion.
        object sessions;
        if(root.TryGetValue("activeSessions",out sessions) && sessions is object[]){
            foreach(var item in (object[])sessions){
                var row=item as Dictionary<string,object>;
                object value;
                if(row==null)continue;
                if(row.TryGetValue("startedAt",out value) && !(value is long || value is int))row.Remove("startedAt");
                if(!row.TryGetValue("plan",out value))continue;
                var plan=value as Dictionary<string,object>;
                if(plan==null || !plan.TryGetValue("done",out value) || !(value is int) ||
                    !plan.TryGetValue("total",out value) || !(value is int))row.Remove("plan");
            }
        }
        var snap=json.ConvertToType<Snapshot>(root);
        return snap!=null && snap.Valid?snap:null;
    }
    public static readonly string PathName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Kettu","state","island-snapshot.json");
    public static Snapshot Read(){
        using(var file=new FileStream(PathName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            if(file.Length>2097152)return null;
            using(var reader=new StreamReader(file)){
                return Parse(reader.ReadToEnd());
            }
        }
    }
    public Snapshot current;
    public Job[] jobs=new Job[0];
    // Workflow requests can contribute to summary.waiting without a session row.
    public int Waiting {get{return current==null?0:current.summary.waiting;}}
    public int Running {get;private set;}
    Job[] rows=new Job[0];
    internal Job[] gone=new Job[0];
    public int Finished {get{return gone.Length;}}
    public double expandUntil;
    Job settledTurn;
    long settledAt,resumedAt;
    bool waitAnnounced;
    PulseBridge.DecisionReceipt receipt;
    internal void AfterDecision(long nowMs,PulseBridge.DecisionReceipt decision=null){
        receipt=decision;
        resumedAt=0;
        waitAnnounced=false;
        expandUntil=0;
        // v1 cards have no session key. Only quiet one unambiguous local turn,
        // never infer an owner when multiple local sessions are present.
        var local=jobs.Where(j=>j.hostId=="local").Take(2).ToArray();
        settledTurn=local.Length==1?local[0]:null;
        settledAt=nowMs;
    }
    public void Apply(Options o){
        if(!o.NotifyWaiting)expandUntil=0;
        if(!o.NotifyEnd && Finished>0)gone=new Job[0];
    }
    // The first row is already shown by the capsule. Only-alerts can hide all active rows.
    internal Job[] OtherRows(bool ended){
        return ended?gone.Skip(1).ToArray():rows.Skip(1).Concat(gone).ToArray();
    }

    // True means one audible alert for this transition, never replay a saved snapshot at startup.
    public bool Next(Snapshot s,double t,Options o,long? observedAt=null){
        if(s==null || !s.Valid)return false;
        Apply(o);
        long now=observedAt??DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var previous=jobs.ToDictionary(x=>x.Key);
        foreach(var row in s.activeSessions){
            // v1 can reuse the turn start when the request time is unavailable.
            Job old;
            if(row.status=="waiting" && row.Since(now).HasValue && previous.TryGetValue(row.Key,out old)
                && old.startedAt==row.startedAt){
                if(!old.Waiting)row.observedWaitingAt=now;
                else if(old.waitingKind==row.waitingKind)row.observedWaitingAt=old.observedWaitingAt;
            }
        }
        var order=jobs.Select((x,i)=>new {x.Key,i}).ToDictionary(p=>p.Key,p=>p.i);
        var active=s.activeSessions.OrderByDescending(x=>x.Waiting)
            .ThenBy(x=>x.Waiting?(x.Since(now)??Int64.MaxValue):0)
            .ThenBy(x=>order.ContainsKey(x.Key)?order[x.Key]:Int32.MaxValue).ToArray();
        var keys=new HashSet<string>(active.Select(x=>x.Key));
        Func<Job,bool> missing=x=>s.Online(x) && !keys.Contains(x.Key);
        gone=gone.Where(x=>x.endUntil>t && s.Online(x)).ToArray();
        // Keep numbers across priority changes and avoid reusing one on an end banner.
        var numbers=jobs.Concat(gone).ToDictionary(x=>x.Key,x=>x.Number);
        var used=new HashSet<int>(numbers.Values);
        gone=gone.Where(x=>!keys.Contains(x.Key)).ToArray();
        int next=1;
        foreach(var row in active){
            if(numbers.TryGetValue(row.Key,out row.Number))continue;
            while(used.Contains(next))next++;
            row.Number=next++;
        }
        int waitingRows=active.Count(x=>x.Waiting);
        int extra=s.summary.waiting-waitingRows;
        // A fallback timestamp can change on each update without a new request.
        Job late=null,fresh=null;
        if(settledTurn!=null){
            var row=active.FirstOrDefault(x=>x.Key==settledTurn.Key);
            long confirmed=receipt==null?0:receipt.ConfirmedAt;
            if(row==null || row.startedAt!=settledTurn.startedAt){
                if(row!=null && row.NeedsAuthorization && row.startedAt>settledAt)fresh=row;
                settledTurn=null;
                receipt=null;
            }else if(row.NeedsAuthorization && row.waitingKind=="permission"){
                // Confirmed frames are classified by creation time even after a long
                // polling gap. Without an acknowledgement, bound silence by wall time.
                long cutoff=resumedAt>0?resumedAt:Math.Max(settledAt+4000,confirmed);
                bool stale=confirmed>0?s.updatedAt<=cutoff:now<=settledAt+5000;
                // A suppressed waiting row is not an announcement. A subsequent
                // real wait can therefore alert even without an intervening poll.
                if(stale)late=row;
                else if(!waitAnnounced){fresh=row;waitAnnounced=true;}
                if(confirmed==0 && !stale){settledTurn=null;receipt=null;}
            }else{
                waitAnnounced=false;
                if(!row.Waiting && row.status=="running" && confirmed>0 && s.updatedAt>confirmed)
                    resumedAt=Math.Max(resumedAt,s.updatedAt);
            }
        }
        bool ask=o.NotifyWaiting && (extra>Waiting-jobs.Count(x=>x.Waiting) || active.Any(x=>x!=late && x.Waiting &&
            (x==fresh || !previous.ContainsKey(x.Key) || !previous[x.Key].Waiting || previous[x.Key].waitingKind!=x.waitingKind)));
        if(ask)expandUntil=t+o.CollapseSeconds;
        if(s.summary.waiting==0)expandUntil=0;

        var ended=o.NotifyEnd ? jobs.Where(missing).Select(x=>x.EndNotice(t,o.CollapseSeconds)).ToArray() : new Job[0];
        if(ended.Length>0)gone=ended.Concat(gone).ToArray();
        bool play=current!=null && o.Sound && (ask || ended.Length>0);
        current=s;
        jobs=active;
        Running=active.Length-waitingRows;
        rows=active;
        if(extra>0){
            var pending=new Job{status="waiting",hostId="",waitingKind="summary",Requests=extra};
            rows=active.Take(waitingRows).Concat(new[]{pending}).Concat(active.Skip(waitingRows)).ToArray();
        }
        return play;
    }

    public Job Pick(double t,bool onlyAlerts,Options o,out bool ended){
        ended=false;
        if(current==null || !current.hosts.Any(h=>h.online==true))return null;
        Apply(o);
        if(gone.Any(x=>x.endUntil<=t))gone=gone.Where(x=>x.endUntil>t).ToArray();
        if(rows.Length>0 && (!onlyAlerts || (o.NotifyWaiting && Waiting>0)))return rows[0];
        if(Finished>0){ended=true;return gone[0];}
        if(onlyAlerts)return null;
        return o.HideIdle ? null : new Job{status="idle",hostId="local"};
    }
}

// Work entirely in physical screen coordinates. A Viewbox maps the design to the HWND.
static class Desktop {
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds {
        public int left,top,right,bottom;
        public Drawing.Rectangle Rect {get{return Drawing.Rectangle.FromLTRB(left,top,right,bottom);}}
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Info { public int size; public Bounds screen,work; public int flags; }
    [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("shcore.dll")] internal static extern int GetProcessDpiAwareness(IntPtr process,out int awareness);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Drawing.Point p,int fallback);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd,int fallback);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor,ref Info info);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int kind,out uint x,out uint y);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds rect);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,int flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int n);
    public static void Initialize(){
        AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
    }
    internal struct Display {
        public Drawing.Rectangle screen,work;
        public double dpi;
        public bool fullscreen;
    }
    static bool Read(IntPtr monitor,out Display d){
        d=new Display();
        var info=new Info{size=Marshal.SizeOf(typeof(Info))};
        if(monitor==IntPtr.Zero || !GetMonitorInfo(monitor,ref info))return false;
        d.screen=info.screen.Rect;
        d.work=info.work.Rect;
        uint x,y;
        d.dpi=GetDpiForMonitor(monitor,0,out x,out y)==0 && x>0?x:96;
        return d.work.Width>0 && d.work.Height>0;
    }
    public static bool Covers(Drawing.Rectangle screen,Drawing.Rectangle window,string type){
        return type!="Progman" && type!="WorkerW" && type!="Shell_TrayWnd" &&
            type!="Shell_SecondaryTrayWnd" && window.Contains(screen);
    }
    public static Display At(Drawing.Point point){
        Display display;
        if(!Read(MonitorFromPoint(point,0),out display))Read(MonitorFromPoint(Drawing.Point.Empty,1),out display);
        return display;
    }
    public static Display Target(string mode){
        var foreground=GetForegroundWindow();
        Display display;
        if(mode!="foreground" || !Read(MonitorFromWindow(foreground,0),out display))
            display=At(mode=="cursor"?Forms.Cursor.Position:Drawing.Point.Empty);
        Bounds rect;
        if(foreground!=IntPtr.Zero && GetWindowRect(foreground,out rect)){
            var name=new System.Text.StringBuilder(128);
            GetClassName(foreground,name,name.Capacity);
            display.fullscreen=Covers(display.screen,rect.Rect,name.ToString());
        }
        return display;
    }
    public static Drawing.Rectangle Layout(Display display,double width,double height,double scale,
                                            string align,bool bottom,bool notch,bool minimal=false){
        var a=display.work;
        double units=display.dpi/96;
        double ratio=Math.Min(units*scale,Math.Min(a.Width/width,a.Height/height));
        int w=(int)Math.Round(width*ratio),h=(int)Math.Round(height*ratio);
        // Keep physical window width even so centered placement avoids 0.5px jitter.
        if(w>0 && w<a.Width)w=(w+1)&~1;
        int mx=Math.Min(a.Width-w,(int)Math.Round(16*units));
        int my=Math.Min(a.Height-h,minimal?2:(int)Math.Round(8*units));
        int x=align=="right"?a.Right-w-mx:align=="left"?a.Left+mx:a.Left+(a.Width-w)/2;
        return new Drawing.Rectangle(x,bottom?a.Bottom-h-my:a.Top+(notch && !minimal?0:my),w,h);
    }
    public static Drawing.Rectangle Actual(IntPtr hwnd){
        Bounds r;
        return GetWindowRect(hwnd,out r)?r.Rect:Drawing.Rectangle.Empty;
    }
    public static void Place(IntPtr hwnd,Drawing.Rectangle r){
        if(Actual(hwnd)!=r)SetWindowPos(hwnd,IntPtr.Zero,r.X,r.Y,r.Width,r.Height,0x14); // NOACTIVATE | NOZORDER
    }
}

static class Login {
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run", Name="KettuPulse";
    static string Command {get{return "\""+Forms.Application.ExecutablePath+"\"";}}
    internal static bool? Match(object stored,string command){
        if(stored==null)return false;
        if(String.Equals(stored as string,command,StringComparison.OrdinalIgnoreCase))return true;
        return null;
    }
    public static bool? Read(){
        try{
            using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Key))
                return Match(key==null?null:key.GetValue(Name,null,Microsoft.Win32.RegistryValueOptions.DoNotExpandEnvironmentNames),Command);
        }catch(Exception){return null;}
    }
    public static void Toggle(){
        try{
            using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Key)){
                bool? active=Match(key.GetValue(Name,null,Microsoft.Win32.RegistryValueOptions.DoNotExpandEnvironmentNames),Command);
                if(active==true)key.DeleteValue(Name);
                else if(active==false)key.SetValue(Name,Command,Microsoft.Win32.RegistryValueKind.String);
                else throw new InvalidOperationException();
            }
        }catch(Exception){
            Forms.MessageBox.Show("无法更改当前用户的登录启动项，请检查权限或同名项目。","Kettu Pulse");
        }
    }
}

partial class Pulse : Window {
    internal enum OpenerMode { None, Hover, Pinned, Request }
    internal const double HoverDwellSec=0.18, HoverLeaveGraceSec=0.40, MaxHoverSpeedPxMs=1.2;
    internal const int WS_EX_TRANSPARENT=0x00000020, WS_EX_TOOLWINDOW=0x00000080, WS_EX_NOACTIVATE=0x08000000;
    const int VK_LBUTTON=0x01, VK_RBUTTON=0x02, VK_ESCAPE=0x1B;
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
    [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Drawing.Point pt);
    readonly System.Windows.Controls.Grid root=new System.Windows.Controls.Grid();
    readonly Capsule ui=new Capsule();
    readonly ScaleTransform scale=new ScaleTransform();
    readonly TranslateTransform shift=new TranslateTransform();
    readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
    readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
    MonitorState state=new MonitorState();
    readonly PluginControl control;
    readonly Action<double> pollSnapshot;
    readonly string titleIndex, titlePreference;
    readonly Forms.ToolStripMenuItem alertsItem, bottomItem, positionItem, demoItem, listItem, pinItem, dodgeItem, loginItem, titlesItem;
    PluginControl.Options options;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly DispatcherTimer timer=new DispatcherTimer();
    double nextRead, nextProcess, demoUntil, listUntil, dodgeUntil, missingSince=-1, lastTickTime;
    double dwellSince=-1, outsideSince=-1, lastCursorMs=-1, smoothedSpeed, inlineWhisperUntil;
    Drawing.Point lastCursorPos;
    long stamp=-1;
    bool alive, onlyAlerts, bottom, pointerInside, interactiveFocused;
    bool lastLeftDown, lastRightDown, lastEscDown, warmZone;
    string position, downZone;
    readonly System.Windows.Controls.ToolTip waitTip=new System.Windows.Controls.ToolTip{
        Content="仅打开 Kettu，请在主窗口找到对应会话处理。不会自动授权。",
        Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,
        IsHitTestVisible=false,Focusable=false,StaysOpen=true
    };
    void UpdateWaitTip(){
        if(!ui.hoverPoint.HasValue || menu.Visible || approvalOpen || ui.WaitActionAt(ui.hoverPoint.Value)==null){
            waitTip.IsOpen=false;
            return;
        }
        double ox,oy;
        CardOffset(out ox,out oy);
        var wr=ui.WaitActionRect(ui.HitRowIndex(ui.hoverPoint.Value));
        wr.Offset(ox,oy);
        waitTip.PlacementTarget=ui;
        waitTip.PlacementRectangle=wr;
        waitTip.IsOpen=true;
    }
    IntPtr hwnd;
    internal bool hover, explicitPinned, requireLeaveBeforeHover, mousePassThrough;
    internal OpenerMode openerMode;
    internal ToastNotice activeToast;
    internal readonly List<ToastNotice> toastQueue=new List<ToastNotice>();
    static readonly Job[] Empty=new Job[0];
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
    public Pulse() : this(PluginControl.Installed(),null,SessionTitles.IndexPath,SessionTitles.Preference) {}
    Pulse(PluginControl plugin, Action<double> testPoll,string indexPath,string preferencePath){
        control=plugin;
        pollSnapshot=testPoll??Poll;
        titleIndex=indexPath;
        titlePreference=preferencePath;
        Title="Kettu Pulse";ShowInTaskbar=false;WindowStyle=WindowStyle.None;
        AllowsTransparency=true;Background=Brushes.Transparent;Topmost=true;ShowActivated=false;Focusable=false;
        UseLayoutRounding=true;SnapsToDevicePixels=true;
        TextOptions.SetTextRenderingMode(this,TextRenderingMode.ClearType);
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
        ResizeMode=ResizeMode.NoResize;SizeToContent=SizeToContent.Manual;Width=228;Height=Capsule.CompactHeight;
        InitApprovalHost();
        ui.HorizontalAlignment=HorizontalAlignment.Left;
        ui.VerticalAlignment=VerticalAlignment.Top;
        root.HorizontalAlignment=HorizontalAlignment.Left;
        root.VerticalAlignment=VerticalAlignment.Top;
        root.Width=228;
        root.Height=Capsule.CompactHeight;
        root.Children.Add(ui);
        root.Children.Add(approvalHost);
        Content=new System.Windows.Controls.Viewbox{Child=root,Stretch=Stretch.Uniform};
        var xform=new TransformGroup();xform.Children.Add(scale);xform.Children.Add(shift);
        root.RenderTransform=xform;
        SourceInitialized+=delegate{
            hwnd=new WindowInteropHelper(this).Handle;
            ApplyWindowExStyle();
        };
        info=Item("Kettu Pulse",null);
        Item("打开 Kettu",OpenApp);
        Item("设置向导",delegate{ShowSetup(false);});
        review=Item("查看命令审批（暂无待审批）",OpenApprovalFromMenu);
        bridgeStatusItem=Item("连接状态：仅快照",null);
        copyUrlItem=Item("复制本机连接地址（自动认证）",CopyEndpointUrl);
        var pair=Item("生成旧版手动配对密钥…",Pair);
        var unpair=Item("移除本机配对…",Unpair);
        menu.Opening+=delegate{
            ReleaseAllCapture();
            copyUrlItem.Enabled=pair.Enabled=unpair.Enabled=options!=null;
            review.Enabled=options!=null;
            int pending=PendingApprovalCount();
            review.Text=pending>0?"查看命令审批（"+pending+" 待处理）":"查看命令审批（暂无待审批）";
            pinItem.Enabled=options!=null && !approvalOpen;
            pinItem.Checked=explicitPinned;
            bridgeStatusItem.Text="连接状态："+ConnectionStatus();
            copyUrlItem.Text=isUnpairedState?"启用自动认证并复制本机地址…":"复制本机连接地址（自动认证）";
        };
        menu.Closed+=delegate{
            outsideSince=-1;
        };
        listItem=Item("展开当前会话",delegate{
            if(options==null)return;
            demoUntil=0;dodgeUntil=0;outsideSince=-1;
            listUntil=Now+options.CollapseSeconds;
            ui.selectedIndex=-1;
            if(tray.Visible)Refresh();
        });
        pinItem=Item("固定展开",TogglePin);
        dodgeItem=Item("临时避让（10 秒）",delegate{
            if(options==null)return;
            DodgeNow(Now,10.0);
        });
        menu.Items.Add(new Forms.ToolStripSeparator());
        alertsItem=Item("仅在待处理或结束时显示",delegate{onlyAlerts=!onlyAlerts;});
        alertsItem.CheckOnClick=true;
        bottomItem=Item("靠屏幕底部显示",delegate{bottom=!bottom;});
        bottomItem.CheckOnClick=true;
        titlesItem=Item("展开时显示本机会话标题",ToggleTitles);
        titlesItem.Checked=SessionTitles.Enabled(titlePreference);
        InitAppearance(testPoll==null?Path.Combine(Path.GetDirectoryName(titlePreference),"appearance.txt"):preferencePath+".appearance");
        positionItem=Item("切换位置   中 → 右 → 左",delegate{position=position=="center"?"right":position=="right"?"left":"center";});
        demoItem=Item("演示通知（9 秒）",delegate{demoUntil=Now+9;dodgeUntil=0;});
        menu.Items.Add(new Forms.ToolStripSeparator());
        Item("绑定社区来源…",BindMarket);
        Item("解绑社区来源",UnbindMarket);
        loginItem=Item("登录时启动（当前用户）",Login.Toggle);
        Item("问题反馈与建议",OpenFeedback);
        Item("退出 Kettu Pulse",delegate{Application.Current.Shutdown();});
        menu.Opening+=delegate{
            var login=Login.Read();
            loginItem.Enabled=login.HasValue;
            loginItem.Checked=login==true;
            loginItem.Text=login.HasValue?"登录时启动（当前用户）":"登录启动项不可用或路径不同";
        };
        if(testPoll!=null)return;
        ui.canvasMode=true;
        tray.Icon=IconForTray();tray.Text="Kettu Pulse";tray.ContextMenuStrip=menu;tray.Visible=true;
        tray.DoubleClick+=delegate{OpenApp();};
        System.Windows.Input.MouseEventHandler updatePointer=(sender,e)=>{
            var pt=ToCardPoint(e.GetPosition(ui));
            ui.UpdateHoverRow(pt);
            UpdateWaitTip();
            bool clickable=ui.HitApprovalButton(pt) ||
                ui.HitOpenKettu(pt) || ui.HitRowIndex(pt)>=0 || ui.HitMoreRow(pt);
            Cursor=clickable?System.Windows.Input.Cursors.Hand:System.Windows.Input.Cursors.Arrow;
            ui.InvalidateVisual();
        };
        MouseEnter+=updatePointer;
        MouseMove+=updatePointer;
        MouseLeave+=delegate{
            ui.UpdateHoverRow(null);
            waitTip.IsOpen=false;
            downZone=null;
            Cursor=System.Windows.Input.Cursors.Arrow;
            ui.InvalidateVisual();
        };
        LostMouseCapture+=delegate{downZone=null;};
        MouseLeftButtonDown+=(sender,e)=>{
            if(e.Handled || (!ui.expanded && !approvalOpen))return;
            var pt=ToCardPoint(e.GetPosition(ui));
            if(ui.HitApprovalButton(pt))downZone="approval";
            else if(ui.HitOpenKettu(pt))downZone="open";
            else if(approvalOpen)downZone=null;
            else if(ui.HitMoreRow(pt))downZone="more";
            else{
                string wait=ui.WaitActionAt(pt);
                int idx=ui.HitRowIndex(pt);
                if(e.ClickCount==2 && wait==null && idx>=0){
                    downZone=null;
                    e.Handled=true;
                    CollapseToCompact(Now);
                    OpenApp();
                    return;
                }
                downZone=wait??ui.RowIdentity(idx);
            }
        };
        MouseLeftButtonUp+=(sender,e)=>{
            string zone=downZone;
            downZone=null;
            if(e.Handled || zone==null)return;
            var pt=ToCardPoint(e.GetPosition(ui));
            if(zone=="approval" && ui.HitApprovalButton(pt)){ToggleApproval();return;}
            if(zone=="open" && ui.HitOpenKettu(pt)){CloseApproval(false);CollapseToCompact(Now);OpenApp();return;}
            if(approvalOpen)return;
            if(zone=="more" && ui.HitMoreRow(pt)){CollapseToCompact(Now);OpenApp();return;}
            if(zone==ui.WaitActionAt(pt)){
                waitTip.IsOpen=false;
                OpenApp();
                return;
            }
            SelectSessionRow(zone,pt);
        };
        PreviewKeyDown+=(sender,e)=>{if(HandleKey(e.Key))e.Handled=true;};
        Deactivated+=delegate{
            ReleaseAllCapture();
            if(explicitPinned && !approvalOpen && !menu.Visible)CollapseToCompact(Now);
        };
        MouseRightButtonUp+=delegate{
            if(ui.expanded || approvalOpen)menu.Show(Forms.Cursor.Position);
        };
        bool firstRun=ShouldOfferSetup(AuthDataDir);
        timer.Interval=TimeSpan.FromMilliseconds(50);timer.Tick+=delegate{Refresh();};timer.Start();Refresh();
        if(firstRun)Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
            if(!approvalOpen && (options==null || !options.LocalEndpoint))ShowSetup(true);
        }));
    }
    internal void ApplyWindowExStyle(){
        if(hwnd==IntPtr.Zero)return;
        int ex=GetWindowLong(hwnd,-20);
        int want=(ex & ~(WS_EX_TRANSPARENT|WS_EX_NOACTIVATE))|WS_EX_TOOLWINDOW;
        bool pass=mousePassThrough && !approvalOpen && !interactiveFocused;
        if(pass)want|=WS_EX_TRANSPARENT|WS_EX_NOACTIVATE;
        else if(!interactiveFocused)want|=WS_EX_NOACTIVATE;
        if(want!=ex)SetWindowLong(hwnd,-20,want);
    }
    internal void SetMousePassThrough(bool enable){
        if(approvalOpen)enable=false;
        if(mousePassThrough==enable && hwnd!=IntPtr.Zero){
            int cur=GetWindowLong(hwnd,-20);
            bool has=(cur & WS_EX_TRANSPARENT)!=0;
            if(has==(enable && !interactiveFocused))return;
        }
        mousePassThrough=enable;
        ApplyWindowExStyle();
    }
    internal void ReleaseAllCapture(){
        waitTip.IsOpen=false;
        downZone=null;
        CancelPressed();
        try{
            var captured=System.Windows.Input.Mouse.Captured as DependencyObject;
            if(captured!=null && Window.GetWindow(captured)==this)System.Windows.Input.Mouse.Capture(null);
        }catch{}
    }
    internal void SetInteractiveFocus(bool enable){
        if(approvalOpen)enable=false;
        if(interactiveFocused==enable)return;
        interactiveFocused=enable;
        Focusable=enable;
        if(enable)mousePassThrough=false;
        ApplyWindowExStyle();
    }
    internal void TogglePin(){
        if(options==null || approvalOpen)return;
        if(explicitPinned){
            CollapseToCompact(Now,false);
            return;
        }
        demoUntil=0;dodgeUntil=0;outsideSince=-1;activeToast=null;toastQueue.Clear();
        explicitPinned=true;
        openerMode=OpenerMode.Pinned;
        hover=false;listUntil=0;
        SetMousePassThrough(false);
        SetInteractiveFocus(true);
        if(tray.Visible){Refresh();try{Activate();Focus();}catch{}}
    }
    internal void DodgeNow(double t,double durationSec){
        if(approvalOpen)return;
        explicitPinned=false;
        hover=false;listUntil=0;outsideSince=-1;dwellSince=-1;
        demoUntil=0;
        openerMode=OpenerMode.None;
        ui.selectedIndex=-1;
        activeToast=null;toastQueue.Clear();
        dodgeUntil=t+durationSec;
        requireLeaveBeforeHover=true;
        ReleaseAllCapture();
        SetInteractiveFocus(false);
        SetMousePassThrough(true);
        if(tray.Visible)Refresh();
    }
    internal void CollapseToCompact(double t,bool clearRequireLeave=false){
        explicitPinned=false;
        hover=false;listUntil=0;outsideSince=-1;dwellSince=-1;
        openerMode=OpenerMode.None;
        ui.selectedIndex=-1;
        ui.UpdateHoverRow(null);
        demoUntil=state.expandUntil=0;
        requireLeaveBeforeHover=!clearRequireLeave;
        ReleaseAllCapture();
        SetInteractiveFocus(false);
        if(!approvalOpen)SetMousePassThrough(true);
        if(tray.Visible)Refresh();
    }
    internal bool SelectSessionRow(string pressed,Point pt){
        if(approvalOpen || pressed==null || ui.HitPinButton(pt) || ui.HitOpenKettu(pt))return false;
        int idx=ui.HitRowIndex(pt);
        if(idx<0 || pressed!=ui.RowIdentity(idx) || ui.WaitActionAt(pt)!=null)return false;
        ui.selectedIndex=idx;
        outsideSince=-1;
        if(!explicitPinned && !ui.demo){
            hover=true;openerMode=OpenerMode.Hover;listUntil=0;
        }
        ui.InvalidateVisual();
        return true;
    }
    internal bool HandleKey(System.Windows.Input.Key key){
        if(approvalOpen){
            if(key==System.Windows.Input.Key.Escape)ReleaseAllCapture();
            // Keyboard must never approve or deny a permission request.
            if(key==System.Windows.Input.Key.Enter || key==System.Windows.Input.Key.Space)return true;
            if(key==System.Windows.Input.Key.Escape && PendingApprovalCount()==0){CloseApproval(false);return true;}
            return false;
        }
        if(!ui.expanded)return false;
        if(key==System.Windows.Input.Key.Escape){CollapseToCompact(Now,false);return true;}
        int vis=ui.VisibleRowCount;
        if(vis<=0)return false;
        if(key==System.Windows.Input.Key.Down){
            ui.selectedIndex=(ui.selectedIndex+1)%vis;
            ui.InvalidateVisual();return true;
        }
        if(key==System.Windows.Input.Key.Up){
            ui.selectedIndex=ui.selectedIndex<=0?vis-1:ui.selectedIndex-1;
            ui.InvalidateVisual();return true;
        }
        if(key==System.Windows.Input.Key.Enter && ui.selectedIndex>=0){
            CollapseToCompact(Now);
            if(tray.Visible)OpenApp();
            return true;
        }

        return false;
    }
    Drawing.Rectangle minimalBounds;
    internal void StepHover(double t,Drawing.Point cursor,double cursorMs,Drawing.Rectangle bounds,bool buttonsDown=false,bool outsideClick=false,bool menuOpen=false){
        if(bounds.Width<=0 || bounds.Height<=0)return;
        if(ui.MinimalBar)minimalBounds=bounds;
        bool inside=bounds.Contains(cursor);
        // Layered windows exclude zero-alpha pixels from native hit testing.
        if(inside && IsVisible && !mousePassThrough)inside=WindowFromPoint(cursor)==hwnd;
        if(lastCursorMs>=0){
            double dt=Math.Max(1.0,cursorMs-lastCursorMs);
            double dist=Math.Sqrt(Math.Pow(cursor.X-lastCursorPos.X,2)+Math.Pow(cursor.Y-lastCursorPos.Y,2));
            // A stationary pointer has already stopped, regardless of its entry speed.
            smoothedSpeed=dist==0?0:smoothedSpeed*0.55+(dist/dt)*0.45;
        }else smoothedSpeed=0;
        lastCursorPos=cursor;lastCursorMs=cursorMs;

        if(outsideClick && !inside && !menuOpen){
            pointerInside=false;
            ReleaseAllCapture();
            if(approvalOpen){
                if(PendingApprovalCount()==0)CloseApproval(false);
            }else if(ui.expanded || explicitPinned || hover || listUntil>t){
                CollapseToCompact(t,true);
            }
            return;
        }
        if(menuOpen){
            outsideSince=-1;dwellSince=-1;
            return;
        }

        // Keep dwell across the small gap created when the detail card moves inward.
        // This only affects hover timing. Outside clicks above have already dismissed it.
        if(hover && ui.expanded && !approvalOpen && ui.appearance.Mode==PulseMode.Minimal &&
            (bottom?cursor.Y>=bounds.Bottom:cursor.Y<bounds.Top) && minimalBounds.Contains(cursor))inside=true;
        if(inside){
            pointerInside=true;
            if(!requireLeaveBeforeHover && ui.expanded && !approvalOpen && !explicitPinned && !ui.demo && options!=null && options.HoverExpand && listUntil>t && !onlyAlerts){
                hover=true;
                openerMode=OpenerMode.Hover;
                listUntil=0;
            }
            outsideSince=-1;

            if(activeToast!=null)activeToast.Paused=!requireLeaveBeforeHover;
            if(requireLeaveBeforeHover || t<dodgeUntil || buttonsDown){
                dwellSince=-1;
                return;
            }
            if(!hover && !explicitPinned && !ui.demo && !approvalOpen && options!=null && options.HoverExpand && !ui.IsGrown){
                if(smoothedSpeed>MaxHoverSpeedPxMs || dwellSince<0){
                    dwellSince=t;
                }else if(t-dwellSince>=HoverDwellSec){
                    hover=true;openerMode=OpenerMode.Hover;dwellSince=-1;
                }
            }
        }else{
            pointerInside=false;
            dwellSince=-1;
            requireLeaveBeforeHover=false;
            if(activeToast!=null)activeToast.Paused=false;
            bool emptyDrawer=approvalOpen && PendingApprovalCount()==0;
            if(emptyDrawer || (!approvalOpen && !explicitPinned && (hover || (ui.expanded && t>=listUntil && t>=demoUntil)))){
                if(outsideSince<0)outsideSince=t;
                if(t-outsideSince>=HoverLeaveGraceSec){
                    if(emptyDrawer)CloseApproval(false);
                    else CollapseToCompact(t,true);
                }
            }else{
                outsideSince=-1;
            }
        }
    }
    internal void EnqueueToast(string id,string sessionId,string kind,string title,string body,double t){
        if(String.IsNullOrEmpty(kind))kind="done";
        // When already expanded or approving, do not interrupt with a popup — show quiet inline whisper.
        if(ui.expanded || approvalOpen){
            ui.inlineWhisperKind=kind;
            string prefix=kind=="error"?"出错":kind=="limit"?"额度预警":kind=="done"?"完成":"结束";
            ui.inlineWhisperText=String.IsNullOrEmpty(title)?prefix:prefix+" · "+title;
            inlineWhisperUntil=t+3.5;
            return;
        }
        var item=new ToastNotice{
            Id=id??Guid.NewGuid().ToString("N"),
            SessionId=sessionId??"",
            Kind=kind,
            Title=title??"",
            Body=body??"",
            Priority=ToastNotice.PriorityOf(kind),
            Started=t,
            DurationMs=ToastNotice.DurationOf(kind),
            RemainingMs=ToastNotice.DurationOf(kind),
            Paused=pointerInside
        };
        if(!String.IsNullOrEmpty(item.SessionId)){
            if(activeToast!=null && activeToast.SessionId==item.SessionId){
                activeToast=item;return;
            }
            toastQueue.RemoveAll(q=>q.SessionId==item.SessionId);
        }
        if(activeToast==null){activeToast=item;return;}
        if(item.Priority>activeToast.Priority){
            toastQueue.Add(activeToast);
            toastQueue.Sort((a,b)=>b.Priority.CompareTo(a.Priority));
            activeToast=item;
        }else{
            toastQueue.Add(item);
            toastQueue.Sort((a,b)=>b.Priority.CompareTo(a.Priority));
        }
    }
    internal void TickToasts(double t,double dtMs){
        if(inlineWhisperUntil>0 && t>=inlineWhisperUntil){
            inlineWhisperUntil=0;ui.inlineWhisperKind=ui.inlineWhisperText=null;
        }
        if(activeToast==null)return;
        if(ui.expanded || approvalOpen){
            activeToast=null;toastQueue.Clear();return;
        }
        if(activeToast.Paused)return;
        activeToast.RemainingMs-=dtMs;
        if(activeToast.RemainingMs<=0){
            if(toastQueue.Count>0){
                activeToast=toastQueue[0];toastQueue.RemoveAt(0);
                activeToast.Paused=pointerInside;
            }else activeToast=null;
        }
    }
    static bool ConfirmSource(string message){
        return Forms.MessageBox.Show(message,"Kettu Pulse",Forms.MessageBoxButtons.YesNo,
            Forms.MessageBoxIcon.Question,Forms.MessageBoxDefaultButton.Button2)==Forms.DialogResult.Yes;
    }
    void BindMarket(){
        using(var form=new Forms.Form()){
            form.Text="Kettu Pulse · 绑定社区来源";
            form.AutoScaleMode=Forms.AutoScaleMode.Font;
            form.FormBorderStyle=Forms.FormBorderStyle.FixedDialog;
            form.StartPosition=Forms.FormStartPosition.CenterScreen;
            form.MaximizeBox=form.MinimizeBox=false;
            form.ClientSize=new Drawing.Size(550,176);
            var prompt=new Forms.Label{Left=16,Top=15,Width=520,Height=68,
                Text="请仅从下方作者发布页复制以 kettu: 开头的完整绑定行。\r\n"+
                    "github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v"+PluginControl.Version+
                    "\r\n没有绑定行时请等待发布。GitHub 和本地安装无需绑定。"};
            var input=new Forms.TextBox{Left=16,Top=84,Width=518,Height=35,Multiline=true,MaxLength=512};
            var check=new Forms.Button{Left=318,Top=132,Width=104,Height=30,Text="核对来源"};
            var cancel=new Forms.Button{Left=430,Top=132,Width=104,Height=30,Text="取消",DialogResult=Forms.DialogResult.Cancel};
            form.Controls.AddRange(new Forms.Control[]{prompt,input,check,cancel});
            form.CancelButton=cancel;
            form.ActiveControl=input;
            check.Click+=delegate{
                bool cancelled=false;
                bool saved=control.Bind(input.Text.Trim(),line=>{
                    cancelled=!ConfirmSource("与已启用的社区安装匹配。请再次核对作者发布页。\r\n\r\n"+
                        line+"\r\n\r\n确认信任此来源并替换本机绑定？");
                    return !cancelled;
                });
                if(cancelled)return;
                if(!saved){
                    Forms.MessageBox.Show(form,"绑定失败。请检查绑定行、是否仅安装并启用了匹配版本，以及本地写入权限。","Kettu Pulse");
                    return;
                }
                SyncPlugin(Now);
                form.Close();
            };
            form.ShowDialog();
        }
    }
    void ToggleTitles(){
        if(!SetTitles(!titlesItem.Checked))
            Forms.MessageBox.Show("无法保存偏好。下次启动前请检查标题显示设置。","Kettu Pulse");
    }
    bool SetTitles(bool enable){
        // Clear the visible titles even if saving fails and a modal warning opens.
        titlesItem.Checked=false;
        if(bridge!=null)bridge.Configure(false,false,false,false);
        if(approvalOpen && approvalHadCards)ExpireApproval();
        else if(approvalOpen)SyncApprovalPanel();
        ui.titles.Clear();ui.InvalidateVisual();
        try{
            SessionTitles.Save(titlePreference,enable);
            titlesItem.Checked=enable;
            return true;
        }catch(IOException){return false;}
        catch(UnauthorizedAccessException){return false;}
    }
    void UnbindMarket(){
        if(!ConfirmSource("删除本机社区绑定？社区安装将暂停显示，Kettu 中的设置会保留。"))return;
        if(!control.Unbind())Forms.MessageBox.Show("解绑失败，请检查绑定文件权限。","Kettu Pulse");
        SyncPlugin(Now);
    }
    public void Cleanup(){
        StopMorph(false);
        if(setup!=null)setup.Close();
        Disconnect();timer.Stop();tray.Visible=false;var icon=tray.Icon;tray.Dispose();if(icon!=null)icon.Dispose();menu.Dispose();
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
    static void OpenFeedback(){
        const string url="https://github.com/kongshan-zhuyu/kettu-plugins/issues/new/choose";
        try{
            var browser=Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
            if(browser!=null)browser.Dispose();
        }catch(Exception){
            ShowFeedbackUrl(url);
        }
    }
    static void ShowFeedbackUrl(string url){
        using(var form=new Forms.Form()){
            form.Text="Kettu Pulse · 问题反馈与建议";
            form.AutoScaleMode=Forms.AutoScaleMode.Font;
            form.FormBorderStyle=Forms.FormBorderStyle.FixedDialog;
            form.StartPosition=Forms.FormStartPosition.CenterScreen;
            form.MaximizeBox=form.MinimizeBox=false;
            form.ClientSize=new Drawing.Size(550,120);
            var prompt=new Forms.Label{Left=16,Top=16,AutoSize=true,
                Text="无法打开默认浏览器。请复制下方网址，在浏览器中手动打开。"};
            var address=new Forms.TextBox{Left=16,Top=42,Width=518,ReadOnly=true,Text=url};
            var close=new Forms.Button{Left=430,Top=76,Width=104,Height=30,Text="关闭",DialogResult=Forms.DialogResult.OK};
            form.Controls.AddRange(new Forms.Control[]{prompt,address,close});
            form.AcceptButton=form.CancelButton=close;
            form.ActiveControl=address;
            address.SelectAll();
            form.ShowDialog();
        }
    }
    void OpenApp(){
        IntPtr h;string path;
        if(!FindApp(out h,out path))return;
        if(h!=IntPtr.Zero){
            if(IsIconic(h))ShowWindowAsync(h,9);
            SetForegroundWindow(h);
        } else if(path!=null && File.Exists(path)){
            try{Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
            catch(System.ComponentModel.Win32Exception){info.Text="请手动打开 Kettu";}
        }
    }
    void Poll(double t){
        if(t>=nextProcess){
            nextProcess=t+3;
            IntPtr h;string path;alive=FindApp(out h,out path);
            if(!alive){state=new MonitorState();stamp=-1;}
        }
        if(!alive){info.Text="Kettu Pulse   ·   等待 Kettu 启动";return;}
        try{
            long now=File.GetLastWriteTimeUtc(MonitorState.PathName).Ticks;
            if(now==stamp && state.current!=null){missingSince=-1;return;}
            var s=MonitorState.Read();
            if(s==null)throw new InvalidDataException();
            bool sound=state.Next(s,t,options);
            stamp=now;missingSince=-1;
            if(sound && !(options.HideFullscreen && Desktop.Target(options.Monitor).fullscreen))
                System.Media.SystemSounds.Asterisk.Play();
            info.Text=String.Format("Kettu   ·   {0} 运行   {1} 待处理   {2} 未读",state.Running,state.Waiting,s.summary.unread);
        }catch(Exception e){
            if(e is OutOfMemoryException)throw;
            if(missingSince<0)missingSince=t;
            if(t-missingSince>5){state=new MonitorState();stamp=-1;info.Text="Kettu Pulse   ·   等待有效状态";}
        }
    }
    internal static Job Demo(int stage){
        return new Job{agentId="codex",sessionId="sample",model="gpt-5.2",hostId="local",
            status=stage==1?"waiting":"running",waitingKind=stage==1?"permission":null,
            phase="edit",startedAt=1000000,plan=new Plan{done=stage==2?5:3,total=5}};
    }
    internal static Job[] DemoOthers(){
        return new[]{
            new Job{agentId="claude",model="claude-sonnet-4",hostId="paired",sessionId="second",
                status="running",phase="read",startedAt=1035000,plan=new Plan{done=2,total=6}},
            new Job{agentId="codex",model="gpt-5.2",hostId="local",sessionId="third",status="running",
                phase="think",startedAt=1100000}
        };
    }
    void ResetMonitor(){
        StopMorph(false);
        if(IsVisible)Hide();
        CloseApproval(false);
        ReleaseAllCapture();
        SetInteractiveFocus(false);
        SetMousePassThrough(true);
        state=new MonitorState();
        ui.titles.Clear();
        ui.job=ui.recent=ui.toastJob=null;
        ui.others=Empty;
        ui.page=0;ui.selectedIndex=-1;
        ui.active=ui.waiting=ui.unread=ui.removed=ui.approvalCount=ui.toastQueued=0;
        ui.demo=ui.expanded=ui.approvalOpen=ui.bridgeLive=ui.explicitPinned=ui.dwellActive=explicitPinned=hover=pointerInside=requireLeaveBeforeHover=warmZone=false;
        ui.UpdateHoverRow(null);
        ui.bridgeStatus=ui.inlineWhisperKind=ui.inlineWhisperText=null;
        ui.activeToast=activeToast=null;toastQueue.Clear();
        openerMode=OpenerMode.None;
        ui.InvalidateVisual();
        alive=false;stamp=-1;missingSince=-1;dwellSince=-1;outsideSince=-1;lastCursorMs=-1;smoothedSpeed=0;
        demoUntil=listUntil=dodgeUntil=nextProcess=inlineWhisperUntil=0;
        position="center";
    }
    void SyncPlugin(double t){
        var current=control.Read();
        ApplyAppearance(current);
        bool enabled=current!=null;
        alertsItem.Enabled=bottomItem.Enabled=positionItem.Enabled=demoItem.Enabled=listItem.Enabled=pinItem.Enabled=dodgeItem.Enabled=enabled;
        if(!enabled){
            Disconnect();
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
        if(fresh || options.Align!=current.Align)position=current.Align;
        options=current;
        state.Apply(options);
        pollSnapshot(t);
        if(tray.Visible)UpdateBridge();
        listItem.Enabled=CanExpand;
        if(!listItem.Enabled)listUntil=0;
    }
    bool CanExpand {get{return state.jobs.Length>0 || state.Waiting>0 || state.Finished>0;}}
    // The same presentation logic is driven by the offline suite with synthetic data.
    bool Present(double t,bool fullscreen){
        if(options==null || (options.HideFullscreen && fullscreen)){if(approvalOpen)CloseApproval(false);ReleaseAllCapture();SetInteractiveFocus(false);SetMousePassThrough(true);ui.titles.Clear();return false;}
        bool dodged=!approvalOpen && t<dodgeUntil;
        bool manual=!dodged && t<listUntil && CanExpand;
        bool ended;
        bool inspecting=explicitPinned || (hover && ui.selectedIndex>=0);
        Job job=state.Pick(t,onlyAlerts && !manual && !inspecting,options,out ended);
        if(state.Waiting>0 || approvalOpen || PendingApprovalCount()>0)demoUntil=0;
        bool demo=!dodged && t<demoUntil;
        if(demo){
            int stage=demoUntil-t>6?0:demoUntil-t>3?1:2;
            job=Demo(stage);ended=stage==2;
            job.Number=1;
            if(ended)job=job.EndNotice(t,3);
        }
        if(job==null && (approvalOpen || activeToast!=null))job=new Job{status="idle",hostId="local"};
        if(job==null){ReleaseAllCapture();SetInteractiveFocus(false);SetMousePassThrough(true);ui.titles.Clear();return false;}
        bool pinned=explicitPinned && !demo && !approvalOpen && !dodged;
        bool showToast=activeToast!=null && (ui.appearance.Mode==PulseMode.Minimal ||
            activeToast.Kind=="done" || activeToast.Kind=="ended");
        bool expand=approvalOpen || pinned || demo || manual || (!dodged && !showToast && (options.HoverExpand || inspecting) && hover)
            || (!dodged && job.Waiting && t<state.expandUntil);
        if(!expand && ui.expanded && pointerInside){
            requireLeaveBeforeHover=true;
            dwellSince=-1;
        }
        if(!expand && openerMode==OpenerMode.Pinned){explicitPinned=false;openerMode=OpenerMode.None;SetInteractiveFocus(false);}
        ui.bandBottom=bottom;ui.options=options;ui.notch=!bottom && options.Style=="notch";
        ui.job=job;ui.demo=demo;ui.removed=demo?(ended?1:0):state.Finished;
        ui.recent=demo?null:state.gone.FirstOrDefault();
        ui.waiting=ended?0:demo?(job.Waiting?1:0):state.Waiting;
        ui.active=ended?0:demo?3-ui.waiting:state.Running;
        ui.unread=demo || state.current==null?0:state.current.summary.unread;
        ui.expanded=expand;
        ui.explicitPinned=pinned;
        ui.approvalOpen=approvalOpen && expand && !demo;
        ui.approvalCount=PendingApprovalCount();
        ui.bridgeLive=bridge!=null && bridge.IsLive;
        ui.bridgeStatus=ConnectionStatus();
        ui.activeToast=!expand && !ui.approvalOpen && !demo && !dodged?activeToast:null;
        ui.toastJob=ui.activeToast!=null && !String.IsNullOrEmpty(ui.activeToast.SessionId)?
            state.jobs.Concat(state.gone).FirstOrDefault(j=>j.hostId=="local" && j.sessionId==ui.activeToast.SessionId):null;
        ui.dwellActive=dwellSince>=0 && !expand && !ui.approvalOpen && !ui.IsGrown;
        ui.revealToast=hover;
        ui.toastQueued=toastQueue.Count;
        // Native OS click-through when compact or non-interactive toast; interactive when expanded or approving!
        SetMousePassThrough(!ui.approvalOpen && !expand);
        if(!expand && !ui.approvalOpen)ReleaseAllCapture();
        if(ui.approvalOpen)SyncApprovalPanel();
        else if(approvalHost!=null && approvalHost.Visibility!=Visibility.Collapsed)approvalHost.Visibility=Visibility.Collapsed;
        ui.others=Empty;
        if(expand && options.ShowSessions){
            if(!demo)ui.others=state.OtherRows(ended);
            else if(!ended){
                ui.others=DemoOthers();
                for(int i=0;i<ui.others.Length;i++)ui.others[i].Number=i+2;
            }
        }
        if((expand || (dwellSince>=0 && !ui.approvalOpen)) && !demo && titlesItem.Checked){
            if(expand)ui.titles.Update(titleIndex,t,job,ui.others);
            else if(state.jobs.Length>0)ui.titles.Update(titleIndex,t,state.jobs[0],state.jobs.Skip(1).ToArray());
        }else ui.titles.Clear();
        ui.ReconcileSelection();
        if(waitTip.IsOpen)UpdateWaitTip();
        if(downZone!=null && downZone.StartsWith("wait:",StringComparison.Ordinal) &&
            (!ui.hoverPoint.HasValue || ui.WaitActionAt(ui.hoverPoint.Value)!=downZone))downZone=null;
        ui.now=demo?1124000:DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        ui.keyboardFocus=IsKeyboardFocusWithin;
        ui.tick=ui.Animate?t:0;
        ui.morphAlign=position;
        ui.morphBottom=bottom;
        double cw=ui.CardWidth,ch=ui.CardHeight;
        if(!ui.canvasMode && !ui.morphing){
            ui.Width=cw;ui.Height=ch;
            root.Width=cw;root.Height=ch;
        }
        Opacity=dodged?Math.Min(options.Opacity/100.0,0.36):options.Opacity/100.0;
        ui.InvalidateVisual();
        return true;
    }
    const double CanvasW=432, CanvasH=492;
    bool morphHooked, lastPlacedBottom, lastPlacedNotch;
    double morphStart, morphDuration, morphStartW, morphStartH, morphStartR;
    double morphEnvW, morphEnvH, morphTargetR, lastStaticW, lastStaticH, lastStaticR, lastPlacedScale=-1;
    string lastPlacedAlign;
    Drawing.Rectangle lastPlacedWork;
    Desktop.Display lastDisplay;
    void CardOffset(out double ox,out double oy){
        if(!ui.canvasMode){ox=0;oy=0;return;}
        double tw=ui.morphing?ui.morphTargetW:ui.CardWidth;
        double th=ui.morphing?ui.morphTargetH:ui.CardHeight;
        ox=Capsule.AlignOffsetX(root.Width,tw,position);
        oy=bottom?Math.Max(0,root.Height-th):0;
    }
    Point ToCardPoint(Point raw){
        double ox,oy;
        CardOffset(out ox,out oy);
        return new Point(raw.X-ox,raw.Y-oy);
    }
    void SyncApprovalMargin(double targetW,double targetH){
        if(approvalHost==null)return;
        double ox=ui.canvasMode?Capsule.AlignOffsetX(root.Width,targetW,position):0;
        double oy=ui.canvasMode && bottom?Math.Max(0,root.Height-targetH):0;
        approvalHost.HorizontalAlignment=HorizontalAlignment.Left;
        approvalHost.VerticalAlignment=VerticalAlignment.Top;
        approvalHost.Margin=new Thickness(ox+16,oy+Capsule.ApprovalHeader+10,0,0);
    }
    void EnsureCanvasPlaced(Desktop.Display display){
        double units=display.dpi/96.0;
        double maxH=Math.Max(160,Math.Floor(display.work.Height/(units*Math.Max(0.5,options.Scale))));
        double ch=Math.Min(CanvasH,maxH);
        double cw=Math.Min(CanvasW,Math.Max(228,Math.Floor(display.work.Width/(units*Math.Max(0.5,options.Scale)))));
        bool notchTop=!bottom && ui.notch;
        bool needPlace=lastPlacedWork!=display.work || lastPlacedAlign!=position ||
            lastPlacedBottom!=bottom || lastPlacedNotch!=notchTop ||
            Math.Abs(lastPlacedScale-options.Scale)>0.001 ||
            Math.Abs(root.Width-cw)>=1 || Math.Abs(root.Height-ch)>=1;
        if(!needPlace)return;
        ui.Width=cw;ui.Height=ch;
        root.Width=cw;root.Height=ch;
        var r=Desktop.Layout(display,cw,ch,options.Scale,position,bottom,notchTop,false);
        if(hwnd==IntPtr.Zero)new WindowInteropHelper(this).EnsureHandle();
        Desktop.Place(hwnd,r);
        lastPlacedWork=display.work;lastPlacedAlign=position;
        lastPlacedBottom=bottom;lastPlacedNotch=notchTop;lastPlacedScale=options.Scale;
    }
    static double SmoothStep(double edge0,double edge1,double x){
        if(edge1<=edge0)return x>=edge1?1:0;
        double t=Math.Max(0,Math.Min(1,(x-edge0)/(edge1-edge0)));
        return t*t*(3-2*t);
    }
    static double EaseExpand(double u){
        if(u<=0)return 0;if(u>=1)return 1;
        // Normalized exponential ease-out approximating Dynamic Island spring settle.
        double k=1.0-Math.Pow(2.0,-8.5);
        return (1.0-Math.Pow(2.0,-8.5*u))/k;
    }
    static double EaseCollapse(double u){
        if(u<=0)return 0;if(u>=1)return 1;
        return 1.0-Math.Pow(1.0-u,3.6);
    }
    void PositionSize(Desktop.Display display,double w,double h){
        var r=Desktop.Layout(display,w,h,options.Scale,position,bottom,ui.notch,ui.MinimalBar);
        if(hwnd==IntPtr.Zero)new WindowInteropHelper(this).EnsureHandle();
        Desktop.Place(hwnd,r);
    }
    Drawing.Rectangle ActiveHoverRect(Desktop.Display display){
        if(!ui.canvasMode && !ui.morphing)return Desktop.Actual(hwnd);
        double w=ui.morphing?ui.morphCurW:(ui.MinimalBar?Capsule.CompactWidth:ui.CardWidth);
        double h=ui.morphing?ui.morphCurH:(ui.MinimalBar?Capsule.CompactHeight:ui.CardHeight);
        var winRect=Desktop.Actual(hwnd);
        if(winRect.Width<=0 || root.Width<=0 || root.Height<=0)return winRect;
        double sx=winRect.Width/root.Width;
        double sy=winRect.Height/root.Height;
        double ox=Capsule.AlignOffsetX(root.Width,w,position);
        double oy=bottom?Math.Max(0,root.Height-h):0;
        return new Drawing.Rectangle(
            winRect.Left+(int)Math.Round(ox*sx),
            winRect.Top+(int)Math.Round(oy*sy),
            Math.Max(1,(int)Math.Round(w*sx)),
            Math.Max(1,(int)Math.Round(h*sy)));
    }
    ImageSource CaptureGhost(double w,double h){
        try{
            if(!IsVisible || w<40 || h<16 || ui.job==null && !ui.IsGrown && !ui.approvalOpen)return null;
            double dpi=VisualTreeHelper.GetDpi(ui).PixelsPerDip;
            double sc=Math.Max(1.0,Math.Min(2.0,dpi));
            int pw=Math.Max(1,(int)Math.Ceiling(w*sc));
            int ph=Math.Max(1,(int)Math.Ceiling(h*sc));
            var dv=new DrawingVisual();
            using(var dc=dv.RenderOpen()){
                ui.RenderCard(dc,w,h);
                if(ui.approvalOpen && !ui.morphing && approvalHost!=null &&
                    approvalHost.Visibility==Visibility.Visible &&
                    approvalHost.ActualWidth>1 && approvalHost.ActualHeight>1){
                    var vb=new VisualBrush(approvalHost){
                        Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top
                    };
                    dc.DrawRectangle(vb,null,new Rect(16,Capsule.ApprovalHeader+10,
                        approvalHost.ActualWidth,approvalHost.ActualHeight));
                }
            }
            var rtb=new System.Windows.Media.Imaging.RenderTargetBitmap(pw,ph,96*sc,96*sc,PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }catch{return null;}
    }
    void StopMorph(bool applyFinal){
        if(morphHooked){
            CompositionTarget.Rendering-=OnMorphFrame;
            morphHooked=false;
        }
        bool wasMorphing=ui.morphing;
        ui.morphing=false;
        ui.morphGhost=null;
        ui.morphGhostAlpha=0;
        ui.morphTargetAlpha=1;
        ui.morphSlideY=0;
        if(approvalHost!=null){
            approvalHost.Opacity=1;
            approvalHost.RenderTransform=null;
            SyncApprovalMargin(ui.CardWidth,ui.CardHeight);
        }
        if(applyFinal && options!=null){
            double cw=ui.CardWidth,ch=ui.CardHeight;
            lastStaticW=cw;lastStaticH=ch;lastStaticR=ui.TargetRadius;
            if(!ui.canvasMode){
                ui.Width=cw;ui.Height=ch;
                root.Width=cw;root.Height=ch;
                if(wasMorphing && IsVisible && lastDisplay.work.Width>0)Position(lastDisplay);
            }
            ui.InvalidateVisual();
        }
    }
    void StartMorph(Desktop.Display display,double fromW,double fromH,double fromR,ImageSource ghost){
        double toW=ui.CardWidth,toH=ui.CardHeight,toR=ui.TargetRadius;
        if(Math.Abs(fromW-toW)<1 && Math.Abs(fromH-toH)<1){
            StopMorph(true);
            return;
        }
        bool expanding=(toW*toH)>=(fromW*fromH);
        morphStartW=fromW;morphStartH=fromH;morphStartR=fromR;
        ui.morphTargetW=toW;ui.morphTargetH=toH;morphTargetR=toR;
        ui.morphCurW=fromW;ui.morphCurH=fromH;ui.morphCurR=fromR;
        ui.morphExpanding=expanding;
        ui.morphBottom=bottom;
        ui.morphAlign=position;
        ui.morphGhost=ghost;
        ui.morphGhostW=fromW;ui.morphGhostH=fromH;
        ui.morphGhostAlpha=ghost!=null?1:0;
        ui.morphTargetAlpha=ghost!=null?0:0.25;
        ui.morphSlideY=expanding?(bottom?-6:6):0;
        ui.morphing=true;
        morphStart=Now;
        morphDuration=expanding?0.26:0.21;
        lastDisplay=display;
        if(!ui.canvasMode){
            morphEnvW=Math.Max(fromW,toW);
            morphEnvH=Math.Max(fromH,toH);
            ui.Width=morphEnvW;ui.Height=morphEnvH;
            root.Width=morphEnvW;root.Height=morphEnvH;
            PositionSize(display,morphEnvW,morphEnvH);
        }
        if(approvalHost!=null && approvalHost.Visibility==Visibility.Visible){
            SyncApprovalMargin(toW,toH);
            approvalHost.Opacity=0;
            approvalHost.RenderTransform=new TranslateTransform(0,bottom?-5:5);
        }
        if(!morphHooked){
            CompositionTarget.Rendering+=OnMorphFrame;
            morphHooked=true;
        }
        ui.InvalidateVisual();
    }
    internal void ApplyMorphProgress(double u){
        if(u<0)u=0;if(u>1)u=1;
        double ev=ui.morphExpanding?EaseExpand(u):EaseCollapse(u);
        ui.morphCurW=morphStartW+(ui.morphTargetW-morphStartW)*ev;
        ui.morphCurH=morphStartH+(ui.morphTargetH-morphStartH)*ev;
        ui.morphCurR=morphStartR+(morphTargetR-morphStartR)*ev;
        bool hasGhost=ui.morphGhost!=null;
        double minTarget=hasGhost?0:0.25;
        if(ui.morphExpanding){
            ui.morphGhostAlpha=hasGhost?Math.Max(0,1.0-u/0.24):0;
            ui.morphTargetAlpha=Math.Max(minTarget,SmoothStep(0.08,0.48,u));
            ui.morphSlideY=(bottom?-6:6)*(1.0-ev);
        }else{
            ui.morphGhostAlpha=hasGhost?Math.Max(0,1.0-u/0.34):0;
            ui.morphTargetAlpha=Math.Max(minTarget,SmoothStep(0.24,0.68,u));
            ui.morphSlideY=0;
        }
        if(approvalHost!=null && approvalHost.Visibility==Visibility.Visible){
            approvalHost.Opacity=ui.morphExpanding?SmoothStep(0.20,0.60,u):ui.morphTargetAlpha;
            var tt=approvalHost.RenderTransform as TranslateTransform;
            if(tt!=null)tt.Y=ui.morphSlideY;
        }
    }
    void OnMorphFrame(object sender,EventArgs e){
        if(!ui.morphing || !IsVisible || options==null || !ui.Animate){
            StopMorph(true);
            return;
        }
        double u=(Now-morphStart)/morphDuration;
        if(u>=1.0){
            StopMorph(true);
            return;
        }
        ApplyMorphProgress(u);
        ui.InvalidateVisual();
    }
    void Position(Desktop.Display display){
        var r=Desktop.Layout(display,ui.CardWidth,ui.CardHeight,options.Scale,position,bottom,ui.notch,ui.MinimalBar);
        if(hwnd==IntPtr.Zero)new WindowInteropHelper(this).EnsureHandle();
        Desktop.Place(hwnd,r);
    }
    void DrainBridgeNotices(double t){
        if(bridge==null)return;
        foreach(var n in bridge.DrainNotices()){
            string title=n.title;
            // "done" also includes cancellations. Require a matching local turn outcome.
            string kind=n.kind;
            if(kind=="done"){
                var row=String.IsNullOrEmpty(n.sessionId)?null:bridge.Find(new Job{hostId="local",sessionId=n.sessionId});
                if(row==null || row.at!=n.at || row.outcome!="end_turn")kind="ended";
            }
            string body=Capsule.LocalizeOutcome(n.body,kind);
            if(String.IsNullOrEmpty(title) && !String.IsNullOrEmpty(n.sessionId)){
                var match=state.jobs.Concat(state.gone).FirstOrDefault(j=>j.hostId=="local" && j.sessionId==n.sessionId);
                title=match!=null?ui.Heading(match):(kind=="error"?"会话出错":kind=="done"?"本轮已完成":"本轮结束");
            }
            EnqueueToast(n.id,n.sessionId,kind,title,body,t);
        }
    }
    bool refreshing;
    void Refresh(){
        if(refreshing)return;
        refreshing=true;
        try{RefreshFrame();if(setup!=null)UpdateSetup();}finally{refreshing=false;}
    }
    void RefreshFrame(){
        double t=Now;
        double dtMs=lastTickTime>0?Math.Min(250,(t-lastTickTime)*1000.0):50;
        lastTickTime=t;
        if(t>=nextRead){nextRead=t+.65;SyncPlugin(t);}
        if(options==null){timer.Interval=TimeSpan.FromMilliseconds(750);return;}
        if(bridge!=null){
            CheckAutoOpenApprovals();
            DrainBridgeNotices(t);
            int pending=PendingApprovalCount();
            string status="Kettu Pulse · "+(pending>0?"待审批 "+pending+" · "+ConnectionStatus():ConnectionStatus());
            if(status.Length>63)status=status.Substring(0,63);
            if(tray.Text!=status)tray.Text=status;
        }
        if(IsVisible && hwnd!=IntPtr.Zero){
            bool lDown=(GetAsyncKeyState(VK_LBUTTON)&0x8000)!=0;
            bool rDown=(GetAsyncKeyState(VK_RBUTTON)&0x8000)!=0;
            bool escDown=(GetAsyncKeyState(VK_ESCAPE)&0x8000)!=0;
            bool outsideClick=(lDown && !lastLeftDown) || (rDown && !lastRightDown);
            bool escPressed=escDown && !lastEscDown;
            lastLeftDown=lDown;lastRightDown=rDown;lastEscDown=escDown;
            if(escPressed && !menu.Visible){
                ReleaseAllCapture();
                if(approvalOpen && PendingApprovalCount()==0)CloseApproval(false);
                else if((ui.expanded || hover) && !approvalOpen)CollapseToCompact(t,false);
            }
            StepHover(t,Forms.Cursor.Position,clock.ElapsedMilliseconds,ActiveHoverRect(lastDisplay.work.Width>0?lastDisplay:Desktop.Target(options.Monitor)),lDown || rDown,outsideClick,menu.Visible);
        }else{
            lastLeftDown=lastRightDown=lastEscDown=false;
        }
        TickToasts(t,dtMs);
        bool wasExpanded=ui.expanded;
        bool wasGrown=ui.IsGrown;
        bool wasApproval=ui.approvalOpen;
        bool wasMinimal=ui.MinimalBar;
        bool wasVisible=IsVisible;
        double prevW=ui.morphing?ui.morphCurW:(lastStaticW>0?lastStaticW:ui.CardWidth);
        double prevH=ui.morphing?ui.morphCurH:(lastStaticH>0?lastStaticH:ui.CardHeight);
        double prevR=ui.morphing?ui.morphCurR:(lastStaticR>0?lastStaticR:ui.TargetRadius);
        ImageSource ghost=null;
        var display=Desktop.Target(options.Monitor);
        lastDisplay=display;
        // Only snapshot the outgoing visual when a size/mode transition is about to fire (zero steady-state cost!).
        bool willAnimate=wasVisible && ui.Animate && !wasMinimal;
        bool wantToast=activeToast!=null && (ui.appearance.Mode==PulseMode.Minimal ||
            activeToast.Kind=="done" || activeToast.Kind=="ended");
        bool expectExpanded=approvalOpen || (explicitPinned && !approvalOpen && t>=dodgeUntil) ||
            (t<demoUntil && t>=dodgeUntil) || (t<listUntil && CanExpand && t>=dodgeUntil) ||
            (!wantToast && hover && t>=dodgeUntil) || (state.Waiting>0 && t<state.expandUntil && t>=dodgeUntil);
        bool expectGrown=!expectExpanded && !approvalOpen && activeToast!=null &&
            (hover || (ui.appearance.Mode!=PulseMode.Minimal && activeToast.Kind!="done" && activeToast.Kind!="ended"));
        bool likelyModeChange=expectExpanded!=wasExpanded || expectGrown!=wasGrown || approvalOpen!=wasApproval;
        if(willAnimate && likelyModeChange)ghost=CaptureGhost(prevW,prevH);
        if(display.work.Width<=0 || !Present(t,display.fullscreen)){
            StopMorph(false);
            // A card first seen while hidden must still surface once the monitor is available.
            if(bridge!=null && bridge.PendingCount>0)autoShownTokens.Clear();
            if(approvalOpen)CloseApproval(false);
            if(bridge!=null)bridge.Configure(true,titlesItem.Checked,false,options.Preview);
            if(IsVisible)Hide();
            hover=pointerInside=explicitPinned=requireLeaveBeforeHover=false;dwellSince=-1;outsideSince=-1;openerMode=OpenerMode.None;
            ReleaseAllCapture();
            SetInteractiveFocus(false);
            SetMousePassThrough(true);
            ui.job=ui.recent=ui.toastJob=null;ui.others=Empty;ui.expanded=false;ui.dwellActive=false;ui.selectedIndex=-1;ui.activeToast=null;ui.UpdateHoverRow(null);
            warmZone=false;
            timer.Interval=TimeSpan.FromMilliseconds(300);
            return;
        }
        double units=display.dpi/96.0;
        var cur=Forms.Cursor.Position;
        double edgeDist=bottom?Math.Abs(display.work.Bottom-cur.Y):Math.Abs(cur.Y-display.work.Top);
        bool inMonitorX=cur.X>=display.work.Left && cur.X<=display.work.Right;
        double enterPx=160*units, exitPx=200*units;
        warmZone=inMonitorX && (warmZone?edgeDist<=exitPx:edgeDist<=enterPx);
        var sig=ui.Signal;
        bool movingSignal=ui.Animate && (sig==PulseSignal.Working || sig==PulseSignal.Thinking || sig==PulseSignal.Reply || sig==PulseSignal.Waiting);
        if(ui.expanded || ui.IsGrown || ui.approvalOpen || dwellSince>=0 || pointerInside || ui.activeToast!=null){
            timer.Interval=TimeSpan.FromMilliseconds(movingSignal || ui.IsGrown || ui.activeToast!=null || dwellSince>=0?33:120);
        }else if(warmZone || movingSignal){
            timer.Interval=TimeSpan.FromMilliseconds(33);
        }else{
            timer.Interval=TimeSpan.FromMilliseconds(180);
        }
        if(bridge!=null){
            bridge.Configure(true,titlesItem.Checked,(ui.expanded || ui.approvalOpen) && !ui.demo,options.Preview);
            bridge.VisibleRows(ui);
        }
        bool modeChanged=!wasVisible || ui.expanded!=wasExpanded || ui.IsGrown!=wasGrown || ui.approvalOpen!=wasApproval;
        if(ui.canvasMode){
            EnsureCanvasPlaced(display);
            SyncApprovalMargin(ui.CardWidth,ui.CardHeight);
        }
        if(!wasVisible){
            StopMorph(false);
            if(!ui.canvasMode)Position(display);
            double opacity=Opacity;
            Opacity=0;
            Show();
            if(ui.canvasMode)EnsureCanvasPlaced(display);
            else Position(display);
            Opacity=opacity;
            lastStaticW=ui.CardWidth;lastStaticH=ui.CardHeight;lastStaticR=ui.TargetRadius;
            return;
        }
        if(scale.HasAnimatedProperties){
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,null);
            shift.BeginAnimation(TranslateTransform.YProperty,null);
        }
        if(!ui.Animate || ui.MinimalBar){
            StopMorph(false);
            if(!ui.canvasMode){
                ui.Width=ui.CardWidth;ui.Height=ui.CardHeight;
                root.Width=ui.CardWidth;root.Height=ui.CardHeight;
                Position(display);
            }
            lastStaticW=ui.CardWidth;lastStaticH=ui.CardHeight;lastStaticR=ui.TargetRadius;
            return;
        }
        if(modeChanged || (Math.Abs(lastStaticW-ui.CardWidth)>=1 || Math.Abs(lastStaticH-ui.CardHeight)>=1) && !ui.morphing){
            if(wasMinimal){
                // Expanding out of the 2px minimal band: start cleanly from compact pill width.
                prevW=Capsule.CompactWidth;prevH=16;prevR=10;ghost=null;
            }
            StartMorph(display,prevW,prevH,prevR,ghost);
            return;
        }
        if(ui.morphing){
            // Target size changed mid-flight (e.g. live snapshot row added/removed): retarget smoothly.
            if(Math.Abs(ui.morphTargetW-ui.CardWidth)>=1 || Math.Abs(ui.morphTargetH-ui.CardHeight)>=1){
                StartMorph(display,ui.morphCurW,ui.morphCurH,ui.morphCurR,null);
            }
            return;
        }
        if(!ui.canvasMode)Position(display);
        lastStaticW=ui.CardWidth;lastStaticH=ui.CardHeight;lastStaticR=ui.TargetRadius;
    }
    [STAThread] public static int Main(string[] args){
        Desktop.Initialize();
        if(args.Length>0 && args[0]=="--test")return Checks.Run(args.Length>1?args[1]:null);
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
