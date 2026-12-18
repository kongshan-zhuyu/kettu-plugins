using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Pulse {
    Window setup;
    SetupPanel setupPanel;
    double nextGuideUpdate;
    string copiedSource;
    static bool ShouldOfferSetup(string dir){
        try{
            if(!Directory.Exists(dir))return true;
            return !File.Exists(Path.Combine(dir,"setup-seen")) &&
                !new[]{"pair-*.bin","auto-*.bin","unpaired-*.flag"}.Any(pattern=>Directory.EnumerateFiles(dir,pattern).Any());
        }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    void ShowSetup(bool automatic){
        if(setup!=null){setup.Activate();return;}
        setupPanel=new SetupPanel();
        setup=new Window{
            Title="Kettu Pulse · 设置向导",Content=setupPanel,Width=544,
            SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,ShowActivated=!automatic,
            MaxHeight=SystemParameters.WorkArea.Height,UseLayoutRounding=true
        };
        setupPanel.CloseButton.Click+=delegate{setup.Close();};
        setupPanel.CopyButton.Click+=delegate{
            if(options==null)return;
            string source=options.Id;
            if(CopyConnectionAddress(true) && setup!=null)copiedSource=source;
            UpdateSetup(true);
        };
        setup.Closed+=delegate{setupPanel=null;setup=null;copiedSource=null;};
        UpdateSetup(true);
        setup.Show();
        try{
            Directory.CreateDirectory(AuthDataDir);
            File.WriteAllText(Path.Combine(AuthDataDir,"setup-seen"),"1");
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void UpdateSetup(bool force=false){
        if(setupPanel==null || (!force && Now<nextGuideUpdate))return;
        nextGuideUpdate=Now+.7;
        if(options==null || options.Id!=copiedSource)copiedSource=null;
        setupPanel.UpdateState(options,control.Problem,alive,state.current!=null,
            options!=null && AutoIdentity.HasLegacy(AuthDataDir,options.Id),legacyBroken,isUnpairedState,
            bridge!=null && bridge.IsLive,copiedSource!=null);
    }
}

// One modeless window. Only the explicit copy action touches the clipboard.
sealed class SetupPanel : ScrollViewer {
    internal readonly Button CopyButton,CloseButton;
    readonly TextBlock status,detail,appearance;
    static TextBlock Label(string text,double size,string color,bool bold=false){
        return new TextBlock{Text=text,Foreground=Capsule.Ink(color),FontFamily=UiFonts.UiFamily,
            FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,FontSize=size,
            TextWrapping=TextWrapping.Wrap,LineHeight=Math.Ceiling(size*1.6)};
    }
    static Button ActionButton(string caption,bool primary){
        var button=new Button{Content=caption,Padding=new Thickness(16,9,16,9),FontSize=14,
            FontFamily=UiFonts.UiFamily,Cursor=System.Windows.Input.Cursors.Hand,
            Background=Capsule.Ink(primary?"285CD8":"E9EDF5"),Foreground=Capsule.Ink(primary?"FFFFFF":"263653"),
            BorderThickness=new Thickness(0),Margin=new Thickness(0,0,10,0)};
        var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(8));
        border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));
        border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Button.PaddingProperty));
        border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        button.Template=new ControlTemplate(typeof(Button)){VisualTree=border};
        button.MouseEnter+=delegate{button.Opacity=.86;};
        button.MouseLeave+=delegate{button.Opacity=1;};
        return button;
    }
    internal SetupPanel(){
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        Background=Capsule.Ink("F5F7FB");
        var root=new StackPanel{Margin=new Thickness(26,22,26,22)};
        Content=root;
        root.Children.Add(Label("KETTU  PULSE     /     WINDOWS",12,"365CC2",true));
        root.Children.Add(Label("设置你的桌面胶囊",23,"17233D",true));
        var intro=Label("只看进度无需配对。启用插件后，有活动会话时胶囊会自动出现。",14,"46546C");
        intro.Margin=new Thickness(0,5,0,16);root.Children.Add(intro);
        var panel=new StackPanel();
        root.Children.Add(new Border{Background=Brushes.White,CornerRadius=new CornerRadius(13),
            Padding=new Thickness(18,15,18,16),Child=panel});
        status=Label("",16,"245ACC",true);
        detail=Label("",14,"35445F");detail.Margin=new Thickness(0,5,0,12);
        panel.Children.Add(status);panel.Children.Add(detail);
        panel.Children.Add(Label("Kettu 市场  →  已安装  →  Kettu Pulse  →  设置",13,"294EA9",true));
        appearance=Label("",13,"52617B");
        appearance.Margin=new Thickness(0,4,0,0);panel.Children.Add(appearance);
        var more=Label("按需开启",15,"17233D",true);
        more.Margin=new Thickness(0,17,0,6);root.Children.Add(more);
        root.Children.Add(Label("标题　右键托盘图标，勾选「展开时显示本机会话标题」。",13,"46546C"));
        root.Children.Add(Label("预览　开启标题后，在插件设置中开启「展开时预览脱敏回复」。",13,"46546C"));
        root.Children.Add(Label("审批　开启标题后，在 Kettu 通知设置中将权限请求发往 Windows Pulse，并按提示确认插件权限。",13,"46546C"));
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,20,0,0)};
        root.Children.Add(actions);
        CopyButton=ActionButton("复制本机连接地址",true);
        CloseButton=ActionButton("暂时跳过",false);CloseButton.IsCancel=true;
        actions.Children.Add(CopyButton);actions.Children.Add(CloseButton);
        var tip=Label("随时可从托盘重新打开「设置向导」。",12,"68768C");
        tip.Margin=new Thickness(0,12,0,0);root.Children.Add(tip);
    }
    internal void UpdateState(PluginControl.Options o,string problem,bool running,bool snapshot,bool legacy,
        bool broken,bool unpaired,bool live,bool copied){
        bool ready=o!=null;
        bool connected=ready && live;
        string heading,body;
        if(!ready){
            heading="请检查插件";
            body=problem??"请安装并启用 Kettu Pulse，确认插件来源和版本与 Windows 程序匹配。";
        }else if(connected){
            heading="已连接到 Kettu";
            body=legacy?"旧版手动配对正常，无需更换地址或密钥。":"本机连接已验证。需要回复预览或命令审批时，再按下方说明开启。";
        }else if(legacy || broken){
            heading=broken?"旧版配对不可用":"已保留旧版配对";
            body="请保留原密钥，核对插件中的旧版连接地址，并保持 Kettu 运行。向导不会更换密钥。";
        }else if(unpaired){
            heading="已解除配对";
            body="仍可查看进度。需要重新连接时，点击复制并确认重新启用，再将新地址粘贴到插件设置中保存。";
        }else if(o.LocalEndpoint && !copied){
            heading=running?"正在等待本机连接":"等待 Kettu 启动";
            body="已填写地址。请保持 Kettu 和插件运行，确认地址属于本机。已有手动配对请保留原密钥。";
        }else{
            heading=copied?"地址已复制，等待连接":!running?"等待 Kettu 启动":snapshot?"进度可用，尚未配对":"插件已启用，等待进度快照";
            body=(copied?"将剪贴板中的地址":"如需增强功能，点击下方按钮复制地址，再")+"粘贴到「本机连接地址」并保存。新用户无需填写配对密钥。";
        }
        status.Text=heading;status.Foreground=Capsule.Ink(connected?"107354":ready?"285CD8":"914D19");
        detail.Text=body;
        appearance.Text=!ready?"检查启用状态，社区版可从托盘绑定来源。":o.NativeAppearance?
            "在「尺寸」下方调整胶囊外观、动效、亮度和速度。":"当前插件未提供外观设置，可在托盘「胶囊外观」中调整。";
        CopyButton.Visibility=ready && !connected && !legacy && !broken?Visibility.Visible:Visibility.Collapsed;
        CopyButton.Content=copied?"再次复制地址":"复制本机连接地址";
        CloseButton.Content=connected || legacy || (ready && o.LocalEndpoint)?"关闭":ready?"只看进度":"暂时跳过";
    }
    internal string Heading {get{return status.Text;}}
}
