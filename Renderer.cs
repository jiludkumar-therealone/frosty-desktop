using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using P = System.IntPtr;

namespace FrostyDesktop
{
    // Minimal D3D11 / DXGI binding. Each delegate uses the slot in the named COM
    // interface, including IUnknown. Only the render thread accesses the context.
    internal sealed unsafe class Renderer : IDisposable
    {
        const int BGRA = 87, RGBA = 28, ShaderResource = 8, RenderTarget = 32;
        struct SwapDesc {
            public int width,height,hz,denominator,format,scan,scale,samples,quality,usage,buffers;
            public P window;
            public int windowed,effect,flags;
        }
        struct Texture {
            public int width,height,levels,array,format,samples,quality,usage,bind,cpu,misc;
            public Texture(int w, int h, int format, int flags) : this() {
                width=w; height=h; this.format=format; bind=flags; levels=array=samples=1;
            }
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Mapped { public P data; public int pitch,slice; }

        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDeviceAndSwapChain(P adapter, int driver, P software, int flags,
            int* levels, int count, int sdk, SwapDesc* desc, out P chain, out P device, out int level, out P context);
        [DllImport("d3dcompiler_47.dll")]
        static extern int D3DCompile(byte[] source, P length, string filename, P macros, P include,
            string entry, string profile, int flags, int extra, out P shader, out P error);

        delegate int Create(P self, void* desc, P initial, out P resource);
        delegate int View(P self, P texture, P desc, out P view);
        delegate int MakeShader(P self, P bytes, P size, P linkage, out P shader);
        delegate int MakeSampler(P self, void* desc, out P sampler);
        delegate P Blob(P self);
        delegate int Adapter(P self, out P adapter);
        delegate int Description(P self, void* desc);
        delegate int Buffer(P self, int index, ref Guid guid, out P buffer);
        delegate int ResizeBuffers(P self, int count, int width, int height, int format, int flags);
        delegate int Present(P self, int sync, int flags);
        delegate void Shader(P self, P shader, P classes, int count);
        delegate void Set(P self, int start, int count, P* objects);
        delegate void Targets(P self, int count, P* targets, P depth);
        delegate void Viewports(P self, int count, float* rect);
        delegate void Topology(P self, int primitive);
        delegate void Update(P self, P dest, int sub, P box, void* data, int pitch, int slice);
        delegate void SingleObject(P self, P obj);
        delegate void Draw(P self, int vertices, int first);
        delegate void Copy(P self, P dest, P source);
        delegate int Map(P self, P resource, int sub, int type, int flags, out Mapped data);
        delegate void Unmap(P self, P resource, int sub);

        static T Method<T>(P obj, int slot) where T : class {
            P ptr = Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), slot * P.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(ptr, typeof(T));
        }
        static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
        static void Release(ref P value) { if (value != P.Zero) { Marshal.Release(value); value=P.Zero; } }

        P device,context,chain,target,rtv,staging,vs,ps,sampler,constants,desktop,field;
        Update update;
        Draw draw;
        Present present;
        int width,height;
        readonly int sourceWidth,sourceHeight;
        public readonly string DeviceName;

