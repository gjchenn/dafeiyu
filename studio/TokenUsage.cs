using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace WhaleCompanion {
// Record only aggregate counters. No prompts, provider URLs, model names or keys.
internal static class TokenUsage {
    internal const string FileName="token-usage.json";
    static readonly object gate=new object();
    static Ledger ledger;
    static bool saveFailed;
    internal sealed class Totals {
        public long Calls,Input,Output,Total,InputReports,OutputReports,TotalReports;
        internal Totals Copy(){return (Totals)MemberwiseClone();}
        internal void Add(long? input,long? output,long? total){
            Calls++;
            if(input.HasValue){Input+=input.Value;InputReports++;}
            if(output.HasValue){Output+=output.Value;OutputReports++;}
            if(total.HasValue){Total+=total.Value;TotalReports++;}
        }
    }
    internal sealed class Bucket {
        public Totals Chat=new Totals(),Art=new Totals();
        internal Totals For(bool art){return art?Art:Chat;}
    }
    internal sealed class Ledger {
        public string Date="";
        public Bucket Today=new Bucket(),All=new Bucket();
    }
    internal sealed class Snapshot {
        public Totals Today,All;
        public string Warning;
    }
    static string Day(DateTime now){return now.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
    static Ledger Load(){
        if(ledger!=null)return ledger;
#if (!STUDIO_TEST && !CHECKS) || USAGE_CHECKS
        var path=Data.PathFor(FileName);
        if(File.Exists(path)){
            var saved=new JavaScriptSerializer().Deserialize<Ledger>(File.ReadAllText(path));
            if(saved==null || saved.Today==null || saved.All==null ||
               saved.Today.Chat==null || saved.Today.Art==null || saved.All.Chat==null || saved.All.Art==null)
                throw new InvalidDataException();
            return ledger=saved;
        }
#endif
        return ledger=new Ledger();
    }
    // OpenAI-compatible services use either pair of names. Cached/reasoning
    // token details are subsets and must not be added to the parent totals.
    static long? Number(IDictionary<string,object> source,string key){
        object value;
        if(source==null||!source.TryGetValue(key,out value)||value==null)return null;
        long count;
        if(!long.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),NumberStyles.None,
                          CultureInfo.InvariantCulture,out count)||count>1000000000000L)return null;
        return count;
    }
    internal static void ChatResponse(string json){
        object usage=null;
        try{
            var reply=new JavaScriptSerializer{MaxJsonLength=4*1024*1024}.DeserializeObject(json) as IDictionary<string,object>;
            if(reply!=null)reply.TryGetValue("usage",out usage);
        }catch{ /* Preserve the original reply for the caller. */ }
        Record(false,usage);
    }
    internal static void Record(bool art,object usage){
        lock(gate){
            try{
                var values=usage as IDictionary<string,object>;
                var input=Number(values,"input_tokens")??Number(values,"prompt_tokens");
                var output=Number(values,"output_tokens")??Number(values,"completion_tokens");
                var total=Number(values,"total_tokens")??(input+output);
                var info=Load();
                string date=Day(DateTime.Now);
                if(info.Date!=date){info.Date=date;info.Today=new Bucket();}
                info.Today.For(art).Add(input,output,total);
                info.All.For(art).Add(input,output,total);
#if (!STUDIO_TEST && !CHECKS) || USAGE_CHECKS
                Data.Atomic(FileName,Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(info)));
#endif
                saveFailed=false;
            }catch{saveFailed=true;} // Accounting must never cause a billable retry.
        }
    }
    internal static Snapshot Read(bool art){
        lock(gate){
            try{
                var info=Load();
                return new Snapshot{
                    Today=info.Date==Day(DateTime.Now)?info.Today.For(art).Copy():new Totals(),
                    All=info.All.For(art).Copy(),
                    Warning=saveFailed?"用量未能保存，请检查本机存储空间和写入权限。":""
                };
            }catch{
                return new Snapshot{Today=new Totals(),All=new Totals(),Warning="暂时无法读取用量记录，原文件已保留。"};
            }
        }
    }
}
}
