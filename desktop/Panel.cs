using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Forms.Integration;
using System.Threading.Tasks;
using System.Windows.Input;

namespace WhaleCompanion {
internal sealed partial class Settings:Window {
    readonly Options draft;
    readonly Action<Options> save;
    readonly Action<string> play;
    readonly Action<Options> sample;
    readonly TextBlock petLabel=T("",18,Ink,true);
    readonly Image petIcon=new Image{Width=40,Height=40};
    readonly Button[] nav=new Button[5];
    readonly StackPanel[] pages=new StackPanel[5];
    readonly ScrollViewer view=new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
    readonly StackPanel footer=new StackPanel{Orientation=Orientation.Horizontal};
    readonly TextBlock hint=T("",12.5,Muted);

    readonly Button apply=Btn("保存设置",true);
    const string Ink="#182F4A",Muted="#637B94",Blue="#206ADB",Light="#E5F0FF";
    static SolidColorBrush C(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
    static Thickness M(double l=0,double t=0,double r=0,double b=0){return new Thickness(l,t,r,b);}
    static TextBlock T(string text,double size=14,string color=Ink,bool strong=false){
        return new TextBlock{Text=text,FontSize=size,Foreground=C(color),FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    static TextBlock Cap(string text){var t=T(text,13,Ink,true);t.Margin=M(0,12,0,7);return t;}
    static StackPanel Bar(params UIElement[] list){
        var p=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        foreach(var item in list)p.Children.Add(item);return p;
    }
    static DockPanel Row(UIElement fill,UIElement end,double top=0){
        var r=new DockPanel{Margin=M(0,top)};DockPanel.SetDock(end,Dock.Right);r.Children.Add(end);r.Children.Add(fill);return r;
    }
    static Grid Split(UIElement a,UIElement b,double pct=.5,int gap=14){
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(pct,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(gap)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1-pct,GridUnitType.Star)});
        grid.Children.Add(a);Grid.SetColumn(b,2);grid.Children.Add(b);return grid;
    }
    static StackPanel Field(string name,UIElement item){var p=new StackPanel();p.Children.Add(Cap(name));p.Children.Add(item);return p;}
    static Button Btn(string title,bool accent=false){
        var b=new Button{Content=title,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
        if(accent){b.Background=C(Blue);b.Foreground=Brushes.White;}
        return b;
    }
    static ComboBox ChoiceList(IEnumerable<string> names,int selected){
        var c=new ComboBox();foreach(var n in names)c.Items.Add(n);c.SelectedIndex=selected;return c;
    }
    static CheckBox Switch(string name,bool on,Action<bool> action){
        var c=new CheckBox{Content=name,IsChecked=on,Margin=M(0,17,0,2)};
        c.Click+=delegate{action(c.IsChecked==true);};return c;
    }
    static TextBlock Glyph(string glyph,int px=17){
        var g=T(glyph,px);g.FontFamily=new FontFamily("Segoe MDL2 Assets");g.ClearValue(TextBlock.ForegroundProperty);g.Margin=M(0,0,11,0);return g;
    }
    static Border Rule(){return new Border{Background=C("#E8EFF6"),Height=1,Margin=M(0,18,0,0)};}
    static ImageSource Bitmap(System.Drawing.Bitmap b,double scale){
        var img=BitmapSource.Create(b.Width,b.Height,96*scale,96*scale,PixelFormats.Pbgra32,null,Ui.Pixels(b),b.Width*4);
        img.Freeze();return img;
    }
    void Tell(string msg,bool error=false){
        hint.Text=msg;hint.ToolTip=msg;hint.Foreground=C(error?"#B04139":"#24695D");
    }
    static string[] Titles={"外观与气泡","动作库","碎碎念","API 连接","灵感与天气"};
    string summary;

    bool busy;
    public Settings(Options options,Action<Options> save,Action<string> play,Action<Options> sample,string summary,int initial=0){
        draft=options.Copy();this.save=save;this.play=play;this.sample=sample;this.summary=summary;
        Title="桌宠控制台";WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=Brushes.White;FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI");
        Width=Math.Min(894,SystemParameters.WorkArea.Width-16);Height=Math.Min(696,SystemParameters.WorkArea.Height-20);
        MinWidth=Math.Min(770,Width);MinHeight=Math.Min(505,Height);
        UseLayoutRounding=true;SnapsToDevicePixels=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml"))
            Resources=(ResourceDictionary)XamlReader.Load(stream);
        var shell=new DockPanel{Background=Brushes.White};Content=shell;
        var side=new DockPanel{Width=183,Background=C("#F0F6FD")};DockPanel.SetDock(side,Dock.Left);shell.Children.Add(side);
        var identity=new StackPanel{Margin=M(18,26,0,33)};
        {
            Icon=PetIcon.For();var label=new StackPanel{Margin=M(10)};
            RenderOptions.SetBitmapScalingMode(petIcon,BitmapScalingMode.HighQuality);
            petLabel.Text=draft.Character;petLabel.ToolTip=draft.Character;petLabel.MaxWidth=102;petIcon.Source=Icon;
            label.Children.Add(petLabel);label.Children.Add(T("桌宠控制台",11.5,Muted));
            identity.Children.Add(Bar(petIcon,label));
        }
        DockPanel.SetDock(identity,Dock.Top);side.Children.Add(identity);
        var bottom=new StackPanel{Margin=M(21,12,12,24)};
        bottom.Children.Add(Bar(new Ellipse{Width=8,Height=8,Fill=C("#2EB593"),Margin=M(0,1,7,0)},T("桌宠运行中",13,Ink,true)));
        var credit=T("动画素材与署名",12,Muted);
        credit.Margin=M(0,10,0,0);credit.Cursor=System.Windows.Input.Cursors.Hand;
        credit.ToolTip="查看原作者和非商业使用说明";
        credit.MouseLeftButtonUp+=delegate{
            MessageBox.Show(this,System.IO.File.ReadAllText(System.IO.Path.Combine(Library.Root,"CREDITS.txt"),System.Text.Encoding.UTF8),
                "动画素材与署名",MessageBoxButton.OK,MessageBoxImage.Information);
        };
        bottom.Children.Add(credit);
        DockPanel.SetDock(bottom,Dock.Bottom);side.Children.Add(bottom);
        var tabs=new StackPanel{Margin=M(12,0,12,0)};
        side.Children.Add(new ScrollViewer{Content=tabs,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        string[] symbols={"\uE790","\uE768","\uE8BD","\uE774","\uE706"};
        for(int i=0;i<nav.Length;i++){
            int index=i;var b=Btn("");var t=T(Titles[i],14);t.ClearValue(TextBlock.ForegroundProperty);t.ClearValue(TextBlock.FontWeightProperty);
            b.Content=Bar(Glyph(symbols[i]),t);b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Height=44;b.Margin=M(0,0,0,7);
            b.Click+=delegate{Go(index);};tabs.Children.Add(b);nav[i]=b;
            pages[i]=new StackPanel{Margin=M(31,23,30,17)};
        }
        if(RoomLink.EnabledFor(options)){
            var launch=Btn("");
            var name=T("抖音助手",14);name.ClearValue(TextBlock.ForegroundProperty);
            launch.Content=Bar(Glyph("\uE8B2"),name);launch.HorizontalContentAlignment=HorizontalAlignment.Left;
            System.Windows.Automation.AutomationProperties.SetName(launch,"抖音助手");
            launch.Height=44;launch.ToolTip="查看视频任务、互动和观看记录";studioNav=launch;
            launch.Click+=delegate{Go(5);};tabs.Children.Add(launch);
            AddDiaryNav(tabs);
        }
        var bar=new DockPanel{Margin=M(31,14,30,14)};
        var cancel=Btn("取消");cancel.Width=74;cancel.Margin=M(0,0,10);cancel.Click+=delegate{Close();};
        apply.Width=112;apply.Click+=delegate{Commit();};
        footer.Children.Add(cancel);footer.Children.Add(apply);DockPanel.SetDock(footer,Dock.Right);bar.Children.Add(footer);
        hint.Margin=M(0,0,12);bar.Children.Add(hint);
        var edge=new Border{BorderThickness=M(0,1),BorderBrush=C("#E8EFF6"),Child=bar};
        DockPanel.SetDock(edge,Dock.Bottom);shell.Children.Add(edge);actionFooter=edge;live=options;
        var content=new Grid();shell.Children.Add(content);content.Children.Add(view);
        studioHost=new Grid{Visibility=Visibility.Collapsed};content.Children.Add(studioHost);
        BuildLook();BuildActions();BuildTalk();BuildApi();BuildInspiration();Go(initial);
        ElementHost.EnableModelessKeyboardInterop(this);
        PreviewKeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Escape&&!busy)Close();};
    }
    public void Go(int i){
        bool showArt=i==ArtApiPage;
        if(showArt)i=3;

        for(int j=0;j<nav.Length;j++){
            nav[j].Background=j==i?C("#DDEBFF"):Brushes.Transparent;nav[j].Foreground=C(j==i?"#165FC6":"#4B627E");
            nav[j].FontWeight=j==i?FontWeights.SemiBold:FontWeights.Normal;
        }
        if(i>=5&&studioNav==null)i=0;
        StudioNavigation(i);if(i>=5)return;
        view.Content=pages[i];view.ScrollToTop();
        apply.Content=i==3?"保存并应用":"保存设置";
        hint.Foreground=C(Muted);hint.Text=i==4?"保存后生效。清空城市即可停用地区信息。":i==3?"聊天、碎碎念和抖音共用。切换接口会清空当前聊天。":i==1?"点击动作即可播放，保存后应用随机间隔。":summary;
        hint.ToolTip=hint.Text;
        if(i==3)SelectApi(showArt);
    }
    void Commit(){
        try{
            if(busy)return;
            if(HandleArtSave())return;
            if(!SaveInspiration())return;
            Keep(true);
            if(draft.Quiet&&draft.StartQuiet==draft.EndQuiet){Go(2);Tell("请设置不同的静音起止时间。",true);return;}
            draft.CurrentPersona=persona.Text.Trim();
            draft.Normalize();save(draft);Close();
        }catch(ArgumentException ex){Go(3);Tell(ex.Message,true);}
         catch{Tell("无法保存，请检查本机目录权限。",true);}
    }
    static TextBlock TitleOf(string t){var b=T(t,23,Ink,true);b.MinHeight=37;return b;}

    static LinearGradientBrush Gradient(string a,string b){return new LinearGradientBrush(C(a).Color,C(b).Color,90);}
    readonly Image petImage=new Image{Stretch=Stretch.Uniform};
    readonly Image textImage=new Image{Stretch=Stretch.Uniform};
    string preview="我在屏幕边上，给你留了个海景位。";
    internal Line PreviewLine;
    readonly AmbientVoice examples=new AmbientVoice();
    bool pickedPreview;
    void NextPreview(){
        PreviewLine=examples.Example();
        preview=PreviewLine.Text;PreviewCaption();
    }

    public void PreviewCaption(){
        var c=new Caption(preview,draft,2);
        using(var b=c.Draw(true,c.Extent.Width/2)){textImage.Source=Bitmap(b,2);textImage.Width=b.Width/2d;textImage.Height=b.Height/2d;}
        int h=Math.Min(139,Math.Max(95,(int)(draft.PetSize*.88)));
        petImage.Height=h;
    }
    readonly TextBox petName=new TextBox {MaxLength=Options.NameLimit};
    readonly TextBlock nameCount=T("",12,Muted);
    void PreviewName(){
        draft.Character=petName.Text;
        petLabel.Text=draft.Character;petLabel.ToolTip=draft.Character;
        personaTitle.Text=draft.Character+"的人设";
        nameCount.Text=petName.Text.Length+" / "+Options.NameLimit;
    }
    FrameworkElement NameEditor(){
        var label=T("桌宠名字",14,Ink,true);label.Width=90;
        System.Windows.Automation.AutomationProperties.SetName(petName,"桌宠名字");
        petName.ToolTip="给小鲸鱼起个名字，留空恢复默认。聊天和碎碎念会使用这个名字。";
        petName.Text=draft.Character;
        petName.TextChanged+=delegate{PreviewName();};
        petName.GotKeyboardFocus+=delegate{petName.SelectAll();};
        nameCount.Width=57;nameCount.TextAlignment=TextAlignment.Center;
        var reset=Btn("恢复默认名");
        reset.Click+=delegate{petName.Text=draft.DefaultName;petName.Focus();petName.SelectAll();};
        var line=new DockPanel{Margin=M(0,14)};
        DockPanel.SetDock(label,Dock.Left);line.Children.Add(label);
        var end=Bar(nameCount,reset);DockPanel.SetDock(end,Dock.Right);line.Children.Add(end);
        line.Children.Add(petName);PreviewName();return line;
    }
    void BuildLook(){
        var p=pages[0];var next=Btn("换句预览");
        next.Click+=delegate{NextPreview();pickedPreview=true;};
        p.Children.Add(Row(TitleOf(Titles[0]),next));
        p.Children.Add(NameEditor());
        var stage=new Grid{Height=174,Background=Gradient("#DFEFFF","#BFE6F9"),ClipToBounds=true};
        var wave=new Viewbox{Stretch=Stretch.Fill,IsHitTestVisible=false};
        var canvas=new Canvas{Width=610,Height=221};wave.Child=canvas;stage.Children.Add(wave);
        Action<string,string> path=(str,col)=>canvas.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(str),Fill=C(col)});
        path("M0,153 Q87,132 182,168 T425,157 Q540,125 610,147 L610,221 L0,221Z","#5DB4DAF8");
        path("M0,164 C110,203 153,149 282,183 C430,230 478,147 610,166 L610,221 L0,221Z","#60FFFFFF");
        path("M0,192 Q87,175 182,193 T420,198 Q514,169 610,187 L610,221 L0,221Z","#8AE5F7FF");
        foreach(var n in new int[][] {new[]{83,60,15},new[]{101,44,7},new[]{488,142,11},new[]{504,115,24},new[]{140,142,9},new[]{549,65,6},new[]{60,162,5}}) {
            var b=new Ellipse{Width=n[2],Height=n[2],Stroke=Brushes.White,StrokeThickness=1.5,Fill=C("#48FFFFFF"),Opacity=.78};
            Canvas.SetLeft(b,n[0]);Canvas.SetTop(b,n[1]);canvas.Children.Add(b);
        }
        var group=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        textImage.Margin=M(0,0,0,-29);group.Children.Add(textImage);group.Children.Add(petImage);
        var fitted=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=group,Margin=M(4)};
        stage.Children.Add(fitted);
        stage.SizeChanged+=delegate{stage.Clip=new RectangleGeometry(new Rect(0,0,stage.ActualWidth,stage.ActualHeight),18,18);};
        stage.Margin=M(0,13);p.Children.Add(stage);
        UpdateCharacter();
        var style=new UniformGrid{Columns=3};
        string[] names={"云朵白","海盐蓝","深海夜色"};string[] dots={"#FFFFFF","#B8E7FF","#263A60"};
        for(int i=0;i<3;i++){
            int n=i;
            var r=new RadioButton{Content=Bar(new Ellipse{Width=16,Height=16,Fill=C(dots[n]),Stroke=C("#ADC5DB"),Margin=M(0,0,9,0)},T(names[n],13.5)),
                Margin=M(i==0?0:4,0,i==2?0:4,0),IsChecked=draft.Theme==n,GroupName="palette"};
            r.Checked+=delegate{draft.Theme=n;PreviewCaption();};style.Children.Add(r);
        }
        p.Children.Add(Field("气泡配色",style));
        p.Children.Add(Row(SliderRow("文字大小",12,21,draft.FontSize," px",v=>{draft.FontSize=v;PreviewCaption();}),new Border(),18));
        p.Children.Add(Row(SliderRow("显示时长",3,30,draft.Hold," 秒",v=>draft.Hold=v),new Border(),10));
        var size=ChoiceList(new[]{"迷你","小号","标准","大号","超大"},Array.IndexOf(Options.Sizes,draft.PetSize));size.Width=132;
        size.SelectionChanged+=delegate{draft.PetSize=Options.Sizes[size.SelectedIndex];PreviewCaption();};
        p.Children.Add(Row(T("桌宠大小"),size,14));
        var tryOn=Btn("在桌面试一下");tryOn.Click+=delegate{
            if(!pickedPreview)NextPreview();pickedPreview=false;sample(draft);
        };
        var walk=Switch("拖动时跟着走",draft.WalkOnDrag,b=>draft.WalkOnDrag=b);
        walk.Margin=M();walk.VerticalAlignment=VerticalAlignment.Center;
        walk.ToolTip="根据鼠标方向和移动速度迈步。关闭后拖动时会悬空。";
        p.Children.Add(Row(walk,tryOn,14));
        PreviewCaption();
    }
    void UpdateCharacter(){
        petImage.Source=PreviewFrame(0);
        if(!Library.Installed)return;
        try{
            using(var m=new Movie(draft.Idle,new System.Drawing.Size(480,270))){
                byte[] f=null;for(int i=0;i<80;i++){if(m.Next(out f)||m.Finished)break;System.Threading.Thread.Sleep(4);}
                if(f!=null){var img=BitmapSource.Create(480,270,192,192,PixelFormats.Pbgra32,null,f,1920);img.Freeze();petImage.Source=img;}
            }
        }catch{}
    }
    FrameworkElement SliderRow(string name,int lo,int hi,int start,string unit,Action<int> action){
        var number=T(start+unit,13,Blue,true);number.Width=64;number.TextAlignment=TextAlignment.Right;
        var slider=new Slider{Minimum=lo,Maximum=hi,Value=start,TickFrequency=1,IsSnapToTickEnabled=true,MinHeight=27,VerticalAlignment=VerticalAlignment.Center,Margin=M(0,4,0,0)};
        slider.ValueChanged+=delegate{number.Text=(int)slider.Value+unit;action((int)slider.Value);};
        var title=T(name);title.Width=113;var line=new DockPanel();DockPanel.SetDock(title,Dock.Left);line.Children.Add(title);
        DockPanel.SetDock(number,Dock.Right);line.Children.Add(number);line.Children.Add(slider);return line;
    }
}
}
