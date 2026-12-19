using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using System.Collections.Generic;

namespace Xuedi {
internal class Preferences {
    public int Scene=0, Width=36, Flakes=32, Cover=0, Writable=70;
    public bool Write=true, SoftEdge=true, Perspective=true, Shortcuts=true;
    public static readonly string[] Durations={"一直保留","约 15 秒","约 1 分钟","约 5 分钟","约 30 分钟"};
    public static readonly int[] Seconds={0,15,60,300,1800};
    internal static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"XueJian");
    static string FileName {get{return Path.Combine(Folder,"settings.txt");}}
    public static Preferences Load() {
        try {
            var fields=File.ReadAllLines(FileName);
            Func<int,int,int,int> read=(i,min,max)=>Math.Max(min,Math.Min(max,int.Parse(fields[i])));
            var pref=new Preferences{Scene=read(0,0,Scenes.Custom),Width=read(1,10,76),Flakes=read(2,0,100),Cover=read(3,0,4),Write=fields[4]=="1"};
            int area;
            if(fields.Length>5 && int.TryParse(fields[5],out area))pref.Writable=Math.Max(10,Math.Min(100,area));
            pref.SoftEdge=fields.Length<7 || fields[6]!="0";
            pref.Perspective=fields.Length<8 || fields[7]!="0";
            pref.Shortcuts=fields.Length<9 || fields[8]!="0";
            if(pref.Scene==Scenes.Custom && !Scenes.HasPhoto)pref.Scene=0;
            return pref;
        } catch{return new Preferences();}
    }
    public void Save() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            File.WriteAllLines(FileName,new[]{Scene.ToString(),Width.ToString(),Flakes.ToString(),Cover.ToString(),Write?"1":"0",Writable.ToString(),SoftEdge?"1":"0",Perspective?"1":"0",Shortcuts?"1":"0"});
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
}

internal sealed class Weather {
    struct Particle {public float x,y,z,phase,life,vx,vy,opacity;}
    readonly Particle[] flakes=new Particle[650],powder=new Particle[180];
    readonly Random random=new Random(977);
    readonly Snow snow;
    int cursor;
    float R(){return (float)random.NextDouble();}
    public Weather(Snow s) {
        snow=s;
        for(int i=0;i<flakes.Length;i++)flakes[i]=new Particle{x=R()*s.W,y=R()*s.H,z=R(),phase=R()*6.28f};
    }
    public void Scatter(Point p,int diameter) {
        float fade=snow.EdgeAt(p),scale=snow.BrushScale(p.Y),width=diameter*scale;
        if(fade<=.02f)return;
        for(int n=0;n<4*fade;n++) {
            float k=(R()-.5f)*width;
            powder[cursor]=new Particle{x=p.X+k,y=p.Y+(R()-.5f)*width*.5f,z=R()*scale,life=.2f+R()*.24f,vx=k*3,vy=(-24-R()*90)*scale,opacity=fade};
            cursor=(cursor+1)%powder.Length;
        }
    }
    public bool Tick(float dt,float time,int density) {
        for(int i=0;i<density*6;i++) {
            var a=flakes[i];
            a.y+=dt*(22+a.z*77);
            a.x+=dt*(12+8*a.z+20*(float)Math.Sin(time*.71+a.phase)+11*(float)Math.Sin(.28*time));
            if(a.y>snow.H+6){a.y=-6;a.x=R()*snow.W;}
            if(a.x>snow.W+6)a.x=-6;
            if(a.x< -6)a.x=snow.W+6;
            flakes[i]=a;
        }
        bool active=density>0;
        for(int i=0;i<powder.Length;i++) {
            var a=powder[i];if(a.life<=0)continue;
            active=true;a.life-=dt;a.vy+=dt*540;a.x+=dt*a.vx;a.y+=dt*a.vy;powder[i]=a;
        }
        return active;
    }
    public void Draw(int density) {
        for(int i=0;i<density*6;i++){
            var a=flakes[i];snow.Flake(a.x,a.y,1.3f+4.5f*a.z*a.z,.46f+.38f*a.z);
        }
        foreach(var a in powder)if(a.life>0)snow.Flake(a.x,a.y,1.3f+a.z*2.2f,Math.Min(1,a.life*6)*a.opacity);
    }
}

