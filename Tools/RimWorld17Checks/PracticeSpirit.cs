using System;
using System.Collections.Generic;
using System.Linq;
using MilianModification;
using RimWorld;
using Verse;
using UnityEngine;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static int auroraFrames,photoStart;
        static void CountAuroraDraw(int age,int remaining)
        {
            if(age>0 && remaining>0)auroraFrames++;
        }

        static bool CaptureAuroraSky(Thing pool)
        {
            int step=frame-13;
            if(step==0)
            {
                photoStart=Now;
                var h=new HarmonyLib.Harmony("local.yjz.practice.aurora");
                h.Patch(HarmonyLib.AccessTools.Method(typeof(SpringAuroraSky),"Draw"),
                    prefix:new HarmonyLib.HarmonyMethod(typeof(PracticeRuntime),nameof(CountAuroraDraw)));
                Find.Selector.ClearSelection();
                Find.ScreenshotModeHandler.Active=true;
            }
            string[] shots={"day","night","drift","remote","wide"};
            int shot=step/14;
            if(shot>=shots.Length)
            {
                At(photoStart);
                Find.ScreenshotModeHandler.Active=false;
                return true;
            }
            if(step%14==0)
            {
                auroraFrames=0;
                At(photoStart+(shot==0?0:GenDate.TicksPerDay/2)+(shot==2?480:0));
                var pos=shot==3?Cell(68,56).ToVector3Shifted():pool.DrawPos;
                Find.CameraDriver.SetRootPosAndSize(pos,shot==4?42f:shot==3?15f:11f);
            }
            if(step%14==9)
            {
                float sun=GenCelestial.CurCelestialSunGlow(map);
                Check(auroraFrames>0 && (shot==0 ? sun>.5f : sun<.5f),"sky curtains "+shots[shot]+" sunlight="+sun);
                if(shot==3)Check(!Find.CameraDriver.CurrentViewRect.Contains(pool.Position),"pool outside view");
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Folder,"sky-"+shots[shot]+".png"));
            }
            return false;
        }

        static void CheckAuroraDay(CompJadeSpring pool)
        {
            var manager=map.gameConditionManager;
            var sky=manager.GetActiveCondition(GameConditionDefOf.Aurora) as GameCondition_SpringAurora;
            Check(sky!=null && sky.TicksPassed>=600 && sky.TicksPassed<700 && sky.Duration==GenDate.TicksPerDay &&
                sky.gameConditionManager==manager,"map aurora restored from save");
            Check(SpringAuroraSky.Strength(0)>SpringAuroraSky.Strength(.5f) && SpringAuroraSky.Strength(.5f)>SpringAuroraSky.Strength(1)
                && SpringAuroraSky.Strength(1)>0,"gradual twilight brightness");
            var garden=map.GetComponent<JadeCourtyards>();
            int end=sky.startTick+GenDate.TicksPerDay;
            while(Now<end)
            {
                At(Now+1);
                manager.GameConditionManagerTick();
                if(sky.Duration!=GenDate.TicksPerDay || manager.GetActiveCondition(GameConditionDefOf.Aurora)!=sky)
                    throw new Exception("aurora cut short after "+sky.TicksPassed);
                if(sky.TicksPassed==GenDate.TicksPerDay/2)
                {
                    Check(GenCelestial.CurCelestialSunGlow(map)<.5f && sky.SkyTargetLerpFactor(map)>.99f,"night sky still active at 12h");
                    float reserve=pool.reserve;
                    Check(garden.skyReady<=Now && !garden.ChangeSky(pool,JadeCourtyards.Sky.Aurora) &&
                        pool.reserve==reserve,"active aurora cannot be recast or charged twice");
                }
                if(sky.TicksLeft==1)Check(GenCelestial.CurCelestialSunGlow(map)>.5f,"still active next noon at tick 59999");
            }
            At(end+1);
            manager.GameConditionManagerTick();
            Check(!manager.ConditionIsActive(GameConditionDefOf.Aurora),"aurora ends after one full day");
        }

        static bool SpiritAudit()
        {
            var unit=story.companion;
            var sh=unit.GetComp<CompYunjianziShenji>();
            var bat=unit.needs.energy;
            var slots=unit.GetComp<CompModification>();
            const ComponentSlot slot=ComponentSlot.TorsoA;
            var fixedPart=(MilianComponentDef)Def("YJZ_ReactorIntact");
            var damaged=(MilianComponentDef)Def("YJZ_ReactorDamaged");
            Check(damaged.recipeMaker!=null && !DefDatabase<RecipeDef>.AllDefsListForReading.Any(r=>r.ProducedThingDef==damaged),
                "Milian fitting metadata exists without a craftable starter reactor");
            Check(Def("YJZ_Building_TrueJadeForge").AllRecipes.Count(r=>r.ProducedThingDef==fixedPart)==1,
                "exactly one intact reactor recipe at the forge");
            const string poolId="YJZ_Building_SpiritConvergencePool";
            if(phase==91)
            {
                var restored=map.listerThings.ThingsOfDef(Def(poolId)).Single().TryGetComp<CompJadeSpring>();
                if(GenCommandLine.CommandLineArgPassed("YJZAuroraPhoto") && !CaptureAuroraSky(restored.parent))return false;
                Check(restored.reserve==477 && map.GetComponent<JadeCourtyards>().skyReady>Now && c.exchangeReady>Now,"save retains reserve, sky and exchange timers");
                Check(sh.ReactorPerDay==50 && Mathf.Abs(bat.CurLevel-35)<.02,"reactor and mid-battery survive reload");
                slots.Notify_SlotUninstalled(slot);
                sh.EnsureStarterReactor();
                Check(sh.ReactorPerDay==0 && !slots.componentSlotInstalled.ContainsKey(slot),"no second starter on reload");
                AllWorkstations();
                var gift=new ScenPart_YunjianziStartingShenji();
                Check(gift.GrantAt(pawn,Cell(14,0)) && story.companion!=unit &&
                    story.companion.GetComp<CompYunjianziShenji>().ReactorPerDay==25 && !gift.GrantAt(pawn,Cell(14,0)),"new starter exactly one damaged reactor");
                CheckAuroraDay(restored);
                return true;
            }
            var benches=new[]{"YJZ_AlchemyFurnace","YJZ_Building_TalismanTable","YJZ_Building_TrueJadeForge","Milian_Gestator"}.Select(Def).ToArray();
            var own=DefDatabase<RecipeDef>.AllDefsListForReading.Where(r=>r.defName.StartsWith("YJZ_") || r.defName.StartsWith("Make_YJZ_") || r.ProducedThingDef?.defName.StartsWith("YJZ_")==true).ToList();
            foreach(var r in own) Note("RECIPE "+r.defName+" "+string.Join(",",benches.Where(t=>t.AllRecipes.Contains(r)).Select(t=>t.defName)));
            foreach(var d in benches) Note(d.defName+"="+string.Join(",",d.AllRecipes.Select(r=>r.defName)));
            Note($"BAT {bat?.CurLevel}/{bat?.MaxLevel} fall={bat?.FallPerDay} slots={slots.componentSlotInstalled.Count}");
            var ordinary=(MilianComponentDef)Def("MilianFitting_InertiaStabilizer");
            var restricted=(MilianComponentDef)Def("MilianFitting_ShieldProjector");
            foreach(var id in new[]{"YJZ_Shenji","YJZ_Shenji_Lingwei","YJZ_Shenji_Tianjiang"})
            {
                var kind=PawnKindDef.Named(id);
                Check(ordinary.milianComponent.CompatibleMilianKind.Contains(kind) &&
                    !restricted.milianComponent.CompatibleMilianKind.Contains(kind),"ordinary torso fittings only "+id);
            }
            sh.EnsureStarterReactor();
            Check(sh.ReactorPerDay==25 && slots.componentSlotInstalled[slot]==damaged && unit.health.hediffSet.GetFirstHediffOfDef(damaged.milianComponent.installHediff).Part.def.defName=="Milian_Torso","damaged starter torso");
            bat.CurLevel=5;
            var charging=Place<Building_MechCharger>("Milian_Recharger",14,10);
            foreach(var kind in new[]{"YJZ_Shenji","YJZ_Shenji_Lingwei","YJZ_Shenji_Tianjiang"})
                Note((charging.IsCompatibleWithCharger(PawnKindDef.Named(kind))?"PASS ":"INVALID ")+"recharger "+kind);
            bat.currentCharger=charging;sh.ReactorTick();
            Check(bat.CurLevel==5,"no double charging");
            bat.currentCharger=null;
            for(int i=0;i<1000;i++)sh.ReactorTick();
            Check(Mathf.Abs(bat.CurLevel-30)<.01,$"one day broken {bat.CurLevel}");
            slots.Notify_SlotUninstalled(slot);
            sh.EnsureStarterReactor();
            Check(sh.ReactorPerDay==0 && !slots.componentSlotInstalled.ContainsKey(slot),"uninstalled stays off");
            bat.CurLevel=50;
            for(int i=0;i<400;i++)bat.NeedInterval();
            Check(bat.CurLevel<50,$"daily drain {50-bat.CurLevel}");
            MilianModificationUtility.AddSlotToInstallRecipe(unit,ComponentSlot.TorsoB,fixedPart);
            MilianModificationUtility.AddSlotToInstallRecipe(unit,ComponentSlot.TorsoB,ordinary);
            Check(!slots.componentSlotInRecipe.ContainsKey(ComponentSlot.TorsoB),"no second chest fitting");
            var pack=(MilianComponentDef)Def("MilianFitting_JumpPack");
            var smoke=(MilianComponentDef)Def("MilianFitting_SmokePop");
            MilianModificationUtility.AddSlotToInstallRecipe(unit,ComponentSlot.TorsoB,pack);
            MilianModificationUtility.AddSlotToInstallRecipe(unit,ComponentSlot.Accessory,smoke);
            MilianModificationUtility.AddSlotToInstallRecipe(unit,slot,(MilianComponentDef)Def("MilianFitting_SunPlateSteelBone"));
            MilianModificationUtility.AddSlotToInstallRecipe(unit,slot,fixedPart);
            Check(slots.componentSlotInRecipe[ComponentSlot.TorsoB]==pack &&
                slots.componentSlotInRecipe[ComponentSlot.Accessory]==smoke,"chest swap preserves both accessory orders");
            slots.componentSlotInRecipe.Remove(ComponentSlot.TorsoB);
            slots.componentSlotInRecipe.Remove(ComponentSlot.Accessory);
            MilianModificationUtility.InstallComponent(unit,fixedPart);
            Check(slots.componentSlotInstalled[slot]==fixedPart,"native installation in single torso slot");
            bat.CurLevel=5;
            for(int i=0;i<1000;i++)sh.ReactorTick();
            Check(sh.ReactorPerDay==50 && Mathf.Abs(bat.CurLevel-55)<.01,$"one day intact {bat.CurLevel}");
            var forge=Place<Building_WorkTable>(benches[2].defName,7,0);
            var table=Place<Building_WorkTable>(benches[1].defName,-8,0);
            var gest=Place<Building_MechGestator>(benches[3].defName,-6,6);
            Check(gest.def.AllRecipes.Count(r=>r.defName.StartsWith("YJZ_Gestate_"))==3 && DefDatabase<WorkGiverDef>.GetNamed("DoBillsMechGestator").fixedBillGiverDefs.Contains(gest.def),"native gestator");
            Check(!table.Graphic.ShouldDrawRotated && !forge.Graphic.ShouldDrawRotated,"independent workstation views");
            Check(forge.def.size.x==2 && forge.def.size.z==1,"two cell forge");
            foreach(var rot in new[]{Rot4.North,Rot4.East,Rot4.South,Rot4.West})
            {
                table.DeSpawn();GenSpawn.Spawn(table,Cell(-8,0),map,rot);
                Note($"ROT {rot} {table.InteractionCell-table.Position} {table.Graphic.MatAt(rot).mainTexture.name}");
                Check(!table.OccupiedRect().Contains(table.InteractionCell) && table.InteractionCell==table.Position+IntVec3.South.RotatedBy(rot),"interaction "+rot);
            }
            var make=forge.def.AllRecipes.Single(r=>r.ProducedThingDef==fixedPart);
            Check(make.AvailableNow && make.AvailableOnNow(forge) && make.ingredients.Count==3,"intact reactor available");
            var bill=make.MakeNewBill();
            var costs=make.ingredients.ToDictionary(i=>i.FixedIngredient.defName,i=>i.CountRequiredOfFor(i.FixedIngredient,make,bill));
            Check(costs["YJZ_TrueJadeSteel"]==8 && costs["Milira_SplendidSteel"]==21 && costs["ComponentIndustrial"]==2,
                "reactor requires only 8 true jade steel, 21 lustrous steel, 2 industrial components");
            float crystalValue=2*Def("Milira_SolarCrystal").BaseMarketValue;
            float steelPrice=Def("Milira_SplendidSteel").BaseMarketValue;
            Check(costs["Milira_SplendidSteel"]==Mathf.RoundToInt(crystalValue/steelPrice),
                $"reactor substitution value {crystalValue} -> {costs["Milira_SplendidSteel"]*steelPrice:0.##}");
            var skill=make.skillRequirements.Single();
            Check(skill.skill==SkillDefOf.Crafting && skill.minLevel==6 && make.WorkAmountTotal(null)==4500,
                "reactor crafting 6, work 4500");
            Check(!own.Any(r=>r.ProducedThingDef==damaged),"no damaged manufacture");
            var production=own.Where(r=>r.defName!="YJZ_AdministerQilinSaliva").ToList();
            Check(production.Count==41 && production.All(r=>benches.Any(t=>t.AllRecipes.Contains(r))),"all 41 nonmedical recipes on the four workstations");
            var spring=Place<Building>(poolId,1,2);
            var pool=spring.GetComp<CompJadeSpring>();
            var garden=map.GetComponent<JadeCourtyards>();
            var power=spring.GetComp<CompPowerPlant>();power.UpdateDesiredPowerOutput();
            for(int i=0;i<240;i++)pool.GatherSpirit();
            Check(pool.reserve==480,"pool one day 480");
            power.PowerOn=false;pool.GatherSpirit();Check(pool.reserve==480,"offline retains balance");
            power.PowerOn=true;power.UpdateDesiredPowerOutput();
            for(int i=0;i<361;i++)pool.GatherSpirit();
            Check(pool.reserve==CompJadeSpring.ReserveMax,"pool cap");
            Note("BEFORE "+pawn.Position+" companion "+unit.Position+" reserve "+pool.reserve+" online "+pool.Online+" owner "+sh.IsBoundTo(pawn));
            c.RealmHediff.Severity=3;c.AddCultivation(390,false);c.Energy=c.EnergyMax;
            float max=c.EnergyMax;
            var robeFactor=c.RobeEnergyRecoveryFactor*c.CloudSwordArrayRecoveryFactor;
            Check(Mathf.Abs(c.PassivePerSecond-.0012f*robeFactor)<.00001,$"base 5% hourly, gear {robeFactor}");
            pawn.drafter.Drafted=true;
            Check(Mathf.Abs(c.PassivePerSecond-.00048f*robeFactor)<.00001,"drafted 2% hourly");
            pawn.drafter.Drafted=false;
            pool.reserve=400;
            Check(c.TransferSpirit(pool,true) && c.Energy==max*.75f && pool.reserve==400+max*.25f && !c.TransferSpirit(pool,false),"personal deposit and lock");
            At(Now+2500);
            Check(c.TransferSpirit(pool,false) && c.Energy==max && pool.reserve==400,"conservation on withdrawal");
            c.Shield=0;
            Check(c.SpiritWard() && !c.SpiritWard() && c.Shield==c.ShieldMax*.4f,"ward and cooldown");
            Check(c.SpiritWork() && !c.SpiritWork(),"work boost cannot stack");
            bat.CurLevel=30;
            Check(c.FeedMachine(unit,false) && bat.CurLevel==55 && !c.FeedMachine(unit,false),"bound recharge cooldown");
            Check(c.FeedMachine(unit,true) && bat.CurLevel==35 && !c.FeedMachine(unit,true),"overclock spends 20 and cannot stack");
            float remainder=max-Mathf.Ceil(max*25/100)-Mathf.Ceil(max*20/100)*2-Mathf.Ceil(max*15/100);
            Check(c.EnergyMax==max && Mathf.Abs(c.Energy-remainder)<.01,$"costs use energy not cultivation {c.Energy}/{c.EnergyMax} expected {remainder}/{max}");
            c.Energy=0;
            for(int i=0;i<40;i++){ c.Energy+=max*c.PassivePerSecond; c.MeditateForTicks(60,cushion.GetComp<CompYunjianziMeditationSeat>()); }
            var expected=.004f*40*cushion.GetComp<CompYunjianziMeditationSeat>().TotalRecoveryFactor*robeFactor;
            Check(Mathf.Abs(c.Energy/max-expected)<.002f,$"cushion recovery {c.Energy/max}");
            var zone=new Zone_Growing(map.zoneManager);map.zoneManager.RegisterZone(zone);
            var plants=new List<Plant>();
            for(int i=0;i<8;i++)
            {
                var plant=Place<Plant>("Plant_Rice",-4+i,-8);
                plant.sown=true;plant.Growth=.15f;zone.AddCell(plant.Position);plants.Add(plant);
            }
            var field=garden.FieldTargets(Cell(-4,-8),true);
            Check(field.Count==8,"whole zone beyond preview square");
            pool.reserve=10;
            Check(!garden.ApplyField(pool,Cell(-4,-8),true,field) && pool.reserve==10,"insufficient spirit changes nothing");
            pool.reserve=1000;
            Check(garden.ApplyField(pool,Cell(-4,-8),true,field) && plants.All(p=>p.Growth==1) && pool.reserve==886,"whole crop mature");
            var rock=(Mineable)GenSpawn.Spawn(Def("Granite"),Cell(0,-7),map);
            var wall=Place<Building>("Wall",1,-7,ThingDefOf.WoodLog);
            var wild=(Plant)GenSpawn.Spawn(Def("Plant_Grass"),Cell(-1,-7),map);
            foreach(var test in new Thing[]{rock,wild})
                Note($"CANDIDATE {test} {test.Faction} natural {test.def.building?.isNaturalRock} resource {test.def.building?.isResourceRock} wild {test.def.plant?.wildBiomes?.Count} tree {test.def.plant?.IsTree} zone {map.zoneManager.ZoneAt(test.Position)} fog {test.Position.Fogged(map)} roof {test.Position.Roofed(map)}");
            var region=garden.FieldTargets(rock.Position,false);
            var before=pool.reserve;
            Check(!garden.ApplyField(pool,rock.Position,false,new List<Thing>{wall}) && pool.reserve==before,"stale preview cannot spend or erase");
            Find.Selector.ClearSelection();
            Find.Selector.Select(pool.parent);
            Check(c.CompGetGizmosExtra().OfType<Command_Action>().Any(a=>a.defaultLabel=="灵力调度") &&
                pool.parent.GetGizmos().OfType<Gizmo_PoolStores>().Count()==1,"player and pool controls present");
            Note("DEBRIS "+string.Join(",",region.Select(t=>t.def.defName)));
            Note((region.Contains(rock) && region.Contains(wild) && !region.Contains(wall) && !region.Any(t=>t is Plant p && p.sown)?"PASS ":"INVALID ")+"clearing excludes crops and buildings");
            Note((garden.ApplyField(pool,rock.Position,false,region) && rock.Destroyed && wild.Destroyed && !wall.Destroyed && plants.All(p=>p.Spawned)?"PASS ":"INVALID ")+"cleared rock and weeds");
            var fire=Place<Fire>("Fire",2,-1);fire.fireSize=1f;map.areaManager.Home[fire.Position]=true;
            float initial=pool.reserve;
            Check(garden.Surge(pool)==1 && fire.Destroyed && garden.Surge(pool)==0 && pool.reserve==initial-80,"fire, no empty charge");
            var small=Place<Fire>("Fire",2,0);small.fireSize=.2f;
            map.areaManager.Home[small.Position]=true;
            var pre=pool.reserve;garden.TendCourtyards(120);
            Check(small.Destroyed && pool.reserve==pre-5,"auto douse costs 5");
            Note($"WEATHER {map.Biome} {map.mapTemperature.OutdoorTemp} {map.weatherManager.curWeather} {map.weatherDecider.ForcedWeather}");
            map.weatherManager.TransitionTo(WeatherDefOf.Clear);
            Check(!garden.ChangeSky(pool,JadeCourtyards.Sky.Clear),"same weather refused");
            Note((garden.ChangeSky(pool,JadeCourtyards.Sky.Rain) && map.weatherManager.curWeather.defName=="Rain"?"PASS ":"INVALID ")+"rain");
            Check(!garden.ChangeSky(pool,JadeCourtyards.Sky.Clear),"weather cooldown");
            At(Now+15000);pool.reserve=1000;
            Note((garden.ChangeSky(pool,JadeCourtyards.Sky.Clear)?"PASS ":"INVALID ")+"clear");
            At(Now+15000);
            var preFog=pool.reserve;var fog=garden.ChangeSky(pool,JadeCourtyards.Sky.Fog);
            Check(fog ? (map.weatherManager.curWeather==WeatherDefOf.Fog && pool.reserve==preFog-180) : pool.reserve==preFog,"fog or protected climate "+fog);
            At(Now+15000);
            At(Now+((12-GenLocalDate.HourOfDay(map)+24)%24)*GenDate.TicksPerHour);
            Check(GenCelestial.CurCelestialSunGlow(map)>.5f,"noon daylight");
            var natural=GameConditionMaker.MakeCondition(GameConditionDefOf.Aurora,GenDate.TicksPerDay);
            natural.Init();
            natural.GameConditionTick();
            Check(natural.TicksLeft==natural.TransitionTicks,"natural aurora still ends in daylight");
            float preAurora=pool.reserve;
            Check(garden.ChangeSky(pool,JadeCourtyards.Sky.Aurora) && map.gameConditionManager.ConditionIsActive(GameConditionDefOf.Aurora),"aurora");
            var rite=map.gameConditionManager.GetActiveCondition(GameConditionDefOf.Aurora);
            Check(rite is GameCondition_SpringAurora && rite.Duration==GenDate.TicksPerDay && pool.reserve==preAurora-300 &&
                garden.skyReady==Now+6*GenDate.TicksPerHour,"24h at 300 spirit with shared 6h cooldown");
            for(int i=0;i<600;i++){At(Now+1);map.gameConditionManager.GameConditionManagerTick();}
            Check(rite.TicksLeft==GenDate.TicksPerDay-600 && rite.SkyTargetLerpFactor(map)>.99f,"daytime sky remains after 600 ticks");
            pool.reserve=477; c.exchangeReady=Now+600;
            GameDataSaveLoader.SaveGame("PracticeSpirit");Reload(91,"PracticeSpirit");return false;
        }
    }
}
