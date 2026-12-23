using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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
    readonly Dictionary<string,TextBlock> countdownLabels=new Dictionary<string,TextBlock>(StringComparer.Ordinal);
    Border pressedButton;
    string pressedToken, pressedId, pressedDecision;

    static SolidColorBrush BrushOf(string hex){
        return Capsule.Ink(hex);
    }
    void InitApprovalHost(){
        approvalHost=new Border{
            Visibility=Visibility.Collapsed,
            Margin=new Thickness(16,Capsule.ApprovalHeader+10,16,12),
            HorizontalAlignment=HorizontalAlignment.Left,
            VerticalAlignment=VerticalAlignment.Top,
            Width=392,
            MaxWidth=392,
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
            "<Border Background='#4C4C56' CornerRadius='2.5'/>" +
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
    internal void ClearApprovalDetails(){
        CancelPressed();
        displayedCard=null;
        foreach(var tb in liveDetailTexts){tb.Inlines.Clear();tb.Text="";}
        liveDetailTexts.Clear();
        countdownLabels.Clear();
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
            if(approvalHost.Visibility!=Visibility.Collapsed)approvalHost.Visibility=Visibility.Collapsed;
            return;
        }
        double innerW=Math.Max(200,ui.CardWidth-32);
        approvalHost.Width=innerW;
        approvalHost.MaxWidth=innerW;
        var cards=CurrentPendingCards();
        if(cards.Length>0){
            approvalHadCards=true;
            approvalExpired=false;
            var card=cards[0];
            string sig="card:"+cards.Length+":"+ui.TitlesVisible;
            if(sig!=approvalSignature || !card.Same(displayedCard)){
                ClearApprovalDetails();
                displayedCard=card;
                approvalHost.Child=BuildSingleCardView(card,cards.Length);
                approvalArmedAt=clock.ElapsedMilliseconds;
                approvalSignature=sig;
            }
            UpdateCountdowns(card);
            MeasureDrawerHeight(innerW,200,420);
        }else{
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
    }
    void MeasureDrawerHeight(double innerW,double minH,double maxH){
        var child=approvalHost.Child as FrameworkElement;
        if(child==null){ui.approvalDrawerHeight=minH;return;}
        child.Width=innerW;
        child.MaxWidth=innerW;
        child.Measure(new Size(innerW,double.PositiveInfinity));
        ui.approvalDrawerHeight=Math.Max(minH,Math.Min(maxH,Math.Ceiling(child.DesiredSize.Height)+22));
    }
    void UpdateCountdowns(ApprovalCard card){
        TextBlock label;
        if(!countdownLabels.TryGetValue(card.token,out label))return;
        long rem=Math.Max(0,(card.expiresAt-NativeStdio.NowMs+999)/1000);
        label.Text=String.Format("{0}:{1:D2}",rem/60,rem%60);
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
    static TextBlock FieldKicker(string text){
        return new TextBlock{
            Text=text,
            FontSize=11.5,
            Foreground=BrushOf("686870"),
            FontFamily=UiFonts.UiFamily,
            Margin=new Thickness(0,6,0,3),
            Focusable=false
        };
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
                Foreground=BrushOf("8E8E93"),Focusable=false
            }
        };
        bool down=false;
        b.MouseEnter+=delegate{b.Background=BrushOf("16FFFFFF");((TextBlock)b.Child).Foreground=BrushOf("F2F2F7");};
        b.MouseLeave+=delegate{if(!down){b.Background=Brushes.Transparent;((TextBlock)b.Child).Foreground=BrushOf("8E8E93");}};
        b.MouseLeftButtonDown+=(s,e)=>{
            if(e.StylusDevice!=null || e.ChangedButton!=MouseButton.Left || Mouse.LeftButton!=MouseButtonState.Pressed)return;
            down=true;b.CaptureMouse();e.Handled=true;
        };
        b.LostMouseCapture+=delegate{down=false;b.Background=Brushes.Transparent;((TextBlock)b.Child).Foreground=BrushOf("8E8E93");};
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
        var normal=BrushOf(primary?"F5F5F7":"26262A");
        var hoverBg=BrushOf(primary?"FFFFFF":"323238");
        var fg=BrushOf(primary?"0B0B0E":"EDEDF2");
        var b=new Border{
            Background=normal,
            CornerRadius=new CornerRadius(8),
            Padding=new Thickness(13,6,13,6),
            Cursor=Cursors.Hand,
            Focusable=false,
            Child=new TextBlock{
                Text=text,FontSize=12.5,FontFamily=UiFonts.UiFamily,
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
    bool MatchesPress(Border button,ApprovalCard card,string decision){
        return pressedButton==button && pressedToken==card.token && pressedId==card.id && pressedDecision==decision;
    }
    Border MakeDecisionButton(ApprovalCard card,string label,string decision,bool primary){
        var normal=BrushOf(primary?"F5F5F7":"26262A");
        var hoverBg=BrushOf(primary?"FFFFFF":"323238");
        var pressBg=BrushOf(primary?"DCDCE2":"38EA8A7D");
        var fg=BrushOf(primary?"0B0B0E":"EDEDF2");
        // Never use a WPF Button or Click handler: keyboard/UIA Invoke must never approve or deny.
        var b=new Border{
            Background=normal,
            CornerRadius=new CornerRadius(8),
            Padding=new Thickness(13,6,13,6),
            Cursor=Cursors.Hand,
            Focusable=false,
            Child=new TextBlock{
                Text=label,FontSize=12.5,FontFamily=UiFonts.UiFamily,
                FontWeight=primary?FontWeights.SemiBold:UiFonts.MediumWeight,
                Foreground=fg,Focusable=false
            }
        };
        b.MouseEnter+=delegate{if(pressedButton!=b)b.Background=hoverBg;};
        b.MouseLeave+=delegate{if(pressedButton!=b)b.Background=normal;};
        b.MouseLeftButtonDown+=(s,e)=>{
            e.Handled=true;
            if(e.StylusDevice!=null || e.ChangedButton!=MouseButton.Left || Mouse.LeftButton!=MouseButtonState.Pressed)return;
            if(!Armed(card,clock.ElapsedMilliseconds))return;
            CancelPressed();
            if(!b.CaptureMouse())return;
            pressedButton=b;pressedToken=card.token;pressedId=card.id;pressedDecision=decision;
            b.Background=pressBg;
        };
        b.LostMouseCapture+=delegate{
            if(pressedButton==b){b.Background=normal;CancelPressed();}
        };
        b.MouseLeftButtonUp+=(s,e)=>{
            e.Handled=true;
            bool matched=e.StylusDevice==null && e.ChangedButton==MouseButton.Left && Mouse.LeftButton==MouseButtonState.Released &&
                MatchesPress(b,card,decision) && b.IsMouseCaptured && b.IsMouseOver &&
                new Rect(b.RenderSize).Contains(e.GetPosition(b));
            b.Background=b.IsMouseOver?hoverBg:normal;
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
    UIElement BuildSingleCardView(ApprovalCard card,int totalCount){
        var outer=new StackPanel{Orientation=Orientation.Vertical,Focusable=false};
        var prov=new DockPanel{Margin=new Thickness(2,0,2,8),LastChildFill=true,Focusable=false};
        string remainText=totalCount>1?String.Format("1 / {0} 条 · 余 {1} 条",totalCount,totalCount-1):"1 / 1 条";
        var counter=new TextBlock{
            Text=remainText,FontSize=11.5,Foreground=BrushOf("8E8E93"),FontFamily=UiFonts.MonoFamily,
            Margin=new Thickness(8,0,0,0),Focusable=false
        };
        DockPanel.SetDock(counter,Dock.Right);
        prov.Children.Add(counter);
        prov.Children.Add(new TextBlock{
            Text="请核对来源、路径和完整命令",FontSize=11.5,Foreground=BrushOf("686870"),
            FontFamily=UiFonts.UiFamily,TextTrimming=TextTrimming.CharacterEllipsis,Focusable=false
        });
        outer.Children.Add(prov);

        var body=new StackPanel{Orientation=Orientation.Vertical,Focusable=false};
        var top=new DockPanel{LastChildFill=true,Focusable=false};
        var ttl=new TextBlock{
            FontSize=12,FontWeight=UiFonts.MediumWeight,Foreground=BrushOf("FB8A55"),
            FontFamily=UiFonts.MonoFamily,Margin=new Thickness(10,1,0,0),Focusable=false
        };
        countdownLabels[card.token]=ttl;
        DockPanel.SetDock(ttl,Dock.Right);
        top.Children.Add(ttl);
        top.Children.Add(DetailText(ui.TitlesVisible?SessionTitles.Clean(card.title)??"命令审批":"命令审批",13.5,"F2F2F7",true));
        body.Children.Add(top);

        var meta=new TextBlock{
            Margin=new Thickness(0,3,0,2),TextWrapping=TextWrapping.Wrap,LineHeight=17.5,Focusable=false
        };
        meta.Inlines.Add(new System.Windows.Documents.Run(card.tool??""){
            FontSize=12,FontWeight=UiFonts.MediumWeight,Foreground=BrushOf("C7C7CC"),FontFamily=UiFonts.UiFamily
        });
        meta.Inlines.Add(new System.Windows.Documents.Run("  ·  "){
            FontSize=12,Foreground=BrushOf("686870"),FontFamily=UiFonts.UiFamily
        });
        meta.Inlines.Add(new System.Windows.Documents.Run(card.id??""){
            FontSize=11.5,Foreground=BrushOf("8E8E93"),FontFamily=UiFonts.MonoFamily
        });
        liveDetailTexts.Add(meta);
        body.Children.Add(meta);

        if(card.paths!=null && card.paths.Length>0){
            body.Children.Add(FieldKicker("路径"));
            var pathsBlock=DetailText(String.Join("\n",card.paths),11.5,"C7C7CC",false,true);
            body.Children.Add(new Border{
                Background=BrushOf("060709"),
                BorderBrush=BrushOf("12FFFFFF"),
                BorderThickness=new Thickness(0.8),
                CornerRadius=new CornerRadius(10),
                Padding=new Thickness(10,6,6,6),
                Focusable=false,
                Child=MakeScrollBox(pathsBlock,0,58)
            });
        }else{
            body.Children.Add(new TextBlock{
                Text="未提供路径",FontSize=11.5,Foreground=BrushOf("686870"),
                FontFamily=UiFonts.UiFamily,Margin=new Thickness(0,4,0,0),Focusable=false
            });
        }

        body.Children.Add(FieldKicker("完整命令"));
        var cmdBlock=DetailText(card.command,12,"EAEAF0",false,true);
        body.Children.Add(new Border{
            Background=BrushOf("060709"),
            BorderBrush=BrushOf("12FFFFFF"),
            BorderThickness=new Thickness(0.8),
            CornerRadius=new CornerRadius(10),
            Padding=new Thickness(10,8,6,8),
            Focusable=false,
            Child=MakeScrollBox(cmdBlock,34,116)
        });

        var actions=new DockPanel{Margin=new Thickness(0,11,0,0),LastChildFill=false,Focusable=false};
        var allowBtn=MakeDecisionButton(card,"允许一次","allow_once",true);
        allowBtn.Margin=new Thickness(7,0,0,0);
        DockPanel.SetDock(allowBtn,Dock.Right);
        actions.Children.Add(allowBtn);
        var denyBtn=MakeDecisionButton(card,"拒绝","deny",false);
        DockPanel.SetDock(denyBtn,Dock.Right);
        actions.Children.Add(denyBtn);
        body.Children.Add(actions);

        outer.Children.Add(new Border{
            Background=BrushOf("101115"),
            BorderBrush=BrushOf("18FFFFFF"),
            BorderThickness=new Thickness(0.8),
            CornerRadius=new CornerRadius(14),
            Padding=new Thickness(14,13,14,12),
            Focusable=false,
            Child=body
        });
        return outer;
    }
    UIElement BuildExpiredView(){
        var stack=new StackPanel{Orientation=Orientation.Vertical,Focusable=false};
        stack.Children.Add(new TextBlock{
            Text="已过期，返回 Kettu 处理",FontSize=13.5,FontWeight=UiFonts.MediumWeight,
            Foreground=BrushOf("FB8A55"),FontFamily=UiFonts.UiFamily,TextWrapping=TextWrapping.Wrap,Focusable=false
        });
        stack.Children.Add(new TextBlock{
            Text="审批详情已清除，请打开 Kettu 主窗口核实。",
            FontSize=12,Foreground=BrushOf("8E8E93"),FontFamily=UiFonts.UiFamily,
            TextWrapping=TextWrapping.Wrap,LineHeight=18,Margin=new Thickness(0,5,0,11),Focusable=false
        });
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Focusable=false};
        var back=MakeQuietLink("返回",delegate{CloseApproval(true);});
        back.Margin=new Thickness(0,0,10,0);
        var open=MakeNavButton("打开 Kettu ↗",true,delegate{CloseApproval(false);OpenApp();});
        row.Children.Add(back);row.Children.Add(open);
        stack.Children.Add(row);
        return new Border{
            Background=BrushOf("101115"),BorderBrush=BrushOf("18FFFFFF"),BorderThickness=new Thickness(0.8),
            CornerRadius=new CornerRadius(14),Padding=new Thickness(14,12,14,12),Focusable=false,Child=stack
        };
    }
    UIElement BuildEmptyView(){
        var row=new DockPanel{LastChildFill=true,Focusable=false};
        var back=MakeQuietLink("返回",delegate{CloseApproval(true);});
        back.Margin=new Thickness(10,0,0,0);
        back.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(back,Dock.Right);
        row.Children.Add(back);
        var textCol=new StackPanel{Orientation=Orientation.Vertical,VerticalAlignment=VerticalAlignment.Center,Focusable=false};
        textCol.Children.Add(new TextBlock{
            Text="暂无待审批",FontSize=13,FontWeight=UiFonts.MediumWeight,
            Foreground=BrushOf("E5E5EA"),FontFamily=UiFonts.UiFamily,Focusable=false
        });
        row.Children.Add(textCol);
        return new Border{
            Background=BrushOf("101115"),BorderBrush=BrushOf("16FFFFFF"),BorderThickness=new Thickness(0.8),
            CornerRadius=new CornerRadius(12),Padding=new Thickness(13,10,10,10),Focusable=false,Child=row
        };
    }
}
