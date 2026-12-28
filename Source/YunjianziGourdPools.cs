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
        // Transient draw cache only. Hits always recheck terrain and sight.
        internal int groundMask=-1;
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
        internal const float Burn=6f, BurstDamage=24f;
        private const int BurstTicks=FirePlume.Ticks, MatureFrame=21;
        private List<GourdPool> pools=new List<GourdPool>();
        private readonly HashSet<Thing> inPool=new HashSet<Thing>();
        private readonly List<(Pawn source,Thing target,float amount)> hits=new List<(Pawn,Thing,float)>();
        // Visual snapshots only. The pool is consumed before applying burst damage.
        private sealed class Eruption
        {
            internal int start;
            internal int groundMask;
            internal Footprint floor;
            internal readonly List<IntVec3> cells=new List<IntVec3>(16);
        }
        private readonly List<Eruption> eruptions=new List<Eruption>();
        private readonly HashSet<IntVec3> ignited=new HashSet<IntVec3>();
        public GourdPools(Map map):base(map){}
        private bool Ground(IntVec3 c)=>c.InBounds(map) && c.Walkable(map) && !c.GetTerrain(map).extinguishesFire;
        internal void Deposit(Vector3 at,Pawn source,int firstBeat,bool mirrored,int pattern,bool angled)
        {
            at.y=0;
            if(source==null || !Ground(at.ToIntVec3()))return;
            pools.Add(new GourdPool{source=source,contact=at,born=HolyLight.Now,firstBeat=firstBeat,mirrored=mirrored,pattern=pattern,angled=angled});
        }
        // A 5 by 3 grid in flow space. The impact sits one tile back from
        // the centre, leaving room both ahead of and behind the stream.
        private const int FullMask=(1<<15)-1;
        private readonly struct Footprint
        {
            internal readonly Vector3 center;
            private readonly Vector3 artCenter;
            private readonly float w,d;
            private readonly float yaw;
            private readonly bool mirror,angled;
            private readonly int age;
            internal readonly IntVec3 origin;
            internal readonly int pattern;
            internal Footprint(Vector3 contact,int age,bool mirror,int pattern,bool angled)
            {
                this.pattern=angled?3:pattern;this.mirror=mirror;this.angled=angled;this.age=age;
                origin=contact.ToIntVec3();
                center=GridCenter(origin,mirror,angled).ToVector3Shifted();
                yaw=angled?(mirror?90f:-90f):0f;
                float front=Mathf.Min(3f,age/54f),back=Mathf.Min(1f,front);
                w=1.10f+front+back;
                d=Mathf.SmoothStep(.85f,3.04f,age/124f);
                var start=Vector3.Lerp(contact,origin.ToVector3Shifted(),age/50f);
                artCenter=Vector3.Lerp(start,center,(front-back)*.5f);
            }
            internal IntVec3 Cell(int i)
            {
                int x=i%5-2,z=i/5-1;
                return center.ToIntVec3()+(angled?new IntVec3(z,0,x):new IntVec3(x,0,z));
            }
            // Once a cell ignites it stays lit, including all four corners.
            internal int LitAt(IntVec3 cell)
            {
                int x=Mathf.Abs(cell.x-origin.x),z=Mathf.Abs(cell.z-origin.z);
                return angled?z*54+x*66:x*54+z*66;
            }
            internal void Draw(int frame,int mask)
            {
                var pos=artCenter;pos.y=AltitudeLayer.Filth.AltitudeFor()+.012f;
                if(mask==FullMask)
                {
                    GourdSurface.Draw(pattern,frame,mirror,Matrix4x4.TRS(pos,Quaternion.AngleAxis(yaw,Vector3.up),
                        new Vector3(w,1,d)));
                    return;
                }
                // Broken ground: never paint across the wall or deep water.
                for(int i=0;i<15;i++)
                {
                    if((mask&(1<<i))==0)continue;
                    var cell=Cell(i);
                    int elapsed=age-LitAt(cell);
                    if(elapsed<0)continue;
                    float size=Mathf.SmoothStep(.65f,1.19f,elapsed/24f);
                    var tile=cell.ToVector3Shifted();tile.y=pos.y-.002f;
                    var rotation=Quaternion.AngleAxis(yaw+(i*37%23-11),Vector3.up);
                    GourdSurface.Draw(pattern,Mathf.Max(frame,MatureFrame),i%2==0,
                        Matrix4x4.TRS(tile,rotation,new Vector3(size,1,size)));
                }
            }
        }
        internal static int Frame(int age,int pattern)
        {
            int growth=pattern==2?244:pattern==3?282:pattern==4?258:270;
            if(age<growth)return Mathf.Clamp(1+age*20/growth,1,20);
            // Reheat before expiry. The cooling frames have shrinking (even empty)
            // masks and belong only to the visual tail after the hit.
            if(age>=Life-60)return MatureFrame+Mathf.Clamp((Life-age-20)/10,0,4);
            int phase=(age-growth)%70;
            return MatureFrame+Mathf.Min(phase,70-phase)/10;
        }
        private static IntVec3 GridCenter(IntVec3 origin,bool mirror,bool angled)=>
            origin+(angled?IntVec3.South:mirror?IntVec3.East:IntVec3.West);
        internal static bool MatureCoverage(IntVec3 origin,IntVec3 target,bool mirror,int pattern,bool angled=false)
        {
            if(!origin.IsValid)return false;
            IntVec3 delta=target-GridCenter(origin,mirror,angled);
            return Mathf.Abs(delta.x)<=(angled?1:2) && Mathf.Abs(delta.z)<=(angled?2:1);
        }
        private int GroundMask(Footprint floor)
        {
            int mask=0;
            for(int i=0;i<15;i++)
            {
                var cell=floor.Cell(i);
                if(Ground(cell) && GenSight.LineOfSight(floor.origin,cell,map,true))mask|=1<<i;
            }
            return mask;
        }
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
            int now=HolyLight.Now;
            for(int i=eruptions.Count-1;i>=0;i--)
                if(now-eruptions[i].start>=BurstTicks)eruptions.RemoveAt(i);
            if(pools.Count==0)return;
            hits.Clear();
            ignited.Clear();
            for(int i=pools.Count-1;i>=0;i--)
            {
                var p=pools[i];int age=now-p.born;
                if(p.source==null || p.source.Destroyed)
                {
                    pools.RemoveAt(i);
                    continue;
                }
                bool burst=age>=Life;
                if(!burst && (now<p.firstBeat || (now-p.firstBeat)%Interval!=0 || age<0))continue;
                inPool.Clear(); // One hit per target per deposit, including multi-cell buildings.
                var floor=new Footprint(p.contact,age,p.mirrored,p.pattern,p.angled);
                p.groundMask=GroundMask(floor);
                var eruption=burst ? new Eruption{start=now,floor=floor,groundMask=p.groundMask} : null;
                for(int j=0;j<15;j++)
                {
                    if((p.groundMask&(1<<j))==0)continue;
                    var cell=floor.Cell(j);
                    if(age<floor.LitAt(cell))continue;
                    // Empty tiles erupt too. Overlapping pools keep their own
                    // damage, but simultaneous jets share a single visual.
                    if(burst && ignited.Add(cell))eruption.cells.Add(cell);
                    foreach(var thing in cell.GetThingList(map))
                        if((thing is Pawn pawn && !pawn.Dead || thing is Building_Turret) && thing.HostileTo(p.source) && inPool.Add(thing))
                            hits.Add((p.source,thing,burst ? BurstDamage*(1f+.05f*CloudFaith.Bless(p.source,"fire")) : Burn));
                }
                if(!burst)continue;
                pools.RemoveAt(i);
                if(eruption.cells.Count>0)eruptions.Add(eruption);
                if(p.returnCharge>0 && p.source.Spawned && p.source.Map==map && !p.source.Dead)
                {
                    var cult=p.source.TryGetComp<CompYunjianziCultivation>();
                    if(cult!=null)cult.Shield+=p.returnCharge;
                }
            }
            foreach(var hit in hits)
                if(hit.target.Spawned && hit.target.Map==map && !(hit.target is Pawn pawn && pawn.Dead))
                    SuimingFire.Hit(hit.target,hit.source,hit.amount);
            foreach(var cell in ignited)
            {
                int seed=cell.x*37+cell.z*71;
                SuimingFX.Ember(map,cell.ToVector3Shifted(),seed%81-40,5.4f+seed%12*.31f,.43f+seed%4*.06f);
            }
            hits.Clear();inPool.Clear();
        }

        public override void MapComponentUpdate()
        {
            if(map!=Find.CurrentMap || pools.Count==0 && eruptions.Count==0)return;
            var view=Find.CameraDriver.CurrentViewRect.ExpandedBy(6);
            foreach(var p in pools)
            {
                var c=p.contact.ToIntVec3();int age=HolyLight.Now-p.born;
                if(age<0 || age>=Life || !view.Contains(c) || c.Fogged(map))continue;
                var floor=new Footprint(p.contact,age,p.mirrored,p.pattern,p.angled);
                if(p.groundMask<0)p.groundMask=GroundMask(floor);
                floor.Draw(Frame(age,floor.pattern),p.groundMask);
            }
            foreach(var eruption in eruptions)
            {
                int age=HolyLight.Now-eruption.start;
                if(age<0 || age>=BurstTicks)continue;
                var center=eruption.floor.center.ToIntVec3();
                if(age<11 && center.InBounds(map) && view.Contains(center) && !center.Fogged(map))
                    eruption.floor.Draw(MatureFrame+age,eruption.groundMask);
                foreach(var cell in eruption.cells)
                    if(view.Contains(cell) && !cell.Fogged(map))FirePlume.Draw(cell.ToVector3Shifted(),eruption.floor.center,age);
            }
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref pools,"yjzGourdPools",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)pools??=new List<GourdPool>();
        }
    }
}
