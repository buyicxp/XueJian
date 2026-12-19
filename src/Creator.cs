using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using System.Collections.Generic;

namespace Xuedi {
internal sealed class MotifTile : Button {
    readonly Artwork art;
    public bool Selected;
    bool hover;
    public MotifTile(int n){
        art=Motifs.Get(n);Text=Motifs.Names[n];FlatStyle=FlatStyle.Flat;Cursor=Cursors.Hand;
        SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);
    }
    protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;Skin.Begin(this,g);
        float u=Font.Size/13f;
        Skin.Box(g,new RectangleF(1,1,Width-2,Height-2),9*u,Selected||hover?Skin.Tint:Skin.Page,
            Selected||Focused&&ShowFocusCues?Settings.Blue:Skin.Line,Selected||Focused&&ShowFocusCues?1.6f*u:0);
        var b=art.Bounds;float k=32*u/Math.Max(b.Width,b.Height);
        var state=g.Save();
        g.TranslateTransform(Width/2-(b.X+b.Width/2)*k,25*u-(b.Y+b.Height/2)*k);g.ScaleTransform(k,k);
        using(var pen=new Pen(Selected||hover?Settings.Blue:Skin.Ink,1.65f*u/k){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
            foreach(var l in art.Lines)g.DrawLines(pen,l);
        g.Restore(state);
        TextRenderer.DrawText(g,Text,Font,new Rectangle(0,(int)(43*u),Width,(int)(22*u)),Selected?Settings.Blue2:Skin.Ink,Skin.Flags|TextFormatFlags.HorizontalCenter);
    }
}

internal sealed class Creator : Form {
    readonly Snow snow;
    readonly Placement pos;
    readonly SnowCanvas canvas;
    readonly Timer debounce=new Timer{Interval=180};
    readonly float unit;
    readonly Font regular,small,bold,title,large;
    readonly Choice[] tabs=new Choice[3];
    readonly Panel[] cards=new Panel[3];
    readonly MotifTile[] tiles=new MotifTile[Motifs.Names.Length];
    readonly TextBox message;
    readonly ComboBox face,mode,duration;
    readonly NumericUpDown seconds;
    readonly EffectSwitch vertical,outline,denoise;
    readonly Label status,counter,filename,fullHint;
    readonly Label[] values=new Label[3];
    readonly Slider zoom,angle,weight,strength;
    readonly Choice start;
    readonly Panel focusBar;
    readonly List<string> faces=new List<string>();
    InkMap ink;
    int tab,motif;
    bool full;
    Rectangle normal;
    public Imprint Result {get{return canvas.Plan;}}
    public int Seconds { get{return duration.SelectedIndex==4?(int)seconds.Value:new[]{0,3,10,30}[duration.SelectedIndex];} }
    int Px(float n){return (int)Math.Round(n*unit);}
    Rectangle R(int x,int y,int w,int h){return Rectangle.FromLTRB(Px(x),Px(y),Px(x+w),Px(y+h));}
    Font Face(float n,bool heavy=false){return new Font("Microsoft YaHei UI",n*unit,heavy?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    Label Caption(Control parent,string text,int x,int y,int w,int h,Font font,Color color){
        var l=new Label{Text=text,Bounds=R(x,y,w,h),BackColor=Color.White,UseMnemonic=false,ForeColor=color,
            AutoEllipsis=true,Font=font,TextAlign=ContentAlignment.MiddleLeft};
        parent.Controls.Add(l);return l;
    }
    Choice ButtonAt(Control parent,string text,int x,int y,int w,int h,Action run){
        var b=new Choice{Text=text,Bounds=R(x,y,w,h),BackColor=Color.White,Font=regular,ForeColor=Skin.Ink};
        b.Click+=(s,e)=>run();parent.Controls.Add(b);return b;
    }
    ComboBox ListAt(Control parent,string label,int x,int y,int w,params string[] options){
        var box=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Standard,
            Font=regular,ForeColor=Skin.Ink,AccessibleName=label,Bounds=R(x,y,w,30)};
        box.Items.AddRange(options);if(options.Length>0)box.SelectedIndex=0;
        parent.Controls.Add(box);return box;
    }
    Slider Range(string text,int n,int lo,int hi,int value,Action<int> change){
        int x=36+231*n;
        Caption(this,text,x,480,100,28,bold,Skin.Ink);
        values[n]=Caption(this,"",x+111,480,100,28,regular,Settings.Blue2);
        values[n].TextAlign=ContentAlignment.MiddleRight;
        var s=new Slider(lo,hi,value){Bounds=R(x,511,211,30),AccessibleName=text,BackColor=Color.White};
        s.Changed=v=>{change(v);Adjust();};Controls.Add(s);return s;
    }
    public Creator(Snow field,IntPtr list,Icon logo,float previewScale=0){
        snow=field;pos=new Placement(snow,list);SuspendLayout();
        AutoScaleMode=AutoScaleMode.None;
        float dpi;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))dpi=g.DpiY/96;
        var work=Screen.PrimaryScreen.WorkingArea;
        unit=previewScale>0?previewScale:Math.Max(.68f,Math.Min(dpi,Math.Min((work.Width-32f)/1100,(work.Height-56*dpi)/636)));
        regular=Face(14);small=Face(13);bold=Face(15,true);title=Face(19,true);large=Face(21);
        Font=regular;Icon=logo;Text="雪笺   ·   雪地创作";
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=MinimizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;BackColor=Skin.Page;ForeColor=Skin.Ink;
        ClientSize=new Size(Px(1100),Px(636));DoubleBuffered=true;
        Caption(this,"雪地创作",36,31,110,34,title,Skin.Ink);
        Caption(this,"拖动定位  ·  滚轮缩放  ·  Shift + 滚轮旋转",163,33,387,30,small,Skin.Muted);
        var reset=ButtonAt(this,"重置",550,32,60,33,()=>{pos.Reset();Adjust();});reset.Quiet=true;
        var expand=ButtonAt(this,"全屏预览",619,32,107,33,()=>ToggleFull(true));expand.Secondary=true;
        canvas=new SnowCanvas(snow,pos){Bounds=R(36,77,690,388),AccessibleName="雪面预览"};
        Controls.Add(canvas);
        zoom=Range("大小",0,10,250,100,v=>pos.Zoom=v);
        angle=Range("旋转",1,-180,180,0,v=>pos.Angle=v);
        weight=Range("笔画粗细",2,30,230,100,v=>pos.Weight=v);
        status=Caption(this,"",36,559,690,40,regular,Skin.Muted);

