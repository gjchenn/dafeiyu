using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Reflection;

[assembly: AssemblyVersion("1.8.2.12")]
[assembly: AssemblyFileVersion("1.8.2.12")]
[assembly: AssemblyDescription("大肥鱼 · 单角色独立版")]
namespace WhaleCompanion {
// Only resources listed in the embedded manifest belong to this cache.
// User preferences and imported files live outside it and are never replaced.
internal static class Portable {
    static readonly Lazy<string> cache=new Lazy<string>(Extract);
    public static string Root { get { return cache.Value; } }
    static Stream Embedded(string key){
        var src=typeof(Portable).Assembly.GetManifestResourceStream(key);
        if(src==null)throw new InvalidDataException("缺少内置文件。");
        return src;
    }
    static string Digest(Stream stream){
        using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
    }
    static bool Matches(string path,long length,string hash){
        if(!File.Exists(path))return false;
        using(var input=File.OpenRead(path))return input.Length==length && Digest(input)==hash;
    }
    static void Restore(string root,string[] entry){
        if(entry.Length!=4 || Path.GetFileName(entry[1])!=entry[1] || entry[1].IndexOfAny(Path.GetInvalidFileNameChars())!=-1)
            throw new InvalidDataException();
        string path=Path.Combine(root,entry[1]);
        long length=Int64.Parse(entry[2],System.Globalization.CultureInfo.InvariantCulture);
        if(Matches(path,length,entry[3]))return;
        string temp=Path.Combine(root,Guid.NewGuid().ToString("N")+".tmp");
        try{
            using(var input=Embedded(entry[0]))
            using(var target=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                if(entry[1]=="ffmpeg.exe"){
                    using(var decoder=new DeflateStream(input,CompressionMode.Decompress))decoder.CopyTo(target);
                }else input.CopyTo(target);
            }
            if(!Matches(temp,length,entry[3]))throw new InvalidDataException("内置文件校验失败。");
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static string Extract(){
        string root;
        using(var index=Embedded("bundle.index"))
            root=Data.PathFor("media-"+Digest(index).Substring(0,16));
        Directory.CreateDirectory(root);
        using(var file=Embedded("bundle.index"))
        using(var reader=new StreamReader(file,Encoding.UTF8)){
            string line;
            while((line=reader.ReadLine())!=null)Restore(root,line.Split('\t'));
        }
        return root;
    }
    public static void Ensure(){if(cache.IsValueCreated)Extract();else{var path=Root;}}
}
}
