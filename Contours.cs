using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading.Tasks;

namespace FrostyDesktop
{
    internal sealed partial class Growth
    {
        enum Shape : byte { Detail, Straight, Bend, Corner, Outline, Perimeter }
        struct Edge {
            public int p;
            public float normal;
            public Shape kind;
            public byte size;
            public int start;
        }
        readonly List<Edge> edges=new List<Edge>();
        // A cell's edge count also tells a growing crystal which side is clear.
        readonly int[] clutter;

        // Take the strongest colour channel's Sobel vector. A blue title bar
        // against a dark background may have almost no luminance contrast.
        unsafe void Gradients(Bitmap source,short[] dx,short[] dy,int[] magnitude) {
            BitmapData bits=source.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try {
                Parallel.For(1,h-1,y=>{
                    int s=bits.Stride;
                    byte* row=(byte*)bits.Scan0+y*s;
                    for (int x=1;x<w-1;x++) {
                        int i=y*w+x, best=0;
                        byte* q=row+4*x;
                        for (int c=0;c<3;c++,q++) {
                            int a=q[4-s]-q[s-4], b=q[s+4]-q[-s-4];
                            int gx=a+b+2*(q[4]-q[-4]),gy=b-a+2*(q[s]-q[-s]);
                            int v=gx*gx+gy*gy;
                            if (v<=best) continue;
                            best=v; dx[i]=(short)gx; dy[i]=(short)gy;
                        }
                        magnitude[i]=best;
                    }
                });
            } finally { source.UnlockBits(bits); }
        }

