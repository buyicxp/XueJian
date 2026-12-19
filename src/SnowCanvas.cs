using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Xuedi {
internal sealed class SnowCanvas : Control {
    readonly Placement pos;
    readonly Snow original,draft;
    readonly Timer settle=new Timer{Interval=130};
    public Imprint Plan {get;private set;}
    public Action<string> Changed;
    Point drag;
    PointF anchor;
    bool sketch;
    Rectangle View {
        get{
            float s=Math.Min(Width/(float)original.W,Height/(float)original.H);
            int w=(int)Math.Round(original.W*s),h=(int)Math.Round(original.H*s);
            return new Rectangle((Width-w)/2,(Height-h)/2,w,h);
        }
    }
    public SnowCanvas(Snow snow,Placement placement){
        pos=placement;original=snow;draft=new Snow(original);
        SetStyle(ControlStyles.Selectable|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);
        Cursor=Cursors.SizeAll;
        settle.Tick+=(s,e)=>Render();
    }
    public void UpdatePlan(string error){
        settle.Stop();Plan=null;sketch=false;
        if(pos.Art!=null){
            try {
                Plan=pos.Prepare(original);
                sketch=true;settle.Start();
                if(Plan.Visible==0)error="图案在雪地外，请拖到雪面上。";
                else if(Plan.Outside>0)error="部分线条超出雪地，绘制时会略过。";
                else if(Plan.Overlaps.Count>0)error="虚线框内有桌面图标，可能遮挡作品。";
            }catch(System.IO.InvalidDataException ex){error=ex.Message;}
        }
        if(Changed!=null)Changed(error);
        Invalidate();
    }
    public void Render(){
        settle.Stop();draft.CancelStroke();
        if(Plan!=null)Plan.Draw(draft,0,1,null);
        sketch=false;Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        Graphics g=e.Graphics;g.Clear(Color.FromArgb(23,41,67));
        Rectangle r=View;if(r.Width<1 || r.Height<1)return;
        g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.DrawImage(sketch || Plan==null?original.Surface:draft.Surface,r,0,0,original.W,original.H,GraphicsUnit.Pixel);
        if(Plan==null)return;
        g.SetClip(r);g.TranslateTransform(r.X,r.Y);
        float scale=r.Width/(float)original.W;
        g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;
        if(sketch || Plan.Visible==0){
            using(var pen=new Pen(Color.FromArgb(195,9,52,101),Math.Max(2/scale,Plan.Width)){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round})
            using(var shine=new Pen(Color.FromArgb(220,196,245,255),Math.Max(.9f/scale,Plan.Width*.45f)){LineJoin=LineJoin.Round}){
                foreach(var line in Plan.Lines){
                    if(line.Length>1){g.DrawLines(pen,line);g.DrawLines(shine,line);}
                    else g.DrawEllipse(pen,line[0].X,line[0].Y,1,1);
                }
            }
        }
        using(var pen=new Pen(Color.Orange,1.6f/scale){DashStyle=DashStyle.Dash})
            foreach(var box in Plan.Overlaps)g.DrawRectangle(pen,box);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left || !View.Contains(e.Location))return;
        Focus();Capture=true;anchor=pos.Center;drag=e.Location;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(!Capture || e.Button!=MouseButtons.Left || pos.Art==null)return;
        float scale=original.W/(float)Math.Max(1,View.Width);
        pos.Center=new PointF(Math.Max(0,Math.Min(original.W,anchor.X+(e.X-drag.X)*scale)),
            Math.Max(0,Math.Min(original.H,anchor.Y+(e.Y-drag.Y)*scale)));
        UpdatePlan(null);
    }
    protected override void OnMouseUp(MouseEventArgs e){Capture=false;base.OnMouseUp(e);}
    protected override void OnMouseWheel(MouseEventArgs e){
        base.OnMouseWheel(e);
        if(pos.Art==null)return;
        if((ModifierKeys&Keys.Shift)!=0)pos.Angle=Math.Max(-180,Math.Min(180,pos.Angle+Math.Sign(e.Delta)*5));
        else pos.Zoom=Math.Max(10,Math.Min(250,pos.Zoom+Math.Sign(e.Delta)*5));
        UpdatePlan(null);
    }
    protected override void Dispose(bool disposing){
        if(disposing && !IsDisposed){settle.Dispose();draft.Dispose();}
        base.Dispose(disposing);
    }
}

// Show the actual animation above other windows. Commit only a completed drawing.
// This form never injects cursor events or sends clicks to Explorer.
internal sealed class Playback : Form {
    readonly Timer timer=new Timer{Interval=16};
    readonly Stopwatch watch=new Stopwatch();
    readonly Snow snow;
    readonly Imprint plan;
    readonly Weather weather;
    readonly int flakes,seconds;
    double previous;
    int index;
    bool done;
    public Playback(Snow s,Imprint drawing,int duration,int density){
        snow=s;plan=drawing;seconds=duration;flakes=density;weather=new Weather(snow);
        Text="雪笺 · 自动绘制";AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
        Bounds=Screen.PrimaryScreen.Bounds;ShowInTaskbar=false;
        SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);
        timer.Tick+=(o,e)=>Advance(false);
        Shown+=(o,e)=>{watch.Start();timer.Start();};
    }
    void Advance(bool skip){
        if(done)return;
        double t=watch.Elapsed.TotalSeconds;
        if(Bounds.Size!=Screen.PrimaryScreen.Bounds.Size){DialogResult=DialogResult.Cancel;return;}
        double f=skip?1:Math.Min(1,t/seconds);
        index=plan.Draw(snow,index,f,weather);weather.Tick((float)Math.Min(.08,t-previous),(float)t,flakes);previous=t;
        Invalidate();
        if(f>=1){timer.Stop();done=true;DialogResult=DialogResult.OK;}
    }
    protected override bool ProcessCmdKey(ref Message m,Keys k){
        if(k==Keys.Escape){DialogResult=DialogResult.Cancel;return true;}
        if(k==Keys.Space || k==Keys.Enter){Advance(true);return true;}
        return base.ProcessCmdKey(ref m,k);
    }
    protected override void OnPaint(PaintEventArgs e){
        Graphics g=e.Graphics;
        weather.Draw(flakes);
        try {g.DrawImageUnscaled(snow.Surface,0,0);}finally{snow.RestoreFlakes();}
        float u=g.DpiY/96f;
        if(watch.Elapsed.TotalSeconds<2.6){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var box=new Rectangle((int)(Width/2-154*u),(int)(24*u),(int)(308*u),(int)(40*u));
            Skin.Box(g,box,20*u,Color.FromArgb(168,16,38,66),Color.Empty,0);
            using(var face=new Font("Microsoft YaHei UI",14*u,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,"自动绘制中      空格  完成      Esc  取消",face,box,Color.White,Skin.Flags|TextFormatFlags.HorizontalCenter);
        }
        g.FillRectangle(Brushes.LightSkyBlue,0,0,(int)(Width*Math.Min(1,previous/seconds)),Math.Max(2,2*u));
    }
    protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
}
}