internal class App : ApplicationContext {
    public readonly Preferences Pref=Preferences.Load();
    public readonly Icon Logo=Native.AppIcon(SystemInformation.IconSize.Width);
    readonly Icon trayIcon;
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly NotifyIcon tray;
    readonly Hotkeys hotkeys;
    readonly ToolStripMenuItem[] commands=new ToolStripMenuItem[3];
    readonly EventWaitHandle open;
    readonly Stopwatch watch=Stopwatch.StartNew();
    Snow snow;
    Wallpaper wall;
    Input input;
    Weather weather;
    Settings panel;
    ToolStripMenuItem writing;
    ToolStripItem custom;
    bool photoUnavailable;
    public int AreaPercent {get;private set;}
    public bool DetectionFailed {get;private set;}
    internal byte[] CurrentZone {get{return snow.Mask;}}
    bool reviewing,exporting;
    double lastFrame,lastCheck,lastFill,lastSave;
    bool covered,changed,drawing,smooth,skip,previous;
#if VERIFY
    internal App(Preferences preview){Pref=preview;}
    internal Snow TestSurface {get{return snow;}}
    internal IntPtr ShortcutHandle {get{return hotkeys.Handle;}}
#endif
    public App(EventWaitHandle signal) {
        open=signal;
        Connect();
        var menu=new ContextMenuStrip();
        menu.Font=new Font("Microsoft YaHei UI",10);
        menu.Items.Add("雪笺设置",null,(s,e)=>ShowPanel());
        menu.Items.Add("雪地创作…",null,(s,e)=>CreateArt());
        writing=new ToolStripMenuItem("允许桌面书写",null,(s,e)=>SetWriting(!Pref.Write));
        writing.Checked=Pref.Write;menu.Items.Add(writing);
        var switcher=new ToolStripMenuItem("切换雪景");
        for(int n=0;n<Scenes.Custom;n++){int k=n;switcher.DropDownItems.Add(Scenes.Titles[k],null,(s,e)=>Scene(k));}
        custom=switcher.DropDownItems.Add(Scenes.Titles[Scenes.Custom],null,(s,e)=>Scene(Scenes.Custom));
        custom.Visible=Scenes.HasPhoto;
        switcher.DropDownItems.Add("选择本地图片…",null,(s,e)=>{if(!reviewing){ShowPanel();panel.PickPhoto();}});
        menu.Items.Add(switcher);
        menu.Items.Add(new ToolStripSeparator());
        commands[0]=new ToolStripMenuItem("撤销上一笔",null,(s,e)=>Undo());
        commands[1]=new ToolStripMenuItem("清空雪面",null,(s,e)=>Clear());
        commands[2]=new ToolStripMenuItem("保存图片…",null,(s,e)=>Export());
        menu.Items.AddRange(commands);
        hotkeys=new Hotkeys(QueueShortcut);
        ConfigureHotkeys();
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出并恢复壁纸",null,(s,e)=>ExitThread());
        trayIcon=Native.AppIcon(SystemInformation.SmallIconSize.Width);
        tray=new NotifyIcon{Icon=trayIcon,Text="雪笺 · 单击打开设置",ContextMenuStrip=menu,Visible=true};
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)ShowPanel();};
        tray.BalloonTipClicked+=(s,e)=>ShowPanel();
        if(photoUnavailable)tray.ShowBalloonTip(4500,"已切换到黄昏雪境","自定义图片无法读取，请在设置里重新导入。",ToolTipIcon.Warning);
        else if(DetectionFailed)tray.ShowBalloonTip(4500,"本地识别不可用","请在设置中手动编辑雪地范围，或检查 AI 文件夹。",ToolTipIcon.Warning);
        else tray.ShowBalloonTip(4200,"雪笺已铺好新雪",Pref.Write?"左键拖动写字，按住 Shift 拖动抚平。单击托盘中的雪笺图标打开设置。":"书写已暂停，单击托盘中的雪笺图标可开启。",ToolTipIcon.None);
        timer.Interval=16;timer.Tick+=Tick;timer.Start();
    }
    void Connect() {
        if(input!=null)input.Dispose();
        if(wall!=null)wall.Dispose();
        Rectangle r=Screen.PrimaryScreen.Bounds;
        if(snow==null || r.Width!=snow.W || r.Height!=snow.H) {
            if(snow!=null)snow.Dispose();
            try {snow=new Snow(r.Width,r.Height,Pref.Scene);}
            catch {
                if(Pref.Scene!=Scenes.Custom)throw;
                photoUnavailable=true;Pref.Scene=0;
                snow=new Snow(r.Width,r.Height,0);
            }
            snow.SetWritable(Pref.Writable);
            snow.Effects(Pref.SoftEdge,Pref.Perspective);
            if(Pref.Scene==Scenes.Custom)RestoreZone();
            weather=new Weather(snow);
        }
        snow.End();snow.Flush();
        wall=new Wallpaper(snow);
        wall.AddSnow=()=>weather.Draw(Pref.Flakes);
        input=new Input(wall){Enabled=Pref.Write};
        drawing=false;
    }
    public void ShowPanel(){
        if(reviewing)return;
        if(panel==null || panel.IsDisposed)panel=new Settings(this);
        panel.Sync();panel.Show();panel.WindowState=FormWindowState.Normal;panel.Activate();panel.BringToFront();
    }
    void ConfigureHotkeys(){
        hotkeys.Enable(Pref.Shortcuts);
        for(int i=0;i<commands.Length;i++){
            int command=Hotkeys.Undo+i;
            commands[i].ShortcutKeyDisplayString=hotkeys.Active(command)?Hotkeys.Label(command):"";
        }
    }
    public bool ShortcutActive(int command){return hotkeys==null?Pref.Shortcuts:hotkeys.Active(command);}
    public void SetShortcuts(bool enabled){
        Pref.Shortcuts=enabled;ConfigureHotkeys();Update();
    }
    bool Busy {get{return reviewing || exporting || (panel!=null && panel.Visible && !panel.Enabled);}}
    void QueueShortcut(int command){
        // Process shortcuts in order with the mouse events, even immediately after pen-up.
        if(!Busy)input.Queue.Enqueue(new Stroke(command,Point.Empty));
    }
    public void SetWriting(bool enabled){
        Pref.Write=enabled;input.Enabled=enabled;writing.Checked=enabled;Update();
    }
    public void SetEffects(bool soften,bool depth){
        Pref.SoftEdge=soften;Pref.Perspective=depth;
        snow.Effects(soften,depth);snow.Flush();Update();
    }
    public void Update(){
        changed=true;lastSave=watch.Elapsed.TotalSeconds;
        if(panel!=null && panel.Visible)panel.Sync();
        wall.Refresh();
    }
    void RestoreZone(){
        var area=Zone.Load(snow.W,snow.H);
        DetectionFailed=false;
        if(area==null){
            try {
                using(var image=Scenes.Load(Scenes.Custom,snow.W,snow.H))
                    area=LocalAI.Detect(image);
                Zone.Save(area,snow.W,snow.H);
            } catch {DetectionFailed=true;if(area==null)area=new byte[snow.W*snow.H];}
        }
        snow.SetMask(area);AreaPercent=Zone.Percent(area);
    }
    byte[] Review(string file,byte[] original){
        using(var image=Scenes.Preview(file,snow.W,snow.H)){
            bool failed=DetectionFailed && original!=null;
            if(original==null){
                try{original=LocalAI.Detect(image);}
                catch {failed=true;original=new byte[snow.W*snow.H];}
            }
            using(var editor=new ZoneEditor(image,original,Logo,failed)){
                reviewing=true;
                try {if(editor.ShowDialog(panel)!=DialogResult.OK)return null;}
                finally {reviewing=false;}
                if(image.Size!=new Size(snow.W,snow.H))throw new IOException("屏幕分辨率发生变化，请重试。");
                return editor.Result;
            }
        }
    }
    public void EditZone(){
        if(Pref.Scene!=Scenes.Custom)return;
        try {
            var data=Review(Scenes.PhotoPath,snow.Mask);if(data==null)return;
            Zone.Save(data,snow.W,snow.H);
            DetectionFailed=false;snow.SetMask(data);AreaPercent=Zone.Percent(data);snow.Flush();Update();
        } catch(Exception e){MessageBox.Show(panel,"无法保存雪地范围。"+e.Message,"雪笺");}
    }
    public void Scene(int k) {
        if(reviewing || Pref.Scene==k)return;
        try {ApplyScene(k);}
        catch {
            if(k!=Scenes.Custom)throw;
            ShowPanel();panel.PickPhoto();
        }
    }
    void ApplyScene(int k) {
        snow.Change(k);
        if(k==Scenes.Custom)RestoreZone();
        snow.Flush();Pref.Scene=k;input.Line=snow.SnowLine;Update();
    }
    public void ImportPhoto(string path) {
        byte[] area=null;
        if(!Scenes.Import(path,file=>{area=Review(file,null);return area!=null;}))return;
        Zone.Save(area,snow.W,snow.H);
        custom.Visible=true;
        ApplyScene(Scenes.Custom);
        Pref.Save();
    }
    public void RemovePhoto() {
        Scenes.RemovePhoto();
        custom.Visible=false;
        if(Pref.Scene==Scenes.Custom)ApplyScene(0);
        Pref.Save();
    }
    public void CreateArt(){
        if(reviewing)return;
        bool restore=panel!=null && panel.Visible && panel.WindowState!=FormWindowState.Minimized,applied=false;
        timer.Stop();reviewing=true;input.Enabled=false;tray.ContextMenuStrip.Enabled=false;
        drawing=false;snow.End();snow.Flush();
        if(restore)panel.Hide();
        try {
            using(var dialog=new Creator(snow,wall.List,Logo)){
                while(dialog.ShowDialog()==DialogResult.OK){
                    if(!wall.Healthy){MessageBox.Show("桌面已变化，请重新打开雪地创作。","雪笺");break;}
                    if(dialog.Seconds==0)dialog.Result.Draw(snow,0,1,null);
                    else using(var playback=new Playback(snow,dialog.Result,dialog.Seconds,Pref.Flakes)){
                        if(playback.ShowDialog()!=DialogResult.OK){
                            snow.CancelStroke();snow.Flush();wall.Refresh();
                            if(!wall.Healthy)break;
                            continue;
                        }
                    }
                    snow.End();applied=true;break;
                }
            }
        }catch(Exception ex){
            snow.CancelStroke();snow.Flush();
            MessageBox.Show("未能完成绘制。"+ex.Message,"雪笺");
        }finally{
            Stroke ignored;while(input.Queue.TryDequeue(out ignored)){}
            reviewing=false;input.Enabled=Pref.Write;tray.ContextMenuStrip.Enabled=true;
            lastFill=watch.Elapsed.TotalSeconds;wall.Refresh();timer.Start();
            if(!applied && restore)ShowPanel();
        }
    }
    public void Undo(){snow.Undo();snow.Flush();wall.Refresh();}
    public void Clear(){snow.Clear();snow.Flush();wall.Refresh();}
    public void Export() {
        if(exporting)return;
        using(var dlg=new SaveFileDialog{Filter="PNG 图片|*.png",FileName="雪笺-"+Scenes.Titles[Pref.Scene]+DateTime.Now.ToString("-yyyyMMdd-HHmmss")+".png",DefaultExt="png",AddExtension=true}) {
            exporting=true;
            try {if(dlg.ShowDialog()!=DialogResult.OK)return;}
            finally {exporting=false;}
            try {
                snow.Flush();weather.Draw(Pref.Flakes);
                try {snow.Surface.Save(dlg.FileName,ImageFormat.Png);}
                finally {snow.RestoreFlakes();}
            } catch(Exception ex){MessageBox.Show("图片保存失败。"+ex.Message,"雪笺");}
        }
    }
    void Tick(object sender,EventArgs args) {
        double t=watch.Elapsed.TotalSeconds;
        if(open.WaitOne(0))ShowPanel();
        if(changed && t-lastSave>.45) {Pref.Save();changed=false;}
        if(t-lastCheck>.7) {
            lastCheck=t;
            if(!wall.Healthy) {
                try{Connect();}catch(Exception e){timer.Stop();MessageBox.Show(e.Message,"雪笺");ExitThread();return;}
            }
            covered=wall.Covered();
        }
        bool paint=false;
        Stroke s;
        while(input.Queue.TryDequeue(out s)) {
            if(s.Kind>=Hotkeys.Undo && s.Kind<=Hotkeys.Save){
                if(Busy || !hotkeys.Active(s.Kind))continue;
                snow.End();drawing=false;
                if(s.Kind==Hotkeys.Undo)Undo();
                else if(s.Kind==Hotkeys.Clear)Clear();
                else {Export();return;}
                continue;
            }
            if(s.Kind==3){snow.End();drawing=false;continue;}
            if(s.Kind==4){if(drawing){snow.End();skip=true;}continue;}
            if(s.Kind==1||s.Kind==2){drawing=true;skip=true;smooth=s.Kind==2;}
            if(!drawing)continue;
            if(skip){snow.Begin(s.Point,Pref.Width,smooth);skip=false;}
            else snow.Move(s.Point);
            if(!smooth && snow.WritableAt(s.Point))weather.Scatter(s.Point,Pref.Width);
            paint=true;
        }
        if(t-lastFill>.35 && !drawing) {
            if(Pref.Cover!=0)snow.Settle((float)((t-lastFill)*Pref.Width*.4/Preferences.Seconds[Pref.Cover]));
            lastFill=t;
        } else if(drawing)lastFill=t;
        if(!covered && (paint || t-lastFrame>=.025)) {
            bool active=weather.Tick((float)Math.Min(.075,t-lastFrame),(float)t,Pref.Flakes);
            paint|=active||previous;previous=active;lastFrame=t;
        }
        if(!snow.Flush().IsEmpty || paint)wall.Refresh();
        int interval=drawing?15:covered?180:Pref.Flakes==0&&!previous?40:28;
        if(timer.Interval!=interval)timer.Interval=interval;
    }
    protected override void ExitThreadCore() {
        timer.Stop();hotkeys.Dispose();Pref.Save();tray.Visible=false;tray.Dispose();trayIcon.Dispose();
        if(panel!=null)panel.Dispose();
        input.Dispose();wall.Dispose();snow.Dispose();Logo.Dispose();
        base.ExitThreadCore();
    }
}
internal static class Program {
    [STAThread] static void Main() {
        bool first;
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\XueJian.Show.83a77c",out first)) {
            if(!first){signal.Set();return;}
            Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            try {using(var app=new App(signal))Application.Run(app);}
            catch(Exception e){MessageBox.Show("雪笺未能继续运行。"+Environment.NewLine+e.Message,"雪笺",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
    }
}
}
