using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Xuedi {
internal static class Zone {
    static string PathName {get{return Path.Combine(Preferences.Folder,"snow.area");}}
    public static void Forget(){if(File.Exists(PathName))File.Delete(PathName);}
    static string Fingerprint(){
        using(var stream=File.OpenRead(Scenes.PhotoPath))
        using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(stream));
    }
    public static void Save(byte[] data,int w,int h){
        if(data==null || data.Length!=w*h)throw new InvalidDataException();
        string tmp=PathName+"."+Guid.NewGuid().ToString("N");
        try {
            using(var file=File.Create(tmp))
            using(var writer=new BinaryWriter(file)){
                writer.Write("XJ1");writer.Write(Fingerprint());writer.Write(w);writer.Write(h);
                using(var zip=new DeflateStream(file,CompressionLevel.Fastest,true))zip.Write(data,0,data.Length);
            }
            if(File.Exists(PathName))File.Replace(tmp,PathName,null);
            else File.Move(tmp,PathName);
        } finally {if(File.Exists(tmp))File.Delete(tmp);}
    }
    public static byte[] Load(int w,int h){
        if(!File.Exists(PathName))return null;
        try {
            using(var file=File.OpenRead(PathName))
            using(var reader=new BinaryReader(file)){
                if(reader.ReadString()!="XJ1" || reader.ReadString()!=Fingerprint())return null;
                int sw=reader.ReadInt32(),sh=reader.ReadInt32();
                if(sw<1 || sh<1 || (long)sw*sh>100000000 || (long)sw*h!=(long)sh*w)return null;
                var raw=new byte[sw*sh];
                using(var zip=new DeflateStream(file,CompressionMode.Decompress)){
                    for(int i=0,n;i<raw.Length;i+=n){
                        n=zip.Read(raw,i,raw.Length-i);
                        if(n==0)return null;
                    }
                }
                if(w==sw)return raw;
                var dst=new byte[w*h];
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)dst[y*w+x]=raw[(y*sh/h)*sw+x*sw/w];
                return dst;
            }
        } catch(Exception){return null;}
    }
    public static int Percent(byte[] data){
        if(data==null)return 0;
        long total=0;foreach(byte b in data)if(b!=0)total++;
        return (int)Math.Round(total*100.0/data.Length);
    }
    public static void Overlay(Bitmap overlay,byte[] data,int w,int h){
        int width=overlay.Width,height=overlay.Height;
        var row=new int[width];
        var bits=overlay.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
        try{
            for(int y=0;y<height;y++){
                int offset=y*h/height*w;
                for(int x=0;x<width;x++)row[x]=data[offset+x*w/width]!=0?0x700088ff:0;
                Marshal.Copy(row,0,IntPtr.Add(bits.Scan0,y*bits.Stride),width);
            }
        }finally{overlay.UnlockBits(bits);}
    }
    public static void Stroke(byte[] data,int w,int h,Point from,Point to,int radius,bool add){
        int dx=to.X-from.X,dy=to.Y-from.Y;
        int n=Math.Max(1,(int)Math.Ceiling(Math.Sqrt(dx*dx+dy*dy)/Math.Max(1,radius*.4)));
        for(int i=0;i<=n;i++){
            int cx=from.X+dx*i/n,cy=from.Y+dy*i/n;
            for(int y=Math.Max(0,cy-radius);y<=Math.Min(h-1,cy+radius);y++){
                int extent=(int)Math.Sqrt(radius*radius-(y-cy)*(y-cy));
                int end=Math.Min(w-1,cx+extent);
                for(int x=Math.Max(0,cx-extent);x<=end;x++)data[y*w+x]=(byte)(add?255:0);
            }
        }
    }
}
}
