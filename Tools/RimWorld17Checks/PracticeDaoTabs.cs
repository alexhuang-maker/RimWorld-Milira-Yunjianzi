using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static Window_YunjianziCultivationTree daoBook;

        static bool DaoTabsAudit()
        {
            void AssertTabs(int open,params int[] order)
            {
                int n=daoBook.ArrangeTabs();
                var ids=Traverse.Create(daoBook).Field<int[]>("tabOrder").Value;
                Check(n==open && ids.SequenceEqual(order),"available tabs "+n+" order "+string.Join(",",ids));
            }
            if(frame==2)
            {
                WardRealm(3);c.AddCultivation(c.Missing,false);c.Energy=c.EnergyMax;
                daoBook=new Window_YunjianziCultivationTree(c);
                AssertTabs(8,0,2,3,1,4,5,6,7);
                Perk(YunjianziSkills.WindSign);
                Traverse.Create(daoBook).Field<int>("selectedBranch").Value=1;
                AssertTabs(4,0,2,3,7,1,4,5,6);
                Check(Traverse.Create(daoBook).Field<int>("selectedBranch").Value==7,"lost tab focus moves to current path");
                Find.WindowStack.Add(daoBook);
            }
            if(frame==12 || frame==29 || frame==47 || frame==64)Messages.Clear();
            if(frame==14)ScreenshotTaker.TakeNonSteamShot("dao-slots-single");
            if(frame==21)
            {
                WardRealm(4);c.AddCultivation(c.Missing,false);c.Energy=c.EnergyMax;
                AssertTabs(8,0,2,3,7,1,4,5,6);
            }
            if(frame==31)ScreenshotTaker.TakeNonSteamShot("dao-slots-open");
            if(frame==39)
            {
                Perk(YunjianziSkills.Tread);
                Traverse.Create(daoBook).Field<int>("selectedBranch").Value=6;
                AssertTabs(5,0,2,3,7,6,1,4,5);
            }
            if(frame==49)ScreenshotTaker.TakeNonSteamShot("dao-slots-full");
            if(frame==56)
            {
                c.ClearDaoChoices();
                AssertTabs(8,0,2,3,1,4,5,6,7);
            }
            if(frame==66)ScreenshotTaker.TakeNonSteamShot("dao-slots-reset");
            if(frame<73)return false;
            daoBook.Close();daoBook=null;
            if(GenCommandLine.CommandLineArgPassed("YJZDaoArtifactAudit")){Reload(4300);return false;}
            return true;
        }
    }
}
