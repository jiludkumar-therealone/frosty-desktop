using System;
using System.Drawing;
using System.Threading.Tasks;

namespace FrostyDesktop
{
    // Times are fractions of a freeze. The CPU solves propagation once, then
    // the GPU advances the rim, sheets and film independently of frame rate.
    internal sealed partial class Growth
    {
        const int Step=4;
        const float Pi=3.14159265f;
        readonly int w,h,nx,ny;
        readonly float scale,density;
        readonly Random random;
        readonly float[] cold,arrivalTime,relief,noise;
        readonly float[] grain=new float[256*256];
        float Rand() { return (float)random.NextDouble(); }
        static float Min(float a,float b) { return a<b?a:b; }
        static float Max(float a,float b) { return a>b?a:b; }
        int Cell(int x,int y) { return (y/Step)*nx+x/Step; }

        public Growth(Size size,int seed,int percent) {
            w=size.Width; h=size.Height;
            nx=(w+Step-1)/Step; ny=(h+Step-1)/Step;
            scale=Max(.36f,Min(1.85f,(float)Math.Sqrt(w*(double)h/2073600)));
            density=percent*.01f;
            random=new Random(seed);
            var textureRandom=new Random(seed^0x5173);
            for (int i=0;i<grain.Length;i++) grain[i]=(float)textureRandom.NextDouble()-.5f;
            cold=new float[nx*ny];
            clutter=new int[cold.Length];
            noise=new float[cold.Length];
            relief=new float[w*h];
            arrivalTime=new float[w*h];
            for (int i=0;i<cold.Length;i++) { cold[i]=4; noise[i]=Rand()-.5f; }
        }

        void Perimeter() {
            for (int side=0;side<4;side++) {
                int length=side%2==0?h:w;
                float time=0, next=0;
                for (int d=0;d<length;d++) {
                    int x=side==0?0:side==2?w-1:d, y=side==1?0:side==3?h-1:d;
                    if (d>=next) next=d+(190+Rand()*240)*scale;
                    time=Min(Min(d,length-1-d)*1.5f/scale+7,
                        Min(time+1/scale,118+Math.Abs(d-next)/scale));
                    edges.Add(new Edge{p=y*w+x,normal=side*Pi/2,kind=Shape.Perimeter,start=(int)time,size=4});
                }
            }
        }

        // Deposit a rough bank across the edge, with a later arrival on
        // either flank. Small irregularities in width break up parallel rims.
        void Rim(int x,int y,float radius,float t,float height) {
            int r=(int)radius;
            for (int b=Math.Max(y-r,0);b<=Math.Min(y+r,h-1);b++)
            for (int a=Math.Max(x-r,0);a<=Math.Min(x+r,w-1);a++) {
                float d2=(a-x)*(a-x)+(b-y)*(b-y);
                if (d2>=radius*radius) continue;
                int i=b*w+a;
                float d=(float)Math.Sqrt(d2)/radius;
                float z=height*(1-d);
                float arrival=t+.24f*d*d+.028f*d;
                relief[i]=Max(relief[i],z);
                if (arrivalTime[i]==0 || arrival<arrivalTime[i]) arrivalTime[i]=arrival;
            }
        }

        // Independent of the contour RNG. Interpolate a wrapping random grid
        // in local sheet coordinates as well as in desktop coordinates.
        float Grain(float x,float y) {
            int a=(int)Math.Floor(x),b=(int)Math.Floor(y);
            float u=x-a,v=y-b;
            int l=a&255,r=(a+1)&255,t=(b&255)<<8,s=((b+1)&255)<<8;
            return Interpolate(Interpolate(grain[t+l],grain[t+r],u),
                               Interpolate(grain[s+l],grain[s+r],u),v);
        }

        // Prefer the clearer side of a contour and limit the length when
        // another control or a block of text is immediately in the way.
        float Clearance(int x,int y,float angle,float limit) {
            float dx=(float)Math.Cos(angle),dy=(float)Math.Sin(angle);
            for (float d=6;d<limit;d+=3) {
                int a=(int)(x+d*dx),b=(int)(y+d*dy);
                if ((uint)a>=w || (uint)b>=h || clutter[Cell(a,b)]>=3) return d;
            }
            return limit;
        }

