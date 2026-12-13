using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed class GourdPool : IExposable
    {
        internal Pawn source;
        internal Vector3 contact;
        internal bool mirrored,angled;
        internal int born,firstBeat,returnCharge,pattern;
        public void ExposeData()
        {
            Scribe_References.Look(ref source,"caster");Scribe_Values.Look(ref contact,"impact");
            Scribe_Values.Look(ref born,"born");Scribe_Values.Look(ref firstBeat,"firstBeat");
            Scribe_Values.Look(ref returnCharge,"returnCharge");
            Scribe_Values.Look(ref mirrored,"mirrored");
            Scribe_Values.Look(ref angled,"angledTowardFront");
            Scribe_Values.Look(ref pattern,"flowPattern");
        }
    }

    public sealed class GourdPools : MapComponent
    {
        internal const int Life=1440,Interval=30;
        internal const float Burn=6f;
        private List<GourdPool> pools=new List<GourdPool>();
        private readonly HashSet<Thing> inPool=new HashSet<Thing>();
        private readonly List<(Pawn,Thing)> hits=new List<(Pawn,Thing)>();
        public GourdPools(Map map):base(map){}
        private bool Ground(IntVec3 c)=>c.InBounds(map) && c.Walkable(map) && !c.GetTerrain(map).extinguishesFire;
        internal void Deposit(Vector3 at,Pawn source,int firstBeat,bool mirrored,int pattern,bool angled)
        {
            at.y=0;
            if(source==null || !Ground(at.ToIntVec3()))return;
            pools.Add(new GourdPool{source=source,contact=at,born=HolyLight.Now,firstBeat=firstBeat,mirrored=mirrored,pattern=pattern,angled=angled});
        }
        // The right-hand source stays at the impact while the painted leading edge creeps out.
        private static float Growth(int age)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(age/285f));
        private static float Width(int age,int pattern)=>Mathf.Lerp(2.8f,pattern==2?6.6f:pattern==4?7.4f:7.2f,Growth(age));
        private static float Depth(int age,int pattern)=>Mathf.Lerp(2f,pattern==2?4.2f:pattern==4?3.8f:4.1f,Growth(age));
        // A single ground-space transform for rendering, targeting and foot contacts.
        // Rotate around the impact, so the growing pool stays attached to the stream.
        private readonly struct Footprint
        {
            internal readonly Vector3 center;
            internal readonly float w,d,halfX,halfZ;
            private readonly float cos,sin,yaw;
            private readonly bool mirror;
            internal readonly int pattern;
            internal Footprint(Vector3 contact,int age,bool mirror,int pattern,bool angled)
            {
                this.pattern=angled?1:pattern;this.mirror=mirror;
                w=Width(age,this.pattern);d=Depth(age,this.pattern);
                yaw=angled?(mirror?55f:-55f):0f;
                cos=angled?.57357644f:1f;sin=angled?(mirror?.81915204f:-.81915204f):0f;
                float offset=(mirror?.16f:-.16f)*w;
                center=contact+new Vector3(cos*offset,0,-sin*offset);
                halfX=(cos*w+Mathf.Abs(sin)*d)*.5f;halfZ=(Mathf.Abs(sin)*w+cos*d)*.5f;
            }
            internal bool Covers(IntVec3 cell,int frame)
            {
                float dx=cell.x+.5f-center.x,dz=cell.z+.5f-center.z;
                float u=.5f+(cos*dx-sin*dz)/w,v=.5f-(sin*dx+cos*dz)/d;
                return Covered(mirror?1f-u:u,v,frame,pattern);
            }
            internal Matrix4x4 DrawMatrix()
            {
                var pos=center;pos.y=AltitudeLayer.Filth.AltitudeFor()+.012f;
                return Matrix4x4.TRS(pos,Quaternion.AngleAxis(yaw,Vector3.up),new Vector3(w,1,d));
            }
        }
        internal static int Frame(int age,int pattern)
        {
            int growth=pattern==2?244:pattern==3?282:pattern==4?258:270;
            if(age<growth)return Mathf.Clamp(1+age*20/growth,1,20);
            const int cool=120;
            if(age<Life-cool)
            {
                int phase=(age-growth)%70;
                return 21+Mathf.Min(phase,70-phase)/10;
            }
            return Mathf.Clamp(21+(age-(Life-cool))*10/cool,21,31);
        }
        private static bool Covered(float u,float v,int frame,int pattern)
        {
            if(u<0 || u>=1 || v<0 || v>=1)return false;
            int x=(int)(32*u),y=(int)(16*v);
            if(pattern>=2 && pattern<=4)
                return (GourdPoolMasks.Bits[((pattern-2)*32+frame)*64+y*4+(x>>3)]&(1<<(x&7)))!=0;
            return (GourdSpillMask.Bits[frame*64+y*4+(x>>3)]&(1<<(x&7)))!=0;
        }
        internal static bool MatureCoverage(IntVec3 origin,IntVec3 target,bool mirror,int pattern,bool angled=false)=>origin.IsValid &&
            new Footprint(origin.ToVector3Shifted(),300,mirror,pattern,angled).Covers(target,21);
        internal void FinishPour(Pawn caster,int beat,IntVec3 at)
        {
            for(int i=pools.Count-1;i>=0;i--)
            {
                var p=pools[i];if(p.source!=caster || p.firstBeat!=beat)continue;
                // Preserve the former shield budget without spawning five independently damaging fires.
                int charge=0;
                for(int j=0;j<5;j++)
                {
                    var c=j==0?at:at+GenAdj.CardinalDirections[j-1];
                    if(c.InBounds(map) && !c.GetTerrain(map).extinguishesFire)charge+=25;
                }
                p.returnCharge=charge;break;
            }
        }
        public override void MapComponentTick()
        {
            if(pools.Count==0)return;
            int now=HolyLight.Now;hits.Clear();
            for(int i=pools.Count-1;i>=0;i--)
            {
                var p=pools[i];int age=now-p.born;
                if(age>=Life || p.source==null || p.source.Destroyed)
                {
                    pools.RemoveAt(i);
                    if(age>=Life && p.returnCharge>0 && p.source?.Spawned==true && p.source.Map==map && !p.source.Dead)
                    {
                        var cult=p.source.TryGetComp<CompYunjianziCultivation>();if(cult!=null)cult.Shield+=p.returnCharge;
                    }
                    continue;
                }
                if(now<p.firstBeat || (now-p.firstBeat)%Interval!=0 || age<0)continue;
                inPool.Clear(); // One hit per target per deposit, including multi-cell buildings.
                var floor=new Footprint(p.contact,age,p.mirrored,p.pattern,p.angled);int frame=Frame(age,floor.pattern);
                for(int x=Mathf.FloorToInt(floor.center.x-floor.halfX);x<=Mathf.FloorToInt(floor.center.x+floor.halfX);x++)
                    for(int z=Mathf.FloorToInt(floor.center.z-floor.halfZ);z<=Mathf.FloorToInt(floor.center.z+floor.halfZ);z++)
                    {
                        IntVec3 cell=new IntVec3(x,0,z);
                        if(!floor.Covers(cell,frame) || !Ground(cell) || !GenSight.LineOfSight(p.contact.ToIntVec3(),cell,map,true))continue;
                        foreach(var thing in cell.GetThingList(map))
                            if((thing is Pawn pawn && !pawn.Dead || thing is Building_Turret) && thing.HostileTo(p.source) && inPool.Add(thing))
                                hits.Add((p.source,thing));
                    }
            }
            foreach(var pair in hits)
                if(pair.Item2.Spawned && pair.Item2.Map==map && !(pair.Item2 is Pawn pawn && pawn.Dead))
                    SuimingFire.Hit(pair.Item2,pair.Item1,Burn);
            hits.Clear();inPool.Clear();
        }
        public override void MapComponentUpdate()
        {
            if(map!=Find.CurrentMap || pools.Count==0)return;
            var view=Find.CameraDriver.CurrentViewRect.ExpandedBy(6);
            foreach(var p in pools)
            {
                var c=p.contact.ToIntVec3();int age=HolyLight.Now-p.born;
                if(age<0 || age>=Life || !view.Contains(c) || c.Fogged(map))continue;
                var floor=new Footprint(p.contact,age,p.mirrored,p.pattern,p.angled);
                var shape=(SpellShape)((int)SpellShape.Spill+Mathf.Clamp(floor.pattern-1,0,3));
                ElementMotionArt.Draw(shape,Frame(age,floor.pattern),floor.DrawMatrix(),p.mirrored);
            }
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref pools,"yjzGourdPools",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)pools??=new List<GourdPool>();
        }
    }
}
