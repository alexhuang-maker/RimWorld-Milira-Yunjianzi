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
    public sealed class RecipeWorker_RobeRefining : RecipeWorker
    {
        internal static bool Applies(Bill bill) => bill?.recipe?.workerClass==typeof(RecipeWorker_RobeRefining);
        internal static bool Qualified(Pawn pawn,Map map,RecipeDef recipe)
        {
            if(map==null || pawn==null || !pawn.Spawned || pawn.Map!=map || pawn.Dead ||
               pawn.Faction!=Faction.OfPlayer || !pawn.IsFreeColonist)return false;
            var c=pawn.TryGetComp<CompYunjianziCultivation>();
            var product=recipe?.ProducedThingDef;
            return c?.IsYunjianzi==true && c.HasOpenedBoundScroll && c.Realm>=3 &&
                product!=null && RobeOffering.Refined(product) && c.HasLearned(product.defName);
        }
        internal static Map Site(Bill bill) => (bill.billStack?.billGiver as Thing)?.Map;
        internal static bool Allowed(Bill bill,Pawn p) =>
            bill.PawnRestriction==p && Qualified(p,Site(bill),bill.recipe);
        internal static Pawn Maker(Map map,RecipeDef recipe) =>
            map?.mapPawns.FreeColonistsSpawned.FirstOrDefault(p=>Qualified(p,map,recipe));

        public override bool AvailableOnNow(Thing thing,BodyPartRecord part=null) => Maker(thing?.Map,recipe)!=null;
        public override AcceptanceReport AvailableReport(Thing thing,BodyPartRecord part=null)
        {
            if(AvailableOnNow(thing,part))return true;
            return $"需由同地图紫府及以上的云间子在《问道录》「丹器」中参悟「{recipe.ProducedThingDef.label}」后亲制。";
        }
    }

    [HarmonyPatch(typeof(BillStack),nameof(BillStack.AddBill))]
    internal static class BindRobeBill
    {
        static void Postfix(Bill bill)
        {
            if(!RecipeWorker_RobeRefining.Applies(bill))return;
            var map=RecipeWorker_RobeRefining.Site(bill);
            if(!RecipeWorker_RobeRefining.Qualified(bill.PawnRestriction,map,bill.recipe))
                bill.SetPawnRestriction(RecipeWorker_RobeRefining.Maker(map,bill.recipe));
        }
    }

    [HarmonyPatch(typeof(Dialog_BillConfig),"GeneratePawnRestrictionOptions")]
    internal static class RobeBillOptions
    {
        static void Postfix(Bill_Production ___bill,ref IEnumerable<Widgets.DropdownMenuElement<Pawn>> __result)
        {
            if(!RecipeWorker_RobeRefining.Applies(___bill))return;
            var map=RecipeWorker_RobeRefining.Site(___bill);
            __result=Options(___bill,map);
        }
        private static IEnumerable<Widgets.DropdownMenuElement<Pawn>> Options(Bill bill,Map map)
        {
            bool any=false;
            if(map!=null)foreach(var p in map.mapPawns.FreeColonistsSpawned)
            {
                if(!RecipeWorker_RobeRefining.Qualified(p,map,bill.recipe))continue;
                any=true;
                yield return new Widgets.DropdownMenuElement<Pawn>{
                    payload=p,option=new FloatMenuOption(p.LabelShortCap,()=>bill.SetPawnRestriction(p))};
            }
            if(!any)yield return new Widgets.DropdownMenuElement<Pawn>{
                option=new FloatMenuOption($"需已悟「{bill.recipe.ProducedThingDef.label}」的云间子在场",null)};
        }
    }

    [HarmonyPatch(typeof(Bill),nameof(Bill.PawnAllowedToStartAnew))]
    internal static class CheckRobeMaker
    {
        static void Postfix(Bill __instance,Pawn p,ref bool __result)
        {
            if(__result && RecipeWorker_RobeRefining.Applies(__instance))
                __result=RecipeWorker_RobeRefining.Allowed(__instance,p);
        }
    }

    [HarmonyPatch(typeof(JobDriver),"SetupToils")]
    internal static class KeepRobeMaker
    {
        static void Postfix(JobDriver __instance)
        {
            if(__instance is not JobDriver_DoBill driver || !RecipeWorker_RobeRefining.Applies(driver.job?.bill))return;
            driver.AddFailCondition(()=>!RecipeWorker_RobeRefining.Allowed(driver.job.bill,driver.pawn));
        }
    }
}
