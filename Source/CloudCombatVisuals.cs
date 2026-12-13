using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Reuse the boss renderer's unlit tint block. Geometry is local-space and
    // immutable: even a complete warning perimeter is one mesh submission.
    public static partial class BossVfx
    {
        static readonly Color Cinnabar = new Color(.93f,.28f,.19f);
        static readonly Color Ember = new Color(1f,.79f,.49f);
        static readonly Color Lacquer = new Color(.24f,.035f,.085f);
        static readonly Mesh Rim = BandMesh(1,1,.028f);
        static readonly Mesh Segments = BandMesh(8,.78f,.045f);
        static readonly Mesh Blades = Points(4,false);
        static readonly Mesh Splinters = Points(11,true);
        static readonly Mesh Glint = StarMesh();
        static readonly Mesh Sweep = TaperedArc();
        static readonly Mesh Crosshair = WarningMarks(4,false);
        static readonly Mesh Stele = WarningMarks(4,true);
        static readonly Mesh Faults = WarningMarks(8,true);

        static Mesh TaperedArc(float span=2.6f,float thickness=.095f)
        {
            var v=new List<Vector3>();
            for(int i=0;i<36;i++)
            {
                float a=i/36f,b=(i+1)/36f;
                float start=(a-.5f)*span, end=(b-.5f)*span;
                v.Add(Rad(start,1));
                v.Add(Rad(start,1-thickness*Mathf.Sin(a*Mathf.PI)));
                v.Add(Rad(end,1-thickness*Mathf.Sin(b*Mathf.PI)));
                v.Add(Rad(end,1));
            }
            return Facets(v,"Sweep");
        }

        static Mesh WarningMarks(int count,bool solid)
        {
            var v=new List<Vector3>();
            for(int i=0;i<count;i++)
            {
                float a=i*Mathf.PI*2/count;
                Vector3 dir=Rad(a,1),side=Rad(a+Mathf.PI*.5f,1);
                float w=!solid?.022f:count==4?.075f:.048f;
                float tip=solid?.83f:.89f;
                v.Add(dir*1.026f+side*w);
                v.Add(dir*1.026f-side*w);
                v.Add(dir*tip-side*w*.32f);
                v.Add(dir*tip+side*w*.32f);
            }
            return Facets(v,"Marks"+count+solid);
        }

        static Mesh Facets(List<Vector3> points, string name)
        {
            var indices = new List<int>();
            for(int i=0;i<points.Count;i+=4)
            {
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }
            var m = new Mesh {name="YJZ_"+name};
            m.SetVertices(points);
            m.SetTriangles(indices,0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh BandMesh(int parts,float fill,float width)
        {
            var v=new List<Vector3>();
            int steps=96/parts;
            for(int j=0;j<parts;j++)
                for(int i=0;i<steps;i++)
                {
                    float a=(j+fill*i/steps)*2*Mathf.PI/parts;
                    float b=a+fill*2*Mathf.PI/96;
                    v.Add(Rad(a,1));v.Add(Rad(a,1-width));
                    v.Add(Rad(b,1-width));v.Add(Rad(b,1));
                }
            return Facets(v,"Seal"+parts);
        }

        static Mesh Points(int count,bool scatter)
        {
            var v=new List<Vector3>();
            for(int i=0;i<count;i++)
            {
                float a=i*2*Mathf.PI/count+(scatter?.14f*Mathf.Sin(32*i):0);
                float r=scatter?.74f+.23f*Mathf.Cos(11*i):1;
                float w=scatter?.036f:.072f;
                v.Add(Rad(a,r));v.Add(Rad(a-w,r-.09f));
                v.Add(Rad(a,r-(scatter?.26f:.19f)));v.Add(Rad(a+w,r-.09f));
            }
            return Facets(v,"Shards"+count);
        }

        static Mesh StarMesh()
        {
            var v=new List<Vector3>();
            for(int i=0;i<4;i++)
            {
                float a=i*Mathf.PI*.5f;
                v.Add(Rad(a,1));v.Add(Rad(a-.78f,.13f));
                v.Add(Vector3.zero);v.Add(Rad(a+.78f,.13f));
            }
            return Facets(v,"Star");
        }

        static void Stamp(Mesh mesh,Vector3 p,float r,float angle,Color color)
        {
            if(r>.001f)MeshAt(mesh,p,new Vector3(r,1,r),angle,color);
        }

        internal static void Warning(Vector3 p,float radius,float progress,int role,bool airborne=false)
        {
            p.y=AltitudeLayer.MetaOverlays.AltitudeFor();
            float t=Mathf.Clamp01(progress);
            float beat=.5f+.5f*Mathf.Sin(Now*.22f);
            // The outer boundary never contracts. Only the inner seal counts down.
            Stamp(Rim,p,radius,0,Fade(Lacquer,.95f));
            Stamp(Segments,p.WithY(p.y+.002f),radius*.977f,0,Fade(Cinnabar,.76f+t*.24f));
            // Stone pillars, radial cracks and range ticks share the same radius.
            var mark=role==7?Stele:role==5?Faults:Crosshair;
            Stamp(mark,p.WithY(p.y+.006f),radius,role==7?45:0,Ember);
            float inner=radius*(.81f-.59f*t*t);
            if(role==7)
            {
                Stamp(Blades,p.WithY(p.y+.004f),inner,45,Color.Lerp(Cinnabar,Ember,t));
                MeshAt(Segments,p.WithY(p.y+.003f),new Vector3(inner,1,inner),45,Fade(Ember,.56f));
            }
            else
            {
            Stamp(Blades,p.WithY(p.y+.004f),inner,45+90*t,Color.Lerp(Cinnabar,Ember,t));
            Stamp(Segments,p.WithY(p.y+.003f),inner,90*t,Fade(Ember,.35f+.34f*t));
            }
            if(airborne || t>.78f)
                Stamp(Glint,p.WithY(p.y+.005f),.22f+.16f*beat,45,Ember);
            if(airborne)Stamp(Crosshair,p.WithY(p.y+.006f),radius*.72f,0,Ember);
        }

        internal static void Channel(Vector3 start,Vector3 end,float t,bool mend)
        {
            start.y=end.y=Over;
            var edge=mend?new Color(.96f,.36f,.57f):Cinnabar;
            Line(start,end,mend?.065f:.085f,Fade(Lacquer,.84f));
            Line(start.WithY(Over+.002f),end.WithY(Over+.002f),.032f,edge);
            for(int i=0;i<3;i++)
            {
                float u=Mathf.Repeat(t*2+i/3f,1);
                Stamp(Glint,Vector3.Lerp(start,end,u).WithY(Over+.005f),
                    .16f*Mathf.Sin(Mathf.PI*u),45,mend?edge:Ember);
            }
            if(!mend)Stamp(Blades,end,.75f-.38f*t,45,Ember);
        }

        internal static void Gather(Vector3 body,float t,int role)
        {
            body.y=Over;
            float size=role==7?1.58f:role==6?1.24f:1f;
            float reach=size*(1.22f-.76f*t);
            Stamp(Blades,body,reach,45+120*t,Fade(Cinnabar,.68f+.32f*t));
            Stamp(Sweep,body,reach,-110+130*t,Fade(Ember,.32f+.32f*t));
            if(t>.55f)Stamp(Glint,body,.36f*(t-.55f)*2,25,Ember);
        }

        internal static void Fracture(Vector3 p,float size,float t)
        {
            if(t>=1)return;
            p.y=Over;
            float ease=1-(1-t)*(1-t)*(1-t);
            float r=size*(.22f+.82f*ease);
            float angle=(p.x*32+p.z*13)%90;
            Stamp(Segments,p,r,angle+10*t,Fade(Cinnabar,.77f*(1-t)*(1-t)));
            Stamp(Splinters,p.WithY(Over+.003f),r*1.22f,angle,Fade(Lacquer,1-t*t));
            Stamp(Splinters,p.WithY(Over+.006f),r*.94f,angle+16,Fade(Ember,1-ease));
            Stamp(Glint,p,Mathf.Min(1,size)*(1-ease),angle,Ember);
        }

        internal static void Comet(Vector3 p,Quaternion rotation,float length,Color edge,Color core)
        {
            var back=rotation*Vector3.forward;
            back.y=0;
            if(back.sqrMagnitude<.001f)return;
            back.Normalize();
            p.y=Over;
            Line(p,p-back*length,.075f,Fade(edge,.46f));
            Line(p.WithY(Over+.002f),(p-back*(length*.64f)).WithY(Over+.002f),.029f,core);
        }

        internal static void EnemyTrail(Vector3 p,Quaternion rot) => Comet(p,rot,1.3f,Cinnabar,Ember);

        internal static void SanyuanLights(Pawn wearer,float charge,int age)
        {
            int active=age<0?-1:age/SanyuanRules.SweepTicks;
            for(int i=0;i<3;i++)
            {
                float fill=active<0?Mathf.Clamp01(charge*.03f-i):i==active?1f:.17f;
                float pulse=.5f+.5f*Mathf.Sin(Now*.09f+i*2);
                var p=SanyuanAppearance.EmitterPosition(wearer,i);
                p.y=Over;
                SanyuanBeamVfx.Starlight(p,.28f+fill*(.36f+.07f*pulse),i*120f+8f*pulse,.54f+.46f*fill);
            }
        }

        internal static void SwordLight(Vector3 p,Quaternion rot,int realm,float aim,int index)
        {
            var core=LightningPalette.Core(realm);
            var edge=LightningPalette.Edge(realm);
            var along=rot*Vector3.forward;
            if(aim<0)
            {
                float a=Mathf.Atan2(along.x,along.z)*Mathf.Rad2Deg;
                Stamp(Glint,(p+along*.67f).WithY(Over),.13f,a,core);
            }
            else
            {
                var point=(p+along*(.71f-.36f*(1-aim))).WithY(Over);
                Stamp(Glint,point,.12f+aim*.18f,aim*90,core);
                Stamp(Blades,point,.43f-.26f*aim,45*aim,Fade(edge,.74f));
            }
        }

        internal static void SwordCut(Vector3 from,Vector3 p,float size,int realm,float t,bool enemy)
        {
            p.y=from.y=Over;
            var edge=enemy?Cinnabar:LightningPalette.Edge(realm);
            var core=enemy?Ember:LightningPalette.Core(realm);
            var delta=p-from;
            float angle=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
            float fade=(1-t)*(1-t);
            if(delta.sqrMagnitude>1.5f)
            {
                var tail=Vector3.Lerp(from,p,1-fade);
                Line(tail,p,.18f*fade,Fade(edge,.6f*fade));
                Line(tail.WithY(Over+.005f),p.WithY(Over+.005f),.058f*fade,Fade(core,fade));
            }
            if(size>=1f)
            {
                float r=size*(.87f+.46f*(1-fade));
                float yaw=angle-90+38*t;
                Stamp(Sweep,p,r,yaw,Fade(edge,.84f*fade));
                Stamp(Sweep,p.WithY(Over+.005f),r*.91f,yaw-12,Fade(core,.72f*fade));
                if(!enemy && delta.sqrMagnitude>3)
                {
                    Stamp(Blades,from,.87f-.47f*t,70*t,Fade(edge,fade));
                    Stamp(Segments,from,.84f+.47f*t,30*t,Fade(core,.6f*fade));
                }
            }
            var k=size*fade;
            MeshAt(Glint,p,new Vector3(k*.45f,1,k*1.27f),angle+28,Fade(core,1-t));
            Stamp(Splinters,p.WithY(Over+.004f),size*(1.3f-fade),angle+12*t,Fade(edge,fade));
        }
    }

    public sealed class MapComponent_CloudCuts : MapComponent
    {
        struct Cut {public Vector3 from,to;public int born,realm;public float scale;public bool hostile;}
        readonly List<Cut> cuts=new List<Cut>(48);
        public MapComponent_CloudCuts(Map map):base(map){}
        internal static void Play(Map map,Vector3 from,Vector3 to,float scale,int realm,bool hostile=false)
        {
            if(map==null || map!=Find.CurrentMap)return;
            var list=map.GetComponent<MapComponent_CloudCuts>().cuts;
            int now=Find.TickManager.TicksGame;
            for(int i=list.Count-1;i>=0;i--)
            {
                var old=list[i];
                if(now-old.born>3)break;
                if(old.hostile==hostile && old.scale>=scale && (old.to-to).sqrMagnitude<.16f)return;
            }
            if(list.Count>=48)list.RemoveAt(0);
            list.Add(new Cut{from=from,to=to,scale=scale,born=now,realm=realm,hostile=hostile});
        }
        public override void MapComponentUpdate()
        {
            if(Find.CurrentMap!=map)return;
            int now=Find.TickManager.TicksGame;
            for(int i=cuts.Count-1;i>=0;i--)
            {
                var c=cuts[i];
                float t=(now-c.born)/(c.scale<1?12f:18f);
                if(t>=1){cuts.RemoveAt(i);continue;}
                var cell=c.to.ToIntVec3();
                var start=c.from.ToIntVec3();
                if(!cell.InBounds(map)||cell.Fogged(map)||!start.InBounds(map)||start.Fogged(map))continue;
                BossVfx.SwordCut(c.from,c.to,c.scale,c.realm,t,c.hostile);
            }
        }
    }
}
