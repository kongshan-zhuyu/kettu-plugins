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

enum WaitNavOutcome { None, OpenedSession, OpenedParent, OpenedParentDirect, OpenedAppFallback }

partial class Pulse {
    internal const long ApprovalArmMs=300;
    readonly NativeStdio transport;
    readonly Forms.ToolStripMenuItem review;
    ApprovalCard displayedCard;
    internal Border approvalHost;
    internal bool approvalOpen, approvalExpired, approvalHadCards;
    internal long approvalArmedAt;
    internal string selectedApprovalToken;
    internal SessionRecord waitFeedbackRow, waitFeedbackTarget, waitFeedbackParent;
    internal WaitNavOutcome waitFeedbackOutcome;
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
    internal ApprovalCard ActiveApprovalCard(ApprovalCard[] cards,out int cardIndex){
        cardIndex=-1;
        if(waitFeedbackRow!=null || approvalExpired || cards==null || cards.Length==0)return null;
        if(String.IsNullOrEmpty(selectedApprovalToken)){
            cardIndex=0;
            return cards[0];
        }
        for(int i=0;i<cards.Length;i++){
            if(cards[i]!=null && cards[i].token==selectedApprovalToken){
                cardIndex=i;
                return cards[i];
            }
        }
        return null;
    }
    internal bool CanDismissApprovalDrawer {
        get{
            if(!approvalOpen)return false;
            if(waitFeedbackRow!=null)return true;
            int idx;
            return ActiveApprovalCard(CurrentPendingCards(),out idx)==null;
        }
    }
    internal void OpenApproval(){
        if(options==null || ui.demo)return;
        demoUntil=0;
        dodgeUntil=0;
        listUntil=0;
        outsideSince=-1;
        explicitPinned=false;
        SetInteractiveFocus(false);
        SetMousePassThrough(false);
        ReleaseAllCapture();
        selectedApprovalToken=null;
        waitFeedbackRow=waitFeedbackTarget=waitFeedbackParent=null;
        waitFeedbackOutcome=WaitNavOutcome.None;
        approvalOpen=true;
        approvalExpired=false;
        var cards=CurrentPendingCards();
        approvalHadCards=cards.Length>0;
        approvalSignature=null;
        openerMode=OpenerMode.Request;
        SyncApprovalPanel();
        if(tray.Visible)Refresh();
    }
    internal void OpenApprovalFor(ApprovalCard card){
        if(card==null || options==null || ui.demo)return;
        demoUntil=0;
        dodgeUntil=0;
        listUntil=0;
        outsideSince=-1;
        explicitPinned=false;
        SetInteractiveFocus(false);
        SetMousePassThrough(false);
        ReleaseAllCapture();
        selectedApprovalToken=card.token;
        waitFeedbackRow=waitFeedbackTarget=waitFeedbackParent=null;
        waitFeedbackOutcome=WaitNavOutcome.None;
        approvalOpen=true;
        approvalExpired=false;
        approvalHadCards=true;
        approvalSignature=null;
        openerMode=OpenerMode.Request;
        SyncApprovalPanel();
        if(tray.Visible)Refresh();
    }
    internal void OpenWaitFeedback(SessionRecord row,WaitNavOutcome outcome,SessionRecord navigatedTarget,SessionRecord parentTarget){
        if(row==null || options==null || ui.demo)return;
        demoUntil=0;
        dodgeUntil=0;
        listUntil=0;
        outsideSince=-1;
        explicitPinned=false;
        SetInteractiveFocus(false);
        SetMousePassThrough(false);
        ReleaseAllCapture();
        selectedApprovalToken=null;
        waitFeedbackRow=row;
        waitFeedbackOutcome=outcome;
        waitFeedbackTarget=navigatedTarget;
        waitFeedbackParent=parentTarget;
        approvalOpen=true;
        approvalExpired=false;
        approvalHadCards=false;
        approvalSignature=null;
        openerMode=OpenerMode.Request;
        SyncApprovalPanel();
        if(tray.Visible)Refresh();
    }
    internal void CloseApproval(bool keepProgressExpanded){
        approvalBackTip.IsOpen=false;
        ClearApprovalDetails();
        ReleaseAllCapture();
        approvalOpen=false;
        approvalExpired=false;
        approvalHadCards=false;
        selectedApprovalToken=null;
        waitFeedbackRow=waitFeedbackTarget=waitFeedbackParent=null;
        waitFeedbackOutcome=WaitNavOutcome.None;
        approvalSignature=null;
        listUntil=0;
        dwellSince=-1;
        outsideSince=-1;
        if(approvalHost!=null)approvalHost.Visibility=Visibility.Collapsed;
        ui.approvalOpen=false;
        ui.waitFeedbackMode=false;
        ui.waitFeedbackAuth=false;
        ui.waitFeedbackHeaderTitle=null;
        ui.approvalIndex=0;
        ui.approvalTotal=0;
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
        if(approvalOpen){
            // Only mark a card as shown if it is actually displayed right now.
            // Never silently consume newly arrived cards while on wait-feedback, expired, or empty pages.
            int idx;
            var active=ActiveApprovalCard(cards,out idx);
            if(active!=null)autoShownTokens.Add(active.token);
            return;
        }
        bool fresh=false;
        foreach(var card in cards)fresh|=autoShownTokens.Add(card.token);
        if(fresh){ui.demo=false;OpenApproval();}
    }
    bool DecisionAllowed(ApprovalCard card,string decision){
        return card!=null && !String.IsNullOrWhiteSpace(card.id) && !String.IsNullOrWhiteSpace(card.token) &&
            (decision=="allow_once" || decision=="deny");
    }
    bool Armed(ApprovalCard card,long elapsed){
        if(!approvalOpen || waitFeedbackRow!=null || ui.demo || transport==null ||
            elapsed-approvalArmedAt<ApprovalArmMs || card==null || card.expiresAt<=NativeStdio.NowMs)
            return false;
        int idx;
        var active=ActiveApprovalCard(CurrentPendingCards(),out idx);
        return card.Same(displayedCard) && card.Same(active);
    }
    bool CompleteApproval(ApprovalCard card,string decision,long elapsed){
        if(!DecisionAllowed(card,decision) || !Armed(card,elapsed) || !transport.Decide(card.id,card.token,decision))return false;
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
            ui.waitFeedbackMode=false;
            ui.waitFeedbackAuth=false;
            ui.waitFeedbackHeaderTitle=null;
            ui.approvalIndex=0;
            ui.approvalTotal=0;
            if(approvalHost.Visibility!=Visibility.Collapsed)approvalHost.Visibility=Visibility.Collapsed;
            return;
        }
        double pad=ui.Pad;
        double innerW=Math.Max(200,ui.CardWidth-pad*2);
        approvalHost.Width=innerW;
        approvalHost.MaxWidth=innerW;
        var cards=CurrentPendingCards();
        if(waitFeedbackRow!=null){
            var live=state.FindSessionByKey(waitFeedbackRow.Key)??waitFeedbackRow;
            var parent=state.ParentSessionFor(live)??waitFeedbackParent;
            var verifiedCard=state.VerifiedCardFor(live,NativeStdio.NowMs);
            ui.currentApproval=null;
            ui.waitFeedbackMode=true;
            ui.waitFeedbackAuth=live.NeedsAuthorization || verifiedCard!=null;
            ui.waitFeedbackHeaderTitle=ui.waitFeedbackAuth?"等待授权":"待处理会话";
            ui.approvalIndex=0;
            ui.approvalTotal=cards.Length;
            string parentSig=parent==null?"":(parent.Key+":"+(parent.title??""));
            string cardSig=verifiedCard==null?"":(verifiedCard.id+":"+verifiedCard.token);
            string sig="waitfb:"+live.Key+":"+(live.title??"")+":"+live.IsWaiting+":"+live.NeedsAuthorization+":"+
                live.StateLabel+":"+parentSig+":"+waitFeedbackOutcome+":"+cards.Length+":"+cardSig+":"+
                (options!=null && options.ShowTitles)+":"+ui.TitlesVisible+":"+ui.SizeTier;
            if(sig!=approvalSignature){
                ClearApprovalDetails();
                approvalHost.Child=BuildWaitFeedbackView(live,parent,waitFeedbackOutcome,cards.Length,verifiedCard);
                approvalSignature=sig;
            }
            MeasureDrawerHeight(innerW,140,340);
            approvalHost.Visibility=Visibility.Visible;
            SyncApprovalMargin(ui.CardWidth,ui.CardHeight);
            return;
        }
        ui.waitFeedbackMode=false;
        ui.waitFeedbackAuth=false;
        ui.waitFeedbackHeaderTitle=null;
        int cardIndex;
        var card=ActiveApprovalCard(cards,out cardIndex);
        ui.approvalTotal=cards.Length;
        ui.approvalIndex=cardIndex>=0?cardIndex:0;
        if(card!=null){
            approvalHadCards=true;
            approvalExpired=false;
            ui.currentApproval=card;
            autoShownTokens.Add(card.token);
            var verifiedSession=state.VerifiedSessionFor(card);
            var verifiedBot=ResolveVerifiedBot(verifiedSession);
            string verifiedSig=verifiedSession==null?"unv":
                verifiedSession.Key+":"+(verifiedSession.title??"")+":"+(verifiedSession.projectName??"")+":"+(verifiedBot==null?"":(verifiedBot.id+":"+(verifiedBot.name??"")));
            string sig="card:"+cardIndex+"/"+cards.Length+":"+ui.TitlesVisible+":"+ui.SizeTier+":"+verifiedSig;
            if(sig!=approvalSignature || !card.Same(displayedCard)){
                ClearApprovalDetails();
                displayedCard=card;
                ui.currentApproval=card;
                approvalHost.Child=BuildSingleCardView(card,cards.Length,verifiedSession,verifiedBot);
                approvalArmedAt=clock.ElapsedMilliseconds;
                approvalSignature=sig;
            }
            MeasureDrawerHeight(innerW,180,430);
        }else{
            ui.currentApproval=null;
            if(approvalHadCards || !String.IsNullOrEmpty(selectedApprovalToken))approvalExpired=true;
            if(approvalExpired){
                string expiredSig="expired:"+cards.Length;
                if(approvalSignature!=expiredSig){
                    ClearApprovalDetails();
                    approvalHost.Child=BuildExpiredView(cards.Length);
                    approvalSignature=expiredSig;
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
    Border MakeHeaderLink(string text,Action onClick){
        var normalFg=BrushOf("8E97A8");
        var hoverFg=BrushOf("DCE3EE");
        var lbl=new TextBlock{
            Text=text,FontSize=11,FontFamily=UiFonts.UiFamily,
            Foreground=normalFg,VerticalAlignment=VerticalAlignment.Center,Focusable=false
        };
        var b=new Border{
            Background=Brushes.Transparent,
            CornerRadius=new CornerRadius(6),
            Padding=new Thickness(6,3,6,3),
            Margin=new Thickness(8,0,-6,0),
            VerticalAlignment=VerticalAlignment.Center,
            Cursor=Cursors.Hand,
            Focusable=false,
            Child=lbl
        };
        bool down=false;
        b.MouseEnter+=delegate{b.Background=BrushOf("14FFFFFF");lbl.Foreground=hoverFg;};
        b.MouseLeave+=delegate{if(!down){b.Background=Brushes.Transparent;lbl.Foreground=normalFg;}};
        b.MouseLeftButtonDown+=(s,e)=>{
            if(e.StylusDevice!=null || e.ChangedButton!=MouseButton.Left || Mouse.LeftButton!=MouseButtonState.Pressed)return;
            down=true;b.CaptureMouse();e.Handled=true;
        };
        b.LostMouseCapture+=delegate{down=false;b.Background=Brushes.Transparent;lbl.Foreground=normalFg;};
        b.MouseLeftButtonUp+=(s,e)=>{
            e.Handled=true;
            bool ok=down && b.IsMouseCaptured && b.IsMouseOver && new Rect(b.RenderSize).Contains(e.GetPosition(b));
            down=false;
            if(b.IsMouseCaptured)b.ReleaseMouseCapture();
            b.Background=b.IsMouseOver?BrushOf("14FFFFFF"):Brushes.Transparent;
            lbl.Foreground=b.IsMouseOver?hoverFg:normalFg;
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
            Foreground=normalFg,
            HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Center,
            Focusable=false
        };
        // Never use a WPF Button or Click handler: keyboard/UIA Invoke must never approve or deny.
        var b=new Border{
            Background=normal,
            BorderBrush=normalBorder,
            BorderThickness=new Thickness(primary?0:1),
            CornerRadius=new CornerRadius(8),
            Height=32,
            MinWidth=primary?96:78,
            Padding=new Thickness(18,0,18,0),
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
            if(!DecisionAllowed(card,decision) || !Armed(card,clock.ElapsedMilliseconds))return;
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
            if(!matched || !DecisionAllowed(card,decision))return;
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
    BotInfo ResolveVerifiedBot(SessionRecord session){
        if(session==null || state.Groups==null || state.Groups.Bots==null)return null;
        foreach(var g in state.Groups.Bots){
            if(g==null || g.Bot==null)continue;
            if(g.Main==session || g.Children.Contains(session) ||
                (!String.IsNullOrEmpty(session.botId) && g.Bot.id==session.botId))
                return g.Bot;
        }
        return null;
    }
    UIElement BuildSingleCardView(ApprovalCard card,int totalCount,SessionRecord verifiedSession,BotInfo verifiedBot){
        var outer=new StackPanel{Orientation=Orientation.Vertical,Focusable=false};
        bool verified=verifiedSession!=null;

        // 1. Verified real source (session / project / Bot) OR unverified session title row
        if(verified){
            var sourceBlock=new StackPanel{Orientation=Orientation.Vertical,Margin=new Thickness(0,2,0,10),Focusable=false};
            var sourceRow=new DockPanel{LastChildFill=true,Focusable=false};
            UIElement lead=verifiedBot!=null?(UIElement)MakeBotBadgeControl():MakePulseIcon();
            DockPanel.SetDock(lead,Dock.Left);
            sourceRow.Children.Add(lead);

            var openBtn=MakeHeaderLink("打开 Kettu ↗",delegate{NavigateFromDrawer(verifiedSession);});
            DockPanel.SetDock(openBtn,Dock.Right);
            sourceRow.Children.Add(openBtn);

            string realTitle=ui.TitlesVisible?SessionTitles.Clean(verifiedSession.title):null;
            string titleText=ui.TitlesVisible?(!String.IsNullOrEmpty(realTitle)?realTitle:verifiedSession.Agent):"已核验会话（隐私模式）";
            var titleTb=DetailText(titleText,12,"EEF1F6",true);
            titleTb.TextTrimming=TextTrimming.CharacterEllipsis;
            titleTb.TextWrapping=TextWrapping.NoWrap;
            titleTb.VerticalAlignment=VerticalAlignment.Center;
            sourceRow.Children.Add(titleTb);
            sourceBlock.Children.Add(sourceRow);

            if(ui.TitlesVisible){
                string botName=verifiedBot!=null?(SessionTitles.Clean(verifiedBot.name)??"Bot"):null;
                string projName=SessionTitles.Clean(verifiedSession.projectName);
                if(!String.IsNullOrEmpty(botName) || !String.IsNullOrEmpty(projName)){
                    var metaRow=new DockPanel{
                        Margin=new Thickness(verifiedBot!=null?31:22,2,0,0),
                        LastChildFill=true,
                        Focusable=false
                    };
                    if(!String.IsNullOrEmpty(botName)){
                        var botTb=DetailText(botName,11,"B7B2E8",true);
                        botTb.TextWrapping=TextWrapping.NoWrap;
                        botTb.VerticalAlignment=VerticalAlignment.Center;
                        if(!String.IsNullOrEmpty(projName)){
                            DockPanel.SetDock(botTb,Dock.Left);
                            metaRow.Children.Add(botTb);
                            var sep=new TextBlock{
                                Text=" · ",FontSize=11,Foreground=BrushOf("64748B"),
                                FontFamily=UiFonts.UiFamily,VerticalAlignment=VerticalAlignment.Center,Focusable=false
                            };
                            DockPanel.SetDock(sep,Dock.Left);
                            metaRow.Children.Add(sep);
                        }else{
                            botTb.TextTrimming=TextTrimming.CharacterEllipsis;
                            metaRow.Children.Add(botTb);
                        }
                    }
                    if(!String.IsNullOrEmpty(projName)){
                        var projTb=DetailText(projName,11,"9EA8B8",false);
                        projTb.TextTrimming=TextTrimming.CharacterEllipsis;
                        projTb.TextWrapping=TextWrapping.NoWrap;
                        projTb.VerticalAlignment=VerticalAlignment.Center;
                        metaRow.Children.Add(projTb);
                    }
                    sourceBlock.Children.Add(metaRow);
                }
            }
            outer.Children.Add(sourceBlock);
        }else{
            // Keep request identity separate from session attribution: show notice title as 会话标题
            // without claiming verified session ownership or adding a redundant warning strip.
            string cleanTitle=ui.TitlesVisible?SessionTitles.Clean(card.title):null;
            var sourceRow=new DockPanel{Margin=new Thickness(0,2,0,10),LastChildFill=true,Focusable=false};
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
            var openBtn=MakeHeaderLink("打开 Kettu ↗",delegate{NavigateFromDrawer(verifiedSession);});
            DockPanel.SetDock(openBtn,Dock.Right);
            sourceRow.Children.Add(openBtn);
            var titleTb=DetailText(!String.IsNullOrEmpty(cleanTitle)?cleanTitle:(ui.TitlesVisible?"未提供标题":"已隐藏（隐私模式）"),
                12,!String.IsNullOrEmpty(cleanTitle)?"EEF1F6":"7F8A9C",!String.IsNullOrEmpty(cleanTitle));
            titleTb.TextTrimming=TextTrimming.CharacterEllipsis;
            titleTb.TextWrapping=TextWrapping.NoWrap;
            titleTb.VerticalAlignment=VerticalAlignment.Center;
            sourceRow.Children.Add(titleTb);
            outer.Children.Add(sourceRow);
        }

        // 2. Code verification box (#0E1117 bg + 1px #17FFFFFF border + 10px radius)
        var codeInner=new StackPanel{Orientation=Orientation.Vertical,Focusable=false};
        var cleanPaths=card.paths==null?new string[0]:card.paths.Where(p=>!String.IsNullOrWhiteSpace(p)).ToArray();
        bool hasPaths=cleanPaths.Length>0;
        var reqId=new TextBlock{
            Text=card.id??"",FontSize=10.5,Foreground=BrushOf("64748B"),
            FontFamily=UiFonts.MonoFamily,VerticalAlignment=VerticalAlignment.Center,Focusable=false
        };
        liveDetailTexts.Add(reqId);

        if(hasPaths){
            // Upper: 涉及路径 + right request ID
            var pathSection=new StackPanel{Orientation=Orientation.Vertical,Margin=new Thickness(11,9,11,9),Focusable=false};
            var pathHeader=new DockPanel{LastChildFill=true,Margin=new Thickness(0,0,0,5),Focusable=false};
            DockPanel.SetDock(reqId,Dock.Right);
            pathHeader.Children.Add(reqId);
            pathHeader.Children.Add(new TextBlock{
                Text="涉及路径",FontSize=11,Foreground=BrushOf("7F8A9C"),
                FontFamily=UiFonts.UiFamily,VerticalAlignment=VerticalAlignment.Center,Focusable=false
            });
            pathSection.Children.Add(pathHeader);
            var pathsBlock=DetailText(String.Join("\n",cleanPaths),11.5,"CBD5E1",false,true);
            pathSection.Children.Add(MakeScrollBox(pathsBlock,0,52));
            codeInner.Children.Add(pathSection);

            // Hairline divider inside code box
            codeInner.Children.Add(new Border{Height=1,Background=BrushOf("14FFFFFF"),Focusable=false});
        }

        // Lower (or sole when paths empty): 完整命令 + right Copy button + monospaced command body
        var cmdSection=new StackPanel{Orientation=Orientation.Vertical,Margin=new Thickness(11,9,11,10),Focusable=false};
        var cmdHeader=new DockPanel{LastChildFill=true,Margin=new Thickness(0,0,0,6),Focusable=false};
        var copyBtn=MakeCopyButton(card.command);
        DockPanel.SetDock(copyBtn,Dock.Right);
        cmdHeader.Children.Add(copyBtn);
        if(!hasPaths){
            reqId.Margin=new Thickness(0,0,8,0);
            DockPanel.SetDock(reqId,Dock.Right);
            cmdHeader.Children.Add(reqId);
        }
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

        // 3. Bottom action bar: only "拒绝" (secondary gray) and "允许一次" (primary warm amber), equal height & balanced
        var actions=new StackPanel{
            Orientation=Orientation.Horizontal,
            HorizontalAlignment=HorizontalAlignment.Right,
            Margin=new Thickness(0,12,0,0),
            Focusable=false
        };
        var denyBtn=MakeDecisionButton(card,"拒绝","deny",false);
        var allowBtn=MakeDecisionButton(card,"允许一次","allow_once",true);
        allowBtn.Margin=new Thickness(10,0,0,0);
        actions.Children.Add(denyBtn);
        actions.Children.Add(allowBtn);
        outer.Children.Add(actions);
        return outer;
    }
    UIElement BuildWaitFeedbackView(SessionRecord row,SessionRecord parent,WaitNavOutcome outcome,int pendingCount,ApprovalCard verifiedCard){
        var outer=new StackPanel{Orientation=Orientation.Vertical,Focusable=false};
        var bot=ResolveVerifiedBot(row);
        bool rowCanOpen=NavigationUri(row)!=null && (state.IsConfirmedTarget(row) || !row.IsSubSession || parent==null);
        bool parentCanOpen=parent!=null && NavigationUri(parent)!=null;

        // 1. Session identity header (respects privacy settings strictly)
        var sourceBlock=new StackPanel{Orientation=Orientation.Vertical,Margin=new Thickness(0,2,0,10),Focusable=false};
        var sourceRow=new DockPanel{LastChildFill=true,Focusable=false};
        UIElement lead=bot!=null?(UIElement)MakeBotBadgeControl():MakePulseIcon();
        DockPanel.SetDock(lead,Dock.Left);
        sourceRow.Children.Add(lead);

        var statusPill=new Border{
            Background=BrushOf("1CF5B971"),
            BorderBrush=BrushOf("3DF5B971"),
            BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(5),
            Padding=new Thickness(6,1.5,6,1.5),
            Margin=new Thickness(8,0,0,0),
            VerticalAlignment=VerticalAlignment.Center,
            Focusable=false,
            Child=new TextBlock{
                Text=row.IsWaiting?row.StateLabel:"状态已更新",
                FontSize=10.5,FontFamily=UiFonts.UiFamily,Foreground=BrushOf("F2BD83"),Focusable=false
            }
        };
        DockPanel.SetDock(statusPill,Dock.Right);
        sourceRow.Children.Add(statusPill);

        string cleanTitle=ui.TitlesVisible?SessionTitles.Clean(row.title):null;
        string titleText=ui.TitlesVisible?(!String.IsNullOrEmpty(cleanTitle)?cleanTitle:row.Agent):"当前会话（隐私模式）";
        var titleTb=DetailText(titleText,12,"EEF1F6",true);
        titleTb.TextTrimming=TextTrimming.CharacterEllipsis;
        titleTb.TextWrapping=TextWrapping.NoWrap;
        titleTb.VerticalAlignment=VerticalAlignment.Center;
        sourceRow.Children.Add(titleTb);
        sourceBlock.Children.Add(sourceRow);

        if(parent!=null || (ui.TitlesVisible && bot!=null)){
            var parts=new List<string>();
            if(ui.TitlesVisible && bot!=null){
                string bn=SessionTitles.Clean(bot.name);
                if(!String.IsNullOrEmpty(bn))parts.Add(bn);
            }
            if(parent!=null){
                string pTitle=ui.TitlesVisible?SessionTitles.Clean(parent.title):null;
                parts.Add("父会话 · "+(ui.TitlesVisible?(!String.IsNullOrEmpty(pTitle)?pTitle:parent.Agent):"已隐藏（隐私模式）"));
            }
            if(parts.Count>0){
                var metaTb=DetailText(String.Join(" · ",parts.ToArray()),11,"9EA8B8",false);
                metaTb.Margin=new Thickness(bot!=null?31:22,3,0,0);
                metaTb.TextTrimming=TextTrimming.CharacterEllipsis;
                metaTb.TextWrapping=TextWrapping.NoWrap;
                sourceBlock.Children.Add(metaTb);
            }
        }
        outer.Children.Add(sourceBlock);

        // 2. Clearly visible feedback card (#0E1117 box) explaining navigation outcome & why there's no inline Allow/Deny
        var infoStack=new StackPanel{Orientation=Orientation.Vertical,Focusable=false};
        string statusLine;
        string dotHex="F2BD83";
        if(!row.IsWaiting){
            statusLine="该会话当前已不再等待处理";
            dotHex="78D8C6";
        }else if(verifiedCard!=null){
            statusLine="已收到此会话的命令审批卡";
            dotHex="78D8C6";
        }else if(outcome==WaitNavOutcome.OpenedSession){
            statusLine="已尝试定位到该会话";
            dotHex="78D8C6";
        }else if(outcome==WaitNavOutcome.OpenedParentDirect){
            statusLine="已尝试定位到父会话";
            dotHex="78D8C6";
        }else if(outcome==WaitNavOutcome.OpenedParent){
            statusLine="子会话不可独立打开，已尝试定位到父会话";
            dotHex="F2BD83";
        }else if(outcome==WaitNavOutcome.OpenedAppFallback){
            statusLine="无法直达对应会话，已尝试打开 Kettu 主窗口";
            dotHex="F2BD83";
        }else{
            statusLine="请前往 Kettu 会话内查看并处理";
        }
        var leadRow=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,6),Focusable=false};
        leadRow.Children.Add(new Ellipse{
            Width=6,Height=6,Fill=BrushOf(dotHex),VerticalAlignment=VerticalAlignment.Center,
            Margin=new Thickness(0,0,7,0),Focusable=false
        });
        var leadTb=DetailText(statusLine,12,"EEF1F6",true);
        leadTb.VerticalAlignment=VerticalAlignment.Center;
        leadRow.Children.Add(leadTb);
        infoStack.Children.Add(leadRow);

        string detailLine;
        if(verifiedCard!=null){
            detailLine="此会话的命令审批卡已到达并完成核验，请点击下方按钮核对命令后处理。";
        }else if(row.NeedsAuthorization){
            if(pendingCount>0){
                detailLine="当前待审批通知未能与此会话完成唯一核验，无法确认是否存在对应卡片。为避免错开其他会话的请求，未直接展示审批卡；请前往该会话核对，或点击下方待审批入口查看通知卡片。";
            }else if(options!=null && !options.ShowTitles){
                detailLine="当前未收到可与此会话关联的命令审批卡（插件设置中已关闭标题显示，灵动岛不会接收审批卡）。请前往 Kettu 会话内核对处理。";
            }else{
                detailLine="当前未收到可与此会话关联的命令审批卡（可能尚未到达、未配置到 Pulse 频道、已被安全规则过滤，或属于需在 Kettu 内处理的非单步/非命令授权）。请前往 Kettu 会话内核对处理。";
            }
        }else{
            detailLine="此会话正在等待你在 Kettu 中回复、确认计划或完成操作，不属于可直接在灵动岛答复的命令审批卡。";
        }
        var detailTb=DetailText(detailLine,11.5,"9EA8B8",false);
        infoStack.Children.Add(detailTb);

        outer.Children.Add(new Border{
            Background=BrushOf("0E1117"),
            BorderBrush=BrushOf("17FFFFFF"),
            BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(10),
            Padding=new Thickness(12,10,12,10),
            Focusable=false,
            Child=infoStack
        });

        // 3. Action bar: late verified card entry OR accurate session / parent navigation + optional global pending link; NEVER fake Allow/Deny!
        var footer=new DockPanel{LastChildFill=false,Margin=new Thickness(0,12,0,0),Focusable=false};
        var btns=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Focusable=false};
        if(verifiedCard!=null){
            if(pendingCount>1){
                var globalLink=MakeQuietLink("待审批 ("+pendingCount+")",delegate{OpenApproval();});
                globalLink.VerticalAlignment=VerticalAlignment.Center;
                DockPanel.SetDock(globalLink,Dock.Left);
                footer.Children.Add(globalLink);
            }
            if(rowCanOpen){
                var rowBtn=MakeNavButton("进入会话 ↗",false,delegate{NavigateFromDrawer(row,parent,false);});
                btns.Children.Add(rowBtn);
            }else if(parentCanOpen){
                var parentBtn=MakeNavButton("进入父会话 ↗",false,delegate{NavigateFromDrawer(parent,null,true);});
                btns.Children.Add(parentBtn);
            }
            var cardBtn=MakeNavButton("查看审批卡",true,delegate{OpenApprovalFor(verifiedCard);});
            if(btns.Children.Count>0)cardBtn.Margin=new Thickness(8,0,0,0);
            btns.Children.Add(cardBtn);
        }else{
            if(pendingCount>0){
                var globalLink=MakeQuietLink("待审批 ("+pendingCount+")",delegate{OpenApproval();});
                globalLink.VerticalAlignment=VerticalAlignment.Center;
                DockPanel.SetDock(globalLink,Dock.Left);
                footer.Children.Add(globalLink);
            }
            if((outcome==WaitNavOutcome.OpenedParent || outcome==WaitNavOutcome.OpenedParentDirect) && parentCanOpen){
                if(rowCanOpen){
                    var retryBtn=MakeNavButton("重试子会话 ↗",false,delegate{NavigateFromDrawer(row,parent,false);});
                    var parentBtn=MakeNavButton("进入父会话 ↗",true,delegate{NavigateFromDrawer(parent,null,true);});
                    parentBtn.Margin=new Thickness(8,0,0,0);
                    btns.Children.Add(retryBtn);
                    btns.Children.Add(parentBtn);
                }else{
                    btns.Children.Add(MakeNavButton("进入父会话 ↗",true,delegate{NavigateFromDrawer(parent,null,true);}));
                }
            }else if(rowCanOpen && parentCanOpen){
                var parentBtn=MakeNavButton("父会话 ↗",false,delegate{NavigateFromDrawer(parent,null,true);});
                var rowBtn=MakeNavButton("进入会话 ↗",true,delegate{NavigateFromDrawer(row,parent,false);});
                rowBtn.Margin=new Thickness(8,0,0,0);
                btns.Children.Add(parentBtn);
                btns.Children.Add(rowBtn);
            }else if(rowCanOpen){
                btns.Children.Add(MakeNavButton("进入会话 ↗",true,delegate{NavigateFromDrawer(row,parent,false);}));
            }else if(parentCanOpen){
                btns.Children.Add(MakeNavButton("进入父会话 ↗",true,delegate{NavigateFromDrawer(parent,null,true);}));
            }else{
                btns.Children.Add(MakeNavButton("打开 Kettu ↗",true,delegate{if(openFallback!=null)openFallback();}));
            }
        }
        DockPanel.SetDock(btns,Dock.Right);
        footer.Children.Add(btns);
        outer.Children.Add(footer);
        return outer;
    }
    UIElement BuildExpiredView(int pendingCount){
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
        row.Children.Add(back);
        var rightActions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Focusable=false};
        if(pendingCount>0){
            var pendingLink=MakeQuietLink("待审批 ("+pendingCount+")",delegate{OpenApproval();});
            pendingLink.Margin=new Thickness(0,0,8,0);
            pendingLink.VerticalAlignment=VerticalAlignment.Center;
            rightActions.Children.Add(pendingLink);
        }
        var open=MakeNavButton("去 Kettu 核对 ↗",true,delegate{CloseApproval(false);OpenApp();});
        rightActions.Children.Add(open);
        DockPanel.SetDock(rightActions,Dock.Right);
        row.Children.Add(rightActions);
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
