using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Diagnostics;
using System.Threading;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace LiteDroid {
public sealed class Engine : IDisposable {
    public Job Owner;
    Process emulator,server;
    bool cold;
    public string RunningSpec;
    public bool Running {get {return emulator!=null && !emulator.HasExited;}}
    public volatile bool Cancel, Paused, Ready;
    public string Abis="", Effective="";
    public int Api;
    public double BootSeconds;
    public Action<string> Status=delegate{};
#if WINDOW_TEST
    const int Port=5582,ServerPort=5057;
#else
    const int Port=5576,ServerPort=5047;
#endif
    static readonly string Device="-P "+ServerPort+" -s emulator-"+Port+" ";
    public string Adb(string args,int timeout=12000,bool check=true) {
        if(server==null || server.HasExited)throw new IOException("Private ADB server exited. Check Data\\adb.log.");
        return Tools.Run(Profile.Adb,Device+args,timeout,check);
    }
    public string Shell(string command,int timeout=12000) {
        return Adb("shell "+Tools.Quote(command),timeout);
    }
    void ConsoleCommand(string cmd) {
        string reply=Adb("emu "+cmd,5000);
        if(!reply.Contains("OK") || reply.Contains("KO:"))throw new IOException(reply);
    }
    public static string Acceleration() {return Tools.Run(Profile.Emu,"-accel-check",12000,false);}
    public void Start(Profile profile,bool hidden=false) {
        if(Running)return;
        Stop();
        profile.Prepare();
        cold=!profile.QuickBoot;
        var busy=IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
        foreach(int port in new[]{ServerPort,Port,Port+1})
            if(busy.Any(l=>l.Port==port))throw new IOException("Local port "+port+" is in use. Close the conflicting session first.");
        if(profile.Accel=="on" && !Regex.IsMatch(Acceleration(),@"(?m)^\s*0\s*$"))
            throw new IOException("Acceleration unavailable. Enable AMD SVM or Intel VT-x in firmware and Windows Hypervisor Platform in Windows Features, then reboot.\n"+Acceleration());
        Environment.SetEnvironmentVariable("ANDROID_AVD_HOME",Path.Combine(Profile.Root,"avd"));
        Environment.SetEnvironmentVariable("ANDROID_HOME",Profile.Sdk);
        Environment.SetEnvironmentVariable("ANDROID_SDK_ROOT",Profile.Sdk);
        Environment.SetEnvironmentVariable("ANDROID_ADB_SERVER_PORT",ServerPort.ToString());
        Environment.SetEnvironmentVariable("ADB_SERVER_SOCKET",null);
        Environment.SetEnvironmentVariable("ANDROID_I_WANT_MY_TCG",profile.Accel=="off"?"yes":null);
        Owner=new Job();
        try {
            server=Owner.Launch(Profile.Adb,"-P "+ServerPort+" nodaemon server","adb.log");
            Thread.Sleep(600);
            if(server.HasExited)throw new IOException("ADB failed to start. See Data\\adb.log.");
            var clock=Stopwatch.StartNew();
            emulator=Owner.Launch(Profile.Emu,profile.Arguments(Port,hidden),"emulator.log");
            Status("Starting Android 13");
            while(true) {
                if(Cancel)throw new OperationCanceledException();
                if(!Running)throw new IOException("Emulator exited. See Data\\emulator.log. Try software graphics or a cold boot.");
                if(clock.Elapsed.TotalSeconds>(profile.Accel=="off"?600:180))throw new TimeoutException("Android did not finish booting. See Data\\emulator.log.");
                Thread.Sleep(850);
                try {if(Adb("shell getprop sys.boot_completed",4500,false)=="1")break;}
                catch(TimeoutException){}
                Status("Booting Android  ·  "+(int)clock.Elapsed.TotalSeconds+" s");
            }
            BootSeconds=clock.Elapsed.TotalSeconds;
            if(Shell("getprop ro.boot.qemu.avd_name")!="LiteDroid")throw new IOException("Unexpected AVD identity.");
            Abis=Shell("getprop ro.product.cpu.abilist");
            Api=int.Parse(Shell("getprop ro.build.version.sdk"));
            var ini=File.ReadAllText(Path.Combine(Profile.Avd,"hardware-qemu.ini"));
            Effective=Regex.Match(ini,@"hw.ramSize\s*=\s*(\d+)").Groups[1].Value;
            RunningSpec=profile.Cores+" vCPU   /   "+Effective+" MB   /   "+profile.Height+"p   /   "+profile.Fps+" Hz";
            Status("Preparing apps");
            Provision();
            LockLandscape();
            Ready=true;
        } catch {Stop();throw;}
    }
    void Provision() {
        var home=Path.Combine(Profile.Bin,"LiteHome.apk");
        string digest;
        using(var sha=SHA256.Create())digest=Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(home)));
        var stamp=Path.Combine(Profile.Avd,"litehome.version");
        var packages=Shell("pm list packages -3");
        if(!File.Exists(stamp)||File.ReadAllText(stamp)!=digest||!packages.Split('\n').Any(x=>x.Trim()=="package:app.litedroid.home")) {
            Install(Apk.Inspect(home));
            var answer=Shell("cmd package set-home-activity app.litedroid.home/.Home");
            if(!answer.Contains("Success"))throw new IOException(answer);
            Shell("settings put global window_animation_scale 0; settings put global transition_animation_scale 0; settings put global animator_duration_scale 0; settings put system screen_off_timeout 2147483647");
            Shell("am start -n app.litedroid.home/.Home");
            File.WriteAllText(stamp,digest);
        }
    }
    public void Install(Apk a) {
        a.Check(Api,Abis);
        var answer=Adb("install -r "+Tools.Quote(a.Path),180000);
        if(!answer.Contains("Success"))throw new IOException(answer);
    }
    public void Launch(string package) {
        if(!Profile.ValidPackage(package))throw new InvalidDataException("Invalid package name");
        var resolved=Shell("cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER "+package);
        var component=resolved.Split('\n').Last().Trim();
        if(!Regex.IsMatch(component,@"\A"+Regex.Escape(package)+@"/[A-Za-z0-9_.$]+\z"))
            throw new IOException("No launchable activity for "+package+". Check whether the app is installed.");
        var result=Shell("am start -W -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -n '"+component+"'",30000);
        if(!result.Contains("Status: ok"))throw new IOException(result);
    }
    public void Key(string code){Shell("input keyevent "+code);}
    // The LCD itself is landscape. Lock to its natural orientation, regardless
    // of the previous session's sensor state or an app's rotation requests.
    public void LockLandscape(){
        Shell("wm user-rotation lock 0 && wm fixed-to-user-rotation enabled");
    }
    public void Pause(bool pause) {
        if(Paused==pause)return;
        ConsoleCommand(pause?"avd stop":"avd start");
        Paused=pause;
    }
    public bool SafeToIdle(){
        if(!Ready||Paused||!Running)return false;
        // Fail closed. Only suspend at our own home with no foreground, media or recording activity.
        var r=Shell("dumpsys window | grep mCurrentFocus; dumpsys media_session; dumpsys audio | sed -n '/PlaybackActivityMonitor dump time/,/Audio event log: playback activity/p'; dumpsys activity services | grep isForeground=true; echo END");
        return r.Contains("app.litedroid.home/app.litedroid.home.Home}") &&
            r.Contains("MEDIA SESSION SERVICE") && r.Contains("PlaybackActivityMonitor dump time") &&
            r.EndsWith("END") && !Regex.IsMatch(r,@"state:started|active=true|isForeground=true|state=PlaybackState \{state=(3|6)|PictureInPicture=true",RegexOptions.IgnoreCase)
            && !Regex.IsMatch(Shell("dumpsys activity activities | grep -i 'mode=pinned' || true"),"pinned",RegexOptions.IgnoreCase);
    }
    public void ClearCache(){Shell("pm trim-caches 999G",60000);}
    public void Stop(){
        Ready=false;
        if(Owner==null)return;
        try {
            if(Running) {
                try {
                    if(Paused)Pause(false);
                    try { Shell("sync",5000); } catch(Exception e) { Debug.WriteLine(e); }
                    if(Adb("emu avd name",4000).Split('\n')[0].Trim()=="LiteDroid")
                        Adb("emu kill",5000,false);
                } catch(Exception e){Debug.WriteLine(e);}
                emulator.WaitForExit(22000);
            }
        } finally {
            Owner.Dispose(); Owner=null; Paused=false;
            if(server!=null){server.Dispose();server=null;}
            if(emulator!=null){
                emulator.WaitForExit(2500);
                emulator.Dispose();emulator=null;
                // The SDK leaves a RAM backing file even with -no-snapshot.
                // Invalidate only the automatic checkpoint after cold sessions.
                if(cold)try {
                    var checkpoint=Path.Combine(Profile.Avd,"snapshots","default_boot");
                    // A stale SDK lock directory can outlive QEMU. Check the file
                    // itself, and never remove another process' open RAM image.
                    var ram=Path.Combine(checkpoint,"ram.img");
                    if(File.Exists(ram)) {
                        using(var backing=new FileStream(ram,FileMode.Open,FileAccess.ReadWrite,FileShare.None,4096,FileOptions.DeleteOnClose)){}
                    }
                    if(Directory.Exists(checkpoint) && !Directory.Exists(Path.Combine(Profile.Avd,"hardware-qemu.ini.lock")))Directory.Delete(checkpoint,true);
                } catch(IOException){} catch(UnauthorizedAccessException){}
            }
        }
    }
    public void Dispose(){Stop();}
}
}
