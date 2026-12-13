using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal sealed partial class CloudQilinMotion
    {
        struct Footfall { public Vector3 at; public int time; public float sign; }
        readonly Footfall[] prints = new Footfall[6];
        int stepCount;
        int roar=-100,claw=-100,breath=-1,arrival=-100,spine=-100;
        Rot4 clawFace,breathFace;
        Vector3 clawPoint;

        static Rot4 Face(Vector3 p,Vector3 end,Rot4 fallback)
        {
            var d=end-p;d.y=0;
            return d.sqrMagnitude<.001f ? fallback : Rot4.FromAngleFlat(Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg);
        }
        static Vector3 Snout(Rot4 facing,int stage)
        {
            if(!facing.IsHorizontal)return new Vector3(0,0,facing==Rot4.North?.34f:.034f);
            float sign=facing==Rot4.West?-1:1;
            return new Vector3(sign*(stage==4?.418f:.464f),0,stage==5?.128f:.072f);
        }
        public void Appear() => arrival=Now;
        public void Roar() => roar=Now;
        public void Rake(Pawn pawn,Vector3 impact)
        {
            claw=Now; clawPoint=impact;
            clawFace=Face(pawn.DrawPos,impact,pawn.Rotation);
        }
        public void Breathe(Pawn pawn,Vector3 end)
        {
            breath=Now;
            var pos=pawn.DrawPos;
            breathFace=Face(pos,end,pawn.Rotation);
            stormEnd=end;
            strokes.Clear();
            pawn.Map.GetComponent<MapComponent_YunjianziPurpleLightning>().ThunderAt(end);
        }
        public void SpineFlash(Pawn pawn,Vector3 end,float scale)
        {
            spine=Now;
            spineOrigin=pawn.DrawPos+Vector3.forward*(.14f*scale);
            spineEnd=end;
        }
        void TouchDown(Vector3 pos,Rot4 facing,float scale,bool hind,bool far)
        {
            float sign=facing==Rot4.West?-1:1;
            float foot=hind?-1:1;
            float x=facing.IsHorizontal ? sign*(foot*.195f+Span(scale)*.25f+(far?.059f:0)) : .086f*foot;
            prints[stepCount%prints.Length]=new Footfall {
                at=pos+new Vector3(x,0,far?-.38f:-.415f)*scale, time=Now, sign=facing.IsHorizontal?sign:foot };
            stepCount++;
        }
        void DrawWeather(Vector3 pos,Vector3 muzzle,Rot4 facing,float scale,int stage,float charge)
        {
            int now=Now;
            if(StormVisible || now-spine<12) DrawStorm(muzzle,stage);
            for(int i=0;i<Mathf.Min(stepCount,prints.Length);i++)
            {
                var mark=prints[i];
                float u=(now-mark.time)/29f;
                if(u<0 || u>=1 || (mark.at-pos).sqrMagnitude>49)continue;
                float size=scale*(.26f+u*.27f);
                var point=mark.at+new Vector3(-mark.sign*.16f*scale*u,0,u*.095f*scale);
                BossVfx.CloudPrint(point,size,mark.sign,.58f*(1-u),i%2==0);
            }
            var low=pos-Vector3.forward*(scale*.38f);
            if(now-arrival<60)BossVfx.CloudRing(low,scale,(now-arrival)/60f,true,stage);
            if(now-roar<44)BossVfx.CloudRing(low,scale,(now-roar)/44f,false,stage);
            if(now-claw<19)BossVfx.JadeSplinters(clawPoint,(now-claw)/19f,stage);
            if(now-spine<22)BossVfx.JadeSplinters(pos+Vector3.forward*(.14f*scale),(now-spine)/22f,stage);
            if(charge>0 || Exhaling && now-breath<20)
            {
                float after=Mathf.Clamp01((now-breath)/20f);
                BossVfx.QilinChannel(muzzle,scale,facing,charge,after,stage);
            }
        }
    }

    public static partial class BossVfx
    {
        static float CloudHeight=>AltitudeLayer.PawnState.AltitudeFor();
        static readonly Material StepCloud=MaterialPool.MatFrom("Yunjianzi/Qilin/Mist",ShaderDatabase.TransparentPostLight);
        static readonly Material ThreadCloud=MaterialPool.MatFrom("Yunjianzi/Qilin/Wisp",ShaderDatabase.TransparentPostLight);
        static readonly Color MistJade=new Color(.66f,1f,.94f);
        static readonly Color CloudGold=new Color(1f,.81f,.39f);
        static readonly Mesh CloudBand=BandMesh(6,.68f,.018f);
        static readonly Mesh JadeBoundary=BandMesh(1,1,.004f);
        static readonly Mesh JadeInlay=BandMesh(12,.35f,.008f);
        static readonly Material JadeLight=QilinBloom();
        static Material QilinBloom()
        {
            const int n=64;
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,true){name="YJZ_CloudLight",wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color[n*n];
            for(int i=0;i<pixels.Length;i++)
            {
                float x=(2*(i%n)+1f)/n-1f,z=(2*(i/n)+1f)/n-1f;
                float r=x*x+z*z;
                pixels[i]=new Color(1,1,1,Mathf.Clamp01(.75f*Mathf.Exp(-r*7f)+Mathf.Exp(-r*54f)));
            }
            tex.SetPixels(pixels);tex.Apply(true,true);
            return MaterialPool.MatFrom(tex,ShaderDatabase.MoteGlow,Color.white);
        }
        internal static void QilinWard(Vector3 p,float radius,float charge)
        {
            // The radius is gameplay information. Only the inlaid arcs pulse.
            p.y=AltitudeLayer.Pawn.AltitudeFor()-.05f;
            float angle=(Now%3600)*.1f;
            var tint=Color.Lerp(new Color(.37f,.64f,.62f),MistJade,charge);
            Stamp(JadeBoundary,p,radius,0,Fade(tint,.32f));
            Stamp(JadeInlay,p,radius-.104f,angle,Fade(tint,.49f+.11f*Mathf.Sin(Now*.055f)));
            for(int i=0;i<4;i++)
            {
                float a=(i*90-angle)*Mathf.Deg2Rad;
                var knot=p+Rad(a,radius);
                MeshAt(Glint,knot,new Vector3(.18f,1,.075f),-a*Mathf.Rad2Deg,Fade(CloudGold,.88f));
                MeshAt(MeshPool.plane10,knot,Vector3.one*.72f,0,Fade(tint,.54f),JadeLight);
            }
        }
        internal static void CloudPrint(Vector3 p,float width,float sign,float opacity,bool ribbon)
        {
            p.y=AltitudeLayer.Pawn.AltitudeFor()-.026f;
            var plane=sign<0 ? MeshPool.plane10Flip : MeshPool.plane10;
            MeshAt(plane,p,new Vector3(width,1,width*.375f),0,Fade(MistJade,opacity),ribbon?ThreadCloud:StepCloud);
        }
        internal static void CloudRing(Vector3 p,float scale,float t,bool summon,int stage)
        {
            if(t<0 || t>=1)return;
            float ease=t*(2-t),fade=Mathf.Sin(t*Mathf.PI);
            float r=scale*(summon?1.08f-.77f*ease:.12f+1.05f*ease);
            p.y=AltitudeLayer.Pawn.AltitudeFor()-.04f;
            MeshAt(CloudBand,p,new Vector3(r,1,r*.52f),0,Fade(CloudGold,fade*.77f));
            for(int i=0;i<6;i++)
            {
                float angle=i*(Mathf.PI/3)+ease*(summon?2.3f:.84f);
                Vector3 q=p+new Vector3(Mathf.Cos(angle)*r,0,Mathf.Sin(angle)*r*.5f);
                CloudPrint(q,scale*(.45f+.48f*fade),Mathf.Sin(angle),fade*.76f,i%2==0);
                q.z+=scale*.42f*t;
                Stamp(Glint,q.WithY(CloudHeight),(.038f+.014f*(i%3))*scale*fade,i*33+85*t,
                    Fade(i%2==0?CloudGold:LightningPalette.Core(stage),fade));
            }
        }
        internal static void JadeSplinters(Vector3 center,float t,int stage)
        {
            if(t<0 || t>=1)return;
            float fade=1-t;
            for(int i=0;i<9;i++)
            {
                float a=2.4f*i+.5f*t;
                var p=center+Rad(a,(1-fade*fade)*(.54f+.25f*(i%4)));
                float r=fade*(.09f+.032f*(i%3));
                MeshAt(Glint,p.WithY(CloudHeight),new Vector3(.44f*r,1,r),90f-a*Mathf.Rad2Deg,
                    Fade(i%2==0?CloudGold:LightningPalette.Core(stage),fade));
            }
        }
        internal static void QilinChannel(Vector3 jaw,float scale,Rot4 facing,float gather,float after,int stage)
        {
            jaw.y=CloudHeight+.01f;
            float strength=gather>0?gather:1-after;
            var accent=LightningPalette.Edge(stage);
            float sign=facing==Rot4.West?-1:1;
            for(int i=0;i<8;i++)
            {
                float u=Mathf.Repeat((Now%31)/31f+i*.381966f,1);
                var start=facing.IsHorizontal
                    ? new Vector3(-sign*(.23f+.049f*i),0,.23f+.09f*(i%3))
                    : new Vector3((i%2==0?-1:1)*(.18f+.038f*i),0,.32f);
                float a=1-u;
                Vector3 point=jaw+scale*(start*a+Rad(i*2.4f+u*4,.085f*Mathf.Sin(Mathf.PI*u)));
                Stamp(Glint,point,.041f*scale*strength*Mathf.Sin(Mathf.PI*u),i*28+u*83,accent);
            }
            float radius=.13f*scale*strength;
            MeshAt(MeshPool.plane10,jaw,Vector3.one*radius*4.6f,0,Fade(accent,.85f*strength),JadeLight);
            Stamp(CloudBand,jaw,radius,(Now%360)*3f,Fade(CloudGold,strength));
            Stamp(Glint,jaw.WithY(CloudHeight+.014f),radius*.77f,-Now%360,LightningPalette.Core(stage));
        }
    }
}