        public Renderer(P handle, Size size, Bitmap source, byte[] growth) {
            sourceWidth=source.Width; sourceHeight=source.Height;
            SwapDesc swap = new SwapDesc {width=size.Width,height=size.Height,denominator=1,
                format=BGRA,samples=1,usage=0x20,buffers=2,window=handle,windowed=1};
            int* levels=stackalloc int[4];
            levels[0]=0xb100; levels[1]=0xb000; levels[2]=0xa100; levels[3]=0xa000;
            int level;
            try {
                bool software=false;
                for (int driver=1;;driver=5) {
                    int hr=D3D11CreateDeviceAndSwapChain(P.Zero,driver,P.Zero,0x20,levels,4,7,
                        handle==P.Zero ? null : &swap,out chain,out device,out level,out context);
                    if (hr>=0) break;
                    if (driver==5) Check(hr);
                    software=true;
                }
                DeviceName=software ? "WARP (software)" : GetName();
                update=Method<Update>(context,48);
                draw=Method<Draw>(context,13);
                if (chain!=P.Zero) present=Method<Present>(chain,8);
                Resize(size);
                byte[] code;
                using (Stream stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Ice.hlsl"))
                using (var reader=new StreamReader(stream)) code=Encoding.UTF8.GetBytes(reader.ReadToEnd());
                vs=Compile(code,"Vertex","vs_4_0",12);
                ps=Compile(code,"Ice","ps_4_0",15);
                Method<Shader>(context,11)(context,vs,P.Zero,0);
                Method<Shader>(context,9)(context,ps,P.Zero,0);
                Method<Topology>(context,24)(context,4); // triangle list

                int* cb=stackalloc int[6];
                cb[0]=32; cb[1]=0; cb[2]=4; cb[3]=0;
                cb[4]=0; cb[5]=0;
                Check(Method<Create>(device,3)(device,cb,P.Zero,out constants));
                P obj=constants;
                Method<Set>(context,16)(context,0,1,&obj);
                int* sd=stackalloc int[13];
                sd[0]=0x15; sd[1]=3; sd[2]=3; sd[3]=3;
                sd[4]=0; sd[5]=1; sd[6]=1; sd[7]=0;
                sd[8]=0; sd[9]=0; sd[10]=0; sd[11]=0;
                sd[12]=0x7f7fffff;
                Check(Method<MakeSampler>(device,23)(device,sd,out sampler));
                obj=sampler;
                Method<Set>(context,10)(context,0,1,&obj);

                BitmapData pixels=source.LockBits(new Rectangle(Point.Empty,source.Size),
                    ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                try { desktop=Upload((void*)pixels.Scan0,pixels.Stride,true); }
                finally { source.UnlockBits(pixels); }
                fixed (byte* bytes=growth) field=Upload(bytes,sourceWidth*4,false);
                P* resources=stackalloc P[2];
                resources[0]=desktop; resources[1]=field;
                Method<Set>(context,8)(context,0,2,resources);
            } catch { Dispose(); throw; }
        }
        string GetName() {
            Guid guid=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c"); // IDXGIDevice
            P dxgi=P.Zero,adapter=P.Zero;
            try {
                Check(Marshal.QueryInterface(device,ref guid,out dxgi));
                Check(Method<Adapter>(dxgi,7)(dxgi,out adapter));
                byte* desc=stackalloc byte[512];
                Check(Method<Description>(adapter,8)(adapter,desc));
                return new string((char*)desc);
            } finally { Release(ref adapter); Release(ref dxgi); }
        }
        P Compile(byte[] code,string entry,string profile,int slot) {
            P blob,errors,result;
            int hr=D3DCompile(code,(P)code.Length,"Ice.hlsl",P.Zero,P.Zero,entry,profile,
                1<<15,0,out blob,out errors);
            try {
                if (hr<0 && errors!=P.Zero)
                    throw new Exception(Marshal.PtrToStringAnsi(Method<Blob>(errors,3)(errors)));
                Check(hr);
                Check(Method<MakeShader>(device,slot)(device,Method<Blob>(blob,3)(blob),
                    Method<Blob>(blob,4)(blob),P.Zero,out result));
                return result;
            } finally { Release(ref errors); Release(ref blob); }
        }
        P NewTexture(Texture desc) {
            P texture;
            Check(Method<Create>(device,5)(device,&desc,P.Zero,out texture));
            return texture;
        }
        P Upload(void* data,int stride,bool mipmaps) {
            Texture desc=new Texture(sourceWidth,sourceHeight,mipmaps?BGRA:RGBA,ShaderResource);
            if (mipmaps) { desc.bind|=RenderTarget; desc.misc=1; desc.levels=0; }
            P tex=NewTexture(desc),view;
            try {
                update(context,tex,0,P.Zero,data,stride,0);
                Check(Method<View>(device,7)(device,tex,P.Zero,out view));
                if (mipmaps) Method<SingleObject>(context,54)(context,view);
                return view;
            } finally { Release(ref tex); }
        }

        public void Resize(Size size) {
            if (size.Width<=0 || size.Height<=0 || (width==size.Width && height==size.Height)) return;
            bool recreate=target!=P.Zero;
            width=size.Width; height=size.Height;
            Targets bind=Method<Targets>(context,33);
            bind(context,0,null,P.Zero);
            Release(ref rtv); Release(ref target); Release(ref staging);
            if (chain!=P.Zero) {
                if (recreate) Check(Method<ResizeBuffers>(chain,13)(chain,0,width,height,0,0));
                Guid texture=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
                Check(Method<Buffer>(chain,9)(chain,0,ref texture,out target));
            } else {
                target=NewTexture(new Texture(width,height,BGRA,RenderTarget));
                staging=NewTexture(new Texture(width,height,BGRA,0){usage=3,cpu=0x20000});
            }
            Check(Method<View>(device,9)(device,target,P.Zero,out rtv));
            P view=rtv;
            bind(context,1,&view,P.Zero);
            float* rect=stackalloc float[6];
            rect[0]=0; rect[1]=0; rect[2]=width; rect[3]=height;
            rect[4]=0; rect[5]=1;
            Method<Viewports>(context,44)(context,1,rect);
        }
        public void Frame(double seconds, Settings settings) {
            float* data=stackalloc float[8];
            data[0]=1f/sourceWidth; data[1]=1f/sourceHeight; data[2]=(float)(seconds/settings.Duration); data[3]=(float)(seconds%4096);
            data[4]=settings.Sparkle?1:0; data[5]=1f/width; data[6]=1f/height; data[7]=0;
            update(context,constants,0,P.Zero,data,0,0);
            draw(context,3,0);
            if (chain!=P.Zero) Check(present(chain,1,0));
        }
        // Mapping a staging copy waits for all previously submitted GPU work.
        public void Readback(string path) {
            Method<Copy>(context,47)(context,staging,target);
            Mapped map;
            Check(Method<Map>(context,14)(context,staging,0,1,0,out map));
            try {
                if (path!=null)
                    using (Bitmap image=new Bitmap(width,height,map.pitch,PixelFormat.Format32bppArgb,map.data))
                        image.Save(path,ImageFormat.Png);
            } finally { Method<Unmap>(context,15)(context,staging,0); }
        }
        public void Dispose() {
            Release(ref staging); Release(ref rtv); Release(ref target); Release(ref field); Release(ref desktop);
            Release(ref constants); Release(ref sampler); Release(ref vs); Release(ref ps);
            Release(ref context); Release(ref chain); Release(ref device);
        }
    }
}

