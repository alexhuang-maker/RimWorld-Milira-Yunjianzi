using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Both eyes belong to one cast. Timers for damage, intake and heavy tugs live only here.
    internal sealed class WindVortex : WindEye
    {
        internal const int Fade=72, WindUp=24, Beat=36, Hold=6;
        internal const float LiftLimit=1.5f, GiantSize=3f;
        internal const int OrderTicks=8*GenTicks.TicksPerRealSecond, RiseDelay=3*GenTicks.TicksPerRealSecond;
        internal const int OrderTail=2*GenTicks.TicksPerRealSecond, ChorusTicks=12*GenTicks.TicksPerRealSecond;
        internal WindEye bellEye;
        internal int nextHeavy, nextGiant;
        internal int mapId, orderEnd, chorusEnd, nextPull, lastPull, lastRadius;
        internal float width;

        public override void ExposeData()
        {
            base.ExposeData(); // Keep the original eye at the old save path.
            Scribe_Deep.Look(ref bellEye,"bellEye");
            Scribe_Values.Look(ref mapId,"mapId");
            Scribe_Values.Look(ref orderEnd,"orderEnd");
            Scribe_Values.Look(ref chorusEnd,"chorusEnd");
            Scribe_Values.Look(ref nextPull,"nextPull");
            Scribe_Values.Look(ref nextHeavy,"nextHeavy");
            Scribe_Values.Look(ref nextGiant,"nextGiant");
            Scribe_Values.Look(ref lastPull,"lastPull");
            Scribe_Values.Look(ref lastRadius,"lastRadius");
            Scribe_Values.Look(ref width,"width");
        }

        // orderEnd stays on the eight-second command clock, including in existing saves.
        // Only the column persists for two more seconds. Radius never sets damage or intake.
        internal static bool HasRisen(int end,int now)=>end-now<=OrderTicks-RiseDelay;
        internal int OrderWindEnd=>orderEnd>0 ? orderEnd+OrderTail : 0;
        internal (int radius,int slots,int pull,float power) Stage(int now,int realm)
        {
            if(now<chorusEnd)return (9,8,4,22f);
            if(now<OrderWindEnd)return HasRisen(orderEnd,now) ? (7,6,3,16f) : (5,4,3,10f);
            return (3,2,3,2f+realm);
        }
        internal int Radius(int now)=>Stage(now,0).radius;
        internal bool OnMap(Map map) => map!=null && map.uniqueID==mapId && position.ToIntVec3().InBounds(map);
    }

    internal class WindEye : IExposable
    {
        internal List<Pawn> caught=new List<Pawn>();
        internal int start, until;
        internal Vector3 position, velocity;
        internal IntVec3 anchor, guide=IntVec3.Invalid, carriedAt=IntVec3.Invalid;

        public virtual void ExposeData()
        {
            Scribe_Values.Look(ref start,"start");
            Scribe_Values.Look(ref until,"until");
            Scribe_Collections.Look(ref caught,"caught",LookMode.Reference);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)caught??=new List<Pawn>();
            Scribe_Values.Look(ref position,"position");
            Scribe_Values.Look(ref velocity,"velocity");
            Scribe_Values.Look(ref anchor,"anchor");
            Scribe_Values.Look(ref carriedAt,"carriedAt",IntVec3.Invalid);
            Scribe_Values.Look(ref guide,"guide",IntVec3.Invalid);
        }

        internal static bool Open(IntVec3 cell,Map map) =>
            cell.InBounds(map) && !cell.Fogged(map) && cell.Standable(map);

        // Movement is integrated on game ticks. Drift is seeded by this cast and consumes no game RNG.
        internal void Advance(Map map,int now,int casterId)
        {
            float t=(now-start)/60f, seed=(casterId+start)%503;
            bool guided=guide.IsValid;
            var destination=(guided ? guide : anchor).ToVector3Shifted();
            float gust=Mathf.Sin(t*4.1f+seed)*.66f+Mathf.Sin(t*2.3f-seed)*.34f;
            var wander=new Vector3(Mathf.Sin(t*2.7f+seed),0,Mathf.Cos(t*2.1f-seed));
            var delta=destination-position;
            delta.y=0;
            float speed=(guided?5.6f:4.1f)*(1+.12f*Mathf.Cos(t*3.2f+seed));
            var flow=Vector3.ClampMagnitude(delta*2.9f,speed);
            var side=new Vector3(-flow.z,0,flow.x);
            var desired=flow+side*(.32f*gust)+wander*(guided?.83f:1.14f);
            velocity=Vector3.Lerp(velocity,now<until ? desired : Vector3.zero,.105f);
            var next=position+velocity/60f;
            var from=position.ToIntVec3();
            var to=next.ToIntVec3();
            // Slide along walls, including when both axes would cross a corner in one tick.
            if(from.x!=to.x && !Open(new IntVec3(to.x,0,from.z),map))
            { next.x=position.x; velocity.x=0; }
            if(from.z!=to.z && !Open(new IntVec3(from.x,0,to.z),map))
            { next.z=position.z; velocity.z=0; }
            if(from==next.ToIntVec3() || Open(next.ToIntVec3(),map))position=next;
            else velocity=Vector3.zero;
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        private bool CanGuide => vortex!=null && HolyLight.Now<vortex.until && WindActive && vortex.OnMap(Pawn.Map);

        internal bool SteerWind(IntVec3 cell)
        {
            if(!CanGuide || !WindVortex.Open(cell,Pawn.Map))return false;
            vortex.guide=cell;
            AimBellEye(vortex,HolyLight.Now);
            Pawn.Map.GetComponent<WindMap>().Unfurl(cell.ToVector3Shifted());
            return true;
        }

        private Command_Action GuideWindCommand()
        {
            var storm=vortex;
            bool paired=storm?.bellEye!=null && storm.bellEye.until>HolyLight.Now;
            var cmd=new Command_ElementCycle
            {
                defaultLabel="引风",
                defaultDesc="左键点选空地，让龙卷顺势转向，在落点附近盘旋。途中可反复改向，右键松开牵引。\n体型不超过1.5的敌人被卷起后无法行动，随风眼移动。重躯每1.2秒至多挪动一格，体型达到3的巨躯每2.4秒至多挪动一格。\n风中诸敌皆受风刃切割，越近风眼，伤势越重。\n不耗灵力，不改变巽令集火目标，也不延长风势。"+
                    (Bell!=null ? "\n候风铎可同时维系两道龙卷。引风时双卷并行，交叠处只取较强的一次风伤。" : ""),
                icon=YunjianziAbilityTextures.GuideWind,
                Status=CanGuide && storm.guide.IsValid ? "牵引" : paired ? "双卷" : "",
                Toggle=()=>
                {
                    if(!CanGuide || vortex!=storm)return;
                    storm.guide=IntVec3.Invalid;
                    AimBellEye(storm,HolyLight.Now);
                },
                action=()=>
                {
                    if(!CanGuide || vortex!=storm)return;
                    var map=Pawn.Map;
                    var target=TargetingParameters.ForCell();
                    bool Live()=>vortex==storm && CanGuide && Find.CurrentMap==map && Pawn.Map==map;
                    target.validator=t=>Live() && WindVortex.Open(t.Cell,map);
                    Find.Targeter.BeginTargeting(target,t=>{if(Live())SteerWind(t.Cell);},
                        highlightAction:null,targetValidator:null,caster:Pawn,
                        onUpdateAction:_=>{if(!Live())Find.Targeter.StopTargeting();});
                }
            };
            if(!CanGuide)cmd.Disable("剑击留下风信、施展巽令或八风同律，待龙卷升起即可引风。");
            return cmd;
        }

        internal void DrawMovingWind(Map map,int now,CellRect view)
        {
            var storm=vortex;
            if(storm==null || !storm.OnMap(map) || now>=storm.until+WindVortex.Fade)return;
            float pulse=storm.lastRadius==0 ? 0 : 1f-Mathf.SmoothStep(0,1,(now-storm.lastPull)/34f);
            void DrawEye(WindEye eye,int phase)
            {
                var cell=eye.position.ToIntVec3();
                if(!cell.InBounds(map) || !view.ExpandedBy(Mathf.CeilToInt(storm.width)+1).Contains(cell) || cell.Fogged(map))return;
                float rise=Mathf.SmoothStep(0,1,(now-eye.start)/38f);
                float fade=Mathf.SmoothStep(0,1,(now-eye.until)/(float)WindVortex.Fade);
                WindArt.Eye(eye.position,now+phase,storm.width,rise,fade,pulse);
            }
            DrawEye(storm,0);
            if(storm.bellEye!=null && now<storm.bellEye.until+WindVortex.Fade)DrawEye(storm.bellEye,26);
        }
    }
}
