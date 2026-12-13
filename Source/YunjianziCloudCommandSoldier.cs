using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed class CompProperties_YangfuBeanSoldier : CompProperties
    {
        public int defaultRank = 1;
        public int swordShadowCount;

        public CompProperties_YangfuBeanSoldier() { compClass = typeof(CompYangfuBeanSoldier); }
    }

    public sealed class CompYangfuBeanSoldier : ThingComp
    {
        private Pawn caster;
        private int rank = 1;
        private int ageTicks;
        private Thing target;
        private bool detonated;

        private Pawn Pawn { get { return parent as Pawn; } }

        private CompProperties_YangfuBeanSoldier Props
        {
            get { return (CompProperties_YangfuBeanSoldier)props; }
        }

        public int SwordShadowCount { get { return Props.swordShadowCount; } }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            Pawn pawn = Pawn;
            if (caster == null) caster = pawn;
            if (!respawningAfterLoad) rank = Mathf.Clamp(Props.defaultRank, 1, 5);
        }

        public override void CompTick()
        {
            base.CompTick();
            Pawn pawn = Pawn;
            if (pawn == null || pawn.Dead || !pawn.Spawned) return;
            ageTicks++;
            if (SwordShadowCount > 0 && (ageTicks == 1 || pawn.IsHashIntervalTick(30))) EnsureSwordShadows();
            // RimWorld 一小时为 2500 tick；符兵严格存在两小时后消散。
            if (caster == null || caster.Dead || ageTicks >= 5000)
            {
                detonated = true;
                pawn.Destroy(DestroyMode.Vanish);
                return;
            }
            if (target == null || !target.Spawned || !target.HostileTo(caster) || (Find.TickManager.TicksGame + pawn.thingIDNumber) % 60 == 0) FindTarget();
            if (target == null) return;
            if (pawn.Position.DistanceTo(target.Position) <= 1.45f) { Detonate(); return; }
            if ((Find.TickManager.TicksGame + pawn.thingIDNumber) % 30 == 0) MoveTowardTarget();
        }

        private void FindTarget()
        {
            Pawn pawn = Pawn;
            if (pawn == null || !pawn.Spawned) { target = null; return; }
            target = GenRadial.RadialDistinctThingsAround(pawn.Position, pawn.Map, 35f, true)
                .Where(t => t != Pawn && t.Spawned && t.HostileTo(caster) && (t is Pawn || t.def.category == ThingCategory.Building))
                .OrderBy(t => t.Position.DistanceToSquared(pawn.Position)).FirstOrDefault();
        }

        private void MoveTowardTarget()
        {
            if (target == null) return;
            Pawn pawn = Pawn;
            if (pawn == null || pawn.pather == null || target == null) return;
            if (!pawn.pather.Moving || pawn.pather.Destination.Thing != target)
                pawn.pather.StartPath(target, PathEndMode.Touch);
        }

        private void Detonate()
        {
            Pawn pawn = Pawn;
            if (detonated || pawn == null || !pawn.Spawned) return;
            detonated = true;
            Map map = pawn.Map;
            IntVec3 cell = pawn.Position;
            Pawn source = caster;
            int damage = Mathf.RoundToInt(50f * (1f + .5f * (rank - 1)));
            pawn.Destroy(DestroyMode.Vanish);
            GenExplosion.DoExplosion(cell, map, 2.9f, DamageDefOf.Bomb, source, damage, .35f);
        }

        private void EnsureSwordShadows()
        {
            Pawn pawn = Pawn;
            if (SwordShadowCount <= 0 || pawn == null || !pawn.Spawned || pawn.Map == null || pawn.Dead) return;
            ThingYunjianziSwordShadow.Deploy(pawn,SwordShadowCount);
        }

        public void OnSwordShadowHit(Thing hitThing)
        {
            Pawn pawn = Pawn;
            if (hitThing == null || hitThing.Destroyed || pawn == null || pawn.Dead) return;
            float damage = 16f + 7f * rank;
            float armorPenetration = .34f + .06f * rank;
            hitThing.TakeDamage(new DamageInfo(DamageDefOf.Cut, damage, armorPenetration, -1f,
                pawn, null, null, DamageInfo.SourceCategory.ThingOrUnknown));
        }

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            if (detonated || previousMap == null || mode != DestroyMode.KillFinalize) return;
            detonated = true;
            int damage = Mathf.RoundToInt(50f * (1f + .5f * (rank - 1)));
            GenExplosion.DoExplosion(parent.Position, previousMap, 2.9f, DamageDefOf.Bomb, caster, damage, .35f);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_References.Look(ref caster, "yjz_beanCaster");
            Scribe_References.Look(ref target, "yjz_beanTarget");
            Scribe_Values.Look(ref rank, "yjz_beanRank", 1);
            Scribe_Values.Look(ref ageTicks, "yjz_beanAge", 0);
            Scribe_Values.Look(ref detonated, "yjz_beanDetonated", false);
        }
    }

}
