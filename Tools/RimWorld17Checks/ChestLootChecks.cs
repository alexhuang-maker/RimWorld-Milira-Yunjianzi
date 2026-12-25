using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;
using UnityEngine;

namespace Yunjianzi
{
    internal static class ChestLootChecks
    {
        static int phase, startTick, frames;
        static int openingCrateId;
        static IntVec3 haulCell;
        static readonly List<string> report = new List<string>();
        static readonly Dictionary<string,int> quantities = new Dictionary<string,int> {
            {"Steel",540},{"Plasteel",240},{"ComponentIndustrial",25},{"Jade",200},
            {"YJZ_TrueJadeSteel",200},{"ComponentSpacer",2},{"GravlitePanel",100}
        };
        static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        static void Pass(string message)
        {
            report.Add("PASS " + message);
            File.WriteAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath,"chest-loot-audit.txt"),report);
        }
        static void Total(Map map, bool rewards)
        {
            var all=map.listerThings.AllThings.Where(t=>t.def.category==ThingCategory.Item).ToList();
            all.AddRange(map.listerThings.AllThings.OfType<Building_Crate>().Where(c=>c.def.defName=="SealedCrate").SelectMany(c=>c.GetDirectlyHeldThings()));
            all.AddRange(map.listerThings.AllThings.OfType<Building_YunjianziInheritanceChest>().SelectMany(c=>c.GetDirectlyHeldThings()));
            foreach (var p in map.mapPawns.AllPawnsSpawned)
            {
                all.AddRange(p.inventory.innerContainer);
                if(p.carryTracker.CarriedThing!=null) all.Add(p.carryTracker.CarriedThing);
            }
            foreach(var pair in quantities)
                Check(all.Where(t=>t.def.defName==pair.Key).Sum(t=>t.stackCount)==pair.Value+(rewards && pair.Key=="Jade"?75:0),"Wrong quantity: "+pair.Key);
        }
        internal static void Step(Map map)
        {
            var pawn=map.mapPawns.FreeColonistsSpawned.Single(YunjianziSoleColonistUtility.IsYunjianzi);
            var crates=map.listerThings.AllThings.OfType<Building_Crate>().Where(c=>c.def.defName=="SealedCrate").ToList();
            var chest=map.listerThings.AllThings.OfType<Building_YunjianziInheritanceChest>().Single();
            var engine=map.listerThings.AllThings.OfType<Building_GravEngine>().Single();
            Check(!map.listerThings.AllThings.Any(t=>t.def.defName=="YJZ_MemorialEverlight" || t.def.defName=="YJZ_MemorialLifeSupport"),"Memorial utilities remain");
            Check(map.listerThings.AllThings.Where(t=>t.def.defName.StartsWith("YJZ_Relic_")).All(t=>t.def.label=="？？？残骸"),"Relic name not anonymized");
            foreach(var window in Find.WindowStack.Windows.ToList()) Find.WindowStack.TryRemove(window,false);
            var freight=map.mapPawns.AllPawnsSpawned.Single(p=>p.kindDef.defName=="Milira_DroneFreight");
            var cleaner=map.mapPawns.AllPawnsSpawned.Single(p=>p.kindDef.defName=="Milira_DroneCleansweeper");
            Check(freight.Faction==Faction.OfPlayer && cleaner.Faction==Faction.OfPlayer,"Drones not player owned");
            if(phase<=1) Check(freight.TryGetComp<AncotLibrary.CompDrone>().workMode.defName=="Ancot_Work" && cleaner.TryGetComp<AncotLibrary.CompDrone>().workMode.defName=="Ancot_Work","Drone work mode incorrect");
            if(++frames%180==0) Log.Message("[ChestLoot] phase="+phase+" tick="+Find.TickManager.TicksGame+" job="+pawn.CurJobDef+" drone="+freight.CurJobDef+" pos="+freight.Position+" target="+haulCell);
            if(phase>=2 && phase<=4) Find.TickManager.CurTimeSpeed=TimeSpeed.Superfast;
            if(phase<=1)
            {
                Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
                Check(crates.Count==8 && crates.All(c=>c.HasAnyContents && c.CanOpen),"Eight filled crates missing");
                Check(crates.All(c=>c.GetType()==typeof(Building_Crate) && c.TryGetComp<CompLootSpawn>()==null),"Random loot comp present");
                Check(crates.Select(c=>c.GetRoom()).Distinct().Count()==4,"Crates not in four halls");
                Check(crates.All(c=>pawn.CanReach(c,PathEndMode.Touch,Danger.Deadly)),"Crate inaccessible");
                var shrine=GenStep_YunjianziOrbitalFoundation.Shrine(map);
                var interior=YunjianziMemorialLayout.Cells().Where(c=>c.Value=='.').Select(c=>shrine+c.Key).ToList();
                Check(interior.Count>0 && interior.All(c=>c.Fogged(map)),"A memorial interior room is revealed before exploration");
                Check(interior.All(c=>c.Roofed(map) && !c.GetRoom(map).ExposedToSpace),"Memorial interior has an exposed room or roof gap");
                Check(!pawn.Position.Fogged(map),"Starting ship interior is fogged");
                Pass("entire closed memorial interior is fogged and sealed; ship is visible; phase="+phase);
                Check(!map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("Shelf")).Any(c=>CellRect.CenteredOn(shrine,35,31).Contains(c.Position)),"Memorial shelf remains");
                Check(!chest.StorageReady && !new Designator_Uninstall().CanDesignateThing(chest).Accepted,"Sealed chest uninstallable");
                chest.Open();Check(!chest.RewardsCreated,"Sealed chest opened");
                Total(map,false);Pass("eight reachable ruin crates, four halls, exact original quantities, sealed inheritance cannot open/uninstall; phase="+phase);
                Check(map.mapPawns.AllPawnsSpawned.Count(p=>p.kindDef.defName=="Milira_DroneFreight")==1 && map.mapPawns.AllPawnsSpawned.Count(p=>p.kindDef.defName=="Milira_DroneCleansweeper")==1,"Drone duplicated");
                if(phase==0) Check(engine.ValidSubstructure.Contains(freight.Position) && engine.ValidSubstructure.Contains(cleaner.Position),"Drones not aboard ship");
                Pass("one player-owned Milira freight drone and one cleaning drone, native active work mode; phase="+phase);
                if(phase++==0)
                {
                    GameDataSaveLoader.SaveGame("宝箱掉落_开启前");
                    GameDataSaveLoader.LoadGame("宝箱掉落_开启前");return;
                }
                var crate=crates.First(c=>c.GetDirectlyHeldThings().Any(t=>t.def==ThingDefOf.Steel));
                openingCrateId=crate.thingIDNumber;
                freight.TryGetComp<AncotLibrary.CompDrone>().workMode=DefDatabase<AncotLibrary.DroneWorkModeDef>.GetNamed("Ancot_SelfShutdown");
                freight.jobs.StopAll();
                pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Open,crate),JobTag.Misc);
                startTick=Find.TickManager.TicksGame;Find.TickManager.CurTimeSpeed=TimeSpeed.Superfast;return;
            }
            if(phase==2)
            {
                if(crates.Single(c=>c.thingIDNumber==openingCrateId).HasAnyContents)
                {Check(Find.TickManager.TicksGame-startTick<2500,"Actual crate opening job timed out");return;}
                Check(!pawn.Position.Fogged(map) && !crates.Single(c=>c.thingIDNumber==openingCrateId).Position.Fogged(map),"Entered treasure room did not reveal naturally");
                Check(chest.Position.Fogged(map),"Unvisited inner sanctum revealed with side hall");
                Pass("actual entry reveals visited hall and treasure room, while unvisited inner sanctum remains hidden");
                pawn.jobs.StopAll();Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
                pawn.drafter.Drafted=true;
                foreach(var crate in crates) crate.Open();
                Check(crates.All(c=>!c.CanOpen && !c.HasAnyContents),"Crates not emptied");
                var loot=map.listerThings.AllThings.Where(t=>quantities.ContainsKey(t.def.defName)).ToList();
                Check(loot.All(t=>t.Position.GetEdifice(map)==null && t.Position.GetSlotGroup(map)==null && !t.IsForbidden(pawn)),"Loot hidden on storage/building or forbidden");
                Total(map,false);foreach(var crate in crates)crate.Open();Total(map,false);
                var steel=loot.First(t=>t.def==ThingDefOf.Steel);
                freight.TryGetComp<AncotLibrary.CompDrone>().workMode=DefDatabase<AncotLibrary.DroneWorkModeDef>.GetNamed("Ancot_Work");
                var haul=HaulAIUtility.HaulToStorageJob(freight,steel,false);
                Check(haul!=null && engine.ValidSubstructure.Contains(haul.targetB.Cell),"No automatic hauling destination aboard ship");
                haulCell=haul.targetB.Cell;
                freight.jobs.TryTakeOrderedJob(haul,JobTag.Misc);
                phase=3;startTick=Find.TickManager.TicksGame;Find.TickManager.CurTimeSpeed=TimeSpeed.Superfast;
                Pass("actual crate opening job; all supplies released on empty ground, unforbidden, no duplication; vanilla haul destination aboard ship");return;
            }
            if(phase==3)
            {
                if(!haulCell.GetThingList(map).Any(t=>t.def==ThingDefOf.Steel))
                {Check(Find.TickManager.TicksGame-startTick<15000,"Haul to ship timed out: "+freight.CurJobDef+" at "+freight.Position);return;}
                pawn.jobs.StopAll();Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
                pawn.drafter.Drafted=false;
                Total(map,false);Pass("Milira freight drone actually delivered steel to ship storage");
                var scroll=map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Item_BoundImmortalScroll).Single();
                pawn.TryGetComp<CompYunjianziCultivation>().CompleteBoundScrollStudy(scroll);
                Check(chest.CanOpen,"Inheritance did not unlock chest");
                pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Open,chest),JobTag.Misc);
                phase=4;startTick=Find.TickManager.TicksGame;Find.TickManager.CurTimeSpeed=TimeSpeed.Superfast;return;
            }
            if(phase==4)
            {
                if(!chest.RewardsCreated){Check(Find.TickManager.TicksGame-startTick<2500,"Inheritance opening job timed out");return;}
                pawn.jobs.StopAll();Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
                Check(chest.StorageReady && !chest.CanOpen && chest.StoredStackCount==0,"Rewards remain inside chest");
                var robe=map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Item_FoldedCloudRobe).Single();
                Check(robe.Position.GetEdifice(map)==null && !robe.IsForbidden(pawn),"Folded robe did not drop to ground");
                Check(chest.GetStoreSettings().Priority==chest.def.building.defaultStorageSettings.Priority && chest.Accepts(ThingMaker.MakeThing(ThingDefOf.Steel)),"Normal storage not unlocked");
                CheckDailyStorage(chest);
                Check(new Designator_Uninstall().CanDesignateThing(chest).Accepted,"Opened chest cannot uninstall");
                chest.Open();Total(map,true);
                var pos=chest.Position;var mini=chest.MakeMinified();GenSpawn.Spawn(mini,pos,map);
                mini.GetDirectlyHeldThings().Remove(chest);mini.Destroy();GenSpawn.Spawn(chest,pos,map);
                Pass("actual inheritance open job scatters one folded robe and 75 jade; empty chest becomes normal portable storage");
                phase=5;GameDataSaveLoader.SaveGame("宝箱掉落_开启后");GameDataSaveLoader.LoadGame("宝箱掉落_开启后");return;
            }
            if(phase==5)
            {
                Find.TickManager.CurTimeSpeed=TimeSpeed.Paused;
                Check(crates.All(c=>!c.CanOpen && !c.HasAnyContents) && chest.StorageReady && !chest.CanOpen,"Opened states lost on reload");
                CheckDailyStorage(chest);
                Total(map,true);foreach(var crate in crates)crate.Open();chest.Open();Total(map,true);
                Pass("opened crate/chest states and all quantities survive save/reload and repeated opening");
                phase=6;Application.Quit();
            }
        }
        static void CheckDailyStorage(Building_YunjianziInheritanceChest chest)
        {
            Building_TreasureCasket storage=chest;
            var jianmu=DefDatabase<ThingDef>.GetNamed("YJZ_TreasureCasket");
            Check(storage.StorageAvailable && storage.StorageStackCapacity==30,"Shared storage state/capacity incorrect");
            Check(chest.def.inspectorTabs.SequenceEqual(jianmu.inspectorTabs),"Daily storage tabs differ from Jianmu");
            Check(chest.def.building.fixedStorageSettings.filter.AllowedThingDefs.OrderBy(d=>d.defName).SequenceEqual(jianmu.building.fixedStorageSettings.filter.AllowedThingDefs.OrderBy(d=>d.defName)),"Storage category filters differ");
            Check(chest.GetComp<CompForbiddable>()!=null,"Forbid command missing");
            var steel=ThingMaker.MakeThing(ThingDefOf.Steel);steel.stackCount=3;
            GenSpawn.Spawn(steel,chest.Position,chest.Map);
            Check(ITab_YunjianziCasketContents.Contents(chest).Contains(steel) && storage.StoredStackCount==1 && storage.StoredMass>0,"Shared contents tab fails to list stored stack");
            Check(TreasureCasketDrawUtility.IsStoredInCasket(steel),"Stored item not concealed");
            Check(chest.GetInspectString().Contains("1 / 30") && !chest.GetInspectString().Contains("封印"),"Daily inspection differs or still sealed");
            steel.Destroy();
            Pass("shared Jianmu daily storage tabs, filters, forbid control, contents listing, hidden stacks and capacity inspection; no lamps/life support; anonymous relic names");
        }
    }
}
