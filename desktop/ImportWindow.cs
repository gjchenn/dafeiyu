using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Markup;
using System.Reflection;
using Microsoft.Win32;
namespace WhaleCompanion {
internal sealed class ImportWindow:Window {
    readonly TextBox title=new TextBox{MaxLength=30};
    readonly CheckBox random=new CheckBox{Content="加入随机播放",IsChecked=true};
    readonly Button accept=Button("添加动作"), choose=Button("选择文件"), pause=Button("暂停预览");
    readonly TextBlock state=Text("可直接拖入文件，也可以点选本机文件。",13,"#556F8A");
    readonly TextBlock filename=Text("",13,"#435E7A");
    readonly Border drop=new Border{CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(1),BorderBrush=Brush("#CDDFF3"),Height=178,Margin=new Thickness(0,14,0,0)};
    readonly Image view=new Image{Stretch=Stretch.Uniform,Height=174};
    readonly StackPanel invitation=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
    readonly DispatcherTimer ticker=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(42)};
    readonly WriteableBitmap surface=new WriteableBitmap(352,198,96,96,PixelFormats.Pbgra32,null);
    readonly Extra prior;
    readonly CancellationTokenSource cancel=new CancellationTokenSource();
    string cached;
    Movie movie;
    bool loading,closed;
    public Extra Result;
    public bool Removed;
    static SolidColorBrush Brush(string value){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));}
    static TextBlock Text(string s,int n=14,string color="#203B58",bool bold=false){
        return new TextBlock{Text=s,Foreground=Brush(color),FontSize=n,TextWrapping=TextWrapping.Wrap,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center};
    }
    static Button Button(string s){return new Button{Content=s,HorizontalContentAlignment=HorizontalAlignment.Center};}
    static DockPanel Pair(FrameworkElement a, FrameworkElement b,int gap){
        var l=new DockPanel{Margin=new Thickness(0,gap,0,0)};
        DockPanel.SetDock(b,Dock.Right);l.Children.Add(b);l.Children.Add(a);return l;
    }
    static Brush Tiles(){
        var group=new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Brush("#EFF6FE"),null,new RectangleGeometry(new Rect(0,0,24,24))));
        foreach(int n in new[]{0,12})group.Children.Add(new GeometryDrawing(Brush("#E2EFFC"),null,new RectangleGeometry(new Rect(n,n,12,12))));
        return new DrawingBrush(group){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,24,24)};
    }
    public ImportWindow(Extra prior=null){
        this.prior=prior;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml"))
            Resources=(ResourceDictionary)XamlReader.Load(stream);
        Title=prior==null?"添加动作":"管理动作";Width=542;Height=Math.Min(620,SystemParameters.WorkArea.Height-20);
        ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        FontFamily=new FontFamily("Microsoft YaHei UI");Background=Brushes.White;
        UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        var root=new DockPanel{Margin=new Thickness(25,19,25,19)};
        Content=new Border{Background=Brushes.White,Child=root};
        var actions=new StackPanel{Orientation=Orientation.Horizontal};
        var dismiss=Button("取消");dismiss.IsCancel=true;dismiss.Margin=new Thickness(0,0,9,0);
        actions.Children.Add(dismiss);actions.Children.Add(accept);
        accept.Background=Brush("#206ADB");accept.Foreground=Brushes.White;accept.IsEnabled=false;accept.IsDefault=true;
        accept.Content=prior==null?"确认添加":"保存修改";
        var remove=Button("移出动作库");remove.Foreground=Brush("#B94C4C");remove.Background=Brush("#FFF2F2");
        remove.HorizontalAlignment=HorizontalAlignment.Left;
        remove.Visibility=prior==null?Visibility.Hidden:Visibility.Visible;
        var bottom=Pair(remove,actions,12);DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
        var wrap=new StackPanel();
        root.Children.Add(new ScrollViewer{Content=wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        wrap.Children.Add(Text(Title,22,"#163353",true));
        var intro=Text("每个文件对应一个动作。选择素材，查看预览，再给动作取名。",13,"#627992");
        intro.Margin=new Thickness(0,5,0,0);wrap.Children.Add(intro);
        drop.Background=Tiles();var stage=new Grid();drop.Child=stage;
        var sign=Text("\uE898",25,"#2771CE");sign.FontFamily=new FontFamily("Segoe MDL2 Assets");sign.HorizontalAlignment=HorizontalAlignment.Center;
        var msg=Text("拖入透明动画，或点击选择",15,"#1C5091",true);msg.Margin=new Thickness(0,10,0,5);
        var detail=Text("WebM   /   GIF   /   APNG",13,"#547DAA");detail.HorizontalAlignment=HorizontalAlignment.Center;
        invitation.Children.Add(sign);invitation.Children.Add(msg);invitation.Children.Add(detail);
        stage.Children.Add(view);stage.Children.Add(invitation);wrap.Children.Add(drop);
        var pickers=new StackPanel{Orientation=Orientation.Horizontal};
        pause.Margin=new Thickness(0,0,7,0);pause.Visibility=Visibility.Collapsed;
        pickers.Children.Add(pause);pickers.Children.Add(choose);
        filename.Text="未选择文件";filename.TextWrapping=TextWrapping.NoWrap;filename.TextTrimming=TextTrimming.CharacterEllipsis;filename.Margin=new Thickness(0,0,8,0);
        wrap.Children.Add(Pair(filename,pickers,9));
        var name=Text("动作名称",13,"#1C3550",true);name.Margin=new Thickness(0,12,0,7);wrap.Children.Add(name);
        random.VerticalAlignment=VerticalAlignment.Center;random.Margin=new Thickness(15,0,0,0);
        wrap.Children.Add(Pair(title,random,0));
        var tips=new StackPanel{Margin=new Thickness(13,10,10,10)};
        tips.Children.Add(Text("素材要求",13,"#235DAB",true));
        var help=Text("透明 WebM（VP9）、动态 GIF 或 APNG（.apng / .png）。\n建议 640 × 360、24 帧/秒、2–10 秒，最长 30 秒、100 MB。\n角色居中偏下，首尾姿势接近。等比显示，静音播放。",12,"#4B6987");
        help.Margin=new Thickness(0,4,0,0);help.LineHeight=19;tips.Children.Add(help);
        wrap.Children.Add(new Border{Child=tips,Background=Brush("#F1F7FF"),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,14,0,0)});
        state.Margin=new Thickness(0,9,0,0);wrap.Children.Add(state);
        ticker.Tick+=delegate{Frame();};
        choose.Click+=delegate{Browse();};
        pause.Click+=delegate{Toggle();};
        drop.Cursor=Cursors.Hand;drop.MouseLeftButtonUp+=delegate{if(movie==null)Browse();else Toggle();};
        if(prior==null){
            AllowDrop=true;PreviewDragOver+=delegate(object sender,DragEventArgs e){e.Effects=!loading && e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
            Drop+=delegate(object sender,DragEventArgs e){
                var files=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(files==null||files.Length!=1){Error("请一次拖入一个动画文件。");return;}LoadFile(files[0]);
            };
        }else{
            title.Text=prior.Name;random.IsChecked=prior.Auto;choose.Visibility=Visibility.Collapsed;
            intro.Text="可修改名称或随机播放偏好。移出动作库不会删除源文件。";
            Loaded+=delegate{LoadFile(Extras.PathOf(prior));};
        }
        remove.Click+=delegate{
            if(prior!=null && MessageBox.Show(this,"将「"+prior.Name+"」移出动作库？源文件和本地副本都会保留。","移出动作库",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes){
                try{Extras.Remove(prior);Removed=true;DialogResult=true;}catch{Error("无法更新动作库，请稍后再试。");}
            }
        };
        accept.Click+=delegate{
            if(loading||cached==null)return;
            try{Result=Extras.Save(cached,title.Text,random.IsChecked==true,prior);DialogResult=true;}
            catch(ArgumentException ex){Error(ex.Message);}catch{Error("无法保存文件，请检查磁盘空间。");}
        };
        Closed+=delegate{closed=true;cancel.Cancel();Stop();Clean();};
    }
    void Browse(){
        if(loading||prior!=null)return;
        var file=new OpenFileDialog {Title="选择透明动画",Filter="透明动画|*.webm;*.gif;*.apng;*.png",CheckFileExists=true,Multiselect=false};
        if(file.ShowDialog(this)==true)LoadFile(file.FileName);
    }
    void Error(string msg){state.Text=msg;state.Foreground=Brush("#B14343");}
    void Clean(){
        string item=cached;cached=null;
        if(prior==null && item!=null)Discard(item);
    }
    static void Discard(string path){
        if(!String.Equals(System.IO.Path.GetDirectoryName(path),Data.Home,StringComparison.OrdinalIgnoreCase))return;
        Guid id;if(!Guid.TryParseExact(System.IO.Path.GetFileNameWithoutExtension(path),"N",out id))return;
        for(int i=0;i<8;i++){try{File.Delete(path);return;}catch(IOException){Thread.Sleep(20);}catch{return;}}
    }
    void Stop(){ticker.Stop();if(movie!=null)movie.Dispose();movie=null;}
    void Toggle(){
        if(movie==null)return;
        if(ticker.IsEnabled){ticker.Stop();pause.Content="继续预览";}else{ticker.Start();pause.Content="暂停预览";}
    }
    void Frame(){
        if(movie==null)return;
        byte[] b;
        if(movie.Next(out b)){
            surface.WritePixels(new Int32Rect(0,0,352,198),b,352*4,0);
            movie.Return(b);view.Source=surface;
        } else if(movie.Finished){
            bool failed=movie.Failed;movie.Dispose();
            if(failed){movie=null;accept.IsEnabled=false;ticker.Stop();Error("无法播放这段素材，请重新导出。");return;}
            movie=new Movie("",new System.Drawing.Size(352,198),cached);
        }
    }
    internal async void LoadFile(string path){
        if(loading||closed)return;
        if(!(SynchronizationContext.Current is DispatcherSynchronizationContext)){
            await Dispatcher.InvokeAsync(delegate{LoadFile(path);});return;
        }
        loading=true;choose.IsEnabled=false;accept.IsEnabled=false;Stop();Clean();view.Source=null;
        pause.Visibility=Visibility.Collapsed;invitation.Visibility=Visibility.Visible;
        filename.Text=System.IO.Path.GetFileName(path);filename.ToolTip=filename.Text;
        state.Foreground=Brush("#256BC6");state.Text="正在检查动画和透明背景…";
        string copy=null;
        try{
            if(!Extras.Allowed(path))throw new ArgumentException("格式不支持，请选择透明 WebM、GIF 或 APNG。");
            if(!File.Exists(path)||new FileInfo(path).Length>100L*1024*1024)throw new ArgumentException("请选择不超过 100 MB 的文件。");
            copy=prior==null?System.IO.Path.Combine(Data.Home,Guid.NewGuid().ToString("N")+System.IO.Path.GetExtension(path)):path;
            var ct=cancel.Token;
            int frames=await Task.Run(delegate{
                if(prior==null)File.Copy(path,copy,false);
                ct.ThrowIfCancellationRequested();return Extras.Inspect(copy,ct);
            });
            if(closed)return;
            if(prior==null){string s=System.IO.Path.GetFileNameWithoutExtension(path);title.Text=s.Substring(0,Math.Min(30,s.Length));}
            cached=copy;movie=new Movie("",new System.Drawing.Size(352,198),cached);
            invitation.Visibility=Visibility.Collapsed;
            ticker.Start();pause.Content="暂停预览";pause.Visibility=Visibility.Visible;accept.IsEnabled=true;
            state.Foreground=Brush("#147365");
            state.Text="透明动画  ·  约 "+(frames/12.0).ToString("0.#")+" 秒  ·  "+(prior==null?"确认后复制到本机，保留原文件。":"修改后立即生效。");
        }catch(ArgumentException ex){Error(ex.Message);}
        catch(OperationCanceledException){}
        catch{Error("无法读取文件，请检查动画或本机解码器。");}
        finally{
            if(prior==null && copy!=null && cached!=copy)Discard(copy);
            choose.IsEnabled=true;loading=false;
        }
    }
}
}