        // A shallow fan of ice. The rims feed a moving front across a
        // curved sheet. Longitudinal grooves advance at different speeds,
        // with no spine, forks or fixed angular symmetry.
        void Sheet(Edge e,float start,bool focal) {
            int x=e.p%w,y=e.p/w;
            float size=e.size==2?.44f:e.size==3?.68f:1;
            float r=Rand();
            float len=scale*size*(focal?41+37*r:8+44*r*r);
            float lean=Noise(x,y,97);
            float angle=e.normal+1.92f*lean+(Rand()-.5f)*1.27f;
            if (e.kind!=Shape.Perimeter && Rand()<.5f) angle+=Pi;
            float room=Clearance(x,y,angle,len);
            if (room<len && Clearance(x,y,angle+Pi,len)>room) {
                angle+=Pi; room=Clearance(x,y,angle,len);
            }
            len=Min(len,room+4*scale);
            float dx=(float)Math.Cos(angle),dy=(float)Math.Sin(angle);
            float width=len*(.52f+.55f*Rand()),curl=(Rand()-.5f)*.83f;
            float speed=(.0034f+.0022f*Rand())/scale;
            float phase=Rand()*256, strength=(focal?.58f:.29f)+.21f*Rand();
            int radius=(int)(1.35f*len+1);
            for (int py=Math.Max(0,y-radius);py<=Math.Min(h-1,y+radius);py++)
            for (int px=Math.Max(0,x-radius);px<=Math.Min(w-1,x+radius);px++) {
                float along=(px-x)*dx+(py-y)*dy;
                float u=along/len;
                if (u<-.32f || u>1.35f) continue;
                float across=(py-y)*dx-(px-x)*dy-curl*along*u;
                float v=across/(.67f+.58f*u);
                if (Math.Abs(v)>width*1.1f) continue;
                float lateral=v/width;
                float envelope=Max(u,-u*4)+1.23f*lateral*lateral;
                if (envelope>=1.47f) continue;
                float a=along/scale,b=v/scale;
                float tuft=Grain(phase+a*.044f,b*.18f);
                float fibers=Grain(phase+a*.073f,b*.65f+tuft*1.2f);
                float rough=.54f*tuft+.40f*fibers;
                float border=envelope-rough;
                if (border>=1) continue;
                float z=strength*Min(1,(1-border)*1.27f)*(.78f+rough);
                float time=start+speed*(Math.Abs(along)*(1-rough)+.72f*Math.Abs(across));
                int i=py*w+px;
                relief[i]=Max(relief[i],z);
                if (arrivalTime[i]==0 || time<arrivalTime[i]) arrivalTime[i]=time;
            }
        }

        void Crystallize() {
            Perimeter();
            bool[] occupied=new bool[cold.Length];
            // Process the sharpest corners first, then rounded shoulders.
            for (int pass=0;pass<3;pass++)
            foreach (Edge e in edges) {
                int x=e.p%w,y=e.p/w,k=Cell(x,y);
                bool sharp=e.kind==Shape.Corner, bend=e.kind==Shape.Bend;
                bool detail=e.kind==Shape.Detail, frame=e.kind==Shape.Perimeter;
                bool corner=sharp || bend || (frame && (x==0 || x==w-1) && (y==0 || y==h-1));
                if (pass!=(corner?(bend?1:0):2)) continue;
                float t=e.start/1024f;
                float bank=Noise(x,y,17)+Noise(x,y,6)*.5f;
                float width=detail?1.05f:sharp?15:bend?10:frame?7:e.kind==Shape.Outline?3.3f:9;
                if (e.size==2) width*=.53f;
                if (e.size==3) width*=.76f;
                float radius=Max(1.1f,scale*width*(.97f+1.18f*bank+.23f*Rand()));
                Rim(x,y,radius,t,detail?.06f:corner?.79f:frame?.51f:.60f);
                cold[k]=Min(cold[k],t+(detail?.46f:frame?.31f:corner?.17f:.24f));
                if (corner && !occupied[k]) {
                    Sheet(e,t,true);
                    int r=Math.Max(2,(int)(8*scale));
                    for (int b=Math.Max(0,y/Step-r);b<=Math.Min(ny-1,y/Step+r);b++)
                    for (int a=Math.Max(0,x/Step-r);a<=Math.Min(nx-1,x/Step+r);a++) occupied[b*nx+a]=true;
                }
                if (detail) continue;
                float chance=frame?.073f:e.kind==Shape.Outline?.031f:.103f;
                // Group sheets in drifts, leaving stretches of bare rim.
                float drift=Max(.12f,1+1.8f*Noise(x,y,56)+bank);
                if (Rand()<chance*density*drift/scale)
                    Sheet(e,t+.018f+Rand()*.32f,false);
            }
        }

