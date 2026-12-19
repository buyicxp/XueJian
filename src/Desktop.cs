using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Collections.Concurrent;
using System.Threading;
using Accessibility;

namespace Xuedi {
internal class Native {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern uint PrivateExtractIcons(string path,int index,int width,int height,IntPtr[] icons,IntPtr ids,uint count,uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    public static Icon AppIcon(int size){
        var handles=new IntPtr[1];
        if(PrivateExtractIcons(Application.ExecutablePath,0,size,size,handles,IntPtr.Zero,1,0)!=1 || handles[0]==IntPtr.Zero)
            return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        try {using(var icon=Icon.FromHandle(handles[0]))return (Icon)icon.Clone();}
        finally {DestroyIcon(handles[0]);}
    }
    [DllImport("user32")] public static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    [DllImport("user32")] public static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32")] public static extern IntPtr GetWindow(IntPtr h,int cmd);
    [DllImport("user32")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
    [DllImport("user32")] public static extern bool ScreenToClient(IntPtr h,ref Point p);
    [DllImport("user32")] public static extern bool SetLayeredWindowAttributes(IntPtr h,int key,byte alpha,int flag);
    [DllImport("user32")] public static extern IntPtr SendMessageTimeout(IntPtr h,int msg,IntPtr w,IntPtr l,int flags,int ms,out IntPtr result);
    [DllImport("user32")] public static extern IntPtr WindowFromPoint(Point pt);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h,out RECT rect);
    [DllImport("user32")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32")] public static extern bool PostThreadMessage(uint id,int msg,IntPtr w,IntPtr l);
    [DllImport("kernel32")] public static extern uint GetCurrentThreadId();
    [DllImport("kernel32")] public static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32")] public static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
    public delegate IntPtr MouseProc(int code,IntPtr w,IntPtr l);
    [DllImport("user32")] public static extern IntPtr SetWindowsHookEx(int id,MouseProc cb,IntPtr module,uint thread);
    [DllImport("user32")] public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32")] public static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr w,IntPtr l);
    [DllImport("oleacc")] public static extern int AccessibleObjectFromWindow(IntPtr h,uint id,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IAccessible obj);
    [StructLayout(LayoutKind.Sequential)] public struct RECT {public int left,top,right,bottom;}
    [StructLayout(LayoutKind.Sequential)] public struct Paint {
        public IntPtr dc;public int erase; public RECT rect;public int restore,update;
        public long a,b,c,d;
    }
    [DllImport("user32")] public static extern IntPtr BeginPaint(IntPtr h,out Paint ps);
    [DllImport("user32")] public static extern bool EndPaint(IntPtr h,ref Paint ps);
    [DllImport("user32")] public static extern bool InvalidateRect(IntPtr h,IntPtr r,bool erase);
    [StructLayout(LayoutKind.Sequential)] public struct Info {
        public int size,width,height;
        public short planes,bits;
        public int compression,imageSize,x,y,used,important;
    }
    [DllImport("gdi32")] public static extern int StretchDIBits(IntPtr dc,int x,int y,int w,int h,int sx,int sy,int sw,int sh,IntPtr bits,ref Info info,int usage,int op);
    public static readonly IntPtr Zero=IntPtr.Zero;
    public static IntPtr Find(IntPtr parent,string cls){return FindWindowEx(parent,Zero,cls,null);}
}

// A message-only window keeps the three registrations alive when Settings
// is hidden or Explorer recreates the desktop. No keyboard hook is needed.
internal sealed class Hotkeys : NativeWindow,IDisposable {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,int modifiers,int key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    internal const int Undo=5,Clear=6,Save=7;
    const int CtrlAltNoRepeat=0x4003;
    static readonly Keys[] keys={Keys.Z,Keys.X,Keys.S};
    readonly bool[] registered=new bool[keys.Length];
    readonly Action<int> run;
    public Hotkeys(Action<int> onKey){
        run=onKey;
        CreateHandle(new CreateParams{Parent=new IntPtr(-3)});
    }
    public static string Label(int command){return "Ctrl + Alt + "+keys[command-Undo];}
    public bool Active(int command){return registered[command-Undo];}
    public void Enable(bool enable){
        for(int i=0;i<keys.Length;i++){
            if(enable==registered[i])continue;
            if(enable)registered[i]=RegisterHotKey(Handle,Undo+i,CtrlAltNoRepeat,(int)keys[i]);
            else {UnregisterHotKey(Handle,Undo+i);registered[i]=false;}
        }
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312){
            int command=m.WParam.ToInt32();
            if(command>=Undo && command<=Save && Active(command))run(command);
            return;
        }
        base.WndProc(ref m);
    }
    public void Dispose(){if(Handle!=IntPtr.Zero){Enable(false);DestroyHandle();}}
}

internal sealed class Wallpaper : NativeWindow,IDisposable {
    public readonly IntPtr List,View,Host;
    public Rectangle Area {get;private set;}
    public readonly bool Raised;
    public Snow Snow;
    public Action AddSnow;
    public Wallpaper(Snow snow) {
        Snow=snow; Area=Screen.PrimaryScreen.Bounds;
        var prog=Native.Find(IntPtr.Zero,"Progman");
        if(prog==IntPtr.Zero)throw new Exception("找不到 Windows 桌面。");
        IntPtr result;
        Native.SendMessageTimeout(prog,0x052c,(IntPtr)13,IntPtr.Zero,2,600,out result);
        Native.SendMessageTimeout(prog,0x052c,(IntPtr)13,(IntPtr)1,2,600,out result);
        View=Native.Find(prog,"SHELLDLL_DefView");
        Raised=View!=IntPtr.Zero && (Native.GetWindowLong(prog,-20)&0x200000)!=0;
        if(Raised) Host=prog;
        else {
            var owner=prog;
            if(View==IntPtr.Zero) {
                owner=IntPtr.Zero;
                while((owner=Native.FindWindowEx(IntPtr.Zero,owner,"WorkerW",null))!=IntPtr.Zero) {
                    View=Native.Find(owner,"SHELLDLL_DefView");
                    if(View!=IntPtr.Zero)break;
                }
            }
            if(owner!=IntPtr.Zero) Host=Native.FindWindowEx(IntPtr.Zero,owner,"WorkerW",null);
        }
        if(View==IntPtr.Zero || Host==IntPtr.Zero)throw new Exception("无法连接桌面图层，请检查资源管理器是否正常运行。");
        List=Native.Find(View,"SysListView32");
        var p=Area.Location; Native.ScreenToClient(Host,ref p);
        var cp=new CreateParams{Caption="雪笺 · 雪景层",Parent=Host,Style=0x44000000,
            ExStyle=0x08000000 | (Raised?0x80000:0), X=p.X,Y=p.Y,Width=Area.Width,Height=Area.Height};
        CreateHandle(cp);
        if((Raised && !Native.SetLayeredWindowAttributes(Handle,0,255,2)) ||
            !Native.SetWindowPos(Handle,Raised?View:IntPtr.Zero,p.X,p.Y,Area.Width,Area.Height,0x50)) {
            Dispose();throw new Exception("无法显示壁纸，请重新打开雪笺。");
        }
        Refresh();
    }
    public bool Healthy { get {return Handle!=IntPtr.Zero && Native.IsWindow(Handle) && Native.IsWindow(View) && Screen.PrimaryScreen.Bounds==Area;} }
    public bool Covered() {
        IntPtr h=Native.GetForegroundWindow(); Native.RECT r;
        return h!=Host && h!=View && h!=List && h!=Handle && Native.GetWindowRect(h,out r)
            && r.left<=Area.Left && r.top<=Area.Top && r.right>=Area.Right && r.bottom>=Screen.PrimaryScreen.WorkingArea.Bottom;
    }
    public void Refresh(){if(Handle!=IntPtr.Zero)Native.InvalidateRect(Handle,IntPtr.Zero,false);}
    protected override void WndProc(ref Message m) {
        if(m.Msg==0x14) {m.Result=(IntPtr)1;return;}
        if(m.Msg==0xf && Snow!=null) {
            Native.Paint ps; var dc=Native.BeginPaint(m.HWnd,out ps);
            try {
                var info=new Native.Info{size=40,width=Snow.W,height=-Snow.H,planes=1,bits=32};
                if(AddSnow!=null)AddSnow();
                Native.StretchDIBits(dc,0,0,Snow.W,Snow.H,0,0,Snow.W,Snow.H,Snow.Data,ref info,0,0xcc0020);
            } finally {Snow.RestoreFlakes();Native.EndPaint(m.HWnd,ref ps);}
            return;
        }
        base.WndProc(ref m);
    }
    public void Dispose(){if(Handle!=IntPtr.Zero)DestroyHandle();}
}

internal struct Stroke {
    public int Kind;
    public Point Point;
    public Stroke(int k,Point p){Kind=k;Point=p;}
}
// The hook has its own message loop. Only drag points starting on empty desktop
// snow are forwarded to the renderer. Shell controls and other programs pass through.
internal sealed class Input : IDisposable {
    readonly Wallpaper wall;
    readonly Thread thread;
    readonly ManualResetEvent ready=new ManualResetEvent(false);
    readonly Native.MouseProc callback;
    IntPtr hook;
    uint tid;
    bool held;
    IAccessible icons;
    public volatile bool Enabled=true;
    public volatile int Line;
    public readonly ConcurrentQueue<Stroke> Queue=new ConcurrentQueue<Stroke>();
    public Input(Wallpaper w) {
        wall=w; Line=w.Snow.SnowLine;callback=Mouse;
        thread=new Thread(Run){IsBackground=true};
        thread.SetApartmentState(ApartmentState.STA);thread.Start();ready.WaitOne();
        if(hook==IntPtr.Zero)throw new Exception("无法启用桌面书写。");
    }
    void Run() {
        tid=Native.GetCurrentThreadId();
        Guid id=typeof(IAccessible).GUID;
        if(wall.List!=IntPtr.Zero)Native.AccessibleObjectFromWindow(wall.List,0xfffffffc,ref id,out icons);
        hook=Native.SetWindowsHookEx(14,callback,Native.GetModuleHandle(null),0);
        ready.Set();
        if(hook==IntPtr.Zero)return;
        try {Application.Run();} finally {Native.UnhookWindowsHookEx(hook);}
    }
    public bool IsSnow(Point p) {
        if(!Enabled || !wall.Area.Contains(p) || !wall.Snow.WritableAt(new Point(p.X-wall.Area.X,p.Y-wall.Area.Y)))return false;
        IntPtr target=Native.WindowFromPoint(p);
        if(target==wall.List && target!=IntPtr.Zero) {
            if(icons==null)return false;
            object hit=icons.accHitTest(p.X,p.Y);
            return (hit is int && (int)hit==0);
        }
        return target==wall.Handle || target==wall.View || target==wall.Host;
    }
    IntPtr Mouse(int code,IntPtr w,IntPtr l) {
        int msg=w.ToInt32();
        if(code>=0 && (msg==0x201 || (held && (msg==0x200 || msg==0x202)))) {
            try {
                Point p=new Point(Marshal.ReadInt32(l),Marshal.ReadInt32(l,4));
                Point q=new Point(p.X-wall.Area.X,p.Y-wall.Area.Y);
                if(msg==0x201) {
                    held=false;
                    if(Native.GetAsyncKeyState(17)>=0 && Native.GetAsyncKeyState(18)>=0 &&
                       Native.GetAsyncKeyState(91)>=0 && Native.GetAsyncKeyState(92)>=0 && IsSnow(p)) {
                        held=true; Queue.Enqueue(new Stroke(Native.GetAsyncKeyState(16)<0?2:1,q));
                        return (IntPtr)1;
                    }
                } else if(msg==0x202) {
                    held=false;Queue.Enqueue(new Stroke(3,q));return (IntPtr)1;
                } else {
                    IntPtr target=Native.WindowFromPoint(p);
                    if(Enabled && wall.Area.Contains(p) && q.Y>=Line &&
                      (target==wall.List || target==wall.View || target==wall.Host || target==wall.Handle))
                        Queue.Enqueue(new Stroke(0,q));
                    else Queue.Enqueue(new Stroke(4,q));
                }
            } catch {held=false; Queue.Enqueue(new Stroke(3,Point.Empty));}
        }
        return Native.CallNextHookEx(hook,code,w,l);
    }
    public void Dispose(){
        Enabled=false; Native.PostThreadMessage(tid,0x12,IntPtr.Zero,IntPtr.Zero);thread.Join(700);ready.Dispose();
    }
}
}
