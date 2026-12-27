using HarmonyLib;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Apply the same render-only displacement to the body, shadow and label. The pawn's
    // real DrawPos is used for e.g. projectile origins and must not change in combat code.
    [HarmonyPatch]
    internal static class WindDragPose
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(PawnRenderer),"ParallelGetPreRenderResults");
            yield return AccessTools.Method(typeof(PawnRenderer),"DrawShadowInternal");
        }
        private static void Prefix(Pawn ___pawn,ref Vector3 drawLoc,System.Reflection.MethodBase __originalMethod)
        {
            if(WindMap.ActivePull(___pawn) is WindMap wind)
                wind.CurvePull(___pawn,ref drawLoc,__originalMethod.Name=="DrawShadowInternal");
        }
    }

    [HarmonyPatch(typeof(GenMapUI),nameof(GenMapUI.LabelDrawPosFor),typeof(Thing),typeof(float))]
    internal static class WindDragLabel
    {
        private static void Postfix(Thing __0,ref Vector2 __result)
        {
            if(__0 is not Pawn p || WindMap.ActivePull(p) is not WindMap wind)return;
            Vector3 source=p.DrawPos,curved=source;
            if(!wind.CurvePull(p,ref curved))return;
            var camera=Find.Camera;
            var delta=(camera.WorldToScreenPoint(curved)-camera.WorldToScreenPoint(source))/Prefs.UIScale;
            __result+=new Vector2(delta.x,-delta.y);
        }
    }

    public sealed partial class WindMap
    {
        private const int PullTicks=WindVortex.Beat/2;
        private const int SettleTicks=8;
        private static int lastDragTick=-PullTicks-SettleTicks;
        internal static WindMap ActivePull(Pawn p)
        {
            if(p?.Map is not Map m || (uint)(HolyLight.Now-lastDragTick)>=PullTicks+SettleTicks || m!=Find.CurrentMap)return null;
            return m.GetComponent<WindMap>();
        }
        // Parallel pawn drawing finishes before MapComponentUpdate prunes the visual events.
        internal bool CurvePull(Pawn pawn,ref Vector3 drawLoc,bool shadow=false)
        {
            if(pawn.Downed || pawn.Dead || PairedMelee.Active(pawn))return false;
            bool dragging=false, lifted=false;
            float lift=0;
            int now=HolyLight.Now;
            for(int i=gusts.Count-1;i>=0;i--)
            {
                var g=gusts[i];
                if(g.who!=pawn.thingIDNumber || pawn.Position!=g.to.ToIntVec3())continue;
                int age=now-g.start;
                if(age<0 || age>=g.life)continue;
                if(g.kind==Flow.Suspended && !lifted)
                {
                    lift=Mathf.SmoothStep(0,1,Mathf.Min(age,g.life-age)/(float)SettleTicks);
                    lifted=true;
                }
                else if(g.kind==Flow.Drag && !dragging)
                {
                    float t=age/(float)g.life;
                    Vector3 at=WindArt.Inflow(g.from,g.to,t);
                    float weight=1-Mathf.SmoothStep(0f,1f,(t-.45f)/.55f);
                    drawLoc.x=Mathf.Lerp(drawLoc.x,at.x,weight);
                    drawLoc.z=Mathf.Lerp(drawLoc.z,at.z,weight);
                    dragging=true;
                }
                if(lifted && dragging)break;
            }
            if(lifted)
            {
                float a=(now%72+pawn.thingIDNumber%72)*(2*Mathf.PI/72);
                drawLoc.x+=lift*.32f*Mathf.Cos(a);
                drawLoc.z+=lift*(.14f*Mathf.Sin(a)+(shadow?0:.54f+.18f*Mathf.Sin(2*a)));
            }
            return dragging || lifted;
        }
    }

    internal static partial class WindArt
    {
        // 36 orthographic density projections baked by Tools/RenderWindFunnel.cs.
        // Cache the UVs instead of mutating the shared material on each draw.
        private const int Tiles=6;
        private static readonly Mesh[] Frames=BuildFrames();
        private static readonly Material Twister=MaterialPool.MatFrom("Yunjianzi/Yinxun/Twister",ShaderDatabase.TransparentPostLight);
        private static readonly Material Vapour=MakeCloud();

        private static Mesh[] BuildFrames()
        {
            var meshes=new Mesh[Tiles*Tiles];
            var vertices=new[]{new Vector3(-.5f,0,-.088f),new Vector3(-.5f,0,.912f),
                new Vector3(.5f,0,.912f),new Vector3(.5f,0,-.088f)};
            var triangles=new[]{0,1,2,0,2,3};
            for(int i=0;i<meshes.Length;i++)
            {
                float x0=(i%Tiles)/(float)Tiles,x1=x0+1f/Tiles;
                float y1=1-(i/Tiles)/(float)Tiles,y0=y1-1f/Tiles;
                meshes[i]=new Mesh {
                    name="YJZ_Twister"+i,vertices=vertices,triangles=triangles,
                    uv=new[]{new Vector2(x0,y0),new Vector2(x0,y1),new Vector2(x1,y1),new Vector2(x1,y0)}
                };
            }
            return meshes;
        }

        private static Material MakeCloud()
        {
            const int n=80;
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,true) {
                name="YJZ_WindVapour",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
            };
            var pixels=new Color32[n*n];
            for(int j=0;j<n;j++)
            for(int i=0;i<n;i++)
            {
                float x=(2*i+1f)/n-1f,y=(2*j+1f)/n-1f;
                float a=Mathf.Atan2(y,x),r=Mathf.Sqrt(x*x+y*y);
                float q=r+.082f*Mathf.Sin(a*4+6*r)+.07f*Mathf.Sin(a*7+11*r)+.04f*Mathf.Sin(a*12+20*r);
                float light=Mathf.Clamp01(.43f+.32f*Mathf.Sin(a+q*3f)+.26f*Mathf.Cos(22f*q+a));
                var c=Color.Lerp(new Color(.18f,.6f,.56f),new Color(.9f,1,.89f),light);
                c.a=(1-Mathf.SmoothStep(0,1,(q-.16f)/.72f))*(.57f+.43f*light);
                pixels[j*n+i]=c;
            }
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return MaterialPool.MatFrom(tex,ShaderDatabase.TransparentPostLight,Color.white);
        }
        private static void Puff(Vector3 at,float width,float height,float yaw,float opacity,bool behind=true)
        {
            var matrix=Matrix4x4.TRS(at,Quaternion.AngleAxis(yaw,Vector3.up),new Vector3(width,1,height));
            Paint(MeshPool.plane10,matrix,Vapour,opacity,behind);
        }
        private static Vector3 Radial(float a,float r) => new Vector3(r*Mathf.Cos(a),0,r*Mathf.Sin(a));

        internal static void Mark(Vector3 at,int now,bool ordered)
        {
            float phase=now%72*Mathf.PI/36f;
            var foot=at-Vector3.forward*.39f;
            Spin(foot,phase,.72f,.39f,ordered?.8f:.52f);
            Leaf(foot+Offset(phase,.74f,.19f),25f+56f*Mathf.Sin(phase),.23f,.9f);
        }

        internal static void Eye(Vector3 at,int now,float radius,float rise,float fade,float pulse)
        {
            float time=now%720/720f;
            float phase=time*20f*Mathf.PI;
            float strength=rise*(1-fade);
            float surge=strength*(.60f+.40f*pulse);
            var foot=at+Vector3.forward*(fade*1.12f-.39f);
            float size=(1.51f+.69f*radius)*(.95f+.05f*pulse)*(.22f+.78f*rise)*(1-.42f*fade);
            float opacity=strength*(.79f+.15f*pulse);
            var plane=Matrix4x4.TRS(foot,Quaternion.identity,new Vector3(size,1,size));
            var frame=Frames[now/2%Frames.Length];
            // Keep the dense column behind the combatants. Only a veil sweeps across the front.
            Paint(frame,plane,Twister,opacity,true);
            Paint(frame,plane,Twister,opacity*.15f);
            for(int i=0;i<10;i++)
            {
                // Low, rolling cloud at the point of contact with the terrain.
                float a=phase*2+i*2.39996f;
                float puff=size*(.21f+.06f*Mathf.Sin(a+i));
                float r=size*(.098f+.044f*Mathf.Cos(i+phase));
                var pos=foot+Offset(a,r,.1f+.12f*Mathf.Sin(i+a));
                float weight=i<6?strength:surge;
                Puff(pos,puff,puff*.63f,-a*57.3f,.61f*weight,Mathf.Sin(a)>0);
                // A lifted leaf follows the radius of the actual column as it climbs.
                float h=Mathf.Repeat(time*15f+i*.38197f,1);
                float turn=phase+2.4f*i+2*h;
                float width=size*(.093f+.116f*h+.218f*h*h*h);
                var leaf=foot+Offset(turn,width,h*size*.708f);
                float lift=Mathf.Sin(h*Mathf.PI)*weight;
                if((i&1)==0)Leaf(leaf,70*Mathf.Sin(turn),.16f+h*.21f,lift);
                else Seed(leaf,45f-turn*Mathf.Rad2Deg,.55f+.32f*h,lift);
            }
            if(surge<=.015f)return;
            // Convergent inflow, with separate, offset eddies rather than a rotating decal.
            for(int i=0;i<10;i++)
            {
                float u=Mathf.Repeat(time*27f+.618034f*i,1);
                float a=i*2.4f+phase+u*1.75f;
                float dist=radius*(.94f-.83f*u);
                var pos=foot+Radial(a,dist);
                float opacityIn=surge*Mathf.Sin(u*Mathf.PI);
                Puff(pos,.62f+u,.48f+.32f*u,24f-a*Mathf.Rad2Deg,.51f*opacityIn);
                Leaf(pos,43f-a*Mathf.Rad2Deg,.27f+.12f*Mathf.Sin(a),opacityIn);
            }
        }

        internal static Vector3 Inflow(Vector3 from,Vector3 to,float t)
        {
            var v=to-from;v.y=0;
            float length=v.magnitude;
            var tangent=new Vector3(v.z,0,-v.x)/Mathf.Max(.01f,length);
            float travel=1-(1-t)*(1-t);
            float turn=4*travel*(1-travel);
            return Vector3.Lerp(from,to,travel)+turn*(tangent*Mathf.Min(.6f,length*.245f)+Vector3.forward*.14f);
        }
        internal static void Drag(Vector3 from,Vector3 to,float u)
        {
            var path=to-from;
            float yaw=Mathf.Atan2(path.x,path.z)*Mathf.Rad2Deg;
            for(int i=0;i<4;i++)
            {
                float t=Mathf.Max(0f,u-i*.094f);
                var at=Inflow(from,to,t)-Vector3.forward*.23f;
                float alpha=(1-u*u)*(1-i*.16f);
                Puff(at,1f+.24f*t,.66f,yaw-90,.88f*alpha);
                var chip=at+Offset(i*2.4f+t*5.2f,.51f-.22f*t,.12f+t*.5f);
                Leaf(chip,yaw+160f*t+i*35f,.27f,alpha);
            }
        }
        internal static void Sweep(Vector3 at,float u)
        {
            for(int i=0;i<5;i++)
            {
                float a=i*2.4f+u*3;
                var p=at+Offset(a,1.32f-.87f*u,.71f*u-.35f);
                Puff(p,.97f,.51f,-a*Mathf.Rad2Deg,.69f*(1-u*u));
                Seed(p,90-a*Mathf.Rad2Deg,.59f,1-u*u);
            }
        }
    }
}
