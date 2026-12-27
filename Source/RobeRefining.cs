using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    // The table gate only controls the recipe list. Worker identity and realm
    // must still hold after a bill is copied, reassigned or resumed from a save.
    public abstract class RecipeWorker_CultivatorCraft : RecipeWorker
    {
        internal static bool Applies(Bill bill) => bill?.recipe?.workerClass is System.Type type &&
            (type==typeof(RecipeWorker_RobeRefining) || type==typeof(RecipeWorker_DaoArtifact));

        internal abstract bool KnowsCraft(CompYunjianziCultivation c);
        internal abstract string Requirement { get; }
        internal static bool Qualified(Pawn pawn,Map map,RecipeDef recipe)
        {
            if(map==null || pawn==null || !pawn.Spawned || pawn.Map!=map || pawn.Dead ||
               pawn.Faction!=Faction.OfPlayer || !pawn.IsFreeColonist)return false;
            var c=pawn.TryGetComp<CompYunjianziCultivation>();
            return c?.IsYunjianzi==true && c.HasOpenedBoundScroll &&
                recipe?.Worker is RecipeWorker_CultivatorCraft craft && craft.KnowsCraft(c);
        }
        internal static Map Site(Bill bill) => (bill.billStack?.billGiver as Thing)?.Map;
        internal static bool Allowed(Bill bill,Pawn p) =>
            (bill.PawnRestriction==p || (bill.PawnRestriction==null && bill.recipe.Worker is RecipeWorker_DaoArtifact))
                && Qualified(p,Site(bill),bill.recipe);
        internal static Pawn Maker(Map map,RecipeDef recipe) =>
            map?.mapPawns.FreeColonistsSpawned.FirstOrDefault(p=>Qualified(p,map,recipe));

        public override bool AvailableOnNow(Thing thing,BodyPartRecord part=null) => Maker(thing?.Map,recipe)!=null;
        public override AcceptanceReport AvailableReport(Thing thing,BodyPartRecord part=null)
        {
            if(AvailableOnNow(thing,part))return true;
            return Requirement;
        }
    }

    public sealed class RecipeWorker_RobeRefining : RecipeWorker_CultivatorCraft
    {
        internal override bool KnowsCraft(CompYunjianziCultivation c) =>
            c.Realm>=3 && recipe.ProducedThingDef is ThingDef product &&
            RobeOffering.Refined(product) && c.HasLearned(product.defName);

        internal override string Requirement =>
            $"需由同地图紫府及以上的云间子在《问道录》「丹器」中参悟「{recipe.ProducedThingDef.label}」后亲制。";
    }

    public sealed class RecipeWorker_DaoArtifact : RecipeWorker_CultivatorCraft
    {
        private YunjianziDaoArtifactExtension Path =>
            recipe.ProducedThingDef.GetModExtension<YunjianziDaoArtifactExtension>();

        internal override bool KnowsCraft(CompYunjianziCultivation c) =>
            recipe.AvailableNow && Path.Attuned(c) && c.HasLearned(Path.Art);

        internal override string Requirement =>
            Path.Requirement + $"在「丹器」参悟「{recipe.ProducedThingDef.label}」后亲制。";
    }

    [HarmonyPatch(typeof(BillStack),nameof(BillStack.AddBill))]
    internal static class BindCultivatorBill
    {
        static void Postfix(Bill bill)
        {
            if(!RecipeWorker_CultivatorCraft.Applies(bill))return;
            var map=RecipeWorker_CultivatorCraft.Site(bill);
            if(!RecipeWorker_CultivatorCraft.Qualified(bill.PawnRestriction,map,bill.recipe))
                bill.SetPawnRestriction(RecipeWorker_CultivatorCraft.Maker(map,bill.recipe));
        }
    }

    [HarmonyPatch(typeof(Dialog_BillConfig),"GeneratePawnRestrictionOptions")]
    internal static class CultivatorBillOptions
    {
        static void Postfix(Bill_Production ___bill,ref IEnumerable<Widgets.DropdownMenuElement<Pawn>> __result)
        {
            if(!RecipeWorker_CultivatorCraft.Applies(___bill))return;
            var map=RecipeWorker_CultivatorCraft.Site(___bill);
            __result=Options(___bill,map);
        }
        private static IEnumerable<Widgets.DropdownMenuElement<Pawn>> Options(Bill bill,Map map)
        {
            bool any=false;
            if(map!=null)foreach(var p in map.mapPawns.FreeColonistsSpawned)
            {
                if(!RecipeWorker_CultivatorCraft.Qualified(p,map,bill.recipe))continue;
                any=true;
                yield return new Widgets.DropdownMenuElement<Pawn>{
                    payload=p,option=new FloatMenuOption(p.LabelShortCap,()=>bill.SetPawnRestriction(p))};
            }
            if(!any)yield return new Widgets.DropdownMenuElement<Pawn>{
                option=new FloatMenuOption(((RecipeWorker_CultivatorCraft)bill.recipe.Worker).Requirement,null)};
        }
    }

    [HarmonyPatch(typeof(Bill),nameof(Bill.PawnAllowedToStartAnew))]
    internal static class CheckCultivatorMaker
    {
        static void Postfix(Bill __instance,Pawn p,ref bool __result)
        {
            if(!__result)return;
            if(!ArtifactCrafting.Allowed(__instance.recipe)) { __result=false; return; }
            if(RecipeWorker_CultivatorCraft.Applies(__instance))
                __result=RecipeWorker_CultivatorCraft.Allowed(__instance,p);
        }
    }

    [HarmonyPatch(typeof(JobDriver),"SetupToils")]
    internal static class KeepCultivatorMaker
    {
        static void Postfix(JobDriver __instance)
        {
            if(__instance is not JobDriver_DoBill driver || !RecipeWorker_CultivatorCraft.Applies(driver.job?.bill))return;
            driver.AddFailCondition(()=>!RecipeWorker_CultivatorCraft.Allowed(driver.job.bill,driver.pawn));
        }
    }
}
