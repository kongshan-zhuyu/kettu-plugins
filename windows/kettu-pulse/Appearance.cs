using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Forms=System.Windows.Forms;

enum PulseMode { Classic, Flow, Minimal }
enum PulseSignal { Neutral, Thinking, Reply, Working, Waiting, Success, Error }

sealed class Appearance {
    internal PulseMode Mode;
    internal bool Motion=true;
    internal int Brightness=100, Speed=100;
    internal static readonly int[] Levels={40,70,100,125,150};
    internal static readonly int[] Rates={50,75,100,150,200};

    internal static Appearance Load(string path){
        try{
            if(new FileInfo(path).Length>128)return new Appearance();
            var parts=File.ReadAllText(path).Split('|');
            PulseMode mode;
            bool motion;
            int brightness,speed;
            if(parts.Length==4 && Enum.TryParse(parts[0],out mode) && Enum.IsDefined(typeof(PulseMode),mode) &&
                Boolean.TryParse(parts[1],out motion) && Int32.TryParse(parts[2],out brightness) &&
                Int32.TryParse(parts[3],out speed) && Levels.Contains(brightness) && Rates.Contains(speed))
                return new Appearance{Mode=mode,Motion=motion,Brightness=brightness,Speed=speed};
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return new Appearance();
    }
    internal void Save(string path){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path,String.Join("|",Mode,Motion,Brightness,Speed));
    }
}

