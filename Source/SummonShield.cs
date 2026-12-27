using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed class CompProperties_SummonShield : CompProperties
    {
        public CompProperties_SummonShield() { compClass = typeof(CompSummonShield); }
    }

    // Summons have no mech control, equipment or repair logic. Only their
    // deflection model follows the caster, and each pawn saves its own charge.
    public sealed class CompSummonShield : ThingComp
    {
        private Pawn Unit => (Pawn)parent;
        private int tier, brokenUntil, lastHit = -9999;
        private float energy;

        private CompYunjianziCultivation Summoner()
        {
            var unit = Unit;
            if (unit.Faction != Faction.OfPlayer || unit.Dead) return null;
            if (GateGuardOrders.Automatic(unit))
                return unit.Map?.GetComponent<JadeCourtyards>().GateMaster();
            Pawn owner = unit switch
            {
                WaterSpirit water => water.owner,
                SuimingEcho echo => echo.Source,
                MingshengGuardian guard => guard.Summoner ?? guard.PrayerMaster ??
                    guard.Ward?.TryGetComp<CompYunjianziShenji>()?.Owner,
                _ => unit.TryGetComp<CompThunderBeast>()?.Caster ?? unit.TryGetComp<CompYunjianziSkyWyvern>()?.Owner
            };
            return owner is { Dead: false, Destroyed: false } && owner.Faction == Faction.OfPlayer
                ? owner.TryGetComp<CompYunjianziCultivation>() : null;
        }

        // Resolve lazily. Several summon paths set their owner after SpawnSetup,
        // and load-time cross references may not yet be available there.
        internal float ShieldMax
        {
            get
            {
                if (!Unit.Spawned) return 0f;
                int next = ShenjiDeflection.Tier(Summoner());
                if (tier != next)
                {
                    tier = next;
                    energy = ShenjiDeflection.Capacity(tier);
                    brokenUntil = 0;
                    lastHit = -9999;
                }
                return ShenjiDeflection.Capacity(tier);
            }
        }

        internal float ShieldEnergy => energy;
        internal bool Active => ShieldMax > 0f && energy > 0f && HolyLight.Now >= brokenUntil;

        internal bool Refill(float amount)
        {
            float max = ShieldMax;
            if (max <= 0f) return false;
            energy = Mathf.Min(max, energy + amount);
            if (energy > 0f) brokenUntil = 0;
            return true;
        }

        public override void CompTick()
        {
            if (!Unit.IsHashIntervalTick(60) || HolyLight.Now < brokenUntil) return;
            float max = ShieldMax;
            if (max > 0f) energy = Mathf.Min(max, energy + ShenjiDeflection.Recharge(max));
        }

        public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            absorbed = false;
            if (dinfo.Def == null || dinfo.Amount <= 0f || !Active) return;
            int now = HolyLight.Now;
            absorbed = ShenjiDeflection.Block(Unit, ref dinfo, tier == 2, ref energy, ref lastHit, now);
            if (energy <= 0f) brokenUntil = now + ShenjiDeflection.RebootTicks;
            if (absorbed && dinfo.Def.harmsHealth)
                Unit.TryGetComp<CompYunjianziSkyWyvern>()?.RememberAttacker(dinfo.Instigator);
        }

        public override void PostDraw()
        {
            if (HolyLight.Now - lastHit <= 90 && Active)
                CompYunjianziShenji.DrawDeflection(Unit, energy, ShenjiDeflection.Capacity(tier), tier == 2, lastHit);
        }

        public override string CompInspectStringExtra()
        {
            float max = ShieldMax;
            if (max <= 0f) return null;
            string skill = tier == 2 ? "太阴天幕" : "玉光结盾";
            int left = brokenUntil - HolyLight.Now;
            return left > 0 ? $"{skill}　重聚中（{left/60f:0.0}秒）" : $"{skill}　{energy:0.#} / {max:0}";
        }

        public override void PostExposeData()
        {
            Scribe_Values.Look(ref tier, "yjzSummonShieldTier");
            Scribe_Values.Look(ref energy, "yjzSummonShieldEnergy");
            Scribe_Values.Look(ref brokenUntil, "yjzSummonShieldReboot");
        }
    }
}
