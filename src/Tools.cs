using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.IO.Compression;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace LiteDroid {
public static class Tools {
    public static string Quote(string s) {
        if(s.Contains("\"") || s.Contains("\r") || s.Contains("\n")) throw new ArgumentException("Invalid file name");
        return "\""+s+"\"";
    }
    public static ProcessStartInfo Info(string path, string args) {
        return new ProcessStartInfo(path,args) {
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8, StandardErrorEncoding=Encoding.UTF8
        };
    }
    public static string Run(string path,string args,int timeout=12000,bool check=true) {
        using(var p=Process.Start(Info(path,args))) {
            var stdout=p.StandardOutput.ReadToEndAsync();
            var stderr=p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(timeout)) {
                try {p.Kill();} catch(InvalidOperationException){}
                throw new TimeoutException(Path.GetFileName(path)+" exceeded "+timeout/1000+" s");
            }
            if(!Task.WaitAll(new Task[]{stdout,stderr},3000)) throw new IOException("Process output timed out");
            string result=(stdout.Result+"\n"+stderr.Result).Trim();
            if(check && p.ExitCode!=0) throw new IOException(Path.GetFileName(path)+" exit "+p.ExitCode+" ("+args+"): "+result);
            return result;
        }
    }
}
public sealed class Apk {
    public string Name, Label, Version, Path, Report;
    public int Min;
    public string[] Abis;
    static string Read(string s,string regex,string fallback) {
        var m=Regex.Match(s,regex,RegexOptions.Multiline);
        return m.Success ? m.Groups[1].Value : fallback;
    }
    public static Apk Inspect(string file) {
        if(!File.Exists(file)||!file.EndsWith(".apk",StringComparison.OrdinalIgnoreCase)) throw new IOException("Select a standalone .apk file.");
        if(!File.Exists(Profile.Aapt)) throw new FileNotFoundException("Install Android SDK build-tools first.");
        var info=Tools.Run(Profile.Aapt,"dump badging "+Tools.Quote(file),30000);
        var a=new Apk{Path=file,Name=Read(info,@"^package: name='([^']+)'",""),Version=Read(info,@"versionName='([^']*)'","unknown")};
        if(!Profile.ValidPackage(a.Name)) throw new InvalidDataException("Missing or invalid Android package name.");
        a.Label=Read(info,@"^application-label:'(.+)'",a.Name);
        a.Min=int.Parse(Read(info,@"^sdkVersion:'(\d+)'","1"));
        var libs=new List<string>();
        using(var zip=ZipFile.OpenRead(file)) {
            foreach(var entry in zip.Entries) if(Regex.IsMatch(entry.FullName,@"^lib/[\w-]+/[^/]+\.so$"))libs.Add(entry.FullName.Substring(4));
        }
        a.Abis=libs.Select(s=>s.Split('/')[0]).Distinct().ToArray();
        var details=info.Split('\n').Where(l=>Regex.IsMatch(l,@"^(uses-permission|uses-feature|uses-gl-es|uses-library|launchable-activity|targetSdkVersion|uses-native-library)"));
        a.Report=a.Label+"  "+a.Version+"\r\n"+a.Name+"\r\nMinimum API "+a.Min+
            "\r\nNative ABIs: "+(a.Abis.Length==0?"No standard lib/ entries":string.Join(", ",a.Abis))+
            "\r\n\r\n"+string.Join("\n",details)+"\r\n\r\nPackaged native libraries\r\n"+string.Join("\r\n",libs);
        return a;
    }
    public void Check(int api,string abis) {
        if(Min>api)throw new InvalidOperationException("This app requires API "+Min+". LiteDroid is running API "+api+".");
        if(Abis.Length!=0 && !Abis.Intersect(abis.Split(',')).Any())
            throw new InvalidOperationException("APK: "+string.Join(", ",Abis)+". Android supports "+abis+". Obtain a matching or universal build from the publisher, or use an ARM device.");
    }
}
}
