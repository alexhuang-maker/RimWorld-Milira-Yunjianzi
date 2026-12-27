using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed class CompProperties_EchoSwordWard : CompProperties
    {
        public CompProperties_EchoSwordWard() { compClass = typeof(CompEchoSwordWard); }
    }

    // Only Suiming echoes have this pool. A negative value means it has not
    // been initialized yet, including echoes from saves predating this comp.
    public sealed class CompEchoSwordWard : ThingComp
    {
        private SuimingEcho Echo => (SuimingEcho)parent;
        private float remaining = -1f;
        private int lastHit = -9999;
        internal float Maximum => (Echo.Source?.TryGetComp<CompYunjianziCultivation>()?.ShieldMax ?? 0f) * .5f;

        private float Available(float max) => remaining < 0f ? max : Mathf.Min(remaining, max);
        internal float Current => Available(Maximum);

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            // Source references can still be pending during a load.
            if (!respawningAfterLoad && remaining < 0f && Echo.Source != null) remaining = Maximum;
        }

        public override void CompTick()
        {
            if (Echo.Source == null || !Echo.IsHashIntervalTick(30)) return;
            remaining = Available(Maximum);
        }

        internal void Restore(float damage)
        {
            if (damage <= 0f || !Echo.Spawned || Echo.Dead) return;
            float max = Maximum;
            remaining = Mathf.Min(max, Available(max) + damage);
        }

        // Listed after CompSummonShield. A successful deflection stops the
        // vanilla comp chain before it reaches this point.
        public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            absorbed = false;
            if (!Echo.Spawned || Echo.Dead || dinfo.Def?.harmsHealth != true || dinfo.Amount <= 0f) return;
            float available = Current;
            if (available <= 0f) return;
            lastHit = HolyLight.Now;
            float spent = Mathf.Min(available, dinfo.Amount);
            remaining = available - spent;
            dinfo.SetAmount(dinfo.Amount - spent);
            absorbed = dinfo.Amount <= 0f;
        }

        public override string CompInspectStringExtra()
        {
            float max = Maximum;
            return max > 0f ? $"化身剑罡　{Available(max):0.#} / {max:0.#}" : null;
        }

        public override void PostDraw()
        {
            if (!Echo.Spawned || Echo.Dead || Echo.Downed ||
                (HolyLight.Now - lastHit > 60 && !Find.Selector.IsSelected(Echo))) return;
            float max = Maximum;
            float available = Available(max);
            if (available > 0f)
                CompYunjianziCultivation.DrawSwordWardSurface(Echo, Echo.DrawPos, available / max, lastHit);
        }

        public override void PostExposeData()
        {
            Scribe_Values.Look(ref remaining, "yjzEchoSwordWard", -1f);
        }
    }
}
