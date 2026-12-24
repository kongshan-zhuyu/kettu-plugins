using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

partial class Pulse {
    internal const long ApprovalArmMs=300;
    readonly NativeStdio transport;
    readonly Forms.ToolStripMenuItem review;
    ApprovalCard displayedCard;
    internal Border approvalHost;
    internal bool approvalOpen, approvalExpired, approvalHadCards;
    internal long approvalArmedAt;
    string approvalSignature;
    readonly HashSet<string> autoShownTokens=new HashSet<string>(StringComparer.Ordinal);
    readonly List<TextBlock> liveDetailTexts=new List<TextBlock>();
    DispatcherTimer copyResetTimer;
    Border pressedButton;
    string pressedToken, pressedId, pressedDecision;

    static SolidColorBrush BrushOf(string hex){
        return Capsule.Ink(hex);
    }
    void InitApprovalHost(){
        approvalHost=new Border{
            Visibility=Visibility.Collapsed,
            Margin=new Thickness(16,Capsule.ApprovalHeader+8,16,12),
            HorizontalAlignment=HorizontalAlignment.Left,
            VerticalAlignment=VerticalAlignment.Top,
            Width=364,
            MaxWidth=364,
            Focusable=false,
            Background=Brushes.Transparent
        };
        approvalHost.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=DarkScrollBarStyle();
        approvalHost.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;};
        approvalHost.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;};
    }
    static Style DarkScrollBarStyle(){
        const string xaml=
            "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
            "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>" +
            "<Setter Property='Width' Value='5'/>" +
            "<Setter Property='MinWidth' Value='5'/>" +
            "<Setter Property='Margin' Value='3,2,0,2'/>" +
            "<Setter Property='Focusable' Value='False'/>" +
            "<Setter Property='Template'><Setter.Value>" +
            "<ControlTemplate TargetType='ScrollBar'>" +
            "<Grid Background='Transparent'>" +
            "<Track x:Name='PART_Track' IsDirectionReversed='True'>" +
            "<Track.Thumb><Thumb Focusable='False'><Thumb.Template>" +
            "<ControlTemplate TargetType='Thumb'>" +
            "<Border Background='#4C5364' CornerRadius='2.5'/>" +
            "</ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
            "</Track></Grid></ControlTemplate></Setter.Value></Setter></Style>";
        return (Style)System.Windows.Markup.XamlReader.Parse(xaml);
    }
    internal ApprovalCard[] CurrentPendingCards(){
        return ui.demo?new ApprovalCard[0]:state.Pending(NativeStdio.NowMs);
    }
    internal int PendingApprovalCount(){return CurrentPendingCards().Length;}
    void CancelPressed(){
        if(pressedButton!=null && pressedButton.IsMouseCaptured)pressedButton.ReleaseMouseCapture();
        pressedButton=null;pressedToken=pressedId=pressedDecision=null;
    }
    void StopCopyTimer(){
        if(copyResetTimer!=null){
            copyResetTimer.Stop();
            copyResetTimer=null;
        }
    }
    internal void ClearApprovalDetails(){
        CancelPressed();
        StopCopyTimer();
        displayedCard=null;
        ui.currentApproval=null;
        foreach(var tb in liveDetailTexts){tb.Inlines.Clear();tb.Text="";}
        liveDetailTexts.Clear();
        if(approvalHost!=null)approvalHost.Child=null;
    }
    internal void OpenApproval(){
        if(options==null || ui.demo)return;
        demoUntil=0;
        dodgeUntil=0;
        listUntil=0;
        outsideSince=-1;
        SetInteractiveFocus(false);
        SetMousePassThrough(false);
        ReleaseAllCapture();
        approvalOpen=true;
        approvalExpired=false;
        var cards=CurrentPendingCards();
        approvalHadCards=cards.Length>0;
        approvalSignature=null;
        openerMode=OpenerMode.Request;
        SyncApprovalPanel();
        if(tray.Visible)Refresh();
    }
    internal void CloseApproval(bool keepProgressExpanded){
        ClearApprovalDetails();
        ReleaseAllCapture();
        approvalOpen=false;
        approvalExpired=false;
        approvalHadCards=false;
        approvalSignature=null;
        listUntil=0;
        dwellSince=-1;
        outsideSince=-1;
        if(approvalHost!=null)approvalHost.Visibility=Visibility.Collapsed;
        ui.approvalOpen=false;
        if(keepProgressExpanded && options!=null && (pointerInside || explicitPinned)){
            hover=pointerInside;
            openerMode=explicitPinned?OpenerMode.Pinned:OpenerMode.Hover;
        }else{
            explicitPinned=false;
            hover=false;
            openerMode=OpenerMode.None;
            if(pointerInside)requireLeaveBeforeHover=true;
            SetInteractiveFocus(false);
        }
        if(tray.Visible)Refresh();
    }
    internal void ToggleApproval(){
        if(approvalOpen)CloseApproval(true);
        else OpenApproval();
    }
    void OpenApprovalFromMenu(){
        if(options==null)return;
        demoUntil=0;
        OpenApproval();
    }
    internal void CheckAutoOpenApprovals(){
        if(options==null)return;
        var cards=state.Pending(NativeStdio.NowMs);
        autoShownTokens.IntersectWith(cards.Select(c=>c.token));
        bool fresh=false;
        foreach(var card in cards)fresh|=autoShownTokens.Add(card.token);
        if(fresh && !approvalOpen){ui.demo=false;OpenApproval();}
    }
    bool Armed(ApprovalCard card,long elapsed){
        return approvalOpen && !ui.demo && transport!=null && elapsed-approvalArmedAt>=ApprovalArmMs &&
            card.Same(displayedCard) && card.Same(CurrentPendingCards().FirstOrDefault());
    }
    bool CompleteApproval(ApprovalCard card,string decision,long elapsed){
        if(!Armed(card,elapsed) || !transport.Decide(card.id,card.token,decision))return false;
        state.Sent(card);
        autoShownTokens.Clear();
        hover=false;
        requireLeaveBeforeHover=true;
        CloseApproval(explicitPinned);
        return true;
    }
    internal void ApplyResult(ApprovalResult result){
        if(!state.Acknowledge(result) || result.ok)return;
        autoShownTokens.Remove(result.token);
        if(tray.Visible)Refresh();
    }
    internal void SyncApprovalPanel(){
        if(approvalHost==null)return;
        if(!approvalOpen){
            ui.currentApproval=null;
            if(approvalHost.Visibility!=Visibility.Collapsed)approvalHost.Visibility=Visibility.Collapsed;
            return;
        }
        double pad=ui.Pad;
        double innerW=Math.Max(200,ui.CardWidth-pad*2);
        approvalHost.Width=innerW;
        approvalHost.MaxWidth=innerW;
        var cards=CurrentPendingCards();
        if(cards.Length>0){
            approvalHadCards=true;
            approvalExpired=false;
            var card=cards[0];
            ui.currentApproval=card;
            string sig="card:"+cards.Length+":"+ui.TitlesVisible+":"+ui.SizeTier+":"+card.verifiedSession;
            if(sig!=approvalSignature || !card.Same(displayedCard)){
                ClearApprovalDetails();
                displayedCard=card;
                ui.currentApproval=card;
                approvalHost.Child=BuildSingleCardView(card,cards.Length);
                approvalArmedAt=clock.ElapsedMilliseconds;
                approvalSignature=sig;
            }
            MeasureDrawerHeight(innerW,210,430);
        }else{
            ui.currentApproval=null;
            if(approvalHadCards)approvalExpired=true;
            if(approvalExpired){
                if(approvalSignature!="expired"){
                    ClearApprovalDetails();
                    approvalHost.Child=BuildExpiredView();
                    approvalSignature="expired";
                }
                MeasureDrawerHeight(innerW,110,220);
            }else{
                if(approvalSignature!="empty"){
                    ClearApprovalDetails();
                    approvalHost.Child=BuildEmptyView();
                    approvalSignature="empty";
                }
                MeasureDrawerHeight(innerW,64,150);
            }
        }
        approvalHost.Visibility=Visibility.Visible;
        SyncApprovalMargin(ui.CardWidth,ui.CardHeight);
    }
    void MeasureDrawerHeight(double innerW,double minH,double maxH){
        var child=approvalHost.Child as FrameworkElement;
        if(child==null){ui.approvalDrawerHeight=minH;return;}
        child.Width=innerW;
        child.MaxWidth=innerW;
        child.Measure(new Size(innerW,double.PositiveInfinity));
        ui.approvalDrawerHeight=Math.Max(minH,Math.Min(maxH,Math.Ceiling(child.DesiredSize.Height)+20));
    }
    TextBlock DetailText(string text,double size,string color,bool medium,bool mono=false){
        var tb=new TextBlock{
            Text=text??"",
            FontSize=size,
            Foreground=BrushOf(color),
            FontWeight=medium?UiFonts.MediumWeight:FontWeights.Normal,
            FontFamily=mono?UiFonts.MonoFamily:UiFonts.UiFamily,
            TextWrapping=TextWrapping.Wrap,
            LineHeight=size*1.48,
            Focusable=false
        };
        liveDetailTexts.Add(tb);
        return tb;
    }
    Border MakeQuietLink(string text,Action onClick){
        var b=new Border{
            Background=Brushes.Transparent,
            CornerRadius=new CornerRadius(7),
            Padding=new Thickness(6,5,6,5),
            Margin=new Thickness(-6,0,0,0),
            Cursor=Cursors.Hand,
            Focusable=false,
            Child=new TextBlock{
                Text=text,FontSize=12,FontFamily=UiFonts.UiFamily,
                Foreground=BrushOf("9EA8B8"),Focusable=false
            }
        };
        bool down=false;
        b.MouseEnter+=delegate{b.Background=BrushOf("16FFFFFF");((TextBlock)b.Child).Foreground=BrushOf("EEF1F6");};
        b.MouseLeave+=delegate{if(!down){b.Background=Brushes.Transparent;((TextBlock)b.Child).Foreground=BrushOf("9EA8B8");}};
        b.MouseLeftButtonDown+=(s,e)=>{
            if(e.StylusDevice!=null || e.ChangedButton!=MouseButton.Left || Mouse.LeftButton!=MouseButtonState.Pressed)return;
            down=true;b.CaptureMouse();e.Handled=true;
        };
        b.LostMouseCapture+=delegate{down=false;b.Background=Brushes.Transparent;((TextBlock)b.Child).Foreground=BrushOf("9EA8B8");};
        b.MouseLeftButtonUp+=(s,e)=>{
            e.Handled=true;
            bool ok=down && b.IsMouseCaptured && b.IsMouseOver && new Rect(b.RenderSize).Contains(e.GetPosition(b));
            down=false;
            if(b.IsMouseCaptured)b.ReleaseMouseCapture();
            b.Background=Brushes.Transparent;
            if(ok && onClick!=null)onClick();
        };
        return b;
    }
    Border MakeNavButton(string text,bool primary,Action onClick){
        var normal=BrushOf(primary?"F5B971":"1E222C");
        var hoverBg=BrushOf(primary?"F8C688":"292F3D");
        var borderBrush=BrushOf(primary?"00000000":"24FFFFFF");
        var fg=BrushOf(primary?"261708":"E2E8F0");
        var b=new Border{
            Background=normal,
            BorderBrush=borderBrush,
            BorderThickness=new Thickness(primary?0:1),
            CornerRadius=new CornerRadius(8),
            Padding=new Thickness(13,6,13,6),
            Cursor=Cursors.Hand,
            Focusable=false,
            Child=new TextBlock{
                Text=text,FontSize=12,FontFamily=UiFonts.UiFamily,
                FontWeight=primary?FontWeights.SemiBold:UiFonts.MediumWeight,
                Foreground=fg,Focusable=false
            }
        };
        bool down=false;
        b.MouseEnter+=delegate{b.Background=hoverBg;};
        b.MouseLeave+=delegate{if(!down)b.Background=normal;};
        b.MouseLeftButtonDown+=(s,e)=>{
            if(e.StylusDevice!=null || e.ChangedButton!=MouseButton.Left || Mouse.LeftButton!=MouseButtonState.Pressed)return;
            down=true;b.CaptureMouse();e.Handled=true;
        };
        b.LostMouseCapture+=delegate{down=false;b.Background=normal;};
        b.MouseLeftButtonUp+=(s,e)=>{
            e.Handled=true;
            bool ok=down && b.IsMouseCaptured && b.IsMouseOver && new Rect(b.RenderSize).Contains(e.GetPosition(b));
            down=false;
            if(b.IsMouseCaptured)b.ReleaseMouseCapture();
            b.Background=b.IsMouseOver?hoverBg:normal;
            if(ok && onClick!=null)onClick();
        };
        return b;
    }
    Border MakeCopyButton(string commandText){
        var normalBg=BrushOf("14FFFFFF");
        var hoverBg=BrushOf("22FFFFFF");
        var normalBorder=BrushOf("1FFFFFFF");
        var normalFg=BrushOf("CBD5E1");
        var copiedBg=BrushOf("1F78D8C6");
        var copiedBorder=BrushOf("4D78D8C6");
        var copiedFg=BrushOf("78D8C6");
        var lbl=new TextBlock{
            Text="复制",FontSize=10.5,FontFamily=UiFonts.UiFamily,
            FontWeight=UiFonts.MediumWeight,Foreground=normalFg,Focusable=false
        };
        var b=new Border{
            Background=normalBg,
            BorderBrush=normalBorder,
            BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(6),
            Padding=new Thickness(8,2,8,2),
            Cursor=Cursors.Hand,
            Focusable=false,
            Child=lbl
        };
        bool copied=false, down=false;
        b.MouseEnter+=delegate{if(!copied)b.Background=hoverBg;};
        b.MouseLeave+=delegate{if(!copied && !down)b.Background=normalBg;};
        b.MouseLeftButtonDown+=(s,e)=>{
            if(e.StylusDevice!=null || e.ChangedButton!=MouseButton.Left || Mouse.LeftButton!=MouseButtonState.Pressed)return;
            down=true;b.CaptureMouse();e.Handled=true;
        };
        b.LostMouseCapture+=delegate{down=false;if(!copied)b.Background=normalBg;};
        b.MouseLeftButtonUp+=(s,e)=>{
            e.Handled=true;
            bool ok=down && b.IsMouseCaptured && b.IsMouseOver && new Rect(b.RenderSize).Contains(e.GetPosition(b));
            down=false;
            if(b.IsMouseCaptured)b.ReleaseMouseCapture();
            if(!ok)return;
            try{Clipboard.SetText(commandText??"");}catch{return;}
            copied=true;
            lbl.Text="✓ 已复制";
            lbl.Foreground=copiedFg;
            b.Background=copiedBg;
            b.BorderBrush=copiedBorder;
            StopCopyTimer();
            copyResetTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1500)};
            copyResetTimer.Tick+=delegate{
                StopCopyTimer();
                copied=false;
                lbl.Text="复制";
                lbl.Foreground=normalFg;
                b.Background=b.IsMouseOver?hoverBg:normalBg;
                b.BorderBrush=normalBorder;
            };
            copyResetTimer.Start();
        };
        return b;
    }
    bool MatchesPress(Border button,ApprovalCard card,string decision){
        return pressedButton==button && pressedToken==card.token && pressedId==card.id && pressedDecision==decision;
    }
    Border MakeDecisionButton(ApprovalCard card,string label,string decision,bool primary){
        bool isDeny=decision=="deny";
        var normal=BrushOf(primary?"F5B971":"1E222C");
        var hoverBg=BrushOf(primary?"F8C688":(isDeny?"24F87171":"292F3D"));
        var pressBg=BrushOf(primary?"E5A85D":"38F87171");
        var normalBorder=BrushOf(primary?"00000000":"24FFFFFF");
        var hoverBorder=BrushOf(primary?"00000000":(isDeny?"4DF87171":"34FFFFFF"));
        var normalFg=BrushOf(primary?"261708":"E2E8F0");
        var hoverFg=BrushOf(primary?"261708":(isDeny?"FCA5A5":"EEF1F6"));
        var tb=new TextBlock{
            Text=label,FontSize=12,FontFamily=UiFonts.UiFamily,
            FontWeight=primary?FontWeights.SemiBold:UiFonts.MediumWeight,
            Foreground=normalFg,Focusable=false
        };
        // Never use a WPF Button or Click handler: keyboard/UIA Invoke must never approve or deny.
        var b=new Border{
            Background=normal,
            BorderBrush=normalBorder,
            BorderThickness=new Thickness(primary?0:1),
            CornerRadius=new CornerRadius(8),
            Padding=new Thickness(13,6,13,6),
            Cursor=Cursors.Hand,
            Focusable=false,
            Child=tb
        };
        b.MouseEnter+=delegate{
            if(pressedButton!=b){
                b.Background=hoverBg;
                b.BorderBrush=hoverBorder;
                tb.Foreground=hoverFg;
            }
        };
        b.MouseLeave+=delegate{
            if(pressedButton!=b){
                b.Background=normal;
                b.BorderBrush=normalBorder;
                tb.Foreground=normalFg;
            }
        };
        b.MouseLeftButtonDown+=(s,e)=>{
            e.Handled=true;
            if(e.StylusDevice!=null || e.ChangedButton!=MouseButton.Left || Mouse.LeftButton!=MouseButtonState.Pressed)return;
            if(!Armed(card,clock.ElapsedMilliseconds))return;
            CancelPressed();
            if(!b.CaptureMouse())return;
            pressedButton=b;pressedToken=card.token;pressedId=card.id;pressedDecision=decision;
            b.Background=pressBg;
            if(isDeny)tb.Foreground=hoverFg;
        };
        b.LostMouseCapture+=delegate{
            if(pressedButton==b){
                b.Background=normal;
                b.BorderBrush=normalBorder;
                tb.Foreground=normalFg;
                CancelPressed();
            }
        };
        b.MouseLeftButtonUp+=(s,e)=>{
            e.Handled=true;
            bool matched=e.StylusDevice==null && e.ChangedButton==MouseButton.Left && Mouse.LeftButton==MouseButtonState.Released &&
                MatchesPress(b,card,decision) && b.IsMouseCaptured && b.IsMouseOver &&
                new Rect(b.RenderSize).Contains(e.GetPosition(b));
            b.Background=b.IsMouseOver?hoverBg:normal;
            b.BorderBrush=b.IsMouseOver?hoverBorder:normalBorder;
            tb.Foreground=b.IsMouseOver?hoverFg:normalFg;
            if(b.IsMouseCaptured)b.ReleaseMouseCapture();
            CancelPressed();
            if(!matched)return;
            CompleteApproval(card,decision,clock.ElapsedMilliseconds);
        };
        return b;
    }
    static ScrollViewer MakeScrollBox(UIElement content,double minHeight,double maxHeight){
        var sv=new ScrollViewer{
            Content=content,
            MinHeight=minHeight,
            MaxHeight=maxHeight,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            CanContentScroll=false,
            Focusable=false
        };
        sv.PreviewMouseWheel+=(s,e)=>{
            if(sv.ScrollableHeight>0){
                sv.ScrollToVerticalOffset(sv.VerticalOffset-e.Delta/3.0);
                e.Handled=true;
            }
        };
        return sv;
    }
    static UIElement MakePulseIcon(){
        var path=new System.Windows.Shapes.Path{
            Data=Geometry.Parse("M 1,7 L 4,7 L 6,2 L 8.5,12 L 10.5,5.5 L 12,7 L 14,7"),
            Stroke=BrushOf("9EA8B8"),
            StrokeThickness=1.35,
            StrokeStartLineCap=PenLineCap.Round,
            StrokeEndLineCap=PenLineCap.Round,
            StrokeLineJoin=PenLineJoin.Round,
            Width=15,
            Height=14,
            VerticalAlignment=VerticalAlignment.Center,
            Margin=new Thickness(0,0,7,0),
            Focusable=false
        };
        return path;
    }
    static Border MakeBotBadgeControl(){
        return new Border{
            Width=24,
            Height=16,
            Background=BrushOf("24A7A0F0"),
            BorderBrush=BrushOf("52B9B1FA"),
            BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(4.5),
            Margin=new Thickness(0,0,7,0),
            VerticalAlignment=VerticalAlignment.Center,
            Focusable=false,
            Child=new TextBlock{
                Text="BOT",
                FontSize=8,
                FontWeight=FontWeights.Bold,
                FontFamily=UiFonts.UiFamily,
                Foreground=BrushOf("DAD5FF"),
                HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Center,
                Focusable=false
            }
        };
    }
    string ResolveVerifiedSourcePrefix(ApprovalCard card){
        if(!ui.TitlesVisible)return "已核实会话";
        if(state.Groups!=null && state.Groups.Bots!=null && !String.IsNullOrEmpty(card.sessionId)){
            foreach(var g in state.Groups.Bots){
                bool match=(g.Main!=null && g.Main.id==card.sessionId) ||
                    g.Children.Any(c=>c.id==card.sessionId);
                if(match && g.Bot!=null){
                    string bn=SessionTitles.Clean(g.Bot.name);
                    if(!String.IsNullOrEmpty(bn))return bn+"派发";
                }
            }
        }
        return "研发管家派发";
    }
    UIElement BuildSingleCardView(ApprovalCard card,int totalCount){
        var outer=new StackPanel{Orientation=Orientation.Vertical,Focusable=false};
        string cleanTitle=ui.TitlesVisible?SessionTitles.Clean(card.title):null;

        // 1. Source row + optional unverified warning strip
        var sourceRow=new DockPanel{Margin=new Thickness(0,2,0,0),LastChildFill=true,Focusable=false};
        if(card.verifiedSession){
            var badge=MakeBotBadgeControl();
            DockPanel.SetDock(badge,Dock.Left);
            sourceRow.Children.Add(badge);
            var prefix=new TextBlock{
                Text=ResolveVerifiedSourcePrefix(card),
                FontSize=11.5,Foreground=BrushOf("B7B2E8"),FontWeight=UiFonts.MediumWeight,
                FontFamily=UiFonts.UiFamily,VerticalAlignment=VerticalAlignment.Center,
                Margin=new Thickness(0,0,7,0),Focusable=false
            };
            DockPanel.SetDock(prefix,Dock.Left);
            sourceRow.Children.Add(prefix);
            var titleTb=DetailText(!String.IsNullOrEmpty(cleanTitle)?cleanTitle:"隐私模式已隐藏标题",12,"EEF1F6",true);
            titleTb.TextTrimming=TextTrimming.CharacterEllipsis;
            titleTb.TextWrapping=TextWrapping.NoWrap;
            titleTb.VerticalAlignment=VerticalAlignment.Center;
            sourceRow.Children.Add(titleTb);
            outer.Children.Add(sourceRow);
            sourceRow.Margin=new Thickness(0,2,0,10);
        }else{
            var icon=MakePulseIcon();
            DockPanel.SetDock(icon,Dock.Left);
            sourceRow.Children.Add(icon);
            var kicker=new TextBlock{
                Text="会话标题",FontSize=11.5,Foreground=BrushOf("8E97A8"),
                FontFamily=UiFonts.UiFamily,VerticalAlignment=VerticalAlignment.Center,
                Margin=new Thickness(0,0,7,0),Focusable=false
            };
            DockPanel.SetDock(kicker,Dock.Left);
            sourceRow.Children.Add(kicker);
            var titleTb=DetailText(!String.IsNullOrEmpty(cleanTitle)?cleanTitle:"已隐藏（隐私模式）",
                12,!String.IsNullOrEmpty(cleanTitle)?"EEF1F6":"7F8A9C",!String.IsNullOrEmpty(cleanTitle));
            titleTb.TextTrimming=TextTrimming.CharacterEllipsis;
            titleTb.TextWrapping=TextWrapping.NoWrap;
            titleTb.VerticalAlignment=VerticalAlignment.Center;
            sourceRow.Children.Add(titleTb);
            outer.Children.Add(sourceRow);

            // Warm amber unverified warning banner (2px #E9AE60 left bar + #14F5A62B bg)
            var warnBanner=new Border{
                Background=BrushOf("14F5A62B"),
                BorderBrush=BrushOf("E9AE60"),
                BorderThickness=new Thickness(2,0,0,0),
                CornerRadius=new CornerRadius(0,6,6,0),
                Padding=new Thickness(10,6,10,6),
                Margin=new Thickness(0,8,0,10),
                Focusable=false,
                Child=new TextBlock{
                    Text="仅收到会话标题，请在 Kettu 核对来源",
                    FontSize=11.5,
                    Foreground=BrushOf("F2BD83"),
                    FontFamily=UiFonts.UiFamily,
                    TextWrapping=TextWrapping.Wrap,
                    Focusable=false
                }
            };
            outer.Children.Add(warnBanner);
        }

        // 2. Code verification box (#0E1117 bg + 1px #17FFFFFF border + 10px radius)
        var codeInner=new StackPanel{Orientation=Orientation.Vertical,Focusable=false};

        // Upper: 涉及路径 + right request ID
        var pathSection=new StackPanel{Orientation=Orientation.Vertical,Margin=new Thickness(11,9,11,9),Focusable=false};
        var pathHeader=new DockPanel{LastChildFill=true,Margin=new Thickness(0,0,0,5),Focusable=false};
        var reqId=new TextBlock{
            Text=card.id??"",FontSize=10.5,Foreground=BrushOf("64748B"),
            FontFamily=UiFonts.MonoFamily,VerticalAlignment=VerticalAlignment.Center,Focusable=false
        };
        liveDetailTexts.Add(reqId);
        DockPanel.SetDock(reqId,Dock.Right);
        pathHeader.Children.Add(reqId);
        pathHeader.Children.Add(new TextBlock{
            Text="涉及路径",FontSize=11,Foreground=BrushOf("7F8A9C"),
            FontFamily=UiFonts.UiFamily,VerticalAlignment=VerticalAlignment.Center,Focusable=false
        });
        pathSection.Children.Add(pathHeader);
        if(card.paths!=null && card.paths.Length>0){
            var pathsBlock=DetailText(String.Join("\n",card.paths),11.5,"CBD5E1",false,true);
            pathSection.Children.Add(MakeScrollBox(pathsBlock,0,52));
        }else{
            pathSection.Children.Add(new TextBlock{
                Text="未提供路径",FontSize=11.5,Foreground=BrushOf("64748B"),
                FontFamily=UiFonts.UiFamily,Focusable=false
            });
        }
        codeInner.Children.Add(pathSection);

        // Hairline divider inside code box
        codeInner.Children.Add(new Border{Height=1,Background=BrushOf("14FFFFFF"),Focusable=false});

        // Lower: 完整命令 + right Copy button + monospaced command body
        var cmdSection=new StackPanel{Orientation=Orientation.Vertical,Margin=new Thickness(11,9,11,10),Focusable=false};
        var cmdHeader=new DockPanel{LastChildFill=true,Margin=new Thickness(0,0,0,6),Focusable=false};
        var copyBtn=MakeCopyButton(card.command);
        DockPanel.SetDock(copyBtn,Dock.Right);
        cmdHeader.Children.Add(copyBtn);
        cmdHeader.Children.Add(new TextBlock{
            Text="完整命令",FontSize=11,Foreground=BrushOf("7F8A9C"),
            FontFamily=UiFonts.UiFamily,VerticalAlignment=VerticalAlignment.Center,Focusable=false
        });
        cmdSection.Children.Add(cmdHeader);
        var cmdBlock=DetailText(card.command,12,"EEF1F6",false,true);
        cmdSection.Children.Add(MakeScrollBox(cmdBlock,28,110));
        codeInner.Children.Add(cmdSection);

        outer.Children.Add(new Border{
            Background=BrushOf("0E1117"),
            BorderBrush=BrushOf("17FFFFFF"),
            BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(10),
            Focusable=false,
            Child=codeInner
        });

        // 3. Bottom action bar: left "< 返回", right action buttons
        var actions=new DockPanel{Margin=new Thickness(0,12,0,0),LastChildFill=false,Focusable=false};
        var backBtn=MakeQuietLink("< 返回",delegate{CloseApproval(true);});
        backBtn.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(backBtn,Dock.Left);
        actions.Children.Add(backBtn);

        if(card.verifiedSession){
            var allowBtn=MakeDecisionButton(card,"允许一次","allow_once",true);
            allowBtn.Margin=new Thickness(8,0,0,0);
            DockPanel.SetDock(allowBtn,Dock.Right);
            actions.Children.Add(allowBtn);
            var denyBtn=MakeDecisionButton(card,"拒绝","deny",false);
            DockPanel.SetDock(denyBtn,Dock.Right);
            actions.Children.Add(denyBtn);
        }else{
            var verifyBtn=MakeNavButton("去 Kettu 核对 ↗",true,delegate{OpenApp();});
            verifyBtn.Margin=new Thickness(8,0,0,0);
            DockPanel.SetDock(verifyBtn,Dock.Right);
            actions.Children.Add(verifyBtn);
            var denyBtn=MakeDecisionButton(card,"拒绝","deny",false);
            DockPanel.SetDock(denyBtn,Dock.Right);
            actions.Children.Add(denyBtn);
        }
        outer.Children.Add(actions);
        return outer;
    }
    UIElement BuildExpiredView(){
        var stack=new StackPanel{Orientation=Orientation.Vertical,Focusable=false};
        stack.Children.Add(new TextBlock{
            Text="已过期，返回 Kettu 处理",FontSize=13,FontWeight=UiFonts.MediumWeight,
            Foreground=BrushOf("F2BD83"),FontFamily=UiFonts.UiFamily,TextWrapping=TextWrapping.Wrap,Focusable=false
        });
        stack.Children.Add(new TextBlock{
            Text="审批详情已清除，请打开 Kettu 主窗口核实。",
            FontSize=12,Foreground=BrushOf("9EA8B8"),FontFamily=UiFonts.UiFamily,
            TextWrapping=TextWrapping.Wrap,LineHeight=18,Margin=new Thickness(0,5,0,12),Focusable=false
        });
        var row=new DockPanel{LastChildFill=false,Focusable=false};
        var back=MakeQuietLink("< 返回",delegate{CloseApproval(true);});
        DockPanel.SetDock(back,Dock.Left);
        var open=MakeNavButton("去 Kettu 核对 ↗",true,delegate{CloseApproval(false);OpenApp();});
        DockPanel.SetDock(open,Dock.Right);
        row.Children.Add(back);row.Children.Add(open);
        stack.Children.Add(row);
        return new Border{
            Background=BrushOf("0E1117"),BorderBrush=BrushOf("17FFFFFF"),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(10),Padding=new Thickness(13,12,13,12),Focusable=false,Child=stack
        };
    }
    UIElement BuildEmptyView(){
        var row=new DockPanel{LastChildFill=true,Focusable=false};
        var back=MakeQuietLink("< 返回",delegate{CloseApproval(true);});
        back.Margin=new Thickness(10,0,0,0);
        back.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(back,Dock.Right);
        row.Children.Add(back);
        var textCol=new StackPanel{Orientation=Orientation.Vertical,VerticalAlignment=VerticalAlignment.Center,Focusable=false};
        textCol.Children.Add(new TextBlock{
            Text="暂无待审批",FontSize=13,FontWeight=UiFonts.MediumWeight,
            Foreground=BrushOf("EEF1F6"),FontFamily=UiFonts.UiFamily,Focusable=false
        });
        row.Children.Add(textCol);
        return new Border{
            Background=BrushOf("0E1117"),BorderBrush=BrushOf("17FFFFFF"),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(10),Padding=new Thickness(13,10,10,10),Focusable=false,Child=row
        };
    }
}
