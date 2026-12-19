using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Xuedi {
internal static class Skin {
    public static readonly Color Page=Color.FromArgb(241,246,251),Ink=Color.FromArgb(26,48,76),
        Muted=Color.FromArgb(86,108,131),Line=Color.FromArgb(215,226,238),Tint=Color.FromArgb(231,243,255);
    public static GraphicsPath Round(RectangleF r,float radius){
        var p=new GraphicsPath();
        float d=Math.Min(Math.Min(r.Width,r.Height),radius*2);
        p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);
        p.CloseFigure();return p;
    }
    public static void Box(Graphics g,RectangleF r,float radius,Color color,Color border,float stroke){
        using(var p=Round(r,radius))
        using(var b=new SolidBrush(color)){
            g.FillPath(b,p);
            if(stroke>0)using(var pen=new Pen(border,stroke))g.DrawPath(pen,p);
        }
    }
    public static void Begin(Control control,Graphics g){
        g.Clear(control.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
    }
    public const TextFormatFlags Flags=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis;
    public static void Glyph(Graphics g,string name,float x,float y,float size,Color ink){
        var state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(size/24,size/24);
        using(var p=new Pen(ink,1.9f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
            switch(name) {
            case "check":g.DrawLines(p,new[]{new Point(5,12),new Point(10,17),new Point(19,7)});break;
            case "plus":g.DrawLine(p,4,12,20,12);g.DrawLine(p,12,4,12,20);break;
            case "edit":
                g.DrawLines(p,new[]{new Point(4,20),new Point(5,15),new Point(17,3),new Point(21,7),new Point(9,19),new Point(4,20)});
                g.DrawLine(p,14,6,18,10);break;
            case "photo":
                using(var r=Round(new RectangleF(2.5f,4,19,16),3))g.DrawPath(p,r);
                g.DrawEllipse(p,6,7,3,3);g.DrawLines(p,new[]{new Point(4,18),new Point(10,13),new Point(13,15),new Point(17,10),new Point(21,15)});break;
            case "undo":
                g.DrawLines(p,new[]{new Point(8,4),new Point(3,9),new Point(8,14)});
                g.DrawLine(p,3,9,14,9);g.DrawArc(p,9,9,11,11,-90,180);g.DrawLine(p,14,20,9,20);break;
            case "clear":
                g.DrawPolygon(p,new[]{new Point(3,14),new Point(14,3),new Point(21,10),new Point(11,20),new Point(9,20)});
                g.DrawLine(p,8,9,15,16);g.DrawLine(p,10,20,21,20);break;
            case "save":
                g.DrawLine(p,12,3,12,15);g.DrawLines(p,new[]{new Point(7,10),new Point(12,15),new Point(17,10)});
                g.DrawLines(p,new[]{new Point(3,15),new Point(3,20),new Point(21,20),new Point(21,15)});break;
            }
        }
        g.Restore(state);
    }
}

internal class Choice : Button {
    public bool Active,Accent,SceneTile,Quiet,Secondary;
    public string Glyph;
    public Bitmap Picture;
    bool hover;
    public Choice() {
        Cursor=Cursors.Hand;UseVisualStyleBackColor=false;FlatStyle=FlatStyle.Flat;
        SetStyle(ControlStyles.Opaque|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
    }
    protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;Skin.Begin(this,g);
        float s=Font.Unit==GraphicsUnit.Pixel?Font.Size/14f:Font.SizeInPoints*g.DpiY/(72*14f);
        if(SceneTile)PaintTile(g,s);
        else {
            bool solid=Accent||Active;
            var fill=solid?(hover?Settings.Blue2:Settings.Blue):hover?Color.FromArgb(219,236,255):Secondary?Skin.Tint:Quiet?BackColor:Color.White;
            var ink=solid?Color.White:Secondary||hover?Settings.Blue2:ForeColor;
            Skin.Box(g,new RectangleF(1,1,Width-2,Height-2),9*s,fill,hover?Settings.Blue:Skin.Line,
                solid||Quiet||Secondary?0:Math.Max(1,s));
            var textBox=ClientRectangle;
            if(!String.IsNullOrEmpty(Glyph)){
                int tw=TextRenderer.MeasureText(g,Text,Font,new Size(4096,1024),TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix).Width;
                int gap=(int)Math.Round(25*s),start=Math.Max(2,(Width-tw-gap)/2);
                Skin.Glyph(g,Glyph,start,(Height-18*s)/2,18*s,ink);
                textBox=new Rectangle(start+gap,0,Width-start-gap-2,Height);
            }
            TextRenderer.DrawText(g,Text,Font,textBox,ink,Skin.Flags|(Glyph==null?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
        }
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(5,5,Width-10,Height-10));
    }
    void PaintTile(Graphics g,float s){
        float pad=3*s;
        var r=new RectangleF(pad,pad,Width-pad*2,Height-pad*2);
        if(Picture==null){
            using(var p=Skin.Round(r,10*s))
            using(var pen=new Pen(hover?Settings.Blue:Color.FromArgb(158,183,210),1.3f*s){DashStyle=DashStyle.Dash})
            using(var fill=new SolidBrush(hover?Skin.Tint:Skin.Page)){
                g.FillPath(fill,p);g.DrawPath(pen,p);
            }
            Skin.Glyph(g,"plus",Width*.5f-12*s,Height*.5f-24*s,24*s,Settings.Blue);
            TextRenderer.DrawText(g,Text,Font,new Rectangle(0,Height/2,Width,(int)(29*s)),Settings.Blue2,Skin.Flags|TextFormatFlags.HorizontalCenter);
            return;
        }
        using(var path=Skin.Round(r,9*s)){
            using(var texture=new TextureBrush(Picture,WrapMode.TileFlipXY)){
                texture.TranslateTransform(r.X,r.Y);texture.ScaleTransform(r.Width/Picture.Width,r.Height/Picture.Height);
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.FillPath(texture,path);
            }
            using(var shade=new LinearGradientBrush(r,Color.Transparent,Color.Black,90f)){
                shade.InterpolationColors=new ColorBlend(3){Positions=new float[]{0,.32f,1},Colors=new[]{
                    Color.FromArgb(0,8,29,54),Color.FromArgb(0,8,29,54),Color.FromArgb(220,8,29,54)}};
                g.FillPath(shade,path);
            }
            using(var line=new Pen(Color.FromArgb(65,49,75,106),s))g.DrawPath(line,path);
        }
        if(Active||hover) {
            using(var rim=Skin.Round(new RectangleF(s,s,Width-2*s,Height-2*s),11*s))
            using(var pen=new Pen(Active?Settings.Blue:Color.FromArgb(145,187,234),Active?2*s:s))g.DrawPath(pen,rim);
        }
        if(Active) {
            float x=Width-31*s,y=10*s;
            using(var b=new SolidBrush(Settings.Blue))g.FillEllipse(b,x,y,20*s,20*s);
            using(var p=new Pen(Color.White,1.4f*s))g.DrawEllipse(p,x,y,20*s,20*s);
            Skin.Glyph(g,"check",x+2*s,y+2*s,16*s,Color.White);
        }
        TextRenderer.DrawText(g,Text,Font,new Rectangle((int)(13*s),Height-(int)(35*s),Width-(int)(18*s),(int)(27*s)),Color.White,Skin.Flags);
    }
    protected override void Dispose(bool disposing){if(disposing && Picture!=null)Picture.Dispose();base.Dispose(disposing);}
}
internal class Slider : Control {
    readonly int lo,hi;
    public int Value;
    public Action<int> Changed;
    public Slider(int min,int max,int initial){
        lo=min;hi=max;Value=initial;Cursor=Cursors.Hand;TabStop=true;
        SetStyle(ControlStyles.Selectable|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque|ControlStyles.ResizeRedraw|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);
    }
    int PadSize {get{return Height/3;}}
    void Adjust(int x){
        Value=Math.Max(lo,Math.Min(hi,x));Changed(Value);Invalidate();
    }
    void SelectAt(int x){Adjust(lo+(int)Math.Round((double)(x-PadSize)*(hi-lo)/(Width-2*PadSize)));}
    protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){Focus();Capture=true;SelectAt(e.X);}base.OnMouseDown(e);}
    protected override void OnMouseMove(MouseEventArgs e){if(Capture && e.Button==MouseButtons.Left)SelectAt(e.X);base.OnMouseMove(e);}
    protected override bool IsInputKey(Keys k){return k==Keys.Right||k==Keys.Left||base.IsInputKey(k);}
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Right)Adjust(Value+1);if(e.KeyCode==Keys.Left)Adjust(Value-1);base.OnKeyDown(e);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;Skin.Begin(this,g);
        int r=PadSize,y=Height/2,x=r+(Width-r*2)*(Value-lo)/(hi-lo);
        using(var track=new Pen(Color.FromArgb(217,229,235),r*.42f))
        using(var line=new Pen(Settings.Blue,r*.42f))
        using(var b=new SolidBrush(Settings.Blue)){
            track.StartCap=track.EndCap=line.StartCap=line.EndCap=LineCap.Round;
            g.DrawLine(track,r,y,Width-r,y);g.DrawLine(line,r,y,x,y);
            g.FillEllipse(b,x-r,y-r,2*r,2*r);g.FillEllipse(Brushes.White,x-r/2,y-r/2,r,r);
        }
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
    }
}

