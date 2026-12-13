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
 public static class BossVfxRuntime
 {
  static bool started,staged,done;static int scene=-1,elapsed,now,frame,sequence;static Map map;static Pawn boss,owner;static CompCrow crow;static CompTruth truth;
  static readonly List<Pawn> targets=new List<Pawn>();static readonly List<string> report=new List<string>();
  static readonly string[] Names={"乌皇-俯冲","乌皇-引力井","乌皇-吞光之喙","乌皇-黑羽落星","乌皇-黑日崩落","曲象-隔绝领域","曲象-复理修复","曲象-增益折射","曲象-锐理裁切","曲象-打断窥视","曲象-公理崩解与重组","曲象-完备之盾"};
  static readonly int[] Durations={280,420,270,210,300,120,150,210,150,150,540,300};
  static readonly int[][] Shots={new[]{35,105,175,200,255},new[]{55,125,240,385},new[]{70,165,194,220},new[]{55,78,108,138,165},new[]{45,115,145,165,205,275},new[]{35,75,110},new[]{45,95,125},new[]{65,128,170},new[]{55,96,120},new[]{40,66,88,120},new[]{20,60,300,465,490},new[]{20,75,260}};
  static string ReportPath=>Path.Combine(GenFilePaths.SaveDataFolderPath,GenCommandLine.CommandLineArgPassed("YJZBossVfxTruthOnly")?"truth-vfx-red-audit.txt":"boss-vfx-audit.txt");
  static BossVfxRuntime()
  {
   if(!GenCommandLine.CommandLineArgPassed("YJZBossVfxAudit"))return;
   var h=new Harmony("yunjianzi.boss.vfx.audit");h.Patch(AccessTools.Method(typeof(UIRoot_Entry),nameof(UIRoot_Entry.UIRootUpdate)),postfix:new HarmonyMethod(typeof(BossVfxRuntime),nameof(Entry)));
   h.Patch(AccessTools.Method(typeof(Root_Play),"Update"),postfix:new HarmonyMethod(typeof(BossVfxRuntime),nameof(Play)));
  }
  static void Req(bool yes,string message){if(!yes)throw new Exception(message);}
  static void Pass(string text){report.Add("PASS "+text);File.WriteAllLines(ReportPath,report);}
  static void Entry(){if(started||Find.ScreenshotModeHandler==null)return;started=true;Prefs.RunInBackground=true;Application.runInBackground=true;File.WriteAllText(ReportPath,"Starting dedicated VFX runtime audit\n");Current.Game=null;UnityEngine.SceneManagement.SceneManager.LoadScene("Play");}
  static void Play()
  {
   if(!started||done||Current.ProgramState!=ProgramState.Playing||LongEventHandler.AnyEventNowOrWaiting)return;
   try
   {
    Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;Find.ScreenshotModeHandler.Active=true;
    foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList()){w.forcePause=false;Find.WindowStack.TryRemove(w,false);}
    if(!staged){Stage();if(GenCommandLine.CommandLineArgPassed("YJZBossVfxTruthOnly"))scene=4;NextScene();return;}
    if(++frame<15)return;
    elapsed++;Find.TickManager.DebugSetTicksGame(++now);
    Events();crow?.CompTick();truth?.CompTick();boss.flight?.FlightTick();map.flecks.FleckManagerTick();map.GetComponent<MapComponent_YunjianziBossVfx>().MapComponentTick();
    // Paused scripted capture has TickRateMultiplier=0; explicitly refresh the render root after each scripted tick.
    boss.Drawer.tweener.Notify_Teleported();foreach(var p in targets)p.Drawer.tweener.Notify_Teleported();
    if(Shots[scene].Contains(elapsed))ScreenshotTaker.TakeNonSteamShot(Names[scene]+"-"+elapsed.ToString("D3"));
    else if(elapsed%12==0)ScreenshotTaker.TakeNonSteamShot((scene<5?"crow-motion-":"truth-motion-")+(sequence++).ToString("D4"));
    if(elapsed>=Durations[scene])
    {
     Verify();Pass(Names[scene]+": telegraph, release and recovery captured from actual rendering");
     if(scene==Names.Length-1){Finish();return;}NextScene();
    }
   }
   catch(Exception ex){report.Add("FAIL "+ex);File.WriteAllLines(ReportPath,report);done=true;Application.Quit();}
  }
  static void Stage()
  {
   staged=true;map=Find.CurrentMap;now=60000;Find.TickManager.DebugSetTicksGame(now);now+=(30000-GenLocalDate.DayTick(map)+60000)%60000;Find.TickManager.DebugSetTicksGame(now);
   foreach(var p in map.mapPawns.AllPawnsSpawned.ToList())p.Destroy(DestroyMode.Vanish);
   foreach(var cell in new CellRect(40,40,120,120).ClipInsideMap(map)){foreach(var t in cell.GetThingList(map).ToList())if(t.def.destroyable)t.Destroy(DestroyMode.Vanish);map.terrainGrid.SetTerrain(cell,TerrainDefOf.Soil);map.roofGrid.SetRoof(cell,null);map.fogGrid.Unfog(cell);}
   owner=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("YJZ_Yunjianzi"),Faction.OfPlayer);GenSpawn.Spawn(owner,new IntVec3(90,0,104),map);targets.Add(owner);
   var cultivation=owner.TryGetComp<CompYunjianziCultivation>();if(!cultivation.HasOpenedBoundScroll)cultivation.CompleteBoundScrollStudy((Thing)AccessTools.Method(typeof(CompYunjianziCultivation),"FindBoundScroll").Invoke(cultivation,null));cultivation.RealmHediff.Severity=4;
   for(int i=0;i<2;i++){var p=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("YJZ_Entity_Breaker"),Faction.OfPlayer);GenSpawn.Spawn(p,new IntVec3(85+i*10,0,102),map);targets.Add(p);}
   var story=GameComponent_YunjianziPursuit.Instance;story.enabled=story.initialized=story.finished=true;story.target=owner;story.nodes.Clear();Find.Selector.ClearSelection();SpawnBoss("Crow");
  }
  static void SpawnBoss(string id)
  {
   if(boss!=null)boss.Destroy(DestroyMode.Vanish);
   boss=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("YJZ_Entity_"+id),Faction.OfEntities);GenSpawn.Spawn(boss,new IntVec3(90,0,90),map);boss.Rotation=Rot4.South;
   crow=boss.TryGetComp<CompCrow>();truth=boss.TryGetComp<CompTruth>();
  }
  static void Move(Pawn p,IntVec3 cell){p.Position=cell;p.Notify_Teleported(false);}
  static void Heal(Pawn p){foreach(var h in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList())h.Heal(h.Severity);}
  static void NextScene()
  {
   scene++;elapsed=frame=0;
   if(scene==5){SpawnBoss("Truth");sequence=0;}
   Heal(boss);foreach(var p in targets)Heal(p);
   Move(boss,new IntVec3(90,0,90));Move(owner,new IntVec3(90,0,104));Move(targets[1],new IntVec3(85,0,102));Move(targets[2],new IntVec3(95,0,102));
   boss.Rotation=Rot4.South;
   if(crow!=null)
   {
    crow.Finish();crow.nextSkill=now+99999;
    if(scene==0)crow.Begin(CrowAction.Rise,owner);
    if(scene==1){Move(owner,new IntVec3(90,0,99));crow.Begin(CrowAction.WellWarning,owner);}
    if(scene==2){Move(owner,new IntVec3(90,0,100));crow.Begin(CrowAction.Swallow,owner);}
    if(scene==3)crow.Begin(CrowAction.Feathers,owner);
    if(scene==4){crow.enraged=true;crow.Begin(CrowAction.Nova,owner);}
    Find.CameraDriver.SetRootPosAndSize(scene==0?new Vector3(90,0,101):scene==1?new Vector3(90,0,98):scene==3?new Vector3(90,0,100):new Vector3(90,0,94),scene==0?15:scene==4?13:12);
   }
   else
   {
    truth.triangle=360;truth.square=480;truth.circle=300;truth.complete=0;truth.secondPhase=false;truth.exposedUntil=truth.scanUntil=truth.mendUntil=truth.strikeUntil=truth.copyUntil=0;truth.scanShape=0;truth.copyType=-1;
    truth.nextScan=truth.nextMend=truth.nextStrike=now+99999;
    Move(owner,new IntVec3(96,0,91));Move(targets[1],new IntVec3(70,0,110));Move(targets[2],new IntVec3(110,0,110));
    if(scene==5)Move(owner,new IntVec3(90,0,110));
    if(scene==6){truth.triangle=150;truth.square=180;truth.mendUntil=now+90;}
    if(scene==7||scene==9)
    {
     if(!owner.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("YJZ_TruthInsight")))owner.health.AddHediff(DefDatabase<HediffDef>.GetNamed("YJZ_TruthInsight"));
     truth.scanTarget=owner;truth.scanShape=0;truth.scanUntil=now+120;
     if(scene==9)truth.triangle=20;
    }
    if(scene==8){truth.strike=owner.Position;truth.strikeUntil=now+90;}
    if(scene==10)
    {
     truth.triangle=truth.square=truth.circle=1;
     foreach(var offset in new[]{new IntVec3(6,0,0),new IntVec3(-6,0,0),new IntVec3(0,0,-6)}){Move(owner,boss.Position+offset);Hit(5);}
     Req(truth.Vulnerable&&truth.BarrierActive,"outer field fell with inner shields");Move(owner,new IntVec3(96,0,91));
    }
    if(scene==11)
    {
     truth.triangle=truth.square=truth.circle=0;truth.exposedUntil=now+900;
     for(int i=0;i<700&&boss.health.summaryHealth.SummaryHealthPercent>.5f&&!boss.Dead&&!boss.Downed;i++)
     {
      var part=boss.health.hediffSet.GetNotMissingParts().Where(p=>p.depth==BodyPartDepth.Outside&&p.coverageAbs>0).OrderByDescending(p=>boss.health.hediffSet.GetPartHealth(p)/p.def.GetMaxHealth(boss)).First();
      var damage=new DamageInfo(DamageDefOf.Cut,Math.Min(8,part.def.GetMaxHealth(boss)*.1f),99,-1,owner,part);damage.SetAllowDamagePropagation(false);boss.TakeDamage(damage);
     }
     truth.CompTick();Req(truth.secondPhase&&truth.complete==600,"phase 2 assembly not triggered by real damage");
    }
    Find.CameraDriver.SetRootPosAndSize(new Vector3(92,0,92),scene==5||scene==10?15:10);
   }
   // Expire the previous scene's one-shot effects without advancing this scene's combat timers.
   var effects=map.GetComponent<MapComponent_YunjianziBossVfx>();Req(effects.ActiveCount<=MapComponent_YunjianziBossVfx.Limit,"event limit exceeded");
  }
  static void Hit(float amount){var info=new DamageInfo(DamageDefOf.Cut,amount,99,-1,owner,boss.RaceProps.body.corePart);info.SetAllowDamagePropagation(false);boss.TakeDamage(info);}
  static void Events()
  {
   if(scene==2&&elapsed>=20&&elapsed<=140&&elapsed%18==2)
   {
    var b=(Projectile)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Bullet_Revolver"));GenSpawn.Spawn(b,owner.Position,map);b.Launch(owner,boss,boss,ProjectileHitFlags.IntendedTarget);
    Vector3 center=boss.Position.ToVector3Shifted();Req(boss.TryGetComp<CompCrowMaw>().CheckIntercept(b,center+new Vector3((elapsed%3-1)*2,0,10),center),"swallow effect did not follow real intercept");b.Destroy();
   }
   if(scene==5&&elapsed%20==5)
   {
    var b=(Projectile)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Bullet_Revolver"));
    Vector3 center=boss.Position.ToVector3Shifted();Req(boss.TryGetComp<CompTruthBarrier>().CheckIntercept(b,center+new Vector3((elapsed%4-2)*2,0,18),center),"field intercept missing");b.Destroy();
   }
   if(scene==9&&elapsed==60)Hit(45);
  }
  static void Verify()
  {
   if(scene==0)Req(crow.action==CrowAction.Recovery||crow.action==CrowAction.Idle,"dive never completed");
   if(scene==1)Req(crow.action==CrowAction.Idle,"well never completed");
   if(scene==2)Req(crow.action==CrowAction.Recovery||crow.action==CrowAction.Idle,"exhale never released");
   if(scene==3)Req(crow.strikes.Count==0,"feathers did not resolve");
   if(scene==4)Req(crow.action==CrowAction.Recovery||crow.action==CrowAction.Idle,"nova never resolved");
   if(scene==5)Req(truth.BarrierActive&&truth.Radius==12&&truth.triangle==360,"unbreakable field changed");
   if(scene==6)Req(truth.triangle==195&&truth.square==225,"repair visual did not match repair event");
   if(scene==7)Req(truth.copyUntil>now&&truth.copyType==0,"copy visual not tied to buff");
   if(scene==8)Req(truth.strikeUntil==0,"geometric cut never resolved");
   if(scene==9)Req(truth.scanUntil==0&&truth.triangle==0&&truth.BarrierActive,"interrupt did not break correct inner component");
   if(scene==10)Req(!truth.Vulnerable&&truth.triangle==180&&truth.square==240&&truth.circle==150&&truth.BarrierActive,"rebuild changed field mechanics");
   if(scene==11)Req(truth.secondPhase&&truth.complete==600&&truth.BarrierActive,"completed shield state lost");
  }
  static void Finish()
  {
   var effects=map.GetComponent<MapComponent_YunjianziBossVfx>();
   for(int i=0;i<300;i++)BossVfx.Emit(map,BossVfxKind.FeatherImpact,boss.DrawPos,boss.DrawPos,1,30,0,boss);
   Req(effects.ActiveCount==MapComponent_YunjianziBossVfx.Limit,"unbounded visual queue");Find.TickManager.DebugSetTicksGame(now+200);effects.MapComponentTick();Req(effects.ActiveCount==0,"expired effects remain");
   Pass("bounded visual queue and deterministic cleanup; no persistent temporary effect objects");done=true;Application.Quit();
  }
 }
}
