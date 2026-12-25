using System;
using System.IO;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        // -YJZPracticeAudit -YJZRetreatAudit. A pre-change save six hours into the
        // first cushion retreat may also be supplied as RetreatLegacy.rws.
        static bool RetreatAudit()
        {
            if(phase==0)
            {
                Setup();
                GameDataSaveLoader.SaveGame("RetreatStart");
            }
            else Bind();

            if(phase==3)
            {
                var job=pawn.CurJob;
                Check(job?.def==YJZDefOf.YJZ_Breakthrough && c.Realm==1,"legacy retreat restored");
                var driver=pawn.jobs.curDriver;
                float initial=(float)AccessTools.Field(driver.GetType(),"initialWork").GetValue(driver);
                float left=(float)AccessTools.Field(driver.GetType(),"workLeft").GetValue(driver);
                // A few game ticks can run before Root_Play.Update pauses after loading.
                int sinceLoad=(int)AccessTools.Field(driver.GetType(),"elapsedTicks").GetValue(driver)-15000;
                Check(initial==60000 && sinceLoad>=0 && left+2*sinceLoad==45000,
                    $"legacy progress preserved {left}/{initial} after {sinceLoad} ticks");
                int begin=Now;
                // The job may immediately return to the pool on promotion.
                while(c.Realm==1 && pawn.jobs.curDriver==driver && Now-begin<=22500)
                {
                    At(Now+1);
                    driver.DriverTick();
                }
                Check(c.Realm==2 && Now-begin+sinceLoad==22500,$"legacy remaining time {Now-begin+sinceLoad} ticks");
                return true;
            }

            if(phase==2)Flags();
            foreach(int realm in new[]{1,2,3,4})
            {
                var building=phase==0 && realm<3 ? cushion : platform;
                var seat=building.TryGetComp<CompYunjianziMeditationSeat>();
                c.AddCultivation(c.Missing,false);
                Check(c.Realm==realm && c.CanBreakthrough && seat.LinkedBannerCount==(phase==2?4:0),"ready "+realm);
                float hours=(12 << (realm-1))/(building==cushion ? 1f : phase==2 ? 2.5f : 1.5f);
                Check(Math.Abs(c.RetreatHours(seat)-hours)<.001f,$"estimate realm={realm} hours={hours}");
                int begin=Now;
                Retreat(building);
                int ticks=(int)Math.Round(hours*GenDate.TicksPerHour);
                Check(Now-begin==ticks,$"timing route={phase} realm={realm} expected={ticks} measured={Now-begin}");
            }
            Check(!c.CanBreakthrough && c.Realm==5,"stops at Huashen");
            if(phase<2) { Reload(phase+1,"RetreatStart"); return false; }
            if(!File.Exists(Path.Combine(Folder,"Saves","RetreatLegacy.rws")))return true;
            Reload(3,"RetreatLegacy");
            return false;
        }
    }
}