internal sealed class EffectSwitch : CheckBox {
    public EffectSwitch(){
        AutoSize=false;Cursor=Cursors.Hand;
        SetStyle(ControlStyles.Opaque|ControlStyles.ResizeRedraw|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;Skin.Begin(this,g);
        int d=Height*7/10,x=Width-2*d-2,y=(Height-d)/2,pad=Math.Max(2,d/8);
        using(var brush=new SolidBrush(Checked?Settings.Blue:Color.FromArgb(158,176,188))){
            g.FillEllipse(brush,x,y,d,d);g.FillRectangle(brush,x+d/2,y,d,d);g.FillEllipse(brush,x+d,y,d,d);
            g.FillEllipse(Brushes.White,x+pad+(Checked?d:0),y+pad,d-2*pad,d-2*pad);
        }
        TextRenderer.DrawText(g,Text,Font,new Rectangle(0,0,x-5,Height),ForeColor,Skin.Flags);
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
    }
}

internal sealed class Settings : Form {
    internal static readonly Color Blue=Color.FromArgb(38,108,199),Blue2=Color.FromArgb(24,83,161);
    const int PanelWidth=780,PanelHeight=714;
    readonly Choice[] seasons=new Choice[Scenes.Custom+1],speeds=new Choice[5];
    readonly Choice pick,remove,edit;
    readonly Label width,amount,area,hint;
    readonly EffectSwitch writing,shortcuts;
    static readonly string[] actions={"撤销","清空","保存"};
    readonly App app;
    readonly Font regular,bold,small,title,brand,caption;
    readonly Bitmap panorama,logoMark;
    readonly float unit;
    int Px(float n){return (int)Math.Round(n*unit);}
    Rectangle Rect(int x,int y,int w,int h){return Rectangle.FromLTRB(Px(x),Px(y),Px(x+w),Px(y+h));}
    Font Face(float pixels,bool heavy=false){
        return new Font("Microsoft YaHei UI",pixels*unit,heavy?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    }
    Label LabelAt(string text,int x,int y,int w,int h,Font f,Color color,bool right=false){
        var l=new Label{AutoSize=false,AutoEllipsis=true,UseMnemonic=false,Text=text,Bounds=Rect(x,y,w,h),Font=f,ForeColor=color,
            BackColor=Color.White,TextAlign=right?ContentAlignment.MiddleRight:ContentAlignment.MiddleLeft};
        Controls.Add(l);return l;
    }
    Choice ButtonAt(string text,int x,int y,int w,int h,Action clicked,string glyph=null){
        var b=new Choice{Text=text,Bounds=Rect(x,y,w,h),Font=regular,ForeColor=Skin.Ink,BackColor=Color.White,Glyph=glyph};
        b.Click+=(s,e)=>clicked();Controls.Add(b);return b;
    }
    EffectSwitch Switch(string text,int x,int y,int w,bool value,Font face){
        var sw=new EffectSwitch{Bounds=Rect(x,y,w,30),Text=text,Checked=value,Font=face,BackColor=Color.White};
        Controls.Add(sw);return sw;
    }
    public Settings(App owner) : this(owner,0){}
    internal Settings(App owner,float previewScale) {
        app=owner;SuspendLayout();
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        AutoScaleMode=AutoScaleMode.None;
        // Measure once in physical pixels. No secondary layout pass that shifts visible handles.
        var work=Screen.PrimaryScreen.WorkingArea;
        float dpi;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))dpi=g.DpiY/96f;
        unit=previewScale>0?previewScale:Math.Min(dpi,Math.Min((work.Width-32f)/PanelWidth,(work.Height-54*dpi)/PanelHeight));
        unit=Math.Max(.74f,unit);
        regular=Face(14);bold=Face(15,true);small=Face(13);title=Face(17,true);brand=Face(27,true);caption=Face(15);
        Font=regular;Text="雪笺   ·   桌面雪景";Icon=owner.Logo;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;MinimizeBox=true;
        StartPosition=FormStartPosition.CenterScreen;BackColor=Skin.Page;ForeColor=Skin.Ink;
        ClientSize=new Size(Px(PanelWidth),Px(PanelHeight));
        using(var icon=Native.AppIcon(128))logoMark=icon.ToBitmap();
        panorama=Scenes.Load(2,1560,229);

