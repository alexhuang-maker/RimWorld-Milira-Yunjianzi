using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    [StaticConstructorOnStartup]
    internal static class ShenjiSpearArt
    {
        static readonly Material[] flight=new Material[2], wisp=new Material[2];
        static readonly float[] aspect=new float[2], wakeAspect=new float[2];
        static readonly MaterialPropertyBlock tint=new MaterialPropertyBlock();
        static readonly Mesh[] moving=new Mesh[32];
        static readonly Mesh[,] stream=new Mesh[2,48];
        static ShenjiSpearArt()
        {
            for(int i=0;i<2;i++){
                string path="Yunjianzi/Effects/OpeningSpear/"+(i==0?"Lingwei":"Tianjiang");
                flight[i]=MaterialPool.MatFrom(path,ShaderDatabase.TransparentPostLight);
                wisp[i]=MaterialPool.MatFrom(path+"Wake",ShaderDatabase.TransparentPostLight);
                aspect[i]=(float)flight[i].mainTexture.height/flight[i].mainTexture.width;
                wakeAspect[i]=(float)wisp[i].mainTexture.height/wisp[i].mainTexture.width;
            }
            const int n=16;
            for(int frame=0;frame<moving.Length;frame++){
                var v=new Vector3[(n+1)*2];var uv=new Vector2[v.Length];var tri=new int[6*n];
                float phase=frame*Mathf.PI*2/moving.Length;
                for(int j=0;j<=n;j++){
                    float u=j/(float)n,free=(1-u)*(1-u),bend=.16f*free*Mathf.Sin(phase+u*4.6f);
                    v[2*j]=new Vector3(u-.5f,0,bend-.5f);v[2*j+1]=new Vector3(u-.5f,0,bend+.5f);
                    uv[2*j]=new Vector2(u,0);uv[2*j+1]=new Vector2(u,1);
                    if(j==n)continue;int k=2*j,l=6*j;
                    tri[l]=k;tri[l+1]=k+1;tri[l+2]=k+3;tri[l+3]=k;tri[l+4]=k+3;tri[l+5]=k+2;
                }
                var m=new Mesh();m.vertices=v;m.uv=uv;m.triangles=tri;m.RecalculateNormals();m.RecalculateBounds();moving[frame]=m;
            }
            for(int i=0;i<2;i++)for(int f=0;f<48;f++)stream[i,f]=FlowFrame(i,f);
        }
        // A travelling fold crosses the inner cloud bands. The leading edge stays on the flight axis.
        static Mesh FlowFrame(int tier,int f)
        {
            const int cols=24, rows=6;int stride=rows+1;
            var v=new Vector3[(cols+1)*stride];var uv=new Vector2[v.Length];var tri=new int[cols*rows*6];
            float phase=f*(2*Mathf.PI/48f);
            for(int x=0;x<=cols;x++)for(int y=0;y<=rows;y++){
                float u=x/(float)cols,b=y/(float)rows,h=b-.5f;
                float free=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.10f,.92f,u));
                float wave=phase+u*(tier==0?5.9f:4.3f);
                float bend=free*((tier==0?.32f:.23f)*Mathf.Sin(wave)+.09f*Mathf.Sin(2*wave+1.8f*h));
                float spread=1+free*(tier==0?.20f:.40f)*Mathf.Cos(wave+2.5f*h);
                int k=x*stride+y;
                v[k]=new Vector3(u-.5f+.035f*free*Mathf.Cos(wave+4*h),0,bend+h*spread);
                // Ease the painted interior back and forth independently of the outer profile.
                float inside=Mathf.Sin(Mathf.PI*u)*Mathf.Sin(Mathf.PI*b)*free;
                uv[k]=new Vector2(u+.052f*inside*Mathf.Sin(wave-3*h),b+.056f*inside*Mathf.Cos(wave+4*h));
                if(x==cols||y==rows)continue;int z=(x*rows+y)*6;
                tri[z]=k;tri[z+1]=k+1;tri[z+2]=k+stride+1;tri[z+3]=k;tri[z+4]=k+stride+1;tri[z+5]=k+stride;
            }
            var mesh=new Mesh();mesh.vertices=v;mesh.uv=uv;mesh.triangles=tri;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        static Vector3 Along(float a)=>Quaternion.AngleAxis(a,Vector3.up)*Vector3.forward;
        static void Paint(Material mat,Vector3 pos,float a,float width,float height,float alpha,Mesh mesh=null,float lift=0)
        {
            if(alpha<=.015f)return;
            tint.SetColor(ShaderPropertyIDs.Color,new Color(1f,1f,1f,Mathf.Clamp01(alpha)));
            pos.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.01f+lift;
            Graphics.DrawMesh(mesh??moving[Find.TickManager.TicksGame&31],Matrix4x4.TRS(pos,Quaternion.AngleAxis(a-90f,Vector3.up),
                new Vector3(width,1,height)),mat,0,null,0,tint);
        }
        internal static void Spear(Vector3 pos,float a,bool high,float growth,float opacity,bool flying,int age=0)
        {
            int i=high?1:0;float length=(high?3.20f:2.55f)*growth;
            if(!flying){Paint(flight[i],pos,a,length,length*aspect[i],opacity);return;}
            int phase=(int)(age*(high?1.35f:1.60f))%48;
            Paint(flight[i],pos,a,length,length*aspect[i],opacity,stream[i,phase],.004f);
        }
        internal static void Emit(Map map,Vector3 p,Vector3 dir,bool high,int stage,Pawn source=null)
            =>map?.GetComponent<MapComponent_ShenjiSpearArt>()?.Add(p,dir.AngleFlat(),high,stage,source);
        internal static void EmitImpact(Map map,Vector3 p,Vector3 dir,bool high,float radius)
            { if(!SpearMist.Visible(map,p))return;
                SpearMist.Impact(map,p,dir.AngleFlat(),high,radius,0);
                map.GetComponent<MapComponent_ShenjiSpearArt>().Add(p,dir.AngleFlat(),high,1,null,radius);
            }
        internal static void Burst(Vector3 p,float a,bool high,int stage,float t,float radius)
        {
            int i=high?1:0;var d=Along(a);float fade=1-t;
            if(stage==0){float s=t*t*(3-2*t);Spear(p+d*(.25f+.22f*s),a,high,.28f+.47f*s,.15f+.68f*s,false);return;}
            if(stage==2){float w=(high?1.18f:.91f)*(.55f+.45f*fade);Paint(wisp[i],p+d*(t*.55f-.17f),a,w,w*wakeAspect[i],fade);return;}

        }
    }
    public sealed class MapComponent_ShenjiSpearArt : MapComponent
    {
        struct Mark{public Vector3 p;public float a,radius;public bool high;public int stage,born,life;public Pawn source;}
        readonly List<Mark> marks=new List<Mark>();
        public MapComponent_ShenjiSpearArt(Map map):base(map){}
        internal void Add(Vector3 p,float a,bool high,int stage,Pawn source,float radius=0)
        {
            if(marks.Count>=96)marks.RemoveAt(0);
            marks.Add(new Mark{p=p,a=a,radius=radius,high=high,stage=stage,born=Find.TickManager.TicksGame,life=stage==0?18:stage==1?(high?29:23):stage>=3?12:9,source=source});
        }
        public override void MapComponentTick(){
            int now=Find.TickManager.TicksGame;
            for(int i=marks.Count-1;i>=0;i--){var m=marks[i];int age=now-m.born;
                if(age>=m.life){marks.RemoveAt(i);continue;}
                if(m.stage==1 && (age==6 || (m.high && age==14)) && SpearMist.Visible(map,m.p))
                    SpearMist.Impact(map,m.p,m.a,m.high,m.radius,age==6?1:2);
            }
        }
        public override void MapComponentUpdate(){
            int now=Find.TickManager.TicksGame;
            for(int i=marks.Count-1;i>=0;i--){var m=marks[i];int age=now-m.born;if(age>=m.life){marks.RemoveAt(i);continue;}
                if(m.stage==1 || Find.CurrentMap!=map)continue;
                if(m.source!=null){if(!(m.source.stances.curStance is Stance_ShenjiThrow pose) || !pose.focusTarg.IsValid)continue; m.a=(pose.focusTarg.CenterVector3-m.source.DrawPos).AngleFlat();}
                var p=m.source?.Map==map?m.source.DrawPos+Quaternion.AngleAxis(m.a,Vector3.up)*Vector3.forward*.77f:m.p;
                var cell=p.ToIntVec3();if(cell.InBounds(map)&&!cell.Fogged(map)&&Find.CameraDriver.CurrentViewRect.ExpandedBy(3).Contains(cell))
                    ShenjiSpearArt.Burst(p,m.a,m.high,m.stage,age/(float)m.life,m.radius);
            }
        }
    }
}
