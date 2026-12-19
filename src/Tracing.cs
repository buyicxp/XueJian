using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace Xuedi {
// Artwork stays in its own coordinates until it is placed on a particular snowfield.
internal sealed class Artwork {
    public readonly List<PointF[]> Lines=new List<PointF[]>();
    public RectangleF Bounds;
    public float Nib;
    public Artwork Finish(float nib) {
        float l=float.MaxValue,t=l,r=float.MinValue,b=r;
        foreach(var line in Lines)foreach(var p in line){
            l=Math.Min(l,p.X);t=Math.Min(t,p.Y);r=Math.Max(r,p.X);b=Math.Max(b,p.Y);
        }
        if(Lines.Count==0)throw new InvalidDataException("没有找到线条，请调整提取强度或换张图。");
        Bounds=new RectangleF(l,t,Math.Max(1,r-l),Math.Max(1,b-t));
        Nib=nib;
        return this;
    }
    public void Add(params float[] v) {
        var a=new PointF[v.Length/2];
        for(int i=0;i<a.Length;i++)a[i]=new PointF(v[i*2],v[i*2+1]);
        Lines.Add(a);
    }
    public void Curve(params float[] v) {
        var a=new PointF[v.Length/2];
        for(int i=0;i<a.Length;i++)a[i]=new PointF(v[i*2],v[i*2+1]);
        using(var path=new GraphicsPath()){
            path.AddBeziers(a);path.Flatten(null,.25f);Lines.Add(path.PathPoints);
        }
    }
    public void Oval(float x,float y,float rx,float ry) {
        using(var path=new GraphicsPath()){
            path.AddEllipse(x-rx,y-ry,rx*2,ry*2);path.Flatten(null,.22f);Lines.Add(path.PathPoints);
        }
    }
    public static Artwork Letters(string message,string face,bool vertical) {
        if(string.IsNullOrWhiteSpace(message))throw new InvalidDataException("输入一些文字，就能看到雪地上的效果。");
        var art=new Artwork();
        var rows=message.Replace("\r","").Trim().Split('\n');
        if(rows.Length>6)throw new InvalidDataException("最多排 6 行，请减少换行。");
        using(var font=new Font(face,150,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var bmp=new Bitmap(240,240))
        using(var g=Graphics.FromImage(bmp))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic)){
            fmt.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces|StringFormatFlags.NoWrap;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
            for(int j=0;j<rows.Length;j++){
                var letters=StringInfo.GetTextElementEnumerator(rows[j]);
                float pos=0;
                while(letters.MoveNext()){
                    string c=letters.GetTextElement();
                    float step=Math.Max(35,g.MeasureString(c,font,PointF.Empty,fmt).Width);
                    if(!string.IsNullOrWhiteSpace(c)){
                        g.Clear(Color.White);
                        g.DrawString(c,font,Brushes.Black,new PointF(30,12),fmt);
                        int start=art.Lines.Count;
                        var ink=InkMap.Read(bmp);
                        ink.Trace(art,128,1,false,true);
                        float dx=vertical?-j*186+(150-step)/2:pos,dy=vertical?pos:j*189;
                        for(int n=start;n<art.Lines.Count;n++){
                            var line=art.Lines[n];
                            for(int k=0;k<line.Length;k++){line[k].X+=dx;line[k].Y+=dy;}
                        }
                    }
                    pos+=vertical?167:step+9;
                }
            }
        }
        return art.Finish(8.6f);
    }
}

