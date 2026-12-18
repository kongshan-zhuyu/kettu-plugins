using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

partial class Pulse {
    internal const long ApprovalArmMs=300;
    internal const double SettleSeconds=0.56;
    internal PulseBridge bridge;
    internal AutoIdentity autoIdentity;
    internal bool legacyBroken, isUnpairedState;
    Forms.ToolStripMenuItem review, bridgeStatusItem, copyUrlItem;
    internal string pairedId;
    internal Border approvalHost;
    internal bool approvalOpen, approvalExpired, approvalHadCards;
    internal long approvalArmedAt;
    internal string settleDecision;
    internal double settleUntil;
    internal int settleRemaining;
    string approvalSignature;
    readonly HashSet<string> autoShownTokens=new HashSet<string>(StringComparer.Ordinal);
    readonly List<TextBlock> liveDetailTexts=new List<TextBlock>();
    readonly Dictionary<string,TextBlock> countdownLabels=new Dictionary<string,TextBlock>(StringComparer.Ordinal);
    PulseBridge pressedLink;
    Border pressedButton;
    string pressedToken, pressedId, pressedDecision;

    internal string AuthDataDir {
        get { return Path.GetDirectoryName(titlePreference); }
    }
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
    internal string ConnectionStatus(){
        if(legacyBroken)return "旧配对损坏，请重新配对";
        if(isUnpairedState)return "已解除配对";
        if(bridge==null){
            if(options!=null && !options.LocalEndpoint)return "待填入本机地址";
            return "仅快照";
        }
        return bridge.Status;
    }
    internal int PendingApprovalCount(){
        return ui.demo || bridge==null || !titlesItem.Checked ? 0 : bridge.PendingCount;
    }
    internal PulseBridge.Card[] CurrentPendingCards(){
        return ui.demo || bridge==null || !titlesItem.Checked ? new PulseBridge.Card[0] : bridge.Pending;
    }
    internal string CurrentAutoEndpointUrl(){
        if(options==null)return null;
        if(AutoIdentity.HasLegacy(AuthDataDir,options.Id))return PulseBridge.Origin;
        if(autoIdentity!=null)return autoIdentity.EndpointUrl;
        try{
            var id=AutoIdentity.LoadOrCreate(AuthDataDir,options.Id,false);
            return id==null?null:id.EndpointUrl;
        }catch{return null;}
    }
    void CopyEndpointUrl(){
        if(options==null)return;
        string id=options.Id;
        if(AutoIdentity.IsUnpaired(AuthDataDir,id)){
            if(!ConfirmSource("当前来源已解除配对。是否重新启用后台自动认证并生成新本机连接地址？"))return;
            try{AutoIdentity.ClearUnpaired(AuthDataDir,id);}
            catch{Forms.MessageBox.Show("无法恢复自动认证状态，请检查目录权限。","Kettu Pulse");return;}
        }
        try{
            string url;
            if(AutoIdentity.HasLegacy(AuthDataDir,id)){
                url=PulseBridge.Origin;
            }else{
                autoIdentity=AutoIdentity.LoadOrCreate(AuthDataDir,id,true);
                url=autoIdentity.EndpointUrl;
                isUnpairedState=false;
                Disconnect();
            }
            try{Clipboard.SetText(url);}catch{}
            using(var form=new Forms.Form()){
                form.Text="Windows Pulse · 本机连接地址（非密钥，仅用于校验本机身份）";
                form.Width=640;form.Height=155;form.StartPosition=Forms.FormStartPosition.CenterScreen;
                form.Controls.Add(new Forms.TextBox{ReadOnly=true,Left=14,Top=14,Width=590,Text=url});
                form.Controls.Add(new Forms.Label{Left=14,Top=50,Width=590,Height=48,
                    Text="地址已复制到剪贴板。将其粘贴到 Kettu 插件设置「本机连接地址」并保存即可自动双向认证，无需填写配对密钥。"});
                form.ShowDialog();
            }
            SyncPlugin(Now);
        }catch{Forms.MessageBox.Show("生成本机连接地址失败，请检查当前用户的数据保护和目录权限。","Kettu Pulse");}
    }
    void Pair(){
        if(options==null)return;
        string id=options.Id;
        if(!ConfirmSource("仅为当前插件来源生成旧版手动配对密钥？旧配对将失效；日常推荐使用后台自动认证（仅填本机连接地址）。"))return;
        try{
            AutoIdentity.ClearUnpaired(AuthDataDir,id);
            string secret=PulseBridge.RandomHex(32);
            string path=AutoIdentity.LegacyKeyPath(AuthDataDir,id);
            Directory.CreateDirectory(AuthDataDir);
            File.WriteAllBytes(path,ProtectedData.Protect(Encoding.ASCII.GetBytes(secret),Encoding.UTF8.GetBytes(id),DataProtectionScope.CurrentUser));
            legacyBroken=false;isUnpairedState=false;
            Disconnect();
            using(var form=new Forms.Form()){
                form.Text="Windows Pulse · 旧版手动配对密钥（仅在本机插件设置填写，切勿分享）";
                form.Width=620;form.Height=170;form.StartPosition=Forms.FormStartPosition.CenterScreen;
                form.Controls.Add(new Forms.TextBox{ReadOnly=true,Left=12,Top=12,Width=570,Text=PulseBridge.Origin});
                form.Controls.Add(new Forms.TextBox{ReadOnly=true,Left=12,Top=48,Width=570,Text=secret});
                form.Controls.Add(new Forms.Label{Left=12,Top=86,Width=570,Text="上方是本机地址，下方是一次显示的旧版配对密钥。复制后请清理剪贴板。"});
                form.ShowDialog();
            }
            SyncPlugin(Now);
        }catch(Exception){Forms.MessageBox.Show("生成密钥失败，请检查当前用户的数据保护和目录权限。");}
    }
    void Unpair(){
        if(options==null || !ConfirmSource("移除当前来源的本机配对（含自动认证与旧版密钥）？解绑后不会自动恢复，请同时清空插件设置中的地址与密钥。"))return;
        try{
            AutoIdentity.MarkUnpaired(AuthDataDir,options.Id);
            isUnpairedState=true;legacyBroken=false;autoIdentity=null;
            Disconnect();
        }catch(Exception){Forms.MessageBox.Show("未能移除本机配对。");}
    }
    void Disconnect(){
        if(bridge!=null){bridge.Stop();tray.Text="Kettu Pulse";}
        ui.bridge=bridge=null;pairedId=null;
        if(approvalOpen && approvalHadCards)ExpireApproval();
        else if(approvalOpen)SyncApprovalPanel();
    }
    internal void UpdateBridge(bool testMode=false,int testPort=PulseBridge.DefaultPort){
        if(options==null || !alive){
            Disconnect();return;
        }
        string dir=AuthDataDir;
        string id=options.Id;
        if(AutoIdentity.IsUnpaired(dir,id)){
            isUnpairedState=true;legacyBroken=false;autoIdentity=null;
            Disconnect();return;
        }
        isUnpairedState=false;
        bool hasLegacy=AutoIdentity.HasLegacy(dir,id);
        if(hasLegacy){
            // Strict legacy manual priority: never silently downgrade to auto-auth.
            if(!options.BareLocalEndpoint){
                if(bridge!=null)Disconnect();
                return;
            }
            if(pairedId!=id || bridge==null || bridge.IsAutoMode){
                Disconnect();pairedId=id;autoIdentity=null;legacyBroken=false;
                try{
                    var bytes=File.ReadAllBytes(AutoIdentity.LegacyKeyPath(dir,id));
                    var key=ProtectedData.Unprotect(bytes,Encoding.UTF8.GetBytes(id),DataProtectionScope.CurrentUser);
                    if(key.Length!=64)throw new InvalidDataException("bad legacy key");
                    Func<int,bool> peer=testMode?(Func<int,bool>)null:(p=>LoopbackPeer.IsKettuProcess(p,testPort,session));
                    bridge=new PulseBridge(Encoding.ASCII.GetString(key),testPort,peer);
                    bridge.Start();
                }catch{
                    legacyBroken=true;
                    if(bridge!=null)bridge.Stop();
                    bridge=null;
                }
            }
        }else{
            legacyBroken=false;
            try{
                if(autoIdentity==null || pairedId!=id)
                    autoIdentity=AutoIdentity.LoadOrCreate(dir,id,true);
            }catch{
                autoIdentity=null;Disconnect();return;
            }
            if(options.EndpointFingerprint==null || options.EndpointFingerprint!=autoIdentity.Fingerprint){
                if(bridge!=null)Disconnect();
                pairedId=id;
                return;
            }
            if(pairedId!=id || bridge==null || !bridge.IsAutoMode){
                Disconnect();pairedId=id;
                try{
                    Func<int,bool> peer=testMode?(Func<int,bool>)null:(p=>LoopbackPeer.IsKettuProcess(p,testPort,session));
                    bridge=new PulseBridge(autoIdentity,testPort,peer);
                    bridge.Start();
                }catch{
                    if(bridge!=null)bridge.Stop();
                    bridge=null;
                }
            }
            if(bridge!=null)bridge.SetAutoPeer(options.EndpointFingerprint,options.ClientFingerprint);
        }
        ui.bridge=bridge;
        if(bridge!=null)bridge.Configure(true,titlesItem.Checked,IsVisible && (ui.expanded || ui.approvalOpen) && !ui.demo,options.Preview);
    }
    void CancelPressed(){
        if(pressedButton!=null && pressedButton.IsMouseCaptured)pressedButton.ReleaseMouseCapture();
        pressedLink=null;pressedButton=null;pressedToken=pressedId=pressedDecision=null;
    }
    internal void ClearApprovalDetails(){
        CancelPressed();
        foreach(var tb in liveDetailTexts){tb.Inlines.Clear();tb.Text="";}
        liveDetailTexts.Clear();
        countdownLabels.Clear();
        if(approvalHost!=null)approvalHost.Child=null;
    }
    internal void OpenApproval(bool fromAutoRequest=false){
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
        settleDecision=null;settleUntil=0;
        var cards=CurrentPendingCards();
        approvalHadCards=cards.Length>0;
        approvalArmedAt=PulseBridge.UtcNowMs;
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
        settleDecision=null;settleUntil=0;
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
        else OpenApproval(false);
    }
    void OpenApprovalFromMenu(){
        if(options==null)return;
        demoUntil=0;
        OpenApproval(false);
    }
    internal void ExpireApproval(){
        CancelPressed();
        ClearApprovalDetails();
        settleDecision=null;settleUntil=0;
        approvalExpired=true;
        approvalSignature=null;
        if(approvalOpen)SyncApprovalPanel();
        if(tray.Visible)Refresh();
    }
    internal void CheckAutoOpenApprovals(){
        if(options==null || bridge==null || !titlesItem.Checked)return;
        var cards=bridge.Pending;
        if(cards.Length==0){
            autoShownTokens.Clear();
            return;
        }
        bool hasFresh=cards.Any(c=>!autoShownTokens.Contains(c.token));
        foreach(var c in cards)autoShownTokens.Add(c.token);
        if(hasFresh && !approvalOpen && settleDecision==null){ui.demo=false;OpenApproval(true);}
    }
    internal bool CompleteApproval(PulseBridge link,string token,string id,string decision,long nowMs){
        if(!approvalOpen || ui.demo || !titlesItem.Checked || link==null || bridge!=link)return false;
        if(nowMs-approvalArmedAt<ApprovalArmMs)return false;
        var current=control.Read();
        if(current==null || current.Id!=pairedId || !current.LocalEndpoint){
            ExpireApproval();
            return false;
        }
        var live=link.FindCard(token);
        if(live==null || live.id!=id || live.token!=token){
            ExpireApproval();
            return false;
        }
        if(!link.Choose(token,decision)){
            ExpireApproval();
            return false;
        }
        // Clear details immediately and enter brief per-card feedback beat before next card or settle back!
        ClearApprovalDetails();
        approvalHadCards=false;
        approvalExpired=false;
        settleDecision=decision;
        settleRemaining=link.PendingCount;
        settleUntil=Now+SettleSeconds;
        approvalSignature=null;
        SyncApprovalPanel();
        if(tray.Visible)Refresh();
        return true;
    }
    internal void AdvanceSettleIfDue(double t){
        if(settleDecision==null || t<settleUntil)return;
        settleDecision=null;settleUntil=0;approvalSignature=null;
        var remaining=CurrentPendingCards();
        if(remaining.Length>0){
            ReleaseAllCapture();
            approvalOpen=true;
            approvalHadCards=true;
            approvalExpired=false;
            approvalArmedAt=PulseBridge.UtcNowMs;
            openerMode=OpenerMode.Request;
            SyncApprovalPanel();
        }else{
            CloseApproval(hover);
        }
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
        if(settleDecision!=null){
            string sig="settle:"+settleDecision+":"+settleRemaining;
            if(sig!=approvalSignature){
                ClearApprovalDetails();
                approvalHost.Child=BuildSettleView(settleDecision,settleRemaining);
                approvalSignature=sig;
            }
            MeasureDrawerHeight(innerW,62,120);
            approvalHost.Visibility=Visibility.Visible;
            return;
        }
        var cards=CurrentPendingCards();
        if(cards.Length>0){
            approvalHadCards=true;
            approvalExpired=false;
            var card=cards[0];
            string sig="card:"+card.token+":"+cards.Length;
            if(sig!=approvalSignature){
                ClearApprovalDetails();
                approvalArmedAt=PulseBridge.UtcNowMs;
                approvalHost.Child=BuildSingleCardView(bridge,card,cards.Length);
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
                string status=ConnectionStatus();
                bool live=bridge!=null && bridge.IsLive;
                string sig="empty:"+status+":"+(titlesItem.Checked?"1":"0")+":"+(live?"1":"0");
                if(sig!=approvalSignature){
                    ClearApprovalDetails();
                    approvalHost.Child=BuildEmptyView(live);
                    approvalSignature=sig;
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
    void UpdateCountdowns(PulseBridge.Card card){
        TextBlock label;
        if(!countdownLabels.TryGetValue(card.token,out label))return;
        long rem=Math.Max(0,(card.expires-PulseBridge.UtcNowMs+999)/1000);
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
            if(e.ChangedButton!=MouseButton.Left || Mouse.LeftButton!=MouseButtonState.Pressed)return;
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
            if(e.ChangedButton!=MouseButton.Left || Mouse.LeftButton!=MouseButtonState.Pressed)return;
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
    Border MakeDecisionButton(PulseBridge link,PulseBridge.Card card,string label,string decision,bool primary){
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
            Tag=decision+":"+card.token,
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
            if(e.ChangedButton!=MouseButton.Left || Mouse.LeftButton!=MouseButtonState.Pressed)return;
            if(!approvalOpen || ui.demo || !titlesItem.Checked || link==null || bridge!=link)return;
            if(PulseBridge.UtcNowMs-approvalArmedAt<ApprovalArmMs)return;
            var live=link.FindCard(card.token);
            if(live==null || live.id!=card.id)return;
            CancelPressed();
            if(!b.CaptureMouse())return;
            pressedLink=link;pressedButton=b;pressedToken=card.token;pressedId=card.id;pressedDecision=decision;
            b.Background=pressBg;
        };
        b.LostMouseCapture+=delegate{
            if(pressedButton==b){b.Background=normal;CancelPressed();}
        };
        b.MouseLeftButtonUp+=(s,e)=>{
            e.Handled=true;
            bool matched=pressedButton==b && pressedLink==link && pressedToken==card.token &&
                pressedId==card.id && pressedDecision==decision && b.IsMouseCaptured && b.IsMouseOver && new Rect(b.RenderSize).Contains(e.GetPosition(b));
            b.Background=b.IsMouseOver?hoverBg:normal;
            if(b.IsMouseCaptured)b.ReleaseMouseCapture();
            CancelPressed();
            if(!matched)return;
            CompleteApproval(link,card.token,card.id,decision,PulseBridge.UtcNowMs);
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
    UIElement BuildSingleCardView(PulseBridge link,PulseBridge.Card card,int totalCount){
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
            Text="请核对来源和命令 · 不对应下方会话",FontSize=11.5,Foreground=BrushOf("686870"),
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
        top.Children.Add(DetailText(card.title,13.5,"F2F2F7",true));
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
                Background=BrushOf("0A0A0C"),
                BorderBrush=BrushOf("10FFFFFF"),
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
            Background=BrushOf("0A0A0C"),
            BorderBrush=BrushOf("10FFFFFF"),
            BorderThickness=new Thickness(0.8),
            CornerRadius=new CornerRadius(10),
            Padding=new Thickness(10,8,6,8),
            Focusable=false,
            Child=MakeScrollBox(cmdBlock,34,116)
        });

        var actions=new DockPanel{Margin=new Thickness(0,11,0,0),LastChildFill=false,Focusable=false};
        var openLink=MakeQuietLink("返回 Kettu ↗",delegate{CloseApproval(false);OpenApp();});
        DockPanel.SetDock(openLink,Dock.Left);
        actions.Children.Add(openLink);
        var allowBtn=MakeDecisionButton(link,card,"允许一次","allow_once",true);
        allowBtn.Margin=new Thickness(7,0,0,0);
        DockPanel.SetDock(allowBtn,Dock.Right);
        actions.Children.Add(allowBtn);
        var denyBtn=MakeDecisionButton(link,card,"拒绝","deny",false);
        DockPanel.SetDock(denyBtn,Dock.Right);
        actions.Children.Add(denyBtn);
        body.Children.Add(actions);

        outer.Children.Add(new Border{
            Background=BrushOf("121215"),
            BorderBrush=BrushOf("14FFFFFF"),
            BorderThickness=new Thickness(0.8),
            CornerRadius=new CornerRadius(14),
            Padding=new Thickness(14,13,14,12),
            Focusable=false,
            Child=body
        });
        return outer;
    }
    UIElement BuildSettleView(string decision,int remaining){
        bool allow=decision=="allow_once";
        var row=new DockPanel{LastChildFill=true,Margin=new Thickness(0,4,0,2),Focusable=false};
        var sub=new TextBlock{
            Text=remaining>0?"切换下一条（余 "+remaining+"）…":"正在回到进度…",
            FontSize=11.5,Foreground=BrushOf("8E8E93"),FontFamily=UiFonts.UiFamily,
            VerticalAlignment=VerticalAlignment.Center,Focusable=false
        };
        DockPanel.SetDock(sub,Dock.Right);
        row.Children.Add(sub);
        var left=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Focusable=false};
        left.Children.Add(new Border{
            Width=20,Height=20,CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,9,0),
            Background=BrushOf(allow?"286FBF8F":"28EA8A7D"),Focusable=false,
            Child=new TextBlock{
                Text=allow?"✓":"×",FontSize=12,FontWeight=FontWeights.SemiBold,
                Foreground=BrushOf(allow?"6FBF8F":"EA8A7D"),
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Focusable=false
            }
        });
        left.Children.Add(new TextBlock{
            Text="已转达「"+(allow?"允许一次":"拒绝")+"」",FontSize=12.5,
            Foreground=BrushOf("F2F2F7"),FontFamily=UiFonts.UiFamily,
            VerticalAlignment=VerticalAlignment.Center,Focusable=false
        });
        row.Children.Add(left);
        return row;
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
            Background=BrushOf("121215"),BorderBrush=BrushOf("14FFFFFF"),BorderThickness=new Thickness(0.8),
            CornerRadius=new CornerRadius(14),Padding=new Thickness(14,12,14,12),Focusable=false,Child=stack
        };
    }
    UIElement BuildEmptyView(bool live){
        string note=isUnpairedState?"已解除配对，可在托盘重新启用。":
            legacyBroken?"旧配对异常，请在托盘重新配对。":
            bridge==null?"请在托盘复制本机地址完成连接。":
            !titlesItem.Checked?"请在托盘开启「展开时显示本机会话标题」。":
            !live?"等待 Kettu 插件连接。":null;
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
        if(!String.IsNullOrEmpty(note)){
            textCol.Children.Add(new TextBlock{
                Text=note,FontSize=11.5,Foreground=BrushOf("8E8E93"),FontFamily=UiFonts.UiFamily,
                TextWrapping=TextWrapping.Wrap,LineHeight=16.5,Margin=new Thickness(0,3,0,0),Focusable=false
            });
        }
        row.Children.Add(textCol);
        return new Border{
            Background=BrushOf("121215"),BorderBrush=BrushOf("12FFFFFF"),BorderThickness=new Thickness(0.8),
            CornerRadius=new CornerRadius(12),Padding=new Thickness(13,10,10,10),Focusable=false,Child=row
        };
    }
}
