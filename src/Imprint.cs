using System;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
using Accessibility;

namespace Xuedi {
internal sealed class Placement {
    public Artwork Art;
    public PointF Center;
    public int Zoom=100,Angle,Weight=100;
    public readonly Rectangle Safe;
    public readonly List<Rectangle> Icons=new List<Rectangle>();
    public Placement(Snow snow,IntPtr list) {
        Rectangle work=new Rectangle(0,0,snow.W,snow.H);
        if(list!=IntPtr.Zero){
            work=Rectangle.Intersect(work,Screen.PrimaryScreen.WorkingArea);
            // Explorer exposes icon rectangles via the same accessibility interface as hit testing.
            try{
                IAccessible items;
                var guid=typeof(IAccessible).GUID;
                if(Native.AccessibleObjectFromWindow(list,0xfffffffc,ref guid,out items)==0 && items!=null){
                    int n=Math.Min(512,items.accChildCount);
                    for(int i=1;i<=n;i++){
                        int x,y,w,h;items.accLocation(out x,out y,out w,out h,i);
                        var box=new Rectangle(x,y,w,h);
                        if(w>0 && h>0 && w<snow.W/3 && h<snow.H/3 && box.IntersectsWith(work))
                            Icons.Add(box);
                    }
                }
            }catch{ /* Icon locations are optional on nonstandard shells. */ }
        }
        Safe=FindSpace(snow,work,Icons);
        if(Safe.Width<work.Width/6 || Safe.Height<work.Height/8)
            Safe=FindSpace(snow,work,new List<Rectangle>());
        if(Safe.IsEmpty)Safe=work;
        Reset();
    }
    // Largest unobstructed rectangle on a sampled grid, in linear time.
    static Rectangle FindSpace(Snow snow,Rectangle work,List<Rectangle> icons){
        int step=Math.Max(5,snow.W/210),cols=work.Width/step,rows=work.Height/step;
        var blocked=new bool[cols*rows];
        foreach(var box in icons){
            int l=Math.Max(0,(box.Left-work.Left)/step),t=Math.Max(0,(box.Top-work.Top)/step);
            for(int j=t;j<rows && work.Top+j*step<box.Bottom;j++)
                for(int i=l;i<cols && work.Left+i*step<box.Right;i++)blocked[j*cols+i]=true;
        }
        int best=0;
        var found=Rectangle.Empty;var heights=new int[cols+1];var stack=new int[cols+1];
        for(int j=0;j<rows;j++){
            int top=0;
            for(int i=0;i<=cols;i++){
                if(i<cols){
                    var p=new Point(work.Left+i*step+step/2,work.Top+j*step+step/2);
                    heights[i]=blocked[j*cols+i] || snow.EdgeAt(p)<.7f ? 0:heights[i]+1;
                }
                while(top>0 && heights[stack[top-1]]>heights[i]){
                    int h=heights[stack[--top]],l=top==0?0:stack[top-1]+1;
                    if(h*(i-l)>best){
                        best=h*(i-l);found=new Rectangle(work.Left+l*step,work.Top+(j+1-h)*step,(i-l)*step,h*step);
                    }
                }
                stack[top++]=i;
            }
        }
        return found;
    }
    public void Reset(){
        Center=new PointF(Safe.X+Safe.Width*.5f,Safe.Y+Safe.Height*.5f);
        Zoom=100;Angle=0;Weight=100;
    }
    public Imprint Prepare(Snow snow) {
        var b=Art.Bounds;
        double rad=Angle*Math.PI/180;
        float scale=Math.Min(Safe.Width*.68f/b.Width,Safe.Height*.64f/b.Height)*Zoom/100f;
        float u=(float)Math.Cos(rad)*scale,v=(float)Math.Sin(rad)*scale;
        var plan=new Imprint(Math.Max(3,Math.Min(44,(int)Math.Round(Art.Nib*scale*Weight/100f))));
        float cx=b.Left+b.Width/2,cy=b.Top+b.Height/2;
        foreach(var line in Art.Lines) {
            var points=new List<Point>();
            foreach(var p in line){
                float x=p.X-cx,y=p.Y-cy;
                Point q=Point.Round(new PointF(Center.X+u*x-v*y,Center.Y+v*x+u*y));
                if(points.Count==0 || points[points.Count-1]!=q)points.Add(q);
            }
            plan.Add(points.ToArray(),snow);
        }
        plan.CheckIcons(Icons);
        return plan;
    }
}

internal sealed class Imprint {
    struct Mark {
        public Point P;
        public bool Lift;
        public double Distance;
    }
    readonly List<Mark> marks=new List<Mark>();
    public readonly List<Rectangle> Overlaps=new List<Rectangle>();
    public readonly List<Point[]> Lines=new List<Point[]>();
    public readonly int Width;
    public int Visible,Outside;
    public double Length;
    public Imprint(int width){Width=width;}
    public void Add(Point[] line,Snow snow){
        Lines.Add(line);
        Point a=line[0];
        for(int i=0;i<line.Length;i++){
            Point b=line[i];
            float dx=b.X-a.X,dy=b.Y-a.Y;
            double dist=i==0?Math.Max(4,Width):Math.Sqrt(dx*dx+dy*dy);
            int steps=i==0?1:Math.Max(1,(int)Math.Ceiling(dist/Math.Max(5,Width*.7)));
            for(int j=1;j<=steps;j++){
                var p=new Point(a.X+(int)Math.Round(dx*j/steps),a.Y+(int)Math.Round(dy*j/steps));
                Length+=dist/steps;
                marks.Add(new Mark{P=p,Lift=i==0,Distance=Length});
                if(snow.EdgeAt(p)>.02f)Visible++;else Outside++;
                if(marks.Count>60000 || Length*Width>2000000)
                    throw new System.IO.InvalidDataException("线条过密，请缩小图案或调细笔画。");
            }
            a=b;
        }
    }
    public void CheckIcons(List<Rectangle> icons){
        foreach(var box in icons){
            Rectangle pad=box;pad.Inflate(Width/2,Width/2);
            foreach(var m in marks)if(pad.Contains(m.P)){Overlaps.Add(box);break;}
        }
    }
    // A single uncommitted stroke spans all paths, including pen lifts.
    public int Draw(Snow snow,int next,double fraction,Weather weather){
        int first=next;
        while(next<marks.Count && (fraction>=1 || marks[next].Distance<=fraction*Length)){
            var m=marks[next];
            if(next==0)snow.Begin(m.P,Width,false);
            else if(m.Lift)snow.LiftTo(m.P,Width);
            else snow.Move(m.P);
            next++;
        }
        if(weather!=null && next>first)weather.Scatter(marks[next-1].P,Width);
        snow.Flush();return next;
    }
}
}
