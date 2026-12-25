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
        private static void AllWorkstations()
        {
            c.RealmHediff.Severity=5;c.Energy=c.EnergyMax;
            pawn.skills.GetSkill(SkillDefOf.Crafting).levelInt=20;
            pawn.skills.Notify_SkillDisablesChanged();
            Traverse.Create(c).Field<List<string>>("learnedSkills").Value=YunjianziSkills.All.Select(node=>node.Id).ToList();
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
                    if(r.researchPrerequisite!=null)
                        Find.ResearchManager.FinishProject(r.researchPrerequisite,doCompletionDialog:false,null,doCompletionLetter:false);
                    var bill=r.MakeNewBill();bench.BillStack.AddBill(bill);
                    var pile=new List<Thing>();
                    foreach(var i in r.ingredients)
                    {
                        var d=i.IsFixedIngredient?i.FixedIngredient:i.filter.Allows(ThingDefOf.Cloth)?ThingDefOf.Cloth:Def("RawRice");
                        int n=i.CountRequiredOfFor(d,r,bill);
                        var t=Place<Thing>(d.defName,-4+pile.Count,-4);
                        t.stackCount=n;t.SetForbidden(false,false);pile.Add(t);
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
