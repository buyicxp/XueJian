using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using P=System.IntPtr;

namespace Xuedi {
// The stable ONNX Runtime v20 C ABI, x64. Resolve from the app directory only.
// Each inference releases its session, tensors and thread pool before returning.
internal static class LocalAI {
#if VERIFY
    static readonly string Root=Path.GetFullPath("AI");
#else
    static readonly string Root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AI");
#endif
    static P api;
    [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern P LoadLibraryEx(string file,P reserved,int flags);
    [DllImport("kernel32",ExactSpelling=true)]static extern P GetProcAddress(P lib,string name);
    delegate P Base();
    delegate P Api(uint version);
    delegate P Env(int level,string name,out P env);
    delegate P New(out P options);
    delegate P Set(P obj,int value);
    delegate P One(P obj);
    delegate void Free(P obj);
    delegate P Session(P env,[MarshalAs(UnmanagedType.LPWStr)]string path,P options,out P session);
    delegate P Memory(int alloc,int memtype,out P info);
    delegate P Tensor(P info,P data,long bytes,long[] dims,long rank,int type,out P value);
    delegate P Run(P session,P options,P[] names,P[] values,long count,P[] outNames,long n,[In,Out]P[] outputs);
    delegate P Read(P input,out P output);
    static T Fn<T>(int slot) where T:class {
        return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(api,slot*P.Size),typeof(T));
    }
    static void Release(int slot,P p){if(p!=P.Zero)Fn<Free>(slot)(p);}
    static void Check(P err){
        if(err==P.Zero)return;
        string reason=Marshal.PtrToStringAnsi(Fn<One>(2)(err));
        Release(93,err);throw new InvalidOperationException(reason);
    }
    static void Init(){
        if(api!=P.Zero)return;
        P lib=LoadLibraryEx(Path.Combine(Root,"onnxruntime.dll"),P.Zero,0x900);
        P entry=lib==P.Zero?P.Zero:GetProcAddress(lib,"OrtGetApiBase");
        if(entry==P.Zero)throw new DllNotFoundException("onnxruntime.dll");
        var table=((Base)Marshal.GetDelegateForFunctionPointer(entry,typeof(Base)))();
        api=((Api)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table),typeof(Api)))(20);
        if(api==P.Zero)throw new InvalidOperationException("ONNX Runtime version");
    }
    const int Side=352;
    static float[] Normalize(Bitmap image) {
        using(var small=new Bitmap(Side,Side)){
            using(var g=Graphics.FromImage(small)){
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                using(var attr=new System.Drawing.Imaging.ImageAttributes()){
                    attr.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(image,new Rectangle(0,0,Side,Side),0,0,image.Width,image.Height,GraphicsUnit.Pixel,attr);
                }
            }
            int size=Side*Side;var a=new float[size*3];
            for(int i=0;i<size;i++){
                Color c=small.GetPixel(i%Side,i/Side);
                a[i]=(c.R/255f-.485f)/.229f;
                a[i+size]=(c.G/255f-.456f)/.224f;
                a[i+size*2]=(c.B/255f-.406f)/.225f;
            }
            return a;
        }
    }
    static float[] Infer(Bitmap image){
        Init();
        P env=P.Zero,options=P.Zero,sess=P.Zero,mem=P.Zero,shape=P.Zero;
        var names=new P[3];var target=new P[1];var output=new P[1];var inputs=new P[3];var pins=new GCHandle[3];
        try {
            Check(Fn<Env>(3)(3,"XueJian",out env));Check(Fn<One>(6)(env));
            Check(Fn<New>(10)(out options));Check(Fn<Set>(24)(options,Math.Min(4,Environment.ProcessorCount)));
            Check(Fn<Session>(7)(env,Path.Combine(Root,"clipseg.onnx"),options,out sess));
            Check(Fn<Memory>(69)(1,0,out mem));
            // CLIP vocabulary: <start> snow on the ground <end>
            var tokens=new long[]{49406,2583,525,518,2461,49407};
            var arrays=new Array[]{tokens,Normalize(image),new long[]{1,1,1,1,1,1}};
            var keys=new[]{"input_ids","pixel_values","attention_mask"};
            for(int j=0;j<3;j++){
                names[j]=Marshal.StringToHGlobalAnsi(keys[j]);
                pins[j]=GCHandle.Alloc(arrays[j],GCHandleType.Pinned);
                var dims=j==1?new long[]{1,3,Side,Side}:new long[]{1,tokens.Length};
                Check(Fn<Tensor>(49)(mem,pins[j].AddrOfPinnedObject(),Buffer.ByteLength(arrays[j]),dims,dims.Length,j==1?1:7,out inputs[j]));
            }
            target[0]=Marshal.StringToHGlobalAnsi("logits");
            Check(Fn<Run>(9)(sess,P.Zero,names,inputs,3,target,1,output));
            P count,data;
            Check(Fn<Read>(65)(output[0],out shape));Check(Fn<Read>(64)(shape,out count));
            if(count.ToInt64()!=Side*Side)throw new InvalidDataException("Unexpected tensor shape");
            Check(Fn<Read>(51)(output[0],out data));
            var result=new float[Side*Side];Marshal.Copy(data,result,0,result.Length);
            return result;
        } finally {
            Release(99,shape);Release(96,output[0]);Marshal.FreeHGlobal(target[0]);
            for(int j=0;j<3;j++){
                Release(96,inputs[j]);if(pins[j].IsAllocated)pins[j].Free();Marshal.FreeHGlobal(names[j]);
            }
            Release(94,mem);Release(95,sess);Release(100,options);Release(92,env);
        }
    }
    public static byte[] Detect(Bitmap image){
        float[] map=Infer(image);
        // Suppress isolated edge artifacts and interpolate probabilities at screen pixel centers.
        for(int k=0;k<map.Length;k++)map[k]=(float)(1/(1+Math.Exp(-map[k])));
        int w=image.Width,h=image.Height;var mask=new byte[w*h];
        var ix=new int[w];var fx=new float[w];
        for(int x=0;x<w;x++){
            float u=Math.Max(2,Math.Min(Side-3,(x+.5f)*Side/w-.5f));
            ix[x]=(int)u;fx[x]=u-ix[x];
        }
        for(int y=0;y<h;y++){
            float v=Math.Max(2,Math.Min(Side-3,(y+.5f)*Side/h-.5f));int j=(int)v*Side;v-=(int)v;
            for(int x=0;x<w;x++){
                int k=j+ix[x];float u=fx[x];
                float a=map[k]+u*(map[k+1]-map[k]),b=map[k+Side]+u*(map[k+Side+1]-map[k+Side]);
                if(a+(b-a)*v>=.46f)mask[y*w+x]=255;
            }
        }
        return mask;
    }
}
}
