#if NET10_0_OR_GREATER
using System.Linq;
using MilianModification;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Native Milian implant lifetime with the vanilla successful-damage callback.
    public sealed class Hediff_JiuxiaoTacticalChip : HediffMilianComponent
    {
        public override void Notify_PawnDamagedThing(Thing thing, DamageInfo dinfo, DamageWorker.DamageResult result)
        {
            base.Notify_PawnDamagedThing(thing, dinfo, result);
            if (SanyuanDamage.InsideEffect != 0 || result == null || result.totalDamageDealt <= 0 ||
                !(thing is Pawn enemy) || !pawn.Spawned || pawn.Downed || !enemy.Spawned ||
                enemy.Map != pawn.Map || !enemy.HostileTo(pawn) || dinfo.Weapon == null ||
                pawn.equipment?.Primary?.def != dinfo.Weapon) return;
            pawn.TryGetComp<CompYunjianziShenji>()?.OnChipHit(this, enemy, dinfo);
        }
    }

    public sealed partial class CompYunjianziShenji
    {
        private const string WindChip = "YJZ_MilianFitting_Windstep";
        private const string StarChip = "YJZ_MilianFitting_Starseer";
        private int chipReadyAt, guardUntil, guardCount, markTarget, markUntil, markHits;
        private static bool IsTactical(MilianComponentDef chip) =>
            chip?.defName == WindChip || chip?.defName == StarChip;

        private MilianComponentDef ActiveChip
        {
            get
            {
                if (Pawn.kindDef != YJZDefOf.YJZ_Shenji_Tianjiang) return null;
                var slots = Pawn.TryGetComp<CompModification>()?.componentSlotInstalled;
                if (slots == null || !slots.TryGetValue(ComponentSlot.Head, out var chip) || !IsTactical(chip)) return null;
                return Pawn.health.hediffSet.HasHediff(chip.milianComponent.installHediff) ? chip : null;
            }
        }

        // Repair the previous waist-slot version only once a map can receive returned items.
        // A caravan member keeps the inert item until it next spawns.
        private void MigrateLegacyChips()
        {
            var slots = Pawn.TryGetComp<CompModification>();
            if (slots == null || !Pawn.Spawned) return;
            foreach (var slot in new[] { ComponentSlot.Accessory, ComponentSlot.Head })
            {
                if (slot == ComponentSlot.Head && Pawn.kindDef == YJZDefOf.YJZ_Shenji_Tianjiang) continue;
                if (slots.componentSlotInRecipe.TryGetValue(slot, out var pending) && IsTactical(pending))
                    slots.componentSlotInRecipe.Remove(slot);
                if (!slots.componentSlotInstalled.TryGetValue(slot, out var old) || !IsTactical(old)) continue;
                if (Pawn.Faction == Faction.OfPlayer) slots.Notify_SlotUninstalled(slot);
                else slots.RemoveSlot(slot, true);
                var implant = Pawn.health.hediffSet.GetFirstHediffOfDef(old.milianComponent.installHediff);
                if (implant != null) Pawn.health.RemoveHediff(implant);
            }
        }

        private void ExposeChips()
        {
            Scribe_Values.Look(ref chipReadyAt, "yjzChipReadyAt");
            Scribe_Values.Look(ref guardUntil, "yjzChipGuardUntil");
            Scribe_Values.Look(ref guardCount, "yjzChipGuardCount");
            Scribe_Values.Look(ref markTarget, "yjzChipTarget");
            Scribe_Values.Look(ref markUntil, "yjzChipMarkUntil");
            Scribe_Values.Look(ref markHits, "yjzChipHits");
            ExposeRelics();
        }

        internal void OnChipHit(Hediff chip, Pawn target, DamageInfo hit)
        {
            int now = Find.TickManager.TicksGame;
            var active = ActiveChip;
            if (active == null || active.milianComponent.installHediff != chip.def) return;
            if (active.defName == WindChip)
            {
                if (!hit.Weapon.IsMeleeWeapon || !Pawn.Position.AdjacentTo8WayOrInside(target.Position) ||
                    hit.Def.isExplosive) return;
                PlantFlag(target.Position, now);
                WindStrike(target, now);
                if (now < chipReadyAt) return;
                guardUntil = now + 240;
                guardCount = 3;
                chipReadyAt = now + 600;
                RaiseGate(target.Position, now);
                return;
            }
            if (resolvingBranch || !hit.Weapon.IsRangedWeapon || target.Dead || target.Downed) return;
            if (now < chipReadyAt)
            {
                OnStarHit(target, now);
                return;
            }
            if (now >= markUntil || markTarget != target.thingIDNumber)
            {
                markUntil = now + 240;
                markTarget = target.thingIDNumber;
                markHits = 0;
            }
            if (++markHits < 3) return;
            markHits = 0;
            chipReadyAt = now + 600;
            ApplySeal(target);
            var anchors = new System.Collections.Generic.List<Pawn> { target };
            foreach (var other in GenRadial.RadialDistinctThingsAround(target.Position, Pawn.Map, 5f, true)
                .OfType<Pawn>().Where(p => p != target && !p.Dead && !p.Downed && p.HostileTo(Pawn)
                    && GenSight.LineOfSight(target.Position, p.Position, Pawn.Map))
                .OrderBy(p => p.Position.DistanceToSquared(target.Position)).ThenBy(p => p.thingIDNumber).Take(2))
            {
                ApplySeal(other);
                anchors.Add(other);
            }
            WeaveStars(anchors, now);
        }

        private static void ApplySeal(Pawn target)
        {
            var def = DefDatabase<HediffDef>.GetNamed("YJZ_Hediff_JiuxiaoStarSeal");
            var seal = target.health.hediffSet.GetFirstHediffOfDef(def);
            if (seal == null) target.health.AddHediff(def);
            else seal.TryGetComp<HediffComp_Disappears>().ticksToDisappear = 360;
        }

        private bool TryGuard(DamageInfo hit, int now)
        {
            if (guardCount <= 0 || now >= guardUntil || hit.Def == null || !hit.Def.harmsHealth ||
                hit.Def == DamageDefOf.EMP || hit.Amount <= 0 || hit.Instigator == null ||
                !Pawn.Spawned || Pawn.Downed || !hit.Instigator.HostileTo(Pawn) ||
                ActiveChip?.defName != WindChip) return false;
            guardCount--;
            StoreAttack(hit);
            RestoreWaterShield(ShieldMax * .03f);
            lastShieldHitTick = now;
            Trace(SkyFx.Parry,Pawn.DrawPos,hit.Instigator.DrawPos,16);
            return true;
        }

        private string ChipStatus()
        {
            var active = ActiveChip;
            if (active == null) return CommandStatus();
            int now = Find.TickManager.TicksGame;
            string state = "就绪";
            if (active.defName == WindChip && guardCount > 0 && now < guardUntil)
                state = $"云罡 {guardCount}/3（{(guardUntil-now)/60f:0.0} 秒）";
            else if (now < chipReadyAt) state = $"冷却 {(chipReadyAt-now)/60f:0.0} 秒";
            else if (active.defName == StarChip && markHits > 0 && now < markUntil)
                state = $"定轨 {markHits}/3（{(markUntil-now)/60f:0.0} 秒）";
            return active.label + "：" + state + "\n";
        }
    }
}
#endif
