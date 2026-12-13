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
    public static class TruthRuntimeAudit
    {
        static bool started,staged,loading,done;
        static int frames,id;
        static Pawn previewBoss;
        static readonly List<string> results=new List<string>();
        static string Report=>Path.Combine(GenFilePaths.SaveDataFolderPath,"truth-audit.txt");
        static TruthRuntimeAudit()
        {
            if(!GenCommandLine.CommandLineArgPassed("YJZTruthAudit"))return;
            var h=new Harmony("yunjianzi.truth.audit");
            h.Patch(AccessTools.Method(typeof(UIRoot_Entry),nameof(UIRoot_Entry.UIRootUpdate)),postfix:new HarmonyMethod(typeof(TruthRuntimeAudit),nameof(Entry)));
            h.Patch(AccessTools.Method(typeof(Root_Play),"Update"),postfix:new HarmonyMethod(typeof(TruthRuntimeAudit),nameof(Play)));
        }
        static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
        static void Check(string name,Action body)
        {try{body();results.Add("PASS "+name);}catch(Exception e){results.Add("FAIL "+name+": "+e);}File.WriteAllLines(Report,results);}
        static void Entry()
        {
            if(started||Find.ScreenshotModeHandler==null)return;started=true;
            Prefs.RunInBackground=true;Application.runInBackground=true;
            Check("definition and generated graphic",()=>{
                var k=DefDatabase<PawnKindDef>.GetNamed("YJZ_Entity_Truth");
                Require(k.combatPower==2400&&k.isBoss&&k.race.race.baseHealthScale==16&&k.race.tools[0].power==40,"boss budget and durability");
                Require(!k.race.ConfigErrors().Any()&&!k.ConfigErrors().Any(),"config errors");
                var graphic=k.lifeStages[0].bodyGraphicData.Graphic;
                Require(graphic is Graphic_YunjianziEntity&&graphic.MatSingle.mainTexture.width>500,"graphic");
                foreach(var mat in new[]{graphic.MatNorth,graphic.MatEast,graphic.MatSouth,graphic.MatWest})
                    Require(mat!=null&&mat!=BaseContent.BadMat,"directional material");
            });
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
                    if(++frames<30)return;
                    Check("shield phases, timers and buff target persist through save/load",()=>{
                        var c=Find.Maps.SelectMany(m=>m.mapPawns.AllPawnsSpawned).First(p=>p.thingIDNumber==id).TryGetComp<CompTruth>();
                        Require(c.secondPhase&&Math.Abs(c.complete-217)<.01&&c.scanTarget!=null&&c.copyType==1&&c.copyUntil>c.Now,
                            $"state phase={c.secondPhase} shield={c.complete} target={c.scanTarget} copy={c.copyType} until={c.copyUntil} now={c.Now}");
                        Require(c.Radius==12&&c.BarrierActive,"loaded barrier");
                    });
                    File.WriteAllLines(Report,results);done=true;if(GenCommandLine.CommandLineArgPassed("YJZTruthBattle"))TruthBattle.Start();else Application.Quit();return;
                }
                if(staged)
                {
                    if(++frames==20)ScreenshotTaker.TakeNonSteamShot("truth-geometry-and-dome");
                    if(frames==22){Find.CameraDriver.SetRootPosAndSize(previewBoss.DrawPos+new Vector3(0,0,.8f),9);previewBoss.Rotation=Rot4.South;}
                    if(frames==30)ScreenshotTaker.TakeNonSteamShot("truth-front");
                    if(frames==32)previewBoss.Rotation=Rot4.West;
                    if(frames==40)ScreenshotTaker.TakeNonSteamShot("truth-side");
                    if(frames==42)previewBoss.Rotation=Rot4.North;
                    if(frames==50)ScreenshotTaker.TakeNonSteamShot("truth-back");
                    if(frames<60)return;
                    GameDataSaveLoader.SaveGame("真理曲象验收副本");loading=true;frames=0;
                    GameDataSaveLoader.LoadGame("真理曲象验收副本");return;
                }
                staged=true;Find.TickManager.DebugSetTicksGame(60000);
                var map=Find.CurrentMap??Find.Maps.First();var cell=map.Center;
                foreach(var pos in CellRect.CenteredOn(cell,25).ClipInsideMap(map))
                {
                    foreach(var t in pos.GetThingList(map).ToList())if(!(t is Pawn)&&t.def.destroyable)t.Destroy(DestroyMode.Vanish);
                    map.terrainGrid.SetTerrain(pos,TerrainDefOf.Soil);map.roofGrid.SetRoof(pos,null);map.fogGrid.Unfog(pos);
                }
                var boss=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("YJZ_Entity_Truth"),Faction.OfEntities);
                GenSpawn.Spawn(boss,cell,map);previewBoss=boss;boss.Rotation=Rot4.South;id=boss.thingIDNumber;var c=boss.TryGetComp<CompTruth>();var b=boss.TryGetComp<CompTruthBarrier>();
                var attacker=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);GenSpawn.Spawn(attacker,cell+new IntVec3(18,0,0),map);
                Check("radius is exactly twice loaded centurion definition",()=>Require(c.Radius==2*DefDatabase<ThingDef>.GetNamed("Mech_Centurion").GetCompProperties<CompProperties_ProjectileInterceptor>().radius,"radius mismatch"));
                Check("registered vanilla interception and incoming/outgoing boundary",()=>{
                    Require(map.listerThings.ThingsInGroup(ThingRequestGroup.ProjectileInterceptor).Contains(boss),"not registered");
                    var bullet=(Projectile)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Bullet_Revolver"));
                    Require(b.CheckIntercept(bullet,boss.DrawPos+new Vector3(20,0,0),boss.DrawPos-new Vector3(20,0,0)),"fast crossing bypass");
                    Require(!b.CheckIntercept(bullet,boss.DrawPos,boss.DrawPos+new Vector3(20,0,0)),"outgoing blocked");
                    Require(!b.CheckIntercept(bullet,boss.DrawPos+new Vector3(5,0,0),boss.DrawPos),"inside blocked");
                });
                Check("outside direct damage blocked before geometric shield",()=>{
                    float before=c.triangle;var result=boss.TakeDamage(new DamageInfo(DamageDefOf.Bullet,100,1,-1,attacker));
                    Require(result.totalDamageDealt==0&&c.triangle==before,"outside damage leaked");
                });
                attacker.Position=cell+new IntVec3(5,0,0);attacker.Notify_Teleported();
                Check("inside attacks deplete the correct geometric shield",()=>{
                    float before=c.triangle;boss.TakeDamage(new DamageInfo(DamageDefOf.Bullet,50,1,-1,attacker));
                    Require(c.triangle<before&&c.square==480&&c.circle==300,"sector selection");
                });
                Check("inside bullet remains valid after shooter exits dome",()=>{
                    var bullet=(Projectile)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Bullet_Revolver"));
                    GenSpawn.Spawn(bullet,attacker.Position,map);
                    bullet.Launch(attacker,attacker.Position.ToVector3Shifted(),boss,boss,ProjectileHitFlags.IntendedTarget);
                    attacker.Position=cell+new IntVec3(18,0,0);attacker.Notify_Teleported();
                    float before=c.triangle;
                    AccessTools.Method(typeof(Bullet),"Impact").Invoke(bullet,new object[]{boss,false});
                    Require(c.triangle<before,"shooter movement invalidated shot");
                    Require(!TruthBoundary.SpatiallyResolved,"damage context leaked");
                    attacker.Position=cell+new IntVec3(5,0,0);attacker.Notify_Teleported();
                });
                Check("outside explosion cannot affect inside cell",()=>{
                    var explosion=(Explosion)GenSpawn.Spawn(ThingDefOf.Explosion,cell+new IntVec3(13,0,0),map);
                    // A null damage def would throw if the real AffectCell body were entered.
                    AccessTools.Method(typeof(Explosion),"AffectCell").Invoke(explosion,new object[]{cell});
                    explosion.Destroy();
                });
                Check("breaking scan component interrupts copy and rewards target",()=>{
                    c.triangle=10;c.scanTarget=attacker;c.scanShape=0;c.scanUntil=c.Now+120;
                    var damage=new DamageInfo(DamageDefOf.Cut,20,0,-1,attacker);c.PostPreApplyDamage(ref damage,out bool absorbed);
                    Require(c.triangle==0&&c.scanUntil==0&&attacker.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("YJZ_TruthInsight")),"scan not interrupted");
                });
                Check("inner shield break exposes body but outer field remains unbreakable",()=>{
                    c.secondPhase=true;c.complete=10;
                    var damage=new DamageInfo(DamageDefOf.Cut,20,0,-1,attacker);c.PostPreApplyDamage(ref damage,out bool absorbed);
                    Require(c.complete==0&&c.Vulnerable&&b.Active,"barrier did not fall");
                    Require(b.CheckIntercept(null,boss.DrawPos+new Vector3(20,0,0),boss.DrawPos),"outer barrier dropped during vulnerability");
                    attacker.Position=cell+new IntVec3(18,0,0);attacker.Notify_Teleported();
                    float health=boss.health.summaryHealth.SummaryHealthPercent;
                    for(int i=0;i<1000;i++)Require(b.CheckIntercept(null,c.Center+new Vector3(20,0,0),c.Center),"outer field exhausted");
                    boss.TakeDamage(new DamageInfo(DamageDefOf.Bomb,100000,99,-1,attacker));
                    boss.TakeDamage(new DamageInfo(DamageDefOf.EMP,100000,99,-1,attacker));
                    Require(b.Active&&Math.Abs(boss.health.summaryHealth.SummaryHealthPercent-health)<.0001,"outside burst or EMP bypassed field");
                    attacker.Position=cell+new IntVec3(5,0,0);attacker.Notify_Teleported();
                });
                Check("shield returns at half strength after vulnerability",()=>{
                    c.exposedUntil=c.Now;c.CompTick();Require(c.complete==300&&c.BarrierActive,"shield recovery");
                });
                Check("beneficial temporary buff is copied after visible scan",()=>{
                    c.scanTarget=attacker;c.scanShape=0;c.scanUntil=c.Now;c.CompTick();
                    Require(c.copyType==0&&c.copyUntil>c.Now,"buff copy failed");
                });
                Check("snapshot strike deals real damage",()=>{
                    c.strike=attacker.Position;c.strikeUntil=c.Now;
                    float before=attacker.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h=>h.Severity);
                    c.CompTick();Require(attacker.Dead||attacker.health.hediffSet.hediffs.OfType<Hediff_MissingPart>().Any()
                        ||attacker.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h=>h.Severity)>before,"strike no damage");
                });
                c.secondPhase=true;c.complete=217;c.copyType=1;c.copyUntil=c.Now+600;
                c.scanTarget=map.mapPawns.AllPawnsSpawned.First(p=>p.Faction==Faction.OfPlayer&&!p.Dead);
                // Keep serialization assertions independent of a fresh automatic scan after load.
                c.nextScan=c.nextStrike=c.nextMend=c.Now+6000;c.scanUntil=c.strikeUntil=c.mendUntil=0;
                Find.CameraDriver.SetRootPosAndSize(boss.DrawPos,22);
            }
            catch(Exception e){results.Add("FAIL runtime "+e);File.WriteAllLines(Report,results);done=true;Application.Quit();}
        }
    }
}
