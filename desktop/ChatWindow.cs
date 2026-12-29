using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Forms.Integration;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;

namespace WhaleCompanion {
internal sealed class ChatWindow:Window {
    readonly FrameworkElement root;
    readonly TextBox input;
    readonly StackPanel log;
    readonly ScrollViewer scroll;
    readonly Button send;
    readonly Action<int> configure;
    readonly Action<bool,bool> react;
    readonly Options opt;
    readonly Conversation thread;
    readonly ImageSource avatar;
    internal Func<Profile,ChatEntry[],CancellationToken,Task<string>> Complete=Gateway.Complete;
    CancellationTokenSource current;
    Action noticeClick;
    bool closed,failed;
    string pending;
    public bool Sending { get{return current!=null;} }
    bool Online {get{return !opt.LocalOnly && opt.Selected.Ready;}}
    T Part<T>(string id) where T:FrameworkElement {return (T)root.FindName(id);}
    TextBlock Label(string id){return Part<TextBlock>(id);}
    Button Btn(string id){return Part<Button>(id);}
    Brush ColorOf(string id){return (Brush)root.FindResource(id);}
    static SolidColorBrush Ink(string value){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));}

    public ChatWindow(Options options,Conversation history,Action<int> setup,Action<bool,bool> reaction){
        opt=options;thread=history;configure=setup;react=reaction;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
        Background=Brushes.Transparent;WindowStartupLocation=WindowStartupLocation.Manual;
        Width=426;Height=542;MinWidth=352;MinHeight=400;
        FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI");
        using(var file=typeof(ChatWindow).Assembly.GetManifestResourceStream("Chat.xaml"))
            root=(FrameworkElement)XamlReader.Load(file);
        Content=root;
        avatar=PetIcon.For();
        root.Resources["Ink"]=Ink("#172F4B");root.Resources["Muted"]=Ink("#586F86");
        root.Resources["Paper"]=Ink("#F4F9FF");root.Resources["Accent"]=Ink("#2069CE");
        root.Resources["Soft"]=Ink("#E0EFFF");root.Resources["Line"]=Ink("#DDE9F2");root.Resources["Mine"]=Ink("#D3EAFE");
        Icon=PetIcon.For();Part<Ellipse>("Portrait").Fill=Portrait(false);
        Part<Image>("Hero").Source=Settings.PreviewFrame(Array.IndexOf(Library.Actions,Library.Hello));
        Label("Greeting").Text="嗨，给你留了个海景位！";
        Label("Intro").Text="今天想聊点什么？慢慢说，我在。";
        Part<DockPanel>("DragArea").MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
            if(e.ButtonState==MouseButtonState.Pressed)DragMove();
        };
        Part<Thumb>("Sizer").DragDelta+=delegate(object sender,DragDeltaEventArgs e){
            Width=Math.Max(MinWidth,Math.Min(MaxWidth,ActualWidth+e.HorizontalChange));
            Height=Math.Max(MinHeight,Math.Min(MaxHeight,ActualHeight+e.VerticalChange));
        };
        Btn("Dismiss").Click+=delegate{Close();};
        Btn("Pin").Click+=delegate{Pin(!Topmost);};
        Btn("Preferences").Click+=delegate{SettingsFor(opt.LocalOnly?2:3);};
        Btn("Preferences").ToolTip="聊天使用控制台里已保存的 API 和人设。每次最多附带最近 8 轮对话。";
        Btn("NewChat").Click+=delegate{Reset();};
        Btn("NoticeAction").Click+=delegate{if(noticeClick!=null)noticeClick();};
        input=Part<TextBox>("Input");send=Btn("Send");
        log=Part<StackPanel>("Log");scroll=Part<ScrollViewer>("Scroll");
        foreach(var text in new[]{"陪我聊聊","给我打气","讲个笑话"}){
            var chip=new Button{Content=text,FontSize=12.5,Margin=new Thickness(4,0,4,0),Padding=new Thickness(13,6,13,6),
                Background=Brushes.White,BorderThickness=new Thickness(1),Foreground=ColorOf("Accent")};
            chip.Click+=delegate{input.Text=(string)chip.Content;FocusInput();};
            Part<StackPanel>("Suggestions").Children.Add(chip);
        }
        input.TextChanged+=delegate{
            thread.Draft=input.Text;
            if(failed){failed=false;ShowMode();}
            UpdateInput();
        };
        input.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            // IME-processed Enter confirms composition. Only plain Enter submits.
            if(e.Key==Key.Return && Keyboard.Modifiers==ModifierKeys.None){
                e.Handled=true;if(!Sending)Submit();
            }
        };
        send.Click+=delegate{if(Sending)Cancel();else Submit();};
        PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.Escape){e.Handled=true;if(Sending)Cancel();else Close();}
        };
        Closing+=delegate{closed=true;Cancel();};
        ElementHost.EnableModelessKeyboardInterop(this);
        input.Text=thread.Draft;Restore();ShowMode();RefreshIdentity();
        Loaded+=delegate{FocusInput();Bottom();};
    }
    ImageBrush Portrait(bool working){
        return new ImageBrush(avatar);
    }
    public void RefreshIdentity(){
        Title=opt.Character+" · 聊天";
        Label("Character").Text=opt.Character;
        Label("Character").ToolTip=opt.Character;
        UpdateInput();
    }
    void Pin(bool on){
        Topmost=on;var b=Btn("Pin");b.Background=on?ColorOf("Soft"):Brushes.Transparent;
        b.Foreground=ColorOf(on?"Accent":"Muted");b.ToolTip=on?"取消置顶":"窗口置顶";
    }
    void SettingsFor(int page){Pin(false);configure(page);}
    public void FocusInput(){input.Focus();input.CaretIndex=input.Text.Length;}
    public void OpenNear(System.Drawing.Rectangle head){
        var h=new WindowInteropHelper(this).EnsureHandle();
        var mat=HwndSource.FromHwnd(h).CompositionTarget.TransformFromDevice;
        var screen=System.Windows.Forms.Screen.FromRectangle(head).WorkingArea;
        Func<System.Drawing.Rectangle,Rect> toRect=r=>new Rect(mat.Transform(new Point(r.Left,r.Top)),mat.Transform(new Point(r.Right,r.Bottom)));
        var area=toRect(screen);var pet=toRect(head);
        MinWidth=Math.Min(MinWidth,area.Width);MinHeight=Math.Min(MinHeight,area.Height);
        MaxWidth=area.Width;MaxHeight=area.Height;
        Width=Math.Min(Width,area.Width);Height=Math.Min(Height,area.Height);
        double x=pet.Left-Width>=area.Left ? pet.Left-Width : pet.Right;
        Left=Math.Max(area.Left,Math.Min(area.Right-Width,x));
        Top=Math.Max(area.Top,Math.Min(area.Bottom-Height,pet.Bottom-Height+10));
        Show();Activate();FocusInput();
    }
    void Bottom(bool revealReply=false){
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,(Action)delegate{
            if(closed)return;
            scroll.UpdateLayout();
            if(revealReply && log.Children.Count>0){
                var row=(FrameworkElement)log.Children[log.Children.Count-1];
                if(row.ActualHeight+20>scroll.ViewportHeight){
                    scroll.ScrollToVerticalOffset(row.TransformToAncestor(log).Transform(new Point()).Y-4);
                    return;
                }
            }
            scroll.ScrollToBottom();
        });
    }
    void ShowMode(){
        if(opt.LocalOnly)Notice("正在使用本地台词。聊天需要在「碎碎念」中启用 API。","去设置",delegate{SettingsFor(2);});
        else if(!opt.Selected.Ready)Notice("先在控制台配置 API，保存后就能聊天。","去配置",delegate{SettingsFor(3);});
        else Notice(null,null,null);
    }
    void Notice(string text,string action,Action click){
        noticeClick=click;
        Label("NoticeText").Text=text;Btn("NoticeAction").Content=action;
        Part<Border>("Notice").Visibility=text==null?Visibility.Collapsed:Visibility.Visible;
    }
    void UpdateInput(){
        bool busy=Sending;
        input.IsReadOnly=busy;
        bool over=input.Text.Length>Conversation.MaxInput;
        send.IsEnabled=busy||(!over&&!String.IsNullOrWhiteSpace(input.Text)&&(Online||RoomLink.OfflineCommand(opt,input.Text)||(RoomLink.EnabledFor(opt)&&DouyinAssistant.IsCommand(input.Text))));
        string label=busy?"停止":"发送";
        AutomationProperties.SetName(send,label);Label("SendText").Text=label;
        Part<Path>("SendIcon").Data=Geometry.Parse(busy?"M4 4 H14 V14 H4 Z":"M2 8 L16 2 11 16 8 10 Z M8 10 L16 2");
        Label("Keys").Text=busy?"Esc 停止回复":over?"请缩短至 "+Conversation.MaxInput+" 字以内":"Enter 发送   ·   Shift + Enter 换行";
        Label("Keys").Foreground=ColorOf(over?"Accent":"Muted");
        Label("Placeholder").Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        Label("Placeholder").Text=busy?"等我想一想…":"和"+opt.Character+"说点什么…";
        Label("Status").Text=busy?"正在想…":!Online?(opt.LocalOnly?"本地台词模式":"未配置 API"):"在听呢";
        Part<Ellipse>("Dot").Fill=Ink(Online?"#31AF85":"#B6AFA8");
        Btn("NewChat").IsEnabled=thread.Count>0||busy||input.Text.Length>0;
    }
    void Append(bool mine,string text,bool waiting=false){
        var row=new DockPanel{Margin=new Thickness(0,10,0,0)};
        if(!mine){
            var pic=new Border{Background=ColorOf("Soft"),CornerRadius=new CornerRadius(17),
                Child=new Ellipse{Fill=Portrait(waiting)},Width=34,Height=34,
                VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,0,7,0)};
            RenderOptions.SetBitmapScalingMode(pic,BitmapScalingMode.HighQuality);
            DockPanel.SetDock(pic,Dock.Left);row.Children.Add(pic);
        }
        var words=new TextBox{Text=text,IsReadOnly=true,IsTabStop=false,IsUndoEnabled=false,
            Foreground=ColorOf(waiting?"Muted":"Ink"),VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        words.PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e){scroll.ScrollToVerticalOffset(scroll.VerticalOffset-e.Delta*.42);e.Handled=true;};
        var bubble=new Border{Padding=new Thickness(11,8,11,9),BorderBrush=ColorOf("Line"),Child=words,
            Background=mine?ColorOf("Mine"):Brushes.White,BorderThickness=new Thickness(mine?0:1),
            HorizontalAlignment=mine?HorizontalAlignment.Right:HorizontalAlignment.Left,
            CornerRadius=mine?new CornerRadius(15,4,15,15):new CornerRadius(4,15,15,15),
            Margin=mine?new Thickness(50,0,0,0):new Thickness(0,0,12,0)};
        row.Children.Add(bubble);log.Children.Add(row);
    }
    void Restore(){
        log.Children.Clear();
        foreach(var e in thread.Entries)Append(e.role=="user",e.content);
        Part<Viewbox>("Welcome").Visibility=thread.Count==0?Visibility.Visible:Visibility.Collapsed;
    }
    void Reset(){
        if(MessageBox.Show(this,"清空这段聊天和输入框里的草稿，重新开始吗？","新对话",
            MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes||closed)return;
        Cancel();thread.Clear();input.Clear();input.IsUndoEnabled=false;input.IsUndoEnabled=true;failed=false;
        Restore();ShowMode();UpdateInput();FocusInput();
    }
    void Cancel(){
        var old=current;
        if(old==null)return;
        current=null;old.Cancel();react(false,false);
        thread.Draft=pending;
        if(closed)return;
        input.Text=pending;Restore();ShowMode();UpdateInput();FocusInput();Bottom();
    }
    async void Submit(){
        string text=input.Text.Trim();
        if(closed||Sending||text.Length==0||input.Text.Length>Conversation.MaxInput)return;
        if(RoomLink.EnabledFor(opt)&&DouyinAssistant.IsCommand(text)){
            input.Clear();UpdateInput();DouyinAssistant.Draft(opt,text);
            Notice(DouyinAssistant.IsDraft(text)?"已转到抖音助手，请确认任务后再开始。":"抖音助手已在桌宠控制台打开。","知道了",ShowMode);return;
        }
        if(!Online){
            if(!RoomLink.OfflineCommand(opt,text))return;
            string received=RoomLink.Chat(opt,text);
            if(received==null)return;
            input.Clear();UpdateInput();
            Notice("小屋已收到动作「"+RoomLink.Label(received)+"」。本次未调用 API。","知道了",ShowMode);
            return;
        }
        var roomTurn=new RoomLink.ChatTurn(opt,text);
        var request=new CancellationTokenSource();
        current=request;pending=text;failed=false;
        input.Clear();ShowMode();UpdateInput();
        if(roomTurn.Immediate!=null)Label("Status").Text="小屋 · "+RoomLink.Label(roomTurn.Immediate);
        Part<Viewbox>("Welcome").Visibility=Visibility.Collapsed;
        Append(true,text);Append(false,"正在想…",true);Bottom();
        react(true,false);
        string answer=null,error=null;
        try{
            var snapshot=opt.Copy();
            string facts=await Weather.ForPrompt(snapshot,request.Token);
            request.Token.ThrowIfCancellationRequested();
            string system=snapshot.NamedPersona+"\n供参考的环境信息："+facts+"。没有提供天气时不要编造实况。";
            system+=roomTurn.Instruction();
            string reply=Conversation.Plain(await Complete(snapshot.Selected,thread.Prompt(system,text),request.Token));
            answer=Conversation.Plain(roomTurn.Clean(reply));
        }catch(Failure ex){error=ex.Message;}
         catch(Exception){error="这次没能收到回复，请稍后重试。";}
        finally{request.Dispose();}
        if(closed||current!=request)return;
        current=null;react(false,answer!=null);
        string selected=answer!=null?roomTurn.Commit():roomTurn.Immediate;
        if(answer!=null){
            log.Children.RemoveAt(log.Children.Count-1);
            if(RoomLink.EnabledFor(opt)&&opt.ChatHints)DouyinAssistant.NoteTopic(text);
            if(thread.Record(text,answer))Restore();else Append(false,answer);
        }else{
            Restore();input.Text=text;failed=true;
            Notice(error,"重试",Submit);
        }
        UpdateInput();if(selected!=null)Label("Status").Text="小屋 · "+RoomLink.Label(selected);
        if(IsActive)FocusInput();Bottom(answer!=null);
    }
}
}
