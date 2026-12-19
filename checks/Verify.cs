using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using System.Drawing.Imaging;
using System.IO;
namespace Xuedi {
class Verify {
    static void CheckPanel(Settings panel) {
        foreach(Control a in panel.Controls){
            if(!a.Visible)continue;
            if(!panel.ClientRectangle.Contains(a.Bounds))throw new Exception("Out of bounds: "+a.Text);
            foreach(Control b in panel.Controls) {
                if(a==b || !b.Visible)continue;
                if(a.Bounds.IntersectsWith(b.Bounds))throw new Exception("Overlapping controls: "+a.Text+" / "+b.Text);
            }
            int reserve=(a is Choice && ((Choice)a).Glyph!=null)?(int)(a.Font.Size*1.8):a is EffectSwitch?a.Height*3/2:0;
            if(a.Text.Length>0 && TextRenderer.MeasureText(a.Text,a.Font,new Size(4096,1024),TextFormatFlags.SingleLine|TextFormatFlags.NoPadding).Width>a.Width-reserve)
                throw new Exception("Text overflow: "+a.Text);
        }
    }
    static void CheckScaling(){
        using(var app=new App(new Preferences())){
            foreach(float scale in new[]{.85f,1f,1.25f,1.5f,2f}){
                using(var panel=new Settings(app,scale)){
                    panel.Show();panel.Refresh();CheckPanel(panel);
                    using(var bmp=new Bitmap(panel.Width,panel.Height)){
                        panel.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
                        bmp.Save("checks/tmp/preview-"+Math.Round(100*scale)+".png",ImageFormat.Png);
                    }
                    panel.Hide();
                }
            }
        }
        Console.WriteLine("Scale and overlap checks passed.");
    }
    static void CheckEffects(){
        using(var s=new Snow(1440,810,1))
        using(var comparison=new Bitmap(1080,470))
        using(var g=Graphics.FromImage(comparison)){
            s.Flush();
            if(s.EdgeAt(new Point(540,s.SnowLine))!=0 || s.EdgeAt(new Point(540,600))!=1)
                throw new Exception("Built-in edge failed");
            var mask=new byte[s.W*s.H];
            for(int x=0;x<s.W;x++)
                for(int y=226+x/26+(int)(7*Math.Sin(x/90.0));y<s.H;y++)mask[y*s.W+x]=255;
            s.SetMask(mask);s.Flush();
            int y0=0;while(mask[720+s.W*y0]==0)y0++;
            var near=new Point(720,y0+1);
            var far=new Point(720,y0+60);
            if(s.EdgeAt(near)>.01f || s.EdgeAt(far)!=1 || s.EdgeAt(new Point(720,y0+18))<.2f || s.EdgeAt(new Point(720,y0+18))>.65f)
                throw new Exception("Irregular fade failed");
            for(int mode=0;mode<2;mode++){
                bool on=mode==1;s.Effects(on,on);s.Clear();s.Flush();
                if((s.BrushScale(700)>s.BrushScale(260))!=on)throw new Exception("Perspective failed");
                var strokes=new[]{new Point(575,180),new Point(546,575),new Point(775,180),new Point(735,575),new Point(900,180)};
                s.Begin(strokes[0],51,false);
                foreach(Point pt in strokes)s.Move(pt);
                s.End();s.Flush();
                g.DrawImage(s.Surface,new Rectangle(mode*540,0,540,470),new Rectangle(450,150,540,470),GraphicsUnit.Pixel);
            }
            comparison.Save("checks/effects.png",ImageFormat.Png);
            s.Clear();s.Flush();
            int clean=s.Surface.GetPixel(720,y0).ToArgb();
            s.Begin(far,50,false);s.Move(new Point(720,y0));s.End();s.Flush();
            if(s.Surface.GetPixel(720,y0).ToArgb()!=clean)throw new Exception("Hard cut persisted");
            s.Effects(false,true);s.Flush();
            if(s.Surface.GetPixel(720,y0).ToArgb()==clean)throw new Exception("Toggle did not restore edge");
            s.Effects(true,false);s.Flush();
            if(s.Surface.GetPixel(720,y0).ToArgb()!=clean)throw new Exception("Edge settings linked");
        }
        Console.WriteLine("Smooth mask, live fade toggle, perspective and built-in edge OK.");
    }
    static void AnswerEditor(bool save) {
        var timer=new System.Windows.Forms.Timer{Interval=150};
        timer.Tick+=(s,e)=>{
            var dialog=Form.ActiveForm as ZoneEditor;
            if(dialog==null)foreach(Form f in Application.OpenForms)if(f is ZoneEditor)dialog=(ZoneEditor)f;
            if(dialog==null)return;
            timer.Stop();timer.Dispose();
            if(save){
                using(var preview=new Bitmap(dialog.Width,dialog.Height)){
                    dialog.DrawToBitmap(preview,new Rectangle(0,0,dialog.Width,dialog.Height));
                    preview.Save("checks/editor.png",ImageFormat.Png);
                }
                dialog.Result[0]=255;
            }
            dialog.DialogResult=save?DialogResult.OK:DialogResult.Cancel;
        };
        timer.Start();
    }
    [System.Runtime.InteropServices.DllImport("user32")] static extern void mouse_event(int flags,int dx,int dy,int data,IntPtr extra);
    static void Pump(int steps){for(int j=0;j<steps;j++){Application.DoEvents();Thread.Sleep(12);}}
    static void Heart(Snow s) {
        for(int i=0;i<=160;i++) {
            double t=i*Math.PI/80;
            int x=(int)(s.W*.60+14*16*Math.Pow(Math.Sin(t),3));
            int y=(int)(s.H*.59-11*(13*Math.Cos(t)-5*Math.Cos(2*t)-2*Math.Cos(3*t)-Math.Cos(4*t)));
            if(i==0)s.Begin(new Point(x,y),32,false);
            else s.Move(new Point(x,y));
        }
        s.End();s.Flush();
    }
    static void CheckArt(){
        using(var s=new Snow(1600,900,2)){
            s.Flush();
            var pos=new Placement(s,IntPtr.Zero);
            pos.Art=Artwork.Letters("初雪快乐","楷体",false);
            var plan=pos.Prepare(s);
            int clean=s.Surface.GetPixel(800,540).ToArgb();
            var n=plan.Draw(s,0,.4,null);
            plan.Draw(s,n,1,null);s.End();
            s.Surface.Save("checks/creation.png",ImageFormat.Png);
            Console.WriteLine("Text "+plan.Lines.Count+" paths / width "+plan.Width+" / distance "+plan.Length);
            s.Undo();s.Flush();
            if(clean!=s.Surface.GetPixel(800,540).ToArgb())throw new Exception("Undo error");
            for(int i=0;i<Motifs.Names.Length;i++){
                pos.Art=Motifs.Get(i);var m=pos.Prepare(s);
                if(m.Visible<10 || m.Outside!=0)throw new Exception("Bad motif "+i);
                m.Draw(s,0,1,null);s.CancelStroke();s.Flush();
            }
            using(var img=new Bitmap(320,240))
            using(var g=Graphics.FromImage(img)){
                for(int i=0;i<3;i++){
                    g.Clear(i==0?Color.White:i==1?Color.Black:Color.Transparent);
                    using(var pen=new Pen(i==0?Color.Black:Color.White,12)){
                        g.DrawLine(pen,35,30,35,210);
                        g.DrawLine(pen,285,30,285,210);
                    }
                    pos.Art=InkMap.Read(img).Extract(135,0,false);
                    if(pos.Art.Lines.Count!=2)throw new Exception("Unconnected lines "+pos.Art.Lines.Count);
                    var p=pos.Prepare(s);
                    Point a=p.Lines[0][0],b=p.Lines[1][0],mid=new Point((a.X+b.X)/2,a.Y);
                    Color l=s.Surface.GetPixel(a.X,a.Y),r=s.Surface.GetPixel(b.X,b.Y),center=s.Surface.GetPixel(mid.X,mid.Y);
                    p.Draw(s,0,1,null);s.End();
                    if(s.Surface.GetPixel(a.X,a.Y)==l || s.Surface.GetPixel(b.X,b.Y)==r || s.Surface.GetPixel(mid.X,mid.Y)!=center)
                        throw new Exception("Bad pen lift");
                    s.Undo();s.Flush();
                    if(s.Surface.GetPixel(a.X,a.Y)!=l || s.Surface.GetPixel(b.X,b.Y)!=r)throw new Exception("Group undo error");
                }
                g.Clear(Color.Transparent);g.FillEllipse(Brushes.Blue,50,20,196,196);
                if(InkMap.Read(img).Extract(135,0,true).Bounds.Width<180)throw new Exception("Outline failed");
            }
            // Uneven snow, scattered grains and a dark strip at the frame edge.
            using(var shot=new Bitmap(420,510)){
                var random=new Random(72);
                for(int y=0;y<shot.Height;y++)for(int x=0;x<shot.Width;x++){
                    int gray=218-y/12+random.Next(-29,30);
                    if(y>465+x/4 || random.Next(85)==0)gray=43;
                    shot.SetPixel(x,y,Color.FromArgb(gray,gray,gray));
                }
                using(var g=Graphics.FromImage(shot))
                using(var pen=new Pen(Color.FromArgb(42,42,42),13)){
                    g.DrawArc(pen,88,90,245,276,130,284);
                    g.DrawEllipse(pen,155,158,79,75);
                    g.FillEllipse(Brushes.Black,183,183,29,29);
                    for(int i=0;i<2000;i++)g.FillEllipse(Brushes.White,random.Next(420),random.Next(510),3,3);
                }
                var map=InkMap.Read(shot);
                if(!map.Textured)throw new Exception("Photo mode did not auto-enable");
                var cleaned=map.Extract(145,0,false);
                if(cleaned.Lines.Count<2 || cleaned.Lines.Count>32 || cleaned.Bounds.Width<220 ||
                    cleaned.Bounds.Height<200 || cleaned.Bounds.Bottom>400)
                    throw new Exception("Photograph smoothing failed "+cleaned.Bounds);
            }
            var vertical=Artwork.Letters("初雪快乐","楷体",true);
            if(vertical.Bounds.Height<vertical.Bounds.Width*3)throw new Exception("Vertical type failed");
            var multi=Artwork.Letters("初雪\n快乐","楷体",false);
            if(multi.Bounds.Height<multi.Bounds.Width*.8f)throw new Exception("Line break ignored");
            var mask=new byte[s.W*s.H];
            for(int y=400;y<840;y++)for(int x=400;x<1320;x++)mask[y*s.W+x]=255;
            s.SetMask(mask);s.Flush();
            var placement=new Placement(s,IntPtr.Zero){Art=multi,Angle=5,Zoom=85};
            if(placement.Prepare(s).Outside!=0)throw new Exception("Placement outside mask");
            placement.Center=new Point(400,600);
            var clipped=placement.Prepare(s);
            if(clipped.Outside==0 || clipped.Visible==0)throw new Exception("Mask warning failed");
            using(var draft=new Snow(s)){
                clipped.Draw(draft,0,1,null);
                bool changed=false;
                for(int y=400;y<840;y+=2)for(int x=0;x<800;x+=2){
                    if(s.Surface.GetPixel(x,y)==draft.Surface.GetPixel(x,y))continue;
                    if(x<400)throw new Exception("Image drew beyond mask");
                    changed=true;
                }
                if(!changed)throw new Exception("Missing preview");
            }
        }
        Console.WriteLine("Glyphs, artwork, dark/light/transparent lines, outline and group undo OK.");
    }
    static string Sample(){
        var file=Path.Combine(Path.GetTempPath(),"小猫线稿-"+Guid.NewGuid().ToString("N")+".png");
        using(var b=new Bitmap(460,395))
        using(var g=Graphics.FromImage(b))
        using(var pen=new Pen(Color.Black,9){StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round}){
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TranslateTransform(20,0);g.ScaleTransform(4.2f,4.2f);pen.Width=2.4f;
            foreach(var line in Motifs.Get(2).Lines)g.DrawLines(pen,line);
            b.Save(file,ImageFormat.Png);
        }
        return file;
    }
    static void CheckCreator(){
        using(var snow=new Snow(1600,900,2))
        using(var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)){
            snow.Flush();
            foreach(float u in new[]{.85f,1f,1.25f,1.5f,2f}){
                using(var f=new Creator(snow,IntPtr.Zero,icon,u)){
                    f.Show();Pump(15);
                    foreach(string cmd in new[]{"文字创作","图片创作","素材库"}){
                        Click(f,cmd);
                        if(cmd=="图片创作"){
                            string file=Sample();
                            try{f.Import(file);}finally{File.Delete(file);}
                            if(f.Result==null || f.Result.Visible<20)throw new Exception("File import failed");
                        }
                        Pump(13);
                        if(u==1){
                            using(var b=new Bitmap(f.Width,f.Height)){
                                f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
                                b.Save("checks/"+(cmd=="文字创作"?"creator":cmd=="图片创作"?"trace":"motifs")+".png");
                            }
                        }
                        CheckLayout(f);
                    }
                    if(u==1){
                        Click(f,"全屏预览");Pump(5);
                        if(f.ClientSize!=Screen.PrimaryScreen.Bounds.Size)throw new Exception("Fullscreen size");
                        Click(f,"返回编辑  Esc");Pump(4);CheckLayout(f);
                    }
                    foreach(Control ctrl in f.Controls)if(ctrl is ComboBox)((ComboBox)ctrl).SelectedIndex=4;
                    CheckLayout(f);if(f.Seconds!=15)throw new Exception("Invalid custom duration");
                    f.Hide();
                }
            }
            Console.WriteLine("Creator layout, tabs, fullscreen OK.");
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr GetActiveWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int GetClassName(IntPtr h,System.Text.StringBuilder text,int length);
    static void SendShortcut(App app,int command){
        IntPtr result;
        Native.SendMessageTimeout(app.ShortcutHandle,0x312,(IntPtr)command,IntPtr.Zero,0,1000,out result);
    }
    static void CheckShortcuts(App app,Settings panel){
        if(!panel.MinimizeBox || !panel.ShowInTaskbar)throw new Exception("Missing minimize button");
        panel.WindowState=FormWindowState.Minimized;Pump(5);
        if(!panel.Visible || panel.WindowState!=FormWindowState.Minimized)throw new Exception("Minimize failed");
        for(int i=Hotkeys.Undo;i<=Hotkeys.Save;i++)
            if(!app.ShortcutActive(i))throw new Exception("Shortcut unavailable: "+Hotkeys.Label(i));
        var snow=app.TestSurface;
        var pt=new Point(snow.W/2,snow.H*2/3);
        Color clean=snow.Surface.GetPixel(pt.X,pt.Y);
        snow.Begin(pt,35,false);snow.End();snow.Flush();
        Color mark=snow.Surface.GetPixel(pt.X,pt.Y);
        if(mark==clean)throw new Exception("Missing hotkey test mark");
        SendShortcut(app,Hotkeys.Clear);Pump(9);
        if(snow.Surface.GetPixel(pt.X,pt.Y)!=clean)throw new Exception("Hotkey clear failed");
        SendShortcut(app,Hotkeys.Undo);Pump(9);
        if(snow.Surface.GetPixel(pt.X,pt.Y)!=mark)throw new Exception("Hotkey undo clear failed");
        app.SetShortcuts(false);
        SendShortcut(app,Hotkeys.Undo);Pump(6);
        if(snow.Surface.GetPixel(pt.X,pt.Y)!=mark)throw new Exception("Disabled shortcut triggered");
        using(var reservation=new Hotkeys(i=>{})){
            reservation.Enable(true);app.SetShortcuts(true);
            if(!reservation.Active(Hotkeys.Undo) || app.ShortcutActive(Hotkeys.Undo))throw new Exception("Conflict handling failed");
        }
        app.SetShortcuts(false);app.SetShortcuts(true);
        panel.Hide();
        bool savedialog=false;
        using(var cancel=new System.Windows.Forms.Timer{Interval=150}){
            cancel.Tick+=(s,e)=>{
                var h=GetActiveWindow();var name=new System.Text.StringBuilder(80);
                GetClassName(h,name,name.Capacity);
                if(name.ToString()!="#32770")return;
                savedialog=true;cancel.Stop();
                SendShortcut(app,Hotkeys.Undo);
                IntPtr unused;
                Native.SendMessageTimeout(h,0x10,IntPtr.Zero,IntPtr.Zero,0,1000,out unused);
            };
            cancel.Start();SendShortcut(app,Hotkeys.Save);Pump(12);
        }
        if(!savedialog || snow.Surface.GetPixel(pt.X,pt.Y)!=mark)throw new Exception("Save dialog shortcut failed");
        SendShortcut(app,Hotkeys.Undo);Pump(10);
        if(snow.Surface.GetPixel(pt.X,pt.Y)!=clean || panel.Visible)throw new Exception("Hidden undo failed");
        panel.Show();panel.WindowState=FormWindowState.Minimized;Pump(5);app.ShowPanel();Pump(5);
        if(panel.WindowState!=FormWindowState.Normal || !panel.Visible)throw new Exception("Restore failed");
        Console.WriteLine("Taskbar minimize/restore, hotkey registration, conflicts, clear/undo, save and disabled state OK.");
    }
    static void CheckWorkflow(App app){
        var snow=app.TestSurface;
        var p=new Point(snow.W/2,snow.H*2/3);
        snow.Begin(p,30,false);snow.End();snow.Flush();
        var clean=snow.Surface.GetPixel(p.X,p.Y);
        int stage=0,ticks=0;
        using(var timer=new System.Windows.Forms.Timer{Interval=150}){
            timer.Tick+=(sender,e)=>{
                ticks++;
                Creator creator=null;Playback play=null;
                foreach(Form f in Application.OpenForms)if(f.Visible){
                    if(f is Creator)creator=(Creator)f;
                    if(f is Playback)play=(Playback)f;
                }
                if(ticks>60)throw new Exception("Creator stalled at "+stage);
                if(stage==0 && creator!=null){
                    Click(creator,"素材库");Click(creator,"小猫");
                    stage++;Click(creator,"开始绘制");return;
                }
                if(stage==1 && play!=null && ticks>=5){
                    stage++;play.DialogResult=DialogResult.Cancel;return;
                }
                if(stage==2 && creator!=null){
                    if(snow.Surface.GetPixel(p.X,p.Y)!=clean)throw new Exception("Cancellation lost stroke");
                    foreach(Control ctrl in creator.Controls){
                        if(ctrl is ComboBox)((ComboBox)ctrl).SelectedIndex=4;
                        if(ctrl is NumericUpDown)((NumericUpDown)ctrl).Value=1;
                    }
                    stage++;Click(creator,"开始绘制");return;
                }
                if(stage==3 && play!=null)stage++;
            };
            timer.Start();app.CreateArt();timer.Stop();
        }
        if(stage!=4)throw new Exception("Workflow failed "+stage);
        app.Undo();
        if(snow.Surface.GetPixel(p.X,p.Y)!=clean)throw new Exception("Drawing undo lost earlier stroke");
        app.Undo();
        if(snow.Surface.GetPixel(p.X,p.Y)==clean)throw new Exception("Extra undo record");
        app.ShowPanel();Pump(3);
        Console.WriteLine("Live creator, cancel, custom playback, grouped undo and prior marks OK.");
    }
    static void Click(Form f,string name){
        foreach(Control c in f.Controls){
            if(c is Button && c.Text==name){((Button)c).PerformClick();return;}
            if(c is Panel)foreach(Control b in c.Controls)if(b is Button && b.Text==name){((Button)b).PerformClick();return;}
        }
        throw new Exception("Missing button "+name);
    }
    static void CheckLayout(Control panel){
        foreach(Control c in panel.Controls){
            if(!c.Visible)continue;
            if(!panel.ClientRectangle.Contains(c.Bounds))throw new Exception("Bounds "+c.Text+" "+c.Bounds+" in "+panel.ClientRectangle);
            foreach(Control b in panel.Controls)if(b!=c && b.Visible && b.Bounds.IntersectsWith(c.Bounds))
                throw new Exception("Overlap "+b.Text+" and "+c.Text);
            if(c is Panel)CheckLayout(c);
            if(c is Label || c is Choice || c is EffectSwitch){
                int extra=c is Choice && ((Choice)c).Glyph!=null?(int)(c.Font.Size*1.8):c is EffectSwitch?c.Height*3/2:0;
                foreach(string line in c.Text.Split('\n'))
                    if(TextRenderer.MeasureText(line,c.Font,new Size(4096,1024),TextFormatFlags.SingleLine|TextFormatFlags.NoPadding).Width>c.Width-extra)
                        throw new Exception("Overflow "+line);
            }
        }
    }
    static void CheckPhoto(string file){
        using(var snow=new Snow(1600,900,2))
        using(var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)){
            snow.Flush();
            var ink=InkMap.Open(file);
            foreach(int level in new[]{95,120,145,160,175}){
                try {
                    Artwork a=ink.Extract(level,0,false);
                    Console.WriteLine("{0} {1} paths, {2}, width {3}",level,a.Lines.Count,a.Bounds,a.Nib);
                } catch(InvalidDataException ex){Console.WriteLine("{0} {1}",level,ex.Message);}
            }
            using(var f=new Creator(snow,IntPtr.Zero,icon,1)){
                f.Show();f.Import(file);Pump(22);
                using(var b=new Bitmap(f.Width,f.Height)){
                    f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
                    b.Save("checks/photo-preview.png",ImageFormat.Png);
                }
                if(f.Result==null || f.Result.Visible==0)throw new Exception("No preview");
                CheckLayout(f);
                int next=0;
                for(int i=1;i<=16;i++)next=f.Result.Draw(snow,next,i/16.0,null);
                snow.End();
                snow.Surface.Save("checks/photo-result.png",ImageFormat.Png);
                snow.Undo();snow.Flush();
            }
        }
    }
    [STAThread] public static void Main(string[] args) {
        Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
        Application.EnableVisualStyles();
        if(args.Length==2 && args[0]=="--photo"){
            try{CheckPhoto(args[1]);}catch(Exception ex){Console.WriteLine(ex.Message);Environment.ExitCode=1;}
            return;
        }
        if(Array.IndexOf(args,"--creator")>=0){
            try{CheckCreator();}catch(Exception ex){Console.WriteLine(ex.Message);Environment.ExitCode=1;}
            return;
        }
        if(Array.IndexOf(args,"--scaling")>=0){
            Preferences.Folder=Path.Combine(Path.GetTempPath(),"XueJianLayout-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory("checks/tmp");CheckScaling();return;
        }
        try{CheckArt();}catch(Exception ex){Console.WriteLine(ex.Message);Environment.ExitCode=1;return;}
        if(Array.IndexOf(args,"--art")>=0)return;
        CheckEffects();
        if(Array.IndexOf(args,"--effects")>=0)return;
        Preferences.Folder=Path.Combine(Path.GetTempPath(),"XueJianTest-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Preferences.Folder);
        string jpg=Path.Combine(Preferences.Folder,"测试 图片.jpg");
        string bmp=Path.Combine(Preferences.Folder,"test.bmp");
        using(var image=new Bitmap("assets/forest.png")){
            image.Save(jpg,ImageFormat.Jpeg);
            image.Save(bmp,ImageFormat.Bmp);
        }
        Scenes.Import(bmp);
        File.Delete(bmp);
        Scenes.Import(jpg);
        File.Delete(jpg);
        var pref=new Preferences{Scene=Scenes.Custom,Writable=44};
        pref.Save();
        if(Preferences.Load().Writable!=44 || Preferences.Load().Scene!=Scenes.Custom)throw new Exception("Preferences lost");
        bool rejected=false;
        try {Scenes.Import("build.ps1");} catch{rejected=true;}
        if(!rejected)throw new Exception("Invalid image accepted");
        using(var test=new Snow(800,450,Scenes.Custom)){
            test.SetWritable(44);test.Flush();
            if(test.SnowLine!=252)throw new Exception("Bad snow line");
            var p=new Point(360,320);var clean=test.Surface.GetPixel(p.X,p.Y);
            test.Begin(p,30,false);test.End();test.Flush();
            if(test.Surface.GetPixel(p.X,p.Y)==clean)throw new Exception("Custom image brush failed");
            test.SetWritable(10);test.Flush();
            if(test.Surface.GetPixel(p.X,p.Y)!=clean)throw new Exception("Snow line mask failed");
            var area=new byte[800*450];
            Zone.Stroke(area,800,450,new Point(10,320),new Point(750,320),60,true);
            Zone.Stroke(area,800,450,new Point(360,250),new Point(360,400),7,false);
            test.Clear();test.SetMask(area);test.Flush();
            var left=test.Surface.GetPixel(100,320);var right=test.Surface.GetPixel(700,320);
            test.Begin(new Point(20,320),76,false);test.Move(new Point(730,320));test.End();test.Flush();
            if(test.WritableAt(p)||test.Surface.GetPixel(360,320)!=clean ||
               test.Surface.GetPixel(100,320)==left || test.Surface.GetPixel(700,320)==right)throw new Exception("Masked stroke failed");
            Zone.Save(area,800,450);
            if(Zone.Load(1600,900)[640*1600+720]!=0 || Zone.Load(1600,900)[640*1600+200]!=255)
                throw new Exception("Zone scaling failed");
        }
        Scenes.RemovePhoto();
        if(Preferences.Load().Scene!=0)throw new Exception("Missing image fallback failed");
        new Preferences().Save();
        Console.WriteLine("Import, file release, failed replacement, persisted scene, masking and fallback OK.");
        using(var s=new Snow(1600,900,0)) {
            s.Flush();
            int clean=s.Surface.GetPixel(960,476).ToArgb();
            Heart(s);
            int mark=s.Surface.GetPixel(960,476).ToArgb();
            if(mark==clean)throw new Exception("No ink");
            s.Surface.Save("checks/heart.png",ImageFormat.Png);
            s.Clear();s.Flush();s.Undo();s.Flush();
            if(s.Surface.GetPixel(960,476).ToArgb()!=mark)throw new Exception("Undo failed");
            s.Settle(100);s.Flush();
            if(s.Surface.GetPixel(960,476).ToArgb()!=clean)throw new Exception("Fade failed");
            for(int n=1;n<4;n++){s.Change(n);s.Flush();}
            Console.WriteLine("Brush, undo, snowfall, scene switch OK.");
        }
        var b=Screen.PrimaryScreen.Bounds;
        using(var s=new Snow(b.Width,b.Height,0))
        using(var w=new Wallpaper(s))
        using(var input=new Input(w)) {
            s.Flush();w.Refresh();
            Console.WriteLine("Host "+w.Host+" view "+w.View+" list "+w.List+" wallpaper "+w.Handle+" raised "+w.Raised+" prev "+Native.GetWindow(w.Handle,3)+" next "+Native.GetWindow(w.Handle,2));
            for(int i=0;i<25;i++) { Application.DoEvents();Thread.Sleep(25); }
            int blank=0,icon=0,app=0;
            Point test=Point.Empty;
            for(int y=s.SnowLine+5;y<b.Height-50;y+=70)for(int x=25;x<b.Width;x+=78) {
                Point p=new Point(x,y);
                if(Native.WindowFromPoint(p)!=w.List){app++;continue;}
                if(input.IsSnow(p)){blank++;test=p;}else icon++;
            }
            Console.WriteLine("Hit testing: "+blank+" blank, "+icon+" protected, "+app+" other.");
            if(blank>0) {
                using(var buffer=new Bitmap(1,1))using(var g=Graphics.FromImage(buffer)){
                    g.CopyFromScreen(test,Point.Empty,new Size(1,1));
                    Console.WriteLine("Visible "+buffer.GetPixel(0,0)+" expected "+s.Surface.GetPixel(test.X,test.Y));
                }
                if(Array.IndexOf(args,"--drag")>=0 && Control.MouseButtons==MouseButtons.None && Control.ModifierKeys==Keys.None){
                    Point original=Cursor.Position;
                    Point a=new Point(test.X-32,test.Y-20);
                    if(input.IsSnow(a) && input.IsSnow(test)){
                        Cursor.Position=a;Pump(3);
                        if(Cursor.Position==a && input.IsSnow(a)){
                            mouse_event(2,0,0,0,IntPtr.Zero);
                            try { Pump(3);mouse_event(0x8001,(int)((test.X+.5)*65536/b.Width),(int)((test.Y+.5)*65536/b.Height),0,IntPtr.Zero);Pump(3); }
                            finally {mouse_event(4,0,0,0,IntPtr.Zero);}
                            Pump(3);
                            if(Cursor.Position==test)Cursor.Position=original;
                            Console.Write("Actual desktop drag events: ");
                            foreach(Stroke ev in input.Queue)Console.Write(ev.Kind+" ");
                            Console.WriteLine();
                        }
                    }
                }
            }
        }
        using(var sig=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var app=new App(sig)){
            app.ShowPanel(); Pump(10);
            var p=Application.OpenForms[0];
            CheckShortcuts(app,(Settings)p);
            CheckWorkflow(app);
            CheckPanel((Settings)p);
            using(var preview=new Bitmap(p.Width,p.Height)){
                p.DrawToBitmap(preview,new Rectangle(0,0,p.Width,p.Height));
                preview.Save("checks/settings.png",ImageFormat.Png);
                AnswerEditor(true);((Settings)p).Import("assets/night.png");Pump(4);
                CheckPanel((Settings)p);
                if(app.Pref.Scene!=Scenes.Custom)throw new Exception("PNG failed");
                if(app.DetectionFailed || app.AreaPercent<55 || app.AreaPercent>89 || app.CurrentZone[0]!=255)
                    throw new Exception("Local AI or manual adjustment failed");
                Console.WriteLine("AI coverage: "+app.AreaPercent+"%");
                AnswerEditor(false);((Settings)p).Import("assets/sun.png");
                if(Zone.Load(b.Width,b.Height)[0]!=255)throw new Exception("Cancelled replacement changed original");
                p.DrawToBitmap(preview,new Rectangle(0,0,p.Width,p.Height));
                preview.Save("checks/custom.png",ImageFormat.Png);
                app.Scene(1);app.Scene(Scenes.Custom);
                foreach(Control c in p.Controls)if(c is EffectSwitch)((EffectSwitch)c).Checked=false;
                if(app.Pref.SoftEdge || app.Pref.Perspective)throw new Exception("Switch binding failed");
            }
            p.Hide();Pump(20);app.ExitThread();
        }
        if(Preferences.Load().Scene!=Scenes.Custom)throw new Exception("Reopening custom scene failed");
        using(var sig=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var reopened=new App(sig)){
            if(reopened.Pref.Scene!=Scenes.Custom || reopened.CurrentZone[0]!=255)throw new Exception("Failed to restore custom photo and corrections");
            if(reopened.Pref.SoftEdge || reopened.Pref.Perspective || reopened.Pref.Shortcuts)throw new Exception("Effects or shortcuts not saved");
            reopened.RemovePhoto();if(reopened.Pref.Scene!=0 || Scenes.HasPhoto)throw new Exception("Removal failed");
            reopened.ExitThread();
        }
        File.Delete(Path.Combine(Preferences.Folder,"settings.txt"));
        Directory.Delete(Preferences.Folder);
        Console.WriteLine("Settings, restart and remove OK.");
    }
}
}

