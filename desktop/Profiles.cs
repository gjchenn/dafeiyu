using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Threading;
namespace WhaleCompanion {
internal sealed class Profile {
    public string Name="", Base="", Model="", Secret="";
    public bool Anonymous=false;
    public static string Endpoint(string raw) {
        string url=(raw??"").Trim().TrimEnd('/');
        Uri u;
        if(!Uri.TryCreate(url,UriKind.Absolute,out u) || string.IsNullOrWhiteSpace(u.Host)
           || !(u.Scheme=="https" || (u.Scheme=="http" && u.IsLoopback))
           || url.Contains("\\") || url.Contains("?") || url.Contains("#") || u.UserInfo!="" || url.Any(Char.IsWhiteSpace))
           throw new ArgumentException("请填写 HTTPS 地址。本机可用 HTTP，不含账号、参数或密钥。");
        string path=u.AbsolutePath.TrimEnd('/');
        const string route="/chat/completions";
        if(path.EndsWith(route,StringComparison.OrdinalIgnoreCase))path=path.Substring(0,path.Length-route.Length);

        else if(path.EndsWith("/models")||path.EndsWith("/responses")||path.EndsWith("/messages"))throw new ArgumentException("请填兼容 Chat Completions 的 Base URL。");
        return u.GetLeftPart(UriPartial.Authority)+path;
    }
    byte[] Binding(){return Encoding.UTF8.GetBytes("WhaleCompanion.Api.1:"+Endpoint(Base));}
    public void SetSecret(string value){
        value=value.Trim(' ','\n','\r','\t','\u200b','\ufeff');
        if(value.Length<1||value.Length>2048||value.Any(ch=>ch<'!'||ch>'~'))throw new ArgumentException("密钥包含空格或特殊字符，请检查。");
        byte[] bytes=Encoding.UTF8.GetBytes(value);
        try{Secret=Convert.ToBase64String(ProtectedData.Protect(bytes,Binding(),DataProtectionScope.CurrentUser));Anonymous=false;}
        finally{Array.Clear(bytes,0,bytes.Length);}
    }
    public string GetSecret(){
        if(Anonymous)return null;
        if(String.IsNullOrEmpty(Secret))throw new ArgumentException("请填写这个地址专用的密钥，或勾选无需密钥。");
        byte[] raw=ProtectedData.Unprotect(Convert.FromBase64String(Secret),Binding(),DataProtectionScope.CurrentUser);
        try{return Encoding.UTF8.GetString(raw);}finally{Array.Clear(raw,0,raw.Length);}
    }
    public Profile Clone(){return (Profile)MemberwiseClone();}
    public bool Ready{get{return (Anonymous||!String.IsNullOrEmpty(Secret))&&!String.IsNullOrWhiteSpace(Model)&&!String.IsNullOrWhiteSpace(Base);}}
}
internal class Failure:Exception {
    public bool Auth;
    public Failure(string text,bool auth=false):base(text){Auth=auth;}
}
internal static class Gateway {
    static HttpClient Client(int seconds){
        return new HttpClient(new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false,UseDefaultCredentials=false }){
            Timeout=TimeSpan.FromSeconds(seconds),MaxResponseContentBufferSize=2*1024*1024};
    }
    static readonly HttpClient client=Client(30),journalClient=Client(85);
    internal static async Task<string> Request(Profile p,object body,CancellationToken token=default(CancellationToken),bool journal=false) {
        token.ThrowIfCancellationRequested();
        string url=Profile.Endpoint(p.Base)+(body==null?"/models":"/chat/completions");
        string key;
        try{key=p.GetSecret();}catch{throw new Failure("请为该地址重新输入密钥。",true);}
        try{
            using(var m=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,url)){
                if(key!=null)m.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
                if(body!=null)m.Content=new StringContent(new JavaScriptSerializer{MaxJsonLength=48*1024*1024}.Serialize(body),Encoding.UTF8,"application/json");
                using(var res=await (journal?journalClient:client).SendAsync(m,token).ConfigureAwait(false)){
                    int code=(int)res.StatusCode;
                    if(code==401||code==403)throw new Failure("密钥无效或权限不足 ("+code+")",true);
                    if(code>=300&&code<400)throw new Failure("接口返回重定向，请填最终地址。");
                    if(code==429)throw new Failure("请求过于频繁或额度不足 (429)");
                    if(!res.IsSuccessStatusCode)throw new Failure("请求失败 ("+code+")，请核对地址和模型。");
                    string result=await res.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if(body!=null)TokenUsage.ChatResponse(result);
                    return result;
                }
            }
        }catch(Failure){throw;}catch(OperationCanceledException){token.ThrowIfCancellationRequested();throw new Failure("连接超时，请稍后重试。");}
         catch{throw new Failure("连接失败，请检查网络、地址和证书。");}
    }
    public static async Task<string[]> Models(Profile profile){
        string json=await Request(profile,null).ConfigureAwait(false);
        try{
            string[] names=new JavaScriptSerializer().Deserialize<Catalog>(json).data
                .Where(r=>r!=null && !String.IsNullOrWhiteSpace(r.id) && r.id.Length<200 && !r.id.Any(Char.IsControl)&&!r.id.StartsWith("sk-"))
                .Select(r=>r.id).Distinct().OrderBy(id=>id).Take(600).ToArray();
            if(names.Length>0)return names;
        }catch{}
        throw new Failure("未收到模型清单，可直接输入模型 ID。");
    }
    public static Task<string> Ask(Profile profile,string system,string user) {
        return Complete(profile,new[]{new ChatEntry("system",system),new ChatEntry("user",user)},CancellationToken.None);
    }
    public static async Task<string> Complete(Profile profile,ChatEntry[] messages,CancellationToken token) {
        var body=new Dictionary<string,object> {
            {"model",profile.Model},{"stream",false},
            {"messages",messages}
        };
        if(String.Equals(profile.Model,"DeepSeek",StringComparison.OrdinalIgnoreCase)){
            body["thinking"]=new{type="disabled"};body["max_tokens"]=640;
        } else if(Regex.IsMatch(profile.Model,@"^(o[134]|gpt-5|gpt-6)",RegexOptions.IgnoreCase))body["max_completion_tokens"]=900;
        else body["max_tokens"]=640;
        string json=await Request(profile,body,token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        try{
            var c=new JavaScriptSerializer().Deserialize<Reply>(json).choices[0];
            if(c.finish_reason=="length")throw new Failure("模型未返回完整文字，请换用非推理模型。");
            if(!String.IsNullOrWhiteSpace(c.message.content))return c.message.content.Trim();
        }catch(Failure){throw;}catch{}
        throw new Failure("未识别回复，请确认接口兼容 Chat Completions。");
    }
    public class Catalog{public Entry[] data{get;set;}}
    public class Entry{public string id{get;set;}}
    public class Reply{public Choice[] choices{get;set;}}
    public class Choice{public string finish_reason{get;set;}public Content message{get;set;}}
    public class Content{public string content{get;set;}}
}
internal sealed class ChatEntry {
    public readonly string role,content;
    public ChatEntry(string role,string content){this.role=role;this.content=content;}
}
}
