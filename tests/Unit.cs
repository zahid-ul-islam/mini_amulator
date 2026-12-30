using System;
using System.IO;
using System.Linq;
using LiteDroid;
class Unit {
    static int passed=0;
    static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        Console.WriteLine("PASS "+name);passed++;
    }
    static bool Refused(Action f){
        try {f();return false;}catch(InvalidDataException){return true;}catch(InvalidOperationException){return true;}
    }
    static void Main(){
        Profile.Root=Path.Combine(Profile.Bin,"unit-"+Guid.NewGuid().ToString());
        var profile=new Profile();
        Check(profile.Ram==1024 && profile.Cores==2 && profile.Height==720 && profile.Fps==30,"defaults");
        Check(!Profile.ValidPackage("evil; id") && !Profile.ValidPackage("a.b\n") && Profile.ValidPackage("app.litedroid.home"),"package validation");
        Check(Refused(()=>new Profile{Cores=0}.Validate()) && Refused(()=>new Profile{Ram=4097}.Validate()),"reject invalid resource values");
        Check(Refused(()=>new Profile{Graphics="host -foo"}.Validate()),"reject malformed graphics");
        profile.Sport="org.example.player";profile.Save();profile.Cores=4;profile.Save();
        Check(Profile.Load().Sport=="org.example.player" && Profile.Load().Cores==4,"atomic settings round trip");
        foreach(var h in new[]{480,720,768,1080}){
            profile.Height=h;profile.Prepare();
            var lines=File.ReadAllLines(Path.Combine(Profile.Avd,"config.ini"));
            int w=h==480?854:h==768?1366:h*16/9;
            Check(lines.Contains("hw.lcd.width="+w) && lines.Contains("hw.lcd.height="+h)
                && lines.Contains("skin.name="+w+"x"+h) && lines.Contains("hw.accelerometer=no") &&
                lines.Contains("hw.cpu.ncore=4"),"landscape configuration "+h);
        }
        var a=Apk.Inspect(Path.Combine(Profile.Bin,"LiteHome.apk"));
        Check(a.Name=="app.litedroid.home" && a.Min==26 && a.Abis.Length==0 && a.Report.Contains("android.permission.INTERNET"),"real APK manifest");
        a.Abis=new[]{"armeabi-v7a","arm64-v8a"};
        Check(Refused(()=>a.Check(33,"x86_64")),"ARM-only refusal");
        a.Abis=new[]{"x86_64","arm64-v8a"};a.Check(33,"x86_64");
        Check(Refused(()=>a.Check(25,"x86_64")),"minimum API guard");
        profile.Audio=false;profile.QuickBoot=false;
        Check(profile.Arguments(5576,false).Contains("-no-audio -no-snapshot"),"audio and cold boot flags");
        Console.WriteLine(passed+" checks passed");
    }
}
