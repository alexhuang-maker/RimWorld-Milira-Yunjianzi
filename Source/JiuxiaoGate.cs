using RimWorld;
using Verse;

namespace Yunjianzi
{
    // The gate belongs to its caster. Overlapping fields refresh a single
    // short-lived status and never transfer the shield discount.
    internal sealed class WindFormation : IExposable
    {
        internal int ready, hits, gateEnd, targetId;
        internal IntVec3 gate = IntVec3.Invalid, destination = IntVec3.Invalid;
        internal bool Moving => destination.IsValid;
        internal void LeaveMap()
        {
            gate = destination = IntVec3.Invalid;
            hits = gateEnd = targetId = 0;
        }
        public void ExposeData()
        {
            Scribe_Values.Look(ref ready, "ready");
            Scribe_Values.Look(ref hits, "hits");
            Scribe_Values.Look(ref targetId, "targetId");
            Scribe_Values.Look(ref destination, "destination", IntVec3.Invalid);
            Scribe_Values.Look(ref gate, "gate", IntVec3.Invalid);
            Scribe_Values.Look(ref gateEnd, "gateEnd");
        }
    }

    public sealed partial class CompYunjianziShenji
    {
        private void OpenGate(int now)
        {
            wind.hits = 0;
            wind.gate = Pawn.Position;
            wind.gateEnd = now + 300;
            PulseGate();
        }

        private void PulseGate()
        {
            foreach (var enemy in Enemies(wind.gate, 3f))
                if (Clear(wind.gate, enemy.Position))
                    TimedStatus(enemy, YJZDefOf.YJZ_Hediff_JiuxiaoGateWeight, 12);
        }

        internal float WindShieldCost(int now, float cost) =>
            wind != null && now < wind.gateEnd && Pawn.Spawned && ActiveChip?.defName == WindChip &&
            Pawn.Position.InHorDistOf(wind.gate, 3f) ? cost * .75f : cost;
    }
}
