using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static readonly string[] linkedCrafts={"CloudSwordArray","SanyuanMiyi","JiuxiaoXianxu","WindBell","WishNecklace","FireGourd","WaterJade",
            "ShenjiArmor_Final","ShenjiMeleeArmor_Tianjiang","Shenji_Legendary","ShenjiSpear_Tianjiang"};
        static int oldLock;
        static bool MaterialAudit()
        {
            var fresh=YJZDefOf.YJZ_Item_CloudBrocade;
            var folded=YJZDefOf.YJZ_Item_FoldedCloudRobe;
            var worn=YJZDefOf.YJZ_Apparel_YunjianRobe;
            List<Thing> Raw()=>map.listerThings.ThingsOfDef(fresh);
            List<Thing> Folded()=>map.listerThings.ThingsOfDef(folded);
            if(phase==87)
            {
                Check(Raw().Count==2 && Raw().All(t=>!t.TryGetComp<CompLegacyBrocade>().Pending) &&
                    Folded().Count==1 && Folded().Single().TryGetComp<CompCloudWardrobe>().focus==2345,
                    "reload preserves resolved materials and the trained folded robe");
                return true;
            }
            if(phase==86)
            {
                map.GetComponent<LegacyRobeRecovery>().MapComponentTick();
                var state=Folded().Single().TryGetComp<CompCloudWardrobe>();
                Check(state.Cut==4 && state.ready==oldLock && state.Active.xp==4800 && state.focus==2345 &&
                    state.seed==7654 && state.Active.finePicks==1 && state.washes==2,"old robe restored with cooldown, progress and currency");
                Check(Raw().Count==2 && Raw().All(t=>t.TryGetComp<CompCloudWardrobe>()==null) &&
                    Raw().Count(t=>t.TryGetComp<CompLegacyBrocade>().CompGetGizmosExtra().Any())==1,"fresh vs unmarked legacy fallback");
                var pending=Raw().Single(t=>t.TryGetComp<CompLegacyBrocade>().Pending);
                var pendingComp=pending.TryGetComp<CompLegacyBrocade>();
                var use=DefDatabase<RecipeDef>.GetNamed("YJZ_Make_JiuxiaoXianxu").MakeNewBill();
                Check(!use.IsFixedOrAllowedIngredient(pending) && pendingComp.CompGetGizmosExtra().Count()==2,"block unmarked old fabric until resolved");
                pendingComp.KeepMaterial();
                pendingComp.Recover();
                Check(!pendingComp.Pending && use.IsFixedOrAllowedIngredient(pending) && !pendingComp.CompGetGizmosExtra().Any()
                    && Folded().Count==1,"resolve material once, no later conversion");
                state.Shape(4,pawn);
                var robe=map.listerThings.ThingsOfDef(worn).Single().TryGetComp<CompCloudWardrobe>();
                Check(robe.focus==2345 && robe.ready==oldLock && robe.Cut==4 && Raw().Count==2,"restored equipment wearable");
                Check(!System.IO.File.ReadAllText(Report).Contains("INVALID "),"all haul jobs");
                robe.Shape(-1,pawn);
                GameDataSaveLoader.SaveGame("PracticeBrocade");
                Reload(87,"PracticeBrocade");return false;
            }
            c.RealmHediff.Severity=4;c.AddCultivation(1990,false);c.Energy=c.EnergyMax;
            foreach(string skill in new[]{YunjianziSkills.ShenjiSummon,YunjianziSkills.ShenjiGatling,YunjianziSkills.ShenjiGauss,YunjianziSkills.ShenjiLegendaryFirepower})Perk(skill);
            var chest=Place<Building_YunjianziInheritanceChest>("YJZ_InheritanceChest",7,-9);
            chest.BindTo(pawn);chest.Open();chest.Open();
            Check(Folded().Count==1 && Raw().Count==0,$"starter gives just one folded garment folded={Folded().Count} raw={Raw().Count} rewards={chest.RewardsCreated}");
            var original=Folded().Single().TryGetComp<CompCloudWardrobe>();
            Check(!RobeOffering.Permitted(folded) && !RobeOffering.Permitted(worn) && RobeOffering.Permitted(fresh),"only raw brocade can be offered");
            original.Shape(4,pawn);
            var r=map.listerThings.ThingsOfDef(worn).Single().TryGetComp<CompCloudWardrobe>();
            Check(r.Cut==4 && r.Remaining==0,"free first cut");
            r.seed=7654;r.focus=2345;r.washes=2;r.Active.xp=4800;r.Active.finePicks=1;oldLock=r.ready=Now+45000;
            r.Shape(-1,pawn);
            var foldedRobe=Folded().Single();
            var kept=foldedRobe.TryGetComp<CompCloudWardrobe>();
            kept.Shape(7,pawn);
            Check(!foldedRobe.Destroyed && kept.Cut==4 && kept.ready==oldLock && Raw().Count==0,"fold retains cooldown without material");
            var newCloth=Place<Thing>(fresh.defName,5,-8);
            Check(newCloth.TryGetComp<CompCloudWardrobe>()==null && !newCloth.TryGetComp<CompLegacyBrocade>().CompGetGizmosExtra().Any(),"material has no styles");
            newCloth.DeSpawn();
            foreach(var jade in map.listerThings.ThingsOfDef(ThingDefOf.Jade).ToList())jade.DeSpawn();
            var bench=Place<Building_WorkTable>("FabricationBench",0,6);
            var ta=Place<Building_WorkTable>("YJZ_Building_TalismanTable",-8,0);
            var forge=Place<Building_WorkTable>("YJZ_Building_TrueJadeForge",7,0);
            pawn.skills.GetSkill(SkillDefOf.Crafting).levelInt=20;
            pawn.skills.Notify_SkillDisablesChanged();
            var recipes=linkedCrafts.Select(id=>DefDatabase<RecipeDef>.GetNamed("YJZ_Make_"+id)).ToArray();
            var old=ThingMaker.MakeThing(fresh);
            var legacy=old.TryGetComp<CompLegacyBrocade>();
            Traverse.Create(legacy).Field<CompCloudWardrobe>("old").Value=new CompCloudWardrobe{parent=(ThingWithComps)old,seed=321};
            foreach(var recipe in recipes)
            {
                if(recipe.ProducedThingDef?.GetModExtension<YunjianziDaoArtifactExtension>() is { } art)
                {
                    c.ClearDaoChoices();
                    Perk(YunjianziSkills.Get(art.Art).Prerequisites.Single());
                    Perk(art.Art);
                }
                if(recipe.researchPrerequisite!=null)
                    Find.ResearchManager.FinishProject(recipe.researchPrerequisite,doCompletionDialog:false,null,doCompletionLetter:false);
                var table=new[]{forge,ta,bench}.First(t=>t.def.AllRecipes.Contains(recipe));
                Check(table.def.AllRecipes.Contains(recipe) && recipe.AvailableOnNow(table),"table "+recipe.defName+" "+table.def.defName);
                var giver=(WorkGiver_DoBill)DefDatabase<WorkGiverDef>.GetNamed(table==bench?"DoBillsFabricationBench":table==ta?"YJZ_DoBillsTalismanTable":"YJZ_TrueJadeForgeBill").Worker;
                var bill=(Bill_Production)recipe.MakeNewBill();
                table.BillStack.AddBill(bill);
                var inputs=new List<Thing>();
                Thing missing=null;
                foreach(var ingredient in recipe.ingredients)
                {
                    var d=ingredient.IsFixedIngredient?ingredient.FixedIngredient:ThingDefOf.Cloth;
                    int n=ingredient.CountRequiredOfFor(d,recipe,bill);
                    var t=Place<Thing>(d.defName,-7+inputs.Count,-6);
                    t.stackCount=n;t.SetForbidden(false,false);inputs.Add(t);
                    if(MaterialLinks.Linked(d))missing=t;
                    if(d==fresh)
                    {
                        missing=t;
                        Check(n==1 && !bill.IsFixedOrAllowedIngredient(old) && !bill.IsFixedOrAllowedIngredient(foldedRobe) &&
                            !bill.IsFixedOrAllowedIngredient(c.WornRobe.parent) && bill.IsFixedOrAllowedIngredient(t),"fresh only "+recipe);
                    }
                    if(!ingredient.IsFixedIngredient)Check(!ingredient.filter.Allows(fresh) && n==40,"ordinary textiles distinct");
                    if(!bill.IsFixedOrAllowedIngredient(t))throw new Exception("input rejected "+d+" for "+recipe);
                }
                Note("INPUT "+recipe.defName+" "+string.Join(" ",inputs.Select(t=>t.def.defName+"="+t.stackCount)));
                Check(missing!=null && MaterialLinks.Tip(c,bill).Contains(missing.def.label),"linked bill tip");
                if(inputs.Any(t=>t.def==fresh))missing=inputs.Single(t=>t.def==fresh);
                var missingCell=missing.Position;missing.DeSpawn();
                var blocked=giver.JobOnThing(pawn,table,false);
                Check(blocked==null,"withheld "+missing.def.defName);
                GenSpawn.Spawn(missing,missingCell,map);missing.SetForbidden(false,false);bill.nextTickToSearchForIngredients=0;
                var assigned=giver.JobOnThing(pawn,table,false);
                bool ok=assigned?.bill==bill && assigned.targetQueueB.Count==inputs.Count &&
                    assigned.targetQueueB.Select((t,i)=>inputs.Contains(t.Thing) && assigned.countQueue[i]==t.Thing.stackCount).All(x=>x);
                Note((ok ? "PASS " : "INVALID ")+
                    "actual haul "+recipe.defName+" "+assigned+(assigned==null?" "+JobFailReason.Reason:ok?"":" "+string.Join(" ",assigned.targetQueueB.Select((a,i)=>a.Thing+"="+assigned.countQueue[i]))));
                var product=GenRecipe.MakeRecipeProducts(recipe,pawn,inputs,inputs[0],table).Single();
                Check(product.def==recipe.ProducedThingDef && product.stackCount==1,"output "+product.def.defName);
                foreach(var part in inputs)part.Destroy();
                product.Destroy();table.BillStack.Delete(bill);
            }
            old.Destroy();GenSpawn.Spawn(newCloth,Cell(5,-8),map);
            Check(Folded().Count==1 && Raw().Count==1,"no garment used");
            var plain=Place<Thing>(fresh.defName,-4,9);
            const string save="PracticeBrocade";
            GameDataSaveLoader.SaveGame(save);
            var file=GenFilePaths.FilePathForSavedGame(save);
            var xml=new XmlDocument{PreserveWhitespace=true};xml.Load(file);
            var undo=xml.SelectSingleNode("//def[text()='YJZ_Item_FoldedCloudRobe']");
            undo.InnerText=fresh.defName;
            var marker=xml.SelectSingleNode("//id[text()='"+plain.ThingID+"']/../yjzBrocadeMaterial");
            marker.ParentNode.RemoveChild(marker);
            xml.Save(file);
            Reload(86,save);return false;
        }
    }
}
