using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Documents;
using System.Diagnostics;

namespace WhaleCompanion {
internal sealed partial class Settings {
    readonly TextBox cityBox=new TextBox{MaxLength=48};
    readonly Button findPlace=Btn("查找城市"), previewSky=Btn("查看天气");
    readonly TextBlock placeNote=T("",12.5,Muted);
    CancellationTokenSource lookup;
    ContextMenu results;
    int sequence;
    static TextBlock Explanation(string msg){
        var t=T(msg,12.5,Muted);
        t.TextWrapping=TextWrapping.Wrap;t.LineHeight=20;t.Margin=M(0,6,0,0);
        return t;
    }
    void StopLookup(){
        sequence++;
        if(lookup!=null){lookup.Cancel();lookup.Dispose();lookup=null;}
        if(results!=null){results.IsOpen=false;results=null;}
    }
    bool SelectedPlace(){return draft.WeatherPlace!=null && draft.WeatherPlace.Valid && draft.WeatherPlace.name==cityBox.Text.Trim();}
    void PlaceStatus(string text=null){
        bool selected=SelectedPlace();
        findPlace.IsEnabled=draft.UseWeather&&lookup==null;
        previewSky.IsEnabled=draft.UseWeather&&selected&&lookup==null;
        if(text==null){
            if(!draft.UseWeather)text="天气已关闭。填入城市后可以只聊当地话题，留空则不使用地区。";
            else if(selected)text="已选  "+draft.WeatherPlace.Label;
            else text="输入市、区、县名或拼音，点「查找城市」后选择所在地区。";
        }
        placeNote.Text=text;placeNote.ToolTip=text;
    }
    ContextMenu PlaceOptions(Place[] values){
        var menu=new ContextMenu{MaxHeight=312,MinWidth=Math.Max(300,cityBox.ActualWidth),
            Background=Brushes.White,BorderBrush=C("#D4E2F4"),FontFamily=FontFamily,
            Placement=PlacementMode.Bottom,PlacementTarget=cityBox};
        foreach(var match in values){
            var option=match;
            bool first=menu.Items.Count==0;
            var item=new MenuItem{Header=T(option.Label,14,first?Blue:Ink,first),MinHeight=35};
            System.Windows.Automation.AutomationProperties.SetName(item,option.Label);
            item.Click+=delegate{
                cityBox.Text=option.name;draft.WeatherPlace=option;
                PlaceStatus();
            };
            menu.Items.Add(item);
        }
        return menu;
    }
    async void Lookup(bool preview){
        if(!draft.UseWeather)return;
        StopLookup();
        int request=sequence;
        lookup=new CancellationTokenSource();
        var token=lookup.Token;
        PlaceStatus(preview?"正在获取天气…":"正在查找城市…");
        string hint=null;
        try{
            if(preview){
                var reading=await Weather.Current(draft.WeatherPlace,token);
                if(request!=sequence)return;
                hint=draft.WeatherPlace.Label+"    "+reading;
            }else{
                var values=await Weather.Search(cityBox.Text.Trim(),token);
                if(request!=sequence)return;
                if(values.Length==0){hint="没有找到匹配的地区，可以加上省市名称，或试试拼音。";return;}
                hint="找到 "+values.Length+" 个候选地点，请核对省市后选择。";
                results=PlaceOptions(values);
                results.IsOpen=true;
            }
        }catch(ArgumentException ex){hint=ex.Message;}
         catch{hint="暂时无法查询。请稍后重试，碎碎念仍可正常使用。";}
        finally{
            if(request==sequence){lookup.Dispose();lookup=null;PlaceStatus(hint);}
        }
    }
    void BuildInspiration(){
        var p=pages[4];
        p.Children.Add(TitleOf(Titles[4]));
        var intro=new StackPanel();
        intro.Children.Add(T("让碎碎念更贴近日常",15,Ink,true));
        intro.Children.Add(Explanation("桌宠会结合电脑时间自由发挥，尽量不重复最近说过的话。气泡只显示内容。"));
        var card=new Border{Child=intro,Background=C("#F0F6FF"),CornerRadius=new CornerRadius(12),Padding=M(17,13,17,13),Margin=M(0,8,0,0)};
        p.Children.Add(card);
        var chat=Switch("参考最近的聊天",draft.ChatHints,b=>draft.ChatHints=b);
        p.Children.Add(chat);
        p.Children.Add(Explanation("仅用当前会话近一小时内最多 3 轮的简短片段，发送给当前模型。新建聊天可清空，退出后不保留。"));
        var fishIdeas=new StackPanel();
        fishIdeas.Children.Add(Switch("联想刚刷过的抖音视频",draft.VideoHints,b=>draft.VideoHints=b));
        fishIdeas.Children.Add(Explanation("只参考自动观看时遇到的猫咪、美食等主题。主题在内存中最多保留 15 分钟，可能用于生成气泡。不会附上标题、作者或私信。"));
        fishIdeas.Children.Add(Switch("说话时配合动作",draft.Expressive,b=>draft.Expressive=b));
        fishIdeas.Children.Add(Explanation("说到猫咪会撸猫，说到代码会敲键盘。关闭后使用原来的说话和点击动作。"));
        p.Children.Add(fishIdeas);
        p.Children.Add(Rule());
        cityBox.Text=draft.City;
        cityBox.ToolTip="可输入市、区、县名或拼音。同名地区可加上省市，无需填写详细地址。";
        System.Windows.Automation.AutomationProperties.SetName(cityBox,"城市或地区");
        var weather=Switch("结合当地天气",draft.UseWeather,b=>{
            StopLookup();draft.UseWeather=b;PlaceStatus();
        });
        weather.Margin=M();
        p.Children.Add(Row(T("城市与天气",15,Ink,true),weather,15));
        var clear=Btn("清空");
        clear.Click+=delegate{StopLookup();cityBox.Clear();draft.WeatherPlace=null;PlaceStatus();};
        clear.Margin=M(8,0,0,0);findPlace.Margin=previewSky.Margin=M(8,0,0,0);
        findPlace.Click+=delegate{Lookup(false);};
        previewSky.Click+=delegate{Lookup(true);};
        cityBox.TextChanged+=delegate{StopLookup();draft.WeatherPlace=null;PlaceStatus();};
        cityBox.KeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Enter&&findPlace.IsEnabled){e.Handled=true;Lookup(false);}};
        p.Children.Add(Field("城市、区县或拼音（选填）",Row(cityBox,Bar(clear,findPlace,previewSky))));
        placeNote.Margin=M(0,8,0,4);p.Children.Add(placeNote);PlaceStatus();
        p.Children.Add(Explanation("不自动定位。先查本地市县名录，未命中时才联网查地名。天气按所选地区中心点查询，缓存 30 分钟，可能与街道实况有差异。"));
        p.Children.Add(Explanation("填写的城市和可用天气会随聊天、碎碎念发送给当前模型。“只用本地台词”模式不会自动联网。"));
        var credits=Explanation("");
        credits.Inlines.Add("天气数据  ");
        var link=new Hyperlink(new Run("Open-Meteo")){Foreground=C(Blue)};
        link.Click+=delegate{try{Process.Start(new ProcessStartInfo("https://open-meteo.com/"){UseShellExecute=true});}catch{}};
        credits.Inlines.Add(link);
        credits.Inlines.Add("     地名数据  GeoNames · CC BY 4.0     区县名录  ");
        var indexLink=new Hyperlink(new Run("AreaCity")){Foreground=C(Blue)};
        indexLink.Click+=delegate{try{Process.Start(new ProcessStartInfo("https://github.com/xiangyuecn/AreaCity-JsSpider-StatsGov"){UseShellExecute=true});}catch{}};
        credits.Inlines.Add(indexLink);
        p.Children.Add(credits);
        Closed+=delegate{StopLookup();};
    }
    bool SaveInspiration(){
        string city=cityBox.Text.Trim();
        if(city.Length>0 && !Weather.CityOK(city)){
            Go(4);Tell("请只填写城市名或拼音，不要填写详细地址。",true);return false;
        }
        if(draft.UseWeather&&!SelectedPlace()){
            Go(4);Tell("请先查找并选定城市，或关闭「结合当地天气」。",true);return false;
        }
        draft.City=city;
        if(!draft.UseWeather)draft.WeatherPlace=null;
        return true;
    }
}
}
