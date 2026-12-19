using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Reflection;
using System.IO;

namespace Xuedi {
internal static class Scenes {
    public const int Custom=4;
    public static readonly string[] Titles = {"黄昏雪境","冬日晴雪","静谧雪夜","北欧雪林","我的雪景"};
    static readonly string[] Keys = {"dusk","sun","night","forest"};
    internal static string PhotoPath {get{return Path.Combine(Preferences.Folder,"custom.png");}}
    public static bool HasPhoto {get{return File.Exists(PhotoPath);}}
    public static void RemovePhoto(){File.Delete(PhotoPath);Zone.Forget();}
    public static bool Import(string file,Func<string,bool> confirm=null) {
        // Fully decode and normalize a new photo before replacing the last good copy.
        Directory.CreateDirectory(Preferences.Folder);
        var temp=Path.Combine(Preferences.Folder,Guid.NewGuid().ToString("N")+".tmp");
        try {
            using(var stream=File.OpenRead(file))
            using(var src=Image.FromStream(stream,true,false)){
                Guid fmt=src.RawFormat.Guid;
                if(fmt!=ImageFormat.Jpeg.Guid && fmt!=ImageFormat.Png.Guid && fmt!=ImageFormat.Bmp.Guid)
                    throw new InvalidDataException("请选择 JPG、PNG 或 BMP 图片。");
                if((long)src.Width*src.Height>100000000)
                    throw new InvalidDataException("图片超过一亿像素，请缩小后再试。");
                Orient(src);
                double scale=Math.Min(1,5120.0/Math.Max(src.Width,src.Height));
                using(var copy=Fit(src,Math.Max(1,(int)Math.Round(src.Width*scale)),Math.Max(1,(int)Math.Round(src.Height*scale)),true))
                    copy.Save(temp,ImageFormat.Png);
            }
            if(confirm!=null && !confirm(temp))return false;
            if(HasPhoto)File.Replace(temp,PhotoPath,null);
            else File.Move(temp,PhotoPath);
            Zone.Forget();
            return true;
        } finally {if(File.Exists(temp))File.Delete(temp);}
    }
    internal static void Orient(Image src) {
        if(Array.IndexOf(src.PropertyIdList,0x112)<0)return;
        var tag=src.GetPropertyItem(0x112).Value;
        var modes=new[]{RotateFlipType.RotateNoneFlipNone,RotateFlipType.RotateNoneFlipNone,
            RotateFlipType.RotateNoneFlipX,RotateFlipType.Rotate180FlipNone,RotateFlipType.Rotate180FlipX,
            RotateFlipType.Rotate90FlipX,RotateFlipType.Rotate90FlipNone,RotateFlipType.Rotate270FlipX,RotateFlipType.Rotate270FlipNone};
        if(tag.Length<2)return;
        int orientation=BitConverter.ToUInt16(tag,0);
        if(orientation>=2 && orientation<=8)src.RotateFlip(modes[orientation]);
    }
    public static Bitmap Load(int n, int w, int h) {
        using (var stream = n==Custom ? File.OpenRead(PhotoPath) : Assembly.GetExecutingAssembly().GetManifestResourceStream(Keys[n]))
        using (var src = Image.FromStream(stream)) return Fit(src,w,h,n==Custom);
    }
    public static Bitmap Preview(string path,int w,int h){
        using(var src=Image.FromFile(path))return Fit(src,w,h,true);
    }
    static Bitmap Fit(Image src,int w,int h,bool center) {
        var dst = new Bitmap(w,h,PixelFormat.Format32bppRgb);
        try {
        using (var g = Graphics.FromImage(dst)) {
            g.Clear(Color.FromArgb(227,237,246));
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            double ratio = Math.Max((double)w/src.Width, (double)h/src.Height);
            float sw=(float)(w/ratio),sh=(float)(h/ratio);
            using (var attr = new ImageAttributes()) {
                attr.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(src,new Rectangle(0,0,w,h),(src.Width-sw)/2,center?(src.Height-sh)/2:0,sw,sh,GraphicsUnit.Pixel,attr);
            }
        }
        return dst;
        } catch {dst.Dispose();throw;}
    }
}

// Keep the background immutable. Re-light only terrain affected by a brush or new snow.
internal sealed class Snow : IDisposable {
    public readonly int W,H;
    public readonly Bitmap Surface;
    public int Scene {get;private set;}
    int writable=70;
    bool softEdge=true,perspective=true;
    byte[] feather;
    int horizon;
    public void Effects(bool soften,bool depth){
        if(softEdge!=soften)dirty=bounds;
        softEdge=soften;perspective=depth;
    }
    // The edge of the display itself is not an obstacle. Distances use the
    // 3-4 chamfer metric, saturated beyond the widest transition we need.
    void PrepareEdge(byte[] area){
        feather=null;
        if(area==null)return;
        var dist=new byte[area.Length];
        var first=new int[W];
        int count=0;
        for(int x=0;x<W;x++){
            for(int y=0;y<H;y++)if(area[y*W+x]!=0){first[count++]=y;break;}
        }
        Array.Sort(first,0,count);
        horizon=count==0?0:first[count/5];
        for(int y=0;y<H;y++)for(int x=0;x<W;x++){
            int i=y*W+x;
            if(area[i]==0)continue;
            int d=255;
            if(x>0)d=Math.Min(d,dist[i-1]+3);
            if(y>0){
                d=Math.Min(d,dist[i-W]+3);
                if(x>0)d=Math.Min(d,dist[i-W-1]+4);
                if(x+1<W)d=Math.Min(d,dist[i-W+1]+4);
            }
            dist[i]=(byte)d;
        }
        for(int y=H-1;y>=0;y--)for(int x=W-1;x>=0;x--){
            int i=y*W+x,d=dist[i];
            if(d==0)continue;
            if(x+1<W)d=Math.Min(d,dist[i+1]+3);
            if(y+1<H){
                d=Math.Min(d,dist[i+W]+3);
                if(x>0)d=Math.Min(d,dist[i+W-1]+4);
                if(x+1<W)d=Math.Min(d,dist[i+W+1]+4);
            }
            dist[i]=(byte)d;
        }
        float span=EdgeSpan;
        for(int i=0;i<dist.Length;i++)
            dist[i]=(byte)(Smooth((dist[i]/3f-1)/span)*255+.5f);
        feather=dist;
    }
    float EdgeSpan {get{return Math.Max(20,Math.Min(82,H*.052f));}}
    static float Smooth(float v){return v<=0?0:v>=1?1:v*v*(3-2*v);}
    public float EdgeAt(Point p){
        if(!WritableAt(p))return 0;
        if(!softEdge)return 1;
        return feather==null?Smooth((p.Y-SnowLine)/EdgeSpan):feather[p.Y*W+p.X]/255f;
    }
    public float BrushScale(float y){
        if(!perspective)return 1;
        int top=mask==null?SnowLine:horizon;
        float t=Math.Max(0,Math.Min(1,(y-top)/Math.Max(1,H-top)));
        return .55f+.73f*t;
    }
    public void SetWritable(int percent){writable=percent;dirty=bounds;}
    volatile byte[] mask;
    public byte[] Mask {get{return mask;}}
    public void SetMask(byte[] value){
        if(value!=null && value.Length!=W*H)throw new ArgumentException("雪地范围与屏幕尺寸不匹配");
        PrepareEdge(value);mask=value;dirty=bounds;
    }
    public bool WritableAt(Point p){
        byte[] area=mask;
        return p.X>=0 && p.X<W && p.Y>=0 && p.Y<H && (area==null?p.Y>=SnowLine:area[p.Y*W+p.X]!=0);
    }
    public int SnowLine { get {return mask!=null?0:Scene==Scenes.Custom ? H*(100-writable)/100 : (int)(Math.Max(H,W*0.5625)*(Scene==3?.36:.29));} }
    readonly int[] ground, pixels;
    readonly float[] heights;
    readonly byte[] grain = new byte[512*512];
    readonly GCHandle pin;
    readonly Rectangle bounds;
    Rectangle dirty;
    const int Tile=64;
    readonly int columns;
    readonly HashSet<int> active = new HashSet<int>();
    readonly List<Dictionary<int,float[]>> undo = new List<Dictionary<int,float[]>>();
    Dictionary<int,float[]> before;
    int historySize;
    Point last;
    bool erase;
    float size;
    public Snow(int width,int height,int scene) : this(width,height,null) {
        try {Change(scene);} catch {Dispose();throw;}
    }
    // The creator works on a private height map. Shared background and mask stay read-only.
    public Snow(Snow original) : this(original.W,original.H,original) {
        Scene=original.Scene;mask=original.mask;feather=original.feather;horizon=original.horizon;
        softEdge=original.softEdge;perspective=original.perspective;writable=original.writable;
        Array.Copy(original.pixels,pixels,pixels.Length);Array.Copy(original.heights,heights,heights.Length);
    }
    Snow(int width,int height,Snow original) {
        W=width; H=height; bounds=new Rectangle(0,0,W,H);
        columns=(W+Tile-1)/Tile;
        ground=original==null?new int[W*H]:original.ground; pixels=new int[W*H]; heights=new float[W*H];
        pin=GCHandle.Alloc(pixels,GCHandleType.Pinned);
        Surface=new Bitmap(W,H,4*W,PixelFormat.Format32bppRgb,pin.AddrOfPinnedObject());
        new Random(731).NextBytes(grain);
    }
    public void Change(int scene) {
        using (var b=Scenes.Load(scene,W,H)) {
            var data=b.LockBits(bounds,ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            Marshal.Copy(data.Scan0,ground,0,ground.Length); b.UnlockBits(data);
        }
        mask=null;feather=null;Scene=scene;
        Array.Copy(ground,pixels,ground.Length);
        dirty=bounds;
    }
    Rectangle Box(int k) {
        return Rectangle.Intersect(bounds,new Rectangle(k%columns*Tile,k/columns*Tile,Tile,Tile));
    }
    void Touch(Rectangle r) { dirty=dirty.IsEmpty?r:Rectangle.Union(dirty,r); }
    public Rectangle Flush() {
        Rectangle r=dirty; dirty=Rectangle.Empty;
        if(!r.IsEmpty) Shade(r);
        return r;
    }
    void Remember(int k) {
        if(before.ContainsKey(k))return;
        Rectangle r=Box(k); var copy=new float[Tile*Tile];
        for(int j=0;j<r.Height;j++)Array.Copy(heights,(j+r.Y)*W+r.X,copy,j*Tile,r.Width);
        before.Add(k,copy);
    }
    public void Begin(Point p, int width, bool smooth) {
        End(); before=new Dictionary<int,float[]>();erase=smooth;LiftTo(p,width);
    }
    public void LiftTo(Point p,int width) {
        last=p;size=width*.5f;Stamp(p.X,p.Y);
    }
    public void Move(Point target) {
        if(before==null)return;
        float dx=target.X-last.X, dy=target.Y-last.Y;
        int n=(int)Math.Ceiling(Math.Sqrt(dx*dx+dy*dy)/Math.Max(1.25f,size*.32f*BrushScale(Math.Min(last.Y,target.Y))));
        for(int i=1;i<=n;i++)Stamp(last.X+dx*i/n,last.Y+dy*i/n);
        last=target;
    }
    public void End() {
        if(before==null)return;
        if(before.Count!=0) {
            undo.Add(before); historySize+=before.Count;
            while((historySize>2600 || undo.Count>32) && undo.Count>1) {
                historySize-=undo[0].Count; undo.RemoveAt(0);
            }
        }
        before=null;
    }
    public void CancelStroke() {
        if(before==null)return;
        Restore(before);before=null;
    }
    public void Undo() {
        End(); if(undo.Count==0)return;
        var prev=undo[undo.Count-1]; undo.RemoveAt(undo.Count-1);historySize-=prev.Count;
        Restore(prev);
    }
    void Restore(Dictionary<int,float[]> prev) {
        foreach(var kv in prev) {
            var r=Box(kv.Key);
            for(int j=0;j<r.Height;j++)Array.Copy(kv.Value,j*Tile,heights,(j+r.Y)*W+r.X,r.Width);
            active.Add(kv.Key);r.Inflate(18,18);Touch(Rectangle.Intersect(bounds,r));
        }
    }
    public void Clear() {
        End();before=new Dictionary<int,float[]>();
        foreach(int k in active)Remember(k);
        End(); active.Clear();Array.Clear(heights,0,heights.Length);
        Array.Copy(ground,pixels,pixels.Length);dirty=bounds;
    }
    float Noise(int x,int y) {return grain[(x&511)+((y&511)<<9)]/255f-.5f;}
    float Soft(int x,int y,int scale) {
        int a=x/scale,b=y/scale;float u=(x%scale)/(float)scale,v=(y%scale)/(float)scale;
        return (Noise(a,b)*(1-u)+Noise(a+1,b)*u)*(1-v)+(Noise(a,b+1)*(1-u)+Noise(a+1,b+1)*u)*v;
    }
    void Stamp(float cx,float cy) {
        var allowed=mask;
        if(allowed!=null && !WritableAt(new Point((int)cx,(int)cy)))return;
        float factor=BrushScale(cy);
        float radius=Math.Max(size<5?1.4f:3,size*factor)*(erase?2.2f:1);
        float relief=radius*(.4f+.6f*factor);
        int m=(int)(radius*2.08f)+2;
        var r=Rectangle.Intersect(bounds,new Rectangle((int)cx-m,(int)cy-m,2*m+1,2*m+1));
        int top=Math.Max(SnowLine,r.Top);
        if(r.Bottom<=top || r.Width<=0)return;
        for(int ty=top/Tile;ty<=(r.Bottom-1)/Tile;ty++)
            for(int tx=r.Left/Tile;tx<=(r.Right-1)/Tile;tx++) {
                int k=ty*columns+tx; Remember(k);active.Add(k);
            }
        int scale=Math.Max(3,(int)(radius*.4f));
        for(int y=top;y<r.Bottom;y++) {
            float v=(y-cy)/(radius*.81f); int j=y*W;
            for(int x=r.Left;x<r.Right;x++) {
                float u=(x-cx)/radius,d=u*u+v*v;
                if(d>4)continue;
                int i=x+j;
                if(allowed!=null && allowed[i]==0)continue;
                if(erase) {if(d<1.5f)heights[i]*=Math.Max(0,d-0.5f);continue;}
                float noise=Noise(x,y),clump=Soft(x,y,scale), fine=Soft(x,y,2);
                float q=(float)Math.Sqrt(d)+clump*.32f+fine*.11f+noise*.033f;
                float h=heights[i];
                if(q<.91f) {
                    int k=y/Tile*columns+x/Tile;
                    float old=before[k][(y%Tile)*Tile+x%Tile];
                    float valley=(.91f*.91f-q*q)*(.91f+noise*.035f+fine*.09f);
                    float depth=relief*valley+Math.Max(0,-old)*.34f;
                    heights[i]=Math.Min(h,-depth);
                } else if(h>=0) {
                    float f=(q-1.15f)*(q<1.15f?4.15f:1.34f);
                    float ridge=Math.Max(0,1-f*f);
                    float lumps=.33f+.64f*clump+.24f*fine+.068f*noise;
                    float z=relief*ridge*Math.Max(.025f,lumps);
                    heights[i]=Math.Max(h,z);
                }
            }
        }
        r.Inflate(18,18);Touch(Rectangle.Intersect(bounds,r));
    }
    // Subtract a little depth per snowfall interval, including saved undo tiles.
    static float Fill(float v,float amount) {
        return v>0?Math.Max(0,v-amount*.47f):Math.Min(0,v+amount);
    }
    public void Settle(float amount) {
        if(amount<=0 || before!=null)return;
        bool historyVisible=false;
        foreach(var step in undo)foreach(var a in step.Values)
            for(int i=0;i<a.Length;i++) {
                float h=a[i]; if(h==0)continue;
                a[i]=Fill(h,amount);
                historyVisible|=a[i]!=0;
            }
        var expired=new List<int>();
        foreach(int k in active) {
            Rectangle b=Box(k); bool any=false;
            for(int y=b.Top;y<b.Bottom;y++)for(int x=b.Left;x<b.Right;x++) {
                int i=y*W+x;float z=heights[i]=Fill(heights[i],amount);if(z!=0)any=true;
            }
            if(!any)expired.Add(k);
            b.Inflate(18,18);Touch(Rectangle.Intersect(bounds,b));
        }
        foreach(int k in expired)active.Remove(k);
        if(!historyVisible && active.Count==0){undo.Clear();historySize=0;}
    }
    static int Clip(float x) {return x>=255?255:x<=0?0:(int)(x+.5f);}
    void Shade(Rectangle region) {
        int line=SnowLine;
        var allowed=mask;
        bool warm=Scene==0, night=Scene==2;
        float key=Scene==3?.68f:1f;
        for(int y=region.Top;y<region.Bottom;y++) {
            if(y<line) {Array.Copy(ground,y*W+region.Left,pixels,y*W+region.Left,region.Width);continue;}
            float rowFade=softEdge && feather==null?Smooth((y-line)/EdgeSpan):1;
            int t=y*W; int ai=y>0?W:0, bi=y<H-1?W:0;
            for(int x=region.Left;x<region.Right;x++) {
                int i=t+x,c=ground[i];
                if(allowed!=null && allowed[i]==0){pixels[i]=c;continue;}
                float h=heights[i],shadow=0;
                if(x>15 && y>10) {
                    shadow=Math.Max(0,Math.Max((heights[i-3-W*2]-h)*.24f,
                        Math.Max((heights[i-7-W*5]-h)*.11f,(heights[i-15-W*10]-h)*.054f))-.18f);
                }
                if(h==0 && shadow==0) {pixels[i]=c;continue;}
                // Fade the relief and its reflected light together. Never bake
                // the edge into the saved stroke, so edited masks re-light cleanly.
                float fade=softEdge && feather!=null?feather[i]/255f:rowFade;
                if(fade==0){pixels[i]=c;continue;}
                float dx=heights[Math.Min(W-1,x+1)+t]-heights[Math.Max(0,x-1)+t];
                float dy=heights[i+bi]-heights[i-ai];
                if(x>=3 && x<W-3 && y>=3 && y<H-3) {
                    dx=.35f*dx+.22f*(heights[i+3]-heights[i-3]);
                    dy=.35f*dy+.22f*(heights[i+3*W]-heights[i-3*W]);
                }
                dx*=fade;dy*=fade;h*=fade;shadow*=fade;
                float light=(.86f*dx+.54f*dy)/(float)Math.Sqrt(4+dx*dx+dy*dy);
                float cavity=Math.Min(1,Math.Max(0,-h*.14f));
                float dark=Math.Min(.64f, .20f*cavity+.23f*Math.Min(1,shadow)*key+Math.Max(0,-light)*.22f*key);
                float high=(Math.Max(0,light)*.25f*key+Math.Min(1,Math.Max(0,h*.26f))*.086f)*(1-.79f*cavity);
                float v=Noise(x,y)*Math.Min(1,Math.Abs(h))*9;
                float strength=.45f+.55f*fade;
                high*=strength;dark*=strength;v*=strength;
                float red=(c>>16&255)*(1-dark*1.11f)+high*(night?148:255)+v;
                float green=(c>>8&255)*(1-dark*.88f)+high*(night?175:warm?193:246)+v;
                float blue=(c&255)*(1-dark*.56f)+high*(warm?151:255)+v;
                pixels[i]=unchecked((int)0xff000000)|(Clip(red)<<16)|(Clip(green)<<8)|Clip(blue);
            }
        }
    }
    public IntPtr Data {get{return pin.AddrOfPinnedObject();}}
    readonly List<KeyValuePair<int,int>> backups=new List<KeyValuePair<int,int>>();
    public void Flake(float cx,float cy,float r,float alpha) {
        int n=(int)Math.Ceiling(r);
        for(int y=(int)cy-n;y<=cy+n;y++) for(int x=(int)cx-n;x<=cx+n;x++) {
            if(x<0||y<0||x>=W||y>=H)continue;
            float d=((x-cx)*(x-cx)+(y-cy)*(y-cy))/(r*r);
            if(d>=1)continue;
            float f=(1-d)*(1-d)*alpha;
            int k=y*W+x,c=pixels[k];
            backups.Add(new KeyValuePair<int,int>(k,c));
            int a=(c>>16)&255,b=(c>>8)&255,g=c&255;
            pixels[k]=unchecked((int)0xff000000)|((int)(a+(255-a)*f)<<16)|((int)(b+(255-b)*f)<<8)|(int)(g+(255-g)*f);
        }
    }
    public void RestoreFlakes(){
        for(int j=backups.Count-1;j>=0;j--)pixels[backups[j].Key]=backups[j].Value;
        backups.Clear();
    }
    public void Dispose(){Surface.Dispose();pin.Free();}
}
}
