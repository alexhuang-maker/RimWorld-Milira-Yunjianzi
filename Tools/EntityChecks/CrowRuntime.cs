using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace Yunjianzi
{
 [StaticConstructorOnStartup]
 public static class CrowRuntime
 {
  static bool started,staged,done,loading;static int frame,phase,now,bossId;static Map map;static Pawn owner,boss;static CompCrow c;
  static IntVec3 savedAim,savedEnd;static readonly List<string> report=new List<string>();
  static string PathOut=>Path.Combine(GenFilePaths.SaveDataFolderPath,"crow-audit.txt");
  static CrowRuntime(){if(!GenCommandLine.CommandLineArgPassed("YJZCrowAudit"))return;var h=new Harmony("yunjianzi.crow.audit");h.Patch(AccessTools.Method(typeof(UIRoot_Entry),nameof(UIRoot_Entry.UIRootUpdate)),postfix:new HarmonyMethod(typeof(CrowRuntime),nameof(Entry)));h.Patch(AccessTools.Method(typeof(Root_Play),"Update"),postfix:new HarmonyMethod(typeof(CrowRuntime),nameof(Play)));}
  static void Req(bool v,string why){if(!v)throw new Exception(why);}
  static void Pass(string label){report.Add("PASS "+label);File.WriteAllLines(PathOut,report);}
  static void Entry(){if(started||Find.ScreenshotModeHandler==null)return;started=true;Prefs.RunInBackground=true;Application.runInBackground=true;File.WriteAllText(PathOut,"Starting crow runtime audit\n");Current.Game=null;UnityEngine.SceneManagement.SceneManager.LoadScene("Play");}
  static void Advance(int ticks){for(int i=0;i<ticks;i++){Find.TickManager.DebugSetTicksGame(++now);c.CompTick();boss.flight.FlightTick();}}
  static void Move(Pawn p,IntVec3 cell){p.Position=cell;p.Notify_Teleported();}
  static DamageInfo TestHit(float damage){var info=new DamageInfo(DamageDefOf.Cut,damage,99,-1,owner,boss.RaceProps.body.corePart);info.SetAllowDamagePropagation(false);return info;}
  static void Reset(){c.Finish();Move(boss,new IntVec3(90,0,90));Move(owner,new IntVec3(90,0,104));map.roofGrid.SetRoof(owner.Position,null);}
  static void Play()
  {
   if(!started||done||Current.ProgramState!=ProgramState.Playing||LongEventHandler.AnyEventNowOrWaiting)return;
   try
   {
    Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList()){w.forcePause=false;Find.WindowStack.TryRemove(w,false);}
    if(!staged){Stage();return;}
    frame++;
    if(loading)
    {
     if(frame<25)return;loading=false;frame=0;map=Find.CurrentMap;owner=GameComponent_YunjianziPursuit.Instance.target;boss=map.mapPawns.AllPawnsSpawned.Single(p=>p.thingIDNumber==bossId);c=boss.TryGetComp<CompCrow>();now=Find.TickManager.TicksGame;
     Req(c.action==CrowAction.Lock&&c.aim==savedAim&&c.routeEnd==savedEnd&&c.target==owner,"mid-dive warning state lost on load");
     Move(owner,new IntVec3(99,0,104));Advance(90);Req(c.action==CrowAction.Dive&&c.routeEnd==savedEnd&&c.aim==savedAim,"lock followed moving target");
     var start=boss.Position;Advance(25);Req(boss.Position!=start&&boss.Position!=savedEnd,"dive teleported instead of traversing route");
     Advance(47);Req(c.action==CrowAction.Recovery&&boss.Position==savedEnd,"dive failed to finish on fixed route");
     Advance(30);Req(!boss.Flying,"recovery did not ground boss");
     c.action=CrowAction.Idle;float baseline=boss.TakeDamage(TestHit(20)).totalDamageDealt;c.action=CrowAction.Recovery;
     float damage=boss.TakeDamage(TestHit(20)).totalDamageDealt;
     Req(Math.Abs(damage/baseline-1.35f)<.02f,"recovery vulnerability missing: "+damage+" baseline="+baseline);Pass("mid-warning save/load retains target and fixed route; moving target evades; continuous dive ends in grounded +35% vulnerability");
     Reset();Req(c.Begin(CrowAction.Rise,owner),"roof test begin");Advance(60);map.roofGrid.SetRoof(owner.Position,RoofDefOf.RoofConstructed);var pos=boss.Position;Advance(90);
     Req(c.action==CrowAction.Recovery&&boss.Position==pos,"roofed target did not cancel committed dive");map.roofGrid.SetRoof(owner.Position,null);
     Pass("roof excludes initial target and entering a roof during warning cancels the dive");
     CheckSkills();
     Reset();c.Begin(CrowAction.Rise,owner);Advance(60);Find.Selector.ClearSelection();Find.Selector.Select(boss);Find.CameraDriver.SetRootPosAndSize(new Vector3(90,0,99),15);phase=2;return;
    }
    if(phase==0){if(frame==10)ScreenshotTaker.TakeNonSteamShot("crow-horns-tucked-feet");if(frame<20)return;Reset();c.Begin(CrowAction.Rise,owner);Advance(60);savedAim=c.aim;savedEnd=c.routeEnd;Req(c.action==CrowAction.Lock,"no lock stage");GameDataSaveLoader.SaveGame("乌皇锁定阶段验收");loading=true;frame=0;GameDataSaveLoader.LoadGame("乌皇锁定阶段验收");return;}
    if(phase==2){if(frame==10)ScreenshotTaker.TakeNonSteamShot("crow-dive-warning");if(frame<20)return;CheckRelic();phase=3;frame=0;ShowNodes();return;}
    if(phase==3){DrawNodes();if(frame==10)ScreenshotTaker.TakeNonSteamShot("sun-node-states");if(frame<20)return;Pass("three node art states rendered; boss and relic assets loaded");done=true;Application.Quit();}
   }catch(Exception e){report.Add("FAIL "+e);File.WriteAllLines(PathOut,report);done=true;Application.Quit();}
  }
  static void Stage()
  {
   staged=true;map=Find.CurrentMap;now=60000;Find.TickManager.DebugSetTicksGame(now);
   foreach(var p in map.mapPawns.AllPawnsSpawned.ToList())p.Destroy(DestroyMode.Vanish);
   foreach(var x in new CellRect(35,35,125,125).ClipInsideMap(map)){foreach(var t in x.GetThingList(map).ToList())if(t.def.destroyable)t.Destroy(DestroyMode.Vanish);map.terrainGrid.SetTerrain(x,TerrainDefOf.Soil);map.roofGrid.SetRoof(x,null);map.fogGrid.Unfog(x);}
   owner=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("YJZ_Yunjianzi"),Faction.OfPlayer);GenSpawn.Spawn(owner,new IntVec3(90,0,104),map);
   var cultivation=owner.TryGetComp<CompYunjianziCultivation>();if(!cultivation.HasOpenedBoundScroll)cultivation.CompleteBoundScrollStudy((Thing)AccessTools.Method(typeof(CompYunjianziCultivation),"FindBoundScroll").Invoke(cultivation,null));cultivation.RealmHediff.Severity=4;
   var story=GameComponent_YunjianziPursuit.Instance;story.enabled=story.initialized=story.finished=true;story.target=owner;story.nodes.Clear();
   var kind=DefDatabase<PawnKindDef>.GetNamed("YJZ_Entity_Crow");Req(!kind.ConfigErrors().Any()&&!kind.race.ConfigErrors().Any()&&kind.isBoss,"invalid Crow Defs");
   var raid=YunjianziEntities.Generate(1800,true,2);Req(raid.Count(p=>YunjianziEntityRules.IsBoss(p.TryGetComp<CompYunjianziEntity>().Role))==1,"wrong boss count");boss=raid.Single(p=>p.TryGetComp<CompCrow>()!=null);
   int normal=raid.Where(p=>p!=boss&&p.TryGetComp<CompYunjianziEntity>().jellyMaster==null).Sum(p=>YunjianziEntityRules.Costs[p.TryGetComp<CompYunjianziEntity>().Role]);Req(normal<=1800&&YunjianziEntityRules.Costs[10]==3000,"boss consumed normal raid budget");foreach(var p in raid.Where(p=>p!=boss))p.Destroy(DestroyMode.Vanish);
   GenSpawn.Spawn(boss,new IntVec3(90,0,90),map);bossId=boss.thingIDNumber;c=boss.TryGetComp<CompCrow>();boss.Rotation=Rot4.South;
   Req(boss.HealthScale==20&&boss.GetStatValue(StatDefOf.MoveSpeed)>=4&&boss.Flying,"boss stats or native flight");
   var hit=boss.TakeDamage(new DamageInfo(DamageDefOf.Cut,20,99,-1,owner,boss.RaceProps.body.corePart));Req(hit.totalDamageDealt>0&&!boss.Dead,"airborne boss immune");
   map.roofGrid.SetRoof(owner.Position,RoofDefOf.RoofConstructed);Req(!c.Begin(CrowAction.Rise,owner),"roofed target selected");map.roofGrid.SetRoof(owner.Position,null);
   Pass("third node selects exactly one 3000-point crow beyond normal budget; major boss stats, continuous flight and damageable body");
   Advance(45);Find.CameraDriver.SetRootPosAndSize(boss.DrawPos,10);Find.Selector.ClearSelection();Find.Selector.Select(boss);
  }
  static void CheckSkills()
  {
   Reset();c.Begin(CrowAction.Swallow,owner);var maw=boss.TryGetComp<CompCrowMaw>();Req(map.listerThings.ThingsInGroup(ThingRequestGroup.ProjectileInterceptor).Contains(boss),"not registered interceptor");
   var bullet=(Projectile)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Bullet_Revolver"));GenSpawn.Spawn(bullet,owner.Position,map);bullet.Launch(owner,boss,boss,ProjectileHitFlags.IntendedTarget);Vector3 center=boss.Position.ToVector3Shifted();
   Req(maw.CheckIntercept(bullet,center+new Vector3(0,0,20),center-new Vector3(0,0,20))&&c.charge==1,"fast front shot escaped");
   Req(!maw.CheckIntercept(bullet,center+new Vector3(20,0,0),center)&&!maw.CheckIntercept(bullet,center-new Vector3(0,0,20),center),"flank/rear swallowed");
   Req(!maw.CheckIntercept(bullet,center+new Vector3(0,0,2),center+new Vector3(0,0,9)),"outgoing swallowed");
   for(int i=0;i<20;i++)maw.CheckIntercept(bullet,center+new Vector3(0,0,20),center);Req(c.charge==8,"charge cap");
   bullet.Destroy();c.Finish();Req(!maw.Active,"maw active after skill");Pass("native projectile interception: fast incoming front shots swallowed, rear/flank/outgoing pass; capped charge and no permanent shield");
   Reset();c.Begin(CrowAction.WellWarning,owner);var well=c.aim;Move(owner,well+new IntVec3(4,0,0));Advance(90);Advance(30);Req(owner.Position.DistanceTo(well)<4,"gravity did not pull");Move(owner,well+new IntVec3(7,0,0));var outside=owner.Position;Advance(30);Req(owner.Position==outside,"pull hit outside radius");Pass("gravity telegraph followed by limited pulling; leaving radius escapes");
   Reset();c.Begin(CrowAction.Feathers,owner);var frozen=c.strikes.ToList();Move(owner,new IntVec3(100,0,104));Advance(90);Req(c.strikeIndex==1&&c.strikes.SequenceEqual(frozen),"first feather or snapshot positions");Advance(30);Req(c.strikeIndex==2,"second feather timing");Advance(30);Req(c.action==CrowAction.Idle,"third feather not resolved");Pass("three sequential feather strikes keep snapshot locations rather than homing");
   Reset();
   // Spread actual injuries across external parts instead of destroying a single vital part.
   foreach(var injury in boss.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList())injury.Heal(injury.Severity);
   for(int i=0;i<500&&boss.health.summaryHealth.SummaryHealthPercent>.5f&&!boss.Dead&&!boss.Downed;i++)
   {
    var part=boss.health.hediffSet.GetNotMissingParts().Where(p=>p.depth==BodyPartDepth.Outside&&p.coverageAbs>0).OrderByDescending(p=>boss.health.hediffSet.GetPartHealth(p)/p.def.GetMaxHealth(boss)).First();
    var info=TestHit(Math.Min(10,part.def.GetMaxHealth(boss)*.1f));info.SetHitPart(part);boss.TakeDamage(info);
   }
   report.Add("HEALTH phase trigger="+boss.health.summaryHealth.SummaryHealthPercent+", downed="+boss.Downed+", dead="+boss.Dead);
   c.CompTick();Req(c.enraged&&!boss.Dead&&!boss.Downed,"second phase unreachable before death/downing");
   c.Begin(CrowAction.Nova,owner);Advance(150);Req(c.action==CrowAction.Recovery,"nova has no recovery");Advance(30);Req(!boss.Flying,"nova recovery not grounded");Pass("real damage triggers half-health second phase before downing; nova ends in grounded counterattack window");
   foreach(var injury in boss.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList())injury.Heal(injury.Severity);
   Reset();c.nextSkill=now+180;c.sequence=0;var initial=boss.Position;bool moved=false,acted=false;
   for(int tick=0;tick<500;tick++){Find.TickManager.DoSingleTick();moved|=boss.Position!=initial;acted|=c.Busy;}
   now=Find.TickManager.TicksGame;Req(moved&&acted&&!boss.Dead,"native tick/AI did not move and use skills");Pass("500 actual game ticks exercise think-tree movement and automatic skill selection");
  }
  static void CheckRelic()
  {
   var def=DefDatabase<ThingDef>.GetNamed("YJZ_LightlessCorona");int before=map.listerThings.ThingsOfDef(def).Count;boss.Kill(null);Req(boss.Dead&&map.listerThings.ThingsOfDef(def).Count==before+1,"relic missing");boss.Kill(null);Req(map.listerThings.ThingsOfDef(def).Count==before+1,"duplicate relic");Pass("death drops exactly one unique horn/black-sun relic; repeated death callback cannot duplicate it");
  }
  static void ShowNodes()
  {
   var story=GameComponent_YunjianziPursuit.Instance;story.nodes.Clear();
   Find.Selector.ClearSelection();Find.CameraDriver.SetRootPosAndSize(new Vector3(90,0,87),18);
  }
  static void DrawNodes()
  {
   var material=(Material)AccessTools.Method(typeof(Building_YunjianziNode),"NodeMaterial").Invoke(null,new object[]{4,false});
   for(int i=0;i<3;i++){var mesh=(Mesh)AccessTools.Method(typeof(Building_YunjianziNode),"NodeMesh").Invoke(null,new object[]{4,i});Graphics.DrawMesh(mesh,new Vector3(80+i*10,AltitudeLayer.Building.AltitudeFor(),85),Quaternion.identity,material,0);}
  }
 }
}
