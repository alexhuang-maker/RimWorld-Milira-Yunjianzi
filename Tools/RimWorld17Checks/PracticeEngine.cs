using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static int originalId,originalCooldown;
        static void Stock(Frame f,int stop=999)
        {
            foreach(var cost in f.TotalMaterialCost())
            {
                int rest=Math.Min(stop,cost.count-f.resourceContainer.TotalStackCountOfDef(cost.thingDef));
                while(rest>0)
                {
                    var t=ThingMaker.MakeThing(cost.thingDef);
                    t.stackCount=Math.Min(rest,t.def.stackLimit);
                    rest-=t.stackCount;
                    f.resourceContainer.TryAdd(t);
                }
            }
        }
        static bool FrameWait(Building engine,string image,int stage)
        {
            if(phase!=stage || frame>32)return false;
            if(frame==13)
            {
                Find.Selector.ClearSelection();Find.Selector.Select(engine);
                Find.CameraDriver.SetRootPosAndSize(engine.Position.ToVector3Shifted(),7.5f);
                Messages.Clear();
            }
            if(frame==28)ScreenCapture.CaptureScreenshot(Path.Combine(Folder,image+".png"));
            return true;
        }
        static bool EngineAudit()
        {
            var gateDef=YunjianziOptionalBuildingDefs.CelestialDaoGate;
            var project=CompDaoRefit.Project;
            var network=map.GetComponent<JadeCourtyards>();
            var worker=new PlaceWorker_UniqueDaoGate();
            bool CanBuild()=>worker.AllowsPlacing(gateDef,Cell(17,14),Rot4.North,map).Accepted;
            if(phase==76)
            {
                var gate=(Building_GravEngine)network.Primary.parent;
                Note($"direct loaded {gate} hp={gate.HitPoints} max={gate.MaxHitPoints} status={network.Primary.Status}");
                Check(CompDaoRefit.Converted(gate) && gate.def==ThingDefOf.GravEngine && !CanBuild(),"standalone saved as native engine");
                return true;
            }
            if(phase==75)
            {
                Check(CanBuild() && gateDef.constructionSkillPrerequisite==16 && gateDef.CostList.Any(x=>x.thingDef.defName=="Gravcore"),"direct construction expensive");
                var bp=GenConstruct.PlaceBlueprintForBuild(gateDef,Cell(16,-12),map,Rot4.North,Faction.OfPlayer,null);
                Check(!CanBuild(),"direct blueprint reserves gate");bp.Destroy(DestroyMode.Cancel);
                var f=Place<Frame>(gateDef.frameDef.defName,16,-12);
                Check(!CanBuild(),"direct frame reserves gate");
                Stock(f);f.workDone=f.WorkToBuild;f.CompleteConstruction(pawn);
                var gate=map.listerThings.ThingsOfDef(ThingDefOf.GravEngine).OfType<Building_GravEngine>().Single();
                gate.GetComp<CompPowerPlant>().UpdateDesiredPowerOutput();
                Note($"direct {gate.GetType()} {gate} {gate.def} gate={network.Primary?.Status} hp={gate.HitPoints}/{gate.MaxHitPoints}");
                Check(network.Primary?.parent==gate && network.Primary.Online && CompDaoRefit.Converted(gate) && gate.HitPoints==8000,"standalone completes with engine and court");
                Check(!CanBuild() && worker.AllowsPlacing(gate.def,Cell(-14,-15),Rot4.North,map,gate,gate).Accepted,"no duplicate but can reinstall same gate");
                GameDataSaveLoader.SaveGame("PracticeDirectGate");Reload(76,"PracticeDirectGate");return false;
            }
            var engine=map.listerThings.ThingsOfDef(ThingDefOf.GravEngine).OfType<Building_GravEngine>().Single();
            var refit=engine.GetComp<CompDaoRefit>();
            var console=map.listerThings.ThingsOfDef(Def("PilotConsole")).Single().TryGetComp<CompPilotConsole>();
            var power=engine.GetComp<CompPowerPlant>();
            if(frame==13)Note($"phase={phase} id={engine.thingIDNumber} power={power} ship={engine.ValidSubstructure.Count} fuel={engine.TotalFuel} plan={refit?.plan} true={refit?.installed} cooldown={engine.cooldownCompleteTick} inspected={Find.ResearchManager.gravEngineInspected}");
            if(phase==72)
            {
                if(FrameWait(engine,"gate-original",72))return false;
                if(PracticeRuntime.frame==33)engine.GetGizmos().OfType<Command_Action>().Single(x=>x.defaultLabel=="改造成问道仪").action();
                if(PracticeRuntime.frame==39)ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"gate-quote.png"));
                if(PracticeRuntime.frame<42)return false;
                if(PracticeRuntime.frame==42)Find.WindowStack.WindowOfType<Dialog_MessageBox>()?.Close();
                Check(refit!=null && power==null && engine.GetComp<CompJadeSpring>()==null && network.Primary==null,"old ordinary engine unmodified");
                Check(project?.frameDef!=null && !project.canGenerateDefaultDesignator && project.constructionSkillPrerequisite==12 && project.GetStatValueAbstract(StatDefOf.WorkToBuild)<gateDef.GetStatValueAbstract(StatDefOf.WorkToBuild),"linked refit costs less and hidden from architect");
                var cmd=engine.GetGizmos().OfType<Command_Action>().Single(x=>x.defaultLabel=="改造成问道仪");
                Note($"command {cmd.defaultDesc} enabled={!cmd.Disabled} gate text={gateDef.description.Contains("改造成问道仪")}");
                Check(!cmd.Disabled && CanBuild() && engine.MaxLaunchDistance==10 && console.CanUseNow().Accepted,"button on original and console active");
                var bp=GenConstruct.PlaceBlueprintForBuild(gateDef,Cell(17,14),map,Rot4.North,Faction.OfPlayer,null);
                Check(engine.GetGizmos().OfType<Command_Action>().Single(x=>x.defaultLabel=="改造成问道仪").Disabled,"gate blueprint blocks refit");
                bp.Destroy(DestroyMode.Cancel);
                var frame=refit.StartRefit();
                Check(frame!=null && !CanBuild() && refit.Working && console.CanUseNow().Accepted,"refit frame reserves gate without stopping engine");
                var test=frame.TotalMaterialCost()[0].thingDef;
                int Count()=>map.listerThings.ThingsOfDef(test).Sum(t=>t.stackCount);
                int prior=Count();Stock(frame,2);
                refit.CancelRefit();
                Note($"cancel prior={prior} after={Count()}");
                Check(frame.Destroyed && CanBuild() && Count()==prior+2,"cancel returns materials and frees slot");
                frame=refit.StartRefit();
                Stock(frame);
                var resource=frame.resourceContainer.Take(frame.resourceContainer.First(t=>t.def==test),5);
                GenSpawn.Spawn(resource,Cell(-6,-2),map);resource.SetForbidden(false,false);
                Move(pawn,Cell(-6,-3));pawn.skills.GetSkill(SkillDefOf.Construction).Level=20;
                var haul=DefDatabase<WorkGiverDef>.AllDefs.Select(w=>w.Worker).OfType<WorkGiver_ConstructDeliverResourcesToFrames>().First();
                var delivery=haul.JobOnThing(pawn,frame,true);
                Note($"need={frame.ThingCountNeeded(test)} available={map.itemAvailability.ThingsAvailableAnywhere(test,5,pawn)} touch={GenConstruct.CanTouchTargetFromValidCell(frame,pawn)} ideo={pawn.Ideo?.MembersCanBuild(frame)} skill={pawn.skills.GetSkill(SkillDefOf.Construction).Level} can={GenConstruct.CanConstruct(frame,pawn,true,true)} blocked={GenConstruct.FirstBlockingThing(frame,pawn)} delivery={delivery}");
                Check(delivery!=null,"vanilla haul job available");
                delivery.playerForced=true;
                pawn.jobs.StartJob(delivery,JobCondition.InterruptForced);
                for(int n=0;n<1800 && !frame.IsCompleted();n++)Find.TickManager.DoSingleTick();
                Check(frame.IsCompleted(),"actual material delivery");
                pawn.jobs.StopAll();
                Check(frame.IsCompleted(),"materials accepted by frame");
                frame.workDone=6000;
                engine.RenamableLabel="云霄实测";
                originalId=engine.thingIDNumber;originalCooldown=engine.cooldownCompleteTick=Now+15555;
                GameDataSaveLoader.SaveGame("PracticeRefit");Reload(73,"PracticeRefit");return false;
            }
            if(phase==73)
            {
                var frame=refit.plan;
                Check(refit.Working && frame.workDone==6000 && frame.IsCompleted() && !CanBuild(),"unfinished save restores cargo and progress");
                var giver=DefDatabase<WorkGiverDef>.AllDefs.Select(w=>w.Worker).OfType<WorkGiver_ConstructFinishFrames>().First();
                pawn.skills.GetSkill(SkillDefOf.Construction).Level=20;
                var job=giver.JobOnThing(pawn,frame,true);
                Check(job?.def==JobDefOf.FinishFrame,"vanilla finish job");
                frame.workDone=frame.WorkToBuild-1;
                job.playerForced=true;
                pawn.jobs.StartJob(job,JobCondition.InterruptForced);
                for(int n=0;n<1000 && frame.Spawned;n++)Find.TickManager.DoSingleTick();
                Note($"work={frame.workDone}/{frame.WorkToBuild} job={pawn.CurJob} done={refit.installed} gate={network.Primary?.Status} hp={engine.HitPoints}/{engine.MaxHitPoints} power={engine.GetComp<CompPowerPlant>()?.PowerOutput}");
                Check(frame.Destroyed && refit.installed && network.Primary?.parent==engine && !CanBuild(),"real construction finishes on original engine");
                Check(engine.thingIDNumber==originalId && engine.RenamableLabel=="云霄实测" && originalCooldown==engine.cooldownCompleteTick,"id name cooldown unchanged");
                Check(engine.GetGizmos().OfType<Command_Action>().Any(a=>a.defaultLabel=="洞府总览") &&
                    !engine.GetGizmos().OfType<Command_Action>().Any(a=>a.defaultLabel=="改造成问道仪"),"management replaces refit command");
                for(int i=0;i<5;i++)Find.TickManager.DoSingleTick();
                map.powerNetManager.UpdatePowerNetsAndConnections_First();
                Note($"grid={engine.GetComp<CompPowerPlant>().PowerNet!=null} transmitter={engine.Position.GetTransmitter(map)} edifice={engine.Position.GetEdifice(map)} label={engine.Label}/{engine.InspectLabel}");
                var generator=engine.GetComp<CompPowerPlant>();
                generator.PowerOn=false;generator.PowerOn=true;
                generator.UpdateDesiredPowerOutput();
                Check(network.Primary.Online && engine.HitPoints==8000 && engine.MaxHitPoints==8000 && engine.GetComp<CompPowerPlant>().PowerOutput>119999,"gate health and power");
                Check(engine.Position.GetTransmitter(map)==engine && generator.PowerNet?.powerComps.Contains(generator)==true,"power net contains upgraded engine");
                Check(engine.InspectLabel.Contains("问道仪"),"inspection shows instrument name");
                GameDataSaveLoader.SaveGame("PracticeRefitDone");Reload(74,"PracticeRefitDone");return false;
            }
            if(FrameWait(engine,"gate-upgraded",74))return false;
            power.UpdateDesiredPowerOutput();
            Check(power.PowerNet?.powerComps.Contains(power)==true,"power net restored after reload");
            Check(refit.installed && network.Primary?.parent==engine && network.Primary.Online && engine.MaxHitPoints==8000 && engine.HitPoints==8000 && engine.thingIDNumber==originalId && engine.cooldownCompleteTick==originalCooldown,"completed gate restored after load");
            Check(engine.RenamableLabel=="云霄实测" && engine.MaxLaunchDistance==12 && engine.TotalFuel==320 && !console.CanUseNow().Accepted,"flight links and cooldown retained");
            engine.cooldownCompleteTick=-1;
            Check(console.CanUseNow().Accepted && engine.CanLaunch(console).Accepted && GravshipUtility.GetPlayerGravEngine_NewTemp(map)==engine,"only gate is recognized and can launch");
            var next=new List<PlanetTile>();Find.WorldGrid.GetTileNeighbors(map.Tile,next);
            var dest=next.First(t=>GravshipUtility.TryGetPathFuelCost(map.Tile,t,out var n,out _) && n>0 && n<100);
            GravshipUtility.TryGetPathFuelCost(map.Tile,dest,out var cost,out _);
            Move(pawn,Cell(-6,-5));engine.ConsumeFuel(dest);
            Check(Math.Abs(engine.TotalFuel-(320-cost))<.001 && engine.cooldownCompleteTick>Now,"fuel consumed and cooldown started");
            var ship=GravshipUtility.GenerateGravship(engine);
            Check(ship.Things.Contains(engine) && !engine.Spawned,"gate lifted as real engine");
            GravshipUtility.TravelTo(ship,map.Tile,dest);
            Check(ship.Spawned && ship.destinationTile==dest,"gate in flight");
            Reload(75);return false;
        }
    }
}
