using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static bool PoolAudit()
        {
            const string id="YJZ_Building_SpiritConvergencePool";
            const string save="PracticePool";
            if(phase==88)
            {
                for(int x=-12;x<=3;x++)
                    for(int z=-10;z<=-3;z++)map.terrainGrid.SetFoundation(Cell(x,z),TerrainDefOf.Substructure);
                Place<Building_GravEngine>("GravEngine",-8,-6);
                Place<Building>("PilotConsole",-4,-6);
                Place<Building>("SmallThruster",-8,-10);
                Place<Building>(id,1,-7);
            }
            var engine=map.listerThings.ThingsOfDef(ThingDefOf.GravEngine).OfType<Building_GravEngine>().Single();
            var cockpit=map.listerThings.ThingsOfDef(Def("PilotConsole")).Single().TryGetComp<CompPilotConsole>();
            var pool=map.listerThings.ThingsOfDef(Def(id)).Single(t=>t.Position==Cell(1,-7));
            var oil=pool.TryGetComp<CompRefuelable>();
            var power=pool.TryGetComp<CompPowerPlant>();
            power.UpdateDesiredPowerOutput();
            bool Online()=>power.PowerOn && power.PowerOutput>19999 && pool.TryGetComp<CompJadeSpring>().Online && ((IThingGlower)oil).ShouldBeLitNow();
            var small=ThingDefOf.ChemfuelTank.GetCompProperties<CompProperties_Refuelable>();
            var type=DefDatabase<GravshipComponentTypeDef>.GetNamed("FuelStorage");
            Note($"SHIP floor={engine.ValidSubstructure.Count} max={engine.MaxFuel} fuel={engine.TotalFuel} range={engine.MaxLaunchDistance} console={cockpit.CanUseNow().Reason} links={string.Join(",",engine.GravshipComponents.Select(t=>t.parent.def.defName))}");
            Check(engine.MaxFuel==small.fuelCapacity*2 && engine.MaxFuel==500 && !engine.MissingComponents.Contains(type),"pool counts as two small tanks without a standard tank");
            Check(engine.MaxLaunchDistance>0 && !JadeVoyage.Boosted(engine),"standard thruster, no gate");
            var next=new List<PlanetTile>();Find.WorldGrid.GetTileNeighbors(map.Tile,next);
            var destination=next.First(t=>GravshipUtility.TryGetPathFuelCost(map.Tile,t,out var n,out _) && n>0 && n<100);
            GravshipUtility.TryGetPathFuelCost(map.Tile,destination,out var cost,out _);
            if(phase==89)
            {
                Check(oil.Fuel==320 && oil.TargetFuelLevel==375 && !oil.allowAutoRefuel && Online(),"saved fuel, target, auto toggle and power");
                Check(!map.listerThings.AllThings.Any(t=>t.def==ThingDefOf.ChemfuelTank || t.def.defName=="LargeChemfuelTank") &&
                    cockpit.CanUseNow().Accepted && engine.CanLaunch(cockpit).Accepted,"pool-only launch accepted after reload");
                Move(pawn,Cell(-6,-5));
                engine.ConsumeFuel(destination);
                Check(Math.Abs(engine.TotalFuel-(320-cost))<.001 && engine.cooldownCompleteTick>Now && !cockpit.CanUseNow().Accepted,
                    $"charged actual route {cost}, remaining {engine.TotalFuel}, cooldown respected");
                var ship=GravshipUtility.GenerateGravship(engine);
                Check(ship.Things.Contains(pool) && !pool.Spawned && Math.Abs(oil.Fuel-(320-cost))<.001,"pool and remaining fuel lifted with ship");
                GravshipUtility.TravelTo(ship,map.Tile,destination);
                Check(ship.Spawned && ship.destinationTile==destination,"in flight to adjacent tile");
                return true;
            }
            Check(Online() && !cockpit.CanUseNow().Accepted && oil.Fuel==0 && oil.TargetFuelLevel==500,"empty pool powers courtyard but cannot launch");
            var fuel=Place<Thing>("Chemfuel",-2,-1);fuel.stackCount=50;fuel.SetForbidden(false,false);
            Note($"WORK listed={map.listerThings.ThingsInGroup(ThingRequestGroup.Refuelable).Contains(pool)} wants={oil.ShouldAutoRefuelNow} can={RefuelWorkGiverUtility.CanRefuel(pawn,pool)}");
            Check(map.listerThings.ThingsInGroup(ThingRequestGroup.Refuelable).Contains(pool) && RefuelWorkGiverUtility.CanRefuel(pawn,pool),"vanilla auto-refuel job");
            oil.Refuel(new List<Thing>{fuel});
            Check(oil.Fuel==50 && cockpit.CanUseNow().Accepted && oil.CanEjectFuel().Accepted,"chemfuel accepted and console enabled");
            for(int i=0;i<600;i++){oil.CompTick();power.CompTick();}
            Check(oil.Fuel==50,"no passive fuel drain");
            oil.EjectFuel();power.UpdateDesiredPowerOutput();
            Check(Online() && oil.Fuel==0 && !cockpit.CanUseNow().Accepted,"eject fuel leaves power and light intact");
            oil.Refuel(9);Check(!cockpit.CanUseNow().Accepted,"nine fuel rejected");
            oil.Refuel(1);Check(cockpit.CanUseNow().Accepted,"ten fuel accepted");
            oil.Refuel(800);Check(oil.Fuel==500,"capacity capped");
            var second=Place<Building>(id,-11,-7);
            var tank=Place<Building>("ChemfuelTank",-5,-10);
            second.GetComp<CompRefuelable>().Refuel(250);
            tank.GetComp<CompRefuelable>().Refuel(250);
            Check(engine.TotalFuel==1000 && engine.MaxFuel==1250,"two pools and one vanilla tank stack");
            engine.ConsumeFuel(destination);
            Check(Math.Abs(oil.Fuel-(500-cost/2))<.001 && Math.Abs(tank.GetComp<CompRefuelable>().Fuel-(250-cost/4))<.001,"mixed tanks split route cost");
            engine.cooldownCompleteTick=-1;
            second.Destroy();tank.Destroy();
            Check(engine.MaxFuel==500,"removed tanks stop contributing");
            var land=Place<Building>(id,10,1);
            var edge=Place<Building>(id,3,-7);
            land.GetComp<CompPowerPlant>().UpdateDesiredPowerOutput();
            Check(SpringLink.At(platform).pool?.parent==land && !land.GetComp<CompRefuelable>().ShouldAutoRefuelNow,"land pool still boosts meditation and skips automatic fueling");
            land.GetComp<CompRefuelable>().Refuel(300);edge.GetComp<CompRefuelable>().Refuel(100);
            oil.ConsumeFuel(oil.Fuel);
            Check(!engine.OnValidSubstructure(edge) && engine.MaxFuel==500 && engine.TotalFuel==0 && !cockpit.CanUseNow().Accepted,"land or partial footprint never supplies ship");
            var pos=pool.Position;
            pool.DeSpawn();
            Check(engine.MissingComponents.Contains(type) && engine.MaxFuel==0 && !cockpit.CanUseNow().Accepted,"off-ship pool cannot clear missing storage warning");
            GenSpawn.Spawn(pool,pos,map);
            Check(!engine.MissingComponents.Contains(type) && engine.MaxFuel==500,"reinstalled tank counts immediately");
            land.Destroy();edge.Destroy();
            var gate=Place<Building>("YJZ_Building_CelestialDaoGate",-1,-5);
            gate.GetComp<CompPowerPlant>().UpdateDesiredPowerOutput();
            Check(JadeVoyage.Boosted(engine) && engine.MaxLaunchDistance==12 && engine.MaxFuel==500,"gate range bonus alongside pool");
            gate.Destroy();
            oil.TargetFuelLevel=375;oil.Refuel(320);oil.allowAutoRefuel=false;
            if(!GenCommandLine.CommandLineArgPassed("YJZPoolReuse"))GameDataSaveLoader.SaveGame(save);
            Reload(89,save);return false;
        }
    }
}
