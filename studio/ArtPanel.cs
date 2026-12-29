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

    StackPanel BuildApiSections(){
        var p=pages[3];
        artTab.Margin=M(6);
        chatTab.Click+=delegate{Go(3);};
        artTab.Click+=delegate{Go(ArtApiPage);};
        p.Children.Add(Row(TitleOf(Titles[3]),Bar(chatTab,artTab)));
        p.Children.Add(chatSection);p.Children.Add(artSection);
        chatSection.Children.Add(Row(T("OpenAI 兼容  ·  Chat Completions",12.5,Muted),new Border(),8));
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
