using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Reflection;
using System.Threading.Tasks;
using System.Threading;
using Microsoft.Win32;
using Path=System.IO.Path;

namespace LiteDroid {
public sealed class Dashboard {
    internal readonly Engine vm=new Engine();
    internal readonly Player display=new Player();
    readonly Profile settings;
    readonly DispatcherTimer timer=new DispatcherTimer();
    public Window View;
    bool busy,closing,finished,automatic;
    DateTime idleStart=DateTime.UtcNow;
    T Get<T>(string name) where T:class {return View.FindName(name) as T;}
    Button Button(string name){return Get<Button>(name);}
    void Note(string value){Get<TextBlock>("Note").Text=value;Get<TextBlock>("Note").ToolTip=value;}
    public Dashboard() {
        settings=Profile.Load();
        using(var xaml=Assembly.GetExecutingAssembly().GetManifestResourceStream("Dashboard.xaml"))
            View=(Window)XamlReader.Load(xaml);
        Dialogs.Dark(View);
        View.SourceInitialized+=delegate{
            var source=HwndSource.FromHwnd(new WindowInteropHelper(View).Handle);
            source.AddHook(Hook);
        };
        vm.Status=s=>View.Dispatcher.BeginInvoke(new Action(()=>{if(busy && !closing)Get<TextBlock>("Status").Text=s.Split(':')[0];}));
        Button("Power").Click+=delegate{
            if(busy){vm.Cancel=true;return;}
            if(vm.Running)Run(Stop);else Run(Start);
        };
        Button("Pause").Click+=delegate{Run(()=>Task.Run(()=>vm.Pause(!vm.Paused)));};
        Button("Browser").Click+=delegate{Open("app.litedroid.home");};
        Button("Install").Click+=delegate{Import(false);};
        Button("Sport").Click+=delegate{if(settings.Sport=="")Import(true);else Open(settings.Sport);};
        Button("Settings").Click+=delegate{Configure();};
        Button("Fullscreen").Click+=delegate{ToggleFull();};
        display.ToggleRequested+=ToggleFull;
        View.PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e) {
            if(System.Windows.Input.Keyboard.Modifiers!=System.Windows.Input.ModifierKeys.None)return;
            if(e.Key==System.Windows.Input.Key.F11 || (display.Full && e.Key==System.Windows.Input.Key.Escape)){
                e.Handled=true;if(!e.IsRepeat)ToggleFull();
            }
        };
        AddTool("Home","\uE80F",()=>vm.Key("3"));
        AddTool("Back","\uE72B",()=>vm.Key("4"));
        AddTool("Quieter","\uE993",()=>vm.Key("25"));
        AddTool("Louder","\uE995",()=>vm.Key("24"));
        AddTool("Full screen","\uE740",null);
        AddTool("Restart","\uE777",null);
        View.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
            if(finished)return;
            e.Cancel=true;closing=true;vm.Cancel=true;timer.Stop();
            if(!busy)View.Dispatcher.BeginInvoke(new Action(Close));
        };
        timer.Interval=TimeSpan.FromSeconds(3);
        timer.Tick+=delegate{Tick();};
        timer.Start();
        Refresh();
        try {Profile.CheckFiles();} catch(Exception){Note("Run Setup.ps1 to finish installation");}
    }
    IntPtr Hook(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled) {
        if(msg==0x312 && (w.ToInt32()==82 || (w.ToInt32()==83 && display.Full)) && display.PlayerActive) {
            handled=true;ToggleFull();
        }
        return IntPtr.Zero;
    }
    internal void ToggleFull(){
        Run(async ()=>{
            if(display.Full){
                display.Restore(vm.Owner);
                return;
            }
            await Start();
            if(closing || vm.Cancel)return;
            await Task.Run(()=>vm.LockLandscape());
            if(closing || vm.Cancel)return;
            display.Toggle(vm.Owner,new WindowInteropHelper(View).Handle);
            Note("F11 or Esc to exit full screen");
        });
    }
    void AddTool(string title,string icon,Action command){
        var box=new StackPanel();
        box.Children.Add(new TextBlock{Text=icon,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=16,HorizontalAlignment=HorizontalAlignment.Center});
        box.Children.Add(new TextBlock{Text=title,FontSize=11,Margin=new Thickness(0,3,0,0),HorizontalAlignment=HorizontalAlignment.Center});
        var b=new Button{Content=box,Padding=new Thickness(2),Margin=new Thickness(2,0,2,0),ToolTip=title};
        b.Click+=delegate{
            if(title=="Full screen"){ToggleFull();return;}
            Run(async ()=>{
                if(title=="Restart"){await Stop();await Start();return;}
                await Task.Run(command);
                if(title=="Home" || title=="Back")display.Focus(vm.Owner);
            });
        };
        Get<UniformGrid>("Bar").Children.Add(b);
    }
    void Refresh() {
        bool on=vm.Ready && vm.Running;
        foreach(var id in new[]{"Settings","Sport","Install","Browser","Fullscreen"})Button(id).IsEnabled=!busy;
        Get<TextBlock>("ExpandLabel").Text=display.Full?"Exit full screen":"Full screen";
        Get<TextBlock>("ExpandIcon").Text=display.Full?"\uE73F":"\uE740";
        Button("Fullscreen").ToolTip=display.Full?"Return to windowed mode (F11 or Esc)":on?"Full screen (F11)":"Start Android in full screen (F11)";
        Button("Pause").Visibility=on?Visibility.Visible:Visibility.Collapsed;
        Button("Pause").IsEnabled=!busy;
        Button("Pause").Content=vm.Paused?"Resume":"Pause";
        Button("Power").Content=on?"Stop Android":"Start Android";
        Button("Power").IsEnabled=!busy;
        Get<TextBlock>("Status").Text=closing?"Closing Android":on?(vm.Paused?"Paused":"Running"):"Stopped";
        Get<Ellipse>("Dot").Fill=Dialogs.Color(on?(vm.Paused?"#FFBE68":"#70E5C5"):"#95A4B4");
        Get<TextBlock>("Spec").Text=on?vm.RunningSpec:settings.Cores+" vCPU   /   "+settings.Ram+" MB requested   /   "+settings.Height+"p   /   "+settings.Fps+" Hz";
        Get<TextBlock>("SportHint").Text=settings.Sport==""?"Choose your APK":"Open in Android";
        Get<UniformGrid>("Bar").IsEnabled=on && !busy && !vm.Paused;
    }
    async void Run(Func<Task> work) {
        if(busy||closing)return;
        busy=true;vm.Cancel=false;automatic=false;idleStart=DateTime.UtcNow;
        Refresh();Note("");
        try {await work();}
        catch(OperationCanceledException){Note("Cancelled");}
        catch(Exception ex){Note("Action failed");if(!closing)MessageBox.Show(View,ex.Message,"LiteDroid",MessageBoxButton.OK,MessageBoxImage.Warning);}
        finally {busy=false;Refresh();if(closing)Close();}
    }
    async Task Start() {
        if(vm.Paused)await Task.Run(()=>vm.Pause(false));
        if(vm.Running)return;
        if(vm.Cancel)throw new OperationCanceledException();
        Button("Power").Content="Cancel boot";Button("Power").IsEnabled=true;
        try{await Task.Run(()=>vm.Start(settings));}
        finally{Button("Power").IsEnabled=false;}
        display.Attach(vm.Owner,new WindowInteropHelper(View).Handle);
        Note(vm.Abis+"   /   "+vm.BootSeconds.ToString("F1")+" s boot");
    }
    async Task Stop(){
        display.Detach(vm.Owner);
        Get<TextBlock>("Status").Text="Stopping Android";
        await Task.Run(()=>vm.Stop());
    }
    async void Close(){
        if(busy)return;
        busy=true;Refresh();
        try{await Stop();}
        finally{finished=true;View.Close();}
    }
    void Tick(){
        if(busy||closing||!vm.Ready)return;
        if(!vm.Running){Run(Stop);return;}
        if(!settings.Idle)return;
        if(View.WindowState!=WindowState.Minimized||!display.Minimized(vm.Owner)) {
            idleStart=DateTime.UtcNow;
            if(automatic && vm.Paused)Run(()=>Task.Run(()=>vm.Pause(false)));
        } else if(!vm.Paused && (DateTime.UtcNow-idleStart).TotalMinutes>=5) {
            Run(async ()=>{
                if(await Task.Run(()=>vm.SafeToIdle()) && View.WindowState==WindowState.Minimized && display.Minimized(vm.Owner)){
                    await Task.Run(()=>vm.Pause(true));automatic=true;
                }
            });
        }
    }
    void Open(string name){
        Run(async ()=>{await Start();await Task.Run(()=>vm.Launch(name));display.Focus(vm.Owner);});
    }
    void Import(bool sport) {
        var pick=new OpenFileDialog{Filter="Android package (*.apk)|*.apk",CheckFileExists=true,Title=sport?"Choose Sportzfy APK":"Install APK"};
        if(pick.ShowDialog(View)!=true)return;
        Run(async ()=>{
            Note("Reading manifest");
            var apk=await Task.Run(()=>Apk.Inspect(pick.FileName));
            Note("");
            if(!Dialogs.Review(View,apk,sport))return;
            apk.Check(33,"x86_64");
            await Start();
            Note("Installing "+apk.Label);
            await Task.Run(()=>vm.Install(apk));
            if(sport || apk.Label.Equals("Sportzfy",StringComparison.OrdinalIgnoreCase)){settings.Sport=apk.Name;settings.Save();}
            Note("Installed "+apk.Label);
            await Task.Run(()=>vm.Launch(apk.Name));display.Focus(vm.Owner);
        });
    }
    void Configure(){
        Run(async ()=>{
            var action=Dialogs.Settings(View,settings,vm.Ready,vm.Paused);
            if(action=="save"){settings.Save();Note(vm.Ready?"Device changes apply after restart":"Settings saved");}
            if(action=="trim"){await Task.Run(()=>vm.ClearCache());Note("Android cache trim requested");}
            if(action=="reset" && !vm.Running && MessageBox.Show(View,"Erase all LiteDroid apps, snapshots and user data? This cannot be undone.","Reset Android",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes) {
                await Task.Run(()=>{if(Directory.Exists(Profile.Avd))Directory.Delete(Profile.Avd,true);});
                settings.Sport="";settings.Save();Note("Android reset");
            }
        });
    }
}
public static class Entry {
    [STAThread] public static int Main(string[] args){
        bool first;
#if WINDOW_TEST
        const string mutexName=@"Local\LiteDroid.Player.5582";
#else
        const string mutexName=@"Local\LiteDroid.Player.5576";
#endif
        using(var guard=new Mutex(true,mutexName,out first)){
            try {
                if(!first)throw new InvalidOperationException("LiteDroid is already open.");
                var app=new Application();
                var dashboard=new Dashboard();
                if(args.Contains("--fullscreen"))dashboard.View.Loaded+=delegate{dashboard.ToggleFull();};
                return app.Run(dashboard.View);
            } catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"LiteDroid");return 1;}
        }
    }
}
}
