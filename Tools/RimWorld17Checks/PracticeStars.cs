using System;
using System.Linq;
using System.IO;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal sealed partial class CloudStarWindow
    {
        internal void Preview(int step)
        {
            selected=step==81?1:8;
            Go(step==81?Pane.Catalog:step==83?Pane.Stars:Pane.Kindred);
        }
    }
    internal static partial class PracticeRuntime
    {
        static int applicant,baseSocial,baselineEmpire,initialBalance,originalRelic;
        static string OtherGoodwill()=>string.Join(",",Find.FactionManager.AllFactionsListForReading
            .Where(x=>!x.IsPlayer&&!x.Hidden).OrderBy(x=>x.loadID).Select(x=>x.loadID+"="+x.PlayerGoodwill));
        static string goodwill;
        static bool PalaceAudit()
        {
            void Step(int next){phase=next;frame=0;}
            void Save(string name,int next){GameDataSaveLoader.SaveGame(name);Reload(next,name);}
            void Capture(string name)=>ScreenCapture.CaptureScreenshot(Path.Combine(Folder,name+".png"));
            var f=CloudFaith.Instance;
            if(phase==0)
            {
                Setup();
                foreach(var win in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList())Find.WindowStack.TryRemove(win,false);
                WardRealm(3);
                var crane=Place<Building>(ListeningRoomDefs.YJZ_Decor_Crane.defName,5,5);
                Check(f.Found(crane,pawn,CloudFaith.Draft(pawn),"云中道") && f.Active,"founded");
                f.OpenSky();
                Check(f.Capacity==3 && f.Placed==0 && f.faith==0 && !f.Build(f.sky[0],Palace.Heart),"empty sky and no unpaid build");
                baselineEmpire=Faction.OfEmpire?.PlayerGoodwill??0;
                goodwill=OtherGoodwill();
                f.CheckRescue();
                Check(f.rescue!=null&&f.request==null&&f.rescue.description.ToString().StartsWith("{推荐接取！}")&&
                    f.rescue.TicksUntilExpiry==-1 && f.rescue.State==QuestState.NotYetAccepted,"independent raw quest, non-expiring prefix");
                var s=f.rescue.GetFirstPartOfType<QuestPart_CloudShelter>();
                Check(CloudFaith.Maid(s.maid)&&s.Hyperlinks.Any()&&!s.maid.Spawned&&s.guards.Count==0,
                    "world maid "+s.maid.story.Adulthood.defName);
                applicant=s.maid.thingIDNumber;
                baseSocial=s.maid.skills.GetSkill(SkillDefOf.Social).levelInt;
                At(Now+60*GenDate.TicksPerDay);
                f.rescue.QuestTick();
                f.CheckRescue();
                Check(f.rescue.State==QuestState.NotYetAccepted&&s.pursuit<0&&f.faith==0&&f.Daily==0&&
                    !s.maid.Spawned&&s.maid.thingIDNumber==applicant,"60 days pending, no income, expiry or guards");
                f.CheckRequests();
                Check(f.HasRequest&&f.request!=f.rescue,"town invitation concurrent");
                Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Quests);
                ((MainTabWindow_Quests)MainButtonDefOf.Quests.TabWindow).Select(f.rescue);
                Step(1);return false;
            }
            if(phase==1)
            {
                Capture("shelter");
                Save("Pending",2);return false;
            }
            if(phase==90||phase==91)
            {
                Check(f.Active&&f.ideo.name=="鹤鸣道"&&f.Teacher!=null&&f.missions.Count==1&&f.remainder==6&&
                    f.missions[0].Member.equipment.Primary!=null&&!f.rescuePaid&&!f.rescueOffered&&
                    f.faith==77&&f.stored==0&&f.kin.Count==0&&f.offering<0,"P3 sample retains roles, envoy, incumbent balance and fractions");
                f.OpenSky();
                Check(f.Placed==0&&f.sky.Count==3&&f.ledger.Count==0&&f.faith==77,"P3 sample opens without grant or charge");
                if(phase==90){Save("MigratedP3",91);return false;}
                return true;
            }
            Bind();
            var altar=map.listerThings.ThingsOfDef(ListeningRoomDefs.YJZ_Decor_Crane).First();
            var part=f.rescue.GetFirstPartOfType<QuestPart_CloudShelter>();
            var maid=part.maid;
            if(phase==2)
            {
                Check(maid.thingIDNumber==applicant&&f.HasRequest&&part.CanAccept().Accepted,"pending reload and preview");
                part.Decline();f.CheckRescue();
                Check(f.rescue.Historical&&!f.rescuePaid&&f.faith==0&&OtherGoodwill()==goodwill,"decline and no re-roll");
                Reload(3,"Pending");return false;
            }
            if(phase==3||phase==4)
            {
                f.rescue.Accept(null);
                Check(maid.Spawned&&maid.thingIDNumber==applicant&&maid.IsFreeNonSlaveColonist&&
                    part.pursuit==Now+10000&&part.guards.Count==0&&OtherGoodwill()==goodwill,"same applicant joins first");
                if(phase==3)
                {
                    maid.Kill(null);
                    f.CheckRescue();
                    Check(f.rescue.State==QuestState.EndedFailed&&f.faith==0&&!f.rescuePaid&&OtherGoodwill()==goodwill,"death denies gift");
                    Reload(4,"Pending");return false;
                }
                Save("Accepted",5);return false;
            }
            if(phase==5)
            {
                At(part.pursuit-1);part.Check();Check(!part.deployed,"no early chase");
                At(part.pursuit);part.Check();
                Check(part.guards.Count==2&&part.guards.All(p=>p.Faction!=Faction.OfEmpire&&p.Spawned&&p.HostileTo(Faction.OfPlayer))&&
                    OtherGoodwill()==goodwill,"private fighters with independent hostility");
                Save("Chase",6);return false;
            }
            if(phase==6)
            {
                Check(part.guards.Count==2&&part.deployed&&part.guards.All(p=>p.Spawned),"pursuit persists");
                foreach(var p in part.guards.ToList())p.Kill(null);
                part.Check();part.Check();f.CheckRescue();
                var social=maid.skills.GetSkill(SkillDefOf.Social);
                Check(f.rescue.State==QuestState.EndedSuccess&&maid.thingIDNumber==applicant&&
                    f.Devout(maid)&&social.passion==Passion.Major&&social.levelInt==baseSocial+7&&f.faith==60&&
                    f.rescuePaid&&OtherGoodwill()==goodwill&&(Faction.OfEmpire?.PlayerGoodwill??0)==baselineEmpire,
                    "original person, exact +7, Major, devout, 60 once, goodwill unchanged");
                Check(f.AwayBlock(maid,altar)==null,"new believer eligible: "+f.AwayBlock(maid,altar));
                Save("Rewarded",7);return false;
            }
            if(phase==7)
            {
                f.CheckRescue();
                Check(f.rescuePaid&&f.faith==60&&maid.thingIDNumber==applicant&&f.Devout(maid),"reward never repeated after reload");
                TestPalaces(f,altar,maid);
                Messages.Clear();
                Find.WindowStack.Add(new CloudStarWindow(altar));
                Step(8);return false;
            }
            if(phase==8)
            {
                Check(Find.WindowStack.WindowOfType<CloudStarWindow>()!=null,"in-game sky visible");
                Capture("stars");Step(81);return false;
            }
            if(phase==81||phase==83||phase==85)
            {
                Find.WindowStack.WindowOfType<CloudStarWindow>().Preview(phase);
                Step(phase+1);return false;
            }
            if(phase==82||phase==84||phase==86)
            {
                Capture(phase==82?"catalog":phase==84?"offering":"followers");Step(phase+1);return false;
            }
            if(phase==87)
            {
                Find.WindowStack.WindowOfType<CloudStarWindow>().Close();
                initialBalance=f.faith;
                Save("StarGrid",9);return false;
            }
            Check(f.Placed==9 && f.faith==initialBalance && f.Level(Palace.Heart)==3 && f.ordinary==2000 && f.PersonalLimit==15 && f.TripDays==5 &&
                f.Offering?.thingIDNumber==originalRelic && f.stored==0&&f.Devout(maid)&&f.ledger.Count>0&&
                Math.Abs(f.sky[1].x-.535f)<.001f,"9 seats, balance, disciples, population, offering, positions restored");
            var relic=f.Offering;
            pawn.apparel.Remove(relic);
            Check(f.offering==-1 && CloudFaith.Bless(pawn,"water")==0,"removal clears original binding");
            if(File.Exists(Path.Combine(Folder,"Saves","P3Faith.rws")))
            {
                Reload(90,"P3Faith");return false;
            }
            return true;
        }

        static void TestPalaces(CloudFaith f,Thing altar,Pawn maid)
        {
            bool Build(int i,Palace id)=>f.Build(f.sky[i],id);
            void Rank(int i,int n=3){while(f.sky[i].level<n)Check(f.Improve(f.sky[i]),"upgrade "+f.sky[i].id);}
            bool Spell(Palace id,Pawn target=null){f.starsReady=Now;return f.Cast(id,altar,target);}
            Check(f.PersonalLimit==1&&f.DevoutCount==1&&f.TripDays==8&&f.OrdinaryLimit==0,"one initial disciple, eight-day cycle");
            Check(!StarRule.All.Any(t=>t.Id is Palace.Moon or Palace.Reservoir or Palace.Post or Palace.Freight)&&
                StarRule.All.Length==17,"retired palaces absent");
            Check(!Build(0,Palace.Hasten)&&Build(0,Palace.Heart)&&!Build(1,Palace.Heart)&&!Build(1,Palace.Lineage)&&
                Build(1,Palace.Companion)&&Build(2,Palace.Convert)&&f.faith==10,"starter 30+10+10 and stage gates");
            c.Energy=c.EnergyMax*.1f;
            Check(!f.TryRestore(c)&&f.faith==10,"exactly 10 percent never fires");
            c.Energy=c.EnergyMax*.09f;
            Check(f.TryRestore(c)&&f.faith==0&&Math.Abs(c.Energy-c.EnergyMax*.59f)<.001f&&!f.TryRestore(c),"9 percent becomes 59 exactly once");
            c.Energy=0;f.faith=9;
            Check(!f.TryRestore(c)&&f.faith==9&&c.Energy==0,"no partial payment");
            f.faith=10;c.CompTick();
            Check(f.faith==0&&c.Energy>=c.EnergyMax*.5f&&c.Energy<c.EnergyMax*.52f,"automatic emergency restore in live pawn tick");
            f.faith=3000;
            Check(f.PersonalLimit==5&&f.Improve(f.sky[1])&&f.PersonalLimit==10&&f.Improve(f.sky[1])&&f.PersonalLimit==15,"5 10 15 capacity");
            int balance=f.faith;
            var captive=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPirates);
            GenSpawn.Spawn(captive,Cell(4,3),map);
            captive.guest.SetGuestStatus(Faction.OfPlayer,GuestStatus.Prisoner);
            captive.guest.Recruitable=false;captive.guest.resistance=7.5f;
            balance=f.faith;
            Check(!Spell(Palace.Convert,maid)&&f.faith==balance&&Spell(Palace.Convert,captive)&&
                !captive.guest.Recruitable&&captive.IsPrisonerOfColony&&captive.guest.resistance==7.5f&&
                captive.Ideo==f.ideo&&Math.Abs(captive.ideo.Certainty-.5f)<.001f,"conversion preserves prisoner status, failed cast free");
            Check(Build(2,Palace.Sermon)&&Spell(Palace.Sermon)&&Math.Abs(captive.ideo.Certainty-.7f)<.001f,"faith points");
            f.teachReady=Now+50000;
            Check(Build(2,Palace.Echo)&&Spell(Palace.Echo)&&f.teachReady==Now,"repeat sermon");
            var cut=maid.health.AddHediff(HediffDefOf.Cut,maid.RaceProps.body.corePart);cut.Severity=15;
            Check(Build(2,Palace.Aid)&&Spell(Palace.Aid)&&Math.Abs(cut.Severity-3)<.01f,"targeted first aid");
            maid.health.RemoveHediff(cut);
            balance=f.faith;
            Check(f.HallBlock(pawn)!=null&&!f.CanPay(pawn,false)&&!c.CompleteBreakthrough(3)&&
                f.Improve(f.sky[0])&&f.faith==balance-30&&f.Level(Palace.Heart)==2&&f.Capacity==3&&
                f.CanPay(pawn,false)&&!f.Improve(f.sky[0]),"rank two before golden core, no extra seats or early rank three");
            WardRealm(4);f.OpenSky();
            Check(f.sky.Count==6&&f.sky[0].level==2&&f.PriceFor(f.sky[3],Palace.Hasten)==20&&
                Build(2,Palace.Lineage)&&Build(3,Palace.Hasten)&&Build(4,Palace.Sermon)&&Build(5,Palace.Road)&&
                f.TripDays==7&&f.OrdinaryLimit==1000,"seven-day settlement, thousand followers");
            int pawns=map.mapPawns.AllPawnsSpawned.Count;
            for(int i=0;i<19;i++)f.ReceiveDaily();
            Check(f.ordinary==95&&f.OrdinaryDaily==0,"under one hundred");
            f.ReceiveDaily();
            Check(f.ordinary==100&&f.OrdinaryDaily==1&&f.Growth==5,"one per hundred, no recursive growth");
            Check(f.Dispatch(maid,altar,ThingDefOf.Steel,CloudDuty.Preach)&&f.Growth==5&&f.Daily==1,"away disciple still spreads without daily offering");
            var trip=f.missions.Single();
            Check(trip.due==Now+420000&&f.Improve(f.sky[3])&&trip.due==Now+360000&&f.TripDays==6&&
                f.Improve(f.sky[3])&&trip.due==Now+300000&&f.TripDays==5&&!Spell(Palace.Hasten),"passive 7 6 5 with one deadline");
            Check(Build(5,Palace.Voyage)&&Spell(Palace.Voyage)&&Build(5,Palace.Road),"voyage survives change");
            balance=f.faith;
            f.Deliver(trip);Check(f.faith==balance&&f.freight.Count==0,"no early payout");
            trip.due=Now;f.Deliver(trip);f.Deliver(trip);
            Check(f.faith==balance+20&&f.ordinary==100&&f.freight.First(x=>x.product==ThingDefOf.Steel).count==
                CloudHarvest.Yield(maid,ThingDefOf.Steel,4,CloudDuty.Gather),"only trip income, full goods");
            f.CheckShipments();
            Check(f.freight.Count==0&&f.reports.Count==0&&f.faith==balance+20&&f.Recall(trip,altar),"same tick shipment and one award");
            for(int i=0;i<182;i++)f.ReceiveDaily();
            Check(f.ordinary==1000&&f.OrdinaryDaily==10&&f.Growth==0,"first ordinary cap");
            Check(f.Improve(f.sky[2])&&f.OrdinaryLimit==2000&&!f.Improve(f.sky[2]),"only two ordinary tiers");
            for(int i=0;i<202;i++)f.ReceiveDaily();
            Check(f.ordinary==2000&&f.OrdinaryDaily==20&&map.mapPawns.AllPawnsSpawned.Count==pawns,"two thousand without pawn generation");
            balance=f.faith;
            Check(!f.CanPay(pawn,false)&&!c.CompleteBreakthrough(4)&&f.Improve(f.sky[0])&&f.faith==balance-150&&
                f.Level(Palace.Heart)==3&&f.Capacity==6&&f.CanPay(pawn,false),"rank three before spirit, no direct advancement");
            WardRealm(5);f.OpenSky();
            Check(f.Capacity==9&&f.PriceFor(f.sky[6],Palace.Home)==30&&Build(6,Palace.Home)&&Build(7,Palace.Home)&&
                !Build(8,Palace.Home)&&f.StarDaily(1)==1&&f.StarDaily(2)==2,"nine seats and per person limit");
            foreach(var id in new[]{Palace.Watch,Palace.Harmony,Palace.Mind,Palace.Rain,Palace.Balance,Palace.Treasure})
            {
                Check(Build(8,id),"placed "+id);
                Rank(8);
                if(id==Palace.Balance)Check(f.SpellPrice(Palace.Convert)==26,"balance discount");
                if(id==Palace.Rain)Check(f.RainPrice==12,"rain discount");
                if(id==Palace.Mind)Check(f.StudyPrice==7,"study discount");
            }
            c.ClearDaoChoices();c.LearnFixture(YunjianziSkills.Tread,YunjianziSkills.WindSign);
            var jade=(Apparel)ThingMaker.MakeThing(Def("YJZ_Apparel_WaterJade"));
            var bell=(Apparel)ThingMaker.MakeThing(Def("YJZ_Apparel_WindBell"));
            pawn.apparel.Wear(jade);pawn.apparel.Wear(bell);
            f.Offer(bell);
            Check(CloudFaith.Bless(pawn,"wind")==3&&CloudFaith.Bless(pawn,"water")==0,"only one artifact");
            f.Offer(jade);originalRelic=jade.thingIDNumber;
            Check(CloudFaith.Bless(pawn,"water")==3&&CloudFaith.Bless(pawn,"wind")==0,"original physical item");
            f.LayoutSky(2);
            Check(f.sky.Select(x=>(x.x,x.y)).Distinct().Count()==9,"all slots distinct after rearrangement");
            f.LayoutSky(0);f.sky[1].x=.535f;
            c.Energy=c.EnergyMax*.22f;
        }
    }
}