// Convert opaque and transparent artwork to compact, pen-up separated paths.
internal sealed class InkMap {
    readonly int w,h;
    readonly byte[] light,alpha;
    readonly bool transparent,dark;
    public readonly bool Textured;
    InkMap(Bitmap b){
        w=b.Width+4;h=b.Height+4;light=new byte[w*h];alpha=new byte[w*h];
        var pixels=new int[b.Width*b.Height];
        var bits=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try {Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);}finally{b.UnlockBits(bits);}
        int count=0,clear=0,black=0,texture=0;
        for(int y=2;y<h-2;y++)for(int x=2;x<w-2;x++){
            int i=y*w+x,v=pixels[(y-2)*(w-4)+x-2];
            light[i]=(byte)(((v>>16&255)*77+(v>>8&255)*150+(v&255)*29)>>8);
            alpha[i]=(byte)(v>>24);
            if(x>2 && y>2 && alpha[i]>240 && light[i]>16 && light[i]<239 &&
                Math.Abs(light[i]-light[i-1])+Math.Abs(light[i]-light[i-w])>12)texture++;
            if(y==2 || y==h-3 || x==2 || x==w-3){
                count++;if(alpha[i]<100)clear++;else if(light[i]<128)black++;
            }
        }
        transparent=clear>count/3;dark=black>count/2;
        Textured=!transparent && texture>pixels.Length/20;
    }
    public static InkMap Read(Bitmap b){return new InkMap(b);}
    public static InkMap Open(string file){
        using(var stream=File.OpenRead(file))
        using(var src=Image.FromStream(stream,true,false)){
            Guid fmt=src.RawFormat.Guid;
            if(fmt!=ImageFormat.Jpeg.Guid && fmt!=ImageFormat.Png.Guid && fmt!=ImageFormat.Bmp.Guid)
                throw new InvalidDataException("请选择 PNG、JPG 或 BMP 线稿。");
            if((long)src.Width*src.Height>64000000)throw new InvalidDataException("图片过大，请先缩小到 6400 万像素以内。");
            Scenes.Orient(src);
            float s=Math.Min(2,840f/Math.Max(src.Width,src.Height));
            using(var b=new Bitmap(Math.Max(1,(int)(src.Width*s)),Math.Max(1,(int)(src.Height*s))))
            using(var g=Graphics.FromImage(b))
            using(var attr=new ImageAttributes()){
                attr.SetWrapMode(WrapMode.TileFlipXY);
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                g.DrawImage(src,new Rectangle(0,0,b.Width,b.Height),0,0,src.Width,src.Height,GraphicsUnit.Pixel,attr);
                return Read(b);
            }
        }
    }
    public Artwork Extract(int strength,int mode,bool outline){
        return Extract(strength,mode,outline,Textured);
    }
    public Artwork Extract(int strength,int mode,bool outline,bool reduceNoise){
        var art=new Artwork();
        Trace(art,strength,mode,outline,false,reduceNoise);
        art.Finish(1);
        float span=Math.Max(art.Bounds.Width,art.Bounds.Height);
        double length=0;
        foreach(var path in art.Lines)for(int i=1;i<path.Length;i++){
            float x=path[i].X-path[i-1].X,y=path[i].Y-path[i-1].Y;
            length+=Math.Sqrt(x*x+y*y);
        }
        art.Nib=span*(float)Math.Max(.009,Math.Min(.036,.18*span/Math.Max(1,length)));
        return art;
    }
    // Guo-Hall thinning keeps diagonals connected. A lookup table encodes the
    // eight occupied neighbours (clockwise from north) for each half-pass.
    static readonly bool[,] trim=BuildRules();
    static bool[,] BuildRules(){
        var rules=new bool[2,256];
        for(int m=0;m<256;m++){
            int c=0,n1=0,n2=0;
            for(int j=0;j<8;j+=2){
                int a=m>>j&1,b=m>>(j+1)&1,d=m>>((j+2)%8)&1;
                c+=(1-a)&(b|d);n1+=a|b;n2+=b|d;
            }
            if(c!=1 || Math.Min(n1,n2)<2 || Math.Min(n1,n2)>3)continue;
            rules[0,m]=(m&64)==0 || (m&176)==128;
            rules[1,m]=(m&4)==0 || (m&11)==8;
        }
        return rules;
    }
    // Photograph mode. Smooth the contrast image before thresholding, then
    // close small holes left by reflective snow grains inside a continuous line.
    byte[] Clean(byte[] ink,int strength,int[] delta,Artwork dots){
        var work=new byte[ink.Length];
        var mask=new byte[ink.Length];
        for(int y=2;y<h-2;y++){
            int end=(y+1)*w-2;
            for(int i=y*w+2;i<end;i++)
                work[i]=(byte)((ink[i-2]+4*ink[i-1]+6*ink[i]+4*ink[i+1]+ink[i+2]+8)/16);
        }
        // Compare against a wider neighbourhood as well. A shadow or a strip
        // of exposed ground can be dark without being a distinct pen stroke.
        var integral=new int[ink.Length];
        for(int y=2;y<h-2;y++){
            int row=0;
            for(int x=2;x<w-2;x++){
                int i=y*w+x;
                row+=ink[i];integral[i]=integral[i-w]+row;
            }
        }
        int radius=Math.Max(10,Math.Min(w,h)/22);
        for(int y=2;y<h-2;y++)for(int x=2;x<w-2;x++){
            int i=y*w+x;
            int sum=work[i-2*w]+4*work[i-w]+6*work[i]+4*work[i+w]+work[i+2*w];
            if(sum<=16*(255-strength))continue;
            int l=Math.Max(1,x-radius-1),r=Math.Min(w-3,x+radius);
            int t=Math.Max(1,y-radius-1),b=Math.Min(h-3,y+radius);
            int local=(integral[b*w+r]-integral[t*w+r]-integral[b*w+l]+integral[t*w+l])/((r-l)*(b-t));
            if(sum>=16*(local+Math.Max(12,(255-strength)/3)))mask[i]=1;
        }
        int close=Math.Max(1,Math.Min(4,Math.Min(w,h)/150));
        for(int pass=0;pass<close*2;pass++){
            byte target=(byte)(pass<close?1:0);
            for(int y=2;y<h-2;y++)for(int x=2;x<w-2;x++){
                int i=y*w+x;
                byte value=mask[i];
                if(value!=target)foreach(int d in delta)if(mask[i+d]==target){value=target;break;}
                work[i]=value;
            }
            var swap=mask;mask=work;work=swap;
        }
        // Round the small corners left by the square closing kernel so they
        // do not grow branches when the line is thinned.
        for(int y=2;y<h-2;y++)for(int x=2;x<w-2;x++){
            int i=y*w+x,sum=0;
            for(int j=i-2*w;j<=i+2*w;j+=w)
                sum+=mask[j-2]+mask[j-1]+mask[j]+mask[j+1]+mask[j+2];
            work[i]=(byte)(sum>=12?1:0);
        }
        mask=work;
        // Use the largest solid square in each component to retain rounded
        // ink dots (e.g. pupils) which otherwise collapse to a single pixel.
        var solid=integral;
        for(int i=w+1;i<mask.Length;i++)
            solid[i]=mask[i]==0?0:1+Math.Min(solid[i-1],Math.Min(solid[i-w],solid[i-w-1]));
        // A broad dark region running along the edge often belongs to the
        // surface beneath the snow. Keep narrow strokes that meet an edge.
        var group=new int[mask.Length];
        int min=Math.Max(6,Math.Min(w,h)/10);
        for(int seed=0;seed<mask.Length;seed++){
            if(mask[seed]!=1)continue;
            int n=1,left=w,right=0,top=h,bottom=0,border=0,core=seed;
            group[0]=seed;mask[seed]=2;
            for(int k=0;k<n;k++){
                int i=group[k],x=i%w,y=i/w;
                if(solid[i]>solid[core])core=i;
                left=Math.Min(x,left);right=Math.Max(x,right);
                top=Math.Min(y,top);bottom=Math.Max(y,bottom);
                if(x<=close+3 || x>=w-close-4 || y<=close+3 || y>=h-close-4)border++;
                foreach(int d in delta)if(mask[i+d]==1){
                    group[n++]=i+d;mask[i+d]=2;
                }
            }
            int span=Math.Max(right-left,bottom-top)+1;
            bool margin=right<w/10 || left>w*9/10 || bottom<h/10 || top>h*9/10;
            bool edge=(margin && (span<min || border>span/3 && n>span*5)) || (border>span && n>span*4);
            if(n<min || span<5 || edge){
                for(int j=0;j<n;j++)mask[group[j]]=0;
            }else if(dots!=null && solid[core]>=Math.Max(5,span*.24)){
                float d=solid[core],x=core%w-(d-1)/2,y=core/w-(d-1)/2;
                dots.Oval(x,y,d*.29f,d*.29f);
            }
        }
        for(int i=0;i<mask.Length;i++)if(mask[i]!=0)mask[i]=1;
        return mask;
    }
    internal void Trace(Artwork art,int strength,int mode,bool outline,bool glyph,bool reduceNoise=false){
        var a=new byte[w*h];
        if(mode==0)mode=transparent?3:dark?2:1;
        int[] delta={-w,1-w,1,1+w,w,w-1,-1,-1-w};
        int count=0;
        for(int i=0;i<a.Length;i++){
            int ink=mode==3?alpha[i]:(mode==1?255-light[i]:light[i])*alpha[i]/255;
            if(reduceNoise)a[i]=(byte)ink;
            else if(ink>255-strength)a[i]=1;
            if(ink>255-strength)count++;
        }
        if(!glyph && count>=.985*(w-4)*(h-4))throw new InvalidDataException("背景也被选中了，请切换底色或降低强度。");
        Artwork dots=reduceNoise && !outline?new Artwork():null;
        if(reduceNoise)a=Clean(a,strength,delta,dots);
        var cells=new List<int>();
        var src=a;
        if(outline)a=new byte[w*h];
        for(int i=w+1;i<a.Length-w-1;i++){
            if(src[i]==0)continue;
            if(outline && src[i-w]+src[i+w]+src[i-1]+src[i+1]==4)continue;
            a[i]=1;cells.Add(i);
        }
        // Only the moving boundary can change. Revisit adjacent pixels after each deletion.
        var queue=new List<int>();var pending=new bool[a.Length];var cut=new List<int>();
        foreach(int i in cells)if(a[i-w]+a[i+w]+a[i-1]+a[i+1]<4){queue.Add(i);pending[i]=true;}
        int idle=0;
        for(int pass=0;idle<2;pass++){
            cut.Clear();
            for(int k=queue.Count-1;k>=0;k--){
                int i=queue[k];
                int m=a[i-w]|a[i-w+1]<<1|a[i+1]<<2|a[i+w+1]<<3|a[i+w]<<4|a[i+w-1]<<5|a[i-1]<<6|a[i-w-1]<<7;
                if(trim[pass&1,m]){
                    cut.Add(i);queue[k]=queue[queue.Count-1];queue.RemoveAt(queue.Count-1);
                }
            }
            idle=cut.Count==0?idle+1:0;
            foreach(int i in cut)a[i]=0;
            foreach(int i in cut)foreach(int d in delta)if(a[i+d]!=0 && !pending[i+d]){
                pending[i+d]=true;queue.Add(i+d);
            }
        }
        // Trace each edge once, going straight at junctions. Skip diagonal
        // shortcuts if a horizontal/vertical link already joins those pixels.
        var links=new byte[a.Length];var degree=new byte[a.Length];
        foreach(int i in cells)if(a[i]!=0){
            for(int j=0;j<8;j++)if(a[i+delta[j]]!=0){
                if((j&1)!=0 && (a[i+delta[j-1]]!=0 || a[i+delta[(j+1)&7]]!=0))continue;
                links[i]|=(byte)(1<<j);degree[i]++;
            }
        }
        int total=0;
        for(int phase=0;phase<2;phase++)foreach(int start in cells){
            if(a[start]==0 || (phase==0 && degree[start]>1))continue;
            if(phase==0 && degree[start]==0 && (glyph || count<10))
                art.Add(start%w,start/w);
            while(links[start]!=0){
                var path=new List<PointF>();
                int i=start,dir=2;
                do{
                    path.Add(new PointF(i%w,i/w));
                    int best=-1,turn=9;
                    for(int j=0;j<8;j++)if((links[i]&(1<<j))!=0){
                        int d=Math.Abs(j-dir);d=Math.Min(d,8-d);
                        if(d<turn){turn=d;best=j;}
                    }
                    dir=best;links[i]^=(byte)(1<<dir);i+=delta[dir];links[i]^=(byte)(1<<((dir+4)&7));
                }while(links[i]!=0 && i!=start);
                path.Add(new PointF(i%w,i/w));
                if(reduceNoise && path.Count<9 && (degree[start]==1 || degree[i]==1))continue;
                if(!glyph && path.Count<4 && degree[start]<2 && degree[i]<2)continue;
                total+=path.Count;
                if(!glyph && (total>26000 || art.Lines.Count>=800))
                    throw new InvalidDataException("细节太多，请降低强度或换一张简洁的线稿。");
                var result=new List<PointF>();result.Add(path[0]);
                for(int k=2;k<path.Count-2;k+=3){
                    PointF p=path[k],q=path[k-1],r=path[k+1];
                    result.Add(new PointF((q.X+p.X*2+r.X)/4,(q.Y+p.Y*2+r.Y)/4));
                }
                result.Add(path[path.Count-1]);art.Lines.Add(result.ToArray());
            }
        }
        if(dots!=null)art.Lines.AddRange(dots.Lines);
    }
}
}
