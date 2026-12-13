using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public enum HuashenVfxKind { BindRise, BindBreak, Sweep, FleshHit, Drain, SeedFall, Hatch, SporeCrush, ShieldHit, BroodSever, Expose, Ascend, ReincarnationDeath, WorldDeath }

    // Separate artwork and choreography for these two bosses. No stock flecks or other bosses' effects.
    public class MapComponent_HuashenVfx : MapComponent
    {
        public struct Effect
        { public HuashenVfxKind kind; public Vector3 from,to; public int born,duration; public float size,angle; public Pawn owner; }
        readonly List<Effect> effects=new List<Effect>();
        readonly List<CompWorldEnd> domains=new List<CompWorldEnd>();
        readonly List<Hediff_WorldErosion> erosion=new List<Hediff_WorldErosion>();
        public const int Limit=160;
        public int ActiveCount=>effects.Count;
        public int DomainCount=>domains.Count;
        public MapComponent_HuashenVfx(Map map):base(map){}
        public void Register(CompWorldEnd domain){if(!domains.Contains(domain))domains.Add(domain);}
        public void Register(Hediff_WorldErosion h){if(!erosion.Contains(h))erosion.Add(h);}
        public void Add(HuashenVfxKind kind,Vector3 from,Vector3 to,float size,int duration,Pawn owner,float angle)
        {
            int now=HuashenUtility.Now;
            if(kind==HuashenVfxKind.Drain||kind==HuashenVfxKind.ShieldHit)
                for(int i=effects.Count-1;i>=Math.Max(0,effects.Count-12);i--)
                    if(effects[i].kind==kind&&effects[i].owner==owner&&now-effects[i].born<10&&(effects[i].from-from).sqrMagnitude<4)return;
            if(effects.Count>=Limit)effects.RemoveAt(0);
            effects.Add(new Effect{kind=kind,from=from,to=to,size=size,born=now,duration=Math.Max(1,duration),owner=owner,angle=angle});
        }
        public override void MapComponentTick()=>effects.RemoveAll(e=>HuashenUtility.Now-e.born>=e.duration);
        public override void MapComponentUpdate()
        {
            if(Find.CurrentMap!=map)return;
            MapComponentTick();
            domains.RemoveAll(c=>c?.Pawn==null||!c.Pawn.Spawned||c.Pawn.Map!=map||c.Pawn.Dead);
            // A field remains visible when its owner is just outside the camera view.
            foreach(var domain in domains)if(domain.Active)HuashenVfx.DrawDomain(domain);
            erosion.RemoveAll(h=>h.pawn==null||!h.pawn.Spawned||h.pawn.Map!=map||h.ShouldRemove||!h.pawn.health.hediffSet.hediffs.Contains(h));
            foreach(var h in erosion)if(!h.pawn.Position.Fogged(map))HuashenVfx.DrawErosion(h.pawn,h.Severity);
            foreach(var e in effects)
            {var cell=e.from.ToIntVec3();if(cell.InBounds(map)&&!cell.Fogged(map))HuashenVfx.DrawEffect(e,Mathf.Clamp01((HuashenUtility.Now-e.born)/(float)e.duration));}
        }
    }

    [StaticConstructorOnStartup]
    public static class HuashenVfx
    {
        public const string Root="Yunjianzi/Effects/Huashen/";
        public static readonly string[] AtlasNames={"ReincarnationBindV1","ReincarnationPowerV1","WorldSporeV1","WorldDomainV1"};
        static readonly Material[][] atlas=new Material[4][];
        static readonly Vector2[][] proportions=new Vector2[4][];
        static readonly MaterialPropertyBlock tint=new MaterialPropertyBlock();
        static float Ground=>AltitudeLayer.MoteLow.AltitudeFor();
        static float Over=>AltitudeLayer.MoteOverhead.AltitudeFor();
        static int Now=>HuashenUtility.Now;
        public static int LoadedSpriteCount {get;private set;}
        static void Load(int sheet)
        {
            if(atlas[sheet]!=null)return;
            var source=ContentFinder<Texture2D>.Get(Root+AtlasNames[sheet]);
            if(source==null)throw new InvalidOperationException("Missing dedicated Huashen atlas: "+AtlasNames[sheet]);
            int w=source.width/3,h=source.height/2;
            if(Math.Abs(w-h)>3)throw new InvalidOperationException("Huashen atlas must be a 3 by 2 square-cell sheet: "+AtlasNames[sheet]);
            var previous=RenderTexture.active;var rt=RenderTexture.GetTemporary(source.width,source.height,0,RenderTextureFormat.ARGB32);
            var read=new Texture2D(source.width,source.height,TextureFormat.RGBA32,false);
            try
            {
                Graphics.Blit(source,rt);RenderTexture.active=rt;read.ReadPixels(new Rect(0,0,source.width,source.height),0,0);read.Apply();
                var mats=new Material[6];var ratios=new Vector2[6];
                for(int f=0;f<6;f++)
                {
                    var pixels=read.GetPixels((f%3)*w,source.height-(f/3+1)*h,w,h);
                    int x0=w,y0=h,x1=0,y1=0,opaque=0;
                    for(int y=0;y<h;y++)for(int x=0;x<w;x++)if(pixels[y*w+x].a>.04f){x0=Math.Min(x0,x);y0=Math.Min(y0,y);x1=Math.Max(x1,x);y1=Math.Max(y1,y);opaque++;}
                    if(opaque<20||opaque>w*h*.96f)throw new InvalidOperationException("Empty or nontransparent VFX cell: "+AtlasNames[sheet]+"/"+f);
                    x0=Math.Max(0,x0-2);y0=Math.Max(0,y0-2);x1=Math.Min(w-1,x1+2);y1=Math.Min(h-1,y1+2);
                    int cw=x1-x0+1,ch=y1-y0+1;var crop=new Color[cw*ch];
                    for(int y=0;y<ch;y++)Array.Copy(pixels,(y+y0)*w+x0,crop,y*cw,cw);
                    var tex=new Texture2D(cw,ch,TextureFormat.RGBA32,false){name=AtlasNames[sheet]+"_"+f,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                    tex.SetPixels(crop);tex.Apply(false,true);mats[f]=MaterialPool.MatFrom(tex,ShaderDatabase.Transparent,Color.white);
                    float longest=Math.Max(cw,ch);ratios[f]=new Vector2(cw/longest,ch/longest);
                }
                atlas[sheet]=mats;proportions[sheet]=ratios;LoadedSpriteCount+=6;
            }
            finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.Destroy(read);}
        }
        public static void ValidateAssets(){for(int i=0;i<4;i++)Load(i);}
        static Vector3 Rad(float degrees,float radius){float a=degrees*Mathf.Deg2Rad;return new Vector3(Mathf.Sin(a)*radius,0,Mathf.Cos(a)*radius);}
        static float Phase(int seed)=>Mathf.Repeat(Mathf.Sin(seed*127.1f)*43758.5453f,1);
        static float Fade(float t)=>Mathf.Clamp01((1-t)*3);
        public static void Sprite(int sheet,int frame,Vector3 position,float size,float alpha=1,float angle=0,bool ground=false,float stretch=1)
        {
            if(alpha<=.005f)return;Load(sheet);position.y=ground?Ground:Over;
            var ratio=proportions[sheet][frame];tint.SetColor(ShaderPropertyIDs.Color,new Color(1,1,1,Mathf.Clamp01(alpha)));
            Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(position,Quaternion.AngleAxis(angle,Vector3.up),new Vector3(size*ratio.x*stretch,1,size*ratio.y)),atlas[sheet][frame],0,null,0,tint);
        }
        public static void Emit(Map map,HuashenVfxKind kind,Vector3 from,Vector3 to,float size=1,int duration=45,Pawn owner=null,float angle=0)
            =>map?.GetComponent<MapComponent_HuashenVfx>().Add(kind,from,to,size,duration,owner,angle);
        public static void DrawBindWarning(Vector3 center,float progress,int seed)
        {
            Sprite(0,0,center,3,.4f+.55f*progress,0,true);
            for(int i=0;i<4;i++){float a=i*90+seed%43;Sprite(0,5,center+Rad(a,1.45f-.2f*progress),.52f+.2f*progress,.75f,a-Now*.2f,true);}
        }
        public static void DrawBinding(Building_BindingTentacle binding,Vector3 center)
        {
            float pulse=1+.035f*Mathf.Sin(Now*.08f+binding.thingIDNumber);
            // Rear tendrils lie behind the pawn; the crossing front bands leave the hostage visible.
            Sprite(0,1,center+new Vector3(0,0,.18f),2.35f*pulse,1,0,true);
            Sprite(0,2,center-new Vector3(0,0,.08f),2.1f,1,0,false,2-pulse);
        }
        public static void DrawSweepWarning(CompReincarnation c)
        {
            float facing=Mathf.Atan2(c.sweepDirection.x,c.sweepDirection.z)*Mathf.Rad2Deg;
            float progress=1-Mathf.Clamp01((c.sweepUntil-Now)/90f);
            for(int i=-3;i<=3;i++)Sprite(0,5,c.Pawn.DrawPos+Rad(facing+i*20,6),.6f+.25f*progress,.35f+.5f*progress,facing+i*20,true);
            Sprite(1,0,c.Pawn.DrawPos+c.sweepDirection*1.7f,8.5f,.12f+.2f*progress,facing,true);
        }
        public static void DrawSpore(Building_WorldSpore spore,Vector3 at)
        {
            int stage=Math.Min(2,Math.Max(0,(Now-spore.born)/300));float pulse=1+.045f*Mathf.Sin(Now*.09f+spore.thingIDNumber);
            Sprite(3,1,at,2.2f,.32f,spore.thingIDNumber%360,true);
            Sprite(2,stage,at,(.95f+stage*.4f)*pulse);
            if(stage==2)for(int i=0;i<3;i++){float t=Mathf.Repeat(Now/110f+i/3f,1);Sprite(2,5,at+Rad(i*120+spore.thingIDNumber, .5f)+new Vector3(0,0,t*.9f),.22f,Mathf.Sin(t*Mathf.PI)*.7f);}
        }
        public static void DrawDomain(CompWorldEnd c)
        {
            Vector3 center=c.Pawn.DrawPos;bool active=c.Shielded;float breath=1+.008f*Mathf.Sin(Now*.025f);
            if(active)
            {
                Sprite(3,0,center,CompWorldEnd.Radius*2,.27f,0,true);
                // Sparse patches keep terrain, pawns and loose items readable within the domain.
                for(int i=0;i<12;i++)
                {
                    var p=center+Rad(i*137.5f,5+Phase(i+29)*15);var cell=p.ToIntVec3();
                    if(!cell.InBounds(c.Pawn.Map)||cell.Fogged(c.Pawn.Map))continue;
                    Sprite(3,1,p,3.5f+Phase(i+11)*3,.22f+.035f*Mathf.Sin(Now*.025f+i),i*51,true);
                }
                for(int i=0;i<18;i++)
                {
                    float t=Mathf.Repeat(Now/220f+Phase(i+7),1),a=i*137.5f+Mathf.Sin(Now*.01f+i)*3;
                    var p=center+Rad(a,4+Phase(i+41)*17)+new Vector3(0,0,t*1.2f);var cell=p.ToIntVec3();
                    if(cell.InBounds(c.Pawn.Map)&&!cell.Fogged(c.Pawn.Map))Sprite(2,5,p,.3f+Phase(i+31)*.3f,Mathf.Sin(t*Mathf.PI)*.45f,a*.15f);
                }
                Sprite(3,0,center,9.7f*breath,.3f,0,false);
                for(int i=0;i<CompWorldEnd.Threshold-c.kills;i++)Sprite(2,5,center+Rad(i*360f/CompWorldEnd.Threshold,4.4f),.48f,.7f,i*360f/CompWorldEnd.Threshold);
            }
            else
            {
                Sprite(3,3,center,8.5f,.45f,0,true);
                Sprite(3,5,center-new Vector3(0,0,1.5f),3,.22f+.08f*Mathf.Sin(Now*.08f));
            }
            if(c.waveUntil>Now)
            {
                int left=c.waveUntil-Now;
                if(left>60)
                {
                    float ready=1-(left-60)/120f;Sprite(3,2,center,30,.15f+.25f*ready,0,true);
                    Sprite(3,0,center,8,.4f,0,true);
                }
                else{float radius=4+11*(1-left/60f);Sprite(3,2,center,radius*2,.88f);}
            }
        }
        public static void DrawErosion(Pawn pawn,float severity)
        {
            if(!pawn.Spawned||severity<.15f)return;
            Sprite(3,1,pawn.DrawPos,1.35f,.2f+severity*.25f,0,true);
            int count=1+(int)(severity*3);
            for(int i=0;i<count;i++)Sprite(2,5,pawn.DrawPos+Rad(Now*.5f+i*360f/count,.55f)+new Vector3(0,0,.25f),.22f,.25f+severity*.45f,i*80);
        }
        public static void DrawEffect(MapComponent_HuashenVfx.Effect e,float t)
        {
            float fade=Fade(t);var target=e.owner?.Spawned==true?e.owner.DrawPos:e.to;
            switch(e.kind)
            {
                case HuashenVfxKind.BindRise:Sprite(0,1,e.from+new Vector3(0,0,(t-1)*.55f),e.size*(.7f+.3f*t),fade);Sprite(0,0,e.from,e.size*1.3f,fade*.65f,0,true);break;
                case HuashenVfxKind.BindBreak:Sprite(0,3,e.from,e.size*(1+t*.4f),fade);Sprite(0,4,e.from,e.size*(1-.2f*t),fade*.6f,0,true);break;
                case HuashenVfxKind.Sweep:Sprite(1,0,e.from+Rad(e.angle,1.5f),e.size,fade,e.angle-45+90*t);break;
                case HuashenVfxKind.FleshHit:Sprite(1,1,e.from,e.size*(.7f+t*.5f),fade,e.angle);break;
                case HuashenVfxKind.Drain:
                    for(int i=0;i<3;i++){float u=Mathf.Clamp01(t*1.25f-i*.12f);Vector3 p=Vector3.Lerp(e.from,target,u);p.z+=Mathf.Sin(u*Mathf.PI)*.7f;Sprite(1,2,p,.45f*e.size,Mathf.Sin(u*Mathf.PI),180+Mathf.Atan2(target.x-e.from.x,target.z-e.from.z)*Mathf.Rad2Deg);}
                    Sprite(1,3,target,2.4f,Mathf.Sin(t*Mathf.PI)*.65f);break;
                case HuashenVfxKind.SeedFall:Sprite(2,5,e.from+new Vector3(0,0,(1-t)*4),.55f,fade);Sprite(3,1,e.from,1+t,.3f*t,0,true);break;
                case HuashenVfxKind.Hatch:Sprite(2,3,e.from,e.size*(1+.25f*t),fade);Scatter(2,5,e.from,7,t,e.size,fade);break;
                case HuashenVfxKind.SporeCrush:Sprite(2,4,e.from,e.size*(1+.3f*t),fade);Scatter(2,5,e.from,4,t,e.size*.7f,fade*.6f);break;
                case HuashenVfxKind.ShieldHit:Sprite(3,5,e.from,e.size*(.6f+.7f*t),fade);Sprite(3,0,target,9.7f,.35f*fade);break;
                case HuashenVfxKind.BroodSever:Scatter(2,5,e.from,5,t,1.6f,fade);Sprite(3,3,target,9.7f,.4f*fade);break;
                case HuashenVfxKind.Expose:Sprite(3,3,e.from,e.size*(1+t),fade);Sprite(3,0,e.from,44*(1-t),fade*.4f,0,true);Scatter(2,5,e.from,12,t,5,fade);break;
                case HuashenVfxKind.Ascend:Sprite(3,0,e.from,44*(.25f+.75f*t),Mathf.Sin(t*Mathf.PI)*.5f,0,true);Sprite(3,5,e.from,7*(1-t*.5f),fade*.6f);break;
                case HuashenVfxKind.ReincarnationDeath:Sprite(1,4,e.from,e.size*(1-.35f*t),fade);Sprite(1,5,e.from,e.size*(1+t*.3f),fade);Scatter(1,2,e.from,9,t,e.size*.5f,fade*.6f);break;
                case HuashenVfxKind.WorldDeath:Sprite(3,4,e.from,e.size*(1+t*.5f),fade);Sprite(3,3,e.from,e.size*(1+t),fade*.6f);Scatter(2,5,e.from,16,t,e.size,fade);break;
            }
        }
        static void Scatter(int sheet,int frame,Vector3 at,int count,float t,float radius,float alpha)
        {for(int i=0;i<count;i++)Sprite(sheet,frame,at+Rad(i*137.5f,radius*t*(.4f+.6f*Phase(i+19)))+new Vector3(0,0,Mathf.Sin(t*Mathf.PI)*.7f),.3f+Phase(i+4)*.4f,alpha,i*39+t*50);}
    }
}
