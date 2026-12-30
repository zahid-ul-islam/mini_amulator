using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using System.Threading.Tasks;
using LiteDroid;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Controls;

class TestWindow {
    static async Task Click(Window view,string name,int seconds=100){
        var button=(Button)view.FindName(name);
        if(!button.IsEnabled)throw new Exception(name+" disabled");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var watch=Stopwatch.StartNew();
        while(!((Button)view.FindName("Settings")).IsEnabled){
            if(watch.Elapsed.TotalSeconds>seconds)throw new TimeoutException(name);
            await Task.Delay(250);
        }
        Console.WriteLine("{0} {1} {2:F2}s {3}",name,((TextBlock)view.FindName("Status")).Text,watch.Elapsed.TotalSeconds,((TextBlock)view.FindName("Spec")).Text);
    }
    static async Task DashboardTest(Window view){
        await Click(view,"Power");
        await Click(view,"Browser");
        await Click(view,"Pause");
        await Click(view,"Pause");
        await Click(view,"Power");
    }
    static async Task FullTest(Dashboard dashboard){
        Window view=dashboard.View;
        Player player=dashboard.display;
        for(int i=0;i<4;i++){
            if(i==1)await Click(view,"Browser");
            if(i==2)dashboard.vm.Key("3");
            if(i==3)dashboard.vm.Shell("wm user-rotation lock 2");
            await Click(view,"Fullscreen",200);
            await Task.Delay(1200);
            var surface=player.Surface;
            var monitor=System.Windows.Forms.Screen.FromHandle(surface).Bounds;
            System.Drawing.Rectangle bounds;
            GetWindowRect(surface,out bounds);
            Bounds(surface);
            var actual=dashboard.vm.Shell("wm size; wm user-rotation; wm fixed-to-user-rotation; dumpsys display | grep mCurrentOrientation");
            Console.WriteLine("Pass {0} monitor {1} backdrop {2} guest {3}",i+1,monitor,player.FullBounds,actual);
            if(!player.Full || player.FullBounds!=monitor || Math.Abs(bounds.Width-monitor.Right)>1 ||
                Math.Abs(bounds.Height-monitor.Bottom)>1 || Math.Abs(bounds.X-monitor.Left)>1 ||
                Math.Abs(bounds.Y-monitor.Top)>1 || !actual.Contains(Profile.Load().Height==768?"1366x768":"1280x720") ||
                !actual.Contains("mCurrentOrientation=0"))throw new Exception("Landscape display failed");
            await Click(view,"Fullscreen");
            await Task.Delay(600);
            GetWindowRect(surface,out bounds);
            Bounds(surface);
            if(player.Full || bounds.Width-bounds.X<=bounds.Height-bounds.Y)throw new Exception("Windowed landscape failed");
        }
        await Click(view,"Power");
    }
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr w,out System.Drawing.Rectangle r);
    static void Bounds(IntPtr w) {
        System.Drawing.Rectangle r;GetWindowRect(w,out r);
        Console.WriteLine("Screen "+w+" bounds left/top/right/bottom "+r);
    }
    static async Task Exercise(Window view) {
        using(var engine=new Engine()) {
            var window=new Player();
            engine.Status=Console.WriteLine;
            var p=new Profile{Graphics="host",QuickBoot=true};
            await Task.Run(()=>engine.Start(p));
            await Task.Delay(2500);
            Console.WriteLine(engine.Shell("pm list packages -3; cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.HOME; dumpsys window | grep mCurrentFocus; cat /data/local/tmp/lite-persistence 2>/dev/null || true"));
            engine.Key("3");await Task.Delay(1500);
            Console.WriteLine("Home idle eligible "+engine.SafeToIdle());
            engine.Shell("echo persists > /data/local/tmp/lite-persistence; sync");
            var screen=window.Find(engine.Owner);
            Bounds(screen);
            window.Toggle(engine.Owner,new WindowInteropHelper(view).Handle);
            await Task.Delay(2000);
            Bounds(screen);
            window.Restore(engine.Owner);
            window.Detach(engine.Owner);
            await Task.Delay(1000);
            Bounds(screen);
            engine.Launch("app.litedroid.home");
            Console.WriteLine(engine.Shell("dumpsys window | grep mCurrentFocus; dumpsys display | grep -m1 mCurrentOrientation || true"));
            engine.Key("25");engine.Key("24");engine.LockLandscape();await Task.Delay(1800);
            Console.WriteLine(engine.Shell("dumpsys display | grep -m1 mCurrentOrientation || true; dumpsys window | grep -m2 mRotation"));
            engine.Key("4");engine.Key("3");
            await Task.Run(()=>engine.Stop());
            Console.WriteLine("Stopped");
        }
    }
    [STAThread] static void Main(string[] args){
        var app=new Application();
        if(args.Length>1 && args[0]=="fullscreen" && args[1]=="native")new Profile{Height=768}.Save();
        var dashboard=new Dashboard();
        var view=dashboard.View;
        view.ShowActivated=args.Length>0 && args[0]=="fullscreen";
        view.ContentRendered+=async delegate{
            await Task.Delay(1600);
            Console.WriteLine("Dashboard WS {0:F1} MiB",Process.GetCurrentProcess().WorkingSet64/1048576d);
            var content=(FrameworkElement)view.Content;
            var image=new RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,PixelFormats.Pbgra32);
            image.Render(content);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using(var file=File.Create(Path.Combine(Profile.Bin,"dashboard.png")))encoder.Save(file);
            if(args.Length>0)try{if(args[0]=="fullscreen")await FullTest(dashboard);else if(args[0]=="dashboard")await DashboardTest(view);else await Exercise(view);}catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
            view.Close();
        };
        app.Run(view);
    }
}
