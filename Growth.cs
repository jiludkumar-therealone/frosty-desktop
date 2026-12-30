using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;

namespace FrostyDesktop
{
    // Times are fractions of a freeze. The CPU solves propagation once, then
    // the GPU advances the rim, prisms and film independently of frame rate.
    internal sealed partial class Growth
    {
        const int Step=4;
        const float Pi=3.14159265f;
        readonly int w,h,nx,ny;
        readonly float scale,density;
        readonly Random random;
        readonly float[] cold,tip,relief,noise;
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
            cold=new float[nx*ny];
            clutter=new int[cold.Length];
            noise=new float[cold.Length];
            relief=new float[w*h];
            tip=new float[w*h];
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
                float z=height*(1-d)*(.78f+.44f*Rand());
                float arrival=t+.24f*d*d+.028f*d;
                relief[i]=Max(relief[i],z);
                if (tip[i]==0 || arrival<tip[i]) tip[i]=arrival;
            }
        }

        // Faceted hexagonal arms share the same lattice. Rasterize only the
        // strip around each arm. Child clocks start where the parent reaches
        // the fork. There are no free-floating seeds in the panel interiors.
        void Arm(float x,float y,float angle,float length,float radius,float start,float duration,int depth,float power) {
            if (start>=.94f || length<1.15f) return;
            float dx=(float)Math.Cos(angle),dy=(float)Math.Sin(angle);
            float endX=x+dx*length,endY=y+dy*length;
            float pad=radius+1;
            int top=Math.Max(0,(int)(Min(y,endY)-pad)),bottom=Math.Min(h-1,(int)(Max(y,endY)+pad));
            int left=Math.Max(0,(int)(Min(x,endX)-pad)),right=Math.Min(w-1,(int)(Max(x,endX)+pad));
            float strip=pad/Max(.001f,Math.Abs(dy));
            float inv=1/length, bias=Rand()*.34f-.17f;
            for (int py=top;py<=bottom;py++) {
                int first=left,last=right;
                if (Math.Abs(dy)>.05f && length>10) {
                    float center=x+(py-y)*dx/dy;
                    first=Math.Max(first,(int)(center-strip));
                    last=Math.Min(last,(int)(center+strip));
                }
                float along=(first-x)*dx+(py-y)*dy;
                float across=(py-y)*dx-(first-x)*dy;
                int i=py*w+first;
                for (int px=first;px<=last;px++,i++,along+=dx,across-=dy) {
                    float u=along*inv;
                    if (u<0 || u>=1) continue;
                    float width=.76f+radius*(1-u*.54f)*Min(1,(1-u)*6);
                    if (Math.Abs(across)>=width) continue;
                    float v=across/width;
                    float height=power*(1-.74f*Math.Abs(v-bias))*(1-.35f*u)*Min(1,(width-Math.Abs(across))*1.35f);
                    float time=start+duration*u+.012f*Math.Abs(v);
                    relief[i]=Max(relief[i],height);
                    if (tip[i]==0 || time<tip[i]) tip[i]=time;
                }
            }
            if (depth==0 || length<5) return;
            float spacing=Max(2,scale*(depth==2?4.7f:3.1f))*inv;
            float lean=Rand()*.85f-.425f;
            for (float u=.08f+.16f*Rand();u<.94f;u+=spacing*(.64f+.65f*Rand())) {
                float size=(.21f+.31f*Rand())*(1-.72f*u);
                for (int sign=-1;sign<=1;sign+=2) {
                    if (Rand()<.13f) continue;
                    float fraction=size*(.67f+.55f*Rand())*(1+sign*lean);
                    Arm(x+length*u*dx,y+length*u*dy,angle+sign*Pi/3,length*fraction,
                        radius*.56f,start+duration*u,duration*fraction*1.24f,depth-1,power*.82f);
                }
            }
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

        void Cluster(Edge e,float t,bool focal) {
            int x=e.p%w,y=e.p/w;
            bool tiny=e.kind==Shape.Detail;
            float size=Rand();
            float factor=e.size==2?.43f:e.size==3?.64f:1;
            float len=scale*(focal?33+size*43:tiny?2+size*4:4+size*size*size*42)*factor;
            float a=e.normal+(Rand()-.5f)*.94f;
            if (e.kind!=Shape.Perimeter && Rand()<.5f) a+=Pi;
            float room=Clearance(x,y,a,len);
            if (room<len && Clearance(x,y,a+Pi,len)>room) { a+=Pi; room=Clearance(x,y,a,len); }
            len=Min(len,room+(focal?7:2)*scale);
            float speed=(.0038f+.0027f*Rand())/scale;
            int arms=focal?6:len>16*scale?3:1;
            for (int j=0;j<arms;j++) {
                float angle=a+((j+1)/2)*(j%2==0?1:-1)*Pi/3;
                float l=len*(j==0?1:(.24f+Rand()*.58f));
                if (j!=0) l=Min(l,Clearance(x,y,angle,l)+4*scale);
                Arm(x,y,angle,l,.25f+l*.027f,t,l*speed,l>=17*scale?2:1,
                    (tiny?.17f:.34f)+Rand()*.22f);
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
                float width=detail?1.05f:sharp?10:bend?6.6f:frame?3.6f:e.kind==Shape.Outline?2.5f:5.6f;
                if (e.size==2) width*=.53f;
                if (e.size==3) width*=.76f;
                float radius=Max(1.1f,scale*width*(.98f+.8f*bank+.23f*Rand()));
                Rim(x,y,radius,t,detail?.13f:corner?.56f:frame?.33f:.44f);
                cold[k]=Min(cold[k],t+(detail?.46f:frame?.31f:corner?.17f:.24f));
                if (corner && !occupied[k]) {
                    Cluster(e,t,true);
                    int r=Math.Max(2,(int)(8*scale));
                    for (int b=Math.Max(0,y/Step-r);b<=Math.Min(ny-1,y/Step+r);b++)
                    for (int a=Math.Max(0,x/Step-r);a<=Math.Min(nx-1,x/Step+r);a++) occupied[b*nx+a]=true;
                }
                float chance=detail?.018f:frame?.068f:e.kind==Shape.Outline?.035f:.178f;
                // Group branches in drifts, leaving stretches of bare rim.
                float drift=Max(.12f,1+1.8f*Noise(x,y,56)+bank);
                if (Rand()<chance*density*drift/scale)
                    Cluster(e,t+.025f+Rand()*(detail?.19f:.375f),false);
            }
        }

        // Weighted chamfer transform from actual contours, never from tips.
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
            if (tip[i]>0) return tip[i];
            if (x>0 && tip[i-1]>0) return tip[i-1];
            if (x+1<w && tip[i+1]>0) return tip[i+1];
            if (y>0 && tip[i-w]>0) return tip[i-w];
            if (y+1<h && tip[i+w]>0) return tip[i+w];
            return fallback;
        }

        public byte[] Build(Bitmap image) {
            Detect(image);
            Crystallize();
            Spread();
            byte[] map=new byte[w*h*4];
            int salt=random.Next();
            Parallel.For(0,h,y=>{
                uint state=(uint)(salt+y*1789);
                for (int x=0;x<w;x++) {
                    state^=state<<13; state^=state>>17; state^=state<<5;
                    float grit=(state&65535)/65535f-.5f;
                    int i=y*w+x;
                    float broad=Noise(x,y,83),medium=Noise(x,y,24),fine=Noise(x,y,5);
                    float texture=.5f+.42f*broad+.26f*medium+.28f*fine+.21f*grit;
                    float arrival=Sample(cold,x,y,Step);
                    // Compress the long tail on very sparse desktops.
                    float far=Max(0,arrival-.54f);
                    float veil=Min(.54f,arrival)+.34f*far/(far+.34f);
                    veil+=.114f*broad+.084f*medium+.052f*fine+.028f*grit;
                    map[i*4]=Pack(relief[i]*(1+.42f*grit));
                    map[i*4+1]=Pack(Min(.94f,Arrival(i,x,y,arrival)+.012f*grit));
                    map[i*4+2]=Pack(Min(.86f,Max(.1f,veil)));
                    map[i*4+3]=Pack(texture);
                }
            });
            return map;
        }
    }
}
