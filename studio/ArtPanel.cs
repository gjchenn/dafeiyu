using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace WhaleCompanion {
internal sealed partial class Settings {
    internal const int ArtApiPage=7;
    readonly StackPanel chatSection=new StackPanel(),artSection=new StackPanel();
    readonly Button chatTab=Btn("聊天 API"),artTab=Btn("绘画 API");
    readonly Button revertArt=Btn("撤销修改");
    readonly TextBox artUrl=new TextBox{MaxLength=520},artModel=new TextBox{MaxLength=110};
    readonly PasswordBox artKey=new PasswordBox{MaxLength=2048};
    readonly TextBlock artKeyHint=T("",12.5,Muted),artState=T("",13,Muted,true);
    readonly CheckBox clearArt=new CheckBox{Content="清除已保存的绘画密钥，同时关闭自动配图",Margin=M(0,17)};
    DiaryArt artwork;
    DiaryArt.Settings artOriginal;
    readonly TextBlock[,] usageValues=new TextBlock[2,4];
    readonly TextBlock usageNote=T("",12,Muted);
    readonly System.Windows.Threading.DispatcherTimer usageClock=new System.Windows.Threading.DispatcherTimer{
        Interval=TimeSpan.FromSeconds(2)
    };

    Border UsagePanel(){
        var grid=new Grid();
        foreach(double weight in new[]{1.15,1.15,1.15,1.35,.9})
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(weight,GridUnitType.Star)});
        string[] headers={"Token 用量","输入","输出","合计","调用次数"};
        for(int r=0;r<3;r++){
            grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(r==0?21:24)});
            for(int col=0;col<headers.Length;col++){
                var cell=T(r==0?headers[col]:col==0?(r==1?"今日":"累计"):"",r==0?12.5:14,
                    r==0?Muted:col==3?Blue:Ink,col==3||col==0);
                if(col!=0)cell.TextAlignment=TextAlignment.Right;
                if(r>0 && col>0)usageValues[r-1,col-1]=cell;
                Grid.SetRow(cell,r);Grid.SetColumn(cell,col);grid.Children.Add(cell);
            }
        }
        var stack=new StackPanel();
        stack.Children.Add(grid);usageNote.Margin=M(0,5);usageNote.TextWrapping=TextWrapping.Wrap;
        stack.Children.Add(usageNote);
        var card=new Border{Background=C("#F3F8FF"),BorderBrush=C("#DFEAF9"),BorderThickness=M(1,1,1,1),
            CornerRadius=new CornerRadius(12),Padding=M(15,9,15,9),Margin=M(0,12,0,1),Child=stack};
        usageClock.Tick+=delegate{RefreshUsage();};
        card.IsVisibleChanged+=delegate{
            if(card.IsVisible){RefreshUsage();usageClock.Start();}
            else usageClock.Stop();
        };
        Closed+=delegate{usageClock.Stop();};
        return card;
    }
    static string UsageNumber(long count,long reports,long calls){
        if(calls!=0 && reports==0)return "—";
        return count.ToString("N0")+(reports<calls?"*":"");
    }
    void RefreshUsage(){
        bool art=artSection.Visibility==Visibility.Visible;
        var usage=TokenUsage.Read(art);
        var all=usage.All;
        int row=0;
        foreach(var stats in new[]{usage.Today,all}){
            string[] numbers={UsageNumber(stats.Input,stats.InputReports,stats.Calls),
                UsageNumber(stats.Output,stats.OutputReports,stats.Calls),
                UsageNumber(stats.Total,stats.TotalReports,stats.Calls),stats.Calls.ToString("N0")};
            for(int col=0;col<numbers.Length;col++){
                var cell=usageValues[row,col];
                if(cell.Text!=numbers[col]){cell.Text=numbers[col];cell.ToolTip=numbers[col];}
            }
            row++;
        }
        string scope=art?"本机绘画接口":"本机全部聊天接口";
        string note=scope+" · 按本地日期统计"+(art?"，含自动配图和手动作画":"，含测试连接");
        if(all.TotalReports<all.Calls || all.InputReports<all.Calls || all.OutputReports<all.Calls){
            long missing=all.Calls-all.TotalReports;
            note=scope+" · "+(missing>0?missing.ToString("N0")+" 次未返回完整用量":"部分调用仅返回总量")+"。— 未提供，* 仅含已上报部分";
        }
        if(usage.Warning!="")note=usage.Warning;
        if(usageNote.Text!=note){
            usageNote.Text=note;usageNote.Foreground=C(usage.Warning==""?Muted:"#AB4920");
            usageNote.ToolTip=(art?"仅统计实际请求生图接口的调用。":"包含聊天、碎碎念、日记、抖音助手和测试连接。")+
                "只记录收到成功响应的调用，不含获取模型、本地台词或历史估算。";
        }
    }

    StackPanel BuildApiSections(){
        var p=pages[3];
        artTab.Margin=M(6);
        chatTab.Click+=delegate{Go(3);};
        artTab.Click+=delegate{Go(ArtApiPage);};
        p.Children.Add(Row(TitleOf(Titles[3]),Bar(chatTab,artTab)));
        p.Children.Add(UsagePanel());
        p.Children.Add(chatSection);p.Children.Add(artSection);
        artwork=DiaryArt.ForDesktop(live.LocalOnly);
        artSection.Children.Add(Row(T("日记插画  ·  OpenAI 兼容",14,Ink,true),artState,21));
        artSection.Children.Add(Field("绘画接口地址  /  Base URL",artUrl));
        artSection.Children.Add(Row(T("可填基础地址或完整的 /images/generations 地址。本机服务可用 HTTP。",12,Muted),new Border(),6));
        artSection.Children.Add(Field("生图模型 ID",artModel));
        artSection.Children.Add(Field("绘画 API 密钥",artKey));
        artKeyHint.Margin=M(0,6);artSection.Children.Add(artKeyHint);
        revertArt.Click+=delegate{
            try{LoadArtConnection(artwork.Connection());Tell("已恢复上次保存的绘画接口。");}
            catch{Tell("无法读取绘画配置，请检查本机文件。",true);}
        };
        revertArt.Visibility=Visibility.Hidden;
        artSection.Children.Add(Row(clearArt,revertArt,4));
        artSection.Children.Add(Rule());
        var help=T("接口需以 b64_json 返回 PNG 图片。\n在「大肥鱼日记 → 绘画设置」中调整画风、画幅和自动配图。",13,Muted);
        help.TextWrapping=TextWrapping.Wrap;help.LineHeight=22;help.Margin=M(0,12);
        artSection.Children.Add(help);
        artUrl.TextChanged+=delegate{artKey.Clear();ArtKeyStatus();};
        artModel.TextChanged+=delegate{ArtKeyStatus();};
        artKey.PasswordChanged+=delegate{ArtKeyStatus();};
        clearArt.Click+=delegate{ArtKeyStatus();};
        return chatSection;
    }
    bool ArtChanged(){
        return artOriginal!=null&&(artOriginal.endpoint!=artUrl.Text||artOriginal.model!=artModel.Text||
            artKey.Password.Length>0||clearArt.IsChecked==true);
    }
    void ArtKeyStatus(){
        bool clear=clearArt.IsChecked==true;
        bool saved=artOriginal!=null&&!String.IsNullOrEmpty(artOriginal.secret);
        artUrl.IsEnabled=artModel.IsEnabled=artKey.IsEnabled=!clear;
        clearArt.Visibility=saved?Visibility.Visible:Visibility.Collapsed;
        bool changed=ArtChanged();
        revertArt.Visibility=changed?Visibility.Visible:Visibility.Hidden;
        artState.Text=changed?"待保存":saved?"已保存独立密钥":"待配置";
        artState.Foreground=C(changed?Blue:saved?"#227262":Muted);
        if(changed){hint.Foreground=C(Muted);hint.Text="仅保存绘画接口，聊天配置保持不变。";hint.ToolTip=hint.Text;}
        artKeyHint.Text=clear?"保存后清除密钥，已有的画作会保留。":
            artKey.Password.Length>0||!saved?"密钥由 Windows 加密保存在本机，与聊天密钥分开。":
            artUrl.Text==artOriginal.endpoint?"已加密保存。留空沿用原密钥，修改地址后请重新输入。":"更换地址时，请填写该地址专用的绘画密钥。";
    }
    void LoadArtConnection(DiaryArt.Settings s){
        artOriginal=s;
        artUrl.Text=s.endpoint;artModel.Text=s.model;
        clearArt.IsChecked=false;artKey.Clear();ArtKeyStatus();
    }
    void SelectApi(bool art){
        artSection.Visibility=art?Visibility.Visible:Visibility.Collapsed;
        chatSection.Visibility=art?Visibility.Collapsed:Visibility.Visible;
        RefreshUsage();
        foreach(var tab in new[]{chatTab,artTab}){
            bool selected=art==(tab==artTab);
            tab.Foreground=C(selected?"#165FC6":"#4B627E");
            tab.Background=selected?C("#DDEBFF"):Brushes.Transparent;
            tab.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
        }
        if(!art)return;
        apply.Content="保存绘画接口";
        hint.Text="仅保存绘画接口，聊天配置保持不变。";hint.ToolTip=hint.Text;
        try{if(!ArtChanged())LoadArtConnection(artwork.Connection());}
        catch{artOriginal=null;Tell("无法读取绘画配置，请检查本机文件。",true);}
    }
    bool HandleArtSave(){
        if(view.Content!=pages[3]||artSection.Visibility!=Visibility.Visible){
            if(!ArtChanged())return false;
            Go(ArtApiPage);Tell("请先保存或撤销绘画接口的修改。",true);return true;
        }
        try{
            bool clear=clearArt.IsChecked==true;
            LoadArtConnection(artwork.SaveConnection(artOriginal,artUrl.Text,artModel.Text,artKey.Password,clear));
            Tell(clear?"已清除绘画密钥，自动配图已关闭。":"绘画接口已保存。");
            if(journal!=null)journal.RefreshJournal();
            var pane=JournalWindow==null?null:JournalWindow.Content as StudioPane;
            if(pane!=null)pane.RefreshJournal();
        }catch(Failure ex){Tell(ex.Message,true);}
        catch{Tell("绘画接口保存失败，请检查本机目录权限。",true);}
        return true;
    }
}
}