        for(int i=0;i<3;i++){
            int k=i;
            tabs[i]=ButtonAt(this,new[]{"文字创作","图片创作","素材库"}[i],774+i*97,38,91,37,()=>Switch(k));
            cards[i]=new Panel{Bounds=R(774,93,286,316),BackColor=Color.White};
            Controls.Add(cards[i]);
        }
        var c=cards[0];
        Caption(c,"写下想说的话",0,0,157,27,bold,Skin.Ink);
        counter=Caption(c,"",197,0,87,27,small,Skin.Muted);counter.TextAlign=ContentAlignment.MiddleRight;
        message=new TextBox{Multiline=true,AcceptsReturn=true,WordWrap=false,ScrollBars=ScrollBars.None,AccessibleName="创作文字",
            BorderStyle=BorderStyle.None,Bounds=R(10,43,264,86),Font=large,ForeColor=Skin.Ink,MaxLength=48,Text="初雪快乐",
            BackColor=Skin.Page};
        c.Paint+=(sender,e)=>{
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Skin.Box(e.Graphics,R(1,35,282,103),9*unit,Skin.Page,Skin.Line,unit);
        };
        c.Controls.Add(message);
        Caption(c,"字体",0,153,100,26,bold,Skin.Ink);
        face=ListAt(c,"字体",1,188,159);
        var installed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var f in FontFamily.Families)using(f)installed.Add(f.Name);
        string[] preferred={"楷体","KaiTi","仿宋","FangSong","微软雅黑","Microsoft YaHei UI","等线","宋体","SimSun","黑体","Noto Serif SC","Noto Sans SC","Segoe Print","Segoe Script","Ink Free","Gabriola"};
        foreach(var f in preferred)if(installed.Contains(f)){
            faces.Add(f);face.Items.Add(f=="Microsoft YaHei UI"?"雅黑 UI":f);
        }
        if(face.Items.Count==0){faces.Add(regular.Name);face.Items.Add(regular.Name);}
        face.SelectedIndex=0;
        vertical=new EffectSwitch{Text="竖排",BackColor=Color.White,Bounds=R(181,185,103,30),Font=regular};
        c.Controls.Add(vertical);
        Caption(c,"试试这些短句",0,231,210,30,small,Skin.Muted);
        string[] samples={"见字如面","冬日安好","我想你了"};
        for(int i=0;i<3;i++){
            string sample=samples[i];var quick=ButtonAt(c,sample,97*i,267,91,38,()=>{message.Text=sample;message.Focus();message.SelectAll();});
            quick.Secondary=true;
        }
        c=cards[1];
        var pick=ButtonAt(c,"选择线稿图片",0,0,285,43,Pick);pick.Glyph="photo";pick.Secondary=true;
        filename=Caption(c,"可拖入一张 PNG、JPG 或 BMP",0,50,285,28,small,Skin.Muted);
        Caption(c,"提取方式",0,92,128,26,bold,Skin.Ink);
        denoise=new EffectSwitch{Text="照片降噪",BackColor=Color.White,Bounds=R(151,86,133,30),Font=regular};
        c.Controls.Add(denoise);
        mode=ListAt(c,"图片底色",1,126,148,"自动识别底色","浅底深线","深底浅线","透明背景");
        outline=new EffectSwitch{Text="描轮廓",BackColor=Color.White,Bounds=R(166,123,118,30),Font=regular};
        c.Controls.Add(outline);
        Caption(c,"提取强度",0,174,219,27,bold,Skin.Ink);
        strength=new Slider(10,250,145){Bounds=R(0,205,284,30),BackColor=Color.White,AccessibleName="提取强度"};
        strength.Changed=v=>Schedule();c.Controls.Add(strength);
        Caption(c,"雪地涂鸦照可开启降噪，细线稿可关闭。\n线条断开时调高强度，杂点多时调低。",0,244,284,66,small,Skin.Muted);
        for(int i=0;i<tiles.Length;i++){
            int k=i;var tile=new MotifTile(i){Font=small,BackColor=Color.White,Bounds=R(97*(i%3),79*(i/3),91,72)};
            tile.Click+=(s,e)=>{motif=k;Rebuild();};cards[2].Controls.Add(tile);tiles[i]=tile;
        }
        Caption(this,"绘制时长",774,425,220,28,bold,Skin.Ink);
        duration=ListAt(this,"绘制时长",775,463,284,"立即完成","快速  ·  3 秒","自然  ·  10 秒","慢慢画  ·  30 秒","自定义（秒）");
        duration.SelectedIndex=2;
        seconds=new NumericUpDown{Bounds=R(951,463,108,30),Minimum=1,Maximum=120,Value=15,Font=regular,
            AccessibleName="自定义秒数",Visible=false};
        Controls.Add(seconds);
        duration.SelectedIndexChanged+=(s,e)=>{
            bool custom=duration.SelectedIndex==4;
            duration.Width=Px(custom?162:284);seconds.Visible=custom;
        };
        Caption(this,"绘制中按空格完成，按 Esc 取消",774,496,286,30,small,Skin.Muted);
        var cancel=ButtonAt(this,"取消",774,550,89,46,()=>DialogResult=DialogResult.Cancel);
        start=ButtonAt(this,"开始绘制",873,550,187,46,Commit);start.Glyph="edit";start.Accent=true;
        CancelButton=cancel;

