using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static Window_YunjianziCultivationTree coreBook;
        static void ShowCoreTree()
        {
            coreBook=new Window_YunjianziCultivationTree(c);
            AccessTools.Field(coreBook.GetType(),"selectedBranch").SetValue(coreBook,2);
            Find.WindowStack.Add(coreBook);
        }

        static bool CoreTreeAudit()
        {
            const string advance=YunjianziSkills.ShenjiAdvancement;
            var n=YunjianziSkills.Get(advance);
            RecipeDef R(string id)=>DefDatabase<RecipeDef>.GetNamed("YJZ_"+id);
            void UpgradeRealm(int level){WardRealm(level);c.AddCultivation(c.Missing,false);c.Energy=c.EnergyMax;}
            if(phase==4101)
            {
                Check(c.HasLearned(advance) && c.Realm==4,"studied progression persists");
                Reload(4102);return false;
            }
            if(phase==4102)
            {
                UpgradeRealm(4);
                Perk(YunjianziSkills.ShenjiSummon);
                Perk(YunjianziSkills.ShenjiGatling);Perk(YunjianziSkills.ShenjiGauss);
                Perk(YunjianziSkills.ShenjiLegendaryFirepower);
                Check(!c.HasLearned(advance),"firepower no longer teaches frames");
                Save(4103,"PracticeCoreNew");return false;
            }
            if(phase==4103)
            {
                Check(!c.HasLearned(advance),"new save never grants progression through weapon nodes");
                // Simulate the absent, default-false field of a pre-split save.
                AccessTools.Field(c.GetType(),"separateShenjiAdvancement").SetValue(c,false);
                Save(4104,"PracticeCoreLegacy");return false;
            }
            if(phase==4104 || phase==4105)
            {
                Check(c.HasLearned(advance) && c.HasLearned(YunjianziSkills.ShenjiLegendaryFirepower),"preserve legacy unlocks");
                Check(((System.Collections.Generic.List<string>)AccessTools.Field(c.GetType(),"learnedSkills").GetValue(c)).Count(x=>x==advance)==1,"conversion once");
                if(phase==4104){Save(4105,"PracticeCoreMigrated");return false;}
                return true;
            }
            if(frame==2)
            {
                UpgradeRealm(2);Perk(YunjianziSkills.ShenjiSummon);
                Check(c.SkillLockReason(n)!=null,"foundation cannot learn");
                var forge=Place<Building_WorkTable>("YJZ_Building_TrueJadeForge",8,-4);
                var gest=Place<Building_MechGestator>("Milian_Gestator",-9,-4);
                void Access(bool mid,bool top)
                {
                    foreach(var suffix in new[]{"Lingwei","Tianjiang"})
                    {
                        bool expected=suffix=="Lingwei"?mid:top;
                        var upgrade=R("UpgradeCore_"+suffix);var grow=R("Gestate_"+suffix);
                        Check(forge.def.AllRecipes.Contains(upgrade) && gest.def.AllRecipes.Contains(grow),"recipes installed "+suffix);
                        Check(upgrade.AvailableOnNow(forge)==expected && grow.AvailableOnNow(gest)==expected,"core and body "+suffix+" enabled="+expected);
                        if(!expected)Check(grow.Worker.AvailableReport(gest).Reason.Contains("神机进阶"),"lock names actual skill");
                    }
                }
                Check(R("Gestate_Qingyu").AvailableOnNow(gest),"basic unaffected");
                Access(false,false);UpgradeRealm(3);Access(false,false);
                int previous=c.LearnedSkillCountAtRealm(3);
                c.RequestSkill(n,false);
                Check(c.HasSkill(advance)&&c.LearnedSkillCountAtRealm(3)==previous+1,"learn once at Zifu");
                Access(true,false);
                Check(!R("Make_Shenji_Gauss").AvailableOnNow(forge),"gauss stays independent");
                ShowCoreTree();
            }
            if(frame==18)ScreenshotTaker.TakeNonSteamShot("core-zifu");
            if(frame==26)
            {
                int before=c.LearnedSkillCountAtRealm(4);UpgradeRealm(4);
                var forge=map.listerThings.ThingsOfDef(Def("YJZ_Building_TrueJadeForge")).First();
                var gest=map.listerThings.ThingsOfDef(Def("Milian_Gestator")).First();
                Check(R("UpgradeCore_Tianjiang").AvailableOnNow(forge)&&R("Gestate_Tianjiang").AvailableOnNow(gest)&&
                    !R("Make_Shenji_Legendary").AvailableOnNow(forge)&&before==c.LearnedSkillCountAtRealm(4),"automatic Jindan tier, no additional purchase");
            }
            if(frame==38)ScreenshotTaker.TakeNonSteamShot("core-jindan");
            if(frame==48){coreBook.Close();Save(4101,"PracticeCoreStudied");}
            return false;
        }
    }
}