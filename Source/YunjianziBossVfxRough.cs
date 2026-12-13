using System;
using UnityEngine;
using Verse;
namespace Yunjianzi
{
    public static partial class BossVfx
    {
        static readonly Mesh[] fleshMeshes=new Mesh[6],rockMeshes=new Mesh[9];
        static Material fleshMat,rockMat;
        static float Uneven(float seed)=>Mathf.Repeat(Mathf.Sin(seed*12.9898f)*43758.5453f,1);
        static Mesh Window(float u0,float v0,float u1,float v1,string name)
        {
            var mesh=new Mesh{name=name};mesh.vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(.5f,0,-.5f)};
            mesh.uv=new[]{new Vector2(u0,v0),new Vector2(u0,v1),new Vector2(u1,v1),new Vector2(u1,v0)};mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();return mesh;
        }
        static void Flesh(int part,Vector3 at,float width,float height,float angle,float alpha=1)
        {
            if(fleshMat==null)fleshMat=MaterialPool.MatFrom("Yunjianzi/Effects/CrowFleshVfx",ShaderDatabase.Transparent);
            if(fleshMeshes[part]==null)
            {
                int x=part%3,y=part/3;fleshMeshes[part]=Window(x/3f,1-(y+1)/2f,(x+1)/3f,1-y/2f,"CrowFlesh_"+part);
            }
            MeshAt(fleshMeshes[part],at,new Vector3(width,1,height),angle,Fade(Color.white,alpha),fleshMat);
        }
        static void Rock(Vector3 at,int kind,float size,float angle,float alpha=1,bool bruise=false)
        {
            kind=Math.Abs(kind)%rockMeshes.Length;
            if(rockMat==null)rockMat=MaterialPool.MatFrom("Yunjianzi/Effects/TruthStoneVfx",ShaderDatabase.Transparent);
            if(rockMeshes[kind]==null)
            {
                int x=kind%3,y=kind/3;
                rockMeshes[kind]=Window(x/3f,1-(y+1)/3f,(x+1)/3f,1-y/3f,"TruthSolidFragment_"+kind);
            }
            // Authored silhouettes carry their own width, thickness, fractures and proportions.
            var scale=new Vector3(size,1,size);
            // A displaced dark underside gives each authored stone fragment thickness.
            MeshAt(rockMeshes[kind],at+new Vector3(.10f,-.003f,-.12f)*size,scale*1.04f,angle,Fade(new Color(.28f,.23f,.25f),alpha),rockMat);
            MeshAt(rockMeshes[kind],at,scale,angle,Fade(bruise?new Color(1f,.38f,.44f):Color.white,alpha),rockMat);
        }
        static void RoughEdge(Vector3 p,float radius,float start=0,float sweep=6.283185f,float alpha=.45f)
        {
            p.y=Ground+.015f;int n=Math.Max(12,(int)(Math.Abs(sweep)*8));
            for(int i=0;i<n;i++)
            {
                if(Uneven(i+16)<.68f)continue;
                float a=start+sweep*i/n,b=start+sweep*(i+1)/n;
                float ra=radius*(.91f+.09f*Uneven(i+2)),rb=radius*(.91f+.09f*Uneven(i+3));
                Line(p+Rad(a,ra),p+Rad(b,rb),.085f+.065f*Uneven(i),Fade(Blood,alpha));
            }
        }
        static void Scar(Vector3 at,float radius,float progress)
        {
            at.y=Ground+.02f;RoughEdge(at,radius,0,Mathf.PI*2,.28f+progress*.18f);
            Flesh(3,at,radius*.65f,radius*1.6f,-23,.32f+progress*.4f);
            for(int i=0;i<4;i++)
            {
                float a=i*2.4f+.4f,r=radius*(.73f+.23f*Uneven(i+3));
                Flesh(0,at+Rad(a,r),.38f,.85f,27+i*83,.45f+progress*.25f);
            }
        }
        static void Maw(Vector3 p,float core,float range,float phase,float strength)
        {
            p.y=Ground+.025f;
            Flesh(5,p,core*2.3f,core*2.65f,-20+Mathf.Sin(phase*.3f)*6,strength);
            for(int i=0;i<6;i++)
            {
                float f=Mathf.Repeat(phase*.16f+Uneven(i+11),1),a=i*2.3999f+phase*.31f+f*.8f;
                var at=p+Rad(a,Mathf.Lerp(range*.92f,core*.5f,f));
                float size=.65f+Uneven(i+4)*.65f;
                Flesh(i%3==0?2:1,at,size*1.4f,size*2.3f,-a*Mathf.Rad2Deg+35,Mathf.Sin(f*Mathf.PI)*strength);
            }
        }
        static void DrawCrowRough(CompCrow c)
        {
            if(!c.Active||c.Pawn.Position.Fogged(c.Pawn.Map))return;
            var p=c.Pawn.DrawPos;float phase=Now*.045f,t=Mathf.Clamp01((Now-c.started)/(float)Math.Max(1,c.until-c.started));
            if(c.enraged)
            {
                var sun=(p+new Vector3(0,0,1.9f+c.Height*.75f)).WithY(Over);
                Flesh(3,sun+new Vector3(.42f,0,-.18f),.42f,.9f,18,.55f);
                for(int i=0;i<3;i++){float a=phase*.23f+i*2.4f;Flesh(0,sun+Rad(a,.7f+.15f*Uneven(i)),.24f,.55f,-a*57,.75f);}
            }
            if(c.action==CrowAction.Rise)
            {
                Flesh(1,(p+new Vector3(-.8f,0,-.3f+t)).WithY(Over),2.5f,3.5f,45,.65f*(1-t));
                for(int i=0;i<6;i++){float f=Mathf.Repeat(t+Uneven(i+6),1);Flesh(0,(p+Rad(i*2.4f,1.8f*(1-f))+new Vector3(0,0,f*2)).WithY(Over),.45f,1.1f,i*71+phase*7,1-f);}
            }
            if(c.action==CrowAction.Lock||c.action==CrowAction.Dive)
            {
                var a=c.routeStart.ToVector3Shifted().WithY(Ground+.02f);var b=c.routeEnd.ToVector3Shifted().WithY(a.y);var dir=(b-a).normalized;var side=new Vector3(-dir.z,0,dir.x);
                // Ragged paired incisions preserve the corridor width without a HUD arrow or laser axis.
                for(int i=0;i<13;i++)
                {
                    var at=Vector3.Lerp(a,b,(i+.35f)/13f);float wobble=(Uneven(i+3)-.5f)*.18f;
                    Line(at+side*(1.8f+wobble),at+dir*.7f+side*(1.8f-wobble),.075f,Fade(Blood,.32f));
                    Line(at-side*(1.8f-wobble),at+dir*.6f-side*(1.8f+wobble),.065f,Fade(Blood,.26f));
                }
                for(int i=c.strikeIndex;i<c.strikes.Count;i++)Scar(c.strikes[i].ToVector3Shifted(),1.8f,t);
                if(c.action==CrowAction.Dive)
                {
                    float angle=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;var at=(p-dir*1.8f+new Vector3(0,0,c.Height)).WithY(Over);
                    Flesh(1,at+side*.7f,2.3f,4.4f,angle,.7f);Flesh(1,at-side*.9f,1.5f,3.7f,angle+18,.6f);
                }
            }
            // The well uses Milira's native inward distortion fleck, emitted by CompTick.
            if(c.action==CrowAction.Swallow)
            {
                var center=p.WithY(Ground+.02f);var dir=(c.aim.ToVector3Shifted()-c.Pawn.Position.ToVector3Shifted()).normalized;float angle=Mathf.Atan2(dir.z,dir.x);
                RoughEdge(center,7,angle-Mathf.PI/3,Mathf.PI*2/3,.5f);var mouth=Mouth(c);
                Flesh(5,mouth,1.6f+c.charge*.09f,1.35f+c.charge*.06f,-24+Mathf.Sin(phase)*8,1);
                for(int i=0;i<7;i++)
                {
                    float f=Mathf.Repeat(Now*.013f+Uneven(i+16),1);var edge=center+Rad(angle+(Uneven(i+2)*2-1)*Mathf.PI/3,7);
                    var at=Vector3.Lerp(edge,mouth,f);at+=Rad(phase+i,.3f*Mathf.Sin(f*Mathf.PI));at.y=Over;
                    Flesh(0,at,.65f+f*.2f,1.5f+f*.4f,70-angle*Mathf.Rad2Deg+i*5,Mathf.Sin(f*Mathf.PI)*.85f);
                }
                for(int i=0;i<c.charge;i++){float a=phase*.4f+i*2.4f;Flesh(0,mouth+Rad(a,.7f+Uneven(i)*.5f),.25f,.6f,i*73,.8f);}
            }
            if(c.action==CrowAction.Feathers)
                for(int i=c.strikeIndex;i<c.strikes.Count;i++)
                {
                    var at=c.strikes[i].ToVector3Shifted();int left=c.started+90+i*30-Now;Scar(at,2,1-Mathf.Clamp01(left/90f));
                    if(left<=45){float h=Mathf.Clamp01(left/45f);var pos=(at+new Vector3(2.7f*h,0,6*h)).WithY(Over+.03f);Flesh(1,pos+new Vector3(.4f,0,.8f),1.1f,2.8f,-155,.55f);Flesh(0,pos,1.3f,3.2f,-155,1);}
                }
            if(c.action==CrowAction.Nova)
            {
                RoughEdge(p,9,0,Mathf.PI*2,.4f);Maw(p,1.4f+t*1.2f,9,phase*(1+t*.5f),1);Scar(p,3.5f,t);
                for(int i=0;i<5;i++){var at=(p+Rad(i*2.4f+phase*.12f,3.5f*(1-t*.6f))).WithY(Over);Flesh(2,at,1.1f,2.1f,i*93+Mathf.Sin(phase+i)*13,.6f);}
            }
            if(c.action==CrowAction.Recovery)
                for(int i=0;i<3;i++)Flesh(0,(p+Rad(i*2.4f,1.4f+.4f*Uneven(i))).WithY(Ground+.02f),.65f,1.2f,i*83+20,1-t);
        }
        static void StoneStream(Vector3 from,Vector3 to,float phase,int shape,float alpha=1)
        {
            for(int i=0;i<4;i++)
            {
                float f=Mathf.Repeat(phase*.14f+Uneven(i+2),1);var at=Vector3.Lerp(from,to,f)+new Vector3(Mathf.Sin(f*9+i)*.12f,0,Mathf.Sin(f*Mathf.PI)*.25f);
                Rock(at,shape+i,.28f+Uneven(i+7)*.3f,i*63+f*40,alpha);
            }
        }
        static void DrawTruthRough(CompTruth c)
        {
            if(!c.Active||c.Pawn.Position.Fogged(c.Pawn.Map))return;
            var center=c.Center.WithY(Ground+.025f);float phase=Now*.018f;
            // Sparse massive splinters mark the persistent field; no geometric light ring or runes.
            for(int i=0;i<9;i++){float a=i*Mathf.PI*2/9;var at=center+Rad(a,c.Radius);Rock(at,i,.65f+Uneven(i)*.3f,-a*57+10,.85f);}
            for(int i=0;i<3;i++)
            {
                float a=(i*120+60)*Mathf.Deg2Rad;bool weak=(c.scanUntil>Now&&c.scanShape==i)||(i==2&&c.mendUntil>Now)||(i==0&&c.triangleWeakUntil>Now)||(c.secondPhase&&i==(Now/240)%3);
                if(c.Has(i))
                {
                    Rock(center+Rad(a,3.7f),i,.65f+(weak?.17f:0),i*110+10,weak?1:.7f,weak);
                    if(weak){var at=Stone(c,i);Rock(at+new Vector3(.25f,0,.2f),3+i,.38f+Mathf.Sin(phase*4)*.04f,-i*50,1,true);}
                }
            }
            if(c.secondPhase&&!c.Vulnerable)
            {
                var p=c.Pawn.DrawPos.WithY(Over);
                Rock(p+new Vector3(-1.6f,0,.4f),0,1.7f,-20+Mathf.Sin(phase)*5,.9f);
                Rock(p+new Vector3(1.5f,0,.8f),7,1.9f,15-Mathf.Sin(phase)*6,.9f);
            }
            if(c.mendUntil>Now&&c.Has(2))
            {
                var source=Stone(c,2);
                for(int i=0;i<2;i++)if(c.Has(i))StoneStream(source+new Vector3(0,0,.7f),Stone(c,i),phase*3,i);
                Rock(source+new Vector3(.22f,0,.5f),0,.65f,phase*8,1,true);
            }
            if(c.scanUntil>Now&&c.scanTarget!=null&&c.scanTarget.Spawned&&c.scanTarget.Map==c.Pawn.Map)
            {
                var target=(c.scanTarget.DrawPos+new Vector3(0,0,.6f)).WithY(Over);float t=1-Mathf.Clamp01((c.scanUntil-Now)/120f);
                for(int i=0;i<3;i++){float a=i*2.1f+.3f;Rock(target+Rad(a,1.1f-t*.35f),i,.65f+i*.08f,-a*57+Mathf.Sin(phase+i)*8,1);}
                StoneStream(target,Stone(c,c.scanShape),phase*3,c.scanShape);
            }
            if(c.copyUntil>Now&&c.copyType>=0)
            {
                var at=Stone(c,c.copyType);float alpha=Mathf.Clamp01((c.copyUntil-Now)/60f);
                Rock(at+new Vector3(-.35f,0,.5f),c.copyType,.65f,-23,alpha,true);Rock(at+new Vector3(.35f,0,.3f),c.copyType+1,.5f,49,alpha);
            }
            if(c.strikeUntil>Now)
            {
                var at=c.strike.ToVector3Shifted().WithY(Over);float t=1-Mathf.Clamp01((c.strikeUntil-Now)/90f);
                for(int i=0;i<3;i++)
                {
                    float a=i*2.094f+.3f;var ground=at+Rad(a,2.1f);
                    Rock(ground.WithY(Ground),i,.5f,30+i*110,.8f);
                    var slab=at+Rad(a,1.8f-t*.6f)+new Vector3(0,0,1.3f+t*.8f);
                    Rock(slab,i==0?6:i==1?1:2,1.5f+t*.7f,i==0?-15:i==1?95:-65,.5f+t*.5f);
                    Line(ground.WithY(Ground+.01f),(at+Rad(a+.18f,1.3f)).WithY(Ground+.01f),.10f,Fade(Ink,.6f));
                }
            }
        }
        static void DrawBurstRough(MapComponent_YunjianziBossVfx.Burst e,float t)
        {
            var p=e.from.WithY(Over);float fade=1-t,fast=Mathf.Sin(Mathf.PI*t);
            if(e.kind==BossVfxKind.CrowNova || e.kind==BossVfxKind.TruthBreak)
                Fracture(p,e.size,Mathf.Min(1,t*2.5f));
            if(e.kind==BossVfxKind.CrowWake)
            {
                if(e.owner==null)return;var graphic=e.owner.kindDef.lifeStages[0].bodyGraphicData.Graphic;
                var ghost=MaterialPool.MatFrom((Texture2D)graphic.MatAt(e.facing).mainTexture,ShaderDatabase.Transparent,Color.white);
                MeshAt(MeshPool.plane10,p,new Vector3(e.size,1,e.size),0,Fade(Blood,.28f*fade),ghost);return;
            }
            if(e.kind==BossVfxKind.CrowAbsorb)
            {var at=Vector3.Lerp(p,e.to.WithY(Over),t)+Rad(t*5,.3f*fast);Flesh(0,at,.8f*fade,1.5f*fade,t*153,fade);return;}
            if(e.kind==BossVfxKind.WellBeat)
            {return;}
            if(e.kind==BossVfxKind.CrowExhale)
            {
                var d=e.to-e.from;float a=Mathf.Atan2(d.z,d.x),r=12*Mathf.Min(1,t*1.8f);
                // Distinct whole feathers make the outgoing fan immediately readable.
                for(int i=0;i<7;i++)
                {
                    float angle=a-Mathf.PI/3+(i+.25f)*Mathf.PI/10.5f;
                    float speed=.72f+.28f*Uneven(i+2);
                    Flesh(0,p+Rad(angle,r*speed),1.25f+Uneven(i)*.3f,2.8f+e.size*.12f,70-angle*Mathf.Rad2Deg,Mathf.Min(1,fade*1.8f));
                }
                return;
            }
            if(e.kind==BossVfxKind.FeatherImpact||e.kind==BossVfxKind.CrowNova||e.kind==BossVfxKind.CrowPhase)
            {
                bool nova=e.kind!=BossVfxKind.FeatherImpact;float r=e.size;
                Flesh(3,p.WithY(Ground+.03f),r*1.1f,r*1.8f,-19,fade*.8f);
                Flesh(4,p,r*(.7f+fast),r*(.9f+fast),nova?31:-17,fade);
                for(int i=0;i<(nova?10:6);i++){float a=i*2.3999f;var at=p+Rad(a,r*(.2f+t*.9f))+new Vector3(0,0,fast*(.5f+Uneven(i)));Flesh(i%4==0?2:0,at,(.4f+Uneven(i)*.4f)*fade,(.9f+Uneven(i)*.7f)*fade,i*71+t*130,fade);}
                return;
            }
            if(e.kind==BossVfxKind.TruthBoundary)
            {
                var away=(e.from-e.to).normalized;var at=p+away*(fast*.22f);
                Rock(at,e.shape%2==0?0:7,2.1f,Mathf.Atan2(away.x,away.z)*57+25,Mathf.Min(1,fade*3),true);
                if(t<.3f)Rock(at+new Vector3(.06f,0,.03f),3,.5f,40,(.3f-t)*2,true);return;
            }
            if(e.kind==BossVfxKind.TruthHit)
            {Rock(p,e.shape,e.size*1.7f,-17+fast*8,fade,true);return;}
            if(e.kind==BossVfxKind.TruthStrike)
            {
                for(int i=0;i<3;i++){float a=i*2.094f+.3f;var at=p+Rad(a,.7f+t*.7f)+new Vector3(0,0,fast*.4f);Rock(at,i==0?6:i==1?1:2,e.size*(.9f-t*.4f),i==0?-15:i==1?95:-65,Mathf.Min(1,fade*2));}
                for(int i=0;i<7;i++){float a=i*2.4f;Rock(p+Rad(a,e.size*t*1.15f)+new Vector3(0,0,fast*.6f),i,.35f+Uneven(i)*.3f,i*63+t*80,fade);}
                return;
            }
            if(e.kind==BossVfxKind.TruthCopy||e.kind==BossVfxKind.TruthInterrupt)
            {
                var dest=e.to.WithY(Over);bool reverse=e.kind==BossVfxKind.TruthInterrupt;
                for(int i=0;i<4;i++){float f=Mathf.Clamp01(t*1.25f-i*.08f);var at=Vector3.Lerp(p,dest,f)+new Vector3(Mathf.Sin(f*8+i)*.12f,0,fast*.4f);Rock(at,e.shape+i,.65f-i*.08f,i*37+t*35,fade,reverse);}
                return;
            }
            if(e.kind==BossVfxKind.TruthMend)
            {for(int i=0;i<4;i++)Rock(p+Rad(i*2.4f,e.size*fade),i,.4f+Uneven(i)*.2f,i*79,fade);return;}
            if(e.kind==BossVfxKind.TruthBreak||e.kind==BossVfxKind.TruthRebuild)
            {
                bool build=e.kind==BossVfxKind.TruthRebuild;float distance=build?1-t:t;
                for(int i=0;i<9;i++)
                {
                    float a=i*2.3999f;var at=p+Rad(a,e.size*(.3f+distance)) +new Vector3(0,0,build?distance*.8f:fast*.8f-t*.6f);
                    Rock(at,i,.6f+Uneven(i+2)*.7f,i*79+distance*80,build?Mathf.Sin(t*Mathf.PI):fade);
                }
            }
        }
    }
}