        LabelAt("选择雪景",40,91,210,35,title,Skin.Ink);
        writing=Switch("允许桌面书写",597,94,143,app.Pref.Write,regular);
        writing.CheckedChanged+=(s,e)=>{if(writing.Checked!=app.Pref.Write)app.SetWriting(writing.Checked);};
        for(int n=0;n<seasons.Length;n++){
            int k=n;
            var tile=ButtonAt(Scenes.Titles[n],38+143*n,133,132,94,()=>{
                if(k==Scenes.Custom && seasons[k].Picture==null)PickPhoto();else app.Scene(k);
            });
            tile.SceneTile=true;tile.Font=bold;
            if(k<Scenes.Custom)tile.Picture=Scenes.Load(k,336,232);
            seasons[k]=tile;
        }
        pick=ButtonAt("选择本地图片",40,237,139,36,PickPhoto,"photo");
        remove=ButtonAt("移除",187,237,60,36,RemovePhoto);remove.Quiet=true;remove.ForeColor=Skin.Muted;
        hint=LabelAt("",262,237,477,36,small,Skin.Muted,true);
        area=LabelAt("",265,237,297,36,regular,Skin.Muted,true);
        edit=ButtonAt("编辑雪地范围",580,237,160,36,app.EditZone,"edit");edit.Secondary=true;
        AllowDrop=true;
        DragEnter+=(s,e)=>{e.Effect=SingleFile(e)!=null?DragDropEffects.Copy:DragDropEffects.None;};
        DragDrop+=(s,e)=>{var file=SingleFile(e);if(file!=null)Import(file);};
        ReloadPhoto();

