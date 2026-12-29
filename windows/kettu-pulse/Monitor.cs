using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

sealed class PulseMenuColors : Forms.ProfessionalColorTable {
    internal static readonly Drawing.Color Surface=Drawing.Color.FromArgb(18,20,26);
    internal static readonly Drawing.Color Text=Drawing.Color.FromArgb(231,234,240);
    static readonly Drawing.Color Line=Drawing.Color.FromArgb(56,60,70);
    static readonly Drawing.Color Hover=Drawing.Color.FromArgb(43,48,60);
    public override Drawing.Color ToolStripDropDownBackground {get{return Surface;}}
    public override Drawing.Color ImageMarginGradientBegin {get{return Surface;}}
    public override Drawing.Color ImageMarginGradientMiddle {get{return Surface;}}
    public override Drawing.Color ImageMarginGradientEnd {get{return Surface;}}
    public override Drawing.Color MenuItemSelected {get{return Hover;}}
    public override Drawing.Color MenuItemBorder {get{return Hover;}}
    public override Drawing.Color MenuBorder {get{return Line;}}
    public override Drawing.Color SeparatorDark {get{return Line;}}
    public override Drawing.Color SeparatorLight {get{return Line;}}
    public override Drawing.Color CheckBackground {get{return Hover;}}
    public override Drawing.Color CheckSelectedBackground {get{return Hover;}}
    public override Drawing.Color CheckPressedBackground {get{return Hover;}}
}
sealed class PulseMenuRenderer : Forms.ToolStripProfessionalRenderer {
    internal PulseMenuRenderer():base(new PulseMenuColors()){RoundedEdges=false;}
    protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e){
        e.TextColor=e.Item.Enabled?PulseMenuColors.Text:Drawing.Color.FromArgb(148,154,168);
        base.OnRenderItemText(e);
    }
    protected override void OnRenderItemCheck(Forms.ToolStripItemImageRenderEventArgs e){
        var r=e.ImageRectangle;
        using(var pen=new Drawing.Pen(PulseMenuColors.Text,2))
            e.Graphics.DrawLines(pen,new[]{new Drawing.Point(r.Left+3,r.Top+8),
                new Drawing.Point(r.Left+7,r.Top+12),new Drawing.Point(r.Left+14,r.Top+4)});
    }
}

