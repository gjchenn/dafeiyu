using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
namespace WhaleCompanion {
// This profile has its own encrypted key. No fallback to the chat profile.
internal sealed class DiaryArt {
    internal class Settings {
        public string endpoint="https://api.openai.com/v1",model="gpt-image-2.5-flare",secret="",style="大肥鱼蜡笔手账",size="1024x1024",version="";
        public bool auto=false,wall=true;
    }
    internal class Input {
        public string action="",style="",size="",prompt="",file="",version="";
        public bool auto=false,wall=false;
    }
    class Result {public Picture[] data {get;set;} public object usage {get;set;}}
    class Picture {public string b64_json {get;set;}}
    class ErrorReply {public ErrorCode error {get;set;}}
    class ErrorCode {public string code {get;set;} public string type {get;set;}}
    readonly string root;
    readonly bool local;
    static readonly object gate=new object();
    static readonly HttpClient client=new HttpClient(new HttpClientHandler{
        AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false
    }){Timeout=TimeSpan.FromSeconds(210),MaxResponseContentBufferSize=24*1024*1024};
    internal DiaryArt(string root,bool local){this.root=root;this.local=local;}
    internal static DiaryArt ForDesktop(bool local){
#if USAGE_CHECKS
        return new DiaryArt(Data.Home,local);
#elif STUDIO_TEST
        return new DiaryArt(StudioFiles.TestHome,local);
#else
        return new DiaryArt(StudioFiles.Root,local);
#endif
    }
    string PathConfig{get{return Path.Combine(root,"diary-art.json");}}
    string Wall{get{return Path.Combine(root,"room-art.png");}}
    Settings Read(){
        if(!File.Exists(PathConfig))return new Settings();
        try{return StudioWorker.Json().Deserialize<Settings>(File.ReadAllText(PathConfig))??new Settings();}
        catch{throw new Failure("无法读取绘画设置，请检查本机配置文件。");}
    }
    static string Endpoint(string raw){
        string url=(raw??"").Trim().TrimEnd('/');
        const string tail="/images/generations";
        if(url.EndsWith(tail,StringComparison.OrdinalIgnoreCase))url=url.Substring(0,url.Length-tail.Length);
        if(url.Length>500||Regex.IsMatch(url,@"(/chat/completions|/responses|/models|/images|/messages)$|sk-[a-z0-9_-]{12,}",RegexOptions.IgnoreCase))
            throw new Failure("请填绘画服务的 Base URL 或完整的 /images/generations 地址。");
        try{url=Profile.Endpoint(url);}catch{throw new Failure("请填 HTTPS 地址，不含账号、参数或密钥。本机服务可用 HTTP。");}
        return url=="https://api.openai.com"?url+"/v1":url;
    }
    static void Store(string path,byte[] bytes){
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllBytes(temp,bytes);
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    string Describe(Settings s){
        return StudioWorker.Json().Serialize(new{s.model,s.style,s.size,s.auto,s.wall,s.version,
            configured=!String.IsNullOrEmpty(s.secret),local=local});
    }
    void Persist(Settings s){
        s.version=Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(root);
        Store(PathConfig,Encoding.UTF8.GetBytes(StudioWorker.Json().Serialize(s)));
    }
    internal Settings Connection(){lock(gate)return Read();}
    internal Settings SaveConnection(Settings original,string address,string model,string key,bool clear){
        lock(gate){
            // Merge with current preferences, which can change in the independent diary window.
            var s=Read();
            if(original==null||s.endpoint!=original.endpoint||s.model!=original.model||s.secret!=original.secret)
                throw new Failure("绘画接口已在其他窗口修改，请重新打开控制台。");
            if(clear){
                s.secret="";s.auto=false;
            }else{
                string url=Endpoint(address);
                model=(model??"").Trim();
                if(!Regex.IsMatch(model,@"^[a-zA-Z0-9_.:/-]{1,110}$")||model.StartsWith("sk-"))throw new Failure("请填写生图模型名称。");
                var p=new Profile{Base=url,Secret=s.secret};
                if(!String.IsNullOrEmpty(key)){
                    try{p.SetSecret(key);}catch{throw new Failure("请检查绘画密钥是否含空格或特殊字符。");}
                }else if(url!=s.endpoint&&!String.IsNullOrEmpty(s.secret))throw new Failure("更换地址需重新填写对应的绘画密钥。");
                if(String.IsNullOrEmpty(p.Secret))throw new Failure("请填写该地址专用的绘画密钥。");
                s.endpoint=url;s.model=model;s.secret=p.Secret;
            }
            Persist(s);return s;
        }
    }
    string Configure(Input input,Settings s){
        if(input.action=="status")return Describe(s);
        if(input.action!="preferences")throw new Failure("请到控制台的「API 连接」管理绘画接口。");
        if(input.version!=s.version)throw new Failure("绘画设置已变更，请重新打开绘画设置。");
        if(!new[]{"1024x1024","1536x1024","1024x1536",""}.Contains(input.size)||
           !new[]{"大肥鱼蜡笔手账","小鳍涂鸦","小屋单格","蓝鲸贴纸","透明水彩","彩铅手绘","像素画","电影光影","自由发挥"}.Contains(input.style))throw new Failure("请选择画幅和画风。");
        if(input.auto&&String.IsNullOrEmpty(s.secret))throw new Failure("请先到「API 连接」保存绘画密钥。");
        s.style=input.style;s.size=input.size;s.auto=input.auto;s.wall=input.wall;
        Persist(s);
        if(!s.wall&&File.Exists(Wall)){File.Delete(Wall);RefreshWall();}
        return Describe(s);
    }
    static void RefreshWall(){
#if !STUDIO_TEST
        RoomBus.Send("artwork");
#endif
    }
    static string Problem(int status,string body){
        // Only use recognized error codes. Provider messages may echo request data.
        try{
            var error=StudioWorker.Json().Deserialize<ErrorReply>(body).error;
            if(error!=null)switch(error.code??error.type){
                case "invalid_api_key":return "绘画密钥未通过认证，请重新填写绘画 API Key。";
                case "billing_hard_limit_reached":case "insufficient_quota":case "billing_not_active":
                    return "绘画服务的 API 额度不足或尚未开启计费，请检查项目余额和用量限制。";
                case "model_not_found":return "未找到该生图模型，或此项目尚无模型访问权限。请在绘画接口中核对模型名称。";
                case "content_policy_violation":case "moderation_blocked":return "绘画服务未接受这段画面描述，请修改后再画。";
                case "unsupported_country_region_territory":return "绘画服务目前不支持所在地区。";
            }
        }catch{}
        switch(status){
        case 401:return "绘画密钥未通过认证，请核对密钥和接口地址。";
        case 403:return "此账号无权使用该生图模型，请检查项目权限。";
        case 404:return "未找到绘画接口或模型，请检查地址与模型名称。";
        case 429:return "绘画服务限流或额度不足，请检查用量。";
        case 400:case 422:return "绘画请求未被接受，请核对模型、画幅与画面描述。";
        default:return "绘画服务返回 HTTP "+status+"，请稍后再试。";
        }
    }
    static int Dimension(byte[] b,int i){
        return (b[i]<<24)|(b[i+1]<<16)|(b[i+2]<<8)|b[i+3];
    }
    string SavePng(string memory,string file,string b64){
        if(String.IsNullOrWhiteSpace(b64))throw new Failure("接口未返回图片。请使用返回 data[0].b64_json 的 PNG 生图接口。");
        byte[] png;
        try{png=Convert.FromBase64String(b64);}catch{throw new Failure("图片编码无效。");}
        if(png.Length<45||png.Length>16*1024*1024||!png.Take(8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})||
            Dimension(png,16)<1||Dimension(png,20)<1||Dimension(png,16)>4096||Dimension(png,20)>4096)
            throw new Failure("请使用 PNG 格式，图片最大为 4096 × 4096、16 MB。");
        string folder=Path.Combine(memory,"diary"),dir=Path.Combine(folder,"插画");
        if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new Failure("日记目录不可用。");
        Directory.CreateDirectory(dir);
        if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new Failure("插画目录不可用。");
        string dest=Path.Combine(dir,file),temp=dest+".tmp";
        bool hung=false;
        using(var stream=new MemoryStream(png))
        using(var img=Image.FromStream(stream,false,true)){
            try{
                using(var outFile=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))outFile.Write(png,0,png.Length);
                File.Move(temp,dest);
            }finally{if(File.Exists(temp))File.Delete(temp);}
            try{
                lock(gate){
                    if(Read().wall){
                        double ratio=Math.Min(1.0,768.0/Math.Max(img.Width,img.Height));
                        using(var mini=new Bitmap(img,Math.Max(1,(int)(img.Width*ratio)),Math.Max(1,(int)(img.Height*ratio))))
                        using(var buf=new MemoryStream()){
                            mini.Save(buf,ImageFormat.Png);
                            Store(Wall,buf.ToArray());hung=true;RefreshWall();
                        }
                    }
                }
            }catch{ return "{\"warning\":\"画已保存，小屋挂画未能更新。\"}"; }
        }
        return StudioWorker.Json().Serialize(new{hung});
    }
    internal async Task<string> Handle(string raw,string memory,CancellationToken token){
        var json=StudioWorker.Json();
        var input=json.Deserialize<Input>(raw);
        Settings s;
        lock(gate){
            s=Read();
            if(input.action!="paint")return Configure(input,s);
        }
        if(local)throw new Failure("当前为仅本地模式，未调用绘画服务。");
        if(s.version!=input.version||String.IsNullOrEmpty(s.secret))throw new Failure("请确认绘画设置和密钥后再作画。");
        if(String.IsNullOrWhiteSpace(input.prompt)||input.prompt.Length>2000||String.IsNullOrEmpty(memory)||
           !Regex.IsMatch(input.file??"",@"^\d{4}-\d\d-\d\d-[0-9a-f]{16}-\d{13}-[a-f0-9]{12}\.png\z"))
            throw new Failure("画稿未就绪，请重新打开日记。");
        string key;
        try{key=new Profile{Base=Endpoint(s.endpoint),Secret=s.secret}.GetSecret();}
        catch{throw new Failure("请重新保存此地址的绘画密钥。");}
        var body=new System.Collections.Generic.Dictionary<string,object>{{"model",s.model},{"prompt",input.prompt},{"n",1}};
        if(!String.IsNullOrEmpty(s.size))body["size"]=s.size;
        try{
            using(var request=new HttpRequestMessage(HttpMethod.Post,Endpoint(s.endpoint)+"/images/generations")){
                request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
                request.Content=new StringContent(json.Serialize(body),Encoding.UTF8,"application/json");
                using(var response=await client.SendAsync(request,token).ConfigureAwait(false)){
                    if(!response.IsSuccessStatusCode)throw new Failure(Problem((int)response.StatusCode,await response.Content.ReadAsStringAsync().ConfigureAwait(false)));
                    Result result;
                    try{result=json.Deserialize<Result>(await response.Content.ReadAsStringAsync().ConfigureAwait(false));}
                    catch{TokenUsage.Record(true,null);throw new Failure("绘画服务未返回有效的图片 JSON。");}
                    TokenUsage.Record(true,result==null?null:result.usage);
                    token.ThrowIfCancellationRequested();
                    var pic=result!=null&&result.data!=null?result.data.FirstOrDefault():null;
                    return SavePng(memory,input.file,pic==null?null:pic.b64_json);
                }
            }
        }catch(OperationCanceledException){throw new Failure("绘画请求超时或被中断，未自动重试。请先核对服务用量。");}
        catch(HttpRequestException){throw new Failure("未能接收绘画结果，请检查网络、接口地址和图片大小。");}
    }
}
}
