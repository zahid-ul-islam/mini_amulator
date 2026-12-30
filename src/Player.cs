using System;
using System.Runtime.InteropServices;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using System.Drawing;

namespace LiteDroid {
// Keep Qt's own rendering surface and input path. Never manipulate unrelated windows.
public sealed class Player {
    [StructLayout(LayoutKind.Sequential)] struct Rect {public int left,top,right,bottom;}
    delegate bool WindowVisitor(IntPtr hwnd,IntPtr param);
    [DllImport("user32")] static extern bool EnumWindows(WindowVisitor visit,IntPtr param);
    [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr hwnd,out Rect r);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32")] static extern bool ShowWindow(IntPtr hwnd,int cmd);
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern bool IsWindow(IntPtr hwnd);
    delegate void ForegroundEvent(IntPtr hook,uint type,IntPtr hwnd,int obj,int child,uint thread,uint time);
    [DllImport("user32")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,ForegroundEvent callback,uint process,uint thread,uint flags);
    [DllImport("user32")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32")] static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32")] static extern int SetWindowLong(IntPtr hwnd,int index,int value);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder buf,int size);
    [DllImport("user32",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint key);
    [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    IntPtr screen,owner,player,foregroundHook;
    ForegroundEvent foregroundChanged;
    bool f11,escape;
    ScreenButton shortcut;
    Timer follow;
    DateTime showUntil;
    Rect saved;
    Form backdrop;
    Rectangle monitor;
    int style;
    DateTime nextToolbarCheck;
    public bool Full {get{return screen!=IntPtr.Zero;}}
    internal IntPtr Surface {get{return player;}}
    internal Rectangle FullBounds {get{return backdrop==null?Rectangle.Empty:backdrop.Bounds;}}
    public event Action ToggleRequested;

    // Keep the native Qt rendering window intact. Its companion button never takes
    // keyboard focus away from Android and hides when the user switches apps.
    sealed class ScreenButton : Form {
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {
            get {var cp=base.CreateParams;cp.ExStyle|=0x08000080;return cp;}
        }
        public ScreenButton(Action toggle) {
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None;Size=new Size(156,32);
            BackColor=Color.FromArgb(23,55,54);ForeColor=Color.FromArgb(148,248,214);
            Font=new Font("Segoe UI",9.5f,FontStyle.Bold);
            Cursor=Cursors.Hand;Text="LiteDroid display control";DoubleBuffered=true;
            MouseEnter+=delegate{BackColor=Color.FromArgb(32,84,76);};
            MouseLeave+=delegate{BackColor=Color.FromArgb(23,55,54);};
            MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)toggle();};
        }
        public void Caption(bool full,bool key) {
            var name=(full?"Exit full screen":"Full screen")+(key?"   F11":"");
            if(AccessibleName!=name){AccessibleName=name;Invalidate();}
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            TextRenderer.DrawText(e.Graphics,AccessibleName,Font,ClientRectangle,ForeColor,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
        }
    }
    public void Attach(Job job,IntPtr host) {
        if(follow!=null)return;
        owner=host;player=Find(job);
        shortcut=new ScreenButton(()=>{if(ToggleRequested!=null)ToggleRequested();});
        foregroundChanged=delegate{UpdateKeys();};
        foregroundHook=SetWinEventHook(3,3,IntPtr.Zero,foregroundChanged,0,0,0);
        follow=new Timer{Interval=150};
        follow.Tick+=delegate{
            if(DateTime.UtcNow>=nextToolbarCheck){
                if(!IsWindow(player) && !Full)player=Find(job);
                HideEmulatorToolbar();
                nextToolbarCheck=DateTime.UtcNow.AddSeconds(2);
            }
            Track();
        };
        HideEmulatorToolbar();follow.Start();Track();
    }
    public void Detach(Job job) {
        if(follow!=null){follow.Stop();follow.Dispose();follow=null;}
        if(foregroundHook!=IntPtr.Zero){UnhookWinEvent(foregroundHook);foregroundHook=IntPtr.Zero;}
        if(shortcut!=null){shortcut.Dispose();shortcut=null;}
        Restore(job);
        player=IntPtr.Zero;UpdateKeys();owner=IntPtr.Zero;
    }
    public bool PlayerActive {
        get {var active=GetForegroundWindow();
            if(active==IntPtr.Zero || player==IntPtr.Zero)return false;
            if(active==player || (backdrop!=null && active==backdrop.Handle))return true;
            // On some Qt builds the toolbar or an input child holds focus.
            int pid,activePid;
            GetWindowThreadProcessId(player,out pid);
            GetWindowThreadProcessId(active,out activePid);
            return pid!=0 && pid==activePid;}
    }
    void UpdateKeys() {
        // Register only while the player has focus. The WPF dashboard handles
        // its own key events locally. Other programs keep their F11 and Escape.
        bool active=PlayerActive;
        if(active!=f11) {
            if(active)f11=RegisterHotKey(owner,82,0x4000,0x7A);
            else {UnregisterHotKey(owner,82);f11=false;}
        }
        if((active && Full)!=escape) {
            if(active && Full)escape=RegisterHotKey(owner,83,0x4000,0x1B);
            else {UnregisterHotKey(owner,83);escape=false;}
        }
    }
    void Track() {
        if(shortcut==null)return;
        UpdateKeys();
        if(Full && !IsIconic(screen))Fit();
        Rect r;
        if((!PlayerActive && GetForegroundWindow()!=owner) || IsIconic(player) || !IsWindowVisible(player) || !GetWindowRect(player,out r)) {
            shortcut.Hide();return;
        }
        int x,y;
        if(Full) {
            var pointer=Cursor.Position;
            if(monitor.Contains(pointer) && pointer.Y<=monitor.Top+5)showUntil=DateTime.UtcNow.AddSeconds(2);
            if(DateTime.UtcNow>showUntil && !shortcut.Bounds.Contains(pointer)){shortcut.Hide();return;}
            x=monitor.Left+(monitor.Width-shortcut.Width)/2;y=monitor.Top;
        } else {
            var b=Screen.FromHandle(player).WorkingArea;
            x=Math.Max(b.Left,Math.Min(b.Right-shortcut.Width,r.right-shortcut.Width-8));
            y=r.top-shortcut.Height;
            if(y<b.Top) {
                y=Math.Max(b.Top,r.top);
                if(r.right+shortcut.Width+55<=b.Right)x=r.right+55;
                else if(r.left-shortcut.Width>=b.Left)x=r.left-shortcut.Width;
                else y+=32;
            }
        }
        shortcut.Caption(Full,f11);
        bool moved=shortcut.Left!=x || shortcut.Top!=y;
        if(moved)shortcut.Location=new Point(x,y);
        if(!shortcut.Visible){shortcut.Show();moved=true;}
        // Place immediately above the player, without making this a topmost window.
        if(moved)SetWindowPos(shortcut.Handle,IntPtr.Zero,0,0,0,0,0x13);
    }
    // The SDK toolbar contains separate rotate buttons. Keep only LiteDroid's
    // controls, including after Qt recreates its toolbar on a size change.
    void HideEmulatorToolbar(){
        int pid;
        if(player==IntPtr.Zero || GetWindowThreadProcessId(player,out pid)==0)return;
        EnumWindows(delegate(IntPtr w,IntPtr unused){
            int other;Rect r;
            GetWindowThreadProcessId(w,out other);
            if(other!=pid || w==player || !IsWindowVisible(w) || !GetWindowRect(w,out r))return true;
            int width=r.right-r.left,height=r.bottom-r.top;
            if(width>0 && width<140 && height>150)ShowWindow(w,0);
            return true;
        },IntPtr.Zero);
    }
    public IntPtr Find(Job job) {
        if(job==null)return IntPtr.Zero;
        var ids=job.Pids();
        IntPtr largest=IntPtr.Zero;
        long area=0;
        EnumWindows(delegate(IntPtr w,IntPtr unused) {
            int pid;
            GetWindowThreadProcessId(w,out pid);
            if(!ids.Contains(pid)||!IsWindowVisible(w))return true;
            Rect bounds;GetWindowRect(w,out bounds);
            var title=new StringBuilder(512);GetWindowText(w,title,title.Capacity);
            int width=bounds.right-bounds.left,height=bounds.bottom-bounds.top;
            if((title.ToString().Contains("LiteDroid")||title.ToString().Contains("Android Emulator")) && width*height>area) {
                largest=w;area=width*height;
            }
            return true;
        },IntPtr.Zero);
        return largest;
    }
    public bool Minimized(Job job) {
        if(Full)return false;
        var w=Find(job);return w!=IntPtr.Zero && IsIconic(w);
    }
    public void Focus(Job job) {
        var w=Full?screen:Find(job);
        if(w==IntPtr.Zero)throw new InvalidOperationException("Android display window is not available yet.");
        if(IsIconic(w))ShowWindow(w,9);
        SetForegroundWindow(w);
    }
    public void Toggle(Job job,IntPtr host) {
        if(Full){Restore(job);return;}
        Focus(job);
        var w=Find(job);
        if(w==IntPtr.Zero)throw new InvalidOperationException("Android window unavailable.");
        Attach(job,host);
        player=screen=w;showUntil=DateTime.UtcNow.AddSeconds(3);
        GetWindowRect(w,out saved);style=GetWindowLong(w,-16);
        var b=Screen.FromHandle(w).Bounds;
        monitor=b;
        backdrop=new Form{FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,
            BackColor=System.Drawing.Color.Black,Bounds=b,AutoScaleMode=AutoScaleMode.None};
        backdrop.FormClosing+=delegate(object sender,FormClosingEventArgs e){
            if(Full){e.Cancel=true;backdrop.BeginInvoke(new Action(()=>{if(ToggleRequested!=null)ToggleRequested();else Restore(job);}));}
        };
        backdrop.MouseClick+=delegate{if(Full)SetForegroundWindow(screen);};
        backdrop.Show();
        HideEmulatorToolbar();
        SetWindowLong(w,-16,style & ~0x00CF0000);
        Fit();
        SetWindowPos(backdrop.Handle,w,0,0,0,0,0x13);
        SetForegroundWindow(w);
        Track();
    }
    void Fit() {
        Rect r;
        if(!GetWindowRect(screen,out r))return;
        var b=monitor;
        int width=r.right-r.left,height=r.bottom-r.top;
        if(width<=0||height<=0)return;
        const double ratio=16.0/9;
        int h=Math.Min(b.Height,(int)Math.Round(b.Width/ratio));
        int w=Math.Min(b.Width,(int)Math.Round(h*ratio));
        // 1366 x 768 differs from 16:9 by less than one pixel.
        if(b.Width-w<=1)w=b.Width;
        if(b.Height-h<=1)h=b.Height;
        int x=b.Left+(b.Width-w)/2,y=b.Top+(b.Height-h)/2;
        if(Math.Abs(width-w)>2||Math.Abs(height-h)>2||Math.Abs(r.left-x)>2||Math.Abs(r.top-y)>2)
            SetWindowPos(screen,IntPtr.Zero,x,y,w,h,0x0074);
    }
    public void Restore(Job job) {
        if(!Full)return;
        int pid;GetWindowThreadProcessId(screen,out pid);
        if(job!=null && job.Pids().Contains(pid)) {
            SetWindowLong(screen,-16,style);
            SetWindowPos(screen,IntPtr.Zero,saved.left,saved.top,saved.right-saved.left,saved.bottom-saved.top,0x0060);
            HideEmulatorToolbar();
        }
        screen=IntPtr.Zero;
        if(backdrop!=null){backdrop.Dispose();backdrop=null;}
        Track();
    }
}
}
