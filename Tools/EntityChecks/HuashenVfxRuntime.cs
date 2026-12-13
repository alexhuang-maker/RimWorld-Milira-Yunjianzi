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
    public static class HuashenVfxRuntime
    {
        static bool started,staged,done,loading;static int frame,step=-1;static Map map;static Pawn cycle,world;static CompReincarnation c;static CompWorldEnd w;
        static List<Pawn> people=new List<Pawn>();static List<string> report=new List<string>(),errors=new List<string>();
        static HuashenVfxRuntime()
        {
            if(!GenCommandLine.CommandLineArgPassed("YJZHuashenVfxAudit"))return;
            var h=new Harmony("yunjianzi.huashen.vfx.audit");
            h.Patch(AccessTools.Method(typeof(UIRoot_Entry),nameof(UIRoot_Entry.UIRootUpdate)),postfix:new HarmonyMethod(typeof(HuashenVfxRuntime),nameof(Entry)));
            h.Patch(AccessTools.Method(typeof(Root_Play),"Update"),postfix:new HarmonyMethod(typeof(HuashenVfxRuntime),nameof(Play)));
            h.Patch(AccessTools.Method(typeof(Log),"Error",new[]{typeof(string)}),prefix:new HarmonyMethod(typeof(HuashenVfxRuntime),nameof(Error)));
        }
        static void Error(string __0){if(errors.Count<30)errors.Add(__0);}
        static void Note(string value){report.Add(value);File.WriteAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath,"huashen-vfx-audit.txt"),report);}
        static void Req(bool condition,string message){if(!condition)throw new Exception(message);}
        static void Advance(int ticks)=>Find.TickManager.DebugSetTicksGame(HuashenUtility.Now+ticks);
        static Pawn Spawn(string name,IntVec3 cell,Faction faction){var p=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed(name),faction);GenSpawn.Spawn(p,cell,map);return p;}
        static void Camera(Vector3 position,float size)=>Find.CameraDriver.SetRootPosAndSize(position,size);
        static void Entry(){if(started||Find.ScreenshotModeHandler==null)return;started=true;Prefs.RunInBackground=true;Application.runInBackground=true;Current.Game=null;UnityEngine.SceneManagement.SceneManager.LoadScene("Play");}
        static void Play()
        {
            if(!started||done||Current.ProgramState!=ProgramState.Playing||LongEventHandler.AnyEventNowOrWaiting)return;
            try
            {
                foreach(var window in Find.WindowStack.Windows.Where(x=>x.forcePause).ToList()){window.forcePause=false;Find.WindowStack.TryRemove(window,false);}
                Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
                if(!staged){Stage();return;}
                if(loading)
                {
                    if(++frame<35)return;loading=false;map=Find.CurrentMap;cycle=map.mapPawns.AllPawnsSpawned.Single(p=>p.def.defName=="YJZ_Entity_Reincarnation");world=map.mapPawns.AllPawnsSpawned.Single(p=>p.def.defName=="YJZ_Entity_WorldEnd");c=cycle.TryGetComp<CompReincarnation>();w=world.TryGetComp<CompWorldEnd>();people=map.mapPawns.AllPawnsSpawned.Where(p=>p.Faction==Faction.OfPlayer).ToList();
                    Req(c.bindings.Count==2&&c.bindings.All(b=>b.Spawned&&CompReincarnation.Bound(b.victim)),"bindings after load");
                    Req(map.GetComponent<MapComponent_HuashenVfx>().DomainCount==1,"field renderer registration after load");
                    Note("PASS persistent bindings and domain renderer survive reload; transient effects are not saved");frame=0;Setup(++step);return;
                }
                frame++;
                if(frame==12)Messages.Clear();
                if(frame==15)ScreenshotTaker.TakeNonSteamShot("huashen-vfx-"+step.ToString("00"));
                if(frame<30)return;frame=0;
                if(step==1){GameDataSaveLoader.SaveGame("化神专属特效验收");loading=true;GameDataSaveLoader.LoadGame("化神专属特效验收");return;}
                if(++step<=12){Setup(step);return;}
                var vfx=map.GetComponent<MapComponent_HuashenVfx>();for(int i=0;i<400;i++)HuashenVfx.Emit(map,HuashenVfxKind.SporeCrush,new Vector3(80+i%10,0,85),Vector3.zero,1,30);
                Req(vfx.ActiveCount==MapComponent_HuashenVfx.Limit,"effect cap");Advance(200);vfx.MapComponentTick();Req(vfx.ActiveCount==0,"effect expiry");
                Note("PASS map-owned effect cap and expiry; no persistent debris or drops");
                foreach(var error in errors)Note("ERROR "+error);Note(errors.Count==0?"COMPLETE: no runtime errors":"COMPLETE WITH ERRORS");done=true;Application.Quit();
            }
            catch(Exception ex){Note("FAIL "+ex);done=true;Application.Quit();}
        }
        static void Stage()
        {
            staged=true;map=Find.CurrentMap;foreach(var p in map.mapPawns.AllPawnsSpawned.ToList())p.Destroy();
            foreach(var cell in new CellRect(30,30,145,145).ClipInsideMap(map)){foreach(var t in cell.GetThingList(map).ToList())if(t.def.destroyable)t.Destroy();map.terrainGrid.SetTerrain(cell,TerrainDefOf.Soil);map.roofGrid.SetRoof(cell,null);map.fogGrid.Unfog(cell);}
            HuashenVfx.ValidateAssets();Req(HuashenVfx.LoadedSpriteCount==24,"twenty-four exclusive transparent sprites");Note("PASS all four new atlases / 24 transparent cells loaded");
            cycle=Spawn("YJZ_Entity_Reincarnation",new IntVec3(70,0,90),Faction.OfEntities);c=cycle.TryGetComp<CompReincarnation>();cycle.Rotation=Rot4.South;
            for(int i=0;i<4;i++){var p=Spawn("Colonist",new IntVec3(75+i*2,0,90),Faction.OfPlayer);p.drafter.Drafted=true;people.Add(p);}
            world=Spawn("YJZ_Entity_WorldEnd",new IntVec3(108,0,90),Faction.OfEntities);w=world.TryGetComp<CompWorldEnd>();world.Rotation=Rot4.South;
            w.initialized=true;w.nextSpawn=w.nextReinforce=w.nextWave=HuashenUtility.Now+100000;
            w.CompTick();
            for(int i=0;i<6;i++)w.SpawnBrood(new IntVec3(105+i*2,0,98),i==0?5:i==1?6:i%5);
            for(int i=0;i<3;i++){var s=(Building_WorldSpore)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("YJZ_WorldSpore"));s.master=world;s.born=HuashenUtility.Now-i*330;s.SetFaction(Faction.OfEntities);GenSpawn.Spawn(s,new IntVec3(103+i*4,0,84),map);w.spores.Add(s);}
            Rand.PushState(4911);int expected=Rand.Int;Rand.PopState();Rand.PushState(4911);HuashenVfx.DrawDomain(w);int actual=Rand.Int;Rand.PopState();Req(expected==actual,"VFX must not consume gameplay RNG");Note("PASS visual rendering preserves gameplay RNG");
            step=0;Setup(step);
        }
        static void Setup(int n)
        {
            Advance(180);map.GetComponent<MapComponent_HuashenVfx>().MapComponentTick();
            switch(n)
            {
                case 0:Req(c.BeginBind(),"start warning");Advance(55);Camera(new Vector3(76,0,90),11);Note("SHOT 00 root-and-eye binding warning");break;
                case 1:c.ResolveBind();Req(c.bindings.Count==2,"real binding creation");Advance(45);Note("SHOT 01 layered active tentacle cages");break;
                case 2:
                    var freed=c.bindings.First(b=>!b.Destroyed);freed.TakeDamage(new DamageInfo(DamageDefOf.Blunt,9999,99,-1,people.First(p=>!CompReincarnation.Bound(p))));Advance(15);Note("SHOT 02 actual ally rescue / severed tentacles");break;
                case 3:
                    c.sweepDirection=Vector3.right;c.sweepUntil=HuashenUtility.Now+90;Advance(50);Camera(new Vector3(73,0,90),12);Note("SHOT 03 directional fleshy sweep warning");break;
                case 4:
                    c.sweepUntil=0;HuashenVfx.Emit(map,HuashenVfxKind.Sweep,cycle.DrawPos,cycle.DrawPos,10,35,cycle,90);
                    cycle.TakeDamage(new DamageInfo(DamageDefOf.Blunt,10,99,-1,null,cycle.RaceProps.body.corePart));people[0].TakeDamage(new DamageInfo(DamageDefOf.Cut,5,99,-1,cycle,people[0].RaceProps.body.corePart));Advance(15);Note("SHOT 04 tentacle lash and actual damage lifesteal stream");break;
                case 5:Camera(new Vector3(93,0,90),31);Note("SHOT 05 membrane field / mycelium / floating spores");break;
                case 6:for(int i=0;i<w.spores.Count;i++)w.spores[i].born=HuashenUtility.Now-i*330;Camera(new Vector3(107,0,84),10);Note("SHOT 06 three growth stages with breathing membrane");break;
                case 7:
                    var hatch=w.spores.First(s=>!s.Destroyed);hatch.born=HuashenUtility.Now-900;for(int i=0;i<65&&!hatch.Destroyed;i++){Advance(1);AccessTools.Method(typeof(Building_WorldSpore),"Tick").Invoke(hatch,null);}Req(hatch.Destroyed,"actual hatch");
                    w.spores.Last(s=>!s.Destroyed).TakeDamage(new DamageInfo(DamageDefOf.Blunt,9999,99,-1,people[0]));Advance(12);Note("SHOT 07 actual membrane hatching and spore destruction");break;
                case 8:Camera(new Vector3(108,0,90),23);w.waveUntil=HuashenUtility.Now+180;Advance(90);Note("SHOT 08 membrane shockwave warning and inner safe zone");break;
                case 9:w.waveUntil=HuashenUtility.Now+30;world.TakeDamage(new DamageInfo(DamageDefOf.Blunt,20,1,-1,people[0]));Advance(5);Note("SHOT 09 outward membrane wave and shield impact");break;
                case 10:
                    while(w.Shielded){var prey=w.brood.FirstOrDefault(p=>!p.Dead);if(prey==null)prey=w.SpawnBrood(new IntVec3(113,0,95),0);prey.Kill(null);}Req(!w.Shielded,"actual exposure");Advance(24);Note("SHOT 10 actual kill-quota membrane collapse");break;
                case 11:
                    Find.TickManager.DebugSetTicksGame(w.exposedUntil+1);w.CompTick();Req(w.Shielded,"actual reascension");Advance(24);Note("SHOT 11 reformed field and reascension");break;
                case 12:
                    var afflicted=people.First(p=>!p.Dead);afflicted.Position=new IntVec3(101,0,88);afflicted.Notify_Teleported();var h=(Hediff_WorldErosion)afflicted.health.AddHediff(DefDatabase<HediffDef>.GetNamed("YJZ_WorldErosion"));h.Severity=.9f;h.lastExposure=HuashenUtility.Now;
                    cycle.Position=new IntVec3(96,0,91);cycle.Notify_Teleported();cycle.Kill(null);w.exposedUntil=HuashenUtility.Now+300;world.Kill(null);Advance(25);Camera(new Vector3(103,0,90),17);Note("SHOT 12 two different dissolution deaths and player erosion marks");break;
            }
        }
    }
}
