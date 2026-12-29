using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;using System.Windows.Input;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
namespace WhaleCompanion {
internal sealed partial class Settings {
    readonly TextBox persona=new TextBox {MaxLength=500,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=106,Height=110,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalContentAlignment=VerticalAlignment.Top};
    readonly TextBlock personaTitle=T("",15,Ink,true);
    readonly TextBlock countdown=T("",13,Blue,true);
    public void SetSchedule(string text){if(countdown.Text!=text)countdown.Text=text;}
    void BuildTalk() {
        var p=pages[2];p.Children.Add(Row(TitleOf(Titles[2]),countdown));
        var speed=ChoiceList(Options.Labels,Array.IndexOf(Options.Speeds,draft.Minutes));
        speed.SelectionChanged+=delegate{draft.Minutes=Options.Speeds[speed.SelectedIndex];};
        var mode=ChoiceList(new[]{"优先使用 API，未连接时用本地台词","只用本地台词"},draft.LocalOnly?1:0);
        mode.SelectionChanged+=delegate{draft.LocalOnly=mode.SelectedIndex==1;};
        p.Children.Add(Split(Field("自动碎碎念",speed),Field("台词来源",mode),.43));
        p.Children.Add(Switch("鼠标键盘闲置 5 分钟后暂停自动发言",draft.PauseOnIdle,b=>draft.PauseOnIdle=b));
        string[] hours=Enumerable.Range(0,24).Select(x=>x.ToString("D2")+":00").ToArray();
        var from=ChoiceList(hours,draft.StartQuiet);var to=ChoiceList(hours,draft.EndQuiet);
        from.Width=110;to.Width=110;from.SelectionChanged+=delegate{draft.StartQuiet=from.SelectedIndex;};
        to.SelectionChanged+=delegate{draft.EndQuiet=to.SelectedIndex;};
        var range=Bar(from,T("   至   ",13,Muted),to);range.IsEnabled=draft.Quiet;range.Opacity=draft.Quiet?1:.48;
        var silent=Switch("定时免打扰",draft.Quiet,b=>{draft.Quiet=b;range.IsEnabled=b;range.Opacity=b?1:.48;});silent.Margin=M();
        p.Children.Add(Row(silent,range,15));p.Children.Add(Rule());
        var reset=Btn("恢复默认");reset.Click+=delegate{persona.Text=Options.DefaultPersona;};
        personaTitle.Text=draft.Character+"的人设";
        p.Children.Add(Row(personaTitle,reset,13));
        persona.Text=draft.CurrentPersona;persona.Margin=M(0,8,0,8);p.Children.Add(persona);
        var description=T("碎碎念和聊天共用名字和人设。聊天时还会发送你的消息和最近对话，请勿填写密钥。",12.5,Muted);
        description.TextWrapping=TextWrapping.Wrap;p.Children.Add(description);
        var link=Btn("管理 API");link.Click+=delegate{Go(3);};
        p.Children.Add(Row(T("免打扰期间暂停自动发言和随机动作，仍可手动点播。",12.5,Muted),link,17));
    }
    readonly TextBox search=new TextBox{MaxLength=45};
    readonly ComboBox category=ChoiceList(Library.Groups,0);
    readonly WrapPanel chips=new WrapPanel();
    readonly TextBlock total=T("",12.5,Muted);
    readonly ScrollViewer library=new ScrollViewer {VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Height=287};
    static readonly ImageSource[] previews=new ImageSource[Library.Actions.Length];
    internal static ImageSource PreviewFrame(int index){
        if(previews[index]==null){
            using(var stream=typeof(Settings).Assembly.GetManifestResourceStream("action"+index+".png")){
                var bmp=new System.Windows.Media.Imaging.BitmapImage();
                bmp.BeginInit();bmp.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bmp.StreamSource=stream;bmp.EndInit();bmp.Freeze();previews[index]=bmp;
            }
        }
        return previews[index];
    }
    static void ActionTile(Button b,string key,string title){
        int i=Array.IndexOf(Library.Actions,key);
        var stack=new StackPanel();
        var icon=new Image{Source=PreviewFrame(i),Height=63,Stretch=Stretch.Uniform};
        RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
        stack.Children.Add(icon);
        var text=T(title,12.5,"#233D59",true);text.HorizontalAlignment=HorizontalAlignment.Center;
        text.MaxWidth=136;text.TextTrimming=TextTrimming.CharacterEllipsis;b.ToolTip=title;
        stack.Children.Add(text);
        b.Tag=key;b.Content=stack;b.Padding=M();b.Margin=M(0,0,7,7);b.Width=146;b.Height=87;
        b.Background=C(new[]{"#EAF4FF","#E6F7F6","#F2F0FF","#FFF1E4"}[i%4]);
        System.Windows.Automation.AutomationProperties.SetName(b,title);
    }
    public void Filter(){
        if(roomPick!=null)roomPick.Visibility=RoomLink.EnabledFor(draft)?Visibility.Visible:Visibility.Collapsed;
        string q=search.Text.Trim();chips.Children.Clear();
        var choices=Extras.All.Select(x=>x.Name).Concat(Library.Actions);
        foreach(string s in choices){
            string title=s;
            if(title.IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
            if(category.SelectedIndex>0 && Library.Groups[Library.Group(s)]!=(string)category.SelectedItem)continue;
            string name=s;
            var b=Btn(title);b.Margin=M(0,0,7,8);b.Padding=M(12,5,12,5);b.MinHeight=33;
            if(Library.Has(name))ActionTile(b,name,title);
            b.Click+=delegate{play(name);Tell("正在点播  ·  "+title);};
            var custom=Extras.Find(name);
            if(custom!=null){
                b.Background=C("#E7F6F3");b.Foreground=C("#166D60");
                b.ToolTip="单击点播，右键管理"+(custom.Auto?"  ·  随机播放已开启":"  ·  仅点播");
                b.MouseRightButtonUp+=delegate(object s0,MouseButtonEventArgs e0){e0.Handled=true;EditMotion(custom);};
            }
            chips.Children.Add(b);
        }
        total.Text="共 "+chips.Children.Count+" 个动作";
        if(chips.Children.Count==0)chips.Children.Add(T("没有找到动作，试试其他关键词。",13,Muted));
        library.ScrollToTop();
    }
    void EditMotion(Extra item){
        var d=new ImportWindow(item){Owner=this,Icon=this.Icon};
        if(d.ShowDialog()!=true)return;
        search.Text="";category.SelectedItem="我的动作";
        Filter();
        if(d.Removed){Tell("动作已移出，原文件和本地副本已保留。");return;}
        if(d.Result!=null){
            play(d.Result.Name);
            Tell(item==null?"已添加并点播  ·  "+d.Result.Name:"动作已更新  ·  "+d.Result.Name);
        }
    }
    void Groups(){
        category.Items.Clear();
        foreach(string name in Library.Groups)
            if(name=="全部" || name=="我的动作" ||
               Library.Actions.Any(key=>Library.Groups[Library.Group(key)]==name))category.Items.Add(name);
        category.SelectedIndex=0;
    }
    void BuildActions() {
        var p=pages[1];
        Groups();
        var addMotion=Btn("＋  添加动作",true);addMotion.Click+=delegate{EditMotion(null);};
        total.Margin=M(0,0,14,0);
        p.Children.Add(Row(TitleOf(Titles[1]),Bar(total,addMotion)));
        int[] intervals={0,10,20,35,60,120,180,300};
        var rate=ChoiceList(intervals.Select(x=>x==0?"不随机播放":x>=60?"每 "+x/60+" 分钟":"每 "+x+" 秒"),Array.IndexOf(intervals,draft.RandomSeconds));
        rate.SelectionChanged+=delegate{draft.RandomSeconds=intervals[rate.SelectedIndex];};
        p.Children.Add(Split(Field("分类",category),Field("随机动作间隔",rate)));
        search.TextChanged+=delegate{Filter();};category.SelectionChanged+=delegate{Filter();};
        var roll=Btn("随机点播");roll.Click+=delegate{
            var items=chips.Children.OfType<Button>().ToArray();
            if(items.Length>0)items[new Random().Next(items.Length)].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        var sc=Row(search,roll);roll.Margin=M(9,0,0,0);
        p.Children.Add(Field("搜索动作",sc));
        p.Children.Add(Rule());
        var label=T("点选即可播放，右键可管理自己添加的动作。",12.5,Muted);
        var mine=Btn("我的动作");mine.Click+=delegate{search.Text="";category.SelectedItem="我的动作";Filter();};
        var brow=Row(label,MotionButtons(mine));brow.Margin=M(0,8,0,9);p.Children.Add(brow);
        library.Content=chips;p.Children.Add(library);Filter();
    }
    readonly ComboBox profiles=new ComboBox();
    readonly TextBox profileName=new TextBox{MaxLength=36},url=new TextBox{MaxLength=420},model=new TextBox{MaxLength=180};
    readonly PasswordBox password=new PasswordBox{MaxLength=2048};
    readonly CheckBox anonymous=new CheckBox{Content="无需密钥"};
    readonly TextBlock keyHint=T("",12.5,Muted);
    readonly Button remove=Btn("删除");
    readonly Button test=Btn("测试连接");
    readonly Button list=Btn("获取模型");
    bool loading;
    void KeyStatus(){
        var profile=draft.Selected;
        password.IsEnabled=anonymous.IsChecked!=true;
        string msg="新密钥仅用于这个地址，保存后由 Windows 当前用户加密。";
        if(!password.IsEnabled)msg="不发送身份凭据。保存会清除这份配置内的密钥。";
        else if(!String.IsNullOrEmpty(profile.Secret) && password.Password.Length==0){
            msg="地址已更改，请为新地址输入密钥。";
            try{if(Profile.Endpoint(url.Text)==profile.Base)msg="已加密保存。留空沿用原密钥，修改地址后请重新输入。";}catch{}
        }
        keyHint.Text=msg;
    }
    void Reload(){
        loading=true;profiles.Items.Clear();
        foreach(var p in draft.Profiles)profiles.Items.Add(p.Name);
        profiles.SelectedIndex=draft.Active;
        var a=draft.Selected;profileName.Text=a.Name;url.Text=a.Base;model.Text=a.Model;
        password.Clear();anonymous.IsChecked=a.Anonymous;remove.IsEnabled=draft.Profiles.Count>1;
        KeyStatus();loading=false;
    }
    Profile ReadFields(bool needModel,bool allowEmpty=false){
        var p=draft.Selected.Clone();p.Name=profileName.Text.Trim();p.Model=model.Text.Trim();
        if(p.Name.StartsWith("sk-")||p.Model.StartsWith("sk-")||url.Text.Contains("/sk-"))throw new ArgumentException("密钥只能填入专用密码框。");
        if(p.Name.Length==0)throw new ArgumentException("请填写配置名称。");
        if(needModel&&p.Model.Length==0)throw new ArgumentException("请填写模型 ID，或先获取模型。");
        string target=Profile.Endpoint(url.Text);
        if(target!=p.Base)p.Secret="";
        p.Base=target;p.Anonymous=anonymous.IsChecked==true;
        if(p.Anonymous)p.Secret="";
        else if(password.Password.Length>0)p.SetSecret(password.Password);
        else if(String.IsNullOrEmpty(p.Secret)&&!allowEmpty)throw new ArgumentException("请为当前地址输入密钥，或选择无需密钥。");
        return p;
    }
    void Keep(bool final){
        // Fully offline usage must not require a model or a key to save unrelated preferences.
        bool blank=String.IsNullOrWhiteSpace(url.Text)&&String.IsNullOrWhiteSpace(model.Text)
            &&password.Password.Length==0&&anonymous.IsChecked!=true&&String.IsNullOrEmpty(draft.Selected.Secret);
        Profile p;
        if(blank){
            string name=profileName.Text.Trim();
            if(name.Length==0 || name.StartsWith("sk-"))throw new ArgumentException("请填写有效的配置名称。");
            p=new Profile{Name=name};
        }else p=ReadFields(true,draft.LocalOnly);
        if(draft.Profiles.Where((r,i)=>i!=draft.Active).Any(r=>String.Equals(r.Name,p.Name,StringComparison.OrdinalIgnoreCase)))throw new ArgumentException("这个配置名已使用，请取另一个名称。");
        draft.Profiles[draft.Active]=p;
    }
    async void CheckConnection(bool catalog){
        if(busy)return;
        try{
            Profile p=ReadFields(!catalog);busy=true;pages[3].IsEnabled=false;footer.IsEnabled=false;
            Tell(catalog?"正在获取可用模型…":"正在发送一条简短的测试请求…");
            if(catalog){
                string[] names=await Gateway.Models(p);
                if(!IsVisible)return;
                var menu=new ContextMenu{MaxHeight=310,PlacementTarget=model,Placement=PlacementMode.Bottom,MinWidth=260};
                foreach(var item in names){string id=item;var mi=new MenuItem{Header=id};mi.Click+=delegate{model.Text=id;Tell("已选模型  ·  "+id);};menu.Items.Add(mi);}
                pages[3].IsEnabled=true;menu.IsOpen=true;Tell("已获取 "+names.Length+" 个模型，请选择。");
            }else {
                await Gateway.Ask(p,"简短回答。","请只回复「连接成功」。");
                Tell("连接成功  ·  "+p.Model);
            }
        }catch(ArgumentException ex){Tell(ex.Message,true);}
         catch(Failure ex){Tell(ex.Message,true);}
         catch{Tell("测试失败，请核对配置。",true);}
        finally{busy=false;pages[3].IsEnabled=true;footer.IsEnabled=true;}
    }
    void BuildApi(){
        var p=BuildApiSections();
        var add=Btn("＋  新增");add.Margin=M(10,0,8,0);
        remove.Foreground=C("#B84344");remove.Background=C("#FFF1F1");
        add.Click+=delegate{
            try{Keep(false);}catch(ArgumentException ex){Tell(ex.Message,true);return;}
            int i=1;while(draft.Profiles.Any(x=>x.Name=="新接口 "+i))i++;
            draft.Profiles.Add(new Profile{Name="新接口 "+i});draft.Active=draft.Profiles.Count-1;
            Reload();profileName.Focus();profileName.SelectAll();Tell("添加地址和模型后，可以先测试再保存。");
        };
        remove.Click+=delegate{
            if(draft.Profiles.Count<=1)return;
            if(MessageBox.Show(this,"要移除「"+draft.Selected.Name+"」吗？保存后生效。","移除 API 配置",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            draft.Profiles.RemoveAt(draft.Active);draft.Active=Math.Max(0,draft.Active-1);Reload();Tell("已从草稿移除，取消可撤回。");
        };
        profiles.SelectionChanged+=delegate{
            if(loading||profiles.SelectedIndex<0)return;
            int i=profiles.SelectedIndex;
            try{Keep(false);}
            catch(ArgumentException ex){
                loading=true;profiles.SelectedIndex=draft.Active;loading=false;Tell(ex.Message,true);return;
            }
            draft.Active=i;Reload();Tell("保存后切换到「"+draft.Selected.Name+"」。");
        };
        p.Children.Add(Split(Field("当前配置",Row(profiles,Bar(add,remove))),Field("配置名称",profileName),.63));
        p.Children.Add(Field("接口地址  /  Base URL",url));
        var help=T("支持 OpenAI 兼容地址，可填 /v1 或 /chat/completions。仅本机服务可用 HTTP。",12,Muted);help.TextWrapping=TextWrapping.Wrap;help.Margin=M(0,6);p.Children.Add(help);
        list.Margin=M(9,0,0,0);list.Click+=delegate{CheckConnection(true);};
        p.Children.Add(Field("模型 ID",Row(model,list)));
        anonymous.Margin=M(13,0,0,0);anonymous.VerticalAlignment=VerticalAlignment.Center;
        anonymous.Click+=delegate{password.Clear();KeyStatus();};
        url.TextChanged+=delegate{if(!loading){password.Clear();KeyStatus();}};
        password.PasswordChanged+=delegate{if(!loading)KeyStatus();};
        p.Children.Add(Field("API 密钥",Row(password,anonymous)));keyHint.Margin=M(0,6);p.Children.Add(keyHint);
        test.Click+=delegate{CheckConnection(false);};
        p.Children.Add(Row(T("测试会向当前地址发送一条简短请求。",12.5,Muted),test,10));
        Reload();
    }
}
}
