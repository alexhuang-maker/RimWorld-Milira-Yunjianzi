using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CloudFaith
    {
        internal Settlement Nearby(Map home)
        {
            if (!CanDepart(home)) return null;
            return Find.WorldObjects.SettlementBases.Where(t=>t.Visitable && t.Faction!=null &&
                !t.Faction.IsPlayer && t.Faction.def.humanlikeFaction && !t.Faction.HostileTo(Faction.OfPlayer) &&
                t.Tile.Layer==home.Tile.Layer && Find.WorldGrid.ApproxDistanceInTiles(home.Tile,t.Tile)<=26)
                .Select(t=>(town:t,dist:Find.WorldGrid.TraversalDistanceBetween(home.Tile,t.Tile,false,26)))
                .Where(x=>x.dist<=25 && Find.WorldReachability.CanReach(home.Tile,x.town.Tile))
                .OrderBy(x=>x.dist>12).ThenBy(x=>x.town.ID==lastTown).ThenBy(x=>Rand.Value)
                .Select(x=>x.town).FirstOrDefault();
        }

        internal bool RequestTown(Map home)
        {
            Settlement town=Nearby(home);
            string kind="山下大旱";
            if (town!=null)
            {
                float roll=Rand.Value;
                if (roll<.6f && Find.Storyteller.difficulty.allowViolentQuests)
                {
                    var choices=new List<string>{"夜路","商路断绝"};
                    if (missions.Count>0) choices.Add("山门之外");
                    if (Realm>=4) choices.AddRange(new[]{"地底有声","铁雨"});
                    kind=choices.RandomElement();
                }
                else if (roll>=.9f && Realm>=4 && !completed.Contains("一炷香") &&
                         Find.Storyteller.difficulty.allowViolentQuests) kind="一炷香";
                else if (Rand.Bool) kind="草药告急";
                lastTown=town.ID;
            }
            var part=new QuestPart_CloudPetition();
            if (!part.Plan(home,town,kind) && !part.Plan(home,town,"山下大旱")) return false;
            Publish(Invitation(home,part.kind,part.Card,part));
            return true;
        }
    }

    public sealed class SitePartWorker_CloudHive : SitePartWorker
    {
        public override void PostMapGenerate(Map map)
        {
            base.PostMapGenerate(map);
            if (CloudFaith.Instance?.request?.GetFirstPartOfType<QuestPart_CloudPetition>() is not { } p ||
                map.Parent!=p.site || p.hive!=null) return;
            var spot=GenRadial.RadialCellsAround(map.Center,35f,true).FirstOrDefault(c=>c.InBounds(map) &&
                c.Standable(map) && !c.Fogged(map) && c.GetEdifice(map)==null && c.GetFirstPawn(map)==null);
            if (spot==default) return;
            p.hive=HiveUtility.SpawnHive(spot,map,spawnInsectsImmediately:true,canSpawnHives:false);
            p.hivePlaced=true;
        }
    }

    public sealed class QuestPart_CloudPetition : QuestPart_RequirementsToAccept
    {
        internal string kind;
        private int townId=-1,home,deadline;
        private Faction issuer,enemy;
        private float points;
        internal Site site;
        internal Thing hive;
        internal bool hivePlaced;
        internal Pawn captive;
        private bool waive,paid,entered;
        private Map Home=>Find.Maps.FirstOrDefault(m=>m.uniqueID==home && m.IsPlayerHome);
        private Settlement Town=>townId<0?null:Find.WorldObjects.SettlementBases.FirstOrDefault(t=>t.ID==townId);
        private bool Lost=>townId>=0 && (Town==null || issuer==null || Town.Faction!=issuer || issuer.HostileTo(Faction.OfPlayer));
        internal bool Aid=>kind is "山下大旱" or "草药告急";
        private bool Large=>kind is "铁雨" or "地底有声";
        private bool Rescue=>kind=="一炷香";
        private int Days=>Aid?5:10;
        private string TownLabel=>Town?.Label??"行旅营地";
        private ThingDef Product=>kind=="山下大旱"?ThingDef.Named("RawRice"):ThingDefOf.MedicineHerbal;
        private int Need=>kind=="山下大旱"?150:12;
        private string DefName=>kind switch {
            "夜路"=>"Manhunters","地底有声"=>"YJZ_CloudHive","铁雨"=>"MechCluster",_=>"BanditCamp"
        };
        private (int pay,int goodwill,int silver) Reward(bool refuse)
        {
            var r=Rescue?(refuse?(100,15,0):(50,8,0)):Large?(refuse?(50,12,0):(30,6,500)):
                Aid?(refuse?(10,4,0):(5,2,100)):(refuse?(20,8,0):(10,4,250));
            return (r.Item1,issuer==null?0:r.Item2,r.Item3);
        }

        internal bool Plan(Map map,Settlement sender,string task)
        {
            kind=task;
            townId=sender?.ID??-1;
            issuer=sender?.Faction;
            home=map.uniqueID;
            points=StorytellerUtility.DefaultThreatPointsNow(map)*(Large || Rescue ? 1f : .6f);
            if (Aid) return true;
            if (sender==null || !CloudFaith.CanDepart(map) || !Find.Storyteller.difficulty.allowViolentQuests) return false;
            var part=DefDatabase<SitePartDef>.GetNamedSilentFail(DefName);
            if (part==null || !part.Worker.IsAvailable() || points<part.minThreatPoints) return false;
            if (DefName=="BanditCamp")
            {
                enemy=Find.FactionManager.RandomEnemyFaction(allowNonHumanlike:false);
                if (enemy==null || !part.FactionCanOwn(enemy)) return false;
            }
            if (kind=="铁雨" && (!ModsConfig.RoyaltyActive || Faction.OfMechanoids==null)) return false;
            if (kind=="地底有声" && Faction.OfInsects==null) return false;
            return Tile(out _);
        }

        private bool Tile(out PlanetTile tile)
        {
            var map=Home;
            tile=PlanetTile.Invalid;
            return map!=null && TileFinder.TryFindNewSiteTile(out tile,map.Tile,2,10,layer:map.Tile.Layer,
                validator:t=>t!=Town?.Tile && Find.WorldReachability.CanReach(map.Tile,t) &&
                (kind!="夜路" || ManhunterPackGenStepUtility.TryGetAnimalsKind(points,t,out _)));
        }

        private string Terms(bool refuse)
        {
            var r=Reward(refuse);
            return $"{(refuse?"分文不取":"收下谢礼")} · 香火 +{r.pay}"+
                (issuer==null?"":$" · 好感 +{r.goodwill}")+(r.silver>0?$" · 白银 ×{r.silver}":Rescue&&!refuse?" · 工业医药 ×3":"");
        }
        internal string Card
        {
            get
            {
                string body=kind switch {
                    "夜路"=>CloudText.Night,"山下大旱"=>CloudText.Drought,"山门之外"=>CloudText.Refuge,
                    "一炷香"=>CloudText.Rescue,"草药告急"=>"聚落伤病积压、药柜见底，交付草药 12 份。",
                    "商路断绝"=>"流匪卡死补给线，远征清剿劫匪营地。","地底有声"=>"旧矿道深处传出异响，摧毁指定虫巢。",
                    _=>"高轨坠落的旧世防卫节点苏醒，清除机械据点。"
                };
                string goal=kind switch {
                    "山下大旱"=>"本图交付 150 单位生米，或消耗当前灵力上限的 15% 行雨。",
                    "草药告急"=>"本图交付草药 12 份。","夜路"=>"清剿临时地点的食人兽群。",
                    "一炷香"=>"在临时营地解救指定人质并使其安全离场。人质死亡则任务失败。",
                    "地底有声"=>"摧毁指定虫巢。","铁雨"=>"清除机械据点。",_=>"清除附近追兵营地。"
                };
                string origin=issuer==null?"行旅求助":$"{TownLabel} · {issuer.Name} · 距家园 {Find.WorldGrid.TraversalDistanceBetween(Home.Tile,Town.Tile,false)} 格";
                return body.Replace("{聚落}",TownLabel)+"\n\n"+origin+"\n"+goal+
                    (Aid?"":$"\n威胁约 {points:0} 点 · {enemy?.Name??kind}")+
                    $"\n待接 5 天，接取后 {Days} 天内完成。\n\n{Terms(false)}\n{Terms(true)}";
            }
        }

        public override bool ShowInRequirementBox=>false;
        public override AcceptanceReport CanAccept()=>Home!=null && !Lost &&
            (Aid || CloudFaith.CanDepart(Home) && (enemy==null || enemy.HostileTo(Faction.OfPlayer)));
        public override IEnumerable<GlobalTargetInfo> QuestLookTargets
        {
            get
            {
                if (site?.Spawned==true) yield return site;
                else if (Town!=null) yield return Town;
                else if (Home!=null) yield return Home.Parent;
            }
        }
        public override string DescriptionPart=>quest.State==QuestState.Ongoing ?
            Terms(waive)+" · 剩余 "+Math.Max(0,deadline-CloudFaith.Now).ToStringTicksToPeriod():null;

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            if (quest.State!=QuestState.Ongoing || paid) return;
            if (signal.tag==quest.InitiateSignal)
            {
                if (!CanAccept().Accepted) { Cancel(); return; }
                deadline=CloudFaith.Now+Days*GenDate.TicksPerDay;
                if (Aid) return;
                if (!Tile(out var tile)) { Cancel(); return; }
                var parts=new List<SitePartDef>{DefDatabase<SitePartDef>.GetNamed(DefName)};
                if (Rescue) parts.Insert(0,DefDatabase<SitePartDef>.GetNamed("PrisonerWillingToJoin"));
                site=SiteMaker.MakeSite(parts,tile,enemy,threatPoints:points);
                site.customLabel=kind;
                if (Rescue)
                {
                    var args=new PawnGenerationRequest(PawnKindDefOf.Slave,enemy,PawnGenerationContext.NonPlayer,tile,
                        forceGenerateNewPawn:true,fixedGender:Gender.Male,developmentalStages:DevelopmentalStage.Adult);
                    captive=PawnGenerator.GeneratePawn(args);
                    captive.guest.SetGuestStatus(enemy,GuestStatus.Prisoner);
                    var holder=site.parts[0];
                    holder.things=new ThingOwner<Pawn>(holder,true);
                    holder.things.TryAdd(captive);
                }
                QuestUtility.AddQuestTag(site,$"Quest{quest.id}.cloudSite");
                Find.WorldObjects.Add(site);
                Messages.Message(kind,site,MessageTypeDefOf.NeutralEvent,quest);
                return;
            }
            if (site==null || Rescue || kind=="地底有声") return;
            if (signal.tag==$"Quest{quest.id}.cloudSite.AllEnemiesDefeated" && site.HasMap) Finish();
        }
        public override void Notify_PawnKilled(Pawn pawn,DamageInfo? dinfo)
        {
            if (pawn==captive && !quest.Historical) quest.End(QuestEndOutcome.Fail);
        }
        public override void Cleanup()
        {
            // Never remove a loaded map or anyone's way out of it.
            if (site?.Spawned==true && !site.HasMap && !entered) site.Destroy();
            if (site?.Spawned!=true) site=null;
            if (hive?.Destroyed==true) hive=null;
        }
        private void Cancel()=>quest.End(quest.EverAccepted?QuestEndOutcome.Unknown:QuestEndOutcome.InvalidPreAcceptance,false);
        internal void Check()
        {
            if (quest.Historical) return;
            if (Lost || Home==null) { Cancel();return; }
            if (quest.State!=QuestState.Ongoing) return;
            if (CloudFaith.Now>=deadline) { quest.End(QuestEndOutcome.Fail);return; }
            if (Aid) return;
            if (site?.HasMap==true) entered=true;
            if (Rescue && entered && captive is {Dead:false,IsPrisoner:false} && (captive.IsCaravanMember() ||
                captive.Spawned && captive.Map.IsPlayerHome)) {Finish();return;}
            if (kind=="地底有声" && hivePlaced && hive?.Destroyed==true && site?.HasMap==true) {Finish();return;}
            if (site?.Spawned!=true || Rescue && (captive==null || captive.Dead)) quest.End(QuestEndOutcome.Fail);
        }
        internal bool Supply(bool rain)
        {
            if (!Aid || !Current || !CloudFaith.Instance.Active) return false;
            if (rain)
            {
                var c=CloudFaith.Instance.founder.TryGetComp<CompYunjianziCultivation>();
                if (kind!="山下大旱" || c.Energy<c.EnergyMax*.15f) return false;
                c.Energy-=c.EnergyMax*.15f;
            }
            else
            {
                var stock=Home.listerThings.ThingsOfDef(Product).Where(t=>t.Spawned && !t.IsForbidden(Faction.OfPlayer)
                    && !t.Position.Fogged(Home) && t.GetRotStage()==RotStage.Fresh &&
                    !Home.reservationManager.IsReservedByAnyoneOf(t,Faction.OfPlayer) && t.questTags.NullOrEmpty()).ToList();
                if (stock.Sum(t=>t.stackCount)<Need) return false;
                int left=Need;
                foreach(var t in stock)
                {
                    int n=Math.Min(left,t.stackCount);
                    t.SplitOff(n).Destroy();
                    if ((left-=n)==0) break;
                }
            }
            Finish(rain);
            return true;
        }
        private bool Current=>quest.State==QuestState.Ongoing && !paid && CloudFaith.Now<deadline && !Lost && Home!=null;
        private void Finish(bool rain=false)
        {
            if (!Current) return;
            var f=CloudFaith.Instance;
            if (f.rewarded.Contains(quest.id)) return;
            f.rewarded.Add(quest.id);
            paid=true;
            if (Rescue) f.completed.Add(kind);
            var r=Reward(waive);
            f.faith+=r.pay;
            f.Record("山下来信",r.pay);
            if (issuer?.CanChangeGoodwillFor(Faction.OfPlayer,r.goodwill)==true)
                issuer.TryAffectGoodwillWith(Faction.OfPlayer,r.goodwill,reason:HistoryEventDefOf.QuestGoodwillReward);
            if (r.silver>0) f.QueueGoods(home,ThingDefOf.Silver,r.silver);
            if (Rescue && !waive) f.QueueGoods(home,ThingDefOf.MedicineIndustrial,3);
            string end=kind switch {
                "山下大旱"=>rain?CloudText.RainDone:CloudText.RiceDone,"夜路"=>CloudText.NightDone,
                "一炷香"=>CloudText.RescueDone,"山门之外"=>CloudText.RefugeDone,_=>kind+" · 已完成"
            };
            quest.End(QuestEndOutcome.Success,false);
            Find.LetterStack.ReceiveLetter(kind,end.Replace("{聚落}",TownLabel)+"\n\n"+Terms(waive),LetterDefOf.PositiveEvent,null,null,quest);
        }

        internal void Buttons(Rect area,ref float y)
        {
            if (quest.Historical) return;
            y+=12f;
            float top=y, width=Math.Min(182,(area.width-20)/3);
            bool Click(int i,string text)=>Widgets.ButtonText(new Rect(area.x+i*(width+5),top,width,36),text);
            if (quest.State==QuestState.NotYetAccepted)
            {
                bool accept=Click(0,"应允 · 收下谢礼");
                if (accept || Click(1,"应允 · 分文不取"))
                {
                    if (QuestUtility.CanAcceptQuest(quest).Accepted) { waive=!accept; quest.Accept(null); }
                    else Messages.Message("当前无法应允。",MessageTypeDefOf.RejectInput,false);
                }
                if (Click(2,"婉拒")) Cancel();
            }
            else if (Aid)
            {
                bool goods=Click(0,$"交付{Product.label} ×{Need}");
                if (goods || kind=="山下大旱" && Click(1,"行雨 · 灵力 15%"))
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(goods?$"交付{Product.label} ×{Need}？":"消耗灵力上限的 15% 行雨？",()=>{
                        if (!Supply(!goods)) Messages.Message("物资或灵力不足，或来信已失效。",MessageTypeDefOf.RejectInput,false);
                    }));
            }
            else if (site?.Spawned==true && Click(0,"查看地点")) CameraJumper.TryJump(site);
            y+=44f;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref kind,"kind");
            Scribe_Values.Look(ref home,"home");
            Scribe_Values.Look(ref townId,"town",-1);
            Scribe_Values.Look(ref deadline,"deadline");
            Scribe_Values.Look(ref points,"points");
            Scribe_Values.Look(ref waive,"waive");
            Scribe_Values.Look(ref paid,"paid");
            Scribe_Values.Look(ref entered,"entered");
            Scribe_Values.Look(ref hivePlaced,"hivePlaced");
            Scribe_References.Look(ref issuer,"issuer");
            Scribe_References.Look(ref enemy,"enemy");
            Scribe_References.Look(ref site,"site");
            Scribe_References.Look(ref captive,"captive");
            Scribe_References.Look(ref hive,"hive");
        }
    }

    [HarmonyPatch(typeof(MainTabWindow_Quests),"DoAcceptButton")]
    internal static class CloudActions
    {
        private static void Postfix(Rect innerRect,ref float curY,Quest ___selected)
        {
            if (___selected?.State==QuestState.NotYetAccepted &&
                ___selected.GetFirstPartOfType<QuestPart_CloudShelter>() is { } shelter)
            {
                if(Widgets.ButtonText(new Rect(innerRect.x,curY,154,32),"谢绝收留"))
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("谢绝后，这次求援不会再出现。确定谢绝？",shelter.Decline));
                curY+=39;
            }
        }
        private static bool Prefix(Rect innerRect,ref float curY,Quest ___selected)
        {
            if (___selected?.GetFirstPartOfType<QuestPart_CloudPetition>() is not { } action) return true;
            action.Buttons(innerRect,ref curY);
            return false;
        }
    }
}