partial class Capsule {
    internal Appearance appearance=new Appearance();
    internal bool keyboardFocus, revealToast, bandBottom;
    internal bool ShowSingleTools {get{return hoverPoint.HasValue || keyboardFocus || explicitPinned;}}
    internal bool MinimalBar {get{return appearance.Mode==PulseMode.Minimal && !expanded && !approvalOpen && approvalCount==0 && !IsGrown;}}
    internal bool Animate {get{return appearance.Motion && SystemParameters.ClientAreaAnimation;}}
    internal static PulseSignal Outcome(string result){
        switch(result){
            case "error":return PulseSignal.Error;
            case "end_turn":return PulseSignal.Success;
            default:return PulseSignal.Neutral;
        }
    }
    internal PulseSignal SignalFor(Job entry){
        if(entry==null)return PulseSignal.Neutral;
        if(entry.Waiting)return PulseSignal.Waiting;
        if(entry.Ended){
            var live=LiveRow(entry);
            if(live==null || live.at<entry.startedAt.GetValueOrDefault() || live.at<now-15000 || live.at>now+1000)
                return PulseSignal.Neutral;
            return Outcome(live.outcome);
        }
        if(entry.status=="idle")return PulseSignal.Neutral;
        switch(entry.phase){
            case "think":return PulseSignal.Thinking;
            case "write":return PulseSignal.Reply;
            default:return PulseSignal.Working;
        }
    }
    internal PulseSignal Signal {
        get{
            if(approvalCount>0)return PulseSignal.Waiting;
            if(LiveActivity && CompletionNotice)return SignalFor(job);
            if(MinimalBar && job!=null && (job.Waiting || PlanFraction.HasValue))return SignalFor(job);
            if(activeToast!=null)return NoticeSignal(activeToast.Kind);
            if(!String.IsNullOrEmpty(inlineWhisperText))return NoticeSignal(inlineWhisperKind);
            return SignalFor(job);
        }
    }
    static PulseSignal NoticeSignal(string kind){
        return kind=="error"?PulseSignal.Error:kind=="done"?PulseSignal.Success:
            kind=="limit"?PulseSignal.Waiting:PulseSignal.Neutral;
    }
    internal double? PlanFraction {
        get{
            if(!options.ShowPlan || job==null || job.Ended || job.SummaryOnly || approvalCount>0)return null;
            // The compact strip represents the selected job. A list has no common denominator.
            if(!MinimalBar && (TotalRows>1 || (long)active+waiting+removed>1))return null;
            if(!MinimalBar && (activeToast!=null || !String.IsNullOrEmpty(inlineWhisperText)) &&
                !(LiveActivity && CompletionNotice))return null;
            var p=job.plan;
            if(p==null || p.total<=0 || p.done<0 || p.done>p.total)return null;
            return (double)p.done/p.total;
        }
    }
    static readonly string[] BandStart={"909AAE","7396FF","508AFF","13C0CB","FF953E","32C77C","FE5867"};
    static readonly string[] BandEnd={"BAC4D5","B47AFF","4DEFFF","50F1AC","FFCC77","8AFFAC","FF7963"};
    PulseSignal lastSignal;
    double signalStart;
    double lastEndUntil,lastToastStart;
    static readonly string[] SolidBand={"52617A","6844CE","1759CE","007977","D95400","087744","CC243B"};
    void DrawMinimal(DrawingContext dc,double w,double h,PulseSignal signal,double age){
        double y=bandBottom?h-5:0;
        var ratio=PlanFraction;
        var color=Ink(SolidBand[(int)signal]).Color;
        double brightness=.6+.004*appearance.Brightness;
        var fill=new SolidColorBrush(Color.FromRgb((byte)(color.R*brightness),
            (byte)(color.G*brightness),(byte)(color.B*brightness)));
        double phase=Animate?.5-.5*Math.Cos(age*Math.PI/1.6):.5;
        if(ratio.HasValue){
            // Opaque track and fill. Only the small highlight moves inside the completed part.
            Box(dc,0,y,w,5,2,"172239");
            var track=new Rect(1,y+1,w-2,3);
            dc.PushClip(new RectangleGeometry(track,1,1));
            dc.DrawRectangle(Ink("EFF5FF"),null,track);
            double done=track.Width*ratio.Value;
            if(done>0){
                dc.PushClip(new RectangleGeometry(new Rect(1,y+1,done,3)));
                dc.DrawRectangle(fill,null,track);
                if(Animate)dc.DrawEllipse(Ink("26FFFFFF"),null,new Point(1+done*phase,y+2.5),16,1.5);
                if(ratio.Value<1)dc.DrawRectangle(Ink("172239"),null,new Rect(done,y+1,1,3));
                dc.Pop();
            }
            dc.Pop();
            if(done==0)dc.DrawRoundedRectangle(null,new Pen(fill,1),new Rect(.5,y+.5,w-1,4),2,2);
            return;
        }
        // No plan: a floating pulse with two fading ends, never a left-anchored fill.
        Box(dc,0,y+1,w,3,1.5,"BC172239");
        double opacity=appearance.Brightness/150.0;
        if(Animate && signal==PulseSignal.Success)opacity*=Math.Max(.14,1-age/2.5);
        if(Animate && signal==PulseSignal.Error)opacity*=age<1.2?.74+.26*Math.Cos(age*10):.48;
        var accent=Ink(BandStart[(int)signal]).Color;
        var clear=Color.FromArgb(0,accent.R,accent.G,accent.B);
        var light=new LinearGradientBrush(clear,clear,0);
        light.GradientStops.Add(new GradientStop(accent,.25));
        light.GradientStops.Add(new GradientStop(Ink(BandEnd[(int)signal]).Color,.55));
        light.GradientStops.Add(new GradientStop(accent,.75));
        dc.PushOpacity(opacity);
        dc.DrawRectangle(light,null,new Rect(w*.62*phase,y,w*.38,5));
        dc.Pop();
    }
    internal void DrawBand(DrawingContext dc,double w,double h){
        if(appearance.Mode==PulseMode.Classic || approvalOpen)return;
        var signal=Signal;
        // Keep only timing markers after a notification or session goes away.
        double endUntil=ended?job.endUntil:0,toastStart=activeToast==null?0:activeToast.Started;
        if(signal!=lastSignal || lastEndUntil!=endUntil || lastToastStart!=toastStart || tick<signalStart){
            signalStart=tick;lastSignal=signal;lastEndUntil=endUntil;lastToastStart=toastStart;
        }
        double age=(tick-signalStart)*appearance.Speed/100.0;
        if(MinimalBar){DrawMinimal(dc,w,h,signal,age);return;}
        double x=Math.Ceiling(w*.10), y=h-2.5;
        double length=w-2*x, thickness=2.5;
        double? ratio=PlanFraction;
        double span=length*(ratio??1);
        var a=Ink(BandStart[(int)signal]).Color;
        var b=Ink(BandEnd[(int)signal]).Color;
        double intensity=appearance.Brightness/150.0;
        bool run=signal==PulseSignal.Working || signal==PulseSignal.Thinking || signal==PulseSignal.Reply;
        if(Animate){
            if(signal==PulseSignal.Waiting)intensity*=.72+.28*Math.Cos(age*Math.PI);
            if(signal==PulseSignal.Success)intensity*=Math.Max(.14,1-age/2.5);
            if(signal==PulseSignal.Error)intensity*=age<1.2?.74+.26*Math.Cos(age*10):.48;
        }
        Box(dc,x,y,length,thickness,1.5,"18FFFFFF");
        if(span<=0)return;
        dc.PushClip(new RectangleGeometry(new Rect(x,0,span,h)));
        dc.PushOpacity(intensity);
        var glow=new RadialGradientBrush(Color.FromArgb(88,b.R,b.G,b.B),Color.FromArgb(0,b.R,b.G,b.B)){
            Center=new Point(.5,1),GradientOrigin=new Point(.5,1),RadiusX=.5,RadiusY=1
        };
        dc.DrawRectangle(glow,null,new Rect(x,y-13,span,13));
        var band=new LinearGradientBrush(a,b,0);
        if(!ratio.HasValue && run){
            band.GradientStops[0].Color=Color.FromArgb(50,a.R,a.G,a.B);
            band.GradientStops[1].Color=Color.FromArgb(50,b.R,b.G,b.B);
            band.GradientStops.Add(new GradientStop(a,.3));
            band.GradientStops.Add(new GradientStop(b,.7));
        }
        dc.DrawRoundedRectangle(band,null,new Rect(x,y,span,thickness),1.25,1.25);
        if(run && Animate){
            double center=(age/2.6+.5)%1*1.6-.3;
            var gleam=new LinearGradientBrush();
            gleam.StartPoint=new Point(0,.5);gleam.EndPoint=new Point(1,.5);
            gleam.GradientStops.Add(new GradientStop(Colors.Transparent,0));
            gleam.GradientStops.Add(new GradientStop(b,.32));
            gleam.GradientStops.Add(new GradientStop(Colors.White,.54));
            gleam.GradientStops.Add(new GradientStop(Colors.Transparent,1));
            dc.DrawRectangle(gleam,null,new Rect(x+span*(center-.3),y,span*.6,thickness));
        }
        dc.Pop();dc.Pop();
    }
}

