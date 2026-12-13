using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    [StaticConstructorOnStartup]
    public static class NodeBattleRuntime
    {
        static bool started,staged,loading,done;
        static int frame;
        static Map map;
        static Pawn owner;
        static GameComponent_YunjianziPursuit story;
        static readonly List<string> report=new List<string>();
        static string ReportPath=>Path.Combine(GenFilePaths.SaveDataFolderPath,"node-battle-audit.txt");
        static NodeBattleRuntime()
        {
            if(!GenCommandLine.CommandLineArgPassed("YJZNodeBattleAudit"))return;
            var h=new Harmony("yunjianzi.node.battle.audit");
            h.Patch(AccessTools.Method(typeof(UIRoot_Entry),nameof(UIRoot_Entry.UIRootUpdate)),postfix:new HarmonyMethod(typeof(NodeBattleRuntime),nameof(Entry)));
            h.Patch(AccessTools.Method(typeof(Root_Play),"Update"),postfix:new HarmonyMethod(typeof(NodeBattleRuntime),nameof(Play)));
        }
        static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
        static void Pass(string label){report.Add("PASS "+label);File.WriteAllLines(ReportPath,report);}
        static void Hit(Building_YunjianziNode b,float damage)=>b.TakeDamage(new DamageInfo(DamageDefOf.Cut,damage,99,-1,owner));
        static int Role(Pawn p)=>p.TryGetComp<CompYunjianziEntity>()?.Role??-1;
        static void Entry()
        {
            if(started||Find.ScreenshotModeHandler==null)return;started=true;
            Prefs.RunInBackground=true;Application.runInBackground=true;
            File.WriteAllText(ReportPath,"Starting isolated node battle audit\n");
            Current.Game=null;UnityEngine.SceneManagement.SceneManager.LoadScene("Play");
        }
        static void Play()
        {
            if(!started||done||Current.ProgramState!=ProgramState.Playing||LongEventHandler.AnyEventNowOrWaiting)return;
            try
            {
                Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
                foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList()){w.forcePause=false;Find.WindowStack.TryRemove(w,false);}
                if(loading)
                {
                    if(++frame<25)return;
                    map=Find.CurrentMap;story=GameComponent_YunjianziPursuit.Instance;owner=story.target;
                    var n=story.nodes.Single();var b=map.listerThings.AllThings.OfType<Building_YunjianziNode>().Single();
                    Require(n.index==1&&n.battleStage==YunjianziNodeBattleStage.BossDefense&&n.defending&&!n.complete,"phase lost on load");
                    Require(n.entityBoss!=null&&Role(n.entityBoss)==7&&n.waves.Single().enemies.Contains(n.entityBoss),"guardian reference lost");
                    Require(n.hitPoints==b.MaxHitPoints/2&&b.HitPoints==n.hitPoints,"half health lost");
                    var enemies=n.waves.Single().enemies;int count=enemies.Count;story.TickNode(n);story.TickNode(n);
                    Require(n.defending&&enemies.Count==count&&enemies.Count(p=>YunjianziEntityRules.IsBoss(Role(p)))==1,"load duplicated guardian or unlocked early");
                    Pass("mid-boss save/load preserves phase, half health, wave and unique guardian");
                    FinishBattle(n,b,false);
                    Pass("saved Tomb battle resumes through relic drop and final node destruction");
                    done=true;Application.Quit();return;
                }
                if(!staged){Stage();return;}
                if(++frame==12)ScreenshotTaker.TakeNonSteamShot("node-battle-boss-half-damaged");
                if(frame<20)return;
                GameDataSaveLoader.SaveGame("节点两波流程验收副本");loading=true;frame=0;
                GameDataSaveLoader.LoadGame("节点两波流程验收副本");
            }
            catch(Exception e){report.Add("FAIL "+e);File.WriteAllLines(ReportPath,report);done=true;Application.Quit();}
        }
        static void Stage()
        {
            staged=true;map=Find.CurrentMap;Find.TickManager.DebugSetTicksGame(60000);
            foreach(var p in map.mapPawns.AllPawnsSpawned.ToList())p.Destroy(DestroyMode.Vanish);
            foreach(var c in new CellRect(35,35,115,115).ClipInsideMap(map))
            {
                foreach(var t in c.GetThingList(map).ToList())if(t.def.destroyable)t.Destroy(DestroyMode.Vanish);
                map.terrainGrid.SetTerrain(c,TerrainDefOf.Soil);map.roofGrid.SetRoof(c,null);map.fogGrid.Unfog(c);
            }
            owner=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("YJZ_Yunjianzi"),Faction.OfPlayer);
            GenSpawn.Spawn(owner,new IntVec3(90,0,110),map);
            var cultivation=owner.TryGetComp<CompYunjianziCultivation>();
            if(!cultivation.HasOpenedBoundScroll)
                cultivation.CompleteBoundScrollStudy((Thing)AccessTools.Method(typeof(CompYunjianziCultivation),"FindBoundScroll").Invoke(cultivation,null));
            cultivation.RealmHediff.Severity=4;
            story=GameComponent_YunjianziPursuit.Instance;story.enabled=story.initialized=story.finished=true;story.target=owner;
            Require(YunjianziEntities.Realm>=4,"realm setup failed");
            var legacyWave=new YunjianziWave{id="legacy-live",success=true,enemies=new List<Pawn>{owner}};
            var legacy=new YunjianziNodeState{index=0,defending=true,barsBroken=2,hitPoints=1,defenseUntil=999999,waves=new List<YunjianziWave>{legacyWave}};
            story.EnsureBattleFlow(legacy,6000);
            Require(legacy.battleStage==YunjianziNodeBattleStage.FirstDefense&&legacy.hitPoints==6000&&legacy.waves.Single()==legacyWave&&legacyWave.enemies.Single()==owner,"legacy assault lost");
            var oldBoss=new YunjianziNodeState{index=1,entityBossSpawned=true,entityBoss=owner,hitPoints=1,waves=new List<YunjianziWave>{legacyWave}};
            story.EnsureBattleFlow(oldBoss,6000);
            Require(oldBoss.battleStage==YunjianziNodeBattleStage.BossDefense&&oldBoss.defending&&oldBoss.entityBoss==owner&&oldBoss.hitPoints==3000,"legacy guardian lost");
            var cleared=new YunjianziNodeState{index=0,complete=true};story.EnsureBattleFlow(cleared,6000);
            Require(cleared.battleStage==YunjianziNodeBattleStage.Complete,"completed save restarted");
            Pass("legacy active assaults and guardians retained; completed nodes never restart");
            for(int i=0;i<5;i++)
            {
                int index=new[]{0,2,3,4,1}[i];
                var b=StartBattle(index);
                var n=story.nodes.Single();
                if(index!=1)FinishBattle(n,b,index==0);
                else {Find.CameraDriver.SetRootPosAndSize(b.DrawPos+new Vector3(0,0,1),12);Find.Selector.ClearSelection();Find.Selector.Select(b);}
            }
        }
        static Building_YunjianziNode StartBattle(int index)
        {
            foreach(var old in map.listerThings.AllThings.OfType<Building_YunjianziNode>().ToList())old.DeSpawn();
            var n=new YunjianziNodeState{index=index,site=map.Parent};story.nodes=new List<YunjianziNodeState>{n};
            n.quest=Quest.MakeRaw();n.quest.root=DefDatabase<QuestScriptDef>.GetNamed("YJZ_NodeQuest");
            n.quest.name=GameComponent_YunjianziPursuit.QuestTitle(index);n.quest.description=GameComponent_YunjianziPursuit.QuestBody(index);
            n.quest.SetInitiallyAccepted();Find.QuestManager.Add(n.quest);
            var b=(Building_YunjianziNode)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(GameComponent_YunjianziPursuit.NodeDefNames[index]));
            GenSpawn.Spawn(b,new IntVec3(90,0,90),map);
            Hit(b,float.MaxValue);
            Require(n.battleStage==YunjianziNodeBattleStage.FirstDefense&&n.defending&&b.HitPoints==b.MaxHitPoints&&n.waves.Count==1,"initial strike skipped wave or damaged node");
            var first=n.waves.Single();Hit(b,float.MaxValue);Require(n.waves.Single()==first&&b.HitPoints==b.MaxHitPoints,"repeat initial strike restarted wave");
            first.points=1200;
            owner.DeSpawn();story.TickNode(n);Require(!first.success&&n.defending,"absent player spawned/completed wave");
            GenSpawn.Spawn(owner,new IntVec3(90,0,110),map);
            bool threats=Find.Storyteller.difficulty.allowBigThreats;
            Find.Storyteller.difficulty.allowBigThreats=false;
            try{story.TickNode(n);Require(!first.success&&n.defending&&n.blocked!=null,"failed wave counted as cleared");}
            finally{Find.Storyteller.difficulty.allowBigThreats=threats;}
            n.nextWave=GameComponent_YunjianziPursuit.Now;story.TickNode(n);
            Require(first.success&&first.enemies.Count>0&&first.enemies.All(p=>!YunjianziEntityRules.IsBoss(Role(p)))&&!n.entityBossSpawned,"first wave guardian or no raiders");
            story.TickNode(n);Require(n.defending,"living first wave ignored");
            n.defenseUntil=GameComponent_YunjianziPursuit.Now+180000;
            foreach(var p in first.enemies.ToList())p.Kill(null);
            story.TickNode(n);Require(!n.defending&&n.battleStage==YunjianziNodeBattleStage.Exposed&&b.HitPoints==b.MaxHitPoints,"cleared wave still waiting or lost health");
            int half=b.MaxHitPoints/2;Hit(b,b.MaxHitPoints-half-1);
            Require(n.hitPoints==half+1&&!n.defending,"second wave triggered above half health");
            Hit(b,float.MaxValue);
            Require(n.hitPoints==half&&b.HitPoints==half&&n.battleStage==YunjianziNodeBattleStage.BossDefense&&n.defending&&!n.complete,"overkill skipped half-health gate");
            var second=n.waves.Single();Hit(b,float.MaxValue);
            Require(n.waves.Single()==second&&n.hitPoints==half,"invulnerable half-damaged node changed");
            Require(!b.GetInspectString().Contains("\n\n")&&!b.GetInspectString().StartsWith("\n"),"blank line in inspect panel");
            second.points=1800;story.TickNode(n);
            Require(second.success&&n.entityBossSpawned&&n.entityBoss!=null&&second.enemies.Count(p=>YunjianziEntityRules.IsBoss(Role(p)))==1,"second wave did not add exactly one boss");
            Require(index>=3||Role(n.entityBoss)==YunjianziEntityRules.GuardianForNode(index),"wrong node guardian");
            Require(second.points==1800&&second.enemies.Where(p=>!YunjianziEntityRules.IsBoss(Role(p))).Sum(p=>p.TryGetComp<CompYunjianziEntity>().jellyMaster==null?YunjianziEntityRules.Costs[Role(p)]:0)<=1800,"ordinary budget includes boss");
            Require(second.enemies.Sum(p=>p.TryGetComp<CompYunjianziEntity>().jellyMaster==null?YunjianziEntityRules.Costs[Role(p)]:0)>1800,"boss was not extra threat");
            Pass($"node {index}: attack -> first assault -> immediate unlock -> half-health gate -> second assault plus guardian");
            return b;
        }
        static void FinishBattle(YunjianziNodeState n,Building_YunjianziNode b,bool bossFirst)
        {
            var wave=n.waves.Single();var boss=n.entityBoss;
            if(bossFirst)
            {
                boss.Kill(null);story.TickNode(n);
                Require(n.entityBossDefeated&&n.defending&&!n.complete,"boss death ignored living escort");
                foreach(var p in wave.enemies.Where(p=>p!=boss).ToList())p.Kill(null);
            }
            else
            {
                foreach(var p in wave.enemies.Where(p=>p!=boss).ToList())p.Kill(null);
                story.TickNode(n);Require(n.defending&&!n.entityBossDefeated,"escort death ignored living boss");
                Hit(b,float.MaxValue);Require(b.HitPoints==b.MaxHitPoints/2,"node killed while boss alive");
                boss.Kill(null);
            }
            story.TickNode(n);
            Require(n.battleStage==YunjianziNodeBattleStage.FinalExposed&&!n.defending&&!n.complete&&n.entityBossDefeated,"second clear did not unlock final strike");
            var relic=DefDatabase<ThingDef>.GetNamed(YunjianziBossRelics.RelicForRole(Role(boss)));
            Require(map.listerThings.ThingsOfDef(relic).Count>0,"guardian loot missing");
            int relicCount=map.listerThings.ThingsOfDef(relic).Count;boss.Kill(null);story.TickNode(n);
            Require(map.listerThings.ThingsOfDef(relic).Count==relicCount&&n.waves.Single()==wave,"duplicate boss or relic after repeat callback");
            Hit(b,float.MaxValue);
            Require(n.complete&&n.battleStage==YunjianziNodeBattleStage.Complete&&!b.Destroyed&&n.quest.State==QuestState.EndedSuccess,"final strike did not finish quest and retain ruin");
            Hit(b,float.MaxValue);story.TickNode(n);Require(n.complete&&n.waves.Single()==wave,"completed node restarted");
            Pass($"node {n.index}: both boss and escort required, one relic, final strike completes quest and retains ruin");
        }
    }
}
