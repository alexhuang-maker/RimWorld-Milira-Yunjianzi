using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Cosmetic events only. They never change the medicine clock, consume Rand or enter saves.
    public sealed partial class MedicineTraces : MapComponent
    {
        private sealed class Trace
        {
            internal Thing target;
            internal Vector3 position;
            internal Stitch kind;
            internal float start;
            internal int rank,seal=-1;
            internal float Lifetime=>rank==0?.82f:rank==1?.45f:.63f;
        }

        private const int MaxTraces = 24;
        private readonly List<Trace> marks = new List<Trace>(MaxTraces);
        private float clock;

        public MedicineTraces(Map map) : base(map) { }

        internal static void Show(Thing target, Stitch kind)
        {
            if (target?.Spawned != true || target.Map != Find.CurrentMap || Find.CameraDriver==null) return;
            target.Map.GetComponent<MedicineTraces>()?.Add(target,kind);
        }

        private void Add(Thing target, Stitch kind)
        {
            // Camera jumps take effect at draw time. Never drop a visible proc
            // just because the previous frame was looking somewhere else.
            if (!target.Position.InBounds(map) || target.Position.Fogged(map)) return;
            for (int i=marks.Count-1;i>=0;i--)
            {
                var old=marks[i];
                if (clock-old.start>.18f) break;
                if (old.rank!=0 || old.kind!=kind) continue;
                if (old.target==target) return;

            }
            for(int i=marks.Count-1;i>=0;i--)
                if(marks[i].rank is 1 or 2 && marks[i].target==target) marks.RemoveAt(i);
            if (marks.Count>=MaxTraces) marks.RemoveAt(0);
            marks.Add(new Trace{target=target,position=target.DrawPos,kind=kind,start=clock});
        }

        private bool Visible(IntVec3 cell) => cell.InBounds(map) && !cell.Fogged(map) &&
            Find.CameraDriver.CurrentViewRect.ExpandedBy(1).Contains(cell);

        public override void MapComponentUpdate()
        {
            // Keep per-effect display cooldowns running between flashes and at high game speed.
            if (!Find.TickManager.Paused) clock+=Mathf.Min(.08f,Time.unscaledDeltaTime);
            if (marks.Count==0) return;
            if (map!=Find.CurrentMap) { marks.Clear();return; }
            for (int i=marks.Count-1;i>=0;i--)
            {
                var m=marks[i];
                if (clock-m.start>=m.Lifetime || (m.target.Spawned && m.target.Map!=map))
                {marks.RemoveAt(i);continue;}
                if (m.target.Spawned) m.position=m.target.DrawPos;
            }
        }

        public override void MapComponentDraw()
        {
            if (marks.Count==0 || map!=Find.CurrentMap) return;
            MedicineInk.Begin();
            foreach(var m in marks)
            {
                float age=clock-m.start;
                if(!Visible(m.position.ToIntVec3()))continue;
                if(m.rank==0)
                {
                    if(age<.82f) MedicineInk.Paint(m.kind,m.position,age/.82f);
                }
                else
                {
                    float duration=m.rank==1?.45f:.63f;
                    if(age<duration) MedicineInk.PaintCombat(m.kind,m.seal,m.position,age/duration,m.rank==1);
                }
            }
            MedicineInk.Flush();
        }
    }

    // A single translucent brush atlas. Each strip contains its own coloured rim
    // and ivory centre, with intensity encoded along its vertical axis.
    [StaticConstructorOnStartup]
    internal static partial class MedicineInk
    {
        private static readonly Color[] inks={
            new Color(1f,.67f,.24f),new Color(.35f,.98f,.73f),new Color(.36f,.83f,1f)
        };
        private static readonly Material paper=Brush();
        private static readonly Mesh mesh=new Mesh {name="YJZ medicine strokes"};
        private static readonly List<Vector3> points=new List<Vector3>(2048);
        private static readonly List<Vector2> coords=new List<Vector2>(2048);
        private static readonly List<int> indices=new List<int>(6144);
        private static readonly float height=AltitudeLayer.MoteOverhead.AltitudeFor()+.023f;
        private static Vector3 at;
        private static int tone;
        private static float fade;
        private static int Tone(Stitch kind)=>RobePath.School((int)kind)-1;
        private static Material Brush()
        {
            var texture=new Texture2D(64,96,TextureFormat.RGBA32,false)
                {name="YJZ medicine ink",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color[64*96];
            for (int i=0;i<pixels.Length;i++)
            {
                float x=(i%64-31.5f)/31.5f;
                float core=Mathf.Exp(-38*x*x);
                Color c=Color.Lerp(inks[i/2048],new Color(1f,1f,.88f),core*.85f);
                float edge=Mathf.Exp(-13*(Mathf.Abs(x)-.47f)*(Mathf.Abs(x)-.47f));
                c=Color.Lerp(c,new Color(.015f,.08f,.09f),Mathf.SmoothStep(0,1,(Mathf.Abs(x)-.26f)*4f));
                c.a=(i/64%32)/31f*(.62f*core+.37f*Mathf.Exp(-5*x*x)+.26f*edge);
                pixels[i]=c;
            }
            texture.SetPixels(pixels);
            texture.Apply(false,true);
            return MaterialPool.MatFrom(texture,ShaderDatabase.TransparentPostLight,Color.white);
        }

        internal static void Begin(){points.Clear();coords.Clear();indices.Clear();}
        internal static void Flush()
        {
            if (indices.Count==0) return;
            mesh.Clear();
            mesh.SetVertices(points);mesh.SetUVs(0,coords);mesh.SetTriangles(indices,0);
            Graphics.DrawMesh(mesh,Matrix4x4.identity,paper,0);
        }

        private static Vector3 V(float x,float z)=>new Vector3(x,0,z);
        private static Vector3 Rad(float a)=>V(Mathf.Cos(a),Mathf.Sin(a));

        private static void Stroke(Vector3 a,Vector3 b,Vector3 c,float width=.085f,float alpha=1f,int steps=10)
        {
            for(int i=0;i<=steps;i++)
            {
                float u=i/(float)steps,press=Mathf.Sin(Mathf.PI*u);
                var l=Vector3.Lerp(a,b,u);var r=Vector3.Lerp(b,c,u);
                var p=at+Vector3.Lerp(l,r,u);var d=r-l;
                var n=V(-d.z,d.x).normalized*(1.16f*width*(.13f+.87f*press));
                float v=(tone*32+.5f+31*Mathf.Clamp01(fade*alpha*press))/96f;
                int k=points.Count;
                points.Add(p-n);points.Add(p+n);coords.Add(new Vector2(0,v));coords.Add(new Vector2(1,v));
                if (i==0) continue;
                indices.Add(k-2);indices.Add(k-1);indices.Add(k);
                indices.Add(k);indices.Add(k-1);indices.Add(k+1);
            }
        }
        private static void Line(Vector3 a,Vector3 b,float w=.085f)=>Stroke(a,(a+b)*.5f,b,w,1,4);
        private static void Spark(Vector3 p,float size)
        {
            Line(p-V(size,0),p+V(size,0),size*.42f);
            Line(p-V(0,size*1.4f),p+V(0,size*1.4f),size*.38f);
        }

        internal static void Paint(Stitch kind, Vector3 point,float t)
        {
            at=point;at.y=height;tone=Tone(kind);
            fade=Mathf.SmoothStep(0,1,t/.12f)*Mathf.SmoothStep(0,1,(1-t)/.46f);
            float u=1-(1-t)*(1-t), arc=Mathf.Sin(Mathf.PI*t);
            float r;
            switch(kind)
            {
                case Stitch.GoldThread: // Two strands draw tight across the seam.
                    r=.67f-.25f*u;
                    for(int s=-1;s<=1;s+=2)
                        Stroke(V(-r,.34f*s),V(.12f,.48f*s*(1-u)),V(r,-.34f*s));
                    Spark(V((u-.5f)*.52f,0),.16f);
                    break;
                case Stitch.Rekindle: // Lift a pair of shield edges.
                    for(int s=-1;s<=1;s+=2)
                    {
                        var top=V(s*(.42f+.12f*arc),.10f+.32f*u);
                        Stroke(V(0,-.55f),V(.56f*s,-.35f),top,.11f);
                        Line(top,V(0,top.z+.11f),.066f);
                    }
                    break;
                case Stitch.Torch: // Paired shots meet at the mark.
                    r=.45f*(1-u);
                    for(int s=-1;s<=1;s+=2)
                        Stroke(V(s*(.67f+r),.48f),V(.32f*s,.51f),V(r*s,-.04f),.12f);
                    Spark(V(0,-.04f),.21f*arc);
                    break;
                case Stitch.ShareScent:
                    for(int i=-1;i<=1;i++)
                    {
                        var root=V(0,-.37f);
                        float angle=1.57f+i*(.36f+.72f*u);
                        var d=Rad(angle)*(.52f+.21f*u);
                        var side=Rad(angle+1.57f)*.23f;
                        Stroke(root,root+d*.52f+side,root+d,.061f);
                        Stroke(root,root+d*.52f-side,root+d,.061f);
                    }
                    break;
                case Stitch.ThunderSeed:
                    for(int s=-1;s<=1;s+=2)
                    {
                        var pivot=V(.35f*s,.09f+t*.14f);
                        Line(pivot+V(.23f*s,.32f),pivot,.093f);
                        Line(pivot,pivot+V(.16f*s,.02f),.066f);
                        Line(pivot+V(.16f*s,.02f),pivot+V(-.08f*s,-.37f),.105f);
                    }
                    break;
                case Stitch.Salve:
                    r=.68f-.30f*u;
                    for(int s=-1;s<=1;s+=2)
                        Stroke(V(-r*s,-.12f*s),V(-.75f*r*s,.99f*r*s),V(.66f*r*s,.09f*s),.10f);
                    Spark(V(0,.05f),.16f*arc);
                    break;
                case Stitch.Aftertaste:
                    // The wearer's pale robe hides a blue stroke across the torso.
                    // Draw the drop outside the sleeve and let it drift back in.
                    at+=V(.78f-.23f*u,.03f);
                    var tip=V(0,.22f+.28f*u);
                    for(int s=-1;s<=1;s+=2)
                        Stroke(tip,V(.68f*s,-.52f+.15f*u),V(0,-.4f+.15f*u),.103f);
                    Spark(V(0,-.23f+.30f*u),.13f);
                    break;
                case Stitch.Lingering:
                    for(int s=-1;s<=1;s+=2)
                    {
                        var root=V(s*.36f,-.38f+.28f*u);
                        Stroke(root,root+V(-.37f*s,.23f),root+V(.04f*s,.49f),.083f);
                        Stroke(root+V(.04f*s,.49f),root+V(.22f*s,.65f),root+V(.03f*s,.82f),.056f);
                    }
                    break;
                case Stitch.Blend:
                    for(int i=0;i<3;i++)
                    {
                        tone=i;
                        float angle=1.57f+2.0944f*i+u*.68f;
                        var bud=Rad(angle)*(.58f-.45f*u);
                        Stroke(Rad(angle-1.35f)*.56f,Rad(angle-.7f)*.85f,bud,.092f);
                        Spark(bud,.12f);
                    }
                    break;
            }
        }
    }
}
