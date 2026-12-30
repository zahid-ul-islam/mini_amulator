using System;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Threading;
using LiteDroid;
class Bench {
    static void Measure(Engine vm,string label,int seconds) {
        double cpu=0,first=0,last=0,ram=0,max=0;
        Stopwatch sw=Stopwatch.StartNew();
        for(int i=0;i<=seconds;i++){
            double working=0;cpu=0;
            foreach(int pid in vm.Owner.Pids()){
                try{using(var p=Process.GetProcessById(pid)){
                    cpu+=p.TotalProcessorTime.TotalSeconds;
                    working+=p.WorkingSet64/1048576d;
                }}catch(ArgumentException){}
            }
            if(i==0)first=cpu;
            last=cpu;
            ram+=working;max=Math.Max(max,working);
            if(i<seconds)Thread.Sleep(1000);
        }
        Console.WriteLine("{0} {1:F2}s: CPU {2:F2}% mean WS {3:F1} MiB max {4:F1} MiB",label,sw.Elapsed.TotalSeconds,100*(last-first)/sw.Elapsed.TotalSeconds/Environment.ProcessorCount,ram/(seconds+1),max);
    }
    static void Main(string[] args) {
        using(var engine=new Engine()){
            try {
                engine.Status=s=>Console.WriteLine(s);
                Profile.Root=Path.Combine(Profile.Bin,"Data");
                var p=new Profile{Graphics=args.Length>0?args[0]:"host"};
                engine.Start(p,true);
                Console.WriteLine("boot {0:F2}s {1} MiB, API {2}, {3}",engine.BootSeconds,engine.Effective,engine.Api,engine.Abis);
                Console.WriteLine(engine.Shell("dumpsys SurfaceFlinger | grep GLES; head -1 /proc/meminfo; getprop ro.boot.qemu.vsync; dumpsys webviewupdate | grep Current"));
                engine.Key("3");Thread.Sleep(9000);
                Console.WriteLine(engine.Shell("dumpsys window windows | grep mCurrentFocus; dumpsys window | grep mCurrentFocus; dumpsys media_session | grep -E 'MEDIA SESSION|active=|state=Playback'; dumpsys activity services | grep isForeground=true; dumpsys audio | grep 'PlaybackActivityMonitor dump time'; cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER app.litedroid.home"));
                Console.WriteLine("safe to pause "+engine.SafeToIdle());
                Measure(engine,"idle",15);
                engine.Pause(true);Measure(engine,"suspended",6);engine.Pause(false);
                engine.Launch("app.litedroid.home");
                Console.WriteLine(engine.Shell("am start -W -n app.litedroid.home/.Browser -d https://example.org"));
                Thread.Sleep(5000);
                Console.WriteLine(engine.Shell("dumpsys window | grep mCurrentFocus; screencap -p /data/local/tmp/litepage.png"));
                engine.Adb("pull /data/local/tmp/litepage.png "+Tools.Quote(Path.Combine(Profile.Bin,"page.png")));
                Console.WriteLine("browser idle eligible "+engine.SafeToIdle());
                engine.Key("4");engine.LockLandscape();Thread.Sleep(1500);
                Console.WriteLine(engine.Shell("dumpsys input | grep SurfaceOrientation; dumpsys window | grep mCurrentFocus"));
                engine.Install(Apk.Inspect(Path.Combine(Profile.Bin,"Probe.apk")));
                foreach(var height in new[]{720,1080}) {
                    engine.Shell("logcat -c; am force-stop app.litedroid.probe");
                    Console.WriteLine(engine.Shell("am start -W -n app.litedroid.probe/.Video --ez big "+(height==720?"false":"true")));
                    Thread.Sleep(3500);
                    Console.WriteLine(engine.Shell("dumpsys window | grep mCurrentFocus; dumpsys audio | grep 'state:started' | head -2"));
                    Console.WriteLine("stream idle eligible "+engine.SafeToIdle());
                    Measure(engine,"HLS "+height,13);
                    var log=engine.Shell("logcat -d -s LiteProbe:I");
                    for(int i=0;i<7 && !log.Contains("position_ms=");i++){
                        Thread.Sleep(1000);log=engine.Shell("logcat -d -s LiteProbe:I");
                    }
                    Console.WriteLine(log);
                    if(!log.Contains("position_ms=")||!log.Contains("mediaplayer.height="+height)||log.Contains("ERROR"))
                        throw new Exception("Missing HLS playback metrics "+height);
                    engine.Shell("am force-stop app.litedroid.probe");
                    Thread.Sleep(1200);
                }
                engine.Key("3");
                Console.WriteLine(engine.Adb("uninstall app.litedroid.probe"));
                engine.ClearCache();
                Console.WriteLine("Stopping");
                engine.Stop();Console.WriteLine("Stopped");
            } catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
        }
    }
}