        focusBar=new Panel{BackColor=Color.White,Size=R(0,0,610,54).Size,Visible=false};Controls.Add(focusBar);
        fullHint=Caption(focusBar,"",15,5,432,44,regular,Skin.Ink);
        ButtonAt(focusBar,"返回编辑  Esc",454,8,145,38,()=>ToggleFull(false)).Secondary=true;
        canvas.Changed=Notify;
        debounce.Tick+=(s,e)=>Rebuild();
        message.TextChanged+=(s,e)=>Schedule();
        face.SelectedIndexChanged+=(s,e)=>Schedule();vertical.CheckedChanged+=(s,e)=>Schedule();
        mode.SelectedIndexChanged+=(s,e)=>Schedule();outline.CheckedChanged+=(s,e)=>Schedule();
        denoise.CheckedChanged+=(s,e)=>Schedule();
        AllowDrop=true;
        DragEnter+=(s,e)=>{var files=e.Data.GetData(DataFormats.FileDrop) as string[];if(files!=null && files.Length==1)e.Effect=DragDropEffects.Copy;};
        DragDrop+=(s,e)=>{var files=e.Data.GetData(DataFormats.FileDrop) as string[];if(files!=null && files.Length==1)Import(files[0]);};
        ResumeLayout(false);Switch(0);
        Shown+=(s,e)=>{message.Focus();message.SelectAll();};
    }
    void Switch(int n){
        tab=n;
        for(int i=0;i<3;i++){
            tabs[i].Active=i==n;tabs[i].Invalidate();cards[i].Visible=i==n;
        }
        Rebuild();
    }
    void Pick(){
        using(var dlg=new OpenFileDialog{Title="选择一张线稿",Filter="线稿图片|*.png;*.jpg;*.jpeg;*.bmp",RestoreDirectory=true}){
            if(dlg.ShowDialog(this)==DialogResult.OK)Import(dlg.FileName);
        }
    }
    internal void Import(string file){
        try {
            ink=InkMap.Open(file);
            string name=Path.GetFileNameWithoutExtension(file);
            if(name.Length>12)name=name.Substring(0,11)+"…";
            filename.Text=name+Path.GetExtension(file);
            strength.Value=145;strength.Invalidate();mode.SelectedIndex=0;outline.Checked=false;
            denoise.Checked=ink.Textured;
            pos.Reset();
            Switch(1);
        }catch(Exception ex){
            MessageBox.Show(this,ex is InvalidDataException?ex.Message:"无法读取图片，请选择 PNG、JPG 或 BMP。","未能导入线稿");
        }
    }
    void Schedule(){
        debounce.Stop();debounce.Start();counter.Text=message.TextLength+" / 48";
    }
    void Rebuild(){
        debounce.Stop();counter.Text=message.TextLength+" / 48";pos.Art=null;
        string error=null;
        try {
            if(tab==0)pos.Art=Artwork.Letters(message.Text,faces[face.SelectedIndex],vertical.Checked);
            if(tab==1){
                if(ink==null)error="请选择线稿，或直接把图片拖到这里。";
                else pos.Art=ink.Extract(strength.Value,mode.SelectedIndex,outline.Checked,denoise.Checked);
            }
            if(tab==2){
                for(int k=0;k<tiles.Length;k++){tiles[k].Selected=k==motif;tiles[k].Invalidate();}
                pos.Art=Motifs.Get(motif);
            }
        }catch(InvalidDataException ex){error=ex.Message;}
        catch(ArgumentException){error="无法提取线条，请换一种字体或图片。";}
        canvas.UpdatePlan(error);
    }
    void Adjust(){
        if(pos.Art!=null)canvas.UpdatePlan(null);
        else Notify(status.Text);
    }
    void Notify(string error){
        zoom.Value=pos.Zoom;angle.Value=pos.Angle;weight.Value=pos.Weight;
        zoom.Invalidate();angle.Invalidate();weight.Invalidate();
        values[0].Text=pos.Zoom+"%";values[1].Text=pos.Angle+"°";values[2].Text=pos.Weight+"%";
        bool ready=Result!=null && Result.Visible>0;
        start.Enabled=ready;start.Accent=ready;start.ForeColor=ready?Color.White:Skin.Muted;start.Invalidate();
        status.ForeColor=error==null?Skin.Muted:Color.FromArgb(160,80,25);
        status.Text=error??("笔宽 "+Result.Width+" px    ·    在雪地范围内绘制，完成后可以一次撤销整幅作品。");
        fullHint.Text=error??"拖动定位    滚轮缩放    Shift + 滚轮旋转";
    }
    void Commit(){
        if(debounce.Enabled)Rebuild();
        if(Result!=null && Result.Visible>0)DialogResult=DialogResult.OK;
    }
    void ToggleFull(bool value){
        if(full==value)return;
        SuspendLayout();full=value;
        if(value){
            normal=Bounds;FormBorderStyle=FormBorderStyle.None;Bounds=Screen.PrimaryScreen.Bounds;
            canvas.Bounds=ClientRectangle;canvas.BringToFront();
            focusBar.Location=new Point((ClientSize.Width-focusBar.Width)/2,Px(18));
            focusBar.Visible=true;focusBar.BringToFront();canvas.Focus();
        }else{
            focusBar.Visible=false;FormBorderStyle=FormBorderStyle.FixedSingle;
            Bounds=normal;canvas.Bounds=R(36,77,690,388);
        }
        ResumeLayout(false);Invalidate(true);
    }
    protected override bool ProcessCmdKey(ref Message m,Keys k){
        if(full && (k==Keys.Escape || k==Keys.Enter)){ToggleFull(false);return true;}
        if(k==Keys.F11){ToggleFull(!full);return true;}
        if(!full && k==(Keys.Control|Keys.Enter)){Commit();return true;}
        return base.ProcessCmdKey(ref m,k);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;Skin.Begin(this,g);
        if(full)return;
        foreach(var b in new[]{R(20,20,722,596),R(756,20,324,596)})
            Skin.Box(g,b,Px(16),Color.White,Skin.Line,unit);
        using(var p=new Pen(Skin.Line,unit)){
            g.DrawLine(p,Px(36),Px(551),Px(726),Px(551));
            g.DrawLine(p,Px(774),Px(415),Px(1060),Px(415));
        }
    }
    protected override void Dispose(bool disposing){
        if(disposing && !IsDisposed){
            debounce.Dispose();
            foreach(var f in new[]{regular,small,bold,title,large})if(f!=null)f.Dispose();
        }
        base.Dispose(disposing);
    }
}
}
