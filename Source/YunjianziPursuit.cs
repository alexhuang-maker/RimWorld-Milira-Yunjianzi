using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace Yunjianzi
{
    public sealed class ScenPart_YunjianziPursuit : ScenPart
    {
        public override string Summary(Scenario scen) => "承名后，魔神会循迹寻找你的驻地。迁居能暂避追兵，摧毁五处节点可结束追杀。";
    }

    public sealed class YunjianziPursuitSettings : Def
    {
        public int raidInterval = 30000, retryInterval = 2500, defenseTicks = 180000;
        public int surfaceBars = 3, spaceBars = 5, surfaceWaves = 2, spaceWaves = 3;
        public int waveInterval = 30000;
    }

    public sealed class YunjianziNodeState : IExposable
    {
        public int index, barsBroken, hitPoints = -1, defenseUntil, nextWave;
        public bool defending, complete, arrivalSeen;
        public YunjianziNodeBattleStage battleStage;
        public bool entityBossSpawned;
        public bool entityBossDefeated;
        public Pawn entityBoss;
        public MapParent site;
        public Quest quest;
        public Faction faction;
        public string blocked;
        public List<YunjianziWave> waves = new List<YunjianziWave>();
        public void ExposeData()
        {
            Scribe_Values.Look(ref index, "index"); Scribe_Values.Look(ref barsBroken, "barsBroken");
            Scribe_Values.Look(ref hitPoints, "hitPoints", -1); Scribe_Values.Look(ref defenseUntil, "defenseUntil");
            Scribe_Values.Look(ref nextWave, "nextWave"); Scribe_Values.Look(ref defending, "defending");
            Scribe_Values.Look(ref battleStage, "battleStage");
            Scribe_Values.Look(ref arrivalSeen, "arrivalSeen");
            Scribe_Values.Look(ref complete, "complete"); Scribe_Values.Look(ref blocked, "blocked");
            Scribe_Values.Look(ref entityBossSpawned, "entityBossSpawned");
            Scribe_Values.Look(ref entityBossDefeated, "entityBossDefeated");
            Scribe_References.Look(ref entityBoss, "entityBoss");
            Scribe_References.Look(ref site, "site"); Scribe_References.Look(ref faction, "faction");
            Scribe_References.Look(ref quest, "quest");
            Scribe_Collections.Look(ref waves, "waves", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && waves == null) waves = new List<YunjianziWave>();
        }
    }
    public sealed class YunjianziWave : IExposable
    {
        public string id;
        public int scheduled, executed, attempts;
        public float points;
        public Faction faction;
        public bool success;
        public PawnGroupKindDef groupKind;
        public List<Pawn> enemies = new List<Pawn>();
        public void ExposeData()
        {
            Scribe_Values.Look(ref id,"id"); Scribe_Values.Look(ref scheduled,"scheduled");
            Scribe_Values.Look(ref executed,"executed"); Scribe_Values.Look(ref attempts,"attempts");
            Scribe_Values.Look(ref points,"points"); Scribe_Values.Look(ref success,"success");
            Scribe_References.Look(ref faction,"faction");
            Scribe_Defs.Look(ref groupKind,"groupKind");
            Scribe_Collections.Look(ref enemies,"enemies",LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && enemies == null) enemies = new List<Pawn>();
        }
    }

    public sealed partial class GameComponent_YunjianziPursuit : GameComponent
    {
        public Pawn target, companion;
        public bool enabled, initialized, locked, warned, revealed, spaceRevealed, finished;
        public int cycleStart, nextRaid, nextReminder, nextSiteTry;
        public PlanetTile residence = PlanetTile.Invalid;
        public List<YunjianziNodeState> nodes = new List<YunjianziNodeState>();
        public static readonly string[] Names = {"曲理圣所", "葬星碑庭", "吞日魔枢", "万劫魔巢", "终焉界楔"};
        public static readonly string[] NodeDefNames = {"YJZ_PursuitNode_SunlessNexus", "YJZ_PursuitNode_StarTombSeal", "YJZ_PursuitNode_WorldDevouringAbyss", "YJZ_PursuitNode_MyriadDoomNest", "YJZ_PursuitNode_FinalRiftAnchor"};
        public static string QuestTitle(int index) => "摧毁" + Names[index];
        public static GameComponent_YunjianziPursuit Instance => Current.Game?.GetComponent<GameComponent_YunjianziPursuit>();
        public static YunjianziPursuitSettings Settings => DefDatabase<YunjianziPursuitSettings>.GetNamed("YJZ_PursuitSettings");
        public static int Now => Find.TickManager.TicksGame;

        public GameComponent_YunjianziPursuit(Game game) { }
        public override void ExposeData()
        {
            Scribe_References.Look(ref target,"yjz_target"); Scribe_References.Look(ref companion,"yjz_companion");
            Scribe_Values.Look(ref enabled,"yjz_enabled"); Scribe_Values.Look(ref initialized,"yjz_initialized");
            Scribe_Values.Look(ref cycleStart,"yjz_cycleStart"); Scribe_Values.Look(ref nextRaid,"yjz_nextRaid");
            Scribe_Values.Look(ref nextReminder,"yjz_nextReminder"); Scribe_Values.Look(ref nextSiteTry,"yjz_nextSiteTry");
            Scribe_Values.Look(ref locked,"yjz_locked"); Scribe_Values.Look(ref warned,"yjz_warned");
            Scribe_Values.Look(ref revealed,"yjz_revealed"); Scribe_Values.Look(ref spaceRevealed,"yjz_spaceRevealed");
            Scribe_Values.Look(ref finished,"yjz_finished");
            Scribe_Values.Look(ref spaceUnavailableNotified,"yjz_spaceUnavailableNotified");
            Scribe_Values.Look(ref residence,"yjz_residence",PlanetTile.Invalid);
            Scribe_Collections.Look(ref nodes,"yjz_nodes",LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && nodes == null) nodes = new List<YunjianziNodeState>();
            ExposeExpedition();
        }
        public static string Text(string key) => ("YJZ_Story_"+key).Translate();
        public void Letter(string title, string text, LookTargets look = null)
        { Find.LetterStack.ReceiveLetter(title,text,LetterDefOf.NeutralEvent,look ?? new LookTargets(target)); }
        private void TrackingLetter(string kind)
        {
            string prefix = target?.TryGetComp<CompYunjianziCultivation>()?.Realm >= 3 ? "Late" : "Early";
            string body=Text(prefix+kind);
            if(kind=="Warning")
            {
                int remaining=Math.Max(0,YunjianziPursuitRules.LockTick(cycleStart,SurfaceDone)-Now);
                body+="\n\n距驻地暴露还剩 "+remaining.ToStringTicksToPeriod(allowSeconds:false)+"。";
            }
            Letter(Text(prefix+kind+"Title"),body);
        }
        private bool DedicatedScenario()
        {
            Scenario s=Find.Scenario;
            return s != null && (s.AllParts.Any(p=>p is ScenPart_YunjianziPursuit) ||
                (s.name == "云间子·孤云异象" && s.AllParts.Any(p=>p is ScenPart_YunjianziSoleColonist)
                 && s.AllParts.Any(p=>p is ScenPart_YunjianziStartingShenji)));
        }
        private void Initialize()
        {
            if (!DedicatedScenario()) return;
            // Remove only our original scenario's join restrictions, never other scenarios.
            var parts=AccessTools.Field(typeof(Scenario),"parts").GetValue(Find.Scenario) as List<ScenPart>;
            string[] joins={"WandererJoin","StrangerInBlackJoin","GameEndedWanderersJoin","CreepJoinerJoin","CreepJoinerJoin_Metalhorror"};
            parts?.RemoveAll(p=>p is ScenPart_DisableIncident d && joins.Contains(d.Incident?.defName));
            target=Find.Maps.SelectMany(m=>m.mapPawns.AllPawns).FirstOrDefault(YunjianziSoleColonistUtility.IsYunjianzi);
            if (target == null) return;
            if (target.TryGetComp<CompYunjianziCultivation>()?.AwaitingInheritance == true) return;
            enabled=initialized=true;
            ResetCycle(target.Map?.Tile ?? PlanetTile.Invalid, false);
        }
        private void ResetCycle(PlanetTile tile, bool notify)
        {
            residence=tile; cycleStart=Now; locked=warned=false;
            nextRaid=YunjianziPursuitRules.LockTick(cycleStart,SurfaceDone);
            nextReminder=nextRaid+8*GenDate.TicksPerDay;
            if(notify)
            {
                target?.TryGetComp<CompYunjianziCultivation>()?.RememberMoment("迁入新驻地后，魔神暂时失去了我的踪迹。");
                TrackingLetter("Move");
            }
        }
        public override void GameComponentTick()
        {
            // A map may be generated long before its first visitor steps onto it.
            if (enabled && !finished && Now % 10 == 0) TryAnnounceArrival();
            if (Now%250!=0) return;
            if (!initialized) Initialize();
            RefreshNarrative();
            TrackVoyage();
            if (!enabled || finished) return;
            foreach(var node in nodes.ToList()) TickNode(node);
            if (finished) return;
            Map map=target != null && !target.Dead && target.Faction==Faction.OfPlayer ? target.MapHeld : null;
            if (map == null || !target.Spawned) return;
            bool atResidence=IsPursuitResidence(map);
            if(atResidence && map.Tile!=residence) ResetCycle(map.Tile,true);
            TryProgress(map);
            if(!atResidence)return;
            ArriveHome();
            int warning=YunjianziPursuitRules.WarningTick(cycleStart,SurfaceDone);
            int lockTick=YunjianziPursuitRules.LockTick(cycleStart,SurfaceDone);
            if (!locked && Now>=lockTick)
            {
                warned=true; locked=true; nextRaid=Now; TrackingLetter("Lock");
                if(nextReminder<=Now)nextReminder=Now+9*GenDate.TicksPerDay;
            }
            else if (!warned && Now>=warning) { warned=true; TrackingLetter("Warning"); }
            else if (locked && Now>=nextReminder) { TrackingLetter("Reminder"); nextReminder=Now+9*GenDate.TicksPerDay; }
            if (!locked || Now<EarliestRaid) return;
            var wave=new YunjianziWave {id="pursuit-"+Now,scheduled=Now};
            bool ok=FireWave(map,wave,null);
            nextRaid=Now+(ok?Settings.raidInterval:Settings.retryInterval);
        }
        internal bool IsPursuitResidence(Map map) => map!=null && map.IsPlayerHome && !nodes.Any(n=>n.site==map.Parent);
        private void TryProgress(Map map)
        {
            int realm=target.TryGetComp<CompYunjianziCultivation>()?.Realm ?? 0;
            if(realm<4) return;
            int index=NextDestination();
            bool orbit=!IsSurface(index);
            if(index<0 || nodes.Any(n=>!n.complete && n.site!=null && !n.site.Destroyed) || Now<nextSiteTry) return;
            nextSiteTry=Now+Settings.retryInterval;
            if(orbit)
            {
                if(realm<5 || !SurfaceDone) return;
                if(!ModsConfig.OdysseyActive) { if(!spaceUnavailableNotified) { Letter("天外远征需要 Odyssey","地表两处邪阵已毁，余下三处位于轨道。当前未启用 Odyssey，无法开启天外远征。启用后还需准备能抵达轨道的飞船。"); spaceUnavailableNotified=true; } return; }
            }
            PlanetLayer layer=null;
            if(orbit && !Find.WorldGrid.TryGetFirstAdjacentLayerOfDef(map.Tile,PlanetLayerDefOf.Orbit,out layer))
            { if(map.Tile.LayerDef==PlanetLayerDefOf.Orbit) layer=map.Tile.Layer; else return; }
            PlanetTile tile;
            if(!TileFinder.TryFindNewSiteTile(out tile,map.Tile,3,20,canBeSpace:orbit,layer:layer))
            { Log.Warning("[Yunjianzi] No reachable node site; retry scheduled."); return; }
            var site=(MapParent)WorldObjectMaker.MakeWorldObject(DefDatabase<WorldObjectDef>.GetNamed(!orbit?"YJZ_SurfaceNodeSite":"YJZ_SpaceNodeSite"));
            site.Tile=tile;
            var state=nodes.FirstOrDefault(n=>n.index==index);
            if(state==null) {state=new YunjianziNodeState{index=index};nodes.Add(state);}
            state.site=site;
            Find.WorldObjects.Add(site);
            if(state.quest==null)
            {
                state.quest=Quest.MakeRaw();
                state.quest.root=DefDatabase<QuestScriptDef>.GetNamed("YJZ_NodeQuest");
                state.quest.name=QuestTitle(index);state.quest.description=QuestBody(index);
                state.quest.AddPart(new QuestPart_YunjianziNode{nodeIndex=index});
                state.quest.SetInitiallyAccepted();Find.QuestManager.Add(state.quest);
            }
            AnnounceDiscovery(state, orbit);
        }
        public YunjianziNodeState State(MapParent parent) => nodes.FirstOrDefault(n=>n.site==parent);
        private void CompleteNode(YunjianziNodeState n)
        {
            if(n.complete)return;
            n.battleStage=YunjianziNodeBattleStage.Complete;n.defending=false;n.barsBroken=2;
            n.complete=true;
            if (n.quest != null) n.quest.description = QuestBody(n.index);
            n.quest?.End(QuestEndOutcome.Success,sendLetter:false);
            target?.TryGetComp<CompYunjianziCultivation>()?.RememberMoment(n.index == 4
                ? "终焉界楔已毁。我循邪引一剑刺伤魔神本尊，追杀终于结束了。"
                : "我斩断了"+Names[n.index]+"的邪引。");
            OnVictory(n.index);
            if(n.index==4) {finished=true;nextRaid=int.MaxValue;Letter(Text("FinalTitle"),FinalLetter()+"\n\n"+ProgressText(n.index));}
            else
            {
                string text=VictoryMessage(n.index);
                Letter(Names[n.index]+"已毁",text+"\n\n"+ProgressText(n.index),new LookTargets(n.site));
            }
        }
        internal static bool FireWave(Map map,YunjianziWave wave,Faction fixedFaction)
        {
            if(!Find.Storyteller.difficulty.allowBigThreats || !ModsConfig.AnomalyActive || Faction.OfEntities==null) return false;
            bool ok=YunjianziEntities.Realm>=2 ? YunjianziEntities.FireQuestWave(map,wave,null) : FireEntities(map,wave);
            if(ok) Find.LetterStack.ReceiveLetter(map.Tile.LayerDef.isSpace ? "追兵袭击轨道驻地" : "追兵袭击地表驻地", map.Tile.LayerDef.isSpace
                ? "魔神派来的邪物已登上轨道平台，正向驻地进攻。它们能在真空中作战。"
                : "魔神派来的邪物已从地图边缘现身，正向地表驻地进攻。",
                LetterDefOf.ThreatBig,new LookTargets(wave.enemies));
            return ok;
        }
        private static bool FireEntities(Map map,YunjianziWave wave)
        {
            wave.attempts++;
            var cells=YunjianziWaveArrival.FindCells(map,false);
            if(cells==null)return false;
            if(wave.groupKind==null)
            {
                string[] groups={"Sightstealers","Gorehulks","Chimeras"};
                var candidates=groups.Select(g=>DefDatabase<PawnGroupKindDef>.GetNamedSilentFail(g))
                    .Where(g=>g!=null && Faction.OfEntities.def.pawnGroupMakers.Any(m=>m.kindDef==g)).ToList();
                if(candidates.Count==0)return false;
                wave.groupKind=candidates.RandomElement();
            }
            wave.faction=Faction.OfEntities;
            if(wave.points<=0)wave.points=Math.Max(StorytellerUtility.DefaultThreatPointsNow(map),wave.faction.def.MinPointsToGeneratePawnGroup(wave.groupKind)*1.05f);
            var group=new PawnGroupMakerParms{groupKind=wave.groupKind,tile=map.Tile,faction=wave.faction,points=wave.points};
            List<Pawn> pawns=PawnGroupMakerUtility.GeneratePawns(group).ToList();
            if(pawns.Count==0)return false;
            HediffDef protection=map.Tile.LayerDef.isSpace?DefDatabase<HediffDef>.GetNamed("YJZ_EntityVoidAdaptation"):null;
            int arrivalIndex=0;
            foreach(Pawn p in pawns)
            {
                if(protection!=null)p.health.AddHediff(protection);
                IntVec3 cell=cells[arrivalIndex++ % cells.Count];
                GenSpawn.Spawn(p,cell,map);
                FleckMaker.ThrowDustPuffThick(cell.ToVector3Shifted(),map,2f,new Color(.5f,.25f,.65f));
            }
            LordMaker.MakeNewLord(wave.faction,new LordJob_AssaultColony(wave.faction,canKidnap:false,canTimeoutOrFlee:false,canSteal:false),map,pawns);
            wave.enemies=pawns;wave.executed=Now;wave.success=true;
            Log.Message($"[Yunjianzi] {wave.id}: entities={wave.groupKind.defName}, points={wave.points}, pawns={pawns.Count}, tick={Now}");
            return true;
        }
    }

    public class YunjianziSurfaceNodeSite : MapParent
    {
        public override string Label => GameComponent_YunjianziPursuit.Names[GameComponent_YunjianziPursuit.Instance?.State(this)?.index ?? 0];
        public override bool GravShipCanLandOn => true;
        public override AcceptanceReport CanBeSettled => false;
        public override void Abandon(bool wasGravshipLaunch) { }
        public override void PostMapGenerate() {base.PostMapGenerate();YunjianziNodeMap.EnsureNode(this);}
        protected override bool UseGenericEnterMapFloatMenuOption => false;
        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Caravan caravan)
        {
            return CaravanArrivalActionUtility.GetFloatMenuOptions(()=>Spawned,
                ()=>new CaravanArrivalAction_YunjianziNode(this),"进入"+Label,caravan,Tile,this);
        }
        public override string GetInspectString() => YunjianziNodeMap.Inspect(base.GetInspectString(),this);
    }
    public class YunjianziSpaceNodeSite : SpaceMapParent
    {
        public override string Label => GameComponent_YunjianziPursuit.Names[GameComponent_YunjianziPursuit.Instance?.State(this)?.index ?? 2];
        public override bool GravShipCanLandOn => true;
        public override AcceptanceReport CanBeSettled => false;
        public override bool ShouldRemoveMapNow(out bool alsoRemoveWorldObject) {alsoRemoveWorldObject=false;return false;}
        public override void Abandon(bool wasGravshipLaunch) { }
        public override void PostMapGenerate() {base.PostMapGenerate();YunjianziNodeMap.EnsureNode(this);}
        public override string GetInspectString() => YunjianziNodeMap.Inspect(base.GetInspectString(),this);
    }
    public static class YunjianziNodeMap
    {
        public static void EnsureNode(MapParent parent)
        {
            var n=GameComponent_YunjianziPursuit.Instance?.State(parent);
            if(n==null || n.complete || parent.Map.listerThings.AllThings.OfType<Building_YunjianziNode>().Any())return;
            var thing=ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(GameComponent_YunjianziPursuit.NodeDefNames[n.index]));
            Map map=parent.Map;
            IntVec3 location=map.AllCells.Where(c=>GenAdj.OccupiedRect(c,Rot4.North,thing.def.size)
                .All(p=>p.InBounds(map) && p.Standable(map) && p.GetEdifice(map)==null))
                .OrderBy(c=>c.DistanceToSquared(map.Center)).DefaultIfEmpty(IntVec3.Invalid).First();
            if(!location.IsValid) { n.blocked="节点缺少足够的完整落地空间。"; Log.Error("[Yunjianzi] No clear node footprint on "+parent.Label); return; }
            GenSpawn.Spawn(thing,location,map);
            GameComponent_YunjianziPursuit.Instance.EnsureBattleFlow(n,thing.MaxHitPoints);
            if(n.hitPoints<0)n.hitPoints=thing.MaxHitPoints;
            thing.HitPoints=Math.Max(1,n.hitPoints);
        }
        public static string Inspect(string original,MapParent parent)
            =>string.IsNullOrWhiteSpace(original)?Status(parent):original.TrimEnd()+"\n"+Status(parent);
        public static string Status(MapParent parent)
        {
            var n=GameComponent_YunjianziPursuit.Instance?.State(parent);
            if(n==null)return "正在辨认节点的位置";
            string progress=GameComponent_YunjianziPursuit.Instance.ProgressText(n.index)+"\n";
            if(n.complete)return progress+GameComponent_YunjianziPursuit.Names[n.index]+"已毁，邪引已断。";
            string phase;
            switch(n.battleStage)
            {
                case YunjianziNodeBattleStage.FirstDefense:phase="先击退第一波守军，节点暂时无法受伤。";break;
                case YunjianziNodeBattleStage.Exposed:
                    phase=GameComponent_YunjianziPursuit.CanStrikeGuardian(n.index)
                        ? "继续攻击节点。打到半毁，守护者会带来第二波邪物。"
                        : GameComponent_YunjianziPursuit.RealmHint(n.index);
                    break;
                case YunjianziNodeBattleStage.BossDefense:phase="节点半毁。先击败守护者，清掉第二波余敌。";break;
                case YunjianziNodeBattleStage.FinalExposed:phase="守军已尽。现在可以摧毁节点了。";break;
                default:phase="准备好后，攻击节点引出第一波守军。";break;
            }
            return progress+phase+(n.blocked==null?"":"\n"+n.blocked);
        }
    }
    public sealed class CaravanArrivalAction_YunjianziNode : CaravanArrivalAction
    {
        private MapParent site;
        public CaravanArrivalAction_YunjianziNode() { }
        public CaravanArrivalAction_YunjianziNode(MapParent site) {this.site=site;}
        public override string Label => "进入"+site.Label;
        public override string ReportString => "正在前往"+site.Label;
        public override FloatMenuAcceptanceReport StillValid(Caravan caravan,PlanetTile tile)
            => site!=null && site.Spawned && site.Tile==tile;
        public override void ExposeData() {base.ExposeData();Scribe_References.Look(ref site,"site");}
        public override void Arrived(Caravan caravan)
        {
            LongEventHandler.QueueLongEvent(()=>
            {
                Map map=GetOrGenerateMapUtility.GetOrGenerateMap(site.Tile,new IntVec3(180,1,180),null);
                YunjianziNodeMap.EnsureNode(site);
                CaravanEnterMapUtility.Enter(caravan,map,CaravanEnterMode.Edge,CaravanDropInventoryMode.DoNotDrop,true);
            },"GeneratingMapForNewEncounter",false,null);
        }
    }
    public sealed class QuestPart_YunjianziNode : QuestPart
    {
        public int nodeIndex;
        private MapParent Site => GameComponent_YunjianziPursuit.Instance?.nodes.FirstOrDefault(n=>n.index==nodeIndex)?.site;
        public override string DescriptionPart => Site==null
            ? GameComponent_YunjianziPursuit.Instance?.ProgressText(nodeIndex)+"\n正在恢复任务地点"
            : YunjianziNodeMap.Status(Site);
        public override IEnumerable<GlobalTargetInfo> QuestLookTargets {get {if(Site!=null)yield return new GlobalTargetInfo(Site);}}
        public override IEnumerable<GlobalTargetInfo> QuestSelectTargets => QuestLookTargets;
        public override void ExposeData() {base.ExposeData();Scribe_Values.Look(ref nodeIndex,"nodeIndex");}
    }
    public sealed class GenStep_YunjianziPlatform : GenStep
    {
        public override int SeedPart => 819210;
        public override void Generate(Map map,GenStepParams parms)
        {
            TerrainDef floor=DefDatabase<TerrainDef>.GetNamed("MechanoidPlatform");
            foreach(IntVec3 c in CellRect.CenteredOn(map.Center,35).ClipInsideMap(map)) map.terrainGrid.SetTerrain(c,floor);
        }
    }
    public sealed partial class Building_YunjianziNode : Building
    {
        private YunjianziNodeState State => Spawned?GameComponent_YunjianziPursuit.Instance?.State(Map.Parent):null;
        public override void PreApplyDamage(ref DamageInfo dinfo,out bool absorbed)
        {
            // Absorb before the vanilla damage worker can destroy the building or spill damage into another bar.
            absorbed=true;
            var n=State;if(n==null)return;
            GameComponent_YunjianziPursuit.Instance.DamageNode(n,this,dinfo.Amount);
        }
        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            var n=State;
            if(n!=null)
            {
                GameComponent_YunjianziPursuit.Instance.EnsureBattleFlow(n,MaxHitPoints);
                if(n.hitPoints<0)n.hitPoints=MaxHitPoints;
                HitPoints=Math.Max(1,n.hitPoints);
            }
        }
        public override void Destroy(DestroyMode mode=DestroyMode.Vanish)
        {
            if(State!=null && !State.complete)return;
            base.Destroy(mode);
        }
        public override string GetInspectString() => YunjianziNodeMap.Inspect(base.GetInspectString(),Map.Parent);
    }
}
