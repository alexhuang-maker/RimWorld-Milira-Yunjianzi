using System;
using System.IO;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static CloudFaithWindow faithBook;
        static int awayId, guideId, lastDue, weaponId;
        static void CheckDoctrine(Ideo culture)
        {
            Check(culture.HasMeme(CloudFaith.Mercy) && culture.HasMeme(CloudFaith.Sword) &&
                culture.memes.Count==3 && culture.iconDef.defName=="YJZ_CloudSeal","two exclusive memes and crane crest");
            Check(new[]{"Charity_Essential","Corpses_Ugly","ChildLabor_Disapproved","Slavery_Abhorrent",
                "OrganUse_HorribleNoSell","DrugUse_MedicalOnly","Cannibalism_Abhorrent","Execution_HorribleIfInnocent",
                "HAR_AlienSlavery_Abhorrent","HAR_AlienRaces_Respected","HAR_EatingAliens_Abhorrent",
                "YJZ_PreceptMercy","YJZ_PreceptSword"}.All(id=>culture.HasPrecept(DefDatabase<PreceptDef>.GetNamed(id))),
                "mandatory charity, ordinary corpse rule, strict precepts");
            Check(new[]{"Purple","Golden","Spirit"}.All(id=>culture.IsVeneratedAnimal(Def("YJZ_SkyWyvern_Race_"+id))),
                "all three qilin stages venerated");
            var relics=culture.PreceptsListForReading.OfType<Precept_Relic>().ToArray();
            Check(relics.All(r=>!r.CanGenerateRelic || r.TryGetLostByReformingWarning(out _)), "no new relic hunts");
            Check(CloudFaith.Mercy.label=="人间烟火" && CloudFaith.Sword.label=="天工开物","two signed doctrine names");
        }
        static void Prices(CloudFaith f)
        {
            var original=f.faith;
            f.OpenSky();
            f.faith=30;
            Check(!f.CanPay(pawn,false)&&f.Build(f.sky[0],Palace.Heart)&&f.faith==0&&f.Level(Palace.Heart)==1,
                "new hall is rank one");
            foreach(int realm in new[]{3,4})
            {
                WardRealm(realm);f.OpenSky();
                int fee=realm==3?30:150,protect=realm==3?20:60;
                int plain=JobDriver_YunjianziBreakthrough.OrderCode(realm,false,false);
                int guard=JobDriver_YunjianziBreakthrough.OrderCode(realm,false,true);
                f.faith=1000;
                Check(!f.CanPay(pawn,false)&&!JobDriver_YunjianziBreakthrough.Entry(pawn,plain,realm,out _,out _,out _)&&f.faith==1000,
                    "funds cannot bypass hall requirement "+realm);
                f.faith=fee-1;
                Check(!f.Improve(f.sky[0])&&f.faith==fee-1,"insufficient upgrade fee");
                f.faith++;
                Check(f.Improve(f.sky[0])&&f.faith==0&&f.Level(Palace.Heart)==realm-1&&f.Capacity==3*(realm-2),
                    "manual hall payment "+fee);
                Check(JobDriver_YunjianziBreakthrough.Entry(pawn,plain,realm,out int paid,out _,out _)&&paid==0&&f.faith==0,
                    "ordinary entry at zero balance");
                f.faith=protect-1;
                Check(!JobDriver_YunjianziBreakthrough.Entry(pawn,guard,realm,out _,out _,out _)&&f.faith==protect-1,
                    "guard rechecks funds on arrival");
                f.faith++;
                Check(JobDriver_YunjianziBreakthrough.Entry(pawn,guard,realm,out paid,out _,out _)&&paid==protect&&f.faith==0,
                    "guard-only charge "+protect);
                Check(!JobDriver_YunjianziBreakthrough.Entry(pawn,1,realm,out _,out _,out _),"stale unpaid quote rejected");
            }
            f.sky.Clear();
            f.faith=original;WardRealm(3);
        }
        static bool FaithAudit()
        {
            var f = CloudFaith.Instance;
            void Next() { phase++;frame=0; }
            void Capture(string filename) => ScreenCapture.CaptureScreenshot(Path.Combine(Folder,filename+".png"));
            var crane = ListeningRoomDefs.YJZ_Decor_Crane;
            if (phase == 0)
            {
                Setup();
                if(!File.Exists(Path.Combine(Folder,"Saves","PracticeStart.rws")))
                    GameDataSaveLoader.SaveGame("PracticeStart");
                foreach(var win in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList())Find.WindowStack.TryRemove(win,false);
                Check(!JadeConstruction.Check(crane).Accepted && !GenConstruct.CanPlaceBlueprintAt(crane,Cell(5,5),Rot4.North,map).Accepted,"crane pre-purple gate");
                c.RealmHediff.Severity=3;
                Check(JadeConstruction.Check(crane).Accepted && GenConstruct.CanPlaceBlueprintAt(crane,Cell(5,5),Rot4.North,map).Accepted,"purple unlock");
                var altar=Place<Building>(crane.defName,5,5);
                Note("Founding: "+CloudFaith.FoundingBlock(altar)+" classic="+Find.IdeoManager.classicMode+" home="+map.IsPlayerHome);
                Check(altar.TryGetComp<CompCloudFaith>().CompGetGizmosExtra().Single().Disabled==false,"founding command");
                Find.CameraDriver.SetRootPosAndSize(altar.DrawPos,9);
                Find.WindowStack.Add(faithBook = new CloudFaithWindow(altar));
                Next();return false;
            }
            if (phase == 1)
            {
                Capture("details");
                var draft=CloudFaith.Draft(pawn);
                CheckDoctrine(draft);
                Find.WindowStack.Add(new CloudFaithWindow.FaithDetails(draft));
                phase=50; frame=0; return false;
            }
            if (phase==50)
            {
                Capture("founding");
                Find.WindowStack.Windows.OfType<CloudFaithWindow.FaithDetails>().Single().Close();
                phase=2;frame=0;return false;
            }
            if (phase == 2)
            {
                var altar=map.listerThings.ThingsOfDef(crane).First();
                var guide=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
                var agent=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
                GenSpawn.Spawn(guide,Cell(2,2),map);
                GenSpawn.Spawn(agent,Cell(3,2),map);
                var previous=agent.Ideo;
                var oldLeader=CloudFaith.Role(previous,true);
                if(oldLeader!=null && oldLeader.RequirementsMet(agent)) oldLeader.Assign(agent,false);
                var draft=CloudFaith.Draft(pawn);
                CheckDoctrine(draft);
                float Stat(string id)=>agent.GetStatValue(DefDatabase<StatDef>.GetNamed(id));
                float incoming=Stat("IncomingDamageFactor"),healing=Stat("InjuryHealingFactor");
                var dealer=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,
                    forceGenerateNewPawn:true,validatorPreGear:p=>!p.skills.GetSkill(SkillDefOf.Social).TotallyDisabled,
                    developmentalStages:DevelopmentalStage.Adult));
                GenSpawn.Spawn(dealer,Cell(8,4),map);
                float Benefit()=>dealer.GetStatValue(StatDefOf.TradePriceImprovement);
                var lot=ThingMaker.MakeThing(ThingDefOf.Steel);
                float Price()=>TradeUtility.GetPricePlayerSell(lot,1f,1f,Benefit(),0,0,0);
                var social=dealer.skills.GetSkill(SkillDefOf.Social);
                social.Level=6;
                float oldPrice=Price(),oldBenefit=Benefit();
                Check(f.Found(altar,pawn,draft,"鹤鸣道") && f.Active && Faction.OfPlayer.leader==pawn &&
                    draft.GetRole(pawn).def.leaderRole && agent.Ideo==previous && (draft.foundation as IdeoFoundation_Deity).DeitiesListForReading.Single().name=="云间子","actual culture, god, leader, no mass conversion");
                Check(oldLeader?.ChosenPawnValue==null && !f.Found(altar,pawn,draft,"重试") && !f.Dispatch(agent,altar,ThingDefOf.Steel,CloudDuty.Gather),"old leader released, no duplicate creation or nonbeliever dispatch");
                Prices(f);
                dealer.ideo.SetIdeo(draft);
                Note($"TRADE {oldBenefit}->{Benefit()} price={oldPrice}->{Price()}");
                Check(Math.Abs(Benefit()-Math.Min(.395f,oldBenefit+.10f))<.0001f && Price()>oldPrice,"negotiator gains 10 percentage points");
                social.Level=20;
                Check(Benefit()<=.39501f,"vanilla price cap");
                dealer.DeSpawn();
                lot.Destroy();
                var spring=Place<Building>("YJZ_Building_SpiritConvergencePool",3,7);
                spring.TryGetComp<CompPowerPlant>().UpdateDesiredPowerOutput();
                var pool=spring.TryGetComp<CompJadeSpring>();
                pool.reserve=1200;
                Check(pool.Online && !SpringBelief.Cast(pool,agent,true) && pool.reserve==1200,"invalid target no charge");
                for(int i=0;i<8 && !f.Certain(agent);i++)
                {
                    Check(SpringBelief.Cast(pool,agent,false),"pool guided conversion");
                    if(agent.Ideo==draft && !f.Certain(agent)) Check(f.AwayBlock(agent,altar)!=null,"below 100% ineligible");
                }
                agent.ideo.OffsetCertainty(-.01f);
                Check(!f.Certain(agent) && f.AwayBlock(agent,altar)!=null,"99 percent barred");
                agent.ideo.Reassure(1f);
                Check(f.Certain(agent) && pool.reserve<1200 && !SpringBelief.Cast(pool,agent,false),"full faith stops further charges");
                Check(Math.Abs(Stat("IncomingDamageFactor")-incoming)<.001f && Math.Abs(Stat("InjuryHealingFactor")-healing)<.001f,"retired combat factors absent on ordinary convert");
                Check(!f.Devout(agent)&&f.AwayBlock(agent,altar)!=null,"pool faith alone never bypasses personal transmission");
                f.Teach(agent);
                Check(f.Devout(agent)&&f.PersonalLimit==1&&f.DevoutCount==1,"personal transmission takes free slot");
                f.teachReady=Now;
                Check(f.TeachBlock(guide)!=null,"cannot teach beyond cap");
                f.OpenSky();f.faith=40;
                Check(f.Build(f.sky[0],Palace.Heart)&&f.Build(f.sky[1],Palace.Companion)&&f.PersonalLimit==5,"more disciples after building");
                f.Teach(guide);
                Check(f.teachReady==Now+GenDate.TicksPerDay && f.TeachBlock(guide)!=null,"sermon cooldown");
                guide.ideo.SetIdeo(draft);
                guide.ideo.Reassure(10f);
                if(!f.Devout(guide)){f.teachReady=Now;f.Teach(guide);}
                Check(f.Devout(guide),"founder admits teacher");
                Check(f.GuideBlock(guide)==null,"moral guide available with 3 believers: "+f.GuideBlock(guide));
                f.Appoint(guide);
                Check(f.Teacher==guide && f.AwayBlock(guide,altar)!=null && f.AwayBlock(pawn,altar)!=null,"leader and preacher stay home");
                Note("minerals="+string.Join(",",CloudHarvest.Minerals.Select(d=>d.defName))+" crops="+string.Join(",",CloudHarvest.Crops.Select(d=>d.defName)));
                Check(CloudHarvest.Minerals.Contains(ThingDefOf.Steel) && CloudHarvest.Crops.Contains(Def("RawRice")) &&
                    !CloudHarvest.Valid(Def("Gun_BoltActionRifle")) && CloudHarvest.Cost(CloudDuty.Preach)==3 && !f.Dispatch(agent,altar,ThingDefOf.Steel,CloudDuty.Explore),"scan, crops and realm limits");
                var rifle=(ThingWithComps)ThingMaker.MakeThing(Def("Gun_BoltActionRifle"));
                agent.equipment.DestroyAllEquipment();
                agent.equipment.AddEquipment(rifle);
                weaponId=rifle.thingIDNumber;awayId=agent.thingIDNumber;guideId=guide.thingIDNumber;
                var captive=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPirates);
                GenSpawn.Spawn(captive,Cell(5,2),map);
                captive.guest.SetGuestStatus(Faction.OfPlayer,GuestStatus.Prisoner);
                captive.guest.Recruitable=false;
                captive.guest.resistance=7.5f;
                c.RealmHediff.Severity=5;
                pool.reserve=300;
                Check(SpringBelief.Cast(pool,captive,true) && captive.guest.Recruitable && captive.IsPrisonerOfColony &&
                    captive.guest.resistance==7.5f && pool.reserve==0 && !SpringBelief.Cast(pool,captive,true),"wash leaves prisoner and resistance intact");
                c.RealmHediff.Severity=3;
                f.faith=100;
                var gash=captive.health.AddHediff(HediffDefOf.Cut,captive.RaceProps.body.corePart);
                gash.Severity=15;
                var cut=guide.health.AddHediff(HediffDefOf.Cut,guide.RaceProps.body.corePart);
                cut.Severity=15;
                f.Heal(altar);
                Check(f.faith==80 && Math.Abs(cut.Severity-3)<.01f && Math.Abs(gash.Severity-3)<.01f,"rain heals prisoner and colonist together");
                f.Pray(); f.Pray();
                var seat=platform.TryGetComp<CompYunjianziMeditationSeat>();
                c.Energy=0;
                c.MeditateForTicks(1,seat);
                Check(f.faith==68 && c.PrayerLeft==15000,"no duplicate purchase or decay at low energy");
                c.Energy=c.EnergyMax;
                float start=c.EnergyMax,rate=c.PracticeRate(seat.TotalRecoveryFactor);
                c.MeditateForTicks(2500,seat);
                Check(Math.Abs(c.EnergyMax-start-rate-24)<.01f && c.PrayerLeft==12500,"one effective hour of prayer");
                c.RealmHediff.Severity=4;
                c.insightTicks=2500;
                rate=c.PracticeRate(seat.TotalRecoveryFactor);
                float gain=rate*7+3*c.BoostRate(rate)+24+5*24;
                Check(Math.Abs(c.PracticeHours(gain,seat.TotalRecoveryFactor,7500)-7)<.001f,"forecast stacks three durations");
                c.insightTicks=0;
                c.RealmHediff.Severity=3;
                Messages.Clear(); Next();return false;
            }
            if(phase==3){Capture("roster");Next();return false;}
            if(phase==4)
            {
                var altar=map.listerThings.ThingsOfDef(crane).First();
                var agent=map.mapPawns.FreeColonistsSpawned.First(p=>p.thingIDNumber==awayId);
                Check(f.AwayBlock(agent,altar)==null,"eligible to depart: "+f.AwayBlock(agent,altar));
                Check(f.Dispatch(agent,altar,ThingDefOf.Steel,CloudDuty.Gather),"dispatch");
                var m=f.missions.Single();
                Check(!agent.Spawned && m.Member==agent && m.due==Now+480000 && f.Teacher?.thingIDNumber==guideId,"one holder, 8 days, teacher retained");
                var hidden = CellRect.CenteredOn(altar.Position,72).ClipInsideMap(map)
                    .Where(cell=>!cell.Roofed(map)).ToList();
                foreach(var cell in hidden) map.roofGrid.SetRoof(cell,RoofDefOf.RoofConstructed);
                f.nextRequest=int.MaxValue;
                At((m.due+2499)/2500*2500);f.GameComponentTick();
                Check(m.trips==1 && m.due>Now && f.freight.Count>0 && f.remainder==6,"sealed map credits one trip and holds freight");
                foreach(var cell in hidden) map.roofGrid.SetRoof(cell,null);
                At(f.nextRetry);f.GameComponentTick(); f.GameComponentTick();
                Check(m.trips==1 && f.freight.Count==0 && !agent.Spawned && map.listerThings.ThingsOfDef(ThingDefOf.DropPodIncoming).Count>0,"one retry without duplicate production or return");
                Check(f.lastReport.Contains("本趟共有 1 位") && !Find.LetterStack.LettersListForReading.OfType<CloudDispatchLetter>().Any(),"one aggregate report replaces per-pawn choice");
                lastDue=m.due;
                faithBook.away=true;Next();return false;
            }
            if(phase==5){Capture("away");phase=51;frame=0;return false;}
            if(phase==51)
            {
                Find.WindowStack.Add(new CloudFaithWindow.Prayers(map.listerThings.ThingsOfDef(crane).First()));
                Capture("prayers");phase=6;frame=0;return false;
            }
            if(phase==6)
            {
                Find.WindowStack.WindowOfType<CloudFaithWindow.Prayers>().Close();
                faithBook.Close();
                // Synthetic pre-upgrade hunt in addition to the real OldGuard sample.
                var old=(Precept_Relic)PreceptMaker.MakePrecept(DefDatabase<PreceptDef>.GetNamed("IdeoRelic"));
                old.ideo=f.ideo;old.ThingDef=Def("YJZ_RelicMirror");
                f.ideo.AddPrecept(old,true,Faction.OfPlayer.def);
                old.SetName(old.ThingDef.label);old.nameLocked=true;
                var hunt=f.Invitation(map,"Legacy hunt","Legacy hunt",new QuestPart_SubquestGenerator_RelicHunt{relic=old,relicSlateName="relic"});
                Find.QuestManager.Add(hunt);
                HarmonyLib.AccessTools.Field(typeof(CloudFaith),"doctrineVersion").SetValue(f,1);
                GameDataSaveLoader.SaveGame("FaithRoundtrip");
                Reload(7,"FaithRoundtrip");return false;
            }
            Bind();
            if (phase==8)
            {
                CheckDoctrine(f.ideo);
                Check(f.Active && f.ideo.name=="鹤鸣道" && f.Teacher!=null && f.missions.Single().Member.Ideo==f.ideo &&
                    f.faith==6 && Faction.OfPlayer.leader==pawn && Find.LetterStack.LettersListForReading.OfType<CloudDispatchLetter>().Any(),
                    "legacy save keeps name, roles, incense, letter and envoy");
                var response=Find.LetterStack.LettersListForReading.OfType<CloudDispatchLetter>().Single();
                int pods=map.listerThings.ThingsOfDef(ThingDefOf.DropPodIncoming).Count;
                response.Resolve(false); response.Resolve(false);
                Check(response.ArchivedOnly && map.listerThings.ThingsOfDef(ThingDefOf.DropPodIncoming).Count==pods+1,"old reply dispatches gift only once");
                Reload(10,"OldGuard");return false;
            }
            if(phase==10 || phase==11)
            {
                Check(f.ideo.PreceptsListForReading.OfType<Precept_Relic>().Count(r=>r.GeneratedRelic!=null)==3 && f.personal.Count>=2 && f.DevoutCount==1 && f.Daily==3,"legacy disciples preserved with one active teacher and no relic income");
                Check(pawn.jobs.curDriver is JobDriver_YunjianziBreakthrough {Guarded:true,paidIncense:24} && f.faith==100,"legacy meditation preserved without charging");
                if(phase==10){GameDataSaveLoader.SaveGame("OldAgain");Reload(11,"OldAgain");return false;}
                return true;
            }
            if (phase==9)
            {
                Check(f.faith==100 && pawn.jobs.curDriver is JobDriver_YunjianziBreakthrough {Guarded:true},"guard preserved across save, no second charge");
                float cap=c.EnergyMax;
                ConfirmExit()();
                Check(Math.Abs(c.EnergyMax-cap*.9f)<.01f && pawn.Drafted && f.faith==100,"guarded exit retains 90 percent");
                pawn.drafter.Drafted=false;
                c.AddCultivation(c.Missing,false);
                var seat=platform.TryGetComp<CompYunjianziMeditationSeat>();
                f.faith=300;
                void Approach(bool destroy)
                {
                    var spare=Place<Building>("YJZ_Building_WhiteJadePlatform",-15,-8);
                    var job=JobMaker.MakeJob(YJZDefOf.YJZ_Breakthrough,spare.Position,spare);
                    job.playerForced=true;
                    job.count=JobDriver_YunjianziBreakthrough.OrderCode(3,false,false);
                    pawn.jobs.StartJob(job,Verse.AI.JobCondition.InterruptForced);
                    Check(pawn.CurJob==job && f.faith==300,"walk to platform without debit");
                    if(destroy) {spare.Destroy();pawn.jobs.curDriver.DriverTick();}
                    pawn.jobs.StopAll();
                    if(!spare.Destroyed)spare.Destroy();
                    Check(f.faith==300 && c.CanBreakthrough,"no charge on "+(destroy?"destroyed seat":"cancellation"));
                }
                Approach(false);Approach(true);
                StartAttempt(platform);
                Check(f.faith==300 && pawn.jobs.curDriver is JobDriver_YunjianziBreakthrough {paidIncense:0,Guarded:false},"normal entry zero");
                ConfirmExit()();
                Check(Math.Abs(c.EnergyMax-cap*.5f)<.01f && f.faith==300 && f.Level(Palace.Heart)==2,"early exit retains half and hall rank");
                pawn.drafter.Drafted=false;
                foreach (int cost in new[]{20,60})
                {
                    c.AddCultivation(c.Missing,false);
                    int balance=f.faith,begin=Now;
                    float length=c.RetreatHours(seat)*2f/3f;
                    bool rest=cost==60;
                    if(rest)
                    {
                        Check(!c.CanBreakthrough && f.Improve(f.sky[0]) && c.CanBreakthrough && f.faith==balance-150,"spirit requires hall tier three");
                        balance=f.faith;
                        story.nodes.Add(new(){index=1,complete=true});
                        story.nodes.Add(new(){index=2,complete=true});
                        Check(story.CanRest,"rest available before guarded spirit retreat");
                    }
                    Retreat(platform,use:rest,verifyRelic:false,guard:true);
                    if(rest) Check(!story.CanRest && story.quietUntil>Now,"respite and guard work together");
                    Check(f.faith==balance-cost && Math.Abs((Now-begin)/2500f-length)<.02f,"guarded breakthrough price and duration "+cost);
                }
                if (!File.Exists(Path.Combine(Folder,"Saves","LegacyFaith.rws"))) return true;
                Reload(8,"LegacyFaith");return false;
            }
            CheckDoctrine(f.ideo);
            Check(c.PrayerLeft==12500,"prayer survives save");
            var pending=f.ideo.PreceptsListForReading.OfType<Precept_Relic>().Single();
            var protectedQuest=Find.QuestManager.QuestsListForReading.Single(q=>q.GetFirstPartOfType<QuestPart_SubquestGenerator_RelicHunt>()?.relic==pending);
            f.RetireUnclaimed();
            Check(!protectedQuest.Historical && f.ideo.PreceptsListForReading.Contains(pending),"pre-upgrade relic hunt keeps its target");
            protectedQuest.End(QuestEndOutcome.InvalidPreAcceptance,false);
            f.RetireUnclaimed();
            Check(!f.ideo.PreceptsListForReading.Contains(pending),"end of old hunt retires ungenerated relic");
            var a=map.listerThings.ThingsOfDef(crane).First();
            var mission=f.missions.Single();
            Check(f.founder==pawn && f.Teacher?.thingIDNumber==guideId && Faction.OfPlayer.leader==pawn && f.Active,"roles survive reload");
            Check(mission.Member.thingIDNumber==awayId && mission.due==lastDue && mission.Member.equipment.Primary.thingIDNumber==weaponId &&
                mission.Member.Ideo==f.ideo && !mission.Member.Spawned,"deep owner, equipment, ideology and schedule survive reload");
            Check(f.remainder==6 && f.lastReport!=null,"saved aggregate balance and report");
            c.RealmHediff.Severity=4;
            Check(f.Change(mission,Def("RawRice"),CloudDuty.Preach) && mission.due==Now+480000,"golden core base 8 days");
            int faithBefore=f.faith;
            void HourlyDelivery()
            {
                At((mission.due+2499)/2500*2500);
                f.GameComponentTick();
                Note($"now={Now} due={mission.due} trips={mission.trips} faith={f.faith} active={f.Active} realm={f.Realm} target={mission.target} duty={mission.duty} home={map.IsPlayerHome}");
            }
            HourlyDelivery();
            Check(mission.trips==2 && f.faith>=faithBefore+16,"preaching adds incense");
            c.RealmHediff.Severity=5;
            Check(f.Change(mission,Def("RawRice"),CloudDuty.Explore) && mission.due==Now+480000,"divine base 8 days");
            HourlyDelivery();
            Check(mission.trips==3 && f.missions.Count==1,"continued off-map until recall");
            int Count(ThingDef d) => map.listerThings.ThingsOfDef(d).Sum(t=>t.stackCount);
            int steel=Count(ThingDefOf.Steel),rice=Count(Def("RawRice"));
            foreach(var pod in map.listerThings.ThingsOfDef(ThingDefOf.DropPodIncoming).ToList())
                for(int i=0;i<400 && pod.Spawned;i++)pod.DoTick();
            foreach(var pod in map.listerThings.ThingsOfDef(ThingDefOf.ActiveDropPod).ToList())
                for(int i=0;i<200 && pod.Spawned;i++)pod.DoTick();
            Check(Count(ThingDefOf.Steel)>steel && Count(Def("RawRice"))>rice,"mined and harvested products physically landed");
            c.Energy=0;
            int stock=f.faith;
            f.TryRestore(c);
            Check(c.Energy>0 && f.faith==stock-10,"faith replenishes energy");
            Pawn person=mission.Member;
            a.DeSpawn();
            Check(f.missions.Single().Member==person && !f.Recall(mission,a),"removing shrine preserves member");
            var replacement=Place<Building>(crane.defName,3,3);
            Check(f.Recall(mission,replacement) && !f.Recall(mission,replacement) && f.missions.Count==0 && person.Spawned && person.Map==map && person.equipment.Primary.thingIDNumber==weaponId,"same person recalled once at new shrine");
            Check(f.Daily==4,"only teacher and one member contribute");
            WardRealm(3);
            c.AddCultivation(c.Missing,false);
            f.sky.Clear();f.OpenSky();f.faith=79;
            Check(!c.CanBreakthrough && f.Build(f.sky[0],Palace.Heart) && !c.CanBreakthrough && f.Improve(f.sky[0]) && c.CanBreakthrough,"manual construction and upgrade before golden retreat");
            Check(!f.CanPay(pawn,true) && f.faith==19 && !f.CanPay(person,true),"insufficient incense and wrong founder");
            f.faith=120;
            StartAttempt(platform,true);
            Check(f.faith==100,"golden guard charged only at entry");
            GameDataSaveLoader.SaveGame("FaithGuard");
            Reload(9,"FaithGuard");return false;
        }
    }
}
