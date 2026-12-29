using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Forms.Integration;
using System.Windows.Threading;
using System.Collections.Generic;
using Forms=System.Windows.Forms;
namespace WhaleCompanion {
internal sealed class QuickMenu:Window {
    const string Navy="#1D3652", Blue="#1967D6", Ink="#284562", Muted="#576F89";
    readonly Options opt;
    readonly Action<string,int> send;
    readonly StackPanel items=new StackPanel();
    readonly ScrollViewer scroll=new ScrollViewer {VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    readonly List<Button> buttons=new List<Button>();
    readonly ControlTemplate template;
    readonly Border surface;
    public bool HasLine, Working, HiddenPet;
    int page;
    static readonly string[] sizeNames={"迷你","小号","标准","大号","超大"};
    static readonly Dictionary<string,string> icons=new Dictionary<string,string>{
        {"gear","M10,2 H14 L14.8,4.4 17,5.6 19.5,5.2 21.5,8.5 19.7,10.4 V13.6 L21.5,15.5 19.5,18.8 17,18.4 14.8,19.6 14,22 H10 L9.2,19.6 7,18.4 4.5,18.8 2.5,15.5 4.3,13.6 V10.4 L2.5,8.5 4.5,5.2 7,5.6 9.2,4.4 Z M15.5,12 A3.5,3.5 0 1 1 8.5,12 A3.5,3.5 0 1 1 15.5,12"},
        {"talk","M9,19 L4,21 5,16 Q2,13 3,9 Q4,3 12,3 Q21,3 21,11 Q21,20 9,19 Z M8,11 h.1 M12,11 h.1 M16,11 h.1"},
        {"chat","M6 14 L2 17 2 5 Q2 3 4 3 H15 Q17 3 17 5 V12 Q17 14 15 14 Z M8 17 Q8 19 10 19 H17 L22 22 V10 Q22 8 20 8 M6 8.5 H13"},
        {"again","M3,5 L3,10 8,10 M3.3,9.7 A9,9 0 1 1 4,16 M12,7 V12 L15.5,14.5"},
        {"play","M21.5,12 A9.5,9.5 0 1 1 2.5,12 A9.5,9.5 0 1 1 21.5,12 M10,8.5 V15.5 L15.7,12 Z"},
        {"time","M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12 M12,7 V12 L15.5,14"},
        {"size","M3,9 V4 Q3,3 4,3 H9 M15,3 H20 Q21,3 21,4 V9 M21,15 V20 Q21,21 20,21 H15 M9,21 H4 Q3,21 3,20 V15 M9,9 H15 V15 H9 Z"},
        {"local","M4,3 H16 Q17,3 17,5 V16 H6 A2.5,2.5 0 1 0 6,21 H19 M3.5,18 V5 Q3.5,3 5,3 M16,16 V20 M8,8 H13 M8,11 H11"},
        {"api","M8,13 L6,15 A4,4 0 0 0 12,21 L16,17 M16,11 L18,9 A4,4 0 0 0 12,3 L8,7 M8,16 L16,8"},
        {"journal","M4,3 Q4,2 6,2 H20 V22 H6 Q4,22 4,20 Z M7,4 V18 H18 V4 Z M6,20 H18 V19 H6 Z M10,7 H16 V9 H10 Z"},
        {"video","M4,4 H20 Q22,4 22,6 V18 Q22,20 20,20 H4 Q2,20 2,18 V6 Q2,4 4,4 Z M10,8 L16,12 L10,16 Z"},
        {"home","M12,2 L2.5,10 H5 V19 Q5,21 7,21 H10 V15 H14 V21 H17 Q19,21 19,19 V10 H21.5 Z"},
        {"hide","M3,3 L21,21 M9,5.5 Q16,3 22,12 Q21,14 19,16 M5,7 Q3,9 2,12 Q8,21 16.5,18 M9,10 Q8,15 14,15"},
        {"show","M2,12 Q12,-2 22,12 Q12,26 2,12 Z M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12"},
        {"exit","M12,2 V11 M7,5 A9,9 0 1 0 17,5"},
        {"arrow","M9,5 L16,12 9,19"},
        {"back","M15,5 L8,12 15,19"},
        {"check","M4,12 L10,17 20,6"}
    };
    static SolidColorBrush Brush(string code){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(code));b.Freeze();return b;}
    static TextBlock Txt(string title,double pt=14,string color=Ink,bool bold=false){
        return new TextBlock{Text=title,Foreground=Brush(color),VerticalAlignment=VerticalAlignment.Center,FontSize=pt,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal};
    }
    static FrameworkElement Symbol(string key,string color,double w) {
        var c=new Canvas{Width=24,Height=24};
        c.Children.Add(new Path{Data=Geometry.Parse(icons[key]),Stroke=Brush(color),StrokeThickness=1.8,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
        return new Viewbox{Child=c,Width=w,Height=w,VerticalAlignment=VerticalAlignment.Center};
    }
    static StackPanel Horiz(params UIElement[] child){
        var line=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
        foreach(var item in child)line.Children.Add(item);return line;
    }
    static DockPanel Pair(FrameworkElement left,FrameworkElement right){
        var row=new DockPanel();DockPanel.SetDock(right,Dock.Right);row.Children.Add(right);row.Children.Add(left);return row;
    }
    static FrameworkElement Caption(string icon,string name,string color=Ink,int font=14){
        var glyph=Symbol(icon,color,17);glyph.Margin=new Thickness(0,0,9,0);
        var panel=Horiz(glyph,Txt(name,font,color));panel.HorizontalAlignment=HorizontalAlignment.Left;return panel;
    }
    Button Btn(string name,FrameworkElement content,Action click,int height=35,string bg="#00FFFFFF",string hover="#EDF5FF"){
        var b=new Button{Template=template,Background=Brush(bg),Tag=Brush(hover),Height=height,Content=content,Cursor=Cursors.Hand,FocusVisualStyle=null};
        AutomationProperties.SetName(b,name);buttons.Add(b);b.Click+=delegate{click();};return b;
    }
    void Line(){
        items.Children.Add(new Border{Background=Brush("#E5EDF6"),Height=1,Margin=new Thickness(11,6,11,6)});
    }
    void Run(string command,int arg=0) {Hide();send(command,arg);}
    void Link(string icon,string name,string value,Action click,bool arrow=true){
        var right=Horiz(Txt(value,12.5,Muted));
        if(arrow){var glyph=Symbol("arrow","#7690A9",13);glyph.Margin=new Thickness(6,0,0,0);right.Children.Add(glyph);}
        var row=Pair(Caption(icon,name),right);row.Margin=new Thickness(10,0,9,0);
        items.Children.Add(Btn(name,row,click));
    }
    Button Tile(string glyph,string name,Action click,bool primary=false){
        var layout=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
        var color=primary?"#FFFFFF":"#225DA6";layout.Children.Add(Symbol(glyph,color,20));
        var label=Txt(name,12.5,color,true);label.Margin=new Thickness(0,5,0,0);label.HorizontalAlignment=HorizontalAlignment.Center;layout.Children.Add(label);
        var b=Btn(name,layout,click,58,primary?"#216FE0":"#EDF5FF",primary?"#105BC9":"#DDEEFF");
        b.Margin=new Thickness(3,0,3,0);return b;
    }
    FrameworkElement Header(){
        var g=new Grid{Margin=new Thickness(8,6,6,12),Height=38};
        var dots=new Grid{Width=37,Height=37,Margin=new Thickness(0,0,9,0)};
        dots.Children.Add(new Image{Source=PetIcon.For(),Width=36,Height=36});
        dots.Children.Add(new Ellipse{Fill=Brush(HiddenPet?"#95A3B5":"#22BC91"),Stroke=Brushes.White,StrokeThickness=1.7,Height=11,Width=11,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom});
        var name=Txt(opt.Character,16,Navy,true);name.MaxWidth=106;
        name.TextTrimming=TextTrimming.CharacterEllipsis;name.ToolTip=opt.Character;
        var title=Horiz(dots,name);title.HorizontalAlignment=HorizontalAlignment.Left;
        var settingsIcon=Symbol("gear",Blue,15);settingsIcon.Margin=new Thickness(0,0,5,0);
        var settings=Btn("桌宠控制台",Horiz(settingsIcon,Txt("控制台",12.5,Blue,true)),delegate{Run("panel");},29,"#F0F6FF","#DAEBFF");
        settings.Width=79;settings.HorizontalAlignment=HorizontalAlignment.Right;settings.ToolTip="桌宠控制台";
        g.Children.Add(title);g.Children.Add(settings);return g;
    }
    readonly TextBlock countdown=Txt("",12.5,Muted);
    public void SetSchedule(string text){if(countdown.Text!=text)countdown.Text=text;}
    void BuildHome(){
        items.Children.Add(Header());
        var row=new UniformGrid{Columns=4,Margin=new Thickness(0,0,0,7)};
        var chat=Tile("chat","聊天",delegate{Run("chat");},true);
        chat.ToolTip="双击桌宠也能打开聊天框";row.Children.Add(chat);
        var talk=Tile("talk",Working?"思考中":"说一句",delegate{Run("say");});
        talk.IsEnabled=!Working;row.Children.Add(talk);
        var replay=Tile("again","上一句",delegate{Run("again");});replay.IsEnabled=HasLine;
        if(!HasLine){replay.ToolTip="桌宠说过话后可回看";ToolTipService.SetShowOnDisabled(replay,true);}
        row.Children.Add(replay);row.Children.Add(Tile("play","动作库",delegate{Run("panel",1);}));
        items.Children.Add(row);
        countdown.Margin=new Thickness(11,1,0,3);
        items.Children.Add(countdown);
        Link("time","碎碎念频率",opt.Minutes==0?"已暂停":opt.Minutes+" 分钟",delegate{Build(1);});
        Link("size","桌宠大小",sizeNames[Math.Max(0,Array.IndexOf(Options.Sizes,opt.PetSize))],delegate{Build(2);});
        var toggle=new Border{Width=32,Height=18,CornerRadius=new CornerRadius(9),Background=Brush(opt.LocalOnly?"#2478E6":"#C8D5E4"),VerticalAlignment=VerticalAlignment.Center};
        toggle.Child=new Ellipse{Width=12,Height=12,Fill=Brushes.White,Margin=new Thickness(3),HorizontalAlignment=opt.LocalOnly?HorizontalAlignment.Right:HorizontalAlignment.Left};
        var local=Pair(Caption("local","只用本地台词"),toggle);local.Margin=new Thickness(10,0,9,0);
        var lb=Btn("只用本地台词",local,delegate{send("local",0);Build(0);});lb.ToolTip=opt.LocalOnly?"已开启，不调用 API":"开启后停止调用 API";
        items.Children.Add(lb);
        Line();
        if(RoomLink.EnabledFor(opt)){
            Link("journal","大肥鱼日记","",delegate{Run("journal");},false);
            Link("video","抖音助手","",delegate{Run("video");},false);
            Link("home","我的小屋","",delegate{Run("room");},false);
        }
        Link("api","API 连接","",delegate{Run("panel",3);});
        Link("home","回到右下角","",delegate{Run("reset");},false);
        Line();
        var end=new Grid{Height=34,Margin=new Thickness(0,0,0,1)};
        end.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.24,GridUnitType.Star)});
        end.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1)});
        end.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        string name=HiddenPet?"显示桌宠":"隐藏并暂停";
        var z=Caption(HiddenPet?"show":"hide",name,Muted,13);z.HorizontalAlignment=HorizontalAlignment.Center;
        end.Children.Add(Btn(name,z,delegate{Run("hide");},34));
        var sep=new Border{Background=Brush("#DEE8F1"),Height=15};Grid.SetColumn(sep,1);end.Children.Add(sep);
        var quitCaption=Caption("exit","退出","#985054",13);quitCaption.HorizontalAlignment=HorizontalAlignment.Center;
        var quit=Btn("退出桌宠",quitCaption,delegate{Run("quit");},34,"#00FFFFFF","#FFF1F0");
        Grid.SetColumn(quit,2);end.Children.Add(quit);items.Children.Add(end);
    }
    public void Build(int index){
        page=index;items.Children.Clear();buttons.Clear();scroll.ScrollToTop();
        if(page==0)BuildHome();
        else {
            bool speed=page==1;
            var label=Caption("back",speed?"碎碎念频率":"桌宠大小",Navy,15);label.Margin=new Thickness(10,0,0,0);
            items.Children.Add(Btn("返回",label,delegate{Build(0);},38));Line();
            var choices=speed?Options.Labels:sizeNames;var values=speed?Options.Speeds:Options.Sizes;
            int chosen=speed?opt.Minutes:opt.PetSize;
            for(int i=0;i<choices.Length;i++){
                int k=i;bool selected=chosen==values[i];string txt=choices[i];
                var option=Pair(Txt(txt,14,selected?Blue:Ink,selected),selected?Symbol("check",Blue,17):new Border());
                option.Margin=new Thickness(14,0,13,0);
                var b=Btn(txt,option,delegate{Run(speed?"speed":"size",values[k]);},36,selected?"#EBF4FF":"#00FFFFFF");
                b.Margin=new Thickness(0,1,0,1);items.Children.Add(b);
            }
        }
    }
    public QuickMenu(Options options,Action<string,int> route){
        opt=options;send=route;Title="桌宠快捷菜单";
        FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI");WindowStyle=WindowStyle.None;
        AllowsTransparency=true;Background=Brushes.Transparent;ResizeMode=ResizeMode.NoResize;
        ShowInTaskbar=false;Topmost=true;Width=296;SizeToContent=SizeToContent.Height;
        WindowStartupLocation=WindowStartupLocation.Manual;
        UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
<Border Name='plate' Background='{TemplateBinding Background}' CornerRadius='10'>
<ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Stretch'/></Border>
<ControlTemplate.Triggers>
<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='plate' Property='Background' Value='{Binding Tag,RelativeSource={RelativeSource TemplatedParent}}'/></Trigger>
<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='plate' Property='Background' Value='{Binding Tag,RelativeSource={RelativeSource TemplatedParent}}'/></Trigger>
<Trigger Property='IsPressed' Value='True'><Setter TargetName='plate' Property='Opacity' Value='.72'/></Trigger>
<Trigger Property='IsEnabled' Value='False'><Setter TargetName='plate' Property='Opacity' Value='.48'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate>");
        scroll.Content=items;
        var outer=new Grid {Margin=new Thickness(16,14,16,20)};
        var shadow=new Border{Background=Brushes.White,CornerRadius=new CornerRadius(19),Effect=new DropShadowEffect{Color=Brush("#233E62").Color,ShadowDepth=4,Opacity=.22,BlurRadius=16,Direction=270}};
        outer.Children.Add(shadow);
        surface=new Border{CornerRadius=new CornerRadius(19),Background=Brushes.White,BorderThickness=new Thickness(1),BorderBrush=Brush("#DBE7F4"),Padding=new Thickness(9,9,9,7),Child=scroll};
        outer.Children.Add(surface);Content=outer;
        Deactivated+=delegate{if(IsVisible)Hide();};
        PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.Escape||e.Key==Key.Left){if(page!=0)Build(0);else Hide();e.Handled=true;return;}
            if(e.Key==Key.Down||e.Key==Key.Up||e.Key==Key.Right){
                var enabled=buttons.Where(b=>b.IsEnabled).ToList();int i=enabled.FindIndex(b=>b.IsKeyboardFocusWithin);
                if(e.Key==Key.Right&&page==0&&i>=0&&(enabled[i]==buttons[5]||enabled[i]==buttons[6]))Build(enabled[i]==buttons[5]?1:2);
                else if(enabled.Count>0)enabled[(i+(e.Key==Key.Up?-1:1)+enabled.Count)%enabled.Count].Focus();
                e.Handled=true;
            }
        };
        ElementHost.EnableModelessKeyboardInterop(this);
    }
    public static Point Fit(Point mouse,Rect area,double w,double h){
        double l=mouse.X-18,t=mouse.Y-16;
        if(l+w>area.Right)l=mouse.X-w+18;
        if(t+h>area.Bottom)t=mouse.Y-h+18;
        return new Point(Math.Max(area.Left,Math.Min(l,area.Right-w)),Math.Max(area.Top,Math.Min(t,area.Bottom-h)));
    }
    public void Pop(){PopAt(Forms.Cursor.Position,true);}
    internal void PopAt(System.Drawing.Point p,bool activate){
        Build(0);
        var work=Forms.Screen.FromPoint(p).WorkingArea;
        var handle=new WindowInteropHelper(this).EnsureHandle();
        var matrix=HwndSource.FromHwnd(handle).CompositionTarget.TransformFromDevice;
        var area=new Rect(matrix.Transform(new Point(work.Left,work.Top)),matrix.Transform(new Point(work.Right,work.Bottom)));
        scroll.MaxHeight=Math.Max(100,area.Height-54);
        var root=(FrameworkElement)Content;root.Measure(new Size(Width,double.PositiveInfinity));
        var spot=Fit(matrix.Transform(new Point(p.X,p.Y)),area,Width,root.DesiredSize.Height);
        Left=spot.X;Top=spot.Y;
        if(!IsVisible)Show();if(activate)Activate();
    }
}
}
