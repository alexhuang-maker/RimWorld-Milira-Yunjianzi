using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziMeditationSeat
    {
        private bool roomZither=true;
        internal bool InvokesZither => parent.def==YunjianziOptionalBuildingDefs.WhiteJadePlatform && roomZither;
        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref roomZither,"yjzRoomZither",true);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if(parent.def!=YunjianziOptionalBuildingDefs.WhiteJadePlatform || parent.Faction!=Faction.OfPlayer ||
               YJZGuzhengDefOf.YJZ_Building_Guzheng==null)yield break;
            yield return new Command_Toggle {
                defaultLabel="御气抚筝",
                defaultDesc="在白玉修行台打坐时，以气拨动同室最近的一架空闲云间玉筝。保留修行台与设施的加成，并发挥「琴心」。无琴时照常打坐。",
                icon=YJZGuzhengDefOf.YJZ_Building_Guzheng.uiIcon,
                isActive=()=>roomZither,toggleAction=()=>roomZither=!roomZither
            };
        }
    }

    public sealed partial class JobDriver_YunjianziMeditate
    {
        // Vanilla saves the musician and job target C. Only stop a performance
        // we own, even if a job is interrupted after the instrument despawns.
        private static readonly AccessTools.FieldRef<Building_MusicalInstrument,Pawn> Musician=
            AccessTools.FieldRefAccess<Building_MusicalInstrument,Pawn>("currentPlayer");
        private Building_MusicalInstrument Zither=>job.targetC.Thing as Building_MusicalInstrument;
        public override string GetReport()=>Zither?.IsBeingPlayed==true?"正在御气抚筝，静坐修行。":base.GetReport();

        private void EndPerformance()
        {
            var z=Zither;
            job.targetC=LocalTargetInfo.Invalid;
            if(z==null)return;
            if(Musician(z)==pawn)z.StopPlaying();
            var manager=z.Map?.reservationManager;
            if(manager?.ReservedBy(z,pawn,job)==true)manager.Release(z,pawn,job);
        }

        internal bool Tune(CompYunjianziMeditationSeat seat)
        {
            Map map=pawn.Map;
            if(seat?.InvokesZither!=true || map==null || !seat.parent.Spawned || seat.parent.Map!=map ||
                seat.parent.Faction!=pawn.Faction || pawn.Position!=seat.parent.Position || pawn.Drafted ||
                pawn.Downed || pawn.InMentalState || !pawn.Awake() || !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)
                || !(ModsConfig.RoyaltyActive || ModsConfig.IdeologyActive)){
                EndPerformance();return false;
            }
            var room=pawn.Position.GetRoom(map);
            var def=YJZGuzhengDefOf.YJZ_Building_Guzheng;
            if(room==null || room.TouchesMapEdge || def==null){EndPerformance();return false;}

            bool InRoom(Building_MusicalInstrument z) => z.Spawned && z.Map==map && z.def==def &&
                z.Faction==pawn.Faction && !z.IsForbidden(pawn) && !z.IsBurning() && !z.Position.Fogged(map)
                && z.Position.GetRoom(map)==room;
            var current=Zither;
            if(current!=null && InRoom(current) && Musician(current)==pawn &&
               map.reservationManager.ReservedBy(current,pawn,job))return true;
            EndPerformance();

            Building_MusicalInstrument best=null;
            int distance=int.MaxValue;
            foreach(var t in map.listerThings.ThingsOfDef(def))
            {
                if(t is not Building_MusicalInstrument z || z.IsBeingPlayed || !InRoom(z) ||
                   map.reservationManager.IsReserved(z) || !pawn.CanReserve(z))continue;
                int d=z.Position.DistanceToSquared(pawn.Position);
                if(d>distance || (d==distance && best!=null && z.thingIDNumber>=best.thingIDNumber))continue;
                best=z;distance=d;
            }
            if(best==null || !pawn.Reserve(best,job,1,-1,null,false))return false;
            job.targetC=best;
            best.StartPlaying(pawn);
            if(Musician(best)==pawn)return true;
            EndPerformance();
            return false;
        }

        internal void Practice(CompYunjianziCultivation c,CompYunjianziMeditationSeat seat)
        {
            if(!Tune(seat)){c.MeditateForTicks(60,seat);return;}
            // One interval, one settlement. The seated version already includes
            // every banner, spring and gate linked to this platform.
            c.PlayZitherForTicks(60,seat);
            var play=JobDefOf.Play_MusicalInstrument;
            if(play.joyKind!=null)pawn.needs.joy?.GainJoy(Zither.GetStatValue(StatDefOf.JoyGainFactor)*
                play.joyGainRate*.36f*60f/2500f,play.joyKind);
        }
    }
}
