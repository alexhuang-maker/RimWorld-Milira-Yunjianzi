#if NET10_0_OR_GREATER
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
                thing is not Pawn enemy || !pawn.Spawned || pawn.Downed ||
                (!enemy.Dead && enemy.Map != pawn.Map) || !enemy.HostileTo(pawn) || dinfo.Weapon == null ||
                pawn.equipment?.Primary?.def != dinfo.Weapon) return;
            pawn.TryGetComp<CompYunjianziShenji>()?.OnChipHit(this, enemy, dinfo);
        }
    }

    public sealed partial class CompYunjianziShenji
    {
        private const string WindChip = "YJZ_MilianFitting_Windstep";
        private const string StarChip = "YJZ_MilianFitting_Starseer";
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
            // New combat state has separate keys. Obsolete guards, stored blades,
            // shared gates and mirror paths in older saves are intentionally inert.
            Scribe_Deep.Look(ref wind, "yjzWindCharge");
            Scribe_Deep.Look(ref stars, "yjzStarBattery");
            Scribe_Deep.Look(ref ward, "yjzPalaceLamp");
        }

        internal void OnChipHit(Hediff chip, Pawn target, DamageInfo hit)
        {
            var active = ActiveChip;
            if (active == null || active.milianComponent.installHediff != chip.def) return;
            int now = GenTicks.TicksGame;
            if (active.defName == WindChip)
            {
                if (wind != null && now < wind.ready && !wind.Moving && hit.Weapon.IsMeleeWeapon &&
                    !hit.Def.isExplosive && Pawn.Position.AdjacentTo8WayOrInside(target.Position) && ++wind.hits >= 3)
                    OpenGate(now);
                return;
            }
            if (resolvingBranch || !hit.Weapon.IsRangedWeapon) return;
            var battery = Battery;
            battery.remaining = Mathf.Max(0, battery.remaining - 24);
            if (battery.target != target.thingIDNumber)
            {
                battery.target = target.thingIDNumber;
                battery.hits = 0;
            }
            if (++battery.hits < 3) return;
            battery.hits = 0;
            Mark(target, now);
        }

        private string ChipStatus()
        {
            var active = ActiveChip;
            if (active == null) return CommandStatus();
            int now = GenTicks.TicksGame;
            if (active.defName == WindChip)
                return $"踏云冲阵　{Remaining((wind?.ready ?? 0) - now)}　镇天门 {wind?.hits ?? 0}/3\n";
            return $"星陨齐射　{Remaining(stars?.remaining ?? 480)}　定轨天秤 {stars?.hits ?? 0}/3\n";
        }

        private static string Remaining(int ticks) => ticks > 0 ? $"{ticks/60f:0.0} 秒" : "就绪";
    }
}
#endif
