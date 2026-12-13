using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed class FilterNonVegetarianMeal : SpecialThingFilterWorker
    {
        public override bool Matches(Thing t) => FoodUtility.GetFoodKind(t) != FoodKind.NonMeat;
    }

    public sealed class PlaceWorker_AlchemyFurnace : PlaceWorker
    {
        private static bool Unlocked => Current.Game?.GetComponent<YunjianziArtifactKnowledge>()?.Contains(YunjianziSkills.Alchemy) == true;
        public override bool IsBuildDesignatorVisible(BuildableDef def) => Unlocked;

        public override AcceptanceReport AllowsPlacing(BuildableDef def, IntVec3 loc, Rot4 rot, Map map,
            Thing thingToIgnore = null, Thing thing = null)
        {
            if (!Unlocked) return "须待云间子筑基，方悟炉法。";
            foreach (var colony in Find.Maps)
                foreach (var kind in new[] { (ThingDef)def, def.blueprintDef, def.frameDef })
                    if (kind != null && colony.listerThings.ThingsOfDef(kind).Any(t => t != thingToIgnore && t != thing && t.Faction == Faction.OfPlayer))
                        return "已有丹炉或待建的炉址。天下炉火，只系一处。";
            return true;
        }
    }

    public sealed class Building_AlchemyFurnace : Building_WorkTableAutonomous
    {
        public override void Notify_FormingCompleted()
        {
            var bill = ActiveBill;
            var pill = ThingMaker.MakeThing(bill.recipe.ProducedThingDef);
            var ingredients = innerContainer.ToList();
            innerContainer.ClearAndDestroyContents();
            if (!GenPlace.TryPlaceThing(pill, InteractionCell, Map, ThingPlaceMode.Near))
                GenSpawn.Spawn(pill, Position, Map);
            bill.Notify_IterationCompleted(null, ingredients);
        }
    }

    public sealed class AlchemyPillEffect : CompUseEffect
    {
        private bool Cleanses => parent.def.defName == "YJZ_DaoyuanPill";
        public override AcceptanceReport CanBeUsedBy(Pawn pawn)
        {
            var c = pawn?.TryGetComp<CompYunjianziCultivation>();
            if (c?.IsYunjianzi != true || !c.HasOpenedBoundScroll) return "须由承续手记的云间子服用。";
            if (Cleanses && !c.HasDaoChoice) return "尚未择途。";
            if (!Cleanses && c.EnergyMax >= c.RealmEnergyCap) return "本境修为已圆满。";
            return true;
        }
        public override TaggedString ConfirmMessage(Pawn p) => Cleanses
            ? $"服下道源丹，将洗去{p.TryGetComp<CompYunjianziCultivation>().ChosenDaoNames}及其已悟节点。境界、修为、主线与杂线保留，当前灵力回满。可愿重问道途？"
            : (TaggedString)null;
        public override void DoEffect(Pawn usedBy)
        {
            if (!CanBeUsedBy(usedBy)) return;
            var c = usedBy.TryGetComp<CompYunjianziCultivation>();
            if (Cleanses)
            {
                c.ClearDaoChoices();
                c.Energy = c.EnergyMax;
            }
            else if (!c.AddCultivation(UnityEngine.Mathf.Max(80f, c.RealmEnergyCap * 0.02f), true)) return;
            parent.SplitOff(1).Destroy();
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        internal bool HasDaoChoice => selectedDaoPaths?.Count > 0;
        internal string ChosenDaoNames => string.Join("、", selectedDaoPaths.Select(p => "「" + YunjianziSkills.DaoName(p) + "」"));
        internal void ClearDaoChoices()
        {
            learnedSkills.RemoveAll(id => YunjianziSkills.DaoPathFor(YunjianziSkills.Get(id)) != null);
            selectedDaoPaths.Clear();
            CloseThunderDomain();
            autoFireVolley = autoWaterWave = fireCombat = waterCombat = false;
            orbitStars = mantleLayers = mantleUntil = wishUntil = hymnUntil = orderUntil = windUntil = 0;
            windTarget = previousWindSword = null;
            chorusWaiting.Clear();
            borrowedWind.Clear();
            lastRipple = mantleCell = IntVec3.Invalid;
            prayerStart = -1;
            if (Pawn.CurJobDef == HolyDefs.YJZ_HolyPrayer) Pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
            Messages.Message("丹华散尽，旧途已释，可再问道。", Pawn, MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
