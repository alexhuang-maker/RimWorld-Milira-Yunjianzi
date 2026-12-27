using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal enum SkyFx { Flag,Pull,Thrust,Spear,Blade,WindEdge,Cleave,Fold,Sweep,Echo,Fusion,Mark,SunRay,Split,Lamp,Bell,TwinBlade,Parry,Rebuild,Cover }
    public sealed partial class JiuxiaoField
    {
        private struct Flash
        {
            internal SkyFx kind;
            internal Vector3 a,b,focus;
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
        internal void Emit(SkyFx kind,Vector3 a,Vector3 b,int ticks,Vector3 focus=default,int delay=0,Pawn carrier=null)
        {
            if(map!=Find.CurrentMap)return;
            // Multiple blocks in the same burst share one feedback wave.
            if(kind==SkyFx.Mark || kind==SkyFx.Lamp || kind==SkyFx.Bell || kind==SkyFx.TwinBlade || kind==SkyFx.Parry)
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
            flashes.Add(new Flash{kind=kind,a=a,b=b,focus=focus,carrier=carrier,tick=GenTicks.TicksGame+delay,life=ticks});
        }
        // A paused save or a newly selected map can have a live flag but no
        // cached portrait. Rebuild it outside the draw callback without ticking combat.
        public override void MapComponentUpdate()
        {
            if(map!=Find.CurrentMap)return;
            int now=GenTicks.TicksGame;
            foreach(var unit in units)
                if(unit.Pawn.Map==map)
                {
                    unit.PrepareShadow(now);
                    unit.PrepareReflection(now);
                }
        }
        public override void MapComponentDraw()
        {
            if(map!=Find.CurrentMap)return;
            int now=GenTicks.TicksGame;
            int active=0;
            foreach(var fx in flashes)if(now>=fx.tick && now<fx.tick+fx.life &&
                (JiuxiaoArt.Visible(map,fx.a) || JiuxiaoArt.Visible(map,fx.b)))active++;
            foreach(var unit in units)active+=unit.VisibleFlights(map);
            JiuxiaoArt.Begin(now,active);
            foreach(var gate in gates)
                if(now<gate.end && gate.Leader!=null && JiuxiaoArt.Visible(map,gate.center.ToVector3Shifted(),gate.Reach+1))
                    JiuxiaoArt.Gate(gate,now);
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
                    JiuxiaoArt.DrawFlash(f.kind,f.a,f.b,f.focus,t);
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
        static readonly Material descent=DefDatabase<MaterialDef>.GetNamed("YJZ_CloudDescent").Material;
        static readonly int footprint=Shader.PropertyToID("_Footprint");
        static readonly int cloudScale=Shader.PropertyToID("_CloudScale");
        // Each tier has a separate silhouette. The first tier is the default forms texture.
        static readonly Material[] gateArt={
            forms,
            new Material(forms) { mainTexture=ContentFinder<Texture2D>.Get("Yunjianzi/Effects/Jiuxiao/JadeSanctum") },
            new Material(forms) { mainTexture=ContentFinder<Texture2D>.Get("Yunjianzi/Effects/Jiuxiao/SunDragonGate") }
        };
        static readonly Material palaceLamp=new(forms) { mainTexture=ContentFinder<Texture2D>.Get("Yunjianzi/Effects/Jiuxiao/PalaceLamp") };
        static readonly Material windEdge=new(forms) { mainTexture=ContentFinder<Texture2D>.Get("Yunjianzi/Effects/Jiuxiao/WindEdge") };
        static readonly Material bell=new(forms) { mainTexture=ContentFinder<Texture2D>.Get("Yunjianzi/Effects/Jiuxiao/HeavenBell") };
        static readonly Material feather=new(forms) { mainTexture=ContentFinder<Texture2D>.Get("Yunjianzi/Mingsheng/Feather") };
        static readonly Material sword=new(forms) { mainTexture=ContentFinder<Texture2D>.Get("Yunjianzi/Apparel/CloudSwordArray/CloudSwordBlade") };
        static readonly int color=Shader.PropertyToID("_Color"),accent=Shader.PropertyToID("_Accent"),motion=Shader.PropertyToID("_Motion");
        static float seconds,density;
        static int budget;
        static bool dense;
        static readonly HashSet<Vector3> lamps=new(),marks=new(),parries=new();
        static readonly HashSet<(Vector3,Vector3,float)> moving=new();
        internal static void Begin(int tick,int count)
        {
            seconds=tick/60f;
            density=.95f/Mathf.Sqrt(Mathf.Max(1f,count*.13f));
            budget=200;
            dense=count>32;
            lamps.Clear();marks.Clear();parries.Clear();moving.Clear();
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
        private static void CrushCloud(JiuxiaoGate gate,int now,Vector3 center,float alpha)
        {
            const int fall=36, disperse=30;
            int age=now-gate.lastCrush;
            if(age<0 || age>=disperse)
            {
                age=now-gate.nextCrush;
                if(age<=-fall || age>=0 || gate.nextCrush>=gate.end)return;
                if(gate.cloudAt!=gate.nextCrush)gate.Leader.PreviewCloud(gate);
            }
            // Gather over the sun disc, open from the centre and keep sinking
            // as the outer curls unfurl. Only contact reaches the full footprint.
            float t=age<0?age/(float)fall:age/(float)disperse;
            float travel=Mathf.Min(1f,1f+t);
            float spread=Mathf.SmoothStep(0,1,travel);
            float lift=4.62f*(1f-travel*travel*(2.2f-1.2f*travel));
            float fade=age<0?Mathf.SmoothStep(0,1,travel*4f):1f-Mathf.SmoothStep(0,1,t);
            bool vertical=gate.axis.z!=0;
            float length=gate.Reach*2+1,depth=Mathf.FloorToInt(gate.Width)*2+1;
            float width=Mathf.Lerp(1.9f,vertical?depth:length,spread);
            float height=Mathf.Lerp(1.3f,vertical?length:depth,spread);
            tint.SetVector(footprint,gate.cloudCells);
            tint.SetVector(cloudScale,new Vector4((vertical?height:width)/length,(vertical?width:height)/depth,spread,0));
            Draw(descent,center+Vector3.forward*lift,0,width,height,
                warm,whiteGold,alpha*fade,t,0,vertical?1:0);
        }
        internal static void Gate(JiuxiaoGate gate,int now)
        {
            Vector3 center=gate.center.ToVector3Shifted();
            int left=gate.end-now;
            float elapsed=now-gate.opened+1;
            float rank=gate.rank;
            int age=now-gate.grewAt;
            if(gate.grewAt>=0 && age<14)
            {
                float grow=Mathf.SmoothStep(0,1,age/14f);
                center=Vector3.Lerp(gate.growFrom.ToVector3Shifted(),center,grow);
                rank=Mathf.Lerp(gate.previousRank,rank,grow);
            }
            float width=2.18f+.72f*(rank-1);
            float height=3.08f+.84f*(rank-1);
            float open=Mathf.Clamp01(elapsed/16f);
            float alpha=Mathf.Min(open*2f,Mathf.Clamp01(left/16f));
            if(gate.rank==JiuxiaoGate.MaxRank)CrushCloud(gate,now,center,alpha);
            // A single travelling glint across the shared gate, even if it
            // interrupts several shots. The facade stays legible between pulses.
            float wave=-1f;
            if(now-gate.lastCrush<28)wave=(now-gate.lastCrush)/28f;
            else if(now-gate.lastSilence<16)wave=(now-gate.lastSilence)/16f;
            else if(age>=0 && age<18)wave=age/18f;
            Draw(gateArt[gate.rank-1],center+Vector3.forward*(height*.398f),0,width,height,
                jade,whiteGold,alpha,open,0,wave);
        }
        // Reuse the fire avatar's world-render capture. Only the image belongs
        // to this cast, the spear and shield textures are shared mod assets.
        static readonly Material spearImage=new(forms) { mainTexture=ContentFinder<Texture2D>.Get("Yunjianzi/Weapons/ShenjiSpear_Tianjiang") };
        static readonly Material shieldImage=new(forms) { mainTexture=ContentFinder<Texture2D>.Get("Yunjianzi/Apparel/ShenjiMelee/Shield_Tianjiang") };
        internal static Material Capture(Pawn source,Rot4 view)
        {
            const int size=192;
            var previous=RenderTexture.active;
            var surface=RenderTexture.GetTemporary(size,size,24,RenderTextureFormat.ARGB32);
            try
            {
                Find.PawnCacheRenderer.RenderPawn(source,surface,Vector3.zero,1f,0f,view,
                    renderHead:source.health.hediffSet.HasHead,renderHeadgear:true,renderClothes:true,portrait:false);
                RenderTexture.active=surface;
                var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                tex.ReadPixels(new Rect(0,0,size,size),0,0);
                tex.Apply(false,true);
                return new Material(forms){mainTexture=tex};
            }
            finally {RenderTexture.active=previous;RenderTexture.ReleaseTemporary(surface);}
        }
        internal static void Shadow(WindFormation w,int now)
        {
            if(w.image==null)return;
            float age=Mathf.Clamp01(Mathf.Min((481-w.flagEnd+now)/16f,(w.flagEnd-now)/25f));
            float jab=Mathf.Sin(Mathf.PI*Mathf.Clamp01((now-w.jabAt)/21f));
            float block=Mathf.Sin(Mathf.PI*Mathf.Clamp01((now-w.blockAt)/29f));
            float side=w.facing.x<0?-1f:1f;
            var forward=w.facing.normalized;
            var p=w.Post+forward*(.36f*jab)+Vector3.forward*(.049f*Mathf.Sin(seconds*3));
            float tilt=side*(62f+4f*Mathf.Sin(seconds*2.8f));
            float aim=Mathf.LerpAngle(side>0?-tilt:180f-tilt,forward.AngleFlat()-90f,jab);
            var hand=p+new Vector3(side*.35f,0,.09f+.24f*block)+forward*(jab*.37f);
            float action=Mathf.Max(jab,block);
            Draw(w.image,p,0,2.86f,2.86f,jade,whiteGold,(.76f+.23f*action)*age,age,2,action);
            Draw(spearImage,hand,aim,2.85f,2.85f,jade,whiteGold,(.69f+.31f*jab)*age,age,3,jab);
            float r=1.09f+.23f*block;
            Draw(shieldImage,p+new Vector3(-.31f*side,0,-.13f+.25f*block),side*(13-11*block),
                r,r,jade,whiteGold,(.57f+.43f*block)*age,age,3,block);
        }
        internal static Vector3 Orbit(Vector3 p,int i,int n,int tick)
            =>p+Polar(tick*.041f+i*(2*Mathf.PI/n),1.08f);
        static void WindBlade(Vector3 p,Vector3 direction,float size,float alpha,float charge)
        {
            var f=direction.Yto0().normalized;
            if(f.sqrMagnitude<.01f)f=Vector3.right;
            Draw(windEdge,p-f*(.24f*size),f.AngleFlat()-90f,size*.85f,size,jade,whiteGold,alpha,charge,4,0);
        }
        internal static void Forge(Vector3 pos,int count,int cuts,int tick)
        {
            // The charge is a curl of wind on the firing side. A blade takes shape only on release.
            var air=Orbit(pos,0,1,tick);
            var along=Vector3.Cross(Vector3.up,air-pos)*.63f;
            Trail(air-along,air+along,.72f,jade,cuts>0?warm:whiteGold,.22f+.08f*count,6);
        }
        internal static void Mirror(Vector3 p,StarFormation stars,int now)
        {
            int elapsed=now-stars.splitTick;
            int pursuit=now-stars.focusTick-5;
            bool follow=stars.focusTick>=0 && pursuit>=-10 && pursuit<23;
            if(follow)elapsed=pursuit;
            else if(stars.remaining>0 && now>=stars.fire-9)elapsed=now-stars.fire;
            if(elapsed< -10 || elapsed>=23)return;
            if(stars.mirrorSide==0)stars.mirrorSide=stars.a.x<p.x?-1:1;
            float side=stars.mirrorSide;
            float gather=Mathf.SmoothStep(0,1,(elapsed+10)/10f);
            float release=Mathf.SmoothStep(0,1,elapsed/5f)*Mathf.SmoothStep(1,0,(elapsed-5)/16f);
            float fade=gather*Mathf.SmoothStep(1,0,(elapsed-8)/15f);
            float tilt=side*(-17f+7f*gather-9f*release);
            float width=(.65f+.35f*gather-.15f*release)*1.12f;
            // If a cast first becomes visible during a shot the water can precede its reflection by a frame.
            Draw(stars.reflection??forms,stars.MirrorCenter(p,now),tilt,width,1.63f,
                sky,follow?whiteGold:jade,.91f*fade,(elapsed+10)/33f,5,stars.reflection!=null?side:0);
        }
        internal static void Lamp(Vector3 p,float power)
        {
            if(!lamps.Add(p))return;
            float t=seconds*2.25f+p.x*.7f;
            var lamp=p+new Vector3(-.73f+.055f*Mathf.Cos(t),0,.81f+.078f*Mathf.Sin(1.4f*t));
            Draw(palaceLamp,lamp,5f*Mathf.Sin(t),.65f,.975f,warm,jade,power,0,1,t);
        }
        static void Fan(Vector3 p,Vector3 toward,float t)
        {
            Vector3 d=(toward-p).Yto0().normalized;
            if(d.sqrMagnitude<.01f)d=Vector3.forward;
            float open=Mathf.SmoothStep(0,1,t*4);
            for(int i=-1;i<=1;i++)
            {
                var normal=Quaternion.AngleAxis(i*(9+21*open),Vector3.up)*d;
                float angle=normal.AngleFlat()+52f;
                var center=p+normal*(.63f+.21f*open+.08f*t);
                Draw(feather,center,angle,1.5f,1.5f,jade,whiteGold,
                    (.92f-.23f*Mathf.Abs(i))*Mathf.Min(1f,(1-t)*1.7f),t,7,i);
            }
        }
        internal static void DrawFlash(SkyFx k,Vector3 a,Vector3 b,Vector3 focus,float t)
        {
            float fade=1-t,ease=1-fade*fade,soft=Mathf.Min(1,fade*2);
            Vector3 at=Vector3.Lerp(a,b,ease);
            switch(k)
            {
                case SkyFx.Cover:
                    // A brief two-part current connects the displaced avatar,
                    // the actual protection centre and the protected ally.
                    var tipIn=Vector3.Lerp(a,focus,Mathf.Clamp01(t*3f));
                    var tipOut=Vector3.Lerp(focus,b,Mathf.Clamp01((t-.28f)*1.85f));
                    Trail(a,tipIn,.56f,jade,whiteGold,soft*.63f);
                    Trail(focus,tipOut,.60f,jade,whiteGold,soft*.72f);
                    Bloom(focus,.75f,jade,whiteGold,soft*.60f);
                    break;
                case SkyFx.WindEdge:
                    Vector3 Along(float x)=>Vector3.Lerp(Vector3.Lerp(a,focus,x),Vector3.Lerp(focus,b,x),x);
                    float u=t*(1.38f-.38f*t);
                    var tip=Along(u);
                    var tail=Along(Mathf.Max(0,u-.21f));
                    float arc=Mathf.Sin(Mathf.PI*t);
                    Trail(tail,tip,.85f,jade,whiteGold,.52f*soft,0);
                    WindBlade(tip,Vector3.Lerp(focus-a,b-focus,u),1.47f+.43f*arc,Mathf.Min(1,fade*5),arc);
                    if(t>.72f)Bloom(b,1.99f,jade,warm,fade*2.2f,1,(t-.72f)/.28f);
                    break;
                case SkyFx.Echo:case SkyFx.Fusion:
                    ReflectedBeam(a,b,t,k==SkyFx.Fusion);
                    break;
                case SkyFx.Split:
                    // Both rays leave the same glass, even when they acquire a single foe.
                    float front=Mathf.Min(1f,t*1.44f);
                    var ray=(b-a).Yto0();
                    if(ray.sqrMagnitude>.001f)
                    {
                        var across=new Vector3(ray.z,0,-ray.x).normalized;
                        float curve=Vector3.Dot(across,focus-a)/2.76f;
                        Draw(wake,(a+b)*.5f,ray.AngleFlat(),2.76f,ray.magnitude,sky,jade,soft,front,4,curve);
                    }
                    var last=Vector3.Lerp(Vector3.Lerp(a,focus,front),Vector3.Lerp(focus,b,front),front);
                    // The two fronts coincide at launch. Fade in their glints beyond the rim.
                    Bloom(last,.79f,whiteGold,jade,.7f*soft*Mathf.SmoothStep(0,1,front*4f));
                    if(t>.64f && !dense)Bloom(b,.82f,sky,whiteGold,soft*.68f);
                    break;
                case SkyFx.Parry:
                    if(parries.Add(a))Fan(a,b,t);
                    break;
                case SkyFx.Rebuild:
                    Bloom(a,3.72f,jade,whiteGold,soft,5,t);
                    break;
                case SkyFx.Flag:
                    Trail(a-Vector3.forward*.46f,a+Vector3.forward*1.18f,.96f,warm,jade,.72f*fade,2,t);
                    break;
                case SkyFx.Cleave:
                    Bloom(a,5.65f,jade,whiteGold,soft*.87f,3,t,-5.6f*t);
                    break;
                case SkyFx.TwinBlade:
                    var normal=(b-a).Yto0().normalized;
                    var block=a+normal*(.59f+.29f*ease);
                    Draw(sword,block,normal.AngleFlat()+68f+31f*ease,.65f,1.95f,jade,whiteGold,soft,t,8,0);
                    break;
                case SkyFx.Blade:
                    var line=(b-a).Yto0();
                    if(line.sqrMagnitude<.001f)break;
                    var rear=Vector3.Lerp(a,b,Mathf.Max(0,ease-.23f));
                    Trail(rear,at,.52f,warm,jade,.68f*soft);
                    Draw(sword,at-line.normalized*.35f,line.AngleFlat(),.50f,1.5f,warm,whiteGold,soft,t,8,1);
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
                case SkyFx.Thrust:
                    // Only the leading tip of the thrust is visible. Adjacent gates
                    // cannot join up into a long, solid line through the front rank.
                    if(!moving.Add((a,b,t)))break;
                    var start=Vector3.Lerp(a,b,Mathf.Max(0f,ease-.34f));
                    Trail(start,at,.43f,whiteGold,jade,.75f*soft,5,t);
                    break;
                case SkyFx.Pull:case SkyFx.Spear:
                    Trail(a,b,k==SkyFx.Spear?.70f:.50f,jade,whiteGold,soft*.77f,1,t);
                    if(!dense)Bloom(at,.78f,whiteGold,jade,.62f*fade);
                    break;
                case SkyFx.Mark:
                    if(marks.Add(a))
                        Bloom(a+Vector3.forward*(.78f+ease*.21f),.63f,whiteGold,sky,.96f*soft,6,t);
                    break;
                case SkyFx.SunRay:
                    Trail(a,b,.83f,jade,whiteGold,.91f*(1-t*t),5,t);
                    break;
                case SkyFx.Fold:
                    if(!moving.Add((a,b,t)))break;
                    Trail(Vector3.Lerp(a,focus,t),Vector3.Lerp(b,focus,t),.56f,sky,jade,soft*.8f);
                    break;
                case SkyFx.Sweep:
                    if(!moving.Add((a,b,t)))break;
                    Trail(a,b,.56f,sky,jade,soft*.75f,1,t);
                    if(!dense)Bloom(at,.57f,whiteGold,sky,.82f*fade,6,t);
                    break;
            }
        }
        static void ReflectedBeam(Vector3 a,Vector3 b,float t,bool fusion)
        {
            var d=(b-a).Yto0();
            if(d.sqrMagnitude<.002f)return;
            var origin=a;
            float open=Mathf.SmoothStep(0,1,t*4.4f);
            float fade=Mathf.Clamp01((1-t)*3.5f);
            var edge=fusion?whiteGold:jade;
            var core=fusion?jade:sky;
            if(!fusion && !dense)Bloom(origin,.72f,core,edge,open*fade*.6f);
            if(t<.21f)return;
            float phase=Mathf.Clamp01((t-.21f)/.62f);
            var head=Vector3.Lerp(origin,b,phase);
            var start=Vector3.Lerp(origin,b,Mathf.Max(0,phase-(fusion?.89f:.52f)));
            Trail(start,head,fusion?.92f:.66f,core,edge,.89f*fade,5,t);
            Bloom(head,fusion?.99f:.73f,edge,core,fade*.8f);
        }
    }
    public sealed partial class CompYunjianziShenji
    {
        internal void PrepareReflection(int now)
        {
            if(stars==null || stars.reflection!=null || now>=stars.end || Pawn.Dead || Pawn.Downed ||
                !JiuxiaoArt.Visible(Pawn.Map,Pawn.DrawPos))return;
            if(now-stars.splitTick>=23 && (stars.remaining==0 || now<stars.fire-10) &&
                (stars.focusTick<0 || now<stars.focusTick-5 || now>=stars.focusTick+28))return;
            stars.reflection=JiuxiaoArt.Capture(Pawn,Rot4.South);
        }
        internal int VisibleFlights(Map map)=>wind?.flights?.Count>0 && JiuxiaoArt.Visible(map,Pawn.DrawPos)?wind.flights.Count:0;
        internal void DrawRelics(int now)
        {
            var map=Pawn.Map;
            if(wind!=null)
            {
                if(wind.flights!=null)
                    foreach(var blade in wind.flights)
                    {
                        if(!HostileUnit(blade.target) || now>=blade.due)continue;
                        var end=blade.target.DrawPos;
                        if(JiuxiaoArt.Visible(map,blade.start) || JiuxiaoArt.Visible(map,end))
                            JiuxiaoArt.DrawFlash(SkyFx.WindEdge,blade.start,end,blade.bend,
                                Mathf.InverseLerp(blade.launched,blade.due,now));
                    }
                if(now<guardUntil && (wind.shooters.Count>0 || wind.cuts>0) && JiuxiaoArt.Visible(map,Pawn.DrawPos))
                    JiuxiaoArt.Forge(Pawn.DrawPos,wind.shooters.Count,wind.cuts,now);
                if(now<wind.flagEnd && JiuxiaoArt.Visible(map,wind.flag.ToVector3Shifted()))
                    JiuxiaoArt.Shadow(wind,now);
            }
            if(stars!=null && now<stars.end && JiuxiaoArt.Visible(map,Pawn.DrawPos))
                JiuxiaoArt.Mirror(Pawn.DrawPos,stars,now);
            if(ward!=null && now<ward.litUntil && JiuxiaoArt.Visible(map,Pawn.DrawPos) && CanCommand)
                JiuxiaoArt.Lamp(Pawn.DrawPos,Mathf.Max(ward.lit ? .87f : .48f,Mathf.Clamp01((ward.lampFlashEnd-now)/14f)));
        }
    }
}