        // Index by pixel. Zero = flat/rejected, -1 = weak, positive = accepted.
        // Hysteresis also admits a long low-contrast UI separator on its own.
        void Detect(Bitmap source) {
            int[] mag=new int[w*h], index=new int[w*h];
            short[] dx=new short[w*h],dy=new short[w*h];
            Gradients(source,dx,dy,mag);
            var points=new List<int>();
            for (int y=1;y<h-1;y++)
            for (int x=1;x<w-1;x++) {
                int i=y*w+x, v=mag[i];
                if (v<22*22) continue;
                int ax=Math.Abs((int)dx[i]),ay=Math.Abs((int)dy[i]);
                int d=ay*10<=ax*4?1:ax*10<=ay*4?w:dx[i]*dy[i]>0?w+1:w-1;
                if (v<=mag[i-d] || v<mag[i+d]) continue;
                index[i]=-1;
                points.Add(i);
                clutter[Cell(x,y)]++;
            }

            int[] neighbor={-w-1,-w,-w+1,-1,1,w-1,w,w+1};
            var flood=new Queue<int>();
            int run=Math.Max(9,(int)(15*scale));
            // Distance along the connected outline to a reliable axis-aligned
            // segment. This ties curved button ends to their long flat sides.
            var reach=new byte[w*h];
            foreach (int i in points) {
                int ax=Math.Abs((int)dx[i]),ay=Math.Abs((int)dy[i]);
                bool horizontal=ay>ax*5, vertical=ax>ay*5;
                if (horizontal || vertical) {
                    int d=horizontal?1:w,count=1;
                    for (int dir=-d;dir<=d;dir+=2*d)
                    for (int j=i+dir;count<run && index[j]!=0;j+=dir) {
                        if (horizontal?Math.Abs(dx[j])*5>=Math.Abs(dy[j]):Math.Abs(dy[j])*5>=Math.Abs(dx[j])) break;
                        count++;
                    }
                    if (count>=run) reach[i]=(byte)Math.Max(15,31*scale);
                }
            }
            // Measure each component during hysteresis. A tall stem in a
            // letter can pass the straight-run test but has a tiny outline.
            var component=new List<int>();
            foreach (int seed in points) {
                if (index[seed]>0 || (reach[seed]==0 && mag[seed]<76*76)) continue;
                component.Clear();
                component.Add(seed);
                index[seed]=1;
                int left=w,right=0,top=h,bottom=0;
                for (int k=0;k<component.Count;k++) {
                    int i=component[k], x=i%w,y=i/w;
                    left=Math.Min(x,left); right=Math.Max(x,right);
                    top=Math.Min(y,top); bottom=Math.Max(y,bottom);
                    foreach (int d in neighbor) {
                        int j=i+d;
                        if (index[j]==-1) { index[j]=1; component.Add(j); }
                    }
                }
                float extent=Math.Max(right-left,bottom-top)/scale;
                bool glyph=extent<21 || (extent<29 && Math.Min(right-left,bottom-top)<17*scale);
                int size=glyph?1:extent<72?2:extent<230?3:4;
                foreach (int i in component) index[i]=size;
            }
            foreach (int i in points) if (reach[i]>0) flood.Enqueue(i);
            while (flood.Count>0) {
                int i=flood.Dequeue();
                foreach (int d in neighbor) {
                    int j=i+d;
                    if (index[j]>0 && reach[j]+1<reach[i]) {
                        reach[j]=(byte)(reach[i]-1); flood.Enqueue(j);
                    }
                }
            }

            int radius=Math.Max(3,(int)(5*scale));
            int span=(int)Math.Max(15,31*scale);
            foreach (int i in points) {
                if (index[i]<=0) continue;
                int x=i%w,y=i/w;
                // Reject busy patches before evaluating the local tensor.
                // Long runs survive even when there is texture on one side.
                int neighbors=0;
                for (int b=Math.Max(0,y/Step-1);b<=Math.Min(ny-1,y/Step+1);b++)
                for (int a=Math.Max(0,x/Step-1);a<=Math.Min(nx-1,x/Step+1);a++)
                    neighbors+=clutter[b*nx+a];
                if (reach[i]==0 && (neighbors>36 || (neighbors>21 && mag[i]<220*220))) {
                    index[i]=0; continue;
                }

                // Shi-Tomasi on unit normals. A turn produces two significant
                // eigenvalues even where the two edges have unequal contrast.
                float xx=0,xy=0,yy=0;
                for (int b=Math.Max(1,y-radius);b<=Math.Min(h-2,y+radius);b++)
                for (int a=Math.Max(1,x-radius);a<=Math.Min(w-2,x+radius);a++) {
                    int j=b*w+a;
                    if (index[j]<=0) continue;
                    float inv=1f/mag[j];
                    xx+=dx[j]*dx[j]*inv;
                    xy+=dx[j]*dy[j]*inv;
                    yy+=dy[j]*dy[j]*inv;
                }
                float small=.5f*(xx+yy-(float)Math.Sqrt((xx-yy)*(xx-yy)+4*xy*xy));
                bool diagonal=Math.Min(Math.Abs(dx[i]),Math.Abs(dy[i]))>.28f*Math.Max(Math.Abs(dx[i]),Math.Abs(dy[i]));
                Shape kind=Shape.Detail;
                int size=index[i];
                if (size>1 && reach[i]>0 && neighbors<30) {
                    bool horizontal=Math.Abs(dy[i])>Math.Abs(dx[i]);
                    bool junction=(horizontal?(x==1 || x==w-2):(y==1 || y==h-2)) && reach[i]==span;
                    if (junction || small>radius*.52f) kind=Shape.Corner;
                    else if (small>.27f || diagonal) kind=Shape.Bend;
                    else kind=reach[i]==span?Shape.Straight:Shape.Outline;
                } else if (size>1 && neighbors<=18 && xx+yy>=radius*1.65f && mag[i]>135*135)
                    kind=Shape.Outline;

                // Times in 1/1024 of a cycle. Sparse seeds leave room for the
                // front to actually travel instead of lighting a whole line.
                int t=1024;
                switch (kind) {
                    case Shape.Corner: t=random.Next(3,36); break;
                    case Shape.Bend: t=Rand()<.26f?random.Next(20,95):175; break;
                    case Shape.Straight: t=Rand()<1/(158*scale)?random.Next(32,151):random.Next(214,307); break;
                    case Shape.Outline: t=random.Next(149,376); break;
                    case Shape.Detail: t=random.Next(303,575); break;
                }
                edges.Add(new Edge{p=i,normal=(float)Math.Atan2(dy[i],dx[i]),kind=kind,start=t,size=(byte)size});
                index[i]=edges.Count;
            }
            Travel(index,neighbor);
        }

        // Bucketed shortest paths on the eight-connected edge graph. No
        // shortcut across empty space between neighboring panels.
        void Travel(int[] index,int[] neighbor) {
            var times=new List<int>[1025];
            for (int t=0;t<times.Length;t++) times[t]=new List<int>();
            for (int k=0;k<edges.Count;k++) times[edges[k].start].Add(k);
            for (int t=0;t<times.Length;t++) foreach (int k in times[t]) {
                Edge e=edges[k];
                if (e.start!=t) continue;
                foreach (int d in neighbor) {
                    int j=index[e.p+d]-1;
                    if (j<0) continue;
                    Edge next=edges[j];
                    int cost=(int)Math.Max(1,Math.Round((d==1 || d==-1 || Math.Abs(d)==w?1.12:1.59)/scale));
                    int arrival=t+cost;
                    if (next.kind==Shape.Detail) arrival=Math.Max(245,arrival+3);
                    if (arrival>=next.start) continue;
                    next.start=arrival; edges[j]=next;
                    times[arrival].Add(j);
                }
            }
        }
    }
}
