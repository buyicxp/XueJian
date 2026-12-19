using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Xuedi {
internal sealed class ZoneCanvas:Control {
    readonly Bitmap picture,overlay;
    readonly List<byte[]> history=new List<byte[]>();
    public byte[] Data {get;private set;}
    public int Diameter=34;
    public bool Adding=true,ShowTint=true;
    bool drawing,paint;
    Point previous,hover=new Point(-1000,-1000);
    public ZoneCanvas(Bitmap photo,Size size,byte[] initial){
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        Size=size;Cursor=Cursors.Cross;
        picture=new Bitmap(photo,size);overlay=new Bitmap(size.Width,size.Height);
        W=photo.Width;H=photo.Height;Data=(byte[])initial.Clone();RefreshOverlay();
    }
    readonly int W,H;
    void Remember(){
        history.Add((byte[])Data.Clone());
        if(history.Count>Math.Max(1,Math.Min(18,48000000/Data.Length)))history.RemoveAt(0);
    }
    public void Replace(byte[] data){Remember();Data=data;RefreshOverlay();}
    public void Undo(){
        if(history.Count==0)return;
        Data=history[history.Count-1];history.RemoveAt(history.Count-1);RefreshOverlay();
    }
    void RefreshOverlay(){Zone.Overlay(overlay,Data,W,H);ShowTint=true;Invalidate();}
    void Dab(Point pt){
        var p=new Point(Math.Max(0,Math.Min(W-1,(int)((pt.X+.5)*W/Width))),Math.Max(0,Math.Min(H-1,(int)((pt.Y+.5)*H/Height))));
        Zone.Stroke(Data,W,H,drawing?previous:p,p,Math.Max(1,Diameter*W/(2*Width)),paint);
        previous=p;RefreshOverlay();
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left && e.Button!=MouseButtons.Right)return;
        paint=e.Button==MouseButtons.Left?Adding:!Adding;
        Remember();Dab(e.Location);Capture=true;drawing=true;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        hover=e.Location;
        if(drawing)Dab(hover);
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e){hover=new Point(-1000,-1000);Invalidate();}
    protected override void OnMouseCaptureChanged(EventArgs e){drawing=false;}
    protected override void OnMouseUp(MouseEventArgs e){
        if(drawing)Dab(e.Location);
        drawing=false;Capture=false;
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;g.DrawImage(picture,ClientRectangle);
        if(ShowTint)g.DrawImage(overlay,ClientRectangle);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var circle=new Rectangle(hover.X-Diameter/2,hover.Y-Diameter/2,Diameter,Diameter);
        using(var line=new Pen(Color.FromArgb(170,24,44,64),3))g.DrawEllipse(line,circle);
        g.DrawEllipse(Pens.White,circle);
    }
    protected override void Dispose(bool disposing){if(disposing){picture.Dispose();overlay.Dispose();}base.Dispose(disposing);}
}

internal sealed class ZoneEditor:Form {
    readonly Bitmap photo;
    readonly ZoneCanvas canvas;
    readonly Choice plus,minus;
    readonly Label feedback;
    public byte[] Result {get{return canvas.Data;}}
    Choice ButtonAt(string title,int x,int y,int w,Action click){
        var b=new Choice{Text=title,Bounds=new Rectangle(x,y,w,35)};
        b.Click+=(s,e)=>click();Controls.Add(b);return b;
    }
    Label LabelAt(string title,int x,int y,int w){
        var l=new Label{Text=title,Bounds=new Rectangle(x,y,w,35),TextAlign=ContentAlignment.MiddleLeft};
        Controls.Add(l);return l;
    }
    public ZoneEditor(Bitmap image,byte[] initial,Icon icon,bool failed){
        photo=image;Icon=icon;Text="雪笺   ·   编辑雪地范围";
        StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=MinimizeBox=false;AutoScaleMode=AutoScaleMode.None;
        BackColor=Color.FromArgb(245,249,251);ForeColor=Color.FromArgb(29,54,74);
        Font=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
        Rectangle allowed=Screen.PrimaryScreen.WorkingArea;
        int width=Math.Min(1000,allowed.Width-60);
        double scale=Math.Min((width-40.0)/image.Width,(Math.Min(820,allowed.Height-60)-173.0)/image.Height);
        int cw=(int)(image.Width*scale),ch=(int)(image.Height*scale);
        ClientSize=new Size(width,ch+173);
        canvas=new ZoneCanvas(image,new Size(cw,ch),initial){Left=(width-cw)/2,Top=55};
        Controls.Add(canvas);
        LabelAt("蓝色区域可写字",20,10,168).Font=new Font(Font,FontStyle.Bold);
        feedback=LabelAt("",185,10,width-350);
        var original=ButtonAt("按住查看原图",width-148,10,128,()=>{});
        original.MouseDown+=(s,e)=>{canvas.ShowTint=false;canvas.Invalidate();};
        original.MouseCaptureChanged+=(s,e)=>{canvas.ShowTint=true;canvas.Invalidate();};
        int y=ch+69;
        plus=ButtonAt("＋ 补上雪地",20,y,114,()=>Mode(true));
        minus=ButtonAt("－ 擦除区域",142,y,114,()=>Mode(false));
        LabelAt("笔刷大小",276,y,75);
        var brush=new Slider(4,110,canvas.Diameter){Bounds=new Rectangle(349,y+3,Math.Max(76,width-706),28),AccessibleName="笔刷大小"};
        brush.Changed=v=>canvas.Diameter=v;Controls.Add(brush);
        ButtonAt("撤销",width-287,y,68,canvas.Undo);
        ButtonAt("清空",width-211,y,68,()=>canvas.Replace(new byte[image.Width*image.Height]));
        ButtonAt("AI 重新识别",width-135,y,115,Analyze);
        var height=LabelAt("底部 70%",20,y+51,95);
        var level=new Slider(10,100,70){Bounds=new Rectangle(117,y+55,181,28),AccessibleName="底部雪地比例"};
        level.Changed=v=>height.Text="底部 "+v+"%";Controls.Add(level);
        ButtonAt("使用此高度",308,y+51,112,()=>{
            var data=new byte[image.Width*image.Height];
            for(int i=(100-level.Value)*image.Height/100*image.Width;i<data.Length;i++)data[i]=255;
            canvas.Replace(data);
        });
        var cancel=ButtonAt("取消",width-244,y+51,88,()=>DialogResult=DialogResult.Cancel);
        var save=ButtonAt("保存并应用",width-148,y+51,128,()=>DialogResult=DialogResult.OK);
        save.Accent=true;CancelButton=cancel;AcceptButton=save;
        Mode(true);
        if(failed)feedback.Text="本地识别不可用，请手动标记或使用下方高度。";
        else if(Zone.Percent(initial)==0)feedback.Text="未发现明显雪地，可以手动补上。";
    }
    void Mode(bool add){
        plus.Active=canvas.Adding=add;minus.Active=!add;plus.Invalidate();minus.Invalidate();
        feedback.Text="左键涂抹，右键反向修正，Ctrl + Z 撤销。";
    }
    void Analyze(){
        try {
            UseWaitCursor=true;feedback.Text="正在本机识别雪地…";feedback.Refresh();
            var predicted=LocalAI.Detect(photo);canvas.Replace(predicted);
            feedback.Text=Zone.Percent(predicted)==0?"未发现明显雪地，可以手动补上。":"识别完成，可以继续修正边缘。";
        } catch(Exception){feedback.Text="识别失败，请检查 AI 文件夹或手动标记。";}
        finally{UseWaitCursor=false;}
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==(Keys.Control|Keys.Z)){canvas.Undo();return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
}
}
