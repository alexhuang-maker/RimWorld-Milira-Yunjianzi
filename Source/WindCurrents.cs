using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class WindMap
    {
        // Draw-only events. Nothing here advances the simulation or consumes its random stream.
        private enum Flow { Trace, Edge, Pass, Fork, Lift, Parry, Sweep, Drag, Suspended }
        private struct Gust
        {
            public Flow kind;
            public Vector3 from,to;
            public int start,life,who;
        }
        private readonly List<Gust> gusts=new List<Gust>(48);
        private void Whirl(Flow kind,Vector3 from,Vector3 to,int life,int who=0)
        {
            if(map!=Find.CurrentMap || !to.InBounds(map) || to.ToIntVec3().Fogged(map))return;
            if(gusts.Count>=48)gusts.RemoveAt(0);
            gusts.Add(new Gust { kind=kind,from=from,to=to,start=HolyLight.Now,life=life,who=who });
        }
        internal void Shear(Pawn p,Vector3 from,bool edge)
        {
            // A simultaneous volley reads as one stroke. A true edge replaces a faint sword trace.
            for(int i=gusts.Count-1;i>=0;i--)
            {
                var g=gusts[i];
                if(HolyLight.Now-g.start>=12)break;
                if(g.who!=p.thingIDNumber || (g.kind!=Flow.Edge && g.kind!=Flow.Trace))continue;
                if(!edge || g.kind==Flow.Edge)return;
                gusts.RemoveAt(i);
                break;
            }
            Whirl(edge?Flow.Edge:Flow.Trace,from,p.DrawPos,edge?28:19,p.thingIDNumber);
        }
        internal void Drag(Pawn p,Vector3 from,Vector3 to)
        {
            if(map!=Find.CurrentMap)return;
            Whirl(Flow.Drag,from,to,PullTicks,p.thingIDNumber);
            lastDragTick=HolyLight.Now;
        }
        internal void Suspend(Pawn pawn,int ticks)
        {
            if(map!=Find.CurrentMap)return;
            lastDragTick=HolyLight.Now;
            for(int i=gusts.Count-1;i>=0;i--)
            {
                var g=gusts[i];
                if(g.kind!=Flow.Suspended || g.who!=pawn.thingIDNumber)continue;
                g.life=HolyLight.Now-g.start+ticks+SettleTicks;
                g.to=pawn.Position.ToVector3Shifted();
                gusts[i]=g;
                return;
            }
            var at=pawn.Position.ToVector3Shifted();
            Whirl(Flow.Suspended,at,at,ticks+SettleTicks,pawn.thingIDNumber);
        }
        internal void Unfurl(Vector3 at)=>Whirl(Flow.Sweep,at,at,40);
        internal void Fork(Vector3 from,Vector3 to)=>Whirl(Flow.Fork,from,to,23);
        internal void Lift(Pawn p)=>Whirl(Flow.Lift,p.DrawPos,p.DrawPos,32);
        private void DrawGusts(int now,CellRect view)
        {
            for(int i=gusts.Count-1;i>=0;i--)
            {
                var g=gusts[i];
                int age=now-g.start;
                if(age<0 || age>=g.life){gusts.RemoveAt(i);continue;}
                float u=(float)age/g.life;
                bool stream=g.kind is Flow.Pass or Flow.Fork or Flow.Drag;
                var at=stream ? Vector3.Lerp(g.from,g.to,u) : g.to;
                var cell=at.ToIntVec3();
                if(!view.Contains(cell) || !cell.InBounds(map) || cell.Fogged(map))continue;
                switch(g.kind)
                {
                    case Flow.Suspended: break; // Applied to the pawn and label in CurvePull.
                    case Flow.Drag: WindArt.Drag(g.from,g.to,u);break;
                    case Flow.Pass:
                    case Flow.Fork: WindArt.Stream(g.from,g.to,u,g.kind==Flow.Pass);break;
                    case Flow.Trace:
                    case Flow.Edge: WindArt.Slash(g.to,Bearing(g.to-g.from),u,g.kind==Flow.Edge,(g.start/12+g.who)%2==0);break;
                    case Flow.Sweep: WindArt.Sweep(g.to,u);break;
                    default: WindArt.Burst(g.to,u,g.kind==Flow.Parry?1.18f:.82f);break;
                }
            }
        }
    }

    // An ink wash behind a fine, nearly white leading edge keeps the wind readable on snow and soil.
    [StaticConstructorOnStartup]
    internal static partial class WindArt
    {
        private static readonly Mesh Coil=Ribbon(true),Back=Ribbon(true,true),Blade=Ribbon(false);
        private static readonly Material Silk=Weave();
        private static readonly Material SeedTrail=MaterialPool.MatFrom("Yunjianzi/Yinxun/WindSeed",ShaderDatabase.TransparentPostLight);
        private static readonly Material Willow=WillowLeaf();
        private static readonly MaterialPropertyBlock Tint=new MaterialPropertyBlock();
        private static readonly int ColorId=Shader.PropertyToID("_Color");
        private static Material Weave()
        {
            const int w=192,h=64;
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,true) {
                name="YJZ_WindSilk",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
            };
            var pixels=new Color32[w*h];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                float u=(x+.5f)/w, v=(y+.5f)/h*2f-1f;
                float bend=.18f*Mathf.Sin(u*5f+.3f);
                float d=v-bend;
                float white=Mathf.Exp(-53f*d*d);
                float wash=Mathf.Exp(-6f*d*d);
                float thread=Mathf.Exp(-260f*Mathf.Pow(d+.57f*Mathf.Sin(Mathf.PI*u),2f));
                var color=Color.Lerp(new Color(.02f,.33f,.30f),new Color(.18f,.95f,.77f),wash);
                color=Color.Lerp(color,new Color(1f,1f,.86f),Mathf.Clamp01(1.5f*white+thread));
                color.a=Mathf.Clamp01(.68f*wash+.62f*white+.74f*thread)*Mathf.Clamp01(Mathf.Sin(u*Mathf.PI)*2.2f);
                pixels[y*w+x]=color;
            }
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return MaterialPool.MatFrom(tex,ShaderDatabase.TransparentPostLight,Color.white);
        }
        private static Material WillowLeaf()
        {
            const int w=64,h=32;
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,true) {
                name="YJZ_WindWillow",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
            };
            var pixels=new Color32[w*h];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                float u=(x+.5f)/w, curve=Mathf.Sin(Mathf.PI*u);
                float v=(y+.5f)/h*2-1+.45f*curve-.3f*u;
                float width=curve*(.29f+.47f*u);
                var c=Color.Lerp(new Color(.04f,.62f,.49f),new Color(.79f,1f,.57f),Mathf.Clamp01(.46f+v));
                c=Color.Lerp(c,new Color(1f,1f,.78f),Mathf.Exp(-58f*v*v));
                c.a=Mathf.Clamp01((width-Mathf.Abs(v))*15f);
                pixels[y*w+x]=c;
            }
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return MaterialPool.MatFrom(tex,ShaderDatabase.TransparentPostLight,Color.white);
        }
        private static Mesh Ribbon(bool coil,bool back=false)
        {
            const int segments=42;
            var points=new Vector3[2*(segments+1)];
            var uv=new Vector2[points.Length];
            var tris=new int[6*segments];
            for(int i=0;i<=segments;i++)
            {
                float u=i/(float)segments, a=u*5.12f, r=.67f+.33f*u;
                float w=Mathf.Pow(Mathf.Max(0f,Mathf.Sin(u*Mathf.PI)),.65f)*(.6f+.8f*u);
                int j=2*i;
                for(int side=0;side<2;side++)
                {
                    float v=w*(2*side-1);
                    points[j+side]=coil
                        ? new Vector3(r*Mathf.Cos(a),u+.32f*v,r*Mathf.Sin(a))
                        : new Vector3(2*u-1,0,.38f*(1-4*(u-.5f)*(u-.5f))+.24f*v);
                    uv[j+side]=new Vector2(u,side);
                }
                if(i==segments)break;
                int k=i*6;
                tris[k]=j;tris[k+1]=j+1;tris[k+2]=j+2;
                tris[k+3]=j+1;tris[k+4]=j+3;tris[k+5]=j+2;
            }
            if(back)System.Array.Reverse(tris);
            return new Mesh { name=coil?"YJZ_WindSpiral":"YJZ_WindEdge",vertices=points,uv=uv,triangles=tris };
        }
        private static void Paint(Mesh mesh,Matrix4x4 matrix,Material material,float alpha,bool behind=false)
        {
            if(alpha<.015f)return;
            matrix.m13=(behind || mesh==Back?AltitudeLayer.Projectile:AltitudeLayer.MoteOverhead).AltitudeFor();
            Tint.SetColor(ColorId,new Color(1f,1f,1f,alpha));
            Graphics.DrawMesh(mesh,matrix,material,0,null,0,Tint);
        }
        // Project a rotating, tapered helix onto the map. Keep the actual altitude in the mote layer.
        private static void Spin(Vector3 at,float phase,float radius,float height,float alpha)
        {
            float x=radius*Mathf.Cos(phase),z=radius*Mathf.Sin(phase);
            var m=Matrix4x4.identity;
            m.m00=x;m.m02=-z;m.m03=at.x;
            m.m20=z*.32f;m.m22=x*.32f;m.m21=height;m.m23=at.z;
            m.m11=.001f;
            // Wind behind the sprite is softer. Reversing the winding keeps the far half of
            // the helix visible through the turn without drawing a full stripe across the face.
            Paint(Back,m,Silk,alpha*.4f);
            Paint(Coil,m,Silk,alpha);
        }
        private static void Arc(Vector3 at,float angle,float radius,float depth,float alpha)
        {
            var m=Matrix4x4.TRS(at,Quaternion.AngleAxis(angle,Vector3.up),new Vector3(radius,1,depth));
            Paint(Blade,m,Silk,alpha);
        }
        private static void Seed(Vector3 at,float angle,float size,float alpha)
        {
            var m=Matrix4x4.TRS(at,Quaternion.AngleAxis(angle,Vector3.up),new Vector3(size,1,size));
            Paint(MeshPool.plane10,m,SeedTrail,alpha);
        }
        private static void Leaf(Vector3 at,float angle,float size,float alpha)
        {
            var m=Matrix4x4.TRS(at,Quaternion.AngleAxis(angle,Vector3.up),new Vector3(size,1,size*.55f));
            Paint(MeshPool.plane10,m,Willow,alpha);
        }
        private static Vector3 Offset(float angle,float radius,float rise) =>
            new Vector3(Mathf.Cos(angle)*radius,0f,rise+Mathf.Sin(angle)*radius*.34f);
        internal static void Tailwind(Vector3 at,int now)
        {
            float a=now%6000*(Mathf.PI/3000f)*51f;
            Spin(at-Vector3.forward*.43f,a,.89f,.57f,.63f);
            Seed(at+Offset(a,.87f,.05f),-57f*a,.36f,.92f);
        }
        internal static void Guard(Vector3 at,int now)
        {
            float a=now%6000*(Mathf.PI/3000f)*87f;
            Spin(at-Vector3.forward*.44f,-a,.91f,.84f,.95f);
            Spin(at-Vector3.forward*.19f,3.1f-a,1.03f,.86f,.74f);
        }
        internal static void Burst(Vector3 at,float u,float size)
        {
            float spread=1f-(1-u)*(1-u),alpha=1f-u*u;
            float r=size*(.38f+spread);
            for(int i=0;i<2;i++)
            {
                float a=i*Mathf.PI+spread*4.8f;
                Spin(at+Vector3.forward*(u*.57f-.37f),a,r,.76f,alpha);
                Seed(at+Offset(a,r,u*.7f),-57f*a,.56f,alpha);
                Leaf(at+Offset(a+1.4f,r+.1f,u*.91f),-57f*a,.27f,alpha);
            }
        }
        internal static void Slash(Vector3 at,float bearing,float u,bool edge,bool reverse)
        {
            float fade=1-u*u;
            float side=reverse?-1:1;
            float reach=(edge?1.46f:.91f)*(.62f+.52f*Mathf.Sin(Mathf.PI*u));
            float angle=bearing+side*(38f-75f*u);
            var origin=at+Quaternion.AngleAxis(bearing,Vector3.up)*Vector3.forward*(u*1.78f-.9f);
            Arc(origin,angle,reach,reach,fade*(edge?1f:.69f));
            if(!edge)return;
            Arc(origin,angle+side*14f,reach*.8f,reach*.58f,fade*.58f);
            Seed(origin+Quaternion.AngleAxis(angle,Vector3.up)*Vector3.right*(side*reach*(u*2f-1)),angle,.63f,fade);
        }
        internal static void Stream(Vector3 from,Vector3 to,float u,bool passing)
        {
            var v=to-from;
            v.y=0;
            if(v.sqrMagnitude<.01f)return;
            float length=v.magnitude;
            var drift=new Vector3(-v.z,0,v.x)/length*Mathf.Min(length*.24f,1.05f);
            for(int i=0;i<(passing?3:2);i++)
            {
                float s=Mathf.Clamp01(u*1.23f-i*.11f);
                float bend=i==1?-.62f:1f;
                var at=Vector3.Lerp(from,to,s)+drift*(bend*Mathf.Sin(s*Mathf.PI));
                var dir=v+drift*(bend*Mathf.PI*Mathf.Cos(s*Mathf.PI));
                float angle=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
                float alpha=Mathf.Sin(s*Mathf.PI);
                Arc(at,angle,passing?.94f:.72f,.97f,alpha);
                Seed(at,angle,.68f,alpha);
                if(passing)Leaf(at,angle-90f,.28f,alpha);
            }
        }
    }
}
