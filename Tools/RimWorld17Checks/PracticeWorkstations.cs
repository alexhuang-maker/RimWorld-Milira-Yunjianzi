using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        // Disposable test map only. Keep skill unlocks separate from the colony's research.
        private static void IngredientAudit()
        {
            Setup();
            DefDatabase<ScenarioDef>.GetNamed("YJZ_YunjianziAnomalyStart").scenario.AllParts
                .OfType<ScenPart_UnlockBaseMiliraResearch>().Single().PostGameStart();
            var recipes = DefDatabase<RecipeDef>.AllDefsListForReading.Where(r =>
                r.defName.StartsWith("YJZ_") || r.defName.StartsWith("Make_YJZ_") ||
                r.ProducedThingDef?.defName.StartsWith("YJZ_")==true).ToList();
            foreach(var recipe in recipes)
            {
                var fixedInputs=recipe.ingredients.Where(i=>i.IsFixedIngredient).Select(i=>i.FixedIngredient).ToList();
                Check(fixedInputs.Distinct().Count()==fixedInputs.Count && !fixedInputs.Any(d=>
                    d.defName is "PsychiteTea" or "DevilstrandCloth"),
                    "fixed inputs "+recipe.defName);
            }
            // Summoned guardian gear inherits a market-value cost but has no recipe.
            var products=new HashSet<ThingDef>(recipes.Select(r=>r.ProducedThingDef));
            foreach(var def in DefDatabase<ThingDef>.AllDefsListForReading.Where(d =>
                d.defName.StartsWith("YJZ_") && (products.Contains(d) || d.category == ThingCategory.Building) &&
                d.CostList?.Count > 0))
            {
                Check(!def.CostList.Any(i=>i.thingDef.defName is "PsychiteTea" or "DevilstrandCloth"),
                    "cost "+def.defName+" "+string.Join(" ",def.CostList.Select(i=>i.thingDef.defName+"="+i.count)));
            }
            Place<Building_WorkTable>("YJZ_Building_TrueJadeForge",7,0);
            Place<Building_WorkTable>("YJZ_Building_TalismanTable",-8,0);
            Place<Building_MechGestator>("Milian_Gestator",-6,6);
            AllWorkstations();
        }

        private static void AllWorkstations()
        {
            c.RealmHediff.Severity=5;c.Energy=c.EnergyMax;
            pawn.skills.GetSkill(SkillDefOf.Crafting).levelInt=20;
            pawn.skills.Notify_SkillDisablesChanged();
            var skills=YunjianziSkills.All.Select(node=>node.Id).ToList();
            Traverse.Create(c).Field<List<string>>("learnedSkills").Value=skills;
            ArtifactCrafting.UnlockLearned(skills);
            var stove=Place<Building_AlchemyFurnace>("YJZ_AlchemyFurnace",-7,-4);
            var tables=map.listerThings.AllThings.OfType<Building_WorkTable>().Where(t=>t.def.defName.StartsWith("YJZ_") || t.def.defName=="Milian_Gestator").ToList();
            int total=0;
            foreach(var bench in tables)
            {
                string name=bench.def.defName switch {
                    "YJZ_AlchemyFurnace"=>"YJZ_FillAlchemyFurnace","Milian_Gestator"=>"DoBillsMechGestator",
                    "YJZ_Building_TrueJadeForge"=>"YJZ_TrueJadeForgeBill",_=>"YJZ_DoBillsTalismanTable"};
                var giver=(WorkGiver_DoBill)DefDatabase<WorkGiverDef>.GetNamed(name).Worker;
                var power=bench.TryGetComp<CompPowerTrader>();if(power!=null)power.PowerOn=true;
                foreach(var r in bench.def.AllRecipes)
                {
                    if(!r.defName.Contains("YJZ_"))continue;
                    if(r.ProducedThingDef?.GetModExtension<YunjianziDaoArtifactExtension>() is { } art)
                        ChooseWards(art.daoPath);
                    if(r.researchPrerequisite!=null)
                        Check(r.researchPrerequisite.IsFinished,"prerequisite "+r.defName);
                    var bill=r.MakeNewBill();bench.BillStack.AddBill(bill);
                    var pile=new List<Thing>();
                    foreach(var i in r.ingredients)
                    {
                        var d=i.IsFixedIngredient?i.FixedIngredient:i.filter.Allows(ThingDefOf.Cloth)?ThingDefOf.Cloth:Def("RawRice");
                        int n=i.CountRequiredOfFor(d,r,bill);
                        Check(n>0 && bill.IsFixedOrAllowedIngredient(d),"bill "+r.defName+" "+d.defName+"="+n);
                        while(n>0)
                        {
                            var t=Place<Thing>(d.defName,-4+pile.Count%9,-4-pile.Count/9);
                            t.stackCount=System.Math.Min(n,d.stackLimit);
                            n-=t.stackCount;
                            t.SetForbidden(false,false);
                            pile.Add(t);
                        }
                    }
                    var job=giver.JobOnThing(pawn,bench,true);
                    bool ready=job?.bill==bill && r.AvailableOnNow(bench);
                    Note((ready?"ORDER ":"INVALID ")+name+" "+r+" "+job?.def+" "+(ready?"":$"available {r.AvailableNow}/{r.AvailableOnNow(bench)} work {bill.ShouldDoNow()} reason {JobFailReason.Reason}"));
                    if(ready)total++;
                    if(ready && r.defName=="Make_YJZ_ReactorIntact")
                    {
                        var product=GenRecipe.MakeRecipeProducts(r,pawn,pile,pile[0],bench).Single();
                        Check(product.def.defName=="YJZ_ReactorIntact","crafted finished reactor");
                        product.Destroy();
                    }
                    foreach(var t in pile)t.Destroy();
                    bench.BillStack.Delete(bill);
                }
            }
            Check(total==41,"all bill work "+total);
        }
    }
}
