using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static EnvoyReport Witness(CloudJob job,int level=12)=>new() {
            name="明月",id=736,
            duty=job.Id switch {"J01" or "J04" or "J05" or "H03"=>CloudDuty.Preach,
                "H01" or "H02"=>CloudDuty.Explore,_=>CloudDuty.Gather},
            product=job.Id is "Z02" or "J02" ? Def("RawRice"):ThingDefOf.Steel,
            levels=Enumerable.Repeat(level,EnvoyReport.Skills.Length).ToList(),
            passions=Enumerable.Repeat(0,EnvoyReport.Skills.Length).ToList()
        };
        static void AcceptCloud(Quest q)
        {
            foreach(var c in q.PartsListForReading.OfType<QuestPart_Choice>().Where(x=>x.choices.Count>1).ToList())
                c.Choose(c.choices[0]);
            q.Accept(pawn);
        }
        static Thing PrepareCloud()
        {
            Setup();
            WardRealm(5);
            var altar=Place<Building>(ListeningRoomDefs.YJZ_Decor_Crane.defName,5,5);
            Check(CloudFaith.Instance.Found(altar,pawn,CloudFaith.Draft(pawn),"鹤鸣道"),"cloud fixture");
            Find.Storyteller.difficulty.allowViolentQuests=true;
            At(60*GenDate.TicksPerDay);
            for(int i=0;i<28;i++) Place<Thing>("Gold",i,8).stackCount=500;
            Place<Thing>("MedicineHerbal",5,10).stackCount=25;
            for(int i=6;i<12;i++) Place<Thing>("MedicineIndustrial",i,10).stackCount=25;
            map.wealthWatcher.ForceRecount();
            if(CloudFaith.Instance.Nearby(map)==null || !Find.WorldObjects.SettlementBases.Any(t=>CloudOffer.CanTrade(map,t)))
            {
                var friend=Find.FactionManager.AllFactionsListForReading.First(t=>t.def.humanlikeFaction && !t.IsPlayer && !t.Hidden && !t.HostileTo(Faction.OfPlayer) && t.leader!=null);
                Check(TileFinder.TryFindNewSiteTile(out var tile,map.Tile,3,8,validator:t=>Find.WorldReachability.CanReach(map.Tile,t)),"reachable market tile");
                var town=(Settlement)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Settlement);
                town.SetFaction(friend);town.Tile=tile;town.Name="云津";
                Find.WorldObjects.Add(town);
            }
            Note($"Royalty={ModsConfig.RoyaltyActive}, points={StorytellerUtility.DefaultThreatPointsNow(map)}, score={StorytellerUtility.GetProgressScore(map)}, depart={CloudFaith.CanDepart(map)}, towns={Find.WorldObjects.SettlementBases.Count(t=>CloudOffer.CanTrade(map,t))}");
            return altar;
        }
        static void DeliverNet(Quest q,QuestPart_CloudStory p,int level)
        {
            var order=q.GetFirstPartOfType<QuestPart_InitiateTradeRequest>();
            var town=order.settlement;
            var trade=town.GetComponent<TradeRequestComp>();
            Check(trade.ActiveRequest && trade.requestThingDef==p.order && trade.requestCount==p.net && order.requestedCount==p.net,
                $"native order {p.key} L{level} {p.order} x{p.net}");
            var porter=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            var convoy=CaravanMaker.MakeCaravan(new[]{porter},Faction.OfPlayer,town.Tile,true);
            var bag=porter.inventory.innerContainer;
            int Stock()=>bag.Where(t=>t.def==p.order).Sum(t=>t.stackCount);
            void Add(int count)
            {
                while(count>0){
                    var stack=ThingMaker.MakeThing(p.order);
                    stack.stackCount=Math.Min(p.order.stackLimit,count);
                    count-=stack.stackCount;
                    bag.TryAdd(stack);
                }
            }
            foreach(var t in bag.Where(t=>t.def==p.order).ToList())t.Destroy();
            var elsewhere=Find.WorldObjects.SettlementBases.First(t=>t!=town);
            QuestUtility.SendQuestTargetSignals(elsewhere.questTags,"TradeRequestFulfilled");
            Check(!p.paid && !p.objectiveMet && trade.ActiveRequest,"wrong settlement never settles this order");
            Add(p.net-1);
            QuestUtility.SendQuestTargetSignals(town.questTags,"Traded");
            QuestUtility.SendQuestTargetSignals(town.questTags,"GiftReceived");
            Check(!p.paid && !p.objectiveMet && trade.GetCaravanGizmos(convoy).Single().Disabled,"partial, trading and gifts pay nothing");
            Add(2);
            Check(!trade.GetCaravanGizmos(convoy).Single().Disabled,"vanilla caravan command enabled");
            AccessTools.Method(typeof(TradeRequestComp),"Fulfill").Invoke(trade,new object[]{convoy});
            Check(Stock()==1 && !trade.ActiveRequest,"caravan consumed only net order");
        }

        static Quest RollStory(CloudJob job,int level=12)
        {
            At(Now+2);
            var f=CloudFaith.Instance;
            var offer=new CloudOffer(job,Witness(job,level),map);
            Note($"TRY {offer.Key} {offer.Root} {offer.points}");
            int people=map.mapPawns.AllPawnsSpawned.Count,objects=Find.WorldObjects.AllWorldObjects.Count;
            Check(offer.TryCreate(out var q),"generate "+job.Id);
            f.Publish(q);
            var p=q.GetFirstPartOfType<QuestPart_CloudStory>();
            Check(q.State==QuestState.NotYetAccepted && !p.paid && q.description.ToString().Contains("明月") &&
                !q.description.ToString().Split("额外香火")[0].Contains("{"),"signed offer, no unresolved text "+p.key);
            if(p.invitation)
            {
                Check(people==map.mapPawns.AllPawnsSpawned.Count && objects==Find.WorldObjects.AllWorldObjects.Count &&
                    p.CanAccept().Accepted,"invitation before site/visitors "+p.key);
                AcceptCloud(q);
                Check(q.Historical && f.request!=q,"accepted and rechecked "+p.key);
                q=f.request;
                p=q.GetFirstPartOfType<QuestPart_CloudStory>();
            }
            else
            {
                if (p.route=="K") Check(q.acceptanceExpireTick-Now is >=23999 and <=36001,"native shuttle deadline");
                if (p.route is "G" or "F" or "I" or "E" or "K")
                    Check(people==map.mapPawns.AllPawnsSpawned.Count,"no premature visitors or raids");
                if (p.route=="A")
                {
                    var result=(RimWorld.QuestGen.Slate)AccessTools.Field(typeof(CloudOffer),"result").GetValue(offer);
                    if(job.Id is "Z01" or "Z02")
                        Check(p.net==(job.Id=="Z01" ? level<6?120:level<12?90:60 : level<6?300:level<12?225:150),"third-draft discount tier");
                    var price=result.Get<float>("requestedThingMarketValue");
                    var value=result.Get<float>("rewardValue");
                    var factor=result.Get<float>("wealthRewardValueFactor");
                    Note($"ORDER {p.key} level={level} n={p.net} price={price} reward={value} factor={factor}");
                    Check(Math.Abs(price-p.order.GetStatValueAbstract(StatDefOf.MarketValue)*p.net)<.01f &&
                        value>=price*factor*1.49f && value<=price*factor*2.11f && q.description.ToString().Contains(p.net.ToString()),"net card, valuation and reward");
                }
                AcceptCloud(q);
            }
            Note($"{p.key} {p.route} {q.State} objective={p.objective} reward={p.reward}");
            Check(!p.objective.NullOrEmpty() && q.State==QuestState.Ongoing && !p.paid,"ongoing "+p.key);
            return q;
        }
        static void SendCloud(string signal)=>Find.SignalManager.SendSignal(new Signal(signal));
        static void SettleStory(Quest q,int level=12)
        {
            var f=CloudFaith.Instance;
            var p=q.GetFirstPartOfType<QuestPart_CloudStory>();
            int before=f.faith;
            switch(p.route)
            {
                case "A":
                    DeliverNet(q,p,level);break;
                case "B":
                    var site=Find.WorldObjects.Sites.Single(t=>t.questTags?.Contains($"Quest{q.id}.site")==true);
                    Check(GetOrGenerateMapUtility.GetOrGenerateMap(site.Tile,new IntVec3(125,1,125),null)!=null,"bandit map generated");
                    SendCloud(p.objective);
                    break;
                case "F":case "G":case "I":
                    var gate=q.PartsListForReading.OfType<QuestPart_PassAll>().Single(a=>a.outSignal==p.objective);
                    foreach(string tag in gate.inSignals.ToList()){
                        Check(!p.objectiveMet && !p.paid,"waiting for "+tag);
                        SendCloud(tag);
                    }
                    var delay=q.PartsListForReading.OfType<QuestPart_Delay>().First(d=>d.inSignalEnable==p.objective);
                    Check(p.objectiveMet && !p.paid && delay.delayTicks==300,"clearance before native delay "+p.key);
                    At(Now+299);delay.QuestPartTick();
                    Check(!p.paid,"reward still pending at 299");
                    At(Now+1);delay.QuestPartTick();
                    break;
                case "K":
                    var filter=q.PartsListForReading.OfType<QuestPart_Filter_AnyOnTransporter>().First(x=>x.pawns.Count==1);
                    var commander=filter.pawns.Single();
                    var transporter=filter.transporter.TryGetComp<CompTransporter>().GetDirectlyHeldThings();
                    if (commander.Spawned) commander.DeSpawn();
                    Check(transporter.TryAddOrTransfer(commander,1)==1,"commander aboard without escort");
                    SendCloud($"Quest{q.id}.rescueShuttle.SentUnsatisfied");
                    Check(p.partial && p.objectiveMet,"native partial-rescue success branch");
                    break;
                case "D":
                    var beg=q.GetFirstPartOfType<QuestPart_BegForItems>();
                    Check(beg.thingDef==p.order && beg.amount==p.net && (p.order==ThingDefOf.MedicineHerbal ||
                        p.order==ThingDefOf.MedicineIndustrial),"medicine only and same count");
                    SendCloud(p.objective);
                    if (!q.Historical) q.End(QuestEndOutcome.Success,false);
                    break;
                default:
                    SendCloud(p.objective);
                    break;
            }
            Note($"RESULT {p.key} state={q.State} observed={p.objectiveMet} paid={p.paid} delta={f.faith-before}");
            Check(p.paid && f.faith==before+p.prize && f.completed.Contains(p.key.Substring(0,3)) && f.rewarded.Contains(q.id),"one payment "+p.key);
            p.Award();
            Check(f.faith==before+p.prize,"duplicate blocked");
            if(!q.Historical)q.End(QuestEndOutcome.Unknown,false);
        }
        static int edgesId,edgesBalance;
        static bool EdgesAudit()
        {
            var f=CloudFaith.Instance;
            CloudJob Job(string id)=>CloudJob.All.Single(j=>j.Id==id);
            if (phase==0)
            {
                PrepareCloud();
                edgesBalance=f.faith;
                Check(Job("H03").Route(true,false)=='A',"no empire variant with Royalty enabled");
                Find.Storyteller.difficulty.allowViolentQuests=false;
                Check(!new CloudOffer(Job("J03"),Witness(Job("J03")),map).Available(),"violence disabled");
                Find.Storyteller.difficulty.allowViolentQuests=true;
                foreach(string id in new[]{"H01","J01"})
                {
                    var j=Job(id);
                    var o=new CloudOffer(j,Witness(j),map);
                    int pawns=map.mapPawns.AllPawnsSpawned.Count,sites=Find.WorldObjects.Sites.Count;
                    Check(o.TryCreate(out var declined) && declined.GetFirstPartOfType<QuestPart_CloudStory>().invitation,"opt-in "+id);
                    f.Publish(declined);declined.End(QuestEndOutcome.InvalidPreAcceptance,false);
                    Check(pawns==map.mapPawns.AllPawnsSpawned.Count && sites==Find.WorldObjects.Sites.Count && f.faith==edgesBalance,
                        "declining creates no site or visitors "+id);
                    At(Now+2);
                }
                var d=RollStory(Job("J01"));
                d.End(QuestEndOutcome.Success,false);
                Check(f.faith==edgesBalance && f.completed.Count==0,"empty-handed departures do not pay");
                var h=RollStory(Job("H01"));
                SendCloud($"Quest{h.id}.site.MapRemoved");
                Check(h.Historical && f.faith==edgesBalance && f.completed.Count==0,"leaving ancient complex is not success");
                var a=RollStory(Job("Z03"));
                var b=RollStory(Job("J04"));
                var pa=a.GetFirstPartOfType<QuestPart_CloudStory>();
                SendCloud($"Quest{b.id}.site.Destroyed");
                Check(!pa.objectiveMet && !a.Historical && f.faith==edgesBalance,"wrong bandit camp and destruction alone");
                if(!b.Historical)b.End(QuestEndOutcome.Unknown,false);
                a.End(QuestEndOutcome.Unknown,false);
                foreach(var id in new[]{"J05","H02"})
                {
                    Quest stopped=RollStory(Job(id));
                    var observer=stopped.GetFirstPartOfType<QuestPart_CloudStory>();
                    observer.Observe(observer.reward);
                    stopped.End(QuestEndOutcome.Unknown,false);
                    Check(!observer.paid && f.faith==edgesBalance,"reward without clearance and unknown end "+id);
                }
                var q=RollStory(Job("J05"));
                var part=q.GetFirstPartOfType<QuestPart_CloudStory>();
                edgesId=q.id;
                var gate=q.PartsListForReading.OfType<QuestPart_PassAll>().Single(x=>x.outSignal==part.objective);
                SendCloud(gate.inSignals[0]);
                Check(!part.objectiveMet && !part.paid && f.HasRequest,"not yet cleared final lord");
                Save(1,"CloudPending");return false;
            }
            Bind();
            var active=f.request.GetFirstPartOfType<QuestPart_CloudStory>();
            Check(f.request.id==edgesId && active.author.name=="明月" && active.key=="J05","same story identity after load");
            if(phase==1)
            {
                Check(f.HasRequest && !active.objectiveMet && !active.paid && f.faith==edgesBalance,"mid-raid state");
                var gate=f.request.PartsListForReading.OfType<QuestPart_PassAll>().Single(x=>x.outSignal==active.objective);
                SendCloud(gate.inSignals[1]);
                Check(active.objectiveMet && !active.paid,"reward pending after final lord");
                Save(2,"RewardPending");return false;
            }
            if(phase==2)
            {
                var delay=f.request.PartsListForReading.OfType<QuestPart_Delay>().Single(d=>d.inSignalEnable==active.objective);
                At(Now+300);delay.QuestPartTick();
                Check(active.paid && f.faith==edgesBalance+24,"restored delayed payment");
                Save(3,"RewardPaid");return false;
            }
            active.Award();
            SendCloud(active.reward);
            Check(active.paid && f.faith==edgesBalance+24 && f.rewarded.Count(x=>x==edgesId)==1 && f.completed.Single()=="J05",
                "reward deduplicated after completed save");
            if(phase==3){Save(4,"RewardRepeated");return false;}
            return true;
        }
        static bool CloudAudit()
        {
            var f=CloudFaith.Instance;
            if(phase==0)
            {
                PrepareCloud();
                foreach(var job in CloudJob.All)
                {
                    Check(job.Weight(Witness(job))>0 && (job.Weight(Witness(job,-1))>0)==(job.Id is "Z01" or "Z02"),"disabled skills "+job.Id);
                    foreach(int level in job.Id is "Z01" or "Z02"?new[]{5,6,11,12}:new[]{12})
                    {
                        if (level!=5 && job.Id is "Z01" or "Z02") f.completed.Remove(job.Id);
                        var q=RollStory(job,level);
                        SettleStory(q,level);
                    }
                }
                Check(f.completed.Count==12 && f.completed.Distinct().Count()==12,"all twelve story ids");
                return true;
            }
            return true;
        }
    }
}
