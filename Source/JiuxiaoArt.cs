using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal enum SkyFx { Dash, Shock, Volley, Impact, Return, Mark, SunRay, Lamp, Bell, TwinBlade, Rebuild }
    public sealed partial class JiuxiaoField
    {
        private struct Flash
        {
            internal SkyFx kind;
            internal Vector3 a,b;
            internal Pawn carrier;
            internal int tick,life,emitter;
        }
        private readonly List<Flash> flashes=new();
        // One non-additive stroke per emitter. Repeated impacts refresh it on the simulation clock.
        internal void SolarBeam(int id,Vector3 from,Vector3 to)
        {
            Vector3 d=(to-from).Yto0();
            if(map!=Find.CurrentMap || id<=0 || d.sqrMagnitude<1.44f)return;
            var ray=new Flash{kind=SkyFx.SunRay,a=from+d.normalized*.97f,b=to,emitter=id,tick=GenTicks.TicksGame,life=10};
            int count=0;
            for(int i=flashes.Count-1;i>=0;i--)
            {
                var f=flashes[i];
                if(f.kind!=SkyFx.SunRay)continue;
                if(f.emitter==id){flashes[i]=ray;return;}
                if(f.tick+f.life>ray.tick)count++;
            }
            if(count<12 && flashes.Count<192)flashes.Add(ray);
        }
        internal void Emit(SkyFx kind,Vector3 a,Vector3 b,int ticks,Pawn carrier=null)
        {
            if(map!=Find.CurrentMap)return;
            // Multiple blocks in the same burst share one feedback wave.
            if(kind==SkyFx.Mark || kind==SkyFx.Lamp || kind==SkyFx.Bell || kind==SkyFx.TwinBlade)
                for(int i=flashes.Count-1;i>=0;i--)
                {
                    var prior=flashes[i];
                    if((prior.kind==kind || kind==SkyFx.Bell && prior.kind==SkyFx.Lamp) &&
                        (carrier!=null?carrier==prior.carrier:(prior.a-a).Yto0().sqrMagnitude<.15f))flashes.RemoveAt(i);
                }
            if(flashes.Count>=192)
            {
                int now=GenTicks.TicksGame;
                for(int i=flashes.Count-1;i>=0;i--)
                    if(now>=flashes[i].tick+flashes[i].life)flashes.RemoveAt(i);
                if(flashes.Count>=192)return;
            }
            flashes.Add(new Flash{kind=kind,a=a,b=b,carrier=carrier,tick=GenTicks.TicksGame,life=ticks});
        }
        public override void MapComponentDraw()
        {
            if(map!=Find.CurrentMap)return;
            int now=GenTicks.TicksGame;
            int active=0;
            foreach(var fx in flashes)if(now>=fx.tick && now<fx.tick+fx.life &&
                (JiuxiaoArt.Visible(map,fx.a) || JiuxiaoArt.Visible(map,fx.b)))active++;
            JiuxiaoArt.Begin(now,active);
            foreach(var unit in units)
                if(unit.Pawn.Map==map && !unit.Pawn.Downed && !unit.Pawn.Dead)unit.DrawRelics(now);
            for(int i=flashes.Count-1;i>=0;i--)
            {
                Flash f=flashes[i];
                float t=(now-f.tick)/(float)f.life;
                if(t<0)continue;
                if(t>=1){flashes.RemoveAt(i);continue;}
                if(f.carrier!=null)
                {
                    if(f.carrier.Map!=map || f.carrier.Dead)continue;
                    f.a=f.b=f.carrier.DrawPos;
                }
                if(JiuxiaoArt.Visible(map,f.a) || JiuxiaoArt.Visible(map,f.b))
                    JiuxiaoArt.DrawFlash(f.kind,f.a,f.b,t);
            }
        }
    }

    // Shader time is simulation time, so pausing freezes both travelling fronts and drifting dust.
    [StaticConstructorOnStartup]
    internal static class JiuxiaoArt
    {
        static readonly Color jade=new(.12f,.94f,.84f),sky=new(.23f,.74f,1f),
            warm=new(1f,.71f,.26f),whiteGold=new(1f,.9f,.63f);
        static readonly MaterialPropertyBlock tint=new();
        static readonly Material wake=DefDatabase<MaterialDef>.GetNamed("YJZ_CloudWake").Material;
        static readonly Material pulse=DefDatabase<MaterialDef>.GetNamed("YJZ_CloudPulse").Material;
        static readonly Material forms=DefDatabase<MaterialDef>.GetNamed("YJZ_CloudForms").Material;
        static readonly Material cloud=new(forms) { mainTexture=ContentFinder<Texture2D>.Get("Yunjianzi/Effects/Jiuxiao/GoldenCloud") };
        static readonly Material palaceLamp=new(forms) { mainTexture=ContentFinder<Texture2D>.Get("Yunjianzi/Effects/Jiuxiao/PalaceLamp") };
        static readonly Material windEdge=new(forms) { mainTexture=ContentFinder<Texture2D>.Get("Yunjianzi/Effects/Jiuxiao/WindEdge") };
        static readonly Material bell=new(forms) { mainTexture=ContentFinder<Texture2D>.Get("Yunjianzi/Effects/Jiuxiao/HeavenBell") };
        static readonly Material sword=new(forms) { mainTexture=ContentFinder<Texture2D>.Get("Yunjianzi/Apparel/CloudSwordArray/CloudSwordBlade") };
        static readonly int color=Shader.PropertyToID("_Color"),accent=Shader.PropertyToID("_Accent"),motion=Shader.PropertyToID("_Motion");
        static float seconds,density;
        static int budget;
        static readonly HashSet<Vector3> lamps=new(),marks=new();
        internal static void Begin(int tick,int count)
        {
            seconds=tick/60f;
            density=.95f/Mathf.Sqrt(Mathf.Max(1f,count*.13f));
            budget=200;
            lamps.Clear();marks.Clear();
        }
        internal static bool Visible(Map map,Vector3 at,int padding=5)
        {
            var cell=at.ToIntVec3();
            return cell.InBounds(map) && !cell.Fogged(map) && Find.CameraDriver.CurrentViewRect.ExpandedBy(padding).Contains(cell);
        }
        static Vector3 Polar(float angle,float radius)=>new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);
        static void Draw(Material mat,Vector3 pos,float angle,float width,float height,Color c,Color fringe,
            float alpha,float age,int kind,float parameter)
        {
            bool portrait=(kind==2 || kind==3) && mat!=wake && mat!=pulse;
            if(alpha<=.008f || width<=.01f || height<=.01f || (!portrait && budget<=0))return;
            if(!portrait)budget--;
            pos.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.025f;
            bool doorway=kind==0 && mat!=wake && mat!=pulse;
            float visibility=portrait || doorway ? 1f : mat!=wake && mat!=pulse ? Mathf.Max(.66f,density) : density;
            tint.SetColor(color,new Color(c.r,c.g,c.b,Mathf.Min(alpha*visibility,1f)));
            tint.SetColor(accent,fringe);
            tint.SetVector(motion,new Vector4(seconds+(pos.x*.17f+pos.z*.09f)%17f,age,kind,parameter));
            var m=Matrix4x4.TRS(pos,Quaternion.AngleAxis(angle,Vector3.up),new Vector3(width,1,height));
            GenDraw.DrawMeshNowOrLater(MeshPool.plane10,m,mat,false,tint);
        }
        static void Bloom(Vector3 p,float size,Color c,Color edge,float power,int mode=0,float age=0,float spin=0,float ratio=1)
            =>Draw(pulse,p,0,size,size*ratio,c,edge,power,age,mode,spin);
        static void Trail(Vector3 a,Vector3 b,float diameter,Color c,Color edge,float alpha,int kind=0,float t=0)
        {
            var delta=(b-a).Yto0();
            if(delta.sqrMagnitude<.0004f)return;
            Draw(wake,(a+b)*.5f,delta.AngleFlat(),diameter,delta.magnitude,c,edge,alpha,t,kind,Mathf.Min(28,delta.magnitude));
        }
        internal static void Gate(WindFormation wind,int now)
        {
            Vector3 center=wind.gate.ToVector3Shifted();
            float age=(300+now-wind.gateEnd)/300f;
            float alpha=Mathf.Clamp01(Mathf.Min(age,1-age)*18f);
            Draw(forms,center+Vector3.forward*1.24f,0,2.4f,3.1f,jade,whiteGold,alpha,1f,0,age);
            Bloom(center,6.5f,warm,jade,.57f*alpha,3,age,age*4f);
        }

        internal static void Meteor(Vector3 a,Vector3 b,int lane,float height,float t)
        {
            Vector3 across=Vector3.Cross(Vector3.up,(b-a).Yto0().normalized);
            Vector3 Point(float u)
            {
                float lift=GenMath.InverseParabola(u);
                return Vector3.Lerp(a,b,u)+Vector3.forward*(lift*(height+.27f*lane))+
                    across*(lane*lift*(.48f+.22f*Mathf.SmoothStep(0,1,(u-.42f)*6f)));
            }
            var tip=Point(t);
            var bend=Point(Mathf.Max(0,t-.075f));
            var tail=Point(Mathf.Max(0,t-.17f));
            Trail(tail,bend,.34f,sky,jade,.62f);
            Trail(bend,tip,.51f,whiteGold,jade,.96f,5,t);
            Bloom(tip,.88f+Mathf.Max(0,1f-Mathf.Abs(t-.5f)*14f)*.65f,whiteGold,sky,1f,6,t);
        }

        internal static void Lamp(Vector3 p,float power)
        {
            if(!lamps.Add(p))return;
            float t=seconds*2.25f+p.x*.7f;
            var lamp=p+new Vector3(-.73f+.055f*Mathf.Cos(t),0,.81f+.078f*Mathf.Sin(1.4f*t));
            Draw(palaceLamp,lamp,5f*Mathf.Sin(t),.65f,.975f,warm,jade,power,0,1,t);
        }
        internal static void DrawFlash(SkyFx k,Vector3 a,Vector3 b,float t)
        {
            float fade=1-t,ease=1-fade*fade,soft=Mathf.Min(1,fade*2);
            Vector3 at=Vector3.Lerp(a,b,ease);
            switch(k)
            {
                case SkyFx.Dash:
                    Trail(a,b,1.3f,warm,jade,.88f*soft,1,t);
                    Draw(cloud,at,0,1.9f,1.1f,warm,whiteGold,soft,t,7,0);
                    Draw(windEdge,at,(b-a).Yto0().AngleFlat(),1.4f,2.2f,jade,whiteGold,soft,t,7,0);
                    break;
                case SkyFx.Shock:
                    Bloom(b,5.4f,warm,jade,soft,1,t);
                    break;
                case SkyFx.Impact:
                    Bloom(b,3.8f,sky,whiteGold,soft,1,t);
                    Bloom(b,1.9f,whiteGold,jade,fade,6,t);
                    break;
                case SkyFx.Return:
                    Bloom(a,2.2f,sky,jade,soft,1,fade);
                    break;
                case SkyFx.Volley:
                    for(int i=-2;i<=2;i++)
                    {
                        var star=a+Polar(Mathf.PI*.5f+i*.64f,.9f+.28f*ease);
                        Bloom(star,.55f,whiteGold,sky,soft,6,t);
                        if(i>-2) Trail(star,a+Polar(Mathf.PI*.5f+(i-1)*.64f,.9f+.28f*ease),.15f,sky,jade,soft*.81f);
                    }
                    break;
                case SkyFx.Rebuild:
                    Bloom(a,10f,jade,whiteGold,soft,5,t);
                    break;
                case SkyFx.TwinBlade:
                    for(int i=-1;i<=1;i+=2)
                    {
                        var blade=b+new Vector3(i*(1.1f-1.3f*ease),0,1.5f-1.6f*ease);
                        Draw(sword,blade,180+i*42f,.65f,1.95f,jade,whiteGold,soft,t,8,0);
                    }
                    break;
                case SkyFx.Lamp:
                    Lamp(a,soft);
                    break;
                case SkyFx.Bell:
                    var crown=a+Vector3.forward*(1.43f+.25f*ease);
                    Draw(bell,crown,5f*Mathf.Sin(t*10)*fade,1.45f,1.59f,warm,whiteGold,
                        .95f*soft,t,6,0);
                    if(t>.18f)Bloom(a,3.46f,warm,whiteGold,fade*.66f,1,(t-.18f)/.82f,0,.53f);
                    break;
                case SkyFx.Mark:
                    if(marks.Add(a))
                        Bloom(a+Vector3.forward*(.78f+ease*.21f),.63f,whiteGold,sky,.96f*soft,6,t);
                    break;
                case SkyFx.SunRay:
                    Trail(a,b,.83f,jade,whiteGold,.91f*(1-t*t),5,t);
                    break;
            }
        }
    }

    public sealed partial class CompYunjianziShenji
    {
        internal void DrawRelics(int now)
        {
            var map=Pawn.Map;
            if(wind!=null && now<wind.gateEnd && JiuxiaoArt.Visible(map,wind.gate.ToVector3Shifted()))
                JiuxiaoArt.Gate(wind,now);
            if(ward?.lit==true && now<ward.litUntil && JiuxiaoArt.Visible(map,Pawn.DrawPos))
                JiuxiaoArt.Lamp(Pawn.DrawPos,.86f);
        }
    }
}
