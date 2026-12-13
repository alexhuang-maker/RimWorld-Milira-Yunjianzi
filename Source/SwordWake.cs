using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public static partial class BossVfx
    {
        // A short, tapering cloud scroll that unfurls off one side of a pass.
        static readonly Mesh LeftCurl=MakeCurl(-1), RightCurl=MakeCurl(1);
        static Mesh MakeCurl(int sign)
        {
            var v=new System.Collections.Generic.List<Vector3>();
            Vector3 Point(float t,float side)
            {
                float angle=7.85f*t;
                float radius=(1-t)*.88f+.12f+side*.14f*Mathf.Sin(t*Mathf.PI);
                return new Vector3(sign*(1-Mathf.Cos(angle)*radius),0,-Mathf.Sin(angle)*radius);
            }
            for(int i=0;i<24;i++)
            {
                float t=i/24f,u=(i+1)/24f;
                v.Add(Point(t,sign));v.Add(Point(t,-sign));v.Add(Point(u,-sign));v.Add(Point(u,sign));
            }
            return Facets(v,"CloudScroll"+sign);
        }

        // The central silk strand and two fine, offset currents share an
        // arc-length envelope. Each sword owns its points, never its colours.
        internal sealed class SwordWake
        {
            const int Samples=15;
            readonly Vector3[] trace=new Vector3[Samples];
            readonly Vector3[] silk=new Vector3[Samples*2];
            readonly Vector3[] threads=new Vector3[Samples*4];
            readonly Vector3[] spine=new Vector3[Samples*2];
            int count, updated=-1;
            Mesh outer, inner, wisps;

            internal void Record(Vector3 position,float angle)
            {
                position.y=0;
                var hilt=position-Quaternion.AngleAxis(angle,Vector3.up)*Vector3.forward*.56f;
                if(count>0 && (trace[0]-hilt).sqrMagnitude>6.25f)count=0;
                if(count>1)
                {
                    var old=trace[0]-trace[1];
                    var delta=hilt-trace[0];
                    if(Vector3.Dot(old,delta)<-.32f*old.magnitude*delta.magnitude)count=1;
                }
                if(count>0 && (trace[0]-hilt).sqrMagnitude<.0025f)return;
                for(int i=Mathf.Min(Samples-1,count);i>0;i--)trace[i]=trace[i-1];
                trace[0]=hilt;
                count=Mathf.Min(Samples,count+1);
            }

            static Mesh MakeStrip(string name,Vector3[] vertices)
            {
                var mesh=new Mesh{name="YJZ_"+name};
                mesh.MarkDynamic();
                int[] tris=new int[(Samples-1)*6*(vertices.Length/(Samples*2))];
                int index=0;
                for(int row=0;row<vertices.Length;row+=Samples*2)
                for(int i=row;i<row+(Samples-1)*2;i+=2)
                {
                    tris[index++]=i;tris[index++]=i+1;tris[index++]=i+2;
                    tris[index++]=i+2;tris[index++]=i+1;tris[index++]=i+3;
                }
                mesh.vertices=vertices;mesh.triangles=tris;
                return mesh;
            }

            static void Pair(Vector3[] verts,int i,Vector3 center,Vector3 half)
            {
                verts[i*2]=center-half;
                verts[i*2+1]=center+half;
            }

            void Shape(float strength,int index)
            {
                if(outer==null)
                {
                    outer=MakeStrip("CloudMantle",silk);
                    inner=MakeStrip("JadeSpine",spine);
                    wisps=MakeStrip("TwinClouds",threads);
                }
                float distance=0;
                var head=trace[0];
                var normal=Vector3.right;
                for(int i=0;i<Samples;i++)
                {
                    int k=Mathf.Min(i,count-1);
                    if(i>0 && i<count)distance+=Vector3.Distance(trace[k],trace[k-1]);
                    Vector3 axis=trace[Mathf.Max(0,k-1)]-trace[Mathf.Min(count-1,k+1)];
                    if(axis.sqrMagnitude>.00001f)normal=new Vector3(axis.z,0,-axis.x).normalized;
                    float t=Mathf.Clamp01(Mathf.Max(distance/8.4f,i/(float)(count-1)));
                    float fade=1-t;
                    float width=(.48f+.52f*Mathf.Sin(Mathf.PI*Mathf.Sqrt(t)))*fade*strength;
                    float wave=Mathf.Sin(distance*2.4f-Now*.24f+index*1.7f);
                    var p=trace[k]-head;
                    Pair(silk,i,p,normal*(.112f*width));
                    Pair(spine,i,p+normal*(.027f*wave*width),normal*(.037f*width));
                    var bend=normal*(Mathf.Sin(t*Mathf.PI)*strength*(.145f+.085f*wave));
                    Pair(threads,i,p+bend,normal*(.023f*width));
                    Pair(threads,Samples+i,p-bend*.78f,normal*(.016f*width));
                }
                outer.vertices=silk;inner.vertices=spine;wisps.vertices=threads;
                outer.RecalculateBounds();inner.RecalculateBounds();wisps.RecalculateBounds();
            }

            internal void Draw(int index,int realm,float strength)
            {
                if(count<3 || strength<.03f)return;
                if(updated!=Now){Shape(strength,index);updated=Now;}
                var edge=LightningPalette.Edge(realm);
                var core=LightningPalette.Core(realm);
                var head=trace[0].WithY(Over);
                MeshAt(outer,head,Vector3.one,0,Fade(edge,.46f*strength));
                MeshAt(inner,head.WithY(Over+.002f),Vector3.one,0,Fade(core,.97f*strength));
                if(strength<.54f)return;
                MeshAt(wisps,head.WithY(Over+.004f),Vector3.one,0,Fade(core,.77f*strength));
                float curl=((Now+index*7)%16)/16f;
                float lag=curl*(Samples-2);
                int at=(int)lag;
                if(at+1<count)
                {
                    Vector3 along=trace[at]-trace[at+1];
                    Vector3 pos=Vector3.Lerp(trace[at],trace[at+1],lag-at);
                    float yaw=Mathf.Atan2(along.x,along.z)*Mathf.Rad2Deg;
                    float r=(.055f+.25f*curl)*strength;
                    int hand=(index&1)==0?1:-1;
                    var scroll=hand>0?RightCurl:LeftCurl;
                    MeshAt(scroll,pos.WithY(Over+.005f),new Vector3(r,1,r*1.5f),yaw+hand*curl*30,
                        Fade(Color.Lerp(edge,core,.6f),.92f*Mathf.Sin(curl*Mathf.PI)));
                }
                // Detached jade flakes drift out of the braided strand, fixed
                // to the sampled path instead of riding the sword's current yaw.
                for(int j=0;j<3;j++)
                {
                    float u=((Now+index*7+j*5)%15)/15f;
                    float sample=u*(Samples-2);
                    int k=(int)sample;
                    if(k+1>=count)continue;
                    var dir=trace[k]-trace[k+1];
                    var side=new Vector3(dir.z,0,-dir.x).normalized;
                    var p=Vector3.Lerp(trace[k],trace[k+1],sample-k)+side*((j==1?-1:1)*(.10f+.46f*u));
                    var c=j==1?new Color(1f,.83f,.44f):core;
                    float r=.188f*(1-u)*strength;
                    MeshAt(Glint,p.WithY(Over+.006f),new Vector3(r*.56f,1,r*1.62f),index*27+u*115,Fade(c,1-u));
                }
            }

            internal void Clear(){count=0;updated=-1;}
            internal void Release()
            {
                if(outer!=null)Object.Destroy(outer);
                if(inner!=null)Object.Destroy(inner);
                if(wisps!=null)Object.Destroy(wisps);
            }
        }
    }
}
