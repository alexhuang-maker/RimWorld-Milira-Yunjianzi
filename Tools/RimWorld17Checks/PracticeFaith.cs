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
            Check(new[]{"Charity_Essential","Corpses_DontCare","ChildLabor_Disapproved","Slavery_Abhorrent",
                "OrganUse_HorribleNoSell","DrugUse_MedicalOnly","Cannibalism_Abhorrent","Execution_HorribleIfInnocent",
                "HAR_AlienSlavery_Abhorrent","HAR_AlienRaces_Respected","HAR_EatingAliens_Abhorrent",
                "YJZ_PreceptMercy","YJZ_PreceptSword"}.All(id=>culture.HasPrecept(DefDatabase<PreceptDef>.GetNamed(id))),
                "mandatory charity, indifference to corpses, strict precepts");
            Check(new[]{"Purple","Golden","Spirit"}.All(id=>culture.IsVeneratedAnimal(Def("YJZ_SkyWyvern_Race_"+id))),
                "all three qilin stages venerated");
            var relics=culture.PreceptsListForReading.OfType<Precept_Relic>().ToArray();
            Check(new[]{"YJZ_RelicPetition","YJZ_RelicMirror","YJZ_RelicBell"}.All(id=>relics.Count(r=>r.ThingDef==Def(id) && r.nameLocked)==1),
                "three named relics");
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
                Check(f.Found(altar,pawn,draft,"鹤鸣道") && f.Active && Faction.OfPlayer.leader==pawn &&
                    draft.GetRole(pawn).def.leaderRole && agent.Ideo==previous && (draft.foundation as IdeoFoundation_Deity).DeitiesListForReading.Single().name=="云间子","actual culture, god, leader, no mass conversion");
                Check(oldLeader?.ChosenPawnValue==null && !f.Found(altar,pawn,draft,"重试") && !f.Dispatch(agent,altar,ThingDefOf.Steel,CloudDuty.Gather),"old leader released, no duplicate creation or nonbeliever dispatch");
                var spring=Place<Building>("YJZ_Building_SpiritConvergencePool",3,7);
                spring.TryGetComp<CompPowerPlant>().UpdateDesiredPowerOutput();
                var pool=spring.TryGetComp<CompJadeSpring>();
                pool.reserve=1200;
                Check(pool.Online && !SpringBelief.Cast(pool,agent,true) && pool.reserve==1200,"invalid target no charge");
                for(int i=0;i<8 && !f.Devout(agent);i++)
                {
                    Check(SpringBelief.Cast(pool,agent,false),"pool guided conversion");
                    if(agent.Ideo==draft && !f.Devout(agent)) Check(f.AwayBlock(agent,altar)!=null,"below 100% ineligible");
                }
                Check(f.Devout(agent) && pool.reserve<1200 && !SpringBelief.Cast(pool,agent,false),"full faith stops further charges");
                Check(Math.Abs(Stat("IncomingDamageFactor")-incoming*.75f)<.001f && Math.Abs(Stat("InjuryHealingFactor")-healing*2)<.001f,"both meme factors on ordinary convert");
                f.Teach(guide);
                Check(f.teachReady==Now+GenDate.TicksPerDay && f.TeachBlock(guide)!=null,"sermon cooldown");
                guide.ideo.SetIdeo(draft);
                guide.ideo.Reassure(10f);
                Check(f.GuideBlock(guide)==null,"moral guide available with 3 believers: "+f.GuideBlock(guide));
                f.Appoint(guide);
                Check(f.Teacher==guide && f.AwayBlock(guide,altar)!=null && f.AwayBlock(pawn,altar)!=null,"leader and preacher stay home");
                Note("minerals="+string.Join(",",CloudHarvest.Minerals.Select(d=>d.defName))+" crops="+string.Join(",",CloudHarvest.Crops.Select(d=>d.defName)));
                Check(CloudHarvest.Minerals.Contains(ThingDefOf.Steel) && CloudHarvest.Crops.Contains(Def("RawRice")) &&
                    !CloudHarvest.Valid(Def("Gun_BoltActionRifle")) && !f.Dispatch(agent,altar,ThingDefOf.Steel,CloudDuty.Preach),"scan, crops and realm limits");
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
                Check(!agent.Spawned && m.Member==agent && m.due==Now+300000 && f.Teacher?.thingIDNumber==guideId,"one holder, 5 days, teacher retained");
                var hidden = CellRect.CenteredOn(altar.Position,72).ClipInsideMap(map)
                    .Where(cell=>!cell.Roofed(map)).ToList();
                foreach(var cell in hidden) map.roofGrid.SetRoof(cell,RoofDefOf.RoofConstructed);
                At(m.due);f.GameComponentTick();
                Check(m.trips==0 && m.due==Now,"no roof punching or lost shipment");
                foreach(var cell in hidden) map.roofGrid.SetRoof(cell,null);
                At(Now+2500);f.GameComponentTick(); f.GameComponentTick();
                Check(m.trips==1 && f.faith>=3 && !agent.Spawned && map.listerThings.ThingsOfDef(ThingDefOf.DropPodIncoming).Count>0,"one physical pod on schedule, no return");
                var letter=Find.LetterStack.LettersListForReading.OfType<CloudDispatchLetter>().Single();
                Check(letter.Choices.Count()>=3,"interactive dispatch letter");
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
                foreach (int cost in new[]{24,60})
                {
                    c.AddCultivation(c.Missing,false);
                    int balance=f.faith,begin=Now;
                    float length=c.RetreatHours(seat)*2f/3f;
                    bool rest=cost==60;
                    if(rest)
                    {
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
            var a=map.listerThings.ThingsOfDef(crane).First();
            var mission=f.missions.Single();
            Check(f.founder==pawn && f.Teacher?.thingIDNumber==guideId && Faction.OfPlayer.leader==pawn && f.Active,"roles survive reload");
            Check(mission.Member.thingIDNumber==awayId && mission.due==lastDue && mission.Member.equipment.Primary.thingIDNumber==weaponId &&
                mission.Member.Ideo==f.ideo && !mission.Member.Spawned,"deep owner, equipment, ideology and schedule survive reload");
            var response=Find.LetterStack.LettersListForReading.OfType<CloudDispatchLetter>().Single();
            int pods=map.listerThings.ThingsOfDef(ThingDefOf.DropPodIncoming).Count;
            response.Resolve(false); response.Resolve(false);
            Check(response.ArchivedOnly && map.listerThings.ThingsOfDef(ThingDefOf.DropPodIncoming).Count==pods+1,"reply dispatches gift only once");
            c.RealmHediff.Severity=4;
            Check(f.Change(mission,Def("RawRice"),CloudDuty.Preach) && mission.due==Now+240000,"golden core 4 days");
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
            Check(f.Change(mission,Def("RawRice"),CloudDuty.Explore) && mission.due==Now+180000,"divine 3 days");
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
            f.Restore();
            Check(c.Energy>0 && f.faith==stock-10,"faith replenishes energy");
            Pawn person=mission.Member;
            a.DeSpawn();
            Check(f.missions.Single().Member==person && !f.Recall(mission,a),"removing shrine preserves member");
            var replacement=Place<Building>(crane.defName,3,3);
            Check(f.Recall(mission,replacement) && !f.Recall(mission,replacement) && f.missions.Count==0 && person.Spawned && person.Map==map && person.equipment.Primary.thingIDNumber==weaponId,"same person recalled once at new shrine");
            int income=f.Daily;
            foreach (var relic in f.ideo.PreceptsListForReading.OfType<Precept_Relic>())
            {
                var item=relic.GenerateRelic();
                GenSpawn.Spawn(item,Cell(8,1+f.RelicIncome),map);
                Check(item.StyleSourcePrecept==relic && relic.RelicInPlayerPossession,"spawned relic "+item.Label);
            }
            Check(f.Daily==income+6,"relic income");
            WardRealm(3);
            c.AddCultivation(c.Missing,false);
            f.faith=23;
            Check(!f.TryGuard(pawn,3) && f.faith==23 && !f.TryGuard(person,3),"insufficient incense and wrong founder");
            f.faith=124;
            StartAttempt(platform,true);
            Check(f.faith==100,"golden guard charged only at entry");
            GameDataSaveLoader.SaveGame("FaithGuard");
            Reload(9,"FaithGuard");return false;
        }
    }
}