        LabelAt("笔画宽度",40,315,172,28,bold,Skin.Ink);
        width=LabelAt("",273,315,90,28,regular,Blue2,true);
        LabelAt("飘雪量",417,315,172,28,bold,Skin.Ink);
        amount=LabelAt("",650,315,90,28,regular,Blue2,true);
        var line=new Slider(10,76,app.Pref.Width){Bounds=Rect(42,348,321,29),BackColor=Color.White,AccessibleName="笔画宽度"};
        line.Changed=v=>{app.Pref.Width=v;app.Update();};Controls.Add(line);
        var snow=new Slider(0,100,app.Pref.Flakes){Bounds=Rect(419,348,321,29),BackColor=Color.White,AccessibleName="飘雪量"};
        snow.Changed=v=>{app.Pref.Flakes=v;app.Update();};Controls.Add(snow);
        var edge=Switch("边缘渐浅",42,387,321,app.Pref.SoftEdge,bold);
        var perspective=Switch("近大远小",419,387,321,app.Pref.Perspective,bold);
        EventHandler effectsChanged=(s,e)=>app.SetEffects(edge.Checked,perspective.Checked);
        edge.CheckedChanged+=effectsChanged;perspective.CheckedChanged+=effectsChanged;
        LabelAt("划痕和堆雪在雪地边缘自然淡出",40,419,328,24,small,Skin.Muted);
        LabelAt("新笔画远处细浅，近处宽深",417,419,328,24,small,Skin.Muted);
        LabelAt("字迹保留时间",40,465,240,30,bold,Skin.Ink);
        LabelAt("较深的划痕会保留更久",423,465,317,30,small,Skin.Muted,true);
        for(int n=0;n<5;n++){
            int k=n;speeds[n]=ButtonAt(Preferences.Durations[k],40+142*n,505,132,40,()=>{app.Pref.Cover=k;app.Update();});
        }
        shortcuts=Switch("全局快捷键",39,606,137,app.Pref.Shortcuts,regular);
        shortcuts.BackColor=Skin.Page;
        shortcuts.CheckedChanged+=(s,e)=>{
            if(shortcuts.Checked!=app.Pref.Shortcuts)app.SetShortcuts(shortcuts.Checked);
            Invalidate(Rect(180,603,595,40));
        };
        ButtonAt("撤销",21,661,87,40,app.Undo,"undo");
        ButtonAt("清空",116,661,87,40,app.Clear,"clear");
        ButtonAt("保存图片",211,661,122,40,app.Export,"save");
        ButtonAt("雪地创作",342,661,142,40,app.CreateArt,"edit").Secondary=true;
        var exit=ButtonAt("退出壁纸",496,661,110,40,app.ExitThread);exit.Quiet=true;exit.ForeColor=Skin.Muted;
        var done=ButtonAt("返回桌面",616,661,142,40,Hide);done.Accent=true;
        AcceptButton=done;CancelButton=done;
        FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
        ResumeLayout(false);Sync();
    }
    void Frame(Graphics g,int y,int height){
        Skin.Box(g,Rect(20,y+2,740,height),Px(16),Color.FromArgb(12,57,97,143),Color.Empty,0);
        Skin.Box(g,Rect(20,y,740,height),Px(16),Color.White,Color.FromArgb(223,231,242),unit);
    }
    void KeysTip(Graphics g,int x,int width,string key,string action){
        var rect=Rect(x,573,width,26);
        Skin.Box(g,rect,Px(6),Color.FromArgb(251,253,255),Skin.Line,unit);
        TextRenderer.DrawText(g,key,small,rect,Skin.Ink,Skin.Flags|TextFormatFlags.HorizontalCenter);
        TextRenderer.DrawText(g,action,small,Rect(x+width+10,571,92,30),Skin.Muted,Skin.Flags);
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;Skin.Begin(this,g);
        if(panorama==null)return;
        var banner=Rect(0,0,PanelWidth,68);
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.DrawImage(panorama,banner,0,78,1560,136,GraphicsUnit.Pixel);
        using(var shade=new LinearGradientBrush(banner,Color.FromArgb(205,7,30,64),Color.FromArgb(4,7,30,64),0f))
            g.FillRectangle(shade,banner);
        g.DrawImage(logoMark,Rect(26,12,44,44));
        TextRenderer.DrawText(g,"雪笺",brand,Rect(81,7,85,52),Color.White,Skin.Flags);
        using(var p=new Pen(Color.FromArgb(105,220,238,255),unit))g.DrawLine(p,Px(157),Px(24),Px(157),Px(45));
        TextRenderer.DrawText(g,"壁纸设置",caption,Rect(176,15,140,40),Color.FromArgb(225,239,255),Skin.Flags);
        Frame(g,82,205);Frame(g,300,261);
        using(var p=new Pen(Color.FromArgb(228,235,244),unit)){
            g.DrawLine(p,Px(390),Px(323),Px(390),Px(437));
            g.DrawLine(p,Px(42),Px(454),Px(738),Px(454));
            g.FillRectangle(Brushes.White,Rect(0,644,PanelWidth,70));
            g.DrawLine(p,0,Px(644),Width,Px(644));
        }
        KeysTip(g,50,94,"左键拖动","雪地写字");
        KeysTip(g,288,105,"Shift + 拖动","抚平积雪");
        KeysTip(g,535,105,"Ctrl + 拖动","框选图标");
        for(int i=0;i<actions.Length;i++){
            int cmd=Hotkeys.Undo+i,x=198+i*188;
            bool on=app.ShortcutActive(cmd),conflict=app.Pref.Shortcuts && !on;
            var ink=conflict?Color.FromArgb(162,78,25):on?Blue2:Color.FromArgb(128,146,165);
            var r=Rect(x,608,106,26);
            Skin.Box(g,r,Px(6),on?Skin.Tint:Skin.Page,Skin.Line,unit);
            TextRenderer.DrawText(g,Hotkeys.Label(cmd),small,r,ink,Skin.Flags|TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g,conflict?"已占用":actions[i],small,Rect(x+115,606,64,30),
                conflict?ink:Skin.Muted,Skin.Flags);
        }
    }
    protected override void Dispose(bool disposing){
        if(disposing && !IsDisposed){
            if(panorama!=null)panorama.Dispose();
            if(logoMark!=null)logoMark.Dispose();
            foreach(var f in new[]{regular,bold,small,title,brand,caption})if(f!=null)f.Dispose();
        }
        base.Dispose(disposing);
    }
    static string SingleFile(DragEventArgs e) {
        var files=e.Data.GetData(DataFormats.FileDrop) as string[];
        return files!=null && files.Length==1?files[0]:null;
    }
    public void PickPhoto(){
        using(var dlg=new OpenFileDialog{Title="选择一张雪景图片",Filter="雪景图片 (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp",RestoreDirectory=true}){
            if(dlg.ShowDialog(this)==DialogResult.OK)Import(dlg.FileName);
        }
    }
    internal void Import(string path) {
        try {app.ImportPhoto(path);ReloadPhoto();Sync();}
        catch(Exception e) {
            var info=e is System.IO.InvalidDataException?e.Message:"请确认文件是可读取的 JPG、PNG 或 BMP 图片，并检查磁盘空间。";
            MessageBox.Show(this,info,"未能导入图片",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        } finally {UseWaitCursor=false;}
    }
    void RemovePhoto(){
        try{app.RemovePhoto();ReloadPhoto();Sync();}
        catch(System.IO.IOException){MessageBox.Show(this,"图片正在使用，请稍后再试。","未能移除图片");}
        catch(UnauthorizedAccessException){MessageBox.Show(this,"无法删除本地副本，请检查文件权限。","未能移除图片");}
    }
    void ReloadPhoto(){
        var tile=seasons[Scenes.Custom];
        if(tile.Picture!=null){tile.Picture.Dispose();tile.Picture=null;}
        if(Scenes.HasPhoto){
            try {tile.Picture=Scenes.Load(Scenes.Custom,336,232);}
            catch {tile.Picture=null;}
        }
        tile.Text=tile.Picture==null?"导入图片":Scenes.Titles[Scenes.Custom];
        pick.Text=Scenes.HasPhoto?"更换图片":"选择本地图片";
        remove.Visible=Scenes.HasPhoto;tile.Invalidate();
        hint.Text=Scenes.HasPhoto?"选中「我的雪景」后可编辑书写范围":"可直接拖入 JPG、PNG 或 BMP 图片";
    }
    public void Sync(){
        bool own=app.Pref.Scene==Scenes.Custom;
        area.Visible=edit.Visible=own;hint.Visible=!own;
        area.Text=app.DetectionFailed?"自动识别不可用，请手动标记":"可写区域  "+app.AreaPercent+"%";
        for(int n=0;n<seasons.Length;n++){var t=seasons[n];bool selected=app.Pref.Scene==n;if(t.Active!=selected){t.Active=selected;t.Invalidate();}}
        for(int n=0;n<5;n++){var t=speeds[n];bool selected=app.Pref.Cover==n;if(t.Active!=selected){t.Active=selected;t.Invalidate();}}
        width.Text=app.Pref.Width+" px";amount.Text=app.Pref.Flakes==0?"关":app.Pref.Flakes+"%";writing.Checked=app.Pref.Write;
        shortcuts.Checked=app.Pref.Shortcuts;
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key) {
        if(key==(Keys.Control|Keys.Z)){app.Undo();return true;}
        if(key==(Keys.Control|Keys.S)){app.Export();return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
}
}


