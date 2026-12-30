using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Linq;

namespace LiteDroid {
public static class Dialogs {
    [DllImport("dwmapi")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    public static SolidColorBrush Color(string hex) {return (SolidColorBrush)new BrushConverter().ConvertFromString(hex);}
    public static void Dark(Window w) {
        w.SourceInitialized+=delegate{int on=1; DwmSetWindowAttribute(new WindowInteropHelper(w).Handle,20,ref on,4);};
    }
    static Window Panel(Window parent,string title,StackPanel box) {
        var w=new Window{Title=title,Owner=parent,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=500,
            MaxHeight=SystemParameters.WorkArea.Height-36,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
            Background=parent.Background,Foreground=parent.Foreground,FontSize=14,ShowInTaskbar=false,
            Content=new ScrollViewer{Content=box,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        w.Resources[typeof(Button)]=parent.Resources[typeof(Button)];
        Dark(w);box.Margin=new Thickness(23,18,23,22);
        box.Children.Add(new TextBlock{Text=title,FontSize=21,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,13)});
        return w;
    }
    static void Hint(StackPanel box,string text) {
        box.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Foreground=Color("#AFC0CE"),Margin=new Thickness(0,5,0,10)});
    }
    static Button Add(StackPanel box,string title,Action action) {
        var b=new Button{Content=title,Margin=new Thickness(0,5,8,0),Padding=new Thickness(12,8,12,8)};
        b.Click+=delegate{action();};box.Children.Add(b);return b;
    }
    static ComboBox Option(StackPanel box,string label,object current,params object[] values) {
        var row=new DockPanel{Margin=new Thickness(0,4,0,4)};
        row.Children.Add(new TextBlock{Text=label,Width=190,VerticalAlignment=VerticalAlignment.Center});
        var options=new ComboBox{ItemsSource=values,SelectedItem=current,Padding=new Thickness(7,5,7,5),Foreground=Brushes.Black};
        row.Children.Add(options);box.Children.Add(row);return options;
    }
    public static bool Review(Window parent,Apk apk,bool sport) {
        var box=new StackPanel();
        var w=Panel(parent,sport?"Set Sportzfy shortcut":"Review APK",box);
        Hint(box,sport?"This APK will be assigned to the Sportzfy tile. Verify the publisher and package before installing.":"Only install apps from sources you trust. Android checks the package at install time.");
        box.Children.Add(new TextBox{Text=apk.Report,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            Background=Color("#1A212A"),Foreground=Brushes.White,Height=270,BorderThickness=new Thickness(0),Padding=new Thickness(10)});
        var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,10,0,0)};box.Children.Add(row);
        Add(row,"Install and open",()=>w.DialogResult=true);
        Add(row,"Cancel",()=>w.DialogResult=false);
        return w.ShowDialog()==true;
    }
    public static string Settings(Window parent,Profile p,bool running,bool paused) {
        string result="";
        var box=new StackPanel();var w=Panel(parent,"Settings",box);
        Hint(box,"Device changes apply at the next start. This emulator may raise RAM to 2,048 MB.");
        var ram=Option(box,"RAM request (MB)",p.Ram,Enumerable.Range(2,15).Select(i=>(object)(256*i)).Concat(new object[]{p.Ram}).Distinct().OrderBy(x=>(int)x).ToArray());
        var cores=Option(box,"Virtual CPUs",p.Cores,1,2,3,4);
        var pixels=Option(box,"Resolution",p.Height+"p","480p","720p","768p","1080p");
        var rate=Option(box,"Refresh rate (Hz)",p.Fps,30,60);
        var gpu=Option(box,"Graphics",p.Graphics,"host","auto","software","swiftshader","lavapipe");
        var accel=Option(box,"CPU acceleration",p.Accel,"on","auto","off");
        var audio=Option(box,"Audio output",p.Audio?"Windows default":"Disabled","Windows default","Disabled");
        var boot=Option(box,"Startup",p.QuickBoot?"Quick Boot":"Cold boot","Cold boot","Quick Boot");
        var idle=Option(box,"Auto-pause",p.Idle?"After 5 min at Home":"Disabled","After 5 min at Home","Disabled");
        Hint(box,"Auto-pause requires both windows minimized and no detected playback. Software CPU mode is experimental and slow.");
        var maintenance=new StackPanel{Orientation=Orientation.Horizontal};
        box.Children.Add(maintenance);
        Add(maintenance,"Trim caches",()=>{result="trim";w.Close();}).IsEnabled=running&&!paused;
        Add(maintenance,"Reset Android",()=>{result="reset";w.Close();}).IsEnabled=!running;
        if(p.Sport!="")Add(maintenance,"Unpin Sportzfy",()=>{p.Sport="";result="save";w.Close();});
        Hint(box,paused?"Resume Android to trim caches. Stop to reset.":running?"Stop Android to reset the device.":"Start Android to trim app caches.");
        var row=new StackPanel{Orientation=Orientation.Horizontal};box.Children.Add(row);
        Add(row,"Save settings",()=>{
            p.Ram=(int)ram.SelectedItem;p.Cores=(int)cores.SelectedItem;p.Height=int.Parse(((string)pixels.SelectedItem).TrimEnd('p'));
            p.Fps=(int)rate.SelectedItem;p.Graphics=(string)gpu.SelectedItem;p.Accel=(string)accel.SelectedItem;
            p.Audio=audio.SelectedIndex==0;p.QuickBoot=boot.SelectedIndex==1;p.Idle=idle.SelectedIndex==0;
            result="save";w.Close();
        }).Background=Color("#23594F");
        Add(row,"Cancel",()=>w.Close());
        w.ShowDialog();return result;
    }
}
}
