using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static int registerStart,bladeId,registerLetterCount,registerBalance,reporterId;
        static readonly Dictionary<int,int> registerIds=new();
        static (int count,float wealth,float points) Census(string name)
        {
            map.wealthWatcher.ForceRecount();
            IIncidentTarget target=map;
            var a=(target.PlayerPawnsForStoryteller.Count(),target.PlayerWealthForStoryteller,StorytellerUtility.DefaultThreatPointsNow(map));
            Note($"CENSUS {name} pawns,wealth,points={a} daily={CloudFaith.Instance.Daily}");
            return a;
        }
        static void SummonBlade()
        {
            c.AddCultivation(c.Missing,false);c.Energy=c.EnergyMax;
            AccessTools.Method(typeof(CompYunjianziCultivation),"SummonZhuxie").Invoke(c,null);
        }
        static void Petitions(CloudFaith f)
        {
            QuestPart_CloudPetition Open(string name,Settlement town=null,bool waive=false)
            {
                var p=new QuestPart_CloudPetition();
                Check(p.Plan(map,town,name),"plan "+name);
                f.Publish(f.Invitation(map,name,p.Card,p));
                Check(!p.quest.EverAccepted && p.site==null,"no premature site");
                AccessTools.Field(typeof(QuestPart_CloudPetition),"waive").SetValue(p,waive);
                p.quest.Accept(null);
                Check(p.quest.State==QuestState.Ongoing,"accepted "+name);
                return p;
            }
            var town=f.Nearby(map);
            Check(town!=null,"reachable sender");
            int balance=f.faith;
            f.nextRequest=Now;f.CheckRequests();
            var original=f.request;
            Check(f.missions.Count==0 && f.HasRequest && original.GetFirstPartOfType<QuestPart_CloudPetition>()!=null &&
                f.nextRequest==Now+8*60000,"ordinary quest with zero disciples");
            f.nextRequest=Now;f.CheckRequests();
            Check(original==f.request,"one pending letter only");
            original.End(QuestEndOutcome.InvalidPreAcceptance,false);
            Check(f.faith==balance,"no refusal penalty");
            var p=Open("山下大旱");
            var raw=Def("RawRice");
            foreach(var t in map.listerThings.ThingsOfDef(raw).ToList()) t.SetForbidden(true,false);
            Thing Rice(int dx,int n){
                var t=Place<Thing>("RawRice",dx,17);t.stackCount=n;t.SetForbidden(false,false);return t;
            }
            var first=Rice(0,75);
            var second=Rice(1,74);
            Check(!p.Supply(false) && first.stackCount==75 && second.stackCount==74,"no partial withdrawal");
            var last=Rice(2,2);
            Check(p.Supply(false) && !p.Supply(false) && f.faith==balance+5 && last.stackCount+second.stackCount+first.stackCount>=1 &&
                f.freight.Single().count==100,"factionless supply and one gift");
            p=Open("山下大旱",town,true);
            c.Energy=0;
            Check(!p.Supply(true) && p.quest.State==QuestState.Ongoing,"rain remains pending");
            c.Energy=c.EnergyMax;
            Check(p.Supply(true) && Math.Abs(c.Energy-c.EnergyMax*.85f)<.01f && f.faith==balance+15 &&
                f.freight.Single().count==100,"waiver and single rain debit");
            p=Open("草药告急",town);
            At(Now+5*60000);p.Check();
            Check(p.quest.Historical && !p.Supply(false) && f.faith==balance+15,"expired request");
            p=Open("夜路",town);
            Check(p.site?.Spawned==true && p.site.Tile!=town.Tile,"separate night site after acceptance");
            p.quest.End(QuestEndOutcome.Unknown,false);
            Check(p.site?.Spawned!=true,"unvisited site cleaned");
            f.freight.Clear();
        }
        static void SiteChecks(CloudFaith f)
        {
            foreach (string kind in new[] { "YJZ_WaterSpirit", "YJZ_HolyGuard" })
                Check(!MechClusterGenerator.MechKindSuitableForCluster(DefDatabase<PawnKindDef>.GetNamed(kind)),
                    "exclude summoned pawn from native mech cluster " + kind);
            WardRealm(5);
            var town=f.Nearby(map);
            Check(town!=null,"nearby town for field cases");
            QuestPart_CloudPetition Start(string kind)
            {
                var p=new QuestPart_CloudPetition();
                Check(Enumerable.Range(0,12).Any(_=>p.Plan(map,town,kind)),"valid map and enemies "+kind);
                f.Publish(f.Invitation(map,kind,p.Card,p));
                p.quest.Accept(null);
                Check(p.quest.State==QuestState.Ongoing,"start "+kind);
                return p;
            }
            foreach(var kind in new[]{"夜路","地底有声","铁雨","商路断绝","山门之外","一炷香"})
            {
                int old=f.faith;
                var p=Start(kind);
                Check(p.site?.Spawned==true && p.site.Tile!=town.Tile,"temporary site "+kind);
                if(kind is "山门之外" or "商路断绝") {p.quest.End(QuestEndOutcome.Unknown,false);continue;}
                var remote=GetOrGenerateMapUtility.GetOrGenerateMap(p.site.Tile,new IntVec3(160,1,160),null);
                Check(remote!=null && p.site.HasMap,"playable encounter "+kind);
                var traveller=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
                var free=GenRadial.RadialCellsAround(remote.Center,60f,true).First(x=>x.Standable(remote) && x.GetFirstPawn(remote)==null);
                GenSpawn.Spawn(traveller,free,remote);
                p.Check();
                if (kind=="夜路")
                {
                    var site=p.site;
                    p.quest.End(QuestEndOutcome.Unknown,false);
                    Check(traveller.Spawned && traveller.Map==remote && site.HasMap && f.faith==old,"no forced map removal or reward");
                }
                if (kind=="地底有声")
                {
                    Check(p.hive?.Map==remote && p.hivePlaced,"hive spawned in intended site");
                    p.hive.Destroy();p.Check();p.Check();
                    Check(p.quest.Historical && f.faith==old+30,"one payment for designated hive");
                }
                if (kind=="铁雨")
                {
                    Check(!p.quest.Historical,"arrival is not victory");
                    p.quest.End(QuestEndOutcome.Unknown,false);
                }
                if (kind=="一炷香")
                {
                    Check(p.captive?.Map==remote && p.captive.IsPrisoner,"specified prisoner on map");
                    p.captive.Kill(null);p.Check();
                    Check(p.quest.Historical && f.faith==old,"prisoner death fails rescue");
                }
            }
            // A failed rescue must leave the story available. Bring the same
            // prisoner home as a non-player pawn and check the actual shipment.
            var rescue=Start("一炷香");
            int Medicine()=>f.freight.Where(row=>row.product==ThingDefOf.MedicineIndustrial).Sum(row=>row.count);
            int beforeGift=Medicine(),beforeRescue=f.faith;
            var camp=GetOrGenerateMapUtility.GetOrGenerateMap(rescue.site.Tile,new IntVec3(160,1,160),null);
            rescue.Check();
            var father=rescue.captive;
            Check(father.Map==camp && father.IsPrisoner && rescue.Card.Contains("工业医药 ×3") &&
                Medicine()==beforeGift && !rescue.quest.Historical,"rescue offer and no premature medicine");
            father.DeSpawn();
            father.SetFaction(town.Faction);
            GenSpawn.Spawn(father,Cell(-7,6),map);
            rescue.Check();
            rescue.Check();
            Check(rescue.quest.State==QuestState.EndedSuccess && f.faith==beforeRescue+50 &&
                Medicine()==beforeGift+3 && f.rewarded.Count(id=>id==rescue.quest.id)==1 &&
                f.completed.Count(id=>id=="一炷香")==1 && father.Faction==town.Faction,
                "one rescue settlement, 50 incense and 3 industrial medicine, no forced recruitment");

            int balance=f.faith;
            var loss=Start("山下大旱");
            var faction=town.Faction;
            town.SetFaction(Find.FactionManager.AllFactionsListForReading.First(t=>t.HostileTo(Faction.OfPlayer) && t.def.humanlikeFaction));
            loss.Check();
            Check(loss.quest.Historical && !loss.Supply(true) && f.faith==balance,"hostile sender withdraws with no payment");
            town.SetFaction(faction);
            var gone=Start("山下大旱");
            town.Destroy();gone.Check();
            Check(gone.quest.Historical && !gone.Supply(true) && f.faith==balance,"lost town safe cancellation");
            var foe=Find.FactionManager.AllFactionsListForReading.First(t=>t.HostileTo(Faction.OfPlayer) && t.def.humanlikeFaction);
            foreach(var nearby in Find.WorldObjects.SettlementBases.Where(t=>t.Faction!=null && !t.Faction.IsPlayer &&
                !t.Faction.HostileTo(Faction.OfPlayer) && t.Tile.Layer==map.Tile.Layer &&
                Find.WorldGrid.ApproxDistanceInTiles(map.Tile,t.Tile)<=26).ToList()) nearby.SetFaction(foe);
            Check(f.Nearby(map)==null,"all nearby senders unavailable");
            Check(f.RequestTown(map) && f.request.description.ToString().Contains("行旅求助") &&
                !f.request.description.ToString().Contains("好感"),"no reachable friendly town uses local aid without goodwill");
            Check(CloudHarvest.Landing(-1234,out var fallback,out _) && fallback==map,"missing home redirects to surviving colony");
        }
        static void Casualties(CloudFaith f)
        {
            var raiders=Find.FactionManager.AllFactionsListForReading.First(t=>!t.Hidden && t.def.humanlikeFaction && t.HostileTo(Faction.OfPlayer));
            Corpse Death(int dx,bool hostile,bool prison=false){
                var p=PawnGenerator.GeneratePawn(hostile?PawnKindDefOf.Pirate:PawnKindDefOf.Colonist,hostile?raiders:Faction.OfPlayer);
                GenSpawn.Spawn(p,Cell(dx,5),map);
                if(prison)p.guest.SetGuestStatus(Faction.OfPlayer,GuestStatus.Prisoner);
                if(!hostile)pawn.relations.AddDirectRelation(PawnRelationDefOf.Spouse,p);
                Check(!hostile || p.Faction?.HostileTo(Faction.OfPlayer)==true,"known hostile faction at death");
                p.Kill(null);
                return p.Corpse;
            }
            var enemy=Death(-1,true);
            var friend=Death(-2,false);
            var grief=PawnRelationDefOf.Spouse.GetGenderSpecificThought(friend.InnerPawn,PawnDiedOrDownedThoughtsKind.Died);
            Check(grief!=null && pawn.needs.mood.thoughts.memories.GetFirstMemoryOfDef(grief)!=null,
                "death of spouse still gives the vanilla grief memory");
            var captive=Death(-3,true,true);
            var spectator=map.mapPawns.FreeColonistsSpawned.First(p=>p!=pawn);
            Note($"SIGHT enemy={enemy.GiveObservedHistoryEvent(pawn)} outsider={enemy.GiveObservedHistoryEvent(spectator)} friend={friend.GiveObservedHistoryEvent(pawn)} captive={captive.GiveObservedHistoryEvent(pawn)} prisoner={captive.InnerPawn.IsPrisoner} fighter={enemy.InnerPawn.kindDef.isFighter} hostile={enemy.InnerPawn.Faction?.HostileTo(Faction.OfPlayer)}");
            Check(enemy.GiveObservedHistoryEvent(pawn)==null && enemy.GiveObservedHistoryEvent(spectator)!=null &&
                friend.GiveObservedHistoryEvent(pawn)!=null && captive.GiveObservedHistoryEvent(pawn)!=null,"enemy only, other observer, friendly and captive");
        }

        static void AcceptBeforeRecall(CloudFaith f)
        {
            // Two identical signatures. Only the second has a qualifying mining trip.
            var first=f.missions[0];
            var second=f.missions[1];
            foreach(var m in f.missions) m.opportunity=null;
            first.opportunity=Witness(CloudJob.All.Single(j=>j.Id=="J01"),-1);
            first.opportunity.id=first.Member.thingIDNumber;
            // Construction or art 5 would also make the monument eligible.
            second.opportunity=Witness(CloudJob.All.Single(j=>j.Id=="Z01"),1);
            second.opportunity.levels[Array.IndexOf(EnvoyReport.Skills,"Mining")]=5;
            second.opportunity.id=reporterId=second.Member.thingIDNumber;
            Check(CloudJob.All.Single(j=>j.Weight(second.opportunity)>0).Id=="Z01" &&
                CloudJob.All.All(j=>j.Weight(first.opportunity)==0),"only the low-skill mining report qualifies");
            Check(!f.HasRequest && f.RequestEnvoy(map),"select among thirty, including two identical names");
            var q=f.request;
            var part=q.GetFirstPartOfType<QuestPart_CloudStory>();
            Note($"SIGNATURE {part.key} writer={part.author.id} expected={reporterId} order={part.net} sent={first.lastLetter}/{second.lastLetter} now={Now}");
            Check(part.author.id==reporterId && part.author.name==first.opportunity.name && part.net==120 &&
                first.lastLetter==0 && second.lastLetter==Now,"same-name author identified by pawn id and completed duty");
            AcceptCloud(q);
            Check(f.Change(second,ThingDefOf.Steel,CloudDuty.Gather),"new assignment while quest is active");
            f.nextRequest=Now;
            f.CheckRequests();
            Check(f.request==q && f.HasRequest && part.author.duty==CloudDuty.Gather && f.nextRequest>Now,
                "one outstanding quest and stable signature after reassignment");
        }

        static bool RegisterAudit()
        {
            var f=CloudFaith.Instance;
            if(phase==0)
            {
                if(!ModsConfig.IdeologyActive)
                {
                    Setup();
                    WardRealm(3);c.AddCultivation(c.Missing,false);
                    Check(!f.Founded && f.Price(pawn,false)==0 && CloudFaith.FoundingBlock(platform)!=null,"no ideology");
                    StartAttempt(platform);
                    Check(((JobDriver_YunjianziBreakthrough)pawn.jobs.curDriver).paidIncense==0,"no ideology free retreat");
                    ConfirmExit()();return true;
                }
                var altar=PrepareCloud();
                Petitions(f);

                WardRealm(4);
                SummonBlade();
                var blade=f.LocateSword(pawn);
                Check(blade!=null && blade==pawn.equipment.Primary,"original sword");
                bladeId=blade.thingIDNumber;
                c.Blade.merit=7;c.Blade.kills=11;c.Blade.slots[0]=0;
                Check(pawn.equipment.TryDropEquipment(blade,out _,Cell(3,3),false) && f.LocateSword(pawn)==blade && blade.Spawned,"ground sword");
                var trader=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
                var caravan=CaravanMaker.MakeCaravan(new[]{trader},Faction.OfPlayer,map.Tile,true);
                blade.DeSpawn();
                Check(trader.inventory.innerContainer.TryAdd(blade) && f.LocateSword(pawn)==blade,"caravan owns the sword");
                registerStart=Now;
                registerBalance=f.faith;
                int daily=f.Daily;
                var roster=new List<Pawn>();
                for(int i=0;i<30;i++)
                {
                    var p=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
                    GenSpawn.Spawn(p,Cell(i-15,12),map);
                    p.ideo.SetIdeo(f.ideo);p.ideo.Reassure(10f);
                    p.equipment.DestroyAllEquipment();p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(Def("Gun_BoltActionRifle")));
                    registerIds[p.thingIDNumber]=p.equipment.Primary.thingIDNumber;
                    roster.Add(p);
                }
                // Simulate a pre-cap roster, including its full set of external holders.
                f.personal.AddRange(roster);
                var before=Census("home");
                Check(f.personal.Count==30&&f.Daily==daily+1&&!f.Devout(roster[1]),"30 retained, one active without palace");
                var carrier=roster.First(p=>p.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation));
                Check(carrier.carryTracker.TryStartCarry(Place<Thing>("Steel",0,13),1,false)==1 && f.AwayBlock(carrier,altar)!=null,"hauling blocks");
                carrier.carryTracker.TryDropCarriedThing(carrier.Position,ThingPlaceMode.Near,out _);
                var wound=carrier.health.AddHediff(HediffDefOf.Cut,carrier.RaceProps.body.corePart);
                wound.Severity=4;
                Check(f.AwayBlock(carrier,altar)!=null,"bleeding blocks");carrier.health.RemoveHediff(wound);
                foreach(var p in roster)
                {
                    f.personal.Remove(p);
                    f.personal.Insert(0,p);
                    if(!f.Dispatch(p,altar,ThingDefOf.Gold,CloudDuty.Preach))throw new Exception("dispatch "+f.AwayBlock(p,altar));
                    if(f.missions.Count is 1 or 5 or 30)
                    {
                        int n=f.missions.Count;
                        var now=Census("away "+n);
                        Check(now.count==before.count-n && now.wealth<before.wealth && now.points<before.points &&
                            f.Daily==daily,"census and daily "+n);
                    }
                }
                registerLetterCount=Find.LetterStack.LettersListForReading.Count;
                for(int d=1;d<=16;d++)RegisterDay(f,d);
                var mission=f.missions[0];
                Check(f.Change(mission,ThingDefOf.Steel,CloudDuty.Gather) && mission.opportunity.duty==CloudDuty.Preach &&
                    mission.trips==2 && f.Change(mission,ThingDefOf.Gold,CloudDuty.Preach),"preserve performed duty on transfer");
                altar.Destroy();
                Save(1,"Register");return false;
            }
            Bind();
            if(phase==1)
            {
                var sword=f.LocateSword(pawn);
                Check(sword?.thingIDNumber==bladeId && sword.holdingOwner!=null && c.Blade.merit==7 && c.Blade.kills==11 &&
                    c.Blade.slots[0]==0,"sword id, XP and seal reloaded in caravan");
                SummonBlade();
                Check(pawn.equipment.Primary==sword && c.Blade.merit==7 && c.Blade.slots[0]==0,"same object summoned");
                Check(f.missions.Count==30 && f.missions.All(m=>m.trips==2 && m.opportunity?.id==m.Member.thingIDNumber),"all holders and trip reports reloaded");
                for(int d=17;d<=24;d++) RegisterDay(f,d);
                Check(f.faith==registerBalance+1728 && f.remainder==0 && f.missions.All(m=>m.trips==3) &&
                    f.freight.Count==0 && f.reports.Count==0,"90 trips, 1728 incense, no duplicates");
                var altar=Place<Building>(ListeningRoomDefs.YJZ_Decor_Crane.defName,-5,6);
                AcceptBeforeRecall(f);
                var first=f.missions[0];
                foreach(var m in f.missions.ToArray())
                {
                    var p=m.Member;
                    if (!f.Recall(m,altar,false) || registerIds[p.thingIDNumber]!=p.equipment.Primary.thingIDNumber)
                        throw new Exception("recall or equipment "+p);
                }
                Check(!f.Recall(first,altar) && f.missions.Count==0 && f.Daily==1 && f.personal.Count==30,"rebuild shrine and recall exactly once");
                Census("returned");
                Save(2,"HomeAgain");return false;
            }
            Check(f.missions.Count==0 && map.mapPawns.FreeColonistsSpawned.Count(p=>registerIds.ContainsKey(p.thingIDNumber))==30 &&
                f.LocateSword(pawn)?.thingIDNumber==bladeId && f.faith==registerBalance+1728,"second roundtrip");
            var signed=f.request.GetFirstPartOfType<QuestPart_CloudStory>();
            Check(f.HasRequest && signed.author.id==reporterId && signed.author.name=="明月" && signed.net==120,
                "accepted order survives recall and reload");
            SettleStory(f.request,5);
            var scholar=map.mapPawns.FreeColonistsSpawned.First(p=>registerIds.ContainsKey(p.thingIDNumber) &&
                !p.story.traits.HasTrait(TraitDefOf.GreatMemory) && (!ModsConfig.AnomalyActive || !p.story.traits.HasTrait(TraitDefOf.PerfectMemory))
                && !p.skills.GetSkill(SkillDefOf.Mining).TotallyDisabled);
            var record=scholar.skills.GetSkill(SkillDefOf.Mining);
            record.levelInt=17;record.xpSinceLastLevel=100;
            record.Interval();
            Check(record.xpSinceLastLevel==97,"passive skill loss reduced by a quarter");
            record.Learn(-4f);
            Check(record.xpSinceLastLevel==93,"explicit skill loss unaffected");
            Casualties(f);
            pawn.equipment.Primary.Destroy();
            SummonBlade();
            Check(f.LocateSword(pawn)==null && f.swordId==bladeId && pawn.equipment.Primary==null,"missing sword never forged again");
            SiteChecks(f);
            return true;
        }
        static void RegisterDay(CloudFaith f,int day)
        {
            At(registerStart+day*60000);
            foreach(var m in f.missions) { f.Deliver(m); f.Deliver(m); }
            f.CheckShipments();
            Check(Find.LetterStack.LettersListForReading.Count==registerLetterCount+day/8,"summary day "+day);
        }
    }
}
