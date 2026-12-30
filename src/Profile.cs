using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Serialization;
using System.Collections.Generic;

namespace LiteDroid {
public sealed class Profile {
    public int Ram = 1024, Cores = 2, Height = 720, Fps = 30;
    public string Graphics = "host", Accel = "on", Sport = "";
    public bool Audio = true, QuickBoot = false, Idle = true;
    public static string Root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");
    public static string Bin { get { return AppDomain.CurrentDomain.BaseDirectory; } }
    public static string Sdk {
        get {
            var marker = Path.Combine(Bin, "sdk.path");
            return File.Exists(marker) ? File.ReadAllText(marker).Trim() :
                Environment.GetEnvironmentVariable("ANDROID_HOME") ??
                Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT") ??
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk");
        }
    }
    public static string Emu { get { return Path.Combine(Sdk,"emulator","emulator.exe"); } }
    public static string Adb { get { return Path.Combine(Sdk,"platform-tools","adb.exe"); } }
    public static string Image { get { return Path.Combine("system-images","android-33","default","x86_64"); } }
    public static string Aapt {
        get {
            var dir = Path.Combine(Sdk,"build-tools");
            var tested=Path.Combine(dir,"35.0.0","aapt.exe");
            if(File.Exists(tested))return tested;
            return Directory.Exists(dir) ? Directory.GetDirectories(dir).OrderByDescending(p=>p)
                .Select(p=>Path.Combine(p,"aapt.exe")).FirstOrDefault(File.Exists) : null;
        }
    }
    public static string Avd { get { return Path.Combine(Root,"avd","LiteDroid.avd"); } }
    public static string Config { get { return Path.Combine(Root,"settings.xml"); } }
    public static bool ValidPackage(string name) {
        return Regex.IsMatch(name ?? "", @"\A[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*)+\z");
    }
    public void Validate() {
        if (Ram < 512 || Ram > 4096 || Cores < 1 || Cores > 4 ||
            !new[]{480,720,768,1080}.Contains(Height) || !new[]{30,60}.Contains(Fps) ||
            !new[]{"auto","host","software","swiftshader","lavapipe"}.Contains(Graphics) ||
            !new[]{"on","auto","off"}.Contains(Accel) || (Sport!="" && !ValidPackage(Sport)))
            throw new InvalidDataException("Invalid device settings. Check " + Config);
    }
    public static Profile Load() {
        if (!File.Exists(Config)) return new Profile();
        using(var reader = System.Xml.XmlReader.Create(Config, new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit})) {
            var p = (Profile)new XmlSerializer(typeof(Profile)).Deserialize(reader);
            p.Validate(); return p;
        }
    }
    public void Save() {
        Validate();
        Directory.CreateDirectory(Root);
        using(var stream = File.Create(Config+".tmp")) new XmlSerializer(typeof(Profile)).Serialize(stream,this);
        if (File.Exists(Config)) File.Replace(Config+".tmp",Config,null); else File.Move(Config+".tmp",Config);
    }
    public static void CheckFiles() {
        foreach(var f in new[]{Emu,Adb,Path.Combine(Sdk,Image,"system.img"),Path.Combine(Bin,"LiteHome.apk"),Aapt})
            if (!File.Exists(f)) throw new FileNotFoundException("Run Setup.ps1 first. Missing " + (f ?? "Android build-tools (aapt)"));
    }
    public void Prepare() {
        Validate(); CheckFiles();
        Directory.CreateDirectory(Avd);
        var utf = new UTF8Encoding(false);
        File.WriteAllText(Path.Combine(Root,"avd","LiteDroid.ini"),
            "avd.ini.encoding=UTF-8\r\npath="+Avd+"\r\ntarget=android-33\r\n",utf);
        int width = Height==480 ? 854 : Height==768 ? 1366 : Height*16/9;
        var lines = new[]{
            "AvdId=LiteDroid","avd.ini.encoding=UTF-8","avd.ini.displayname=LiteDroid",
            "abi.type=x86_64","image.sysdir.1="+Image+"\\","tag.id=default","tag.display=Default",
            "PlayStore.enabled=false","hw.cpu.arch=x86_64","hw.cpu.ncore="+Cores,"hw.ramSize="+Ram,
            "hw.lcd.width="+width,"hw.lcd.height="+Height,"hw.lcd.density="+(Height==480?160:Height==1080?360:240),
            "hw.lcd.vsync="+Fps,"hw.keyboard=yes","hw.keyboard.lid=no",
            "hw.mainKeys=no","hw.gpu.enabled=yes","hw.gpu.mode="+Graphics,"hw.audioInput=no",
            "hw.audioOutput="+(Audio?"yes":"no"),"hw.camera.back=none","hw.camera.front=none",
            "hw.gsmModem=no","hw.gps=no","hw.battery=no","hw.accelerometer=no","hw.sensors.orientation=no",
            "hw.sdCard=no","showDeviceFrame=no","skin.dynamic=yes","skin.name="+width+"x"+Height,
            "disk.dataPartition.size=3G","disk.cachePartition.size=64M","vm.heapSize="+Math.Min(256,Ram/4),
            "fastboot.forceColdBoot="+(QuickBoot?"no":"yes"),"fastboot.forceFastBoot="+(QuickBoot?"yes":"no")
        };
        File.WriteAllLines(Path.Combine(Avd,"config.ini"),lines,utf);
    }
    public string Arguments(int port, bool hidden) {
        return "-avd LiteDroid -port "+port+" -no-metrics -no-boot-anim -no-sim -no-location-ui"+
            " -netdelay none -netspeed full -accel "+Accel+" -cores "+Cores+" -memory "+Ram+" -gpu "+Graphics+
            (Audio?"":" -no-audio")+(QuickBoot?"":" -no-snapshot")+(hidden?" -no-window":"");
    }
}
}
