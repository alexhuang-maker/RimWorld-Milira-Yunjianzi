using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal enum SpringArt { Harvest,Stone,Surge,Rain,Sun,Fog,Aurora,Summon,Star }

    public sealed partial class JadeCourtyards
    {
        internal sealed class Rite
        {
            internal SpringArt kind;
            internal IntVec3 origin;
            internal List<IntVec3> cells;
            internal int born,life;
            internal float span;
        }
        internal readonly List<Rite> rites=new List<Rite>(6);
        internal void ShowRite(SpringArt kind,IntVec3 center,List<IntVec3> cells=null)
        {
            if(map!=Find.CurrentMap || !center.InBounds(map))return;
            float span=0;
            if(cells!=null)
                foreach(var cell in cells)span=Mathf.Max(span,cell.DistanceTo(center));
            int life=kind switch {SpringArt.Harvest=>170,SpringArt.Summon=>150,SpringArt.Star=>72,SpringArt.Stone=>64,_=>96};
            if(rites.Count>=6)rites.RemoveAt(0);
            rites.Add(new Rite{kind=kind,origin=center,cells=cells,span=Mathf.Max(1,span),born=GenTicks.TicksGame,life=life});

            // A single fading canopy per cast. Rain follows the actual crop positions.
            if(kind==SpringArt.Harvest)
            {
                var mist=DefDatabase<ThingDef>.GetNamed("YJZ_SpringCanopy");
                float scale=Mathf.Clamp((span*2f+4f)/11f,.50f,1.5f);
                var place=center.ToVector3Shifted()+Vector3.forward*.72f;
                if(!place.InBounds(map))place=center.ToVector3Shifted();
                MoteMaker.MakeStaticMote(place,map,mist,scale);
            }
        }
        public override void MapComponentDraw()
        {
            if(rites.Count==0 || Find.CurrentMap!=map || Find.CameraDriver==null)return;
            var view=Find.CameraDriver.CurrentViewRect.ExpandedBy(5);
            for(int i=rites.Count-1;i>=0;i--)
            {
                var e=rites[i];
                int age=GenTicks.TicksGame-e.born;
                if(age<0 || age>=e.life){rites.RemoveAt(i);continue;}
                if(e.origin.Fogged(map))continue;
                BossVfx.SpringRite(e,age,view);
            }
        }
    }

    public static partial class BossVfx
    {
        static readonly Color Shoots=new Color(.52f,1,.42f);
        static readonly Color SpringTeal=new Color(.17f,.9f,.77f);
        static readonly Color Grains=new Color(1f,.83f,.32f);
        static readonly Mesh Bud=SpringLeaves();
        static readonly Material SpringDrop=ModsConfig.AnomalyActive
            ? MaterialPool.MatFrom("Things/Mote/RevenantDeathDrip",ShaderDatabase.TransparentPostLight) : null;
        // A pair of curved, tapering leaves with a thin stalk between them.
        static Mesh SpringLeaves()
        {
            var points=new List<Vector3>();
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 Tip(float u,float h)=>new Vector3(side*(u*.83f+Mathf.Sin(u*Mathf.PI)*.04f),
                    0,u*(side>0?.9f:.63f)+h*Mathf.Sin(u*Mathf.PI)*.18f);
                for(int i=0;i<10;i++)
                {
                    float a=i/10f,b=(i+1)/10f;
                    points.Add(Tip(a,side));points.Add(Tip(b,side));points.Add(Tip(b,-side));points.Add(Tip(a,-side));
                }
            }
            return Facets(points,"SproutingLeaves");
        }

        static void SpringLight(Vector3 p,float r,Color tint,float alpha)
        {
            MeshAt(MeshPool.plane10,p,Vector3.one*r,0,Fade(tint,alpha),JadeLight);
        }
        static void Dew(Vector3 ground,float t,float size)
        {
            if(t<=0 || t>=1)return;
            float fade=Mathf.Sin(Mathf.PI*t);
            var drop=ground+new Vector3((1-t)*.33f,0,(1-t*t)*2.35f);
            MeshAt(MeshPool.plane10,drop,new Vector3(.032f*size,1,(.1f+.32f*t)*size),8,Fade(MistJade,fade*.86f));
            if(SpringDrop!=null)
                MeshAt(MeshPool.plane10,drop,new Vector3(.30f,1,.42f)*size,8,Fade(MistJade,fade*.8f),SpringDrop);
            SpringLight(drop,.33f*size,SpringTeal,fade*.6f);
        }
        internal static void StarTrail(Vector3 head,Vector3 target,int left)
        {
            var axis=head-target;
            axis.y=0;
            if(axis.sqrMagnitude<.001f)return;
            axis.Normalize();
            var side=new Vector3(axis.z,0,-axis.x);
            float angle=Mathf.Atan2(axis.x,axis.z)*Mathf.Rad2Deg;
            var gold=new Color(1f,.65f,.21f);
            var teal=new Color(.2f,.95f,.9f);
            head.y=Over+.04f;
            SpringLight(head,3.1f,gold,.98f);
            for(int i=0;i<3;i++)
            {
                float len=3.7f+.32f*Mathf.Cos(i*8+left*.31f);
                var pos=head+axis*(len*.57f)+side*((i-1)*.23f);
                MeshAt(MeshPool.plane10,pos,new Vector3(i==1?.9f:.44f,1,len*1.85f),angle+(i-1)*3f,
                    Fade(i==1?gold:teal,.9f),JadeLight);
            }
            for(int i=0;i<15;i++)
            {
                float u=Mathf.Repeat((150-left)/26f+.618034f*i,1);
                var p=head+axis*(.43f+u*(2.1f+.4f*(i%6)))+side*(Mathf.Cos(i*48)*(.35f+.5f*u));
                MeshAt(Glint,p,new Vector3(.066f,1,.22f)*(1-u),angle,Fade(i%3==0?MistJade:Grains,1-u));
            }
        }

        static void RipeCell(IntVec3 cell,float tick)
        {
            if(tick<0 || tick>96)return;
            Vector3 pos=cell.ToVector3Shifted().WithY(Over+.016f);
            int seed=(cell.x*17+cell.z*31)%37;
            float lean=Mathf.Sin(seed*1.75f);
            Dew(pos,tick/24f,1);
            Dew(pos+new Vector3(.28f*lean,0,.11f),(tick-11)/22f,.7f);
            if(tick<21)return;
            float u=(tick-21)/75f;
            float opacity=Mathf.Sin(Mathf.PI*Mathf.Sqrt(u));
            float r=.08f+.45f*(1-(1-u)*(1-u));
            if(u<.47f)
                MeshAt(Rim,pos,new Vector3(r,1,.56f*r),0,Fade(MistJade,.85f-u*1.8f));
            var light=Color.Lerp(Shoots,Grains,Mathf.Clamp01(u*1.9f));
            SpringLight(pos,1.32f,light,opacity*.65f);
            var tip=pos+new Vector3(.24f*lean*u,0,u*(.9f+seed*.013f));
            if(u<.72f)
                MeshAt(Bud,tip,Vector3.one*(.39f*opacity),lean*28,Fade(light,opacity*.9f));
            float flicker=opacity*(.78f+.22f*Mathf.Sin(seed+u*16f));
            var star=tip+Vector3.forward*.23f;
            MeshAt(Glint,star,new Vector3(.123f,1,.245f)*flicker,lean*16+u*48,Fade(new Color(1,1,.73f),opacity));
            SpringLight(star,.84f,Grains,flicker);
        }
        static void SpringClouds(Vector3 pos,float time,float radius,Color tint)
        {
            float fade=Mathf.Sin(time*Mathf.PI);
            for(int i=0;i<5;i++)
            {
                float a=i*1.257f+time*1.38f;
                var at=pos+new Vector3(Mathf.Cos(a)*radius,0,1.8f+Mathf.Sin(a)*radius*.49f+time*.34f);
                MeshAt(i%2==0?MeshPool.plane10:MeshPool.plane10Flip,at,new Vector3(2.8f+radius,1,.91f+radius*.32f),
                    8*Mathf.Sin(a),Fade(tint,fade*(i<3?.74f:.5f)),i%2==0?StepCloud:ThreadCloud);
            }
        }
        internal static void SpringRite(JadeCourtyards.Rite e,int age,CellRect view)
        {
            float time=age/(float)e.life;
            float pulse=Mathf.Sin(time*Mathf.PI);
            float ease=time*(2-time);
            var pos=e.origin.ToVector3Shifted().WithY(Over+.015f);
            if(e.kind==SpringArt.Harvest)
            {
                float radius=Mathf.Clamp(e.span*.51f,1.1f,3.9f);
                if(view.Contains(e.origin))
                {
                    if(age<116)
                    {
                        SpringClouds(pos,age/116f,radius,new Color(.66f,1,.82f));
                        float intensity=Mathf.Sin(Mathf.PI*age/116f);
                        for(int i=0;i<16;i++)
                            Dew(pos+Rad(i*2.4f,radius*Mathf.Sqrt((i+1)/8f)),Mathf.Repeat(age/26f+i*.37f,1),intensity);
                    }
                    if(age<82)
                    {
                        float u=age/82f;
                        Stamp(JadeInlay,pos,.25f+u*radius*1.8f,44*u,Fade(Shoots,Mathf.Sin(u*Mathf.PI)*.64f));
                    }
                }
                // Sweep from the cell chosen by the player, including irregular plots and distant rows.
                foreach(var cell in e.cells)
                    if(view.Contains(cell))
                        RipeCell(cell,age-9-58*cell.DistanceTo(e.origin)/e.span-(cell.x*13+cell.z*7)%7);
                return;
            }
            if(!view.Contains(e.origin))return;
            if(e.kind==SpringArt.Stone)
            {
                foreach(var c in e.cells)
                {
                    float u=(age-5*c.DistanceTo(e.origin))/48f;
                    if(u<0 || u>1)continue;
                    JadeSplinters(c.ToVector3Shifted(),u,3);
                }
                Stamp(Segments,pos,.3f+ease*3.4f,52*time,Fade(CloudGold,pulse*.6f));
                return;
            }
            if(e.kind==SpringArt.Summon || e.kind==SpringArt.Star)
            {
                bool hit=e.kind==SpringArt.Star;
                float r=hit ? .5f+ease*3.2f : 2.5f-.74f*time;
                Stamp(JadeBoundary,pos,r,0,Fade(Grains,pulse*.8f));
                Stamp(JadeInlay,pos,r+.09f,72*time,Fade(MistJade,pulse));
                for(int i=0;i<6;i++)
                {
                    float a=i*Mathf.PI/3+1.26f*time;
                    var point=pos+Rad(a,r);
                    Stamp(Glint,point,.18f*pulse,30*time,Fade(Grains,pulse));
                    SpringLight(point,.9f,Grains,pulse);
                }
                foreach(var cell in e.cells)
                {
                    var at=cell.ToVector3Shifted().WithY(Over+.01f);
                    SpringLight(at,hit?2.7f:1.5f,hit?Grains:SpringTeal,hit?(1-time):pulse*.56f);
                    if(hit)JadeSplinters(at,time,3);
                    else Stamp(Glint,at,.14f*(.5f+time),-130*time,Fade(CloudGold,pulse));
                }
                return;
            }
            bool sun=e.kind==SpringArt.Sun;
            bool aurora=e.kind==SpringArt.Aurora;
            bool surge=e.kind==SpringArt.Surge;
            var hue=sun ? Grains : aurora ? new Color(.74f,.56f,1) : SpringTeal;
            SpringLight(pos,3+pulse*3,hue,pulse*.77f);
            Stamp(Segments,pos,1.35f+ease*(surge?6.65f:1.7f),time*64,Fade(hue,pulse*.8f));
            if(e.kind==SpringArt.Fog || e.kind==SpringArt.Rain)
            {
                SpringClouds(pos,time,1.65f+ease,MistJade);
                if(e.kind==SpringArt.Rain)
                    for(int i=0;i<22;i++)Dew(pos+Rad(2.4f*i,1f+(i%5)*.45f),Mathf.Repeat(time*3+i*.37f,1),pulse);
            }
            else if(aurora)
            {
                for(int i=0;i<28;i++)
                {
                    float z=Mathf.Sin(time*6+i*.26f);
                    var q=pos+new Vector3((i-13.5f)*.21f,0,2*time+z*.56f);
                    MeshAt(MeshPool.plane10,q,new Vector3(.86f,1,(3+z)*pulse),-10,
                        Fade(Color.Lerp(hue,SpringTeal,i/27f),pulse*.45f),JadeLight);
                }
            }
            else if(sun)
            {
                var orb=pos+Vector3.forward*ease*2.7f;
                SpringLight(orb,3.2f,Grains,pulse);
                Stamp(Glint,orb,.9f*pulse,90*time,Fade(Grains,pulse));
                Stamp(Blades,orb,1.24f*pulse,-90*time,Fade(Grains,pulse));
            }
        }
    }
}
