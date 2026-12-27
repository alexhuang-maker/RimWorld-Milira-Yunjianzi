using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziShenji
    {
        private PawnKindDef NextChassis => Pawn.kindDef == YJZDefOf.YJZ_Shenji
            ? YJZDefOf.YJZ_Shenji_Lingwei
            : Pawn.kindDef == YJZDefOf.YJZ_Shenji_Lingwei ? YJZDefOf.YJZ_Shenji_Tianjiang : null;

        private YunjianziSkillNode NextUpgrade => NextChassis == null ? null :
            YunjianziSkills.Get(NextChassis == YJZDefOf.YJZ_Shenji_Lingwei
                ? YunjianziSkills.ShenjiGauss : YunjianziSkills.ShenjiLegendaryFirepower);

        internal bool CanAdvance(CompYunjianziCultivation owner) =>
            NextUpgrade is { } skill && owner != null && owner.Realm >= skill.Realm && owner.HasSkill(skill.Id);

        private static ThingDef CoreFor(PawnKindDef next) => DefDatabase<ThingDef>.GetNamed(
            next == YJZDefOf.YJZ_Shenji_Lingwei ? "YJZ_ShenjiCore_Lingwei" : "YJZ_ShenjiCore_Tianjiang");

        internal string RefitBlock(Thing core, bool checkAccess)
        {
            Pawn p = Pawn;
            PawnKindDef next = NextChassis;
            if (next == null) return "已是九霄天将";
            if (core?.Spawned != true || core.Map != p.Map || core.def != CoreFor(next))
                return "需要" + CoreFor(next).label;
            if (!p.Spawned || p.Faction != Faction.OfPlayer || p.Dead || p.Downed ||
                p.InMentalState || p.needs?.energy?.currentCharger != null)
                return "神机须恢复行动并离开充电座";
            if (Owner?.Spawned != true || Owner.Map != p.Map || Owner.Dead || Owner.Faction != p.Faction ||
                p.GetOverseer() != Owner) return "须与契主同图且保持控制";
            if (!CanAdvance(Cultivation))
                return "契主须达到" + CompYunjianziCultivation.RealmName(NextUpgrade.Realm) + "境并参悟「" + NextUpgrade.Label + "」";
            if (p.RaceProps.body != next.race.race.body || p.def.size != next.race.size)
                return "机体结构不兼容";
            if (core.IsForbidden(Faction.OfPlayer)) return "核心已禁用";
            if (checkAccess && !p.CanReserveAndReach(core, PathEndMode.ClosestTouch, Danger.Deadly))
                return "核心已被占用或无法到达";
            return null;
        }

        internal FloatMenuOption RefitOption(Thing core)
        {
            var next = NextChassis;
            if (next == null) return null;
            string label = "改装为" + next.label;
            string reason = RefitBlock(core, true);
            if (reason != null) return new FloatMenuOption($"{label}（{reason}）", null);
            return new FloatMenuOption($"{label}（消耗这枚{core.def.label}）", () =>
            {
                string blocked = RefitBlock(core, true);
                if (blocked != null) Messages.Message(blocked, Pawn, MessageTypeDefOf.RejectInput, false);
                else Pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(ShenjiRefitDefOf.YJZ_RefitShenji, core));
            });
        }

        internal bool Refit(Thing core)
        {
            if (RefitBlock(core, false) != null) return false;
            PawnKindDef next = NextChassis;
            Pawn p = Pawn;
            bool Incompatible(ThingWithComps t) => !YunjianziShenjiGearPolicy.Allows(t.def.defName, next.race.defName);
            // Drop the actual items, including their wear and quality. Never
            // spend the core if there is no room for the old equipment.
            foreach (var a in p.apparel.WornApparel.Where(Incompatible).ToList())
                if (!p.apparel.TryDrop(a, out _, p.Position, false)) { DropFailed(); return false; }
            foreach (var w in p.equipment.AllEquipmentListForReading.Where(Incompatible).ToList())
                if (!p.equipment.TryDropEquipment(w, out _, p.Position, false)) { DropFailed(); return false; }

            // All three models share the same body, components, footprint and
            // ticking policy. Keep the original pawn and its existing trackers.
            // ChangeKind alone does not update the race or the per-def indexes.
            Map map = p.Map;
            RegionListersUpdater.DeregisterInRegions(p, map);
            map.listerThings.Remove(p);
            p.def = next.race;
            p.ChangeKind(next);
            map.listerThings.Add(p);
            RegionListersUpdater.RegisterInRegions(p, map);
            lastArmorTier = ArmorTier;
            core.SplitOff(1).Destroy();
            foreach (var entry in p.def.statBases) entry.stat.Worker.ClearCacheForThing(p);
            p.health.hediffSet.DirtyCache();
            p.Notify_DisabledWorkTypesChanged();
            p.Drawer.renderer.SetAllGraphicsDirty();
            FleckMaker.ThrowDustPuffThick(p.DrawPos, map, 1.4f, new UnityEngine.Color(.4f,.9f,1f,.8f));
            Messages.Message($"灵路重结，{p.LabelShort}已改装为{next.label}。", p, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        private void DropFailed() => Messages.Message("附近没有空位卸下旧装备，核心已保留。", Pawn,
            MessageTypeDefOf.RejectInput, false);
    }

    // Vanilla's FromThing provider ignores mechanoids, even when drafted.
    public sealed class FloatMenuOptionProvider_RefitShenji : FloatMenuOptionProvider
    {
        protected override bool Drafted => true;
        protected override bool Undrafted => true;
        protected override bool Multiselect => false;
        protected override bool MechanoidCanDo => true;

        protected override FloatMenuOption GetSingleOptionFor(Thing clickedThing, FloatMenuContext context)
        {
            if (clickedThing.def.defName != "YJZ_ShenjiCore_Lingwei" &&
                clickedThing.def.defName != "YJZ_ShenjiCore_Tianjiang") return null;
            return context.FirstSelectedPawn.TryGetComp<CompYunjianziShenji>()?.RefitOption(clickedThing);
        }
    }

    [DefOf]
    public static class ShenjiRefitDefOf
    {
        public static JobDef YJZ_RefitShenji;
        static ShenjiRefitDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(ShenjiRefitDefOf));
    }

    public sealed class JobDriver_RefitShenji : JobDriver
    {
        private Thing Core => job.targetA.Thing;
        private CompYunjianziShenji Shenji => pawn.GetComp<CompYunjianziShenji>();
        public override bool TryMakePreToilReservations(bool errorOnFailed) =>
            Shenji != null && Shenji.RefitBlock(Core, false) == null &&
            pawn.Reserve(Core, job, 1, -1, null, errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => Shenji.RefitBlock(Core, false) != null);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch);
            var refit = Toils_General.Wait(90, TargetIndex.A);
            refit.WithProgressBarToilDelay(TargetIndex.A);
            yield return refit;
            yield return Toils_General.Do(() =>
            {
                if (!ReachabilityImmediate.CanReachImmediate(pawn.Position, Core, pawn.Map, PathEndMode.ClosestTouch, pawn)
                    || !Shenji.Refit(Core)) EndJobWith(JobCondition.Incompletable);
            });
        }
    }
}
