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
            const string old="shenji.advancement", midSkill=YunjianziSkills.ShenjiGauss, topSkill=YunjianziSkills.ShenjiLegendaryFirepower;
            var n=YunjianziSkills.Get(midSkill);
            RecipeDef R(string id)=>DefDatabase<RecipeDef>.GetNamed("YJZ_"+id);
            void UpgradeRealm(int level){WardRealm(level);c.AddCultivation(c.Missing,false);c.Energy=c.EnergyMax;}
            var known=(System.Collections.Generic.List<string>)AccessTools.Field(c.GetType(),"learnedSkills").GetValue(c);
            if(phase==4101)
            {
                Check(c.HasLearned(midSkill) && c.HasLearned(topSkill) && c.Realm==4,"both tiers persist");
                Reload(4102);return false;
            }
            if(phase==4102)
            {
                UpgradeRealm(3);
                Perk(YunjianziSkills.ShenjiSummon);
                known.Add(old);
                Save(4103,"PracticeCoreLegacyZifu");return false;
            }
            if(phase==4103)
            {
                Check(!known.Contains(old) && c.HasLearned(midSkill) && c.HasLearned(YunjianziSkills.ShenjiGatling)
                    && !c.HasLearned(topSkill),"legacy Zifu gets first tier and prerequisite only");
                UpgradeRealm(4);
                Save(4104,"PracticeCoreToJindan");return false;
            }
            if(phase==4104)
            {
                Check(!c.HasLearned(topSkill),"Jindan and reload do not grant second tier");
                known.Add(old);
                Save(4105,"PracticeCoreLegacyJindan");return false;
            }
            if(phase==4105 || phase==4106)
            {
                Check(!known.Contains(old) && known.Count(x=>x==midSkill)==1 && known.Count(x=>x==topSkill)==1,
                    "legacy Jindan keeps both tiers once");
                if(phase==4105){Save(4106,"PracticeCoreMigrated");return false;}
                platform.DeSpawn();
                cushion.DeSpawn();
                Check(c.MissingPracticeSpot(false).label=="需蒲团或修行台","no meditation buildings");
                Check(c.MissingPracticeSpot(true).label=="需白玉修行台","no late retreat platform");
                return true;
            }
            if(frame==2)
            {
                UpgradeRealm(2);Perk(YunjianziSkills.ShenjiSummon);Perk(YunjianziSkills.ShenjiPairControl);
                Check(YunjianziSkills.Get(old)==null,"no separate upgrade node");
                Perk(YunjianziSkills.ShenjiGatling);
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
                        if(!expected)Check(grow.Worker.AvailableReport(gest).Reason.Contains(suffix=="Lingwei"?"日轮炼光":"天工曜世"),"lock names actual skill");
                    }
                }
                Check(R("Gestate_Qingyu").AvailableOnNow(gest),"basic unaffected");
                Access(false,false);UpgradeRealm(3);Access(false,false);
                int previous=c.LearnedSkillCountAtRealm(3);
                c.RequestSkill(n,false);
                Check(c.HasSkill(midSkill)&&c.LearnedSkillCountAtRealm(3)==previous+1,"learn once at Zifu");
                Access(true,false);
                Check(R("Make_Shenji_Gauss").AvailableOnNow(forge),"first tier includes gauss");
                Messages.Clear();
                ShowCoreTree();
            }
            if(frame==18)ScreenshotTaker.TakeNonSteamShot("core-zifu");
            if(frame==26)
            {
                int before=c.LearnedSkillCountAtRealm(4);UpgradeRealm(4);
                var forge=map.listerThings.ThingsOfDef(Def("YJZ_Building_TrueJadeForge")).First();
                var gest=map.listerThings.ThingsOfDef(Def("Milian_Gestator")).First();
                Check(!R("UpgradeCore_Tianjiang").AvailableOnNow(forge)&& !R("Gestate_Tianjiang").AvailableOnNow(gest)
                    && !R("Make_Shenji_Legendary").AvailableOnNow(forge),"Jindan alone does not unlock second tier");
                Perk(topSkill);
                Check(R("UpgradeCore_Tianjiang").AvailableOnNow(forge)&&R("Gestate_Tianjiang").AvailableOnNow(gest)
                    && R("Make_Shenji_Legendary").AvailableOnNow(forge)&&before+1==c.LearnedSkillCountAtRealm(4),"second tier and weapon for one skill");
                coreBook.Close();
                platform.SetForbidden(true,false);
                Messages.Clear();
                ShowCoreTree();
            }
            if(frame==38)ScreenshotTaker.TakeNonSteamShot("core-jindan");
            if(frame==48){coreBook.Close();platform.SetForbidden(false,false);Save(4101,"PracticeCoreStudied");}
            return false;
        }
    }
}
