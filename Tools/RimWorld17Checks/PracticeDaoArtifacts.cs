using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static int daoLegacyItem;
        static bool DaoArtifactAudit()
        {
            var paths=new[]{
                ("FireGourd", "fire",YunjianziSkills.EmberBody,YunjianziSkills.FireGourd),
                ("WishNecklace","holy",YunjianziSkills.Prayer,YunjianziSkills.Necklace),
                ("WaterJade","water",YunjianziSkills.Tread,YunjianziSkills.Jade),
                ("WindBell","wind",YunjianziSkills.WindSign,YunjianziSkills.WindBell),
                ("JiuxiaoXianxu","thunder",YunjianziSkills.ArrayCore,YunjianziSkills.JiuxiaoXianxu)};
            RecipeDef Recipe(string name)=>DefDatabase<RecipeDef>.GetNamed("YJZ_Make_"+name);
            void Wash()
            {
                var pill=ThingMaker.MakeThing(Def(AlchemyPillEffect.Daoyuan));
                pill.TryGetComp<AlchemyPillEffect>().DoEffect(pawn);
                Check(pill.Destroyed && !c.HasDaoChoice,"Daoyuan resets actual paths");
            }
            if(phase==4301)
            {
                var old=map.listerThings.ThingsOfDef(Recipe("JiuxiaoXianxu").ProducedThingDef);
                Check(old.Any(t=>t.thingIDNumber==daoLegacyItem) && !c.WearingJiuxiaoXianxu,"legacy unrelated item returned intact");
                Check(pawn.apparel.WornApparel.Any(a=>a.def==Recipe("CloudSwordArray").ProducedThingDef),"main path remains equipped on reload");
                if(GenCommandLine.CommandLineArgPassed("YJZSpiritAudit")){Reload(90);return false;}
                if(GenCommandLine.CommandLineArgPassed("YJZMaterialAudit")){Reload(85);return false;}
                return true;
            }
            WardRealm(4);c.AddCultivation(c.Missing,false);c.Energy=c.EnergyMax;
            pawn.skills.GetSkill(SkillDefOf.Crafting).levelInt=20;
            pawn.skills.Notify_SkillDisablesChanged();
            var human=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            GenSpawn.Spawn(human,Cell(12,8),map);
            var forge=Place<Building_WorkTable>("YJZ_Building_TrueJadeForge",7,0);
            var table=Place<Building_WorkTable>("YJZ_Building_TalismanTable",-8,0);
            var main=(Apparel)ThingMaker.MakeThing(Recipe("CloudSwordArray").ProducedThingDef);
            pawn.apparel.Wear(main,false);
            Check(main.Wearer==pawn && !YunjianziDaoArtifacts.IsSecondary(Recipe("SanyuanMiyi").ProducedThingDef),"both main artifacts exempt");
            Check(DefDatabase<ThingDef>.AllDefsListForReading.Count(YunjianziDaoArtifacts.IsSecondary)==paths.Length,"cover all secondary artifacts");
            var saved=new List<Apparel>();
            foreach(var (name,path,root,skill) in paths)
            {
                var r=Recipe(name);
                var bench=forge.def.AllRecipes.Contains(r)?forge:table;
                var item=(Apparel)ThingMaker.MakeThing(r.ProducedThingDef);
                saved.Add(item);
                Check(bench.def.AllRecipes.Contains(r) && !item.PawnCanWear(pawn) && !r.AvailableOnNow(bench),"unselected "+path);
                Perk(root);
                WardRealm(3);
                Check(!item.PawnCanWear(pawn) && !r.AvailableOnNow(bench) &&
                    !EquipmentUtility.CanEquip(item,pawn,out string low) && low.Contains("金丹"),"below Jindan "+path);
                WardRealm(4);
                Perk(skill);
                Find.ResearchManager.FinishProject(r.researchPrerequisite,doCompletionDialog:false,null,doCompletionLetter:false);
                Check(r.AvailableOnNow(bench) && item.PawnCanWear(pawn) && EquipmentUtility.CanEquip(item,pawn),"Jindan + actual path "+path);
                var bill=r.MakeNewBill();bench.BillStack.AddBill(bill);
                Check(bill.PawnRestriction==pawn && bill.PawnAllowedToStartAnew(pawn) && !item.PawnCanWear(human),"authorized wearer and maker "+path);
                bill.SetPawnRestriction(human);
                Check(!bill.PawnAllowedToStartAnew(human),"forged order blocked "+path);
                bill.SetPawnRestriction(pawn);
                pawn.apparel.Wear(item,false);
                Check(item.Wearer==pawn,"wear "+path);
                pawn.outfits.forcedHandler.SetForced(item,true);
                if(path=="fire")
                {
                    var power=bench.TryGetComp<CompPowerTrader>();if(power!=null)power.PowerOn=true;
                    int k=0;
                    foreach(var i in r.ingredients)
                    {
                        var d=i.FixedIngredient;
                        int remaining=i.CountRequiredOfFor(d,r,bill);
                        while(remaining>0)
                        {
                            var pile=Place<Thing>(d.defName,-4+k++,-4);
                            pile.stackCount=System.Math.Min(d.stackLimit,remaining);
                            pile.SetForbidden(false,false);
                            remaining-=pile.stackCount;
                        }
                    }
                    var giver=(WorkGiver_DoBill)DefDatabase<WorkGiverDef>.GetNamed("YJZ_DoBillsTalismanTable").Worker;
                    var job=giver.JobOnThing(pawn,bench,true);
                    Check(job?.bill==bill && pawn.jobs.TryTakeOrderedJob(job),"start actual artifact work order");
                    Find.TickManager.DoSingleTick();
                    Check(pawn.CurJob?.bill==bill,"order in progress");
                }
                Wash();
                if(path=="fire")
                {
                    for(int i=0;i<5;i++)Find.TickManager.DoSingleTick();
                    Check(pawn.CurJob?.bill!=bill,"active job stops when path is lost");
                }
                Check(item.Spawned && item.Wearer==null && main.Wearer==pawn && !item.PawnCanWear(pawn) &&
                    !EquipmentUtility.CanEquip(item,pawn,out string why) && why=="尚未被法宝认可！","forced item returned "+path);
                var menu=FloatMenuMakerMap.GetOptions(new List<Pawn>{pawn},item.DrawPos,out _);
                var denial=menu.FirstOrDefault(o=>o.Disabled && o.Label.Contains("尚未被法宝认可！") && o.Label.Contains(item.def.label));
                Check(denial!=null,"wear menu "+path+" "+(denial?.Label??string.Join(" | ",menu.Select(o=>o.Label))));
                Check(!r.AvailableOnNow(bench) && !bill.PawnAllowedToStartAnew(pawn) && r.researchPrerequisite.IsFinished &&
                    c.HasLearned(skill),"research retained but old bill blocked "+path);
                pawn.apparel.Wear(item,false);
                Check(item.Spawned && item.Wearer==null,"direct wear cannot bypass "+path);
                Perk(root);
                Check(item.PawnCanWear(pawn) && r.AvailableOnNow(bench) && bill.PawnAllowedToStartAnew(pawn),"pick path again "+path);
                WardRealm(3);
                Check(!item.PawnCanWear(pawn) && !r.AvailableOnNow(bench) && !bill.PawnAllowedToStartAnew(pawn),
                    "finished research cannot bypass realm "+path);
                WardRealm(4);
                bench.BillStack.Delete(bill);
                c.ClearDaoChoices();
            }
            WardRealm(5);
            Perk(YunjianziSkills.Tread);Perk(YunjianziSkills.WindSign);
            pawn.apparel.Wear(saved[2]);pawn.apparel.Wear(saved[3]);
            Check(saved[2].Wearer==pawn && saved[3].Wearer==pawn && !saved[1].PawnCanWear(pawn),"two active paths together");
            Wash();
            Check(saved[2].Spawned && saved[3].Spawned && main.Wearer==pawn,"both returned together");
            Perk(YunjianziSkills.ArrayCore);
            pawn.apparel.Wear(saved[4]);
            Check(c.WearingJiuxiaoXianxu,"valid thunder effect");
            daoLegacyItem=saved[4].thingIDNumber;
            // Reproduce a pre-gate save containing an artifact after a reset.
            HarmonyLib.Traverse.Create(c).Field<List<string>>("learnedSkills").Value.Remove(YunjianziSkills.ArrayCore);
            ChooseWards();
            Save(4301,"PracticeDaoArtifacts");return false;
        }
    }
}
