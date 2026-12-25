using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    [DefOf]
    public static class YJZGuzhengDefOf
    {
        public static ThingDef YJZ_Building_Guzheng;

        static YJZGuzhengDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(YJZGuzhengDefOf));
        }
    }

    public sealed class ThoughtWorker_ListeningToGuzheng : ThoughtWorker_MusicalInstrumentListeningBase
    {
        protected override ThingDef InstrumentDef => YJZGuzhengDefOf.YJZ_Building_Guzheng;
    }

    public sealed class CompJadeZither : ThingComp
    {
        // Old three-cell instruments used a horizontal north texture. Rotate
        // once before spawn so both new cells lie inside the old footprint and
        // the original interaction cell (and a seat on it) stays in place.
        public override void PostExposeData()
        {
            base.PostExposeData();
            bool compact = true;
            Scribe_Values.Look(ref compact, "yjzCompactZither", false);
            if (Scribe.mode == LoadSaveMode.LoadingVars && !compact)
                parent.Rotation = new Rot4((parent.Rotation.AsInt + 3) % 4);
        }

        internal CompYunjianziMeditationSeat Cushion(Pawn pawn)
        {
            var cell = parent.InteractionCell;
            var mat = YunjianziOptionalBuildingDefs.MeditationCushion;
            if (mat == null || !cell.InBounds(parent.Map)) return null;
            var seat = cell.GetFirstThing(parent.Map, mat);
            return seat != null && seat.Faction == pawn.Faction && !seat.IsForbidden(pawn)
                ? seat.TryGetComp<CompYunjianziMeditationSeat>() : null;
        }

        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            if (!parent.Spawned || parent.Faction != Faction.OfPlayer || selPawn?.needs?.joy == null ||
                selPawn.Drafted || selPawn.Downed || selPawn.Map != parent.Map ||
                !selPawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)) yield break;

            IntVec3 spot = parent.InteractionCell;
            var cushion = Cushion(selPawn);
            var cultivation = selPawn.TryGetComp<CompYunjianziCultivation>();
            bool train = cultivation?.IsYunjianzi == true && cultivation.HasOpenedBoundScroll;
            string name = !train ? "抚筝" : cushion == null ? "抚筝调息" : "抚筝修行";
            if (!spot.InBounds(parent.Map) || !spot.Standable(parent.Map) || spot.IsForbidden(selPawn) ||
                parent.IsForbidden(selPawn) || !selPawn.CanReserveSittableOrSpot(spot) ||
                !selPawn.CanReserveAndReach(parent, PathEndMode.InteractionCell, Danger.Deadly) ||
                (cushion != null && !selPawn.CanReserve(cushion.parent)))
            {
                yield return new FloatMenuOption(name + "（演奏位不可用）", null);
                yield break;
            }

            yield return new FloatMenuOption(name, () =>
            {
                Job order = JobMaker.MakeJob(JobDefOf.Play_MusicalInstrument, parent, spot);
                order.ignoreJoyTimeAssignment = true;
                selPawn.jobs.TryTakeOrderedJob(order, JobTag.Misc);
            });
        }
    }

    // Use the same seat, reachability, listeners and finish action as a vanilla
    // instrument. Only the playing toil grants benefits, never the walk to it.
    [HarmonyPatch(typeof(JobDriver_PlayMusicalInstrument), "ModifyPlayToil")]
    internal static class ZitherPerformance
    {
        private static void Postfix(JobDriver_PlayMusicalInstrument __instance, Toil toil)
        {
            var instrument = __instance.MusicalInstrument;
            if (instrument?.def != YJZGuzhengDefOf.YJZ_Building_Guzheng) return;
            var zither = instrument.TryGetComp<CompJadeZither>();
            if (zither == null) return;
            var pawn = __instance.pawn;
            var job = __instance.job;
            var progress = pawn.TryGetComp<CompYunjianziCultivation>();
            int played = 0;

            // The cushion is a standable non-edifice. Vanilla reserves only
            // its cell, but YJZ_Meditate reserves the item itself.
            toil.AddPreInitAction(() =>
            {
                var cushion = zither.Cushion(pawn);
                if (cushion != null && !pawn.Reserve(cushion.parent, job, 1, -1, null, false))
                    __instance.EndJobWith(JobCondition.Incompletable);
            });

            // Explicit orders last for a normal performance even at full joy.
            // Automatic recreation retains the vanilla early-stop rules.
            if (job.playerForced)
            {
                void Play(int delta)
                {
                    pawn.rotationTracker.FaceTarget(instrument);
                    pawn.GainComfortFromCellIfPossible(delta);
                    JoyUtility.JoyTickCheckEnd(pawn, delta, JoyTickFullJoyAction.None, 1f, instrument);
                }
                toil.tickIntervalAction = Play;
                toil.AddPreInitAction(() => toil.tickIntervalAction = Play);
            }

            toil.AddPreTickAction(() =>
            {
                if (!instrument.Spawned || !instrument.IsBeingPlayed || pawn.Position != instrument.InteractionCell)
                    return;
                pawn.needs.rest?.TickResting(.45f);
                if (progress?.IsYunjianzi != true || !progress.HasOpenedBoundScroll || ++played < 60) return;
                played = 0;
                var cushion = zither.Cushion(pawn);
                if (cushion != null && pawn.Reserve(cushion.parent, job, 1, -1, null, false))
                    progress.PlayZitherForTicks(60, cushion);
                else
                    progress.PlayZitherForTicks(60);
            });
        }
    }
}
