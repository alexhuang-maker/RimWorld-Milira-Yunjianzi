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
    public static class JellyfishRuntime
    {
        static bool started,staged,done,loading;
        static int frame,phase;
        static Map map;
        static Pawn owner,host,other;
        static readonly List<string> report=new List<string>();
        static string ReportPath=>Path.Combine(GenFilePaths.SaveDataFolderPath,"jellyfish-audit.txt");
        static JellyfishRuntime()
        {
            if(!GenCommandLine.CommandLineArgPassed("YJZJellyfishAudit"))return;
            var h=new Harmony("yunjianzi.jellyfish.audit");
            h.Patch(AccessTools.Method(typeof(UIRoot_Entry),nameof(UIRoot_Entry.UIRootUpdate)),postfix:new HarmonyMethod(typeof(JellyfishRuntime),nameof(Entry)));
            h.Patch(AccessTools.Method(typeof(Root_Play),"Update"),postfix:new HarmonyMethod(typeof(JellyfishRuntime),nameof(Play)));
        }
        static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
        static void Pass(string label){report.Add("PASS "+label);File.WriteAllLines(ReportPath,report);}
        static Pawn NewHost()=>PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("YJZ_Entity_Jellyfish"),Faction.OfEntities);
        static void Entry()
        {
            if(started||Find.ScreenshotModeHandler==null)return;started=true;Prefs.RunInBackground=true;Application.runInBackground=true;
            File.WriteAllText(ReportPath,"Starting jellyfish runtime audit\n");Current.Game=null;UnityEngine.SceneManagement.SceneManager.LoadScene("Play");
        }
        static void Play()
        {
            if(!started||done||Current.ProgramState!=ProgramState.Playing||LongEventHandler.AnyEventNowOrWaiting)return;
            try
            {
                Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
                foreach(var w in Find.WindowStack.Windows.Where(w=>w.forcePause).ToList()){w.forcePause=false;Find.WindowStack.TryRemove(w,false);}
                if(!staged){Stage();return;}
                frame++;
                if(loading)
                {
                    if(frame<25)return;loading=false;frame=0;map=Find.CurrentMap;owner=GameComponent_YunjianziPursuit.Instance.target;
                    host=map.mapPawns.AllPawnsSpawned.Single(p=>p.TryGetComp<CompJellyfish>()!=null&&p.Position.x==90);
                    other=map.mapPawns.AllPawnsSpawned.Single(p=>p.TryGetComp<CompJellyfish>()!=null&&p!=host);
                    if(phase==1)
                    {
                        var c=host.TryGetComp<CompJellyfish>();
                        Require(c.Remaining==2&&!c.collapsed&&host.Flying&&c.companions.Count==3,"partial death state lost");
                        int alive=c.companions.Count(p=>p!=null&&!p.Dead);c.DeployCompanions();c.EnsureCompanions();
                        Require(alive==2&&c.companions.Count(p=>p!=null&&!p.Dead)==2,"companions duplicated after load");
                        foreach(var p in c.companions.Where(p=>p!=null&&!p.Dead))Require(p.TryGetComp<CompYunjianziEntity>().jellyMaster==host,"bond reference lost");
                        CheckInvulnerable(host);Pass("mid-combat save/load retains two living bonds, immunity and unique companion references");
                        c.companions[1].Kill(null);Require(c.Remaining==1&&c.Airborne&&host.Flying&&!host.Downed,"two kills caused early collapse");
                        c.companions[2].Kill(null);
                        for(int tick=0;tick<60;tick++)host.flight.FlightTick();
                        Require(c.collapsed&&c.Remaining==0&&host.Downed&&!host.Dead&&!host.Flying,"third kill did not leave a living grounded pawn");
                        Require(host.health.capacities.GetLevel(PawnCapacityDefOf.Moving)==0&&host.stances.stunner.Stunned,"collapse not immobile/stunned");
                        Require(other.TryGetComp<CompJellyfish>().Remaining==3&&other.Flying&&!other.Downed,"unrelated jellyfish collapsed");
                        var pos=host.Position;
                        for(int tick=0;tick<200;tick++){host.TryGetComp<CompJellyfish>().CompTick();host.flight.StartFlying();host.flight.FlightTick();}
                        Require(host.Position==pos&&!host.Flying&&host.Downed,"collapsed host recovered movement or flight");
                        Pass("only third companion death causes permanent grounded stun; other groups remain independent");
                        Find.Selector.ClearSelection();Find.Selector.Select(host);Find.CameraDriver.SetRootPosAndSize(host.DrawPos,10);
                        phase=2;return;
                    }
                    if(phase==3)
                    {
                        var c=host.TryGetComp<CompJellyfish>();
                        Require(c.collapsed&&c.killedMask==7&&host.Downed&&!host.Flying&&!host.Dead,"collapsed state not preserved");
                        int count=map.mapPawns.AllPawnsSpawned.Count;c.EnsureCompanions();c.DeployCompanions();
                        Require(map.mapPawns.AllPawnsSpawned.Count==count,"fallen host resummoned companions");
                        host.TakeDamage(new DamageInfo(DamageDefOf.Cut,200,99,-1,owner,host.RaceProps.body.corePart));
                        Require(host.Dead,"grounded weak host still invulnerable");
                        Require(!map.listerThings.AllThings.Any(t=>t.def.defName=="YJZ_UnfinishedAxiom"||t.def.defName=="YJZ_StarTombRemains"),"medium dropped boss relic");
                        Pass("collapsed save/load remains immobile and vulnerable; ordinary damage kills weak host with no boss relic");
                        done=true;Application.Quit();return;
                    }
                }
                if(phase==0)
                {
                    if(frame==12)ScreenshotTaker.TakeNonSteamShot("jellyfish-flying-companions");
                    if(frame<20)return;
                    host.TryGetComp<CompJellyfish>().companions[0].Kill(null);
                    Require(host.TryGetComp<CompJellyfish>().Remaining==2&&host.Flying,"first death invalid");
                    phase=1;SaveAndLoad("浮母两道共生验收");return;
                }
                if(phase==2)
                {
                    if(frame==12)ScreenshotTaker.TakeNonSteamShot("jellyfish-collapsed");
                    if(frame<20)return;phase=3;SaveAndLoad("浮母坠地验收");
                }
            }
            catch(Exception e){report.Add("FAIL "+e);File.WriteAllLines(ReportPath,report);done=true;Application.Quit();}
        }
        static void SaveAndLoad(string name)
        {GameDataSaveLoader.SaveGame(name);loading=true;frame=0;GameDataSaveLoader.LoadGame(name);}
        static void CheckInvulnerable(Pawn pawn)
        {
            float before=pawn.health.summaryHealth.SummaryHealthPercent;
            foreach(var def in new[]{DamageDefOf.Cut,DamageDefOf.Bullet,DamageDefOf.Bomb,DamageDefOf.Flame,DamageDefOf.EMP})
                pawn.TakeDamage(new DamageInfo(def,99999,99,-1,owner));
            pawn.Kill(null);
            Require(!pawn.Dead&&!pawn.Downed&&Math.Abs(pawn.health.summaryHealth.SummaryHealthPercent-before)<.0001f,"flying host hurt or directly killed");
        }
        static void Stage()
        {
            staged=true;map=Find.CurrentMap;Find.TickManager.DebugSetTicksGame(60000);
            foreach(var p in map.mapPawns.AllPawnsSpawned.ToList())p.Destroy(DestroyMode.Vanish);
            foreach(var c in new CellRect(35,35,125,125).ClipInsideMap(map))
            {
                foreach(var t in c.GetThingList(map).ToList())if(t.def.destroyable)t.Destroy(DestroyMode.Vanish);
                map.terrainGrid.SetTerrain(c,TerrainDefOf.Soil);map.roofGrid.SetRoof(c,null);map.fogGrid.Unfog(c);
            }
            owner=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("YJZ_Yunjianzi"),Faction.OfPlayer);GenSpawn.Spawn(owner,new IntVec3(90,0,120),map);
            var cultivation=owner.TryGetComp<CompYunjianziCultivation>();
            if(!cultivation.HasOpenedBoundScroll)culit(cultivation);
            cultivation.RealmHediff.Severity=4;
            var story=GameComponent_YunjianziPursuit.Instance;story.enabled=story.initialized=story.finished=true;story.target=owner;story.nodes.Clear();
            var kind=DefDatabase<PawnKindDef>.GetNamed("YJZ_Entity_Jellyfish");
            Require(!kind.ConfigErrors().Any()&&!kind.race.ConfigErrors().Any()&&!kind.isBoss,"invalid jellyfish definitions");
            Require(YunjianziEntityRules.IsMedium(9)&&!YunjianziEntityRules.IsBoss(9),"jellyfish misclassified as boss");
            var seen=new HashSet<int>();bool duplicate=false;
            for(int trial=0;trial<24;trial++)
            {
                var p=NewHost();var c=p.TryGetComp<CompJellyfish>();c.EnsureCompanions();
                var ids=c.companions.Select(q=>q.TryGetComp<CompYunjianziEntity>().Role).ToList();
                Require(ids.Count==3&&ids.All(i=>i>=0&&i<5),"companions not exactly three small entities");
                foreach(var role in ids)seen.Add(role);duplicate|=ids.Distinct().Count()<3;
                foreach(var q in c.companions)q.Destroy(DestroyMode.Vanish);p.Destroy(DestroyMode.Vanish);
            }
            Require(seen.Count==5&&duplicate,"random roster did not cover all five or allow duplicates");
            Pass("M-tier definition; exactly three independently random companions, all five kinds and duplicate kinds observed");
            // The actual generation path must include companions in the returned raid list and retain the true boss.
            List<Pawn> generated=null;
            for(int trial=0;trial<20;trial++)
            {
                generated=YunjianziEntities.Generate(6000,true,0);
                if(generated.Any(p=>p.TryGetComp<CompJellyfish>()!=null))break;
                foreach(var p in generated)p.Destroy(DestroyMode.Vanish);generated=null;
            }
            Require(generated!=null,"jellyfish never generated in M roster");
            var j=generated.Single(p=>p.TryGetComp<CompJellyfish>()!=null).TryGetComp<CompJellyfish>();
            Require(j.companions.All(generated.Contains)&&generated.Count(p=>YunjianziEntityRules.IsBoss(p.TryGetComp<CompYunjianziEntity>().Role))==1,"raid omitted companions or mistook jellyfish for boss");
            Require(generated.Single(p=>YunjianziEntityRules.IsBoss(p.TryGetComp<CompYunjianziEntity>().Role)).TryGetComp<CompYunjianziEntity>().Role==8,"wrong guardian mapping");
            foreach(var p in generated)p.Destroy(DestroyMode.Vanish);
            Pass("raid generation includes companion trio in the assault roster and preserves the separate correct node boss");
            host=NewHost();GenSpawn.Spawn(host,new IntVec3(90,0,90),map);host.Rotation=Rot4.South;
            other=NewHost();GenSpawn.Spawn(other,new IntVec3(120,0,90),map);
            var comp=host.TryGetComp<CompJellyfish>();
            for(int i=0;i<3;i++)
            {
                var guard=comp.companions[i];guard.Position=new IntVec3(85+i*5,0,85);guard.Notify_Teleported();guard.Rotation=Rot4.South;
                var bond=guard.TryGetComp<CompYunjianziEntity>();
                Require(guard.Spawned&&bond.jellyMaster==host&&bond.jellySlot==i&&guard.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("YJZ_JellyBond")),"missing companion bond or marker");
                Require(guard.GetStatValue(StatDefOf.IncomingDamageFactor)<.81f,"bond did not reduce damage");
            }
            Require(host.TryGetAttackVerb(owner)==null,"host unexpectedly has an attack verb");
            CheckInvulnerable(host);
            for(int tick=0;tick<600;tick++)
            {
                if(tick%30==0){host.flight.Notify_JobStarted(JobMaker.MakeJob(JobDefOf.Wait));host.flight.ForceLand();}
                host.flight.FlightTick();other.flight.FlightTick();Require(host.Flying,"flight interrupted by job or timer");
            }
            Pass("airborne immunity blocks five damage types and direct Kill; continuous native flight survives job changes and forced landing");
            Require(!host.GetInspectString().Contains("\n\n"),"blank inspect lines");
            Find.Selector.ClearSelection();Find.Selector.Select(host);Find.CameraDriver.SetRootPosAndSize(new Vector3(90,0,88),13);
        }
        static void culit(CompYunjianziCultivation c)=>c.CompleteBoundScrollStudy((Thing)AccessTools.Method(typeof(CompYunjianziCultivation),"FindBoundScroll").Invoke(c,null));
    }
}
