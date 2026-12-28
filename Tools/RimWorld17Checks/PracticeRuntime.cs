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
    internal static partial class PracticeRuntime
    {
        static bool started,done;
        static int frame,phase;
        static Pawn pawn,mech;
        static Map map;
        static GameComponent_YunjianziPursuit story;
        static CompYunjianziCultivation c;
        static Building cushion,platform;
        static string Folder => GenFilePaths.SaveDataFolderPath;
        static string Report => Path.Combine(Folder,"practice.txt");
        static void Note(string s)=>File.AppendAllText(Report,s+"\n");
        static void Check(bool ok,string name){if(!ok)throw new Exception(name);Note("PASS "+name);}
        static int Now=>Find.TickManager.TicksGame;
        static void At(int time)=>Find.TickManager.DebugSetTicksGame(time);
        static IntVec3 Cell(int dx,int dz)=>map.Center+new IntVec3(dx,0,dz);
        static ThingDef Def(string id)=>DefDatabase<ThingDef>.GetNamed(id);
        static T Place<T>(string id,int dx,int dz,ThingDef stuff=null) where T:Thing
        {
            var t=ThingMaker.MakeThing(Def(id),stuff);
            if(t.def.CanHaveFaction)t.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(t,Cell(dx,dz),map);
            var power=t.TryGetComp<CompPowerTrader>();
            if(power!=null)power.PowerOn=true;
            return (T)t;
        }
        static void Move(Pawn p,IntVec3 to){p.Position=to;p.Notify_Teleported();}
        static PracticeRuntime()
        {
            if(!GenCommandLine.CommandLineArgPassed("YJZPracticeAudit") || !File.Exists(Path.Combine(Folder,"practice-test.flag")))return;
            // Numeric regression fixtures written before the strength menu use the original bases.
            if(GenCommandLine.CommandLineArgPassed("YJZOriginalStrength"))YunjianziStrength.Settings.SetAll(100);
            var h=new Harmony("local.yjz.practice.runtime");
            if(GenCommandLine.CommandLineArgPassed("YJZPalaceAudit") || GenCommandLine.CommandLineArgPassed("YJZFaithAudit") || GenCommandLine.CommandLineArgPassed("YJZCloudAudit") || GenCommandLine.CommandLineArgPassed("YJZRegisterAudit") || GenCommandLine.CommandLineArgPassed("YJZEdgesAudit") || GenCommandLine.CommandLineArgPassed("YJZJiuxiaoAudit") || GenCommandLine.CommandLineArgPassed("YJZWindAudit") || GenCommandLine.CommandLineArgPassed("YJZCombatCompatAudit") || GenCommandLine.CommandLineArgPassed("YJZStrengthAudit") || GenCommandLine.CommandLineArgPassed("YJZSlotAudit") || GenCommandLine.CommandLineArgPassed("YJZGrowthAudit") || GenCommandLine.CommandLineArgPassed("YJZBladePacing") || GenCommandLine.CommandLineArgPassed("YJZSigilAudit") || GenCommandLine.CommandLineArgPassed("YJZPaceAudit") || GenCommandLine.CommandLineArgPassed("YJZShareAudit") || GenCommandLine.CommandLineArgPassed("YJZBlinkAudit"))
                h.Patch(AccessTools.Method(typeof(TickManager),"TickManagerUpdate"),
                    prefix:new HarmonyMethod(typeof(PracticeRuntime),nameof(HoldSigilClock)));
            h.Patch(AccessTools.Method(typeof(UIRoot_Entry),"UIRootUpdate"),postfix:new HarmonyMethod(typeof(PracticeRuntime),nameof(Entry)));
            h.Patch(AccessTools.Method(typeof(Root_Play),"Update"),postfix:new HarmonyMethod(typeof(PracticeRuntime),nameof(Play)));
            File.WriteAllText(Report,"Practice audit loaded\n");
        }
        static void Entry()
        {
            if(started||Find.ScreenshotModeHandler==null)return;
            started=true;Prefs.RunInBackground=true;Application.runInBackground=true;Current.Game=null;
            UnityEngine.SceneManagement.SceneManager.LoadScene("Play");
        }
        static void Play()
        {
            if(!started||done||Current.ProgramState!=ProgramState.Playing||LongEventHandler.AnyEventNowOrWaiting)return;
            try
            {
                Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
                if(Find.CurrentMap==null||frame++<(phase>=100?1:12))return;
                if(GenCommandLine.CommandLineArgPassed("YJZPalaceAudit"))
                {
                    if(!PalaceAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZEdgesAudit"))
                {
                    if(!EdgesAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZRegisterAudit"))
                {
                    if(!RegisterAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZCloudAudit"))
                {
                    if(!CloudAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZFaithAudit"))
                {
                    if(!FaithAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZWindAudit"))
                {
                    if(!WindAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(phase==0 && GenCommandLine.CommandLineArgPassed("YJZSanyuanAudit"))
                {
                    Setup();
                    bool film=GenCommandLine.CommandLineArgPassed("YJZSigilAudit");
                    if(film) GameDataSaveLoader.SaveGame("PracticeStart");
                    SanyuanAudit();
                    if(film){Reload(45);return;}
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZJiuxiaoAudit"))
                {
                    if(!JiuxiaoAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZEchoWardAudit"))
                {
                    if(phase==0)
                    {
                        Setup();
                        EchoWardAudit();
                        GameDataSaveLoader.SaveGame("EchoWardTest");
                        Reload(4902,"EchoWardTest");return;
                    }
                    CheckEchoWardLoad();
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZSkillBarAudit"))
                {
                    SkillBarAudit();
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZWaterSpiritAudit"))
                {
                    if(phase==0)
                    {
                        WaterSpiritAudit();
                        Reload(4901,"SummonShield");return;
                    }
                    CheckSummonShieldLoad();
                    CheckWaterPatrolLoad();
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZIngredientAudit"))
                {
                    IngredientAudit();
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZArtifactTable"))
                {
                    if(!CheckArtifactTable())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZListeningRoom"))
                {
                    if(!ListeningRoomAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZComfortAudit"))
                {
                    if(!ComfortAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZRobeQuantity"))
                {
                    if(!RobeQuantityAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZStoryLetters"))
                {
                    if(!StoryLetterAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZPillCaseAudit"))
                {
                    if(!PillCaseAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZCombatCompatAudit"))
                {
                    if(phase==0){Reload(5450,"PracticeBladeLoadout");return;}
                    Bind();
                    RunCombatChecks();
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZStrengthAudit"))
                {
                    if(!StrengthAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZSlotAudit"))
                {
                    if(!ArtifactSlotAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZGrowthAudit"))
                {
                    if(!GrowthAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZBladePacing"))
                {
                    if(!BladePacingAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZAffixAudit"))
                {
                    if(!AffixAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZBookInkAudit"))
                {
                    if(!BookInkAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZSealAudit"))
                {
                    if(!SealAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZRobeAccessAudit"))
                {
                    if(!RobeAccessAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(GenCommandLine.CommandLineArgPassed("YJZRetreatAudit"))
                {
                    if(!RetreatAudit())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(phase>=4760 && phase<=4762 && GenCommandLine.CommandLineArgPassed("YJZQilinLinks"))
                {
                    if(phase==4760)
                    {
                        VerifyQilinLinksLoad();
                        if(GenCommandLine.CommandLineArgPassed("YJZDodgeBook"))VerifyWashLoad();
                    }
                    if(GenCommandLine.CommandLineArgPassed("YJZDodgeBook") && !TestDodgeBook())return;
                    Note("COMPLETE");done=true;Application.Quit();return;
                }
                if(phase==0)
                {
                    if (GenCommandLine.CommandLineArgPassed("YJZQilinLinks"))
                    {
                        Setup();
                        QilinLinksAudit();
                        bool book=GenCommandLine.CommandLineArgPassed("YJZDodgeBook");
                        if(book)PrepareWashCheck();
                        GameDataSaveLoader.SaveGame("QilinLinkChecks");
                        if(book)AddLegacyRobeField();
                        Reload(4760,"QilinLinkChecks");return;
                    }
                    if (GenCommandLine.CommandLineArgPassed("YJZQilinEscort"))
                    {
                        Setup();
                        QilinEscort();
                        Note("COMPLETE");done=true;Application.Quit();return;
                    }
                    if (GenCommandLine.CommandLineArgPassed("YJZWardAndBlade"))
                    {
                        Setup();
                        GameDataSaveLoader.SaveGame("PracticeStart");
                        WardAndBlade();
                        Note("COMPLETE");done=true;Application.Quit();return;
                    }
                    if (GenCommandLine.CommandLineArgPassed("YJZSwordAutoAudit")) { Reload(64);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZRealmUIAudit")) { Reload(58);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZDaoTabsAudit")) { Reload(4400);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZDaoArtifactAudit")) { Reload(4300);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZAdvanceAudit")) { Reload(4200);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZCoreAudit")) { Reload(4100);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZBlinkAudit")) { Reload(4000);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZShareAudit")) { Reload(3000);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZPaceAudit")) { Reload(31);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZSigilAudit"))
                    {
                        if (!File.Exists(Path.Combine(Folder,"Saves","PracticeStart.rws")))
                        {
                            Setup();
                            GameDataSaveLoader.SaveGame("PracticeStart");
                        }
                        Reload(45);return;
                    }
                    if (GenCommandLine.CommandLineArgPassed("YJZRallyAudit")) { Reload(2000);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZRainAudit"))
                    {
                        if(!File.Exists(Path.Combine(Folder,"Saves","PracticeStart.rws")))
                        {
                            Setup();
                            GameDataSaveLoader.SaveGame("PracticeStart");
                        }
                        Reload(52);return;
                    }
                    if (GenCommandLine.CommandLineArgPassed("YJZEscapeAudit")) { Reload(55);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZEnergyAudit")) { Reload(59);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZChoicesAudit")) { Reload(61);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZTideAudit")) { Reload(68,"PracticePool");return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZEngineAudit")) { Reload(72,"PracticePool");return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZCapacityAudit")) { Reload(83,"PracticeGate");return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZGateAudit")) { Reload(95);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZStarAudit")) { Reload(92);return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZSpiritAudit")) { Reload(90); return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZPoolAudit")) { Reload(88); return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZMaterialAudit")) { Reload(85); return; }
                    if (GenCommandLine.CommandLineArgPassed("YJZBladeCredit")) { Reload(80); return; }
                    if (File.Exists(Path.Combine(Folder,"pressure.plan"))) { StartPressure(); return; }
                    Setup();
                    GameDataSaveLoader.SaveGame("PracticeStart");
                    File.WriteAllText(Path.Combine(Folder,"routes.csv"),"seed,route,realm,days,practiceHours,pillCount,boostCount,kills,base,extra,insight,pill,combat,loss,restHours,endDays,shield,swordMerit\n");
                    if (File.Exists(Path.Combine(Folder,"links.only"))) { Reload(26);return; }
                    if (File.Exists(Path.Combine(Folder,"live.only"))) { Reload(20);return; }
                    if (File.Exists(Path.Combine(Folder,"integration.only"))) { Reload(16);return; }
                    RunChecks();
                    Reload(1);return;
                }
                Bind();
                if (phase>=4400 && GenCommandLine.CommandLineArgPassed("YJZDaoTabsAudit")) { if(!DaoTabsAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=4300 && GenCommandLine.CommandLineArgPassed("YJZDaoArtifactAudit")) { if(!DaoArtifactAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=4200 && GenCommandLine.CommandLineArgPassed("YJZAdvanceAudit")) { if(!AdvanceAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=4100 && GenCommandLine.CommandLineArgPassed("YJZCoreAudit")) { if(!CoreTreeAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=4000 && GenCommandLine.CommandLineArgPassed("YJZBlinkAudit")) { if(!BlinkAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=3000 && GenCommandLine.CommandLineArgPassed("YJZShareAudit")) { if(!ShareAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=31 && phase<=39 && GenCommandLine.CommandLineArgPassed("YJZPaceAudit")) { if(!PaceAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=45 && phase<=49 && GenCommandLine.CommandLineArgPassed("YJZSigilAudit")) { if(!SigilAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=2000 && GenCommandLine.CommandLineArgPassed("YJZRallyAudit")) { if(!RallyAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=52 && phase<=54) { if(!RainAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase==58) { if(!RealmUIAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=55 && phase<=57) { if(!EscapeAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase==59 || phase==60) { EnergyAudit();return; }
                if (phase==64 || phase==65) { if(!SwordAutoAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=61 && phase<=63) { if(!ChoicesAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase==68 || phase==69) { if(!TideAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=72 && phase<=76) { if(!EngineAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase==83 || phase==84) { if(!CapacityAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=95 && phase<=98) { if(!GateAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=92 && phase<=94) { if(!StarAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase==90 || phase==91) { if(!SpiritAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase==88 || phase==89) { if(!PoolAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase>=85 && phase<=87) { if(!MaterialAudit())return;Note("COMPLETE");done=true;Application.Quit();return; }
                if (phase==80 || phase==81) { BladeCredit(); return; }
                if (phase==26 && GenCommandLine.CommandLineArgPassed("YJZBladeCredit")) { Note("COMPLETE");done=true;Application.Quit();return; }
                if(phase>=100){Pressure();return;}
                if(phase<=15)
                {
                    Routes(phase);
                    Reload(phase+1);return;
                }
                if (phase==16) { Verify(); return; }
                if (phase==17) { Second(); return; }
                if (phase==18) { Third(); return; }
                if(phase==19){ Resume();Reload(20);return; }
                if(!Live())return;
                Note("COMPLETE");done=true;Application.Quit();
            }
            catch(Exception e){Note("FAIL "+e);done=true;Application.Quit();}
        }
        static void Setup(Action beforeStudy=null)
        {
            map=Find.CurrentMap;At(60000);map.fogGrid.ClearAllFog();
            Find.Storyteller.difficulty.allowBigThreats=true;
            foreach(var cell in CellRect.CenteredOn(map.Center,29).ClipInsideMap(map))
            {
                foreach(var t in cell.GetThingList(map).ToList())
                    if(t is Pawn other)Move(other,Cell(-33,0));
                    else if(t.def.destroyable)t.Destroy();
                map.terrainGrid.SetTerrain(cell,TerrainDefOf.Soil);map.roofGrid.SetRoof(cell,null);
            }
            pawn=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Yunjianzi"),Faction.OfPlayer);
            c=pawn.TryGetComp<CompYunjianziCultivation>();
            c.BeginInheritanceJourney();
            GenSpawn.Spawn(pawn,Cell(0,0),map);
            var scroll=map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Item_BoundImmortalScroll).First(t=>t.TryGetComp<CompYunjianziBoundScroll>()?.IsBoundTo(pawn)==true);
            beforeStudy?.Invoke();
            c.CompleteBoundScrollStudy(scroll);
            Check(c.Realm==1 && c.EnergyMax==10 && c.Energy==10,"initial inheritance 10/100");
            pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(YJZDefOf.YJZ_Apparel_YunjianRobe),true);
            story=GameComponent_YunjianziPursuit.Instance;story.target=pawn;story.initialized=story.enabled=true;
            story.residence=map.Tile;story.cycleStart=Now;story.nodes.Clear();
            Check(story.Home(pawn),"own residence");
            new ScenPart_YunjianziStartingShenji().GrantAt(pawn,Cell(1,1));
            mech=map.mapPawns.AllPawnsSpawned.First(p=>p.TryGetComp<CompYunjianziShenji>()!=null);
            cushion=Place<Building>("YJZ_Building_MeditationCushion",0,4,ThingDefOf.Cloth);
            platform=Place<Building>("YJZ_Building_WhiteJadePlatform",10,5);
            Note(c.PracticeTip());
            Check(story.NextDestination()==1 && story.IsSurface(2) && !story.IsSurface(0),"new route");
        }
        static void Retreat(Building b,bool use=false,bool verifyRelic=true,bool guard=false)
        {
            int old=c.Realm;
            Move(pawn,b.Position);
            var j=JobMaker.MakeJob(YJZDefOf.YJZ_Breakthrough,b.Position,b);j.playerForced=true;
            j.count=JobDriver_YunjianziBreakthrough.OrderCode(old,use,guard);
            pawn.jobs.StartJob(j,JobCondition.InterruptForced);
            int begin=Now;
            for(int k=0;k<500010 && pawn.CurJob==j && c.Realm==old;k++)
            {
                At(begin+k+1);pawn.jobs.curDriver.DriverTick();
                if(use && verifyRelic && k==15)
                {
                    Check(story.ExtendsGate(SpringLink.At(story.remotePool),map) && !story.CanRest,"tomb repair active inside retreat");
                    mech.drafter.Drafted=false;
                    var wound=mech.health.AddHediff(HediffDefOf.Cut,mech.RaceProps.body.corePart);
                    wound.Severity=3;
                    mech.TryGetComp<CompYunjianziShenji>().sanyuanCombatTick=Now-1500;
                    map.GetComponent<JadeCourtyards>().TendCourtyards(Now/600*600);
                    Check(Math.Abs(wound.Severity-2.5f)<.001,"isolated court healed 0.5, actual="+wound.Severity);
                }
            }
            Check(c.Realm==old+1,$"retreat {old} in {(Now-begin)/2500f:0.000}h (current {pawn.CurJob})");
        }
        static void RunChecks()
        {
            foreach(var b in new[]{cushion,cushion,platform,platform})
            {
                var seat=b.TryGetComp<CompYunjianziMeditationSeat>();
                int ticks=0;
                while(!c.CanBreakthrough && ticks<2200000){c.MeditateForTicks(60,seat);ticks+=60;}
                Check(c.CanBreakthrough,$"realm {c.Realm} seat x{seat.TotalRecoveryFactor} {ticks/2500f:0.00}h");
                Retreat(b);
            }
        }
        static void Reload(int next,string save="PracticeStart")
        {
            phase=next;frame=0;
            GameDataSaveLoader.LoadGame(save);
        }
        static void Bind()
        {
            map=Find.CurrentMap;story=GameComponent_YunjianziPursuit.Instance;pawn=story.target;
            c=pawn.TryGetComp<CompYunjianziCultivation>();
            mech=map.mapPawns.AllPawnsSpawned.First(p=>p.TryGetComp<CompYunjianziShenji>()!=null);
            cushion=map.listerThings.ThingsOfDef(YunjianziOptionalBuildingDefs.MeditationCushion).OfType<Building>().First();
            platform=map.listerThings.ThingsOfDef(YunjianziOptionalBuildingDefs.WhiteJadePlatform).OfType<Building>().First();
        }
        static void Flags()
        {
            foreach(var offset in new[]{(4,0),(-4,0),(0,4),(0,-4)})
                Place<Building>("YJZ_Building_YunjianziBanner",10+offset.Item1,5+offset.Item2);
        }
        static void Dose(string id)
        {
            var t=Place<Thing>(id,-3,0);
            t.SetForbidden(false,false);
            t.TryGetComp<CompUsable>().UsedBy(pawn);
            if(!t.Destroyed)throw new Exception("Dose not consumed "+id);
        }
        static float Defeat(int role,Pawn attacker)
        {
            var kind=PawnKindDef.Named("YJZ_Entity_"+YunjianziEntities.Ids[role]);
            var enemy=PawnGenerator.GeneratePawn(kind,Faction.OfEntities);
            GenSpawn.Spawn(enemy,Cell(-12,-11),map);
            float market=enemy.def.statBases.Single(x=>x.stat==StatDefOf.MarketValue).value;
            float before=c.EnergyMax;
            enemy.Kill(new DamageInfo(DamageDefOf.Cut,100,1,-1,attacker));
            if(!enemy.Dead || !enemy.TryGetComp<CompYunjianziEntity>().rewardClaimed)
                throw new Exception($"invalid kill {role} {market} {attacker}");
            float received=c.EnergyMax-before;
            float raw=market/500f*c.CultivationGainPerHour*5f;
            if(Math.Abs(received-Math.Min(raw,c.RealmEnergyCap-before))>.01)
                throw new Exception($"wrong battle credit {received}, {raw}, {before}");
            return raw;
        }
        // Paired, bounded inputs. Drive the live reward/seat/pill/retreat logic.
        // Production and battles are controlled fixtures. No assumption of combat victory rates.
        static void Routes(int ordinal)
        {
            int seed=(ordinal-1)/3, route=(ordinal-1)%3;
            Check(c.Realm==1 && c.EnergyMax==10 && story.earlyExpedition && story.nodes.Count==0,"loaded unmodified practice start "+ordinal);
            var random=new System.Random(717+seed);
            int start=Now;
            Rand.PushState(3200+seed);
            try
            {
                if(route==1)
                {
                    pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(YJZDefOf.YJZ_Weapon_Zhuxie));
                    Check(c.HoldingZhuxie,"sword equipped");
                }
                c.TryLearnSkill(YunjianziSkills.Get(route==2 ? YunjianziSkills.ShenjiSummon :
                    route==1 ? YunjianziSkills.ArrayCore : YunjianziSkills.Tread));
                for(int realm=1;realm<=4;realm++)
                {
                    int enter=Now;
                    if(realm==3)Flags();
                    var b=realm<=2?cushion:platform;
                    var seat=b.TryGetComp<CompYunjianziMeditationSeat>();
                    if(realm==3)Check(seat.LinkedBannerCount==4,"four linked banners");
                    int pills=0,boosts=0,enemies=0,practice=0;
                    float basic=0,extra=0,insight=0,pill=0,battle=0,lost=0;
                    float initial=c.EnergyMax;
                    int day=0;
                    while(!c.CanBreakthrough && day<90)
                    {
                        int dawn=Now;
                        int budget=8;
                        int role=random.Next(5);
                        bool available=random.Next(100)<80;
                        // A settled farm spends one production slot. Sword and escort
                        // teams each get one fixed encounter opportunity on the same days.
                        if(realm>=2 && available && route==0)
                        {
                            if(day%2==1 && c.zuowangTicks==0){Dose(AlchemyPillEffect.Zuowang);boosts++;}
                            else
                            {
                                float before=c.EnergyMax;
                                Dose(AlchemyPillEffect.Lingqi);pills++;
                                pill+=c.EnergyMax-before;lost+=c.PillGain-(c.EnergyMax-before);
                            }
                        }
                        if(realm>=2 && available && route!=0)
                        {
                            float before=c.EnergyMax;
                            float raw=Defeat(role,route==1?pawn:mech);
                            enemies++;battle+=c.EnergyMax-before;lost+=raw-(c.EnergyMax-before);
                            budget-=route==1?2:1;
                        }
                        // Both existing surface guardians plus one small attacker in
                        // each defense wave. Visits replace a practice block.
                        if(realm==4 && (day==1||day==4))
                        {
                            foreach(int boss in new[]{role,(role+2)%5,day==1?7:10})
                            {
                                float before=c.EnergyMax;
                                float raw=Defeat(boss,route==2?mech:pawn);
                                enemies++;battle+=c.EnergyMax-before;lost+=raw-(c.EnergyMax-before);
                            }
                            budget=0;
                        }
                        int used=0;
                        for(;used+60<=budget*2500 && !c.CanBreakthrough;used+=60)
                        {
                            float before=c.EnergyMax;
                            int boost=c.zuowangTicks,bank=c.insightTicks;
                            c.MeditateForTicks(60,seat);
                            if(c.EnergyMax>before)
                            {
                                float rate=c.PracticeRate(seat.TotalRecoveryFactor);
                                float raw=rate*60/2500f,plus=c.BoostRate(rate)*Math.Min(60,boost)/2500f;
                                float gain=c.EnergyMax-before;
                                float reward=CompYunjianziCultivation.InsightPerHour*Math.Min(60,bank)/2500f;
                                float increment=boost==0 ? 0 : Math.Min(plus,Math.Max(0,gain-raw));
                                float settled=bank==0 ? 0 : Math.Max(0,gain-raw-increment);
                                basic+=gain-increment-settled;extra+=increment;insight+=settled;
                                if(c.CanBreakthrough)lost+=Math.Max(0,raw+plus+reward-gain);
                            }
                        }
                        practice+=used;
                        At(dawn+(c.CanBreakthrough?(8-budget)*2500+used:60000));
                        day++;
                    }
                    if(!c.CanBreakthrough || Math.Abs(c.EnergyMax-initial-basic-extra-insight-pill-battle)>2)
                        throw new Exception($"ledger {realm} {c.EnergyMax-initial}, base={basic}, extra={extra}, pill={pill}, battle={battle}");
                    int end=Now;
                    Retreat(b);
                    string row=FormattableString.Invariant($"{seed},{route},{realm},{(Now-enter)/60000d:F3},{practice/2500d:F3},{pills},{boosts},{enemies},{basic:F2},{extra:F2},{insight:F2},{pill:F2},{battle:F2},{lost:F2},{(Now-end)/2500d:F3},{(Now-start)/60000d:F3},{c.ShieldMax},{c.Blade.merit}");
                    File.AppendAllText(Path.Combine(Folder,"routes.csv"),row+"\n");
                }
                Check(c.Realm==5 && !c.CanBreakthrough,"route "+route+" seed "+seed+" reached Huashen");
            }
            finally { Rand.PopState(); }
        }
        static int[] preview;
        static int quiet;
        static void Save(int next,string name)
        {
            GameDataSaveLoader.SaveGame(name);
            Reload(next,name);
        }
        static void Verify()
        {
            Flags();
            c.AddCultivation(c.Missing,false);Retreat(cushion);
            c.AddCultivation(c.Missing,false);
            foreach(string id in new[]{YunjianziSkills.ShenjiSummon,YunjianziSkills.ArrayCore})
            {c.Energy=c.EnergyMax;c.TryLearnSkill(YunjianziSkills.Get(id));Check(c.HasLearned(id),"learned "+id);}
            int n=0;
            foreach(string id in new[]{YunjianziSkills.SwordWard,YunjianziSkills.BlinkStrike,YunjianziSkills.SwordRain,
                YunjianziSkills.ShenjiGatling,YunjianziSkills.ShenjiRocketJump,YunjianziSkills.ShenjiShield,YunjianziSkills.ArrayTeleport})
            {
                c.Energy=c.EnergyMax;
                var node=YunjianziSkills.Get(id);
                float cost=c.SkillCost(node);
                c.TryLearnSkill(node);
                Check(cost==n++*40 && c.HasLearned(id) && c.Energy==400-cost,"skill "+n+" price "+cost);
            }
            Retreat(cushion);
            c.AddCultivation(1360,false);c.Energy=c.EnergyMax;
            var seat=platform.TryGetComp<CompYunjianziMeditationSeat>();
            Check(Math.Abs(c.PracticeHours(c.Missing,seat.TotalRecoveryFactor,0)-15)<.001 &&
                Math.Abs(c.PracticeHours(c.Missing,seat.TotalRecoveryFactor,15000)-7.5f)<.001,"240 gap forecast");
            var zone=new Zone_Stockpile((StorageSettingsPreset)0,map.zoneManager);
            map.zoneManager.RegisterZone(zone);zone.settings.filter.SetAllowAll(null);
            zone.AddCell(Cell(-3,-6));
            var stack=Place<Thing>(AlchemyPillEffect.Lingqi,-3,-6);stack.stackCount=3;stack.SetForbidden(false,false);
            Check(c.Stock(AlchemyPillEffect.Lingqi)==3 && c.ArmorChoice().Contains("×40"),"stock "+c.ArmorChoice());
            var furnace=Place<Building_AlchemyFurnace>("YJZ_AlchemyFurnace",1,-8);
            var a=(Bill_Autonomous)DefDatabase<RecipeDef>.GetNamed("YJZ_RefineLingqi").MakeNewBill();
            var b=(Bill_Autonomous)DefDatabase<RecipeDef>.GetNamed("YJZ_RefineZuowang").MakeNewBill();
            furnace.BillStack.AddBill(a);furnace.BillStack.AddBill(b);
            Check(furnace.EstimatedTicks(a.recipe.formingTicks)==25000,"10h raw furnace time");
            Check(c.DoseTip(a.recipe.ProducedThingDef).Contains("80"),"dose forecast "+c.DoseTip(a.recipe.ProducedThingDef));
            Dose(AlchemyPillEffect.Zuowang);
            int ticks=0;
            while(!c.CanBreakthrough && ticks<25000){c.MeditateForTicks(60,seat);ticks+=60;}
            Check(Math.Abs(ticks/2500f-7.5f)<.04f && c.zuowangTicks==0,"dose actual "+ticks/2500f);
            Retreat(platform);
            Check(c.Realm==4 && story.NextDestination()==1,"golden start");
            if(!c.HoldingZhuxie)pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(YJZDefOf.YJZ_Weapon_Zhuxie));
            float before=c.EnergyMax;
            StartNode(1);
            Check(c.EnergyMax>before && story.nodes[0].entityBoss!=null,"real wave credit");
            Save(17,"PracticeBoss");
        }
        static void Hit(Building_YunjianziNode b)=>b.TakeDamage(new DamageInfo(DamageDefOf.Cut,float.MaxValue,99,-1,pawn));
        static void StartNode(int id)
        {
            Check(story.NextDestination()==id && (story.IsSurface(id)==(id==1||id==2)) &&
                GameComponent_YunjianziPursuit.QuestBody(id).Contains(story.IsSurface(id)?"地表遗址":"轨道遗址"),"route and prose "+id);
            foreach(var old in map.listerThings.AllThings.OfType<Building_YunjianziNode>().ToList())old.DeSpawn();
            var n=new YunjianziNodeState{index=id,site=map.Parent};
            story.nodes.Add(n);
            n.quest=Quest.MakeRaw();n.quest.root=DefDatabase<QuestScriptDef>.GetNamed("YJZ_NodeQuest");
            n.quest.name=GameComponent_YunjianziPursuit.QuestTitle(id);
            n.quest.description=GameComponent_YunjianziPursuit.QuestBody(id);
            n.quest.AddPart(new QuestPart_YunjianziNode{nodeIndex=id});
            n.quest.SetInitiallyAccepted();Find.QuestManager.Add(n.quest);
            var b=Place<Building_YunjianziNode>(GameComponent_YunjianziPursuit.NodeDefNames[id],-14,12);
            Hit(b);n.waves.Single().points=500;story.TickNode(n);
            Check(n.waves.Single().success && n.battleStage==YunjianziNodeBattleStage.FirstDefense,"wave 1 "+id);
            foreach(var p in n.waves.Single().enemies.ToList())p.Kill(null);
            story.TickNode(n);
            Check(n.battleStage==YunjianziNodeBattleStage.Exposed,"exposed "+id);
            Hit(b);
            Check(n.battleStage==YunjianziNodeBattleStage.BossDefense,"half health at realm "+c.Realm);
            n.waves.Single().points=500;story.TickNode(n);
            Check(n.entityBoss?.TryGetComp<CompYunjianziEntity>()?.Role==YunjianziEntityRules.GuardianForNode(id),"guardian "+id);
        }
        static void ClearNode(int id)
        {
            var n=story.nodes.Single(x=>x.index==id);
            var b=map.listerThings.AllThings.OfType<Building_YunjianziNode>().Single();
            var boss=n.entityBoss;
            Check(n.battleStage==YunjianziNodeBattleStage.BossDefense && n.waves.Single().enemies.Contains(boss) &&
                n.hitPoints==b.MaxHitPoints/2 && story.NextDestination()==id,"mid boss state "+id);
            foreach(var p in n.waves.Single().enemies.Where(p=>p!=boss).ToList())p.Kill(null);
            if(id==4)
            {
                var end=boss.TryGetComp<CompWorldEnd>();
                for(int i=0;i<9;i++)end.SpawnBrood(Cell(20,-15+i),0).Kill(null);
                Check(!end.Shielded,"final boss shield removed");
            }
            int role=boss.TryGetComp<CompYunjianziEntity>().Role;
            boss.Kill(null);story.TickNode(n);
            Check(n.battleStage==YunjianziNodeBattleStage.FinalExposed,"boss defeated "+id);
            Hit(b);
            Check(n.complete && n.quest.State==QuestState.EndedSuccess && c.Blade.slots[Array.IndexOf(CompZhuxie.Roles,role)]==-2,"seal + clear "+id);
            if(id<=2)Check(map.listerThings.ThingsOfDef(Def(YunjianziBossRelics.RelicForRole(role))).Count==1,"unique trophy "+id);
            n.site=null;
        }
        static void Second()
        {
            ClearNode(1);
            story.locked=true;story.nextRaid=Now+800;
            story.ArriveHome();int once=story.EarliestRaid;At(Now+10);story.ArriveHome();
            Check(once==Now-10+60000 && story.EarliestRaid==once && !story.CanRest,"24 hours once");
            StartNode(2);ClearNode(2);
            Check(story.CanRest && story.SurfaceDone && story.NextDestination()==0 &&
                  story.ProgressText(2).Contains("2/2"),"golden cleared both");
            var furnace=map.listerThings.ThingsOfDef(JadeGardenDefs.YJZ_AlchemyFurnace).OfType<Building_AlchemyFurnace>().Single();
            var a=(Bill_Autonomous)furnace.BillStack[0];var b=(Bill_Autonomous)furnace.BillStack[1];
            story.SelectDisplay(2,bill:b);
            Check(story.voyageBill==b && story.PreferredBill(furnace)==null,"prepared priority");
            pawn.DeSpawn();story.TrackVoyage();
            VoyageBillPriority.Prefix(furnace,out var token);
            Check(furnace.BillStack[0]==b,"priority on departure");
            VoyageBillPriority.Finalizer(token);
            Check(furnace.BillStack[0]==a,"priority preserves original stack");
            a.Notify_DoBillStarted(mech);
            VoyageBillPriority.Prefix(furnace,out var skip);
            Check(furnace.BillStack[0]==a && skip.bill==null,"no interruption");
            furnace.ActiveBill=null;
            b.Notify_DoBillStarted(mech);b.Notify_BillWorkFinished(mech);
            Check(furnace.ActiveBill==b && story.voyageBill==null,"single priority at start");
            GenSpawn.Spawn(pawn,Cell(10,5),map);
            var pool=Place<Building>("YJZ_Building_SpiritConvergencePool",-22,-18);
            var gate=Place<Building>("YJZ_Building_CelestialDaoGate",20,-19);
            foreach(var t in new[]{pool,gate})t.GetComp<CompPowerPlant>().UpdateDesiredPowerOutput();
            story.SelectDisplay(1,pool);
            Check(story.remotePool==pool,"selected remote pool");
            Move(mech,Cell(-20,-18));
            var link=SpringLink.At(pool);
            Check(link.pool!=null && link.gate==null && !story.ExtendsGate(link,map),"no repair outside retreat");
            c.AddCultivation(c.Missing,false);
            var unused=JobMaker.MakeJob(YJZDefOf.YJZ_Breakthrough,platform.Position,platform);unused.count=1;
            Check(story.CanRest,"not spent on order");
            Retreat(platform,true);
            Check(!story.CanRest && story.quietUntil>Now && !story.BeginRespite(pawn),"96 hours once");
            quiet=story.quietUntil;
            Save(18,"PracticeRest");
        }
        static void Third()
        {
            story.locked=true;story.nextRaid=Now-1;
            int previous=story.nextRaid;
            At(Now/250*250+250);story.nextSiteTry=Now+1000;
            story.GameComponentTick();
            Check(story.nextRaid==previous && story.EarliestRaid==quiet,"active respite prevents home raid");
            Check(!story.CanRest && story.quietUntil==quiet && story.remotePool?.Spawned==true && story.IsSurface(2),"rest and display restored");
            StartNode(0);ClearNode(0);story.SelectDisplay(0);
            Check(story.MayForesee(pawn),"foresee unlocked");
            var r=c.WornRobe;r.Active.xp=100;r.focus=15000;
            preview=r.NextCards;
            Check(preview.SequenceEqual(r.NextCards)&&r.focus==15000,"preview stable, no debit");
            Save(19,"PracticeReroll");
        }
        static void Resume()
        {
            var r=c.WornRobe;
            Check(story.MayForesee(pawn) && preview.SequenceEqual(r.NextCards) && r.Refresh() &&
                  r.focus==0 && preview.SequenceEqual(r.Cards),"preview survives reload, charge on accept");
            StartNode(3);ClearNode(3);StartNode(4);ClearNode(4);
            Check(story.finished && story.NextDestination()==-1 && story.nextRaid==int.MaxValue &&
                  story.ProgressText(4).Contains("5/5") && !story.CanRest,"end 5/5");
        }
    }
}