        // Weighted chamfer transform from actual contours, independent of the sheets.
        void Spread() {
            float cost=.0039f*Step/scale, diag=cost*1.414214f;
            for (int dir=1;dir>=-1;dir-=2)
            for (int y=dir>0?0:ny-1;y>=0 && y<ny;y+=dir)
            for (int x=dir>0?0:nx-1;x>=0 && x<nx;x+=dir) {
                int i=y*nx+x,j=i-dir*nx;
                float t=cold[i];
                if ((uint)(x-dir)<nx) t=Min(t,cold[i-dir]+cost);
                if ((uint)j<cold.Length) {
                    t=Min(t,cold[j]+cost);
                    if (x>0) t=Min(t,cold[j-1]+diag);
                    if (x+1<nx) t=Min(t,cold[j+1]+diag);
                }
                cold[i]=t;
            }
        }

        static float Interpolate(float a,float b,float f) { return a+f*(b-a); }
        float Sample(float[] grid,int x,int y,int pitch) {
            int u=x/pitch,v=y/pitch,i=v*nx+u,j=v+1<ny?i+nx:i;
            int next=u+1<nx?1:0;
            float f=(x%pitch)/(float)pitch;
            return Interpolate(Interpolate(grid[i],grid[i+next],f),Interpolate(grid[j],grid[j+next],f),
                (y%pitch)/(float)pitch);
        }
        float Noise(int x,int y,int pitch) { return Sample(noise,x,y,pitch); }
        static byte Pack(float f) { return (byte)(Min(1,Max(0,f))*255+.5f); }

        // Carry time into empty neighbors for bilinear filtering on resize.
        float Arrival(int i,int x,int y,float fallback) {
            if (arrivalTime[i]>0) return arrivalTime[i];
            if (x>0 && arrivalTime[i-1]>0) return arrivalTime[i-1];
            if (x+1<w && arrivalTime[i+1]>0) return arrivalTime[i+1];
            if (y>0 && arrivalTime[i-w]>0) return arrivalTime[i-w];
            if (y+1<h && arrivalTime[i+w]>0) return arrivalTime[i+w];
            return fallback;
        }

        public byte[] Build(Bitmap image) {
            Detect(image);
            Crystallize();
            Spread();
            // Fade the bank where a wide sheet crosses tightly packed
            // strokes, even if its center line passed the clearance test.
            var space=new float[cold.Length];
            for (int y=0;y<ny;y++)
            for (int x=0;x<nx;x++) {
                int count=0;
                for (int b=Math.Max(0,y-1);b<=Math.Min(ny-1,y+1);b++)
                for (int a=Math.Max(0,x-1);a<=Math.Min(nx-1,x+1);a++)
                    count+=clutter[b*nx+a];
                space[y*nx+x]=Min(1,Max(.17f,(38-count)/18f));
            }
            byte[] map=new byte[w*h*4];
            int salt=random.Next();
            Parallel.For(0,h,y=>{
                uint state=(uint)(salt+y*1789);
                for (int x=0;x<w;x++) {
                    state^=state<<13; state^=state>>17; state^=state<<5;
                    float grit=(state&65535)/65535f-.5f;
                    int i=y*w+x;
                    float broad=Noise(x,y,83),medium=Noise(x,y,24),fine=Noise(x,y,5);
                    // Warp and cross two sets of striations. The same ridges
                    // affect timing, translucency and the surface normal.
                    float a=x/scale,b=y/scale;
                    float warp=Grain(a*.029f,b*.029f+71);
                    float u=a+.47f*b+warp*17+3*fine;
                    float v=b-.47f*a+medium*14+2*fine;
                    float flake=Grain(u*.054f,v*.38f);
                    float cross=Grain((u+v)*.31f,(v-u)*.071f+13);
                    float veins=Interpolate(flake,cross,.5f+warp);
                    float texture=.5f+.42f*broad+.36f*medium+.25f*fine+.49f*veins+.22f*grit;
                    float arrival=Sample(cold,x,y,Step);
                    // Compress the long tail on very sparse desktops.
                    float far=Max(0,arrival-.54f);
                    float veil=Min(.54f,arrival)+.34f*far/(far+.34f);
                    veil+=.114f*broad+.084f*medium+.048f*fine+.054f*veins+.024f*grit;
                    float bank=relief[i]*Sample(space,x,y,Step);
                    float irregular=.25f*medium+.21f*fine+.29f*veins+.21f*grit;
                    map[i*4]=Pack(bank*(1+.52f*broad)+irregular*Min(1,bank*4));
                    map[i*4+1]=Pack(Min(.93f,Arrival(i,x,y,arrival)-.145f*irregular));
                    map[i*4+2]=Pack(Min(.86f,Max(.1f,veil)));
                    map[i*4+3]=Pack(texture);
                }
            });
            return map;
        }
    }
}
