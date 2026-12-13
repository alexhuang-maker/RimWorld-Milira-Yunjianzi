using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;
namespace Yunjianzi
{
 [StaticConstructorOnStartup]
 public static class HuashenRuntime
 {
  static bool started,staged,loading,done,recovering;static int frame,phase,duelStart,lastOrder;static Map map;static Pawn cycle,world,lydia,opponent;static readonly List<string> lines=new List<string>();static readonly List<string> errors=new List<string>();
  static string Report=>Path.Combine(GenFilePaths.SaveDataFolderPath,"huashen-audit.txt");
  static HuashenRuntime(){if(!GenCommandLine.CommandLineArgPassed("YJZHuashenAudit"))return;var h=new Harmony("yunjianzi.huashen.audit");h.Patch(AccessTools.Method(typeof(UIRoot_Entry),nameof(UIRoot_Entry.UIRootUpdate)),postfix:new HarmonyMethod(typeof(HuashenRuntime),nameof(Entry)));h.Patch(AccessTools.Method(typeof(Root_Play),"Update"),postfix:new HarmonyMethod(typeof(HuashenRuntime),nameof(Play)));h.Patch(AccessTools.Method(typeof(Log),"Error",new[]{typeof(string)}),prefix:new HarmonyMethod(typeof(HuashenRuntime),nameof(Error)));}
  static void Error(string __0){if(errors.Count<30)errors.Add(__0);}
  static float Shield(Pawn p){var c=p.apparel?.WornApparel.SelectMany(a=>a.AllComps).FirstOrDefault(x=>x.GetType().Name=="Comp_DeflectorShield");return c==null?-1:Convert.ToSingle(AccessTools.Property(c.GetType(),"Energy").GetValue(c));}
  [HarmonyPatch(typeof(Pawn_YunjianziEntity),nameof(Pawn_YunjianziEntity.Kill))]
  public static class DeathTrace{static void Prefix(Pawn_YunjianziEntity __instance,DamageInfo? dinfo,Hediff exactCulprit){if(!GenCommandLine.CommandLineArgPassed("YJZHuashenAudit")||!HuashenResistance.Applies(__instance))return;Note($"DEATH {__instance.def.defName} damage={dinfo?.Def.defName}/{dinfo?.Amount}, culprit={exactCulprit?.def.defName}, injuries={string.Join(";",__instance.health.hediffSet.hediffs.Select(h=>h.def.defName+":"+h.Severity+":"+h.Part?.def.defName))}\n{Environment.StackTrace}");}}
  static void Req(bool yes,string msg){if(!yes)throw new Exception(msg);}
  static void Note(string s){lines.Add(s);File.WriteAllLines(Report,lines);}
  static void Entry(){if(started||Find.ScreenshotModeHandler==null)return;started=true;Prefs.RunInBackground=true;Application.runInBackground=true;Current.Game=null;UnityEngine.SceneManagement.SceneManager.LoadScene("Play");}
  static Pawn Spawn(string id,IntVec3 cell,Faction faction=null){var p=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed(id),faction??Faction.OfEntities);GenSpawn.Spawn(p,cell,map);return p;}
  static void Play()
  {
   if(!started||done||Current.ProgramState!=ProgramState.Playing||LongEventHandler.AnyEventNowOrWaiting)return;
   try{
    foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList()){w.forcePause=false;Find.WindowStack.TryRemove(w,false);}
    if(!staged){Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;Stage();return;}
    frame++;
    if(loading){Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;if(frame<30)return;loading=false;map=Find.CurrentMap;cycle=map.mapPawns.AllPawnsSpawned.Single(p=>p.def.defName=="YJZ_Entity_Reincarnation");world=map.mapPawns.AllPawnsSpawned.Single(p=>p.def.defName=="YJZ_Entity_WorldEnd");var c=cycle.TryGetComp<CompReincarnation>();var e=world.TryGetComp<CompWorldEnd>();Req(c.bindings.Count==2&&c.bindings.All(b=>b.Spawned&&CompReincarnation.Bound(b.victim)),"binding save/load");Req(!e.Shielded&&e.exposedUntil>HuashenUtility.Now&&e.initialized,"exposure save/load");Req(e.brood.All(p=>p.TryGetComp<CompYunjianziEntity>().broodMaster==world)&&e.spores.All(s=>s.master==world),"brood/spore owner reload");Note("PASS binding owners/victims, brood/spore ownership and exposure countdown survive reload");Find.TickManager.DebugSetTicksGame(e.exposedUntil+1);e.CompTick();Req(e.Shielded&&world.Flying,"no reascension");Note("PASS exposure expires and native flight/invulnerability resume");phase=GenCommandLine.CommandLineArgPassed("YJZHuashenWorldOnly")?2:0;StartDuel();return;}
    if(phase<0){Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;if(frame==10)ScreenshotTaker.TakeNonSteamShot("huashen-bosses-binding-preview");if(frame<25)return;GameDataSaveLoader.SaveGame("化神Boss独立验收");loading=true;frame=0;GameDataSaveLoader.LoadGame("化神Boss独立验收");return;}
    Find.TickManager.CurTimeSpeed=TimeSpeed.Superfast;
    if(frame%60==0)Fight();
    if(frame%600==0)Note($"PROGRESS {opponent.def.defName} ticks={HuashenUtility.Now-duelStart} Lydia={lydia.health.summaryHealth.SummaryHealthPercent:F3} shield={Shield(lydia):F2} Boss={opponent.health.summaryHealth.SummaryHealthPercent:F3} down={opponent.Downed} jobs={lydia.CurJob?.def.defName}/{opponent.CurJob?.def.defName}");
    int elapsed=HuashenUtility.Now-duelStart;
    if(lydia.Dead||lydia.Downed||opponent.Dead||elapsed>=(phase==2?36000:18000))
    {
     Note($"BENCH {opponent.def.defName}: ticks={elapsed}, LydiaHealth={lydia.health.summaryHealth.SummaryHealthPercent:F3}, shield={Shield(lydia):F2}, LydiaDown={lydia.Downed}, LydiaDead={lydia.Dead}, BossHealth={opponent.health.summaryHealth.SummaryHealthPercent:F3}, BossDead={opponent.Dead}; automated melee/abilities; world retreat enabled={!GenCommandLine.CommandLineArgPassed("YJZHuashenNoRetreat")}");
     if(++phase<3){StartDuel();return;}foreach(var err in errors)Note("ERROR "+err);Note("COMPLETE");done=true;Application.Quit();
    }
   }catch(Exception ex){Note("FAIL "+ex);done=true;Application.Quit();}
  }
  static void Stage()
  {
   staged=true;DebugViewSettings.neverForceNormalSpeed=true;map=Find.CurrentMap;
   foreach(var p in map.mapPawns.AllPawnsSpawned.ToList())p.Destroy();
   foreach(var x in new CellRect(25,25,150,150).ClipInsideMap(map)){foreach(var t in x.GetThingList(map).ToList())if(t.def.destroyable)t.Destroy();map.terrainGrid.SetTerrain(x,TerrainDefOf.Soil);map.roofGrid.SetRoof(x,null);map.fogGrid.Unfog(x);}
   foreach(var name in new[]{"YJZ_Entity_Reincarnation","YJZ_Entity_WorldEnd","YJZ_BindingTentacle","YJZ_WorldSpore"}){var d=DefDatabase<ThingDef>.GetNamed(name);Req(!d.ConfigErrors().Any(),name+": "+string.Join(";",d.ConfigErrors()));}
   Req(Enumerable.Range(0,13).Count(YunjianziEntityRules.IsBoss)==5,"five bosses");
   for(int n=0;n<5;n++)Req(YunjianziEntityRules.BossRealm(YunjianziEntityRules.GuardianForNode(n))==(n==1||n==2?4:5),"realm node gate");
   Note("PASS definitions and five guardians: Tomb/Crow golden core, Truth/Reincarnation/WorldEnd huashen");
   cycle=Spawn("YJZ_Entity_Reincarnation",new IntVec3(70,0,70));var c=cycle.TryGetComp<CompReincarnation>();
   var people=new List<Pawn>();for(int i=0;i<4;i++){var p=Spawn("Colonist",new IntVec3(75+i*2,0,70),Faction.OfPlayer);p.drafter.Drafted=true;people.Add(p);}
   Req(c.BeginBind()&&c.targets.Count==2,"half selection");c.ResolveBind();Req(c.bindings.Count==2&&people.Count(CompReincarnation.Bound)==2,"two bindings");
   var b=c.bindings[0];var victim=b.victim;float health=victim.health.summaryHealth.SummaryHealthPercent;
   Req(!victim.meleeVerbs.TryGetMeleeVerb(cycle).TryStartCastOn(cycle),"bound cast allowed");victim.pather.StartPath(new IntVec3(80,0,80),PathEndMode.OnCell);Req(!victim.pather.Moving,"bound movement allowed");
   b.TakeDamage(new DamageInfo(DamageDefOf.Blunt,9999,99,-1,people.First(p=>!CompReincarnation.Bound(p))));Req(!CompReincarnation.Bound(victim)&&victim.health.summaryHealth.SummaryHealthPercent==health,"rescue hurt victim or failed");c.ReleaseAll();
   Note("PASS half binding, movement/cast suppression and ally destruction releases without hostage damage");
   for(int i=1;i<people.Count;i++){people[i].Position=new IntVec3(140+i,0,140);people[i].Notify_Teleported();}Req(!c.BeginBind(),"solo bind softlock");
   for(int i=0;i<people.Count;i++){people[i].Position=new IntVec3(75+i*2,0,70);people[i].Notify_Teleported();}
   Req(c.BeginBind(),"bind restart");foreach(var p in c.targets){p.Position+=new IntVec3(0,0,4);p.Notify_Teleported();}c.ResolveBind();Req(c.bindings.Count==0,"warning could not evade");
   Note("PASS solo exemption and fixed warning positions can be evaded");
   for(int i=0;i<people.Count;i++){people[i].Position=new IntVec3(75+i*2,0,70);people[i].Notify_Teleported();}c.BeginBind();c.ResolveBind();
   world=Spawn("YJZ_Entity_WorldEnd",new IntVec3(100,0,95));var e=world.TryGetComp<CompWorldEnd>();e.CompTick();Req(e.brood.Count==14&&world.Flying&&e.Shielded,"opening brood/flight");
   float before=world.health.summaryHealth.SummaryHealthPercent;world.TakeDamage(new DamageInfo(DamageDefOf.Blunt,9999,99,-1,people[0]));Req(world.health.summaryHealth.SummaryHealthPercent==before,"shield leak");
   var tester=Spawn("Milira_DarkWarrior",new IntVec3(145,0,145),Faction.OfPlayer);
   var smite=tester.abilities.abilities.Single(a=>a.def.defName=="MiliraImperium_SmiteVital").EffectComps.Single(x=>x.GetType().Name=="CompAbilityEffect_SmiteVital");
   smite.Apply(world,LocalTargetInfo.Invalid);Req(!world.Dead&&!world.Downed&&world.health.summaryHealth.SummaryHealthPercent==before,"smite bypassed brood shield");
   smite.Apply(cycle,LocalTargetInfo.Invalid);Req(!cycle.Dead&&!cycle.Downed&&cycle.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any(),"smite must wound rather than execute");
   var choke=tester.abilities.abilities.Single(a=>a.def.defName=="MiliraImperium_PsionicChoke").EffectComps.Single(x=>x.GetType().Name=="CompAbilityEffect_PsionicChokeAoE");
   var ordinary=new List<Pawn>();for(int i=0;i<8;i++)ordinary.Add(Spawn("YJZ_Entity_Blade",new IntVec3(70+i,0,72)));
   choke.Apply(cycle,LocalTargetInfo.Invalid);Req(!cycle.health.forceDowned&&!cycle.Downed&&cycle.stances.stunner.Stunned,"choke should stun without force-down");
   Req(ordinary.All(p=>p.Dead||p.Downed||p.health.forceDowned),"ordinary targets must retain choke outcome");foreach(var p in ordinary)if(!p.Destroyed)p.Destroy();
   var shield=tester.apparel.WornApparel.SelectMany(a=>a.AllComps).Single(x=>x.GetType().Name=="Comp_DeflectorShield");AccessTools.Field(shield.GetType(),"energy").SetValue(shield,6f);
   var pressure=new DamageInfo(DamageDefOf.Cut,42,99,-1,cycle);shield.PostPreApplyDamage(ref pressure,out bool absorbed);Req(absorbed&&Shield(tester)<5.3f,$"boss shield pressure/normal absorption energy={Shield(tester)}, absorbed={absorbed}");
   float injuries=cycle.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h=>h.Severity);
   var hit=people[1].TakeDamage(new DamageInfo(DamageDefOf.Cut,10,99,-1,cycle,people[1].RaceProps.body.corePart));
   Req(hit.totalDamageDealt>0&&Math.Abs(injuries-cycle.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h=>h.Severity)-hit.totalDamageDealt*.5f)<.1f,"lifesteal actual damage");
   var predicates=AccessTools.Field(AccessTools.TypeByName("AM.Controller.ActionController"),"CanBeExecutedPredicates").GetValue(null) as List<Predicate<Pawn>>;Req(predicates.Any(p=>!p(cycle)),"animation execution exclusion");
   tester.Destroy();Note("PASS real Milira smite/choke effects, shield energy pressure, actual-damage lifesteal and animation execution exclusion");
   var outsider=Spawn("YJZ_Entity_Blade",new IntVec3(120,0,120));outsider.Kill(null);e.NotifyBroodKilled(outsider);Req(e.kills==0,"unrelated kill counted");
   e.nextSpawn=0;e.CompTick();Req(e.spores.Count==2,"spore generation");var spore=e.spores[0];spore.born=HuashenUtility.Now-900;
   for(int i=0;i<65&&!spore.Destroyed;i++){Find.TickManager.DebugSetTicksGame(HuashenUtility.Now+1);AccessTools.Method(typeof(Building_WorldSpore),"Tick").Invoke(spore,null);}
   Req(spore.Destroyed&&e.brood.Count==15,"spore hatching");
   Note("PASS 14 opening brood, real damage immunity, unrelated kill excluded, spore matures into a linked enemy");
   foreach(var p in e.brood.ToList()){if(!e.Shielded)break;p.Kill(null);}
   for(int i=0;i<30;i++)world.flight.FlightTick();
   Req(!e.Shielded&&!world.Flying&&e.exposedUntil-HuashenUtility.Now==1200,$"kill quota exposure: shield={e.Shielded}, flying={world.Flying}, kills={e.kills}, time={e.exposedUntil-HuashenUtility.Now}");
   Req(world.TakeDamage(new DamageInfo(DamageDefOf.Blunt,10,99,-1,people[0])).totalDamageDealt>0,"exposed body invulnerable");
   int count=e.spores.Count(s=>s!=null&&!s.Destroyed);e.nextSpawn=0;e.CompTick();Req(e.spores.Count==count,"exposed spawning");
   var erosion=(Hediff_WorldErosion)people[0].health.AddHediff(DefDatabase<HediffDef>.GetNamed("YJZ_WorldErosion"));erosion.Severity=1;erosion.lastExposure=HuashenUtility.Now-100;for(int i=0;i<60;i++)erosion.Tick();Req(erosion.Severity<1&&erosion.Severity>.9f,"erosion recovery should be gradual");
   Note("PASS kill quota opens damageable 20-second window, pauses spawning; erosion fades gradually");
   Find.TickManager.DebugSetTicksGame(HuashenUtility.Now+20);cycle.Rotation=Rot4.South;world.Rotation=Rot4.South;Find.CameraDriver.SetRootPosAndSize(new Vector3(85,0,82),25);phase=-1;frame=0;
  }
  static void StartDuel()
  {
   foreach(var p in map.mapPawns.AllPawnsSpawned.ToList())p.Destroy();foreach(var t in map.listerThings.AllThings.Where(t=>t is Building_BindingTentacle||t is Building_WorldSpore).ToList())t.Destroy();
   lydia=Spawn("Milira_DarkWarrior",new IntVec3(90,0,90),Faction.OfPlayer);lydia.drafter.Drafted=true;var shield=lydia.apparel.WornApparel.SelectMany(a=>a.AllComps).Single(x=>x.GetType().Name=="Comp_DeflectorShield");AccessTools.Field(shield.GetType(),"energy").SetValue(shield,12.6f);
   opponent=Spawn(new[]{"YJZ_Entity_Reincarnation","YJZ_Entity_Truth","YJZ_Entity_WorldEnd"}[phase],new IntVec3(97,0,90));
   LordMaker.MakeNewLord(Faction.OfEntities,new LordJob_AssaultColony(Faction.OfEntities,canKidnap:false,canTimeoutOrFlee:false,canSteal:false),map,new[]{opponent});
   Note($"DETAIL Lydia: healthScale={lydia.HealthScale}, move={lydia.GetStatValue(StatDefOf.MoveSpeed)}, melee={lydia.skills.GetSkill(SkillDefOf.Melee).Level}, weapon={lydia.equipment.Primary?.def.defName}, apparel={string.Join(",",lydia.apparel.WornApparel.Select(a=>a.def.defName))}, abilities={string.Join(",",lydia.abilities.abilities.Select(a=>a.def.defName))}");
   duelStart=HuashenUtility.Now;lastOrder=0;recovering=false;Find.CameraDriver.SetRootPosAndSize(new Vector3(95,0,90),23);Fight();
  }
  static void Fight()
  {
   if(lydia.Dead||lydia.Downed||!lydia.Spawned||opponent.Dead||!opponent.Spawned||HuashenUtility.Now-lastOrder<60)return;lastOrder=HuashenUtility.Now;
   Thing target=opponent;var end=opponent.TryGetComp<CompWorldEnd>();
   if(end!=null&&!end.Shielded)recovering=false;float erosion=lydia.health.hediffSet.hediffs.OfType<Hediff_WorldErosion>().FirstOrDefault()?.Severity??0;
   if(!GenCommandLine.CommandLineArgPassed("YJZHuashenNoRetreat")&&end?.Shielded==true&&erosion>=.65f&&!recovering){recovering=true;Note("TACTIC retreat to recover from erosion");}
   if(recovering)
   {
    if(erosion<=.15f&&Shield(lydia)>=10){recovering=false;Note("TACTIC return after erosion/shield recovery");}
    else
    {
     if(lydia.Position.DistanceTo(opponent.Position)<CompWorldEnd.Radius+6)
     {
      var destination=map.AllCells.Where(c=>c.Standable(map)&&c.DistanceTo(opponent.Position)>CompWorldEnd.Radius+8&&map.reachability.CanReach(lydia.Position,c,PathEndMode.OnCell,TraverseParms.For(lydia))).OrderBy(c=>c.DistanceToSquared(lydia.Position)).FirstOrDefault();
      lydia.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto,destination));return;
     }
     var close=end.brood.Where(p=>p.Spawned&&!p.Dead&&p.Position.DistanceTo(lydia.Position)<5).OrderBy(p=>p.Position.DistanceToSquared(lydia.Position)).FirstOrDefault();
     if(close==null){if(lydia.CurJob?.def!=JobDefOf.Wait_Combat)lydia.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Wait_Combat));return;}target=close;
    }
   }
   if(!recovering&&end?.Shielded==true)target=end.brood.Where(p=>p.Spawned&&!p.Dead).OrderBy(p=>p.Position.DistanceToSquared(lydia.Position)).FirstOrDefault()??opponent;
   if(lydia.CurJob?.ability!=null)return;
   var ability=lydia.abilities.abilities.FirstOrDefault(a=>a.CanCast&&(!(target is Pawn victim)||!victim.Downed||a.def.defName!="MiliraImperium_PsionicChoke")&&new[]{"MiliraImperium_PsionicChoke","MiliraImperium_SmiteVital","MiliraImperium_Skill_SwordII"}.Contains(a.def.defName)&&a.verb.CanHitTarget(target));
   if(ability!=null){var cast=ability.GetJob(target,LocalTargetInfo.Invalid);if(cast!=null){lydia.jobs.TryTakeOrderedJob(cast);return;}}
   if(lydia.CurJob?.def==JobDefOf.AttackMelee&&lydia.CurJob.targetA.Thing==target)return;
   var job=JobMaker.MakeJob(JobDefOf.AttackMelee,target);job.killIncappedTarget=true;lydia.jobs.TryTakeOrderedJob(job);
  }
 }
}
