using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace WhaleCompanion {
internal sealed class Place {
    public string name{get;set;}
    public string admin1{get;set;}
    public string admin2{get;set;}
    public string admin3{get;set;}
    public string country{get;set;}
    public string country_code{get;set;}
    public string feature_code{get;set;}
    public long? population{get;set;}
    public double? latitude{get;set;}
    public double? longitude{get;set;}
    [ScriptIgnore] public bool Valid {
        get{return Weather.CityOK(name) && latitude>=-90 && latitude<=90 && longitude>=-180 && longitude<=180;}
    }
    [ScriptIgnore] public string Label {
        get{
            if(country_code=="CN" || country=="中国"){
                var region=Weather.Province(admin1);
                var parts=new[]{region,admin2,admin3,name}.Where(Weather.CityOK);
                return String.Join(" · ",parts.GroupBy(Weather.CityStem).Select(g=>g.First()));
            }
            return String.Join(" · ",new[]{name,admin2,admin1,country}.Where(Weather.CityOK).Distinct());
        }
    }
    [ScriptIgnore] public string Coordinates {
        get{return latitude.Value.ToString("0.####",CultureInfo.InvariantCulture)+"&longitude="+longitude.Value.ToString("0.####",CultureInfo.InvariantCulture);}
    }
}

// The index is loaded only when the user explicitly looks up a place. The
// build step converts city and county centres to WGS84 and removes polygons.
internal sealed class DomesticPlace {
    readonly string[] parts,names,parents;
    static readonly Lazy<DomesticPlace[]> index=new Lazy<DomesticPlace[]>(Load);
    DomesticPlace(string line){
        parts=line.Split('\t');names=parts[6].Split(',');parents=parts[7].Split(',');
    }
    static DomesticPlace[] Load(){
        var entries=new List<DomesticPlace>();
        using(var stream=typeof(DomesticPlace).Assembly.GetManifestResourceStream("places.tsv.gz"))
        using(var zip=new GZipStream(stream,CompressionMode.Decompress))
        using(var reader=new StreamReader(zip)){
            string line;
            while((line=reader.ReadLine())!=null)entries.Add(new DomesticPlace(line));
        }
        return entries.ToArray();
    }
    bool Matches(string key){
        foreach(string name in names){
            if(key==name)return true;
            if(key.Length>name.Length && key.EndsWith(name,StringComparison.Ordinal) &&
                Array.IndexOf(parents,key.Substring(0,key.Length-name.Length))>=0)return true;
        }
        return false;
    }
    Place ToPlace(){
        return new Place{admin1=parts[0],admin2=parts[1],name=parts[2],country_code="CN",country="中国",
            latitude=double.Parse(parts[3],CultureInfo.InvariantCulture),
            longitude=double.Parse(parts[4],CultureInfo.InvariantCulture)};
    }
    internal static Place[] Find(string city){
        var key=Regex.Replace(city,@"[ ·.'’\-]","").ToLowerInvariant();
        return index.Value.Where(p=>p.Matches(key))
            .OrderByDescending(p=>key.EndsWith(p.parts[2],StringComparison.Ordinal))
            .ThenBy(p=>p.parts[5],StringComparer.Ordinal)
            .Select(p=>p.ToPlace()).GroupBy(p=>p.Label).Select(g=>g.First()).ToArray();
    }
}

internal static class Weather {
    public sealed class Places {public Place[] results{get;set;}}
    public sealed class Forecast {public Conditions current{get;set;} public int utc_offset_seconds{get;set;}}
    public sealed class Conditions {
        public double? temperature_2m{get;set;}
        public int? weather_code{get;set;}
        public long? time{get;set;}
    }
    // Separate client. Never use the model's endpoint, cookies or authentication headers.
    static readonly HttpClient http=new HttpClient(new HttpClientHandler {
        UseDefaultCredentials=false,UseCookies=false,AllowAutoRedirect=false
    }) {Timeout=TimeSpan.FromSeconds(6),MaxResponseContentBufferSize=256*1024};
    static async Task<string> Read(string url,CancellationToken token){
        using(var res=await http.GetAsync(url,token).ConfigureAwait(false)){
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadAsStringAsync().ConfigureAwait(false);
        }
    }
#if CHECKS
    internal static Func<string,CancellationToken,Task<string>> Fetch=Read;
#else
    static readonly Func<string,CancellationToken,Task<string>> Fetch=Read;
#endif
    internal static bool CityOK(string text){
        return !String.IsNullOrWhiteSpace(text)&&text.Length<=48&&
            Regex.IsMatch(text,@"^[\p{L}\p{M} .'’·\-]+$")&&!Regex.IsMatch(text,@"(?i)^sk-");
    }
    static readonly string[] provinces=("河北 山西 辽宁 吉林 黑龙江 江苏 浙江 安徽 福建 江西 山东 河南 湖北 湖南 广东 海南 四川 贵州 云南 陕西 甘肃 青海").Split(' ');
    internal static string Province(string region){
        return provinces.Contains(region)?region+"省":region;
    }
    internal static string CityStem(string name){
        return name.Length>=3 && name.EndsWith("市",StringComparison.Ordinal)?name.Substring(0,name.Length-1):name;
    }
    static int Seat(Place place){
        switch(place.feature_code){
        case "PPLC":case "PPLA":return 4;
        case "PPLA2":return 3;
        case "PPLA3":return 2;
        case "PPLA4":return 1;
        default:return 0;
        }
    }
    static async Task<Place[]> LookupName(string name,CancellationToken token){
        string url="https://geocoding-api.open-meteo.com/v1/search?count=24&language=zh&format=json&name="+Uri.EscapeDataString(name);
        try{
            var r=new JavaScriptSerializer().Deserialize<Places>(await Fetch(url,token).ConfigureAwait(false));
            return r==null||r.results==null?new Place[0]:r.results;
        }catch(HttpRequestException){return null;}
         catch(OperationCanceledException){token.ThrowIfCancellationRequested();return null;}
    }
    internal static async Task<Place[]> Search(string city,CancellationToken token){
        city=(city??"").Trim();
        if(!CityOK(city)||city.Length<2)throw new ArgumentException("请填城市名或拼音，至少两个字。");
        token.ThrowIfCancellationRequested();
        var local=DomesticPlace.Find(city);
        if(local.Length>0)return local;
        string province=null;
        foreach(var prefix in provinces){
            if(!city.StartsWith(prefix,StringComparison.Ordinal))continue;
            string rest=city.Substring(prefix.Length).TrimStart();
            if(rest.StartsWith("省",StringComparison.Ordinal))rest=rest.Substring(1).TrimStart();
            if(rest.Length>=2){province=Province(prefix);city=rest;}
            break;
        }
        // Two-character queries match exact names only. Different cities are
        // indexed with or without 市, so neither spelling can replace the other.
        string stem=CityStem(city);
        bool chinese=Regex.IsMatch(stem,@"^[\u3400-\u9fff]{2,}$");
        bool both=chinese && !Regex.IsMatch(stem,"[省县区乡镇村]$");
        var variants=both?new[]{stem,stem+"市"}:new[]{city};
        var batches=await Task.WhenAll(variants.Select(q=>LookupName(q,token))).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if(batches.All(b=>b==null))throw new HttpRequestException();
        var matches=batches.Where(b=>b!=null).SelectMany(b=>b).Where(v=>v!=null&&v.Valid);
        if(province!=null)matches=matches.Where(v=>Province(v.admin1)==province);
        if(chinese){
            matches=matches.OrderByDescending(v=>CityStem(v.name)==stem)
                .ThenByDescending(Seat).ThenByDescending(v=>v.population??0);
        }
        var results=matches.GroupBy(v=>v.Label).Select(g=>g.First()).Take(10).ToArray();
        if(batches.Any(b=>b==null) && !results.Any(v=>Seat(v)>=3))throw new HttpRequestException();
        return results;
    }
    static string Sky(int code){
        switch(code){
        case 0:return "晴";case 1:return "大致晴朗";case 2:return "多云";case 3:return "阴天";
        case 45:case 48:return "有雾";
        case 51:case 53:case 55:return "毛毛雨";
        case 56:case 57:case 66:case 67:return "冻雨";
        case 61:return "小雨";case 63:return "中雨";case 65:return "大雨";
        case 71:case 73:case 75:case 77:return "下雪";
        case 80:case 81:case 82:return "阵雨";case 85:case 86:return "阵雪";
        case 95:case 96:case 97:case 99:return "雷雨";
        default:return "";
        }
    }
    static readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
    static string key="",cached="";
    static DateTime expires=DateTime.MinValue;
    internal static async Task<string> Current(Place location,CancellationToken token){
        if(location==null||!location.Valid)return "";
        await gate.WaitAsync(token).ConfigureAwait(false);
        try{
            string coords=location.Coordinates;
            if(coords==key&&DateTime.UtcNow<expires)return cached;
            string url="https://api.open-meteo.com/v1/forecast?latitude="+coords+
                "&current=temperature_2m,weather_code&timezone=auto&timeformat=unixtime&forecast_days=1";
            var forecast=new JavaScriptSerializer().Deserialize<Forecast>(await Fetch(url,token).ConfigureAwait(false));
            token.ThrowIfCancellationRequested();
            var v=forecast.current;
            if(v==null||!v.time.HasValue||!v.weather_code.HasValue||!(v.temperature_2m>=-95&&v.temperature_2m<=65))
                throw new FormatException();
            var utc=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(v.time.Value);
            if(Math.Abs((DateTime.UtcNow-utc).TotalMinutes)>90 || Math.Abs((double)forecast.utc_offset_seconds)>50400)throw new FormatException();
            string condition=Sky(v.weather_code.Value);
            string summary=utc.AddSeconds(forecast.utc_offset_seconds).ToString("HH:mm",CultureInfo.InvariantCulture)+
                " 当地天气  "+condition+" "+v.temperature_2m.Value.ToString("0.#",CultureInfo.InvariantCulture)+" °C";
            key=coords;cached=summary;expires=DateTime.UtcNow.AddMinutes(30);
            return cached;
        }finally{gate.Release();}
    }
    public static async Task<string> ForPrompt(Options options,CancellationToken token){
        string info="电脑当地时间 "+DateTime.Now.ToString("yyyy年M月d日 dddd HH:mm",CultureInfo.GetCultureInfo("zh-CN"));
        if(!CityOK(options.City))return info;
        info+="。用户选择的城市 "+options.City;
        if(options.UseWeather && options.WeatherPlace!=null && options.WeatherPlace.Valid && options.WeatherPlace.name==options.City){
            using(var limit=CancellationTokenSource.CreateLinkedTokenSource(token)){
                limit.CancelAfter(3300);
                try{
                    var reading=await Current(options.WeatherPlace,limit.Token).ConfigureAwait(false);
                    if(reading.Length>0)info+="（"+options.WeatherPlace.Label+"） "+reading;
                }catch{token.ThrowIfCancellationRequested();}
            }
        }
        return info;
    }
}
}