static class SessionTitles {
    internal static readonly string Preference=Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KettuPulse","show-titles.txt");
    internal static bool Enabled(string path){
        try{return !File.Exists(path) || new FileInfo(path).Length<=8 && File.ReadAllText(path)=="on";}
        catch(IOException){return false;}
        catch(UnauthorizedAccessException){return false;}
    }
    internal static void Save(string path,bool enabled){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path,enabled?"on":"off");
    }
    internal static string Clean(string text){
        if(String.IsNullOrWhiteSpace(text) || text.Length>1024)return null;
        var clean=Regex.Replace(text,@"[\s\p{Cc}\p{Cf}]+"," ").Trim();
        if(clean.Length==0 || Regex.IsMatch(clean,
            @"(?i)https?://|[a-z]:[\\/]|\\\\|[\w.+-]+@[\w.-]+\.|(?:sk-|ghp_|github_pat_)[a-z0-9_-]{8,}|(?:token|secret|password|api[_-]?key)\s*[:=]|bearer\s+"))return null;
        return clean;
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
    [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Drawing.Point point);
    public static Display Target(string mode,Drawing.Point? cursor=null){
        var foreground=GetForegroundWindow();
        Display display;
        if(mode!="foreground" || !Read(MonitorFromWindow(foreground,0),out display))
            display=At(mode=="cursor"?(cursor??Forms.Cursor.Position):Drawing.Point.Empty);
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
    public static Drawing.Rectangle IdleEdge(Display display,double width,double height,double scale,string align,bool bottom){
        var a=display.work;
        if(a.Width<=0 || a.Height<=0 || display.dpi<=0)return Drawing.Rectangle.Empty;
        var pill=Layout(display,width,height,scale,align,bottom,false);
        // Cover both the screen-facing gap and the whole compact pill, including minimal mode.
        int depth=Math.Min(a.Height,pill.Height+(int)Math.Round(8*display.dpi/96));
        return new Drawing.Rectangle(pill.Left,bottom?a.Bottom-depth:a.Top,pill.Width,depth);
    }
    public static Drawing.Rectangle Actual(IntPtr hwnd){
        Bounds r;
        return GetWindowRect(hwnd,out r)?r.Rect:Drawing.Rectangle.Empty;
    }
    public static void Place(IntPtr hwnd,Drawing.Rectangle r){
        if(hwnd==IntPtr.Zero || r.Width<=0 || r.Height<=0)return;
        // WPF can resize the HWND synchronously during WM_DPICHANGED. Correct it once.
        for(int attempt=0;attempt<2;attempt++){
            Bounds actual;
            if(!GetWindowRect(hwnd,out actual) || actual.Rect==r)return;
            if(!SetWindowPos(hwnd,IntPtr.Zero,r.X,r.Y,r.Width,r.Height,0x14))return; // NOACTIVATE | NOZORDER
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
    bool panelMenu;
    bool PanelMenuOpen {get{return ProtectPanel(menu.Visible);}}
    bool ProtectPanel(bool visible){return visible && panelMenu;}
    void RecheckMenuClose(bool inside,bool externalClick){
        if(explicitPinned || approvalOpen || !ui.expanded || ui.demo)return;
        if(!inside || externalClick)CollapseToCompact(Now,true);
        else outsideSince=-1;
    }
    readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
    internal readonly MonitorState state=new MonitorState();
    readonly Forms.ToolStripMenuItem listItem,pinItem,titlesItem;
    PulseOptions options;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly DispatcherTimer timer=new DispatcherTimer();
    double navigationUntil;
    double nextPing=15,demoUntil,listUntil,dodgeUntil,lastTickTime;
    double dwellSince=-1, outsideSince=-1, lastCursorMs=-1, smoothedSpeed, inlineWhisperUntil;
    Drawing.Point lastCursorPos;
    bool onlyAlerts, bottom, pointerInside, interactiveFocused;
    bool lastLeftDown, lastRightDown, lastEscDown, warmZone;
    string position, downZone;
    Point? downPoint;
    readonly System.Windows.Controls.ToolTip waitTip=new System.Windows.Controls.ToolTip{
        Content="仅打开 Kettu，请在主窗口找到对应会话处理。不会自动授权。",
        Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,
        IsHitTestVisible=false,Focusable=false,StaysOpen=true
    };
    readonly System.Windows.Controls.ToolTip approvalBackTip=new System.Windows.Controls.ToolTip{
        Content="返回会话列表",
        Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,
        IsHitTestVisible=false,Focusable=false,StaysOpen=true
    };
    void UpdateWaitTip(){
        if(!IsVisible || !ui.hoverPoint.HasValue || menu.Visible || !approvalOpen || !ui.HitApprovalBack(ui.hoverPoint.Value)){
            approvalBackTip.IsOpen=false;
        }else{
            double ox,oy;
            CardOffset(out ox,out oy);
            var br=ui.ApprovalBackRect;
            br.Offset(ox,oy);
            approvalBackTip.PlacementTarget=ui;
            approvalBackTip.PlacementRectangle=br;
            approvalBackTip.IsOpen=true;
        }
        SessionRecord hoveredWait;
        string hoveredScope;
        Rect wr;
        if(!IsVisible || !ui.hoverPoint.HasValue || menu.Visible || approvalOpen ||
            ui.WaitActionAt(ui.hoverPoint.Value,out hoveredWait,out hoveredScope,out wr)==null || hoveredWait==null || wr.IsEmpty){
            waitTip.IsOpen=false;
            return;
        }
        if(state.VerifiedCardFor(hoveredWait,NativeStdio.NowMs)!=null)
            waitTip.Content="打开此会话的命令审批卡（不会自动授权）。";
        else if(hoveredWait.NeedsAuthorization)
            waitTip.Content="暂无已核验的关联审批卡：点击在胶囊内说明并尝试定位到对应会话（不会自动授权）。";
        else
            waitTip.Content="非命令审批卡：点击在胶囊内说明并尝试定位到对应会话。";
        double ox2,oy2;
        CardOffset(out ox2,out oy2);
        wr.Offset(ox2,oy2);
        waitTip.PlacementTarget=ui;
        waitTip.PlacementRectangle=wr;
        waitTip.IsOpen=true;
    }
    IntPtr hwnd;
    internal bool hover, explicitPinned, navHoverRetain, requireLeaveBeforeHover, mousePassThrough;
    internal OpenerMode openerMode;
    internal ToastNotice activeToast;
    internal readonly List<ToastNotice> toastQueue=new List<ToastNotice>();
    static readonly SessionRecord[] Empty=new SessionRecord[0];
    static readonly int session=Process.GetCurrentProcess().SessionId;
    readonly Forms.ToolStripMenuItem info;
    static void AddRoundRectPath(System.Drawing.Drawing2D.GraphicsPath path,float x,float y,float w,float h,float r){
        float d=Math.Min(r*2,Math.Min(w,h));
        path.AddArc(x,y,d,d,180,90);
        path.AddArc(x+w-d,y,d,d,270,90);
        path.AddArc(x+w-d,y+h-d,d,d,0,90);
        path.AddArc(x,y+h-d,d,d,90,90);
        path.CloseFigure();
    }
    static Drawing.Icon IconForTray(){
        int sz=Math.Max(16,Math.Min(64,Math.Max(Forms.SystemInformation.SmallIconSize.Width,Forms.SystemInformation.SmallIconSize.Height)));
        return RenderTrayIcon(sz);
    }
    internal static Drawing.Icon RenderTrayIcon(int sz){
        using(var b=new Drawing.Bitmap(sz,sz,Drawing.Imaging.PixelFormat.Format32bppArgb))
        using(var g=Drawing.Graphics.FromImage(b)){
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.Clear(Drawing.Color.Transparent);
            float pad=sz<=20?0.5f:1.0f;
            float s=sz-pad*2;
            float r=s*0.25f;
            using(var outer=new System.Drawing.Drawing2D.GraphicsPath()){
                AddRoundRectPath(outer,pad,pad,s,s,r);
                using(var bg=new Drawing.SolidBrush(Drawing.Color.FromArgb(255,17,19,24)))g.FillPath(bg,outer);
                g.SetClip(outer);
                using(var gp=new System.Drawing.Drawing2D.GraphicsPath()){
                    gp.AddEllipse(sz*0.18f,sz*0.18f,sz*1.12f,sz*1.12f);
                    using(var pgb=new System.Drawing.Drawing2D.PathGradientBrush(gp)){
                        pgb.CenterColor=Drawing.Color.FromArgb(95,255,130,50);
                        pgb.SurroundColors=new[]{Drawing.Color.FromArgb(0,255,130,50)};
                        g.FillPath(pgb,gp);
                    }
                }
                float cpad=sz*0.09f,ch=sz*0.58f,cy=(sz-ch)/2.0f,cw=sz-cpad*2;
                using(var cp=new System.Drawing.Drawing2D.GraphicsPath()){
                    AddRoundRectPath(cp,cpad,cy,cw,ch,ch/2.0f);
                    using(var cb=new Drawing.SolidBrush(Drawing.Color.FromArgb(255,0,0,0)))g.FillPath(cb,cp);
                    using(var cpen=new Drawing.Pen(Drawing.Color.FromArgb(185,98,92,88),Math.Max(0.7f,sz*0.03f)))g.DrawPath(cpen,cp);
                }
                float ds=sz*0.20f;
                using(var ob=new Drawing.SolidBrush(Drawing.Color.FromArgb(255,255,160,68)))
                    g.FillEllipse(ob,cpad+cw*0.13f,cy+ch*0.42f-ds/2.0f,ds,ds);
                float mx0;
                if(sz>=24){
                    float wbw=cw*0.22f,wbh=ch*0.18f;
                    using(var bp=new System.Drawing.Drawing2D.GraphicsPath()){
                        AddRoundRectPath(bp,cpad+cw*0.37f,cy+ch*0.42f-wbh/2.0f,wbw,wbh,wbh/2.0f);
                        using(var wb=new Drawing.SolidBrush(Drawing.Color.FromArgb(255,232,238,244)))g.FillPath(wb,bp);
                    }
                    mx0=cpad+cw*0.65f;
                }else{
                    mx0=cpad+cw*0.54f;
                }
                float ms=Math.Max(1.4f,sz*0.098f),mg=Math.Max(0.8f,sz*0.05f);
                float my0=cy+ch*0.42f-(ms*2+mg)/2.0f;
                Drawing.Color[] dots={
                    Drawing.Color.FromArgb(255,150,64,34),
                    Drawing.Color.FromArgb(255,214,98,44),
                    Drawing.Color.FromArgb(255,255,202,140),
                    Drawing.Color.FromArgb(255,255,124,58)
                };
                for(int i=0;i<2;i++)
                    for(int j=0;j<2;j++)
                        using(var mb=new Drawing.SolidBrush(dots[i*2+j]))
                            g.FillEllipse(mb,mx0+j*(ms+mg),my0+i*(ms+mg),ms,ms);
                float bx=cpad+cw*0.19f,bw=cw*0.62f,bh=Math.Max(1.4f,sz*0.082f),by=cy+ch-bh-Math.Max(0.8f,sz*0.04f);
                using(var fb=new System.Drawing.Drawing2D.LinearGradientBrush(
                    new Drawing.PointF(bx,by),new Drawing.PointF(bx+bw,by),
                    Drawing.Color.FromArgb(255,42,224,246),Drawing.Color.FromArgb(255,255,174,88)))
                    g.FillRectangle(fb,bx,by,bw,bh);
                g.ResetClip();
                using(var pen=new Drawing.Pen(Drawing.Color.FromArgb(215,86,90,102),Math.Max(0.8f,sz*0.038f)))g.DrawPath(pen,outer);
            }
            var h=b.GetHicon();try{using(var ico=Drawing.Icon.FromHandle(h))return (Drawing.Icon)ico.Clone();}finally{DestroyIcon(h);}
        }
    }
    Forms.ToolStripMenuItem Item(string title,Action action){
        var m=new Forms.ToolStripMenuItem(title);
        if(action!=null)m.Click+=delegate{action();};else m.Enabled=false;
        menu.Items.Add(m);return m;
    }
    readonly Action<string> launchSession;
    readonly Action openFallback;
    Pulse(NativeStdio channel,bool offline,Action<string> testLaunch=null,Action testFallback=null){
        launchSession=offline?testLaunch:LaunchSessionUri;
        openFallback=offline?testFallback:OpenApp;
        transport=channel;
        Title="Kettu Pulse";ShowInTaskbar=false;WindowStyle=WindowStyle.None;
        AllowsTransparency=true;Background=Brushes.Transparent;Topmost=true;ShowActivated=false;Focusable=false;
        UseLayoutRounding=true;SnapsToDevicePixels=true;
        TextOptions.SetTextRenderingMode(this,TextRenderingMode.ClearType);
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
        ResizeMode=ResizeMode.NoResize;SizeToContent=SizeToContent.Manual;Width=Capsule.CompactWidth;Height=Capsule.CompactHeight;
        InitApprovalHost();
        ui.HorizontalAlignment=HorizontalAlignment.Left;
        ui.VerticalAlignment=VerticalAlignment.Top;
        root.HorizontalAlignment=HorizontalAlignment.Left;
        root.VerticalAlignment=VerticalAlignment.Top;
        root.Width=Capsule.CompactWidth;
        root.Height=Capsule.CompactHeight;
        root.Children.Add(ui);
        root.Children.Add(approvalHost);
        Content=new System.Windows.Controls.Viewbox{Child=root,Stretch=Stretch.Uniform};
        var xform=new TransformGroup();xform.Children.Add(scale);xform.Children.Add(shift);
        root.RenderTransform=xform;
        SourceInitialized+=delegate{
            hwnd=new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd).AddHook(WheelHook);
            ApplyWindowExStyle();
        };
        menu.Renderer=new PulseMenuRenderer();
        menu.BackColor=PulseMenuColors.Surface;
        menu.ForeColor=PulseMenuColors.Text;
        info=Item("Kettu Pulse",null);
        Item("打开 Kettu",OpenApp);
        review=Item("查看命令审批（暂无待审批）",OpenApprovalFromMenu);
        menu.Opening+=delegate{
            ReleaseAllCapture();
            review.Enabled=options!=null;
            int pending=PendingApprovalCount();
            review.Text=pending>0?"查看命令审批（"+pending+" 待处理）":"查看命令审批（暂无待审批）";
            pinItem.Enabled=options!=null && !approvalOpen;
            pinItem.Checked=explicitPinned;
        };
        menu.Closed+=(sender,e)=>{
            panelMenu=false;
            Drawing.Point cursor;
            bool inside=hwnd!=IntPtr.Zero && Desktop.GetCursorPos(out cursor) &&
                ActiveHoverRect(lastDisplay).Contains(cursor) && WindowFromPoint(cursor)==hwnd;
            RecheckMenuClose(inside,e.CloseReason==Forms.ToolStripDropDownCloseReason.AppClicked && !inside);
        };
        listItem=Item("展开当前会话",delegate{
            if(options==null)return;
            demoUntil=0;dodgeUntil=0;outsideSince=-1;
            listUntil=Now+options.CollapseSeconds;
            ui.selectedIndex=-1;
            if(tray.Visible)Refresh();
        });
        pinItem=Item("固定展开",TogglePin);
        Item("临时避让（10 秒）",delegate{
            if(options==null)return;
            DodgeNow(Now,10.0);
        });
        menu.Items.Add(new Forms.ToolStripSeparator());
        titlesItem=Item("允许显示标题和预览",ToggleTitles);
        ui.LocalTitles=titlesItem.Checked=offline || SessionTitles.Enabled(SessionTitles.Preference);
        Item("演示通知（9 秒）",delegate{demoUntil=Now+9;dodgeUntil=0;});
        menu.Items.Add(new Forms.ToolStripSeparator());
        Item("问题反馈与建议",OpenFeedback);
        Item("停止灵动岛",delegate{transport.RequestClose();});
        timer.Interval=TimeSpan.FromMilliseconds(50);
        timer.Tick+=delegate{Refresh();};
        if(offline)return;
        ui.canvasMode=true;
        tray.Icon=IconForTray();tray.Text="Kettu Pulse";tray.ContextMenuStrip=menu;tray.Visible=true;
        tray.DoubleClick+=delegate{OpenApp();};
        System.Windows.Input.MouseEventHandler updatePointer=(sender,e)=>{
            UpdatePointer(ToCardPoint(e.GetPosition(ui)));
        };
        MouseEnter+=updatePointer;
        MouseMove+=updatePointer;
        MouseLeave+=delegate{
            ui.UpdateHoverRow(null);
            waitTip.IsOpen=false;
            approvalBackTip.IsOpen=false;
            downZone=null;downPoint=null;
            Cursor=System.Windows.Input.Cursors.Arrow;
            ui.InvalidateVisual();
        };
        LostMouseCapture+=delegate{downZone=null;downPoint=null;};
        MouseLeftButtonDown+=(sender,e)=>{
            downZone=null;downPoint=null;
            if(!e.Handled)PressAt(ToCardPoint(e.GetPosition(ui)),e.ClickCount);
        };
        MouseLeftButtonUp+=(sender,e)=>{
            if(e.Handled){downZone=null;downPoint=null;return;}
            ReleaseAt(ToCardPoint(e.GetPosition(ui)));
        };
        PreviewKeyDown+=(sender,e)=>{if(HandleKey(e.Key))e.Handled=true;};
        Deactivated+=delegate{OnFocusLost();};
        MouseRightButtonUp+=delegate{
            if(ui.expanded || approvalOpen){
                panelMenu=true;
                try{menu.Show(Forms.Cursor.Position);}
                finally{if(!menu.Visible)panelMenu=false;}
            }
        };
        timer.Start();Refresh();
    }
    void OnFocusLost(){
        ReleaseAllCapture();
        SetInteractiveFocus(false);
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
        approvalBackTip.IsOpen=false;
        downZone=null;downPoint=null;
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
        idleAwake=false;
        explicitPinned=true;
        navHoverRetain=false;
        openerMode=OpenerMode.Pinned;
        hover=false;listUntil=0;
        SetMousePassThrough(false);
        SetInteractiveFocus(true);
        if(tray.Visible){Refresh();try{Activate();Focus();}catch{}}
    }
    internal void DodgeNow(double t,double durationSec){
        if(approvalOpen)return;
        explicitPinned=false;
        navHoverRetain=false;
        hover=false;listUntil=0;outsideSince=-1;dwellSince=-1;
        demoUntil=0;
        openerMode=OpenerMode.None;
        ui.selectedIndex=-1;
        activeToast=null;toastQueue.Clear();
        idleBlocked=true;idleAwake=false;idleSince=-1;
        dodgeUntil=t+durationSec;
        requireLeaveBeforeHover=true;
        ReleaseAllCapture();
        SetInteractiveFocus(false);
        SetMousePassThrough(true);
        if(tray.Visible)Refresh();
    }
    internal void CollapseToCompact(double t,bool clearRequireLeave=false){
        explicitPinned=false;
        navHoverRetain=false;
        hover=false;listUntil=0;outsideSince=-1;dwellSince=-1;
        openerMode=OpenerMode.None;
        ui.selectedIndex=-1;
        ui.UpdateHoverRow(null);
        demoUntil=state.expandUntil=0;
        idleAwake=false;idleSince=-1;
        if(!clearRequireLeave)idleBlocked=true;
        requireLeaveBeforeHover=!clearRequireLeave;
        ReleaseAllCapture();
        SetInteractiveFocus(false);
        if(!approvalOpen)SetMousePassThrough(true);
        if(tray.Visible || simulatedFrame!=null)Refresh();
    }
    void UpdatePointer(Point pt){
        ui.UpdateHoverRow(pt);
        UpdateWaitTip();
        SessionRecord target;
        bool clickable=ClickZone(pt,out target)!=null;
        Cursor=clickable?System.Windows.Input.Cursors.Hand:System.Windows.Input.Cursors.Arrow;
        ui.InvalidateVisual();
    }
    IntPtr WheelHook(IntPtr handle,int message,IntPtr wParam,IntPtr lParam,ref bool handled){
        const int WM_MOUSEWHEEL=0x020A, WM_NCHITTEST=0x0084, HTTRANSPARENT=-1;
        if(message==WM_NCHITTEST && ui.canvasMode && !mousePassThrough){
            int sx=unchecked((short)(lParam.ToInt64() & 0xFFFF));
            int sy=unchecked((short)((lParam.ToInt64() >> 16) & 0xFFFF));
            var body=ActiveHoverRect(lastDisplay);
            if(!body.IsEmpty && !body.Contains(sx,sy)){
                handled=true;
                return new IntPtr(HTTRANSPARENT);
            }
        }
        if(message==WM_MOUSEWHEEL && !mousePassThrough && ui.expanded && !approvalOpen && ui.CanScroll){
            int delta=unchecked((short)(wParam.ToInt64()>>16));
            handled=true;
            downZone=null;downPoint=null;
            ui.ScrollBy(-delta*48.0/120);
            UpdatePointer(ToCardPoint(System.Windows.Input.Mouse.GetPosition(ui)));
        }
        return IntPtr.Zero;
    }
    string ClickZone(Point pt,out SessionRecord target){
        target=null;
        if(approvalOpen || ui.approvalOpen)return ui.HitApprovalBack(pt)?"approval_back":null;
        if(!ui.expanded)return ui.HitCompactCapsule(pt)?"compact":null;
        if(ui.HitCollapseButton(pt))return "collapse";
        if(ui.demo)return null;
        if(ui.HitApprovalButton(pt))return "approval";
        if(ui.ReturnRecentRect.Contains(pt))return "return_recent";
        if(ui.HitOpenKettu(pt))return "open";
        if(ui.HitDoneToggle(pt))return "done_toggle";
        if(ui.HitMoreRow(pt))return "more";
        string group=ui.HitBotHeader(pt,true)??ui.HitHistoryBotHeader(pt,true);
        if(group!=null)return group;
        SessionRecord waitTarget;
        string waitScope;
        string wait=ui.WaitActionAt(pt,out waitTarget,out waitScope);
        if(wait!=null && waitTarget!=null){
            target=waitTarget;
            var card=state.VerifiedCardFor(waitTarget,NativeStdio.NowMs);
            string cardTag=card!=null
                ?"card:"+card.id+":"+card.token+":"+(card.command??"")
                :"nav:"+(waitTarget.NeedsAuthorization?"auth":"wait")+":"+waitTarget.StateLabel;
            return "wait:"+SessionRecord.KeyFor(waitScope,waitTarget.Key.Length+":"+waitTarget.Key)+
                (waitTarget.TargetLocal?":local:":":remote:")+SessionRecord.KeyFor(waitTarget.TargetHost,waitTarget.TargetId)+
                ":"+(waitTarget.parentId??"")+":"+cardTag;
        }
        string scope;
        target=ui.SessionAt(pt,out scope);
        if(target==null)return null;
        // Include the turn, device and rendered role so a refresh cannot redirect the release.
        return "session:"+SessionRecord.KeyFor(scope,target.Key.Length+":"+target.Key)+
            (target.TargetLocal?":local:":":remote:")+SessionRecord.KeyFor(target.TargetHost,target.TargetId);
    }
    void PressAt(Point pt,int clicks){
        SessionRecord target;
        downZone=ClickZone(pt,out target);
        if(clicks>1 && (target!=null || downZone=="compact"))downZone=null;
        downPoint=downZone!=null?(Point?)pt:null;
    }
    void ReleaseAt(Point pt){
        string zone=downZone;
        downZone=null;downPoint=null;
        SessionRecord target;
        if(zone==null || zone!=ClickZone(pt,out target))return;
        if(zone=="approval_back"){
            approvalBackTip.IsOpen=false;
            CloseApproval(true);
            Cursor=System.Windows.Input.Cursors.Arrow;
            return;
        }
        if(zone=="compact"){TogglePin();return;}
        if(zone=="collapse"){CollapseToCompact(Now);return;}
        if(zone=="approval"){ToggleApproval();return;}
        if(zone=="open" || zone=="more"){
            CollapseToCompact(Now);
            if(openFallback!=null)openFallback();
            return;
        }
        if(zone=="return_recent" || zone=="done_toggle" ||
            zone.StartsWith("rhost:",StringComparison.Ordinal) || zone.StartsWith("hrhost:",StringComparison.Ordinal) ||
            zone.StartsWith("bot:",StringComparison.Ordinal) ||
            zone.StartsWith("hbot:",StringComparison.Ordinal)){
            if(zone=="return_recent"){
                ui.ReturnRecent();
                Cursor=System.Windows.Input.Cursors.Arrow;
            }
            else if(zone=="done_toggle")ui.doneExpanded=!ui.doneExpanded;
            else if(zone.StartsWith("rhost:",StringComparison.Ordinal))ui.ToggleHost(zone.Substring(6),false);
            else if(zone.StartsWith("hrhost:",StringComparison.Ordinal))ui.ToggleHost(zone.Substring(7),true);
            else if(zone.StartsWith("hbot:",StringComparison.Ordinal))ui.ToggleHistoryBotCollapse(zone.Substring(5));
            else ui.ToggleBotCollapse(zone.Substring(4));
            ui.InvalidateVisual();
            if(tray.Visible)Refresh();
            return;
        }
        if(zone.StartsWith("wait:",StringComparison.Ordinal)){
            waitTip.IsOpen=false;
            if(target!=null)HandleWaitAction(target);
            return;
        }
        if(target!=null)NavigateSession(target);
    }
    bool HandleEscape(){
        if(approvalOpen){
            ReleaseAllCapture();
            if(!CanDismissApprovalDrawer)return false;
            CloseApproval(false);
            return true;
        }
        // Global Esc may belong to another application. Never undo a deliberate pin.
        if(explicitPinned)return true;
        if(!ui.expanded && !hover)return false;
        CollapseToCompact(Now,false);
        return true;
    }
    internal bool HandleKey(System.Windows.Input.Key key){
        if(key==System.Windows.Input.Key.Escape)return HandleEscape();
        if(approvalOpen){
            // Keyboard must never approve or deny a permission request.
            if(key==System.Windows.Input.Key.Enter || key==System.Windows.Input.Key.Space)return true;
            return false;
        }
        if(!ui.expanded)return false;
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
            if(tray.Visible && !ui.demo)OpenApp();
            return true;
        }

        return false;
    }
    // No edge window or global hooks. Sample only while hidden on the existing dispatcher timer.
    const double IdleDwellSec=0.20;
    double idleSince=-1,idleLast;
    bool idleBlocked,idleAwake;
    Drawing.Rectangle idleEdge;
    Drawing.Point idleAnchor;
    static bool InputHeld(){
        return AnyButtonDown(vk=>(GetAsyncKeyState(vk)&0x8000)!=0);
    }
    static bool AnyButtonDown(Func<int,bool> down){
        // Only physical button/key ranges. Reserved and IME mode codes are not held gestures.
        for(int vk=0x01;vk<=0x06;vk++)if(down(vk))return true; // mouse buttons
        for(int vk=0x08;vk<=0x14;vk++)if(down(vk))return true; // editing and modifiers
        if(down(VK_ESCAPE))return true;
        for(int vk=0x20;vk<=0x5D;vk++)if(down(vk))return true; // navigation, digits, letters, Win
        for(int vk=0x60;vk<=0x87;vk++)if(down(vk))return true; // numpad and function keys
        if(down(0x90) || down(0x91))return true;
        for(int vk=0xA0;vk<=0xC0;vk++)if(down(vk))return true; // modifiers, media, punctuation
        for(int vk=0xDB;vk<=0xDF;vk++)if(down(vk))return true;
        return down(0xE2);
    }
    bool IdleEligible(double t,Desktop.Display display){
        return t>=navigationUntil && options.IdleHoverWake && options.HideIdle && options.ShowSessions && !onlyAlerts &&
            !(display.fullscreen && options.HideFullscreen) && state.jobs.Length==0 && state.History.Length>0 &&
            !approvalOpen && PendingApprovalCount()==0 && activeToast==null &&
            !explicitPinned && t>=listUntil && t>=demoUntil && t>=dodgeUntil;
    }
    bool StepIdle(double t,Desktop.Display display,Drawing.Point cursor,bool visible,bool menuOpen,Func<bool> inputHeld){
        var edge=Desktop.IdleEdge(display,ui.CompactW,ui.CompactH,options.Scale,position,bottom);
        bool inside=edge.Contains(cursor);
        bool eligible=IdleEligible(t,display);
        if(!inside)idleBlocked=false;
        if(idleAwake && (!eligible || edge!=idleEdge)){
            idleAwake=false;
            hover=pointerInside=false;
            if(openerMode==OpenerMode.Hover)openerMode=OpenerMode.None;
        }
        if(edge!=idleEdge)idleSince=-1;
        idleEdge=edge;
        if(visible || !eligible || !inside || idleBlocked || menuOpen){
            idleSince=-1;
            return eligible && !menuOpen;
        }
        if(inputHeld()){
            idleSince=-1;idleBlocked=true;
            return true;
        }
        // A hidden dispatcher can tick late. Accept two stationary samples across a
        // delayed tick, but restart after a long suspension or an unobserved move.
        double gap=t-idleLast;
        if(idleSince<0 || gap>0.75 || (gap>0.25 && cursor!=idleAnchor) ||
            Math.Abs(cursor.X-idleAnchor.X)>10*display.dpi/96){
            idleSince=t;idleAnchor=cursor;
        }
        idleLast=t;
        if(t-idleSince>=IdleDwellSec){
            idleSince=outsideSince=dwellSince=-1;
            requireLeaveBeforeHover=false;
            idleAwake=hover=pointerInside=true;
            openerMode=OpenerMode.Hover;
        }
        return true;
    }
    int dwellAnchorX;
    Drawing.Rectangle minimalBounds;
    internal void StepHover(double t,Drawing.Point cursor,double cursorMs,Drawing.Rectangle bounds,bool buttonsDown=false,bool outsideClick=false,bool menuOpen=false,
        Drawing.Rectangle edge=default(Drawing.Rectangle),Func<bool> inputHeld=null){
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
                if(CanDismissApprovalDrawer)CloseApproval(false);
            }else if(explicitPinned){
                SetInteractiveFocus(false);
            }else if(ui.expanded || hover || listUntil>t){
                CollapseToCompact(t,true);
            }
            return;
        }
        if(menuOpen){
            outsideSince=-1;dwellSince=-1;
            return;
        }

        // WindowFromPoint cannot see the gap above a floating pill or the transparent minimal band.
        // Extend hover only, never native hit testing, clicks or approval controls.
        if(edge.IsEmpty && idleAwake)edge=idleEdge;
        bool compact=!ui.expanded && !ui.IsGrown && !approvalOpen && !ui.demo;
        bool edgeHover=compact && options!=null && options.HoverExpand && CanExpand;
        if(!edgeHover)dwellSince=-1;
        if(idleBlocked && edge.Contains(cursor) && edgeHover)requireLeaveBeforeHover=true;
        if(edge.Contains(cursor) && (edgeHover || (hover && ui.expanded && !approvalOpen)))inside=true;
        if(hover && ui.expanded && !approvalOpen && ui.appearance.Mode==PulseMode.Minimal &&
            (bottom?cursor.Y>=bounds.Bottom:cursor.Y<bounds.Top) && minimalBounds.Contains(cursor))inside=true;
        if(inside){
            if(idleDirection<0 && !buttonsDown && (inputHeld==null || !inputHeld()))BeginIdleMotion(t,1);
            pointerInside=true;
            if(!requireLeaveBeforeHover && ui.expanded && !approvalOpen && !explicitPinned && !ui.demo && options!=null && options.HoverExpand && listUntil>t && !onlyAlerts){
                hover=true;
                openerMode=OpenerMode.Hover;
                listUntil=0;
            }
            outsideSince=-1;

            if(activeToast!=null)activeToast.Paused=!requireLeaveBeforeHover;
            if(edgeHover && !hover && !requireLeaveBeforeHover &&
                (buttonsDown || (inputHeld!=null && inputHeld())))requireLeaveBeforeHover=true;
            if(requireLeaveBeforeHover || t<dodgeUntil || buttonsDown){
                dwellSince=-1;
                return;
            }
            if(!hover && !explicitPinned && edgeHover && (ui.job==null || ui.job.state!="idle" ||
                (options.ShowSessions && state.History.Length>0))){
                if(smoothedSpeed>MaxHoverSpeedPxMs || dwellSince<0 ||
                    (!edge.IsEmpty && Math.Abs(cursor.X-dwellAnchorX)>Math.Max(8,edge.Width/24))){
                    dwellAnchorX=cursor.X;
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
            bool autoCloseEmptyDrawer=CanDismissApprovalDrawer && waitFeedbackRow==null;
            if(autoCloseEmptyDrawer || (!approvalOpen && !explicitPinned && (hover || (ui.expanded && t>=listUntil && t>=demoUntil)))){
                if(outsideSince<0)outsideSince=t;
                if(t-outsideSince>=HoverLeaveGraceSec){
                    if(autoCloseEmptyDrawer)CloseApproval(false);
                    else if(idleAwake && IdleMotionEnabled){
                        if(idleDirection>=0)BeginIdleMotion(t,-1);
                    }else CollapseToCompact(t,true);
                }
            }else{
                outsideSince=-1;
            }
        }
    }
    internal void EnqueueToast(string kind,string title,string body,double t,bool remote=false){
        title=ui.TitlesVisible?SessionTitles.Clean(title):null;
        body=ui.TitlesVisible?SessionTitles.Clean(body):null;
        if(String.IsNullOrEmpty(kind))kind="ended";
        if((kind=="ended" || kind=="done") && (ui.expanded || approvalOpen || (!remote && state.Finished>0)))return;
        // When already expanded or approving, do not interrupt with a popup — show quiet inline whisper.
        if(ui.expanded || approvalOpen){
            ui.inlineWhisperKind=kind;
            string prefix=kind=="error"?"出错":kind=="limit"?"额度预警":kind=="done"?"完成":"结束";
            ui.inlineWhisperText=String.IsNullOrEmpty(title)?prefix:prefix+" · "+title;
            inlineWhisperUntil=t+3.5;
            return;
        }
        var item=new ToastNotice{
            Remote=remote,
            Kind=kind,
            Title=title??"",
            Body=body??"",
            Priority=ToastNotice.PriorityOf(kind),
            Started=t,
            DurationMs=ToastNotice.DurationOf(kind),
            RemainingMs=ToastNotice.DurationOf(kind),
            Paused=pointerInside
        };
        if(activeToast==null){activeToast=item;return;}
        if(item.Priority>activeToast.Priority){
            var prior=activeToast;
            activeToast=item;
            item=prior;
        }
        int index=toastQueue.FindIndex(q=>q.Priority<item.Priority);
        if(index<0)index=toastQueue.Count;
        toastQueue.Insert(index,item);
        if(toastQueue.Count>32)toastQueue.RemoveAt(32);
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

    void ToggleTitles(){
        SetLocalTitles(!titlesItem.Checked);
        try{SessionTitles.Save(SessionTitles.Preference,titlesItem.Checked);}
        catch(IOException){PreferenceWarning();}
        catch(UnauthorizedAccessException){PreferenceWarning();}
    }
    void PreferenceWarning(){
        tray.ShowBalloonTip(3000,"Kettu Pulse","无法保存隐私偏好，本次运行仍然生效。",Forms.ToolTipIcon.Warning);
    }
    void SetLocalTitles(bool enabled){
        ui.LocalTitles=titlesItem.Checked=enabled;
        ClearPrivateText();
        if(tray.Visible)Refresh();
    }
    void ClearPrivateText(){
        StopMorph(false);
        ui.activeToast=activeToast=null;
        toastQueue.Clear();
        ui.inlineWhisperText=ui.inlineWhisperKind=null;
        if(approvalOpen)SyncApprovalPanel();
        ui.InvalidateVisual();
    }
    public void Cleanup(){
        remoteTimer.Stop();
        timer.Stop();
        StopMorph(false);
        ClearApprovalDetails();
        tray.Visible=false;
        var icon=tray.Icon;
        tray.Dispose();
        if(icon!=null)icon.Dispose();
        menu.Dispose();
    }
    double Now{get{return simulatedFrame==null?clock.Elapsed.TotalSeconds:simulatedFrame.time;}}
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
    static bool ValidSegment(string value,int max){
        if(String.IsNullOrEmpty(value) || value.Length>max || value!=value.Trim() ||
            value[0]=='\uFEFF' || value[value.Length-1]=='\uFEFF' ||
            value=="." || value.Contains("..") || value.Contains("/") || value.Contains("\\"))return false;
        for(int i=0;i<value.Length;i++){
            if(Char.IsControl(value[i]))return false;
            if(Char.IsSurrogate(value[i])){
                if(!Char.IsSurrogatePair(value,i))return false;
                i++;
            }
        }
        return true;
    }
    internal static string SessionUri(SessionRecord row){
        string id=row.TargetId,host=row.TargetHost;
        if(!ValidSegment(id,200) || (host!=null && !ValidSegment(host,128)))return null;
        if(!row.TargetLocal && host==null)return null;
        return "kettu://session/"+(row.TargetLocal?"":Uri.EscapeDataString(host)+"/")+Uri.EscapeDataString(id);
    }
    string NavigationUri(SessionRecord row){
        if(row==null)return null;
        if(!row.TargetLocal && (!state.IsConfirmedTarget(row) || (snapshot!=null &&
            snapshot.hosts.Any(h=>!h.online && (h.id=="local" || h.id==row.TargetHost)))))return null;
        return SessionUri(row);
    }
    static void LaunchSessionUri(string uri){
        // The registered protocol handler receives a single URI without a command interpreter.
        using(var process=Process.Start(new ProcessStartInfo(uri){UseShellExecute=true,ErrorDialog=false})){}
    }
    void AvoidNavigation(double t){
        navigationUntil=t+3;
        CollapseToCompact(t);
    }
    void PrepareStayOpenForNavigation(){
        pointerInside=true;
        outsideSince=-1;
        requireLeaveBeforeHover=false;
        if(explicitPinned){
            // Let Kettu take focus without changing the user's pin.
            SetInteractiveFocus(false);
        }else if(ui.expanded && !hover){
            hover=true;
            navHoverRetain=true;
            openerMode=OpenerMode.Hover;
            listUntil=0;
        }
    }
    bool TryLaunchUri(string uri){
        if(uri==null || launchSession==null)return false;
        try{launchSession(uri);return true;}
        catch(System.ComponentModel.Win32Exception){return false;}
        catch(InvalidOperationException){return false;}
        catch(System.Security.SecurityException){return false;}
        catch(IOException){return false;}
    }
    internal WaitNavOutcome TryNavigateWaitRow(SessionRecord row,SessionRecord parentTarget,out SessionRecord navigatedTarget){
        navigatedTarget=null;
        if(row==null || ui.demo)return WaitNavOutcome.None;
        string rowUri=NavigationUri(row);
        bool rowConfirmed=state.IsConfirmedTarget(row);
        bool preferParentFirst=row.IsSubSession && parentTarget!=null &&
            (rowUri==null || (!rowConfirmed && state.Current!=null));
        if(!preferParentFirst && rowUri!=null && TryLaunchUri(rowUri)){
            navigatedTarget=row;
            return WaitNavOutcome.OpenedSession;
        }
        if(row.IsSubSession && parentTarget!=null){
            string parentUri=NavigationUri(parentTarget);
            if(parentUri!=null && TryLaunchUri(parentUri)){
                navigatedTarget=parentTarget;
                return WaitNavOutcome.OpenedParent;
            }
        }
        if(openFallback!=null){
            openFallback();
            return WaitNavOutcome.OpenedAppFallback;
        }
        return WaitNavOutcome.None;
    }
    internal void NavigateFromDrawer(SessionRecord row,SessionRecord parentFallback=null,bool asParent=false){
        if(row==null){
            if(openFallback!=null)openFallback();
            return;
        }
        SessionRecord used;
        var outcome=TryNavigateWaitRow(row,parentFallback??state.ParentSessionFor(row),out used);
        if(asParent && outcome==WaitNavOutcome.OpenedSession)outcome=WaitNavOutcome.OpenedParentDirect;
        if(waitFeedbackRow!=null){
            waitFeedbackOutcome=outcome;
            waitFeedbackTarget=used;
            approvalSignature=null;
            SyncApprovalPanel();
            if(tray.Visible)Refresh();
        }
    }
    void HandleWaitAction(SessionRecord row){
        if(row==null || ui.demo || row.Ended)return;
        long now=NativeStdio.NowMs;
        var matchedCard=state.VerifiedCardFor(row,now);
        if(matchedCard!=null){
            OpenApprovalFor(matchedCard);
            return;
        }
        var parentTarget=state.ParentSessionFor(row);
        SessionRecord navigatedTarget;
        var outcome=TryNavigateWaitRow(row,parentTarget,out navigatedTarget);
        OpenWaitFeedback(row,outcome,navigatedTarget,parentTarget);
    }
    void NavigateSession(SessionRecord row){
        if(ui.demo || approvalOpen || launchSession==null)return;
        string uri=NavigationUri(row);
        double t=Now;
        var parentTarget=row!=null && row.IsSubSession?state.ParentSessionFor(row):null;
        bool confirmed=state.IsConfirmedTarget(row);
        if(row!=null && row.IsSubSession && parentTarget!=null && (uri==null || (!confirmed && state.Current!=null))){
            string parentUri=NavigationUri(parentTarget);
            if(parentUri!=null){
                if(state.IsConfirmedTarget(parentTarget))PrepareStayOpenForNavigation();
                else AvoidNavigation(t);
                if(TryLaunchUri(parentUri))return;
                AvoidNavigation(t);
                if(openFallback!=null)openFallback();
                return;
            }
        }
        if(uri==null){
            AvoidNavigation(t);
            if(openFallback!=null)openFallback();
            return;
        }
        // Only keep the expanded overlay open when the target is positively present in the
        // latest sync snapshot. Unconfirmed targets and launch failures keep the 3s avoidance
        // so host error notices stay unobscured without guessing deletion.
        if(!confirmed){
            AvoidNavigation(t);
            if(TryLaunchUri(uri))return;
            if(parentTarget!=null && TryLaunchUri(NavigationUri(parentTarget)))return;
            if(openFallback!=null)openFallback();
            return;
        }
        PrepareStayOpenForNavigation();
        if(TryLaunchUri(uri))return;
        if(parentTarget!=null && TryLaunchUri(NavigationUri(parentTarget)))return;
        AvoidNavigation(t);
        if(openFallback!=null)openFallback();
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
    internal static SessionRecord Demo(int stage){
        return new SessionRecord{agent="codex",id="sample",model="gpt-5.2",hostId="local",
            state=stage==1?"waiting":"running",waitingKind=stage==1?"permission":null,
            activity=new SessionActivity{kind="edit"},turnStartedAt=1000000,plan=new Plan{done=stage==2?5:3,total=5}};
    }
    internal static SessionRecord[] DemoOthers(){
        return new[]{
            new SessionRecord{agent="claude",model="claude-sonnet-4",hostId="paired",id="second",
                state="running",activity=new SessionActivity{kind="read"},turnStartedAt=1035000,plan=new Plan{done=2,total=6}},
            new SessionRecord{agent="codex",model="gpt-5.2",hostId="local",id="third",state="running",
                activity=new SessionActivity{kind="think"},turnStartedAt=1100000}
        };
    }

    readonly HashSet<string> seenNotices=new HashSet<string>();
    internal void ApplySync(PulseSync frame){
        double t=Now;
        var previous=options;
        ui.options=options=frame.settings;
        onlyAlerts=options.OnlyAlerts;
        bottom=options.Bottom;
        position=options.Align;
        ApplyAppearance(options);
        bool sound=state.Next(frame,t,NativeStdio.NowMs);
        if(state.Finished>0){
            toastQueue.RemoveAll(n=>!n.Remote && (n.Kind=="ended" || n.Kind=="done"));
            if(activeToast!=null && !activeToast.Remote && (activeToast.Kind=="ended" || activeToast.Kind=="done"))activeToast=null;
        }
        if(previous!=null && (previous.ShowTitles!=options.ShowTitles || previous.Preview!=options.Preview ||
            previous.ShowPlan!=options.ShowPlan))ClearPrivateText();
        listItem.Enabled=CanExpand;
        if(!CanExpand)listUntil=0;
        info.Text=String.Format("Kettu  ·  {0} 运行  ·  {1} 待处理",state.Running,state.Waiting);
        foreach(var n in frame.notices){
            if(!seenNotices.Add(n.id))continue;
            if(!options.NotifyEnd && (n.kind=="ended" || n.kind=="done"))continue;
            EnqueueToast(n.kind,n.title,n.body,t);
        }
        if(seenNotices.Count>1024)seenNotices.IntersectWith(frame.notices.Select(n=>n.id));
        if(approvalOpen)SyncApprovalPanel();
        if(!tray.Visible)return;
        if(sound && !(options.HideFullscreen && Desktop.Target(options.Monitor).fullscreen))
            System.Media.SystemSounds.Asterisk.Play();
        Refresh();
    }
    static readonly RecentDoneRecord[] NoHistory=new RecentDoneRecord[0];
    bool BlocksHover {get{return activeToast!=null && ui.appearance.Mode==PulseMode.Minimal &&
        activeToast.Kind!="done" && activeToast.Kind!="ended";}}
    bool CanExpand {get{return state.jobs.Length>0 || state.Waiting>0 || state.History.Length>0;}}
    // The same presentation logic is driven by the offline suite with synthetic data.
    bool Present(double t,bool fullscreen,long? timeMs=null){
        if(options==null || (options.HideFullscreen && fullscreen)){if(approvalOpen)CloseApproval(false);ReleaseAllCapture();SetInteractiveFocus(false);SetMousePassThrough(true);return false;}
        if(approvalOpen || (state.Waiting>0 && t<state.expandUntil))navigationUntil=0;
        if(t<navigationUntil)return false;
        bool dodged=!approvalOpen && t<dodgeUntil;
        bool manual=!dodged && t<listUntil && CanExpand;
        bool ended;
        bool inspecting=explicitPinned || (hover && ui.selectedIndex>=0);
        long now=timeMs??NativeStdio.NowMs;
        bool retain=!dodged && !approvalOpen && (idleAwake || explicitPinned || manual ||
            (hover && !requireLeaveBeforeHover && (options.HoverExpand || navHoverRetain) && !options.HideIdle && options.ShowSessions && !onlyAlerts) ||
            (!requireLeaveBeforeHover && (hover || pointerInside) && ui.job!=null && ui.job.state!="idle"));
        SessionRecord job=state.Pick(onlyAlerts && !manual && !inspecting,options,now,out ended,retain);
        if(state.Waiting>0 || approvalOpen || PendingApprovalCount()>0)demoUntil=0;
        bool demo=!dodged && t<demoUntil;
        if(demo){
            int stage=demoUntil-t>6?0:demoUntil-t>3?1:2;
            job=Demo(stage);ended=stage==2;
            job.Number=1;
            if(ended)job.Completion=new RecentDoneRecord{outcome="end_turn"};
        }
        if(job==null && (approvalOpen || activeToast!=null))job=new SessionRecord{state="idle",hostId="local"};
        if(job==null){ReleaseAllCapture();SetInteractiveFocus(false);SetMousePassThrough(true);return false;}
        bool pinned=explicitPinned && !demo && !approvalOpen && !dodged;
        bool showToast=BlocksHover;
        if(ended && retain && pointerInside && ui.expanded && !showToast)hover=true;
        bool expand=approvalOpen || pinned || demo || manual || (!dodged && !showToast && (options.HoverExpand || inspecting || navHoverRetain || (ended && retain)) && hover)
            || (!dodged && job.IsWaiting && t<state.expandUntil);
        if(!expand && ui.expanded && pointerInside){
            requireLeaveBeforeHover=true;
            dwellSince=-1;
        }
        if(!expand && openerMode==OpenerMode.Pinned){explicitPinned=false;openerMode=OpenerMode.None;SetInteractiveFocus(false);}
        if(!expand)navHoverRetain=false;
        ui.bandBottom=bottom;ui.options=options;ui.notch=!bottom && options.Style=="notch";
        if(!expand || ui.ended!=ended || approvalOpen || state.History.Length==0)ui.doneExpanded=false;
        ui.job=job;ui.demo=demo;ui.removed=demo?(ended?1:0):ended?state.Finished:0;
        ui.groups=demo?null:state.Groups;
        ui.recentDone=demo || !options.ShowSessions || ended?NoHistory:state.HistoryItems;
        ui.waiting=ended?0:demo?(job.IsWaiting?1:0):state.Waiting;
        ui.active=ended?0:demo?3-ui.waiting:state.Running;
        ui.expanded=expand;
        ui.explicitPinned=pinned;
        ui.approvalOpen=approvalOpen && expand && !demo;
        ui.approvalCount=PendingApprovalCount();
        ui.activeToast=!expand && !ui.approvalOpen && !demo && !dodged?activeToast:null;
        ui.dwellActive=dwellSince>=0 && !expand && !ui.approvalOpen && !ui.IsGrown;
        ui.revealToast=hover && !ui.CompletionNotice;
        ui.toastQueued=toastQueue.Count;
        // Native OS click-through when compact+hover-expand or non-interactive toast; interactive when expanded, approving, or click-to-expand!
        SetMousePassThrough(!ui.approvalOpen && (idleDirection!=0 || (!expand && (dodged || ui.MinimalBar || options.HoverExpand))));
        if(!expand && !ui.approvalOpen && downZone!="compact")ReleaseAllCapture();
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
        ui.now=demo?1124000:now;
        ui.keyboardFocus=IsKeyboardFocusWithin;
        ui.tick=ui.Animate?t:0;
        ui.morphAlign=position;
        ui.morphBottom=bottom;
        double cw=ui.CardWidth,ch=ui.CardHeight;
        ui.ReconcileSelection();
        if(waitTip.IsOpen || approvalBackTip.IsOpen)UpdateWaitTip();
        if(downZone!=null && downZone.StartsWith("wait:",StringComparison.Ordinal)){
            var probe=ui.hoverPoint??downPoint;
            SessionRecord checkTarget;
            if(!probe.HasValue || ClickZone(probe.Value,out checkTarget)!=downZone){downZone=null;downPoint=null;}
        }
        if(!ui.canvasMode && !ui.morphing){
            ui.Width=cw;ui.Height=ch;
            root.Width=cw;root.Height=ch;
        }
        Opacity=dodged?Math.Min(options.Opacity/100.0,0.36):options.Opacity/100.0;
        ui.InvalidateVisual();
        return true;
    }
    const double CanvasW=500, CanvasH=564;
    bool morphHooked, lastPlacedBottom, lastPlacedNotch;
    double morphStart, morphDuration, morphStartW, morphStartH, morphStartR;
    double morphEnvW, morphEnvH, morphTargetR, lastStaticW, lastStaticH, lastStaticR, lastPlacedScale=-1,lastPlacedDpi;
    string lastPlacedAlign;
    Drawing.Rectangle lastPlacedWork;
    Desktop.Display lastDisplay;
    void CardOffset(out double ox,out double oy){
        if(!ui.canvasMode){ox=0;oy=0;return;}
        double tw=ui.morphing?ui.morphTargetW:ui.CardWidth;
        double th=ui.morphing?ui.morphTargetH:ui.CardHeight;
        ox=ui.CardOriginX(root.Width,tw,position);
        oy=ui.CardOriginY(root.Height,th,bottom);
    }
    Point ToCardPoint(Point raw){
        double ox,oy;
        CardOffset(out ox,out oy);
        return new Point(raw.X-ox,raw.Y-oy);
    }
    void SyncApprovalMargin(double targetW,double targetH){
        if(approvalHost==null)return;
        double ox=ui.canvasMode?ui.CardOriginX(root.Width,targetW,position):0;
        double oy=ui.canvasMode?ui.CardOriginY(root.Height,targetH,bottom):0;
        approvalHost.HorizontalAlignment=HorizontalAlignment.Left;
        approvalHost.VerticalAlignment=VerticalAlignment.Top;
        approvalHost.Margin=new Thickness(ox+ui.Pad,oy+Capsule.ApprovalHeader+8,0,0);
    }
    protected override void OnDpiChanged(DpiScale oldDpi,DpiScale newDpi){
        base.OnDpiChanged(oldDpi,newDpi);
        // SetWindowPos can be on the stack. Leave placement to the frame loop.
        lastPlacedDpi=0;
        ui.InvalidateVisual();
    }
    void EnsureCanvasPlaced(Desktop.Display display){
        double units=display.dpi/96.0;
        double effScale=Math.Max(0.5,options.Scale);
        double maxH=Math.Max(160,Math.Floor(display.work.Height/(units*effScale)));
        double ch=Math.Min(CanvasH,maxH);
        double cw=Math.Min(CanvasW,Math.Max(232,Math.Floor(display.work.Width/(units*effScale))));
        bool notchTop=!bottom && ui.notch;
        double padL=position=="left"?Math.Min(16.0/effScale,Math.Max(0,cw-ui.ExpandedW)):0;
        double padR=position=="right"?Math.Min(16.0/effScale,Math.Max(0,cw-ui.ExpandedW)):0;
        double padT=!bottom && !notchTop?Math.Min(8.0/effScale,Math.Max(0,ch-160)):0;
        double padB=bottom?Math.Min(8.0/effScale,Math.Max(0,ch-160)):0;
        ui.canvasPadL=padL;ui.canvasPadR=padR;ui.canvasPadT=padT;ui.canvasPadB=padB;
        ui.listHeightLimit=Math.Min(Capsule.MaxExpandedHeight,Math.Max(160,ch-padT-padB-36));
        var a=display.work;
        double ratio=Math.Min(units*options.Scale,Math.Min(a.Width/cw,a.Height/ch));
        int pw=(int)Math.Round(cw*ratio),ph=(int)Math.Round(ch*ratio);
        if(pw>0 && pw<a.Width)pw=(pw+1)&~1;
        int x=position=="right"?a.Right-pw:position=="left"?a.Left:a.Left+(a.Width-pw)/2;
        int y=bottom?a.Bottom-ph:a.Top;
        var r=new Drawing.Rectangle(x,y,pw,ph);
        bool layoutChanged=lastPlacedDpi!=display.dpi || lastPlacedWork!=a || lastPlacedAlign!=position ||
            lastPlacedBottom!=bottom || lastPlacedNotch!=notchTop ||
            Math.Abs(lastPlacedScale-options.Scale)>0.001 ||
            Math.Abs(root.Width-cw)>=1 || Math.Abs(root.Height-ch)>=1;
        if(layoutChanged){
            ui.Width=cw;ui.Height=ch;
            root.Width=cw;root.Height=ch;
            lastPlacedDpi=display.dpi;lastPlacedWork=a;lastPlacedAlign=position;
            lastPlacedBottom=bottom;lastPlacedNotch=notchTop;lastPlacedScale=options.Scale;
        }
        // A cached layout can outlive a native resize. Place only reads the rect on stable frames.
        if(hwnd==IntPtr.Zero)new WindowInteropHelper(this).EnsureHandle();
        Desktop.Place(hwnd,r);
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
        double w=ui.morphing?ui.morphCurW:(ui.MinimalBar?ui.CompactW:ui.CardWidth);
        double h=ui.morphing?ui.morphCurH:(ui.MinimalBar?ui.CompactH:ui.CardHeight);
        var winRect=Desktop.Actual(hwnd);
        if(winRect.Width<=0 || root.Width<=0 || root.Height<=0)return winRect;
        double sx=winRect.Width/root.Width;
        double sy=winRect.Height/root.Height;
        double ox=ui.CardOriginX(root.Width,w,position);
        double oy=ui.CardOriginY(root.Height,h,bottom);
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
                    dc.DrawRectangle(vb,null,new Rect(ui.Pad,Capsule.ApprovalHeader+8,
                        approvalHost.ActualWidth,approvalHost.ActualHeight));
                }
            }
            var rtb=new System.Windows.Media.Imaging.RenderTargetBitmap(pw,ph,96*sc,96*sc,PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }catch{return null;}
    }
    // Both directions follow the same path. Re-entry reverses from the last rendered frame.
    int idleDirection;
    const double IdleEnterSeconds=.28,IdleExitSeconds=.22;
    double idleProgress,idleStart,idleFrom;
    bool IdleMotionEnabled {get{return ui.canvasMode &&
        (simulatedFrame==null?ui.Animate:ui.appearance.Motion && simulatedFrame.systemMotion);}}
    void BeginIdleMotion(double t,int direction){
        if(idleDirection==0){
            StopMorph(false);
            idleProgress=direction>0?0:1;
        }
        idleDirection=direction;
        idleFrom=idleProgress;idleStart=t;
        SetMousePassThrough(true);
        ui.morphing=true;
        ApplyIdleProgress(idleProgress);
        if(!morphHooked && simulatedFrame==null){
            CompositionTarget.Rendering+=OnMorphFrame;
            morphHooked=true;
        }
    }
    void ApplyIdleProgress(double p){
        idleProgress=p;
        double reveal=SmoothStep(0,.34,p);
        // Exit shrinks monotonically. Blend into the spring only after reversing direction.
        double blend=idleDirection>0?SmoothStep(idleFrom,idleFrom+.16,p):0;
        double grow=SmoothStep(.24,1,p);
        grow+=(SmoothStep(.24,.79,p)-grow)*blend;
        double settle=SmoothStep(.64,.81,p)-SmoothStep(.81,1,p);
        double shape=grow+.014*settle*blend;
        root.Opacity=reveal;
        scale.CenterX=Capsule.AlignOffsetX(root.Width,ui.CompactW,position)+ui.CompactW/2;
        scale.CenterY=bottom?root.Height:0;
        scale.ScaleX=scale.ScaleY=.91+.09*reveal;
        shift.Y=(bottom?22:-22)*(1-reveal);
        ui.morphTargetW=ui.CardWidth;ui.morphTargetH=ui.CardHeight;
        ui.morphCurW=ui.CompactW+(ui.morphTargetW-ui.CompactW)*shape;
        ui.morphCurH=ui.CompactH+(ui.morphTargetH-ui.CompactH)*shape;
        ui.morphCurR=ui.CompactH/2+(ui.TargetRadius-ui.CompactH/2)*grow;
        ui.morphTargetAlpha=SmoothStep(.39,.86,p);
        ui.morphSlideY=(bottom?6:-6)*(1-grow);
        ui.InvalidateVisual();
    }
    void AdvanceIdleMotion(double t){
        bool entering=idleDirection>0;
        double p=idleFrom+(t-idleStart)/(entering?IdleEnterSeconds:-IdleExitSeconds);
        if(IdleMotionEnabled && (entering?p<1:p>0)){
            ApplyIdleProgress(Math.Max(0,Math.Min(1,p)));
            return;
        }
        StopMorph(entering);
        if(entering)SetMousePassThrough(false);
        else{
            pointerInside=false;
            CollapseToCompact(t,true);
        }
    }
    void StopMorph(bool applyFinal){
        if(idleDirection!=0){
            idleDirection=0;
            root.Opacity=scale.ScaleX=scale.ScaleY=1;
            shift.Y=0;
        }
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
        if(idleDirection!=0){AdvanceIdleMotion(Now);return;}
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
    bool refreshing;
    void Refresh(){
        if(refreshing)return;
        refreshing=true;
        try{RefreshFrame();}finally{refreshing=false;}
    }
    // Offline checks feed the same tick, presentation and hide/reset path without a desktop HWND.
    sealed class FrameSample {
        internal double time;
        internal long now;
        internal Desktop.Display display;
        internal Drawing.Point cursor;
        internal Drawing.Rectangle bounds;
        internal bool visible,held,escapeDown,systemMotion=true;
    }
    FrameSample simulatedFrame;
    void RefreshFrame(){
        var sample=simulatedFrame;
        double t=Now;
        double dtMs=lastTickTime>0?Math.Min(250,(t-lastTickTime)*1000.0):50;
        lastTickTime=t;
        if(sample==null && t>=nextPing){transport.Ping();nextPing=t+15;}
        if(options==null){timer.Interval=TimeSpan.FromMilliseconds(750);return;}
        CheckAutoOpenApprovals();
        int pending=PendingApprovalCount();
        string status=pending>0?"Kettu Pulse · 待审批 "+pending:"Kettu Pulse";
        if(tray.Text!=status)tray.Text=status;
        bool wasVisible=sample==null?IsVisible:sample.visible;
        // One physical point per tick, shared by monitor selection and the hit test.
        Drawing.Point cur=sample==null?Drawing.Point.Empty:sample.cursor;
        bool cursorValid=sample!=null || Desktop.GetCursorPos(out cur);
        if(!cursorValid)idleSince=dwellSince=-1;
        var display=sample!=null?sample.display:
            !cursorValid && options.Monitor=="cursor" && lastDisplay.work.Width>0?lastDisplay:Desktop.Target(options.Monitor,cur);
        var edge=Desktop.IdleEdge(display,ui.CompactW,ui.CompactH,options.Scale,position,bottom);
        Func<bool> held=sample==null?(Func<bool>)InputHeld:()=>sample.held;
        if(cursorValid && wasVisible && (sample!=null || hwnd!=IntPtr.Zero)){
            bool lDown=sample==null && (GetAsyncKeyState(VK_LBUTTON)&0x8000)!=0;
            bool rDown=sample==null && (GetAsyncKeyState(VK_RBUTTON)&0x8000)!=0;
            bool escDown=sample!=null?sample.escapeDown:(GetAsyncKeyState(VK_ESCAPE)&0x8000)!=0;
            bool outsideClick=(lDown && !lastLeftDown) || (rDown && !lastRightDown);
            bool escPressed=escDown && !lastEscDown;
            lastLeftDown=lDown;lastRightDown=rDown;lastEscDown=escDown;
            if(escPressed && !menu.Visible)HandleEscape();
            var bounds=sample==null?ActiveHoverRect(display):sample.bounds;
            StepHover(t,cur,t*1000,bounds,lDown || rDown,outsideClick,PanelMenuOpen,edge,held);
        }else{
            lastLeftDown=lastRightDown=lastEscDown=false;
        }
        TickToasts(t,dtMs);
        bool wasExpanded=ui.expanded;
        bool wasGrown=ui.IsGrown;
        bool wasApproval=ui.approvalOpen;
        bool wasMinimal=ui.MinimalBar;
        double prevW=ui.morphing?ui.morphCurW:(lastStaticW>0?lastStaticW:ui.CardWidth);
        double prevH=ui.morphing?ui.morphCurH:(lastStaticH>0?lastStaticH:ui.CardHeight);
        double prevR=ui.morphing?ui.morphCurR:(lastStaticR>0?lastStaticR:ui.TargetRadius);
        ImageSource ghost=null;
        bool watchEdge=cursorValid && StepIdle(t,display,cur,wasVisible,menu.Visible,held);
        lastDisplay=display;
        bool interrupted=idleDirection!=0 && !idleAwake;
        if(interrupted)StopMorph(false);
        else if(idleDirection!=0)AdvanceIdleMotion(t); // also finish if composition ticks stall
        // Only snapshot the outgoing visual when a size/mode transition is about to fire (zero steady-state cost!).
        bool willAnimate=sample==null && wasVisible && ui.Animate && !wasMinimal && !interrupted && idleDirection==0;
        bool wantToast=BlocksHover;
        bool expectExpanded=approvalOpen || (explicitPinned && !approvalOpen && t>=dodgeUntil) ||
            (t<demoUntil && t>=dodgeUntil) || (t<listUntil && CanExpand && t>=dodgeUntil) ||
            (!wantToast && hover && t>=dodgeUntil) || (state.Waiting>0 && t<state.expandUntil && t>=dodgeUntil);
        bool expectGrown=!expectExpanded && !approvalOpen && activeToast!=null &&
            activeToast.Kind!="done" && activeToast.Kind!="ended" && (hover || ui.appearance.Mode!=PulseMode.Minimal);
        bool likelyModeChange=expectExpanded!=wasExpanded || expectGrown!=wasGrown || approvalOpen!=wasApproval;
        if(willAnimate && likelyModeChange)ghost=CaptureGhost(prevW,prevH);
        if(display.work.Width<=0 || !Present(t,display.fullscreen,sample==null?(long?)null:sample.now)){
            StopMorph(false);
            // A card first seen while hidden must still surface once the monitor is available.
            if(PendingApprovalCount()>0)autoShownTokens.Clear();
            if(approvalOpen)CloseApproval(false);
            if(sample!=null)sample.visible=false;
            else if(IsVisible)Hide();
            hover=pointerInside=explicitPinned=navHoverRetain=requireLeaveBeforeHover=false;dwellSince=-1;outsideSince=-1;openerMode=OpenerMode.None;
            ReleaseAllCapture();
            SetInteractiveFocus(false);
            SetMousePassThrough(true);
            ui.job=null;ui.others=Empty;ui.expanded=ui.explicitPinned=false;ui.dwellActive=false;ui.selectedIndex=-1;ui.activeToast=null;ui.UpdateHoverRow(null);
            warmZone=false;
            timer.Interval=TimeSpan.FromMilliseconds(t<navigationUntil?Math.Min(300,Math.Max(16,(navigationUntil-t)*1000)):
                idleSince>=0?40:watchEdge?80:300);
            return;
        }
        double units=display.dpi/96.0;
        double edgeDist=bottom?Math.Abs(display.work.Bottom-cur.Y):Math.Abs(cur.Y-display.work.Top);
        bool inMonitorX=cursorValid && cur.X>=display.work.Left && cur.X<=display.work.Right;
        double enterPx=160*units, exitPx=200*units;
        warmZone=inMonitorX && (warmZone?edgeDist<=exitPx:edgeDist<=enterPx);
        var sig=ui.Signal;
        bool movingSignal=ui.Animate && (sig==PulseSignal.Working || sig==PulseSignal.Thinking || sig==PulseSignal.Reply || sig==PulseSignal.Waiting);
        if(ui.expanded || ui.IsGrown || ui.approvalOpen || dwellSince>=0 || pointerInside || ui.activeToast!=null){
            timer.Interval=TimeSpan.FromMilliseconds(movingSignal || ui.IsGrown || ui.activeToast!=null || dwellSince>=0?33:idleAwake?65:120);
        }else if(warmZone || movingSignal){
            timer.Interval=TimeSpan.FromMilliseconds(33);
        }else{
            timer.Interval=TimeSpan.FromMilliseconds(180);
        }
        if(idleDirection!=0)timer.Interval=TimeSpan.FromMilliseconds(33);
        if(sample!=null && !ui.canvasMode){sample.visible=true;return;}
        bool modeChanged=!wasVisible || ui.expanded!=wasExpanded || ui.IsGrown!=wasGrown || ui.approvalOpen!=wasApproval;
        if(ui.canvasMode && sample==null){
            EnsureCanvasPlaced(display);
            SyncApprovalMargin(ui.CardWidth,ui.CardHeight);
        }
        if(!wasVisible){
            if(idleAwake && IdleMotionEnabled)BeginIdleMotion(t,1);
            else StopMorph(false);
            if(!ui.canvasMode)Position(display);
            double opacity=Opacity;
            Opacity=0;
            if(sample!=null)sample.visible=true;
            else Show();
            // Show can restore the previous native placement after a hidden monitor/DPI change.
            if(sample==null){
                if(ui.canvasMode){lastPlacedDpi=0;EnsureCanvasPlaced(display);}
                else Position(display);
            }
            Opacity=opacity;
            lastStaticW=ui.CardWidth;lastStaticH=ui.CardHeight;lastStaticR=ui.TargetRadius;
            return;
        }
        if(interrupted){
            lastStaticW=ui.CardWidth;lastStaticH=ui.CardHeight;lastStaticR=ui.TargetRadius;
        }
        if(idleDirection!=0 || interrupted || sample!=null)return;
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
                prevW=ui.CompactW;prevH=16;prevR=10;ghost=null;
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

    void Dispatch(Action action){
        if(Dispatcher.HasShutdownStarted)return;
        try{Dispatcher.Invoke(action,DispatcherPriority.Normal);}
        catch(OperationCanceledException){if(!Dispatcher.HasShutdownStarted)throw;}
    }
    void StartNative(Action closed){
        remoteTimer.Tick+=PollRemote;
        transport.Sync+=frame=>Dispatch(()=>ReceiveFrame(frame));
        transport.Result+=result=>Dispatch(()=>ApplyResult(result));
        transport.Closed+=delegate{
            if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(closed);
        };
        transport.Start();
    }
    [STAThread] public static int Main(string[] args){
        Desktop.Initialize();
        if(args.Length>0 && (args[0]=="--test" || args[0]=="--check"))return Checks.Run(args.Length>1?args[1]:null);
        // Share 1.4's mutex so an older companion also excludes the native one.
        bool first;
        using(var gate=new Mutex(true,@"Local\KettuPulse.Desktop.v1",out first)){
            if(!first)return 0;
            try{
                using(var input=Console.OpenStandardInput())
                using(var output=Console.OpenStandardOutput()){
                    if(input==Stream.Null || !Console.IsInputRedirected){
                        Forms.MessageBox.Show("1.5.2 由 Kettu 自动托管启动，无需手动运行","Kettu Pulse");
                        return 0;
                    }
                    if(output==Stream.Null || !Console.IsOutputRedirected)return 1;
                    using(var channel=new NativeStdio(input,output)){
                        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                        var pulse=new Pulse(channel,false);
                        try{pulse.StartNative(()=>app.Shutdown());app.Run();}
                        finally{pulse.Cleanup();}
                    }
                }
            }finally{gate.ReleaseMutex();}
        }
        return 0;
    }
}