partial class Pulse {
    string appearancePath;
    Appearance legacyAppearance;
    void ApplyAppearance(PluginControl.Options current){
        bool native=current!=null && current.NativeAppearance;
        appearanceMenu.Available=!native;
        appearanceMenu.Enabled=!native;
        ui.appearance=native?new Appearance{
            Mode=current.CapsuleMode=="flow"?PulseMode.Flow:current.CapsuleMode=="minimal"?PulseMode.Minimal:PulseMode.Classic,
            Motion=current.CapsuleMotion,Brightness=current.BandBrightness,Speed=current.FlowSpeed
        }:legacyAppearance;
    }
    readonly Forms.ToolStripMenuItem appearanceMenu=new Forms.ToolStripMenuItem("胶囊外观");
    void AddAppearanceChoice(Forms.ToolStripMenuItem parent,string caption,Func<bool> selected,Action change){
        var item=new Forms.ToolStripMenuItem(caption);
        parent.DropDownItems.Add(item);
        item.Checked=selected();
        parent.DropDownOpening+=delegate{item.Checked=selected();};
        item.Click+=delegate{
            if(options!=null && options.NativeAppearance)return;
            change();
            try{ui.appearance.Save(appearancePath);}
            catch(IOException){AppearanceWarning();}
            catch(UnauthorizedAccessException){AppearanceWarning();}
            if(tray.Visible)Refresh();
        };
    }
    void AppearanceWarning(){
        if(tray.Visible)tray.ShowBalloonTip(3000,"Kettu Pulse","无法保存外观设置，本次运行仍然生效。",Forms.ToolTipIcon.Warning);
    }
    void InitAppearance(string path){
        appearancePath=path;
        var settings=legacyAppearance=ui.appearance=Appearance.Load(path);
        menu.Items.Add(appearanceMenu);
        string[] labels={"经典黑","流光","极简光带"};
        foreach(PulseMode mode in Enum.GetValues(typeof(PulseMode)))
            AddAppearanceChoice(appearanceMenu,labels[(int)mode],()=>settings.Mode==mode,()=>settings.Mode=mode);
        appearanceMenu.DropDownItems.Add(new Forms.ToolStripSeparator());
        AddAppearanceChoice(appearanceMenu,"启用动效",()=>settings.Motion,()=>settings.Motion=!settings.Motion);
        var brightness=new Forms.ToolStripMenuItem("光带亮度");
        var speed=new Forms.ToolStripMenuItem("流光速度");
        appearanceMenu.DropDownItems.Add(brightness);
        appearanceMenu.DropDownItems.Add(speed);
        foreach(int value in Appearance.Levels)
            AddAppearanceChoice(brightness,value+"%",()=>settings.Brightness==value,()=>settings.Brightness=value);
        foreach(int value in Appearance.Rates)
            AddAppearanceChoice(speed,(value/100.0).ToString("0.##")+"×",()=>settings.Speed==value,()=>settings.Speed=value);
    }
}
