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
    internal static partial class RobeAudit
    {
        static CompCloudSwordArray array;
        static Frame primaryFrame, spareFrame;
        static Thing ore, crop, bench;
        static JobDriver worker;
        static Toil action;
        static int workNow => Find.TickManager.TicksGame;
        static void Elapse(int n)=>Find.TickManager.DebugSetTicksGame(workNow+n);
        static void SetWork(JobDef def,LocalTargetInfo t)
        {
            Job job=JobMaker.MakeJob(def,t);
            if(def==JobDefOf.DoBill){
                job.bill=new Bill_Production(DefDatabase<RecipeDef>.GetNamed("YJZ_Make_CloudSwordArray"));
                ((Building_WorkTable)bench).BillStack.AddBill(job.bill);
            }
            pawn.jobs.curJob=job;
            worker=pawn.jobs.curDriver=job.MakeDriver(pawn);
            AccessTools.Method(typeof(JobDriver),"SetupToils").Invoke(worker,null);
            var toils=(List<Toil>)AccessTools.Field(typeof(JobDriver),"toils").GetValue(worker);
            action=toils.FirstOrDefault(v=>def==JobDefOf.DoBill?v.debugName=="DoRecipeWork":
                def==JobDefOf.ClearSnow || def==JobDefOf.Clean ? v.defaultCompleteMode==ToilCompleteMode.Never && v.tickIntervalAction!=null:
                v.activeSkill!=null && (v.tickIntervalAction!=null || v.tickAction!=null));
            Req(action!=null,"no work toil "+def);
            AccessTools.Field(typeof(JobDriver),"curToilIndex").SetValue(worker,toils.IndexOf(action));
            action.initAction?.Invoke();
            if(worker is JobDriver_DoBill db)db.workLeft=5000;
        }
        static void WorkOne()
        {
            if(action.preTickActions!=null)foreach(var a in action.preTickActions)a();
            action.tickAction?.Invoke();
            action.tickIntervalAction?.Invoke(1);
        }
        static void Compare(JobDef job,LocalTargetInfo target,string field=null)
        {
            SetWork(job,target);
            var fld=field==null?null:AccessTools.Field(worker.GetType(),field);
            float Progress() => fld==null ? primaryFrame.workDone : Convert.ToSingle(fld.GetValue(worker));
            if(job==JobDefOf.Mine)fld.SetValue(worker,600);
            if(job==JobDefOf.Deconstruct)fld.SetValue(worker,4000f);
            if(job==JobDefOf.Repair)fld.SetValue(worker,4000f);
            float start=Progress();
            WorkOne();
            float normal=Progress()-start;
            float cold=Progress();
            WorkOne();
            Req(Math.Abs(Progress()-cold-normal)<.005f,job+" travel");
            for(int i=0;i<3;i++){Elapse(6);array.WorkTick(c);WorkOne();}
            float before=Progress();
            WorkOne();
            float assisted=Progress()-before;
            Say(job.defName+" normal="+normal+" with blades="+assisted);
            Req(Math.Abs(normal)>.0001f && Math.Abs(assisted-2*normal)<.005f,job+" multiplier");
            before=Progress();WorkOne();
            Req(Math.Abs(Progress()-before-2*normal)<.005f,job+" sustained assistance");
        }

        static IntVec3 WorkCell(int x,int z)=>new IntVec3(x,0,z);
        static T Place<T>(ThingDef def,int x,int z,ThingDef stuff=null) where T:Thing
        {
            var obj=(T)ThingMaker.MakeThing(def,stuff);
            if(obj.def.CanHaveFaction)obj.SetFactionDirect(Faction.OfPlayer);
            GenSpawn.Spawn(obj,WorkCell(x,z),map);
            return obj;
        }
        static Frame Wall(int x,int z)
        {
            var frame=Place<Frame>(D("Wall").frameDef,x,z,ThingDefOf.WoodLog);
            var mat=ThingMaker.MakeThing(ThingDefOf.WoodLog);
            mat.stackCount=5;
            frame.resourceContainer.TryAdd(mat);
            Req(frame.IsCompleted(),"missing materials");
            return frame;
        }
        static void WorkPrepare()
        {
            pawn.pather.StopDead();pawn.Position=WorkCell(93,96);pawn.Notify_Teleported();
            pawn.drafter.Drafted=false;
            foreach(var cell in new CellRect(86,89,17,15)){
                map.terrainGrid.SetTerrain(cell,DryFloor());
                map.areaManager.Home[cell]=true;
            }
            var gear=(Apparel)ThingMaker.MakeThing(YJZDefOf.YJZ_Apparel_CloudSwordArray);
            pawn.apparel.Wear(gear);
            array=c.WorkArray;
            Req(array!=null && c.WearingCloudSwordArray,"array missing");
            foreach(var t in map.listerThings.ThingsInGroup(ThingRequestGroup.AttackTarget).ToList())
                if(ThingYunjianziSwordShadow.CanEngage(pawn,t)){Say("clear spawned hostile "+t);t.Destroy();}
            pawn.mindState.enemyTarget=null;
            Elapse(600);
            Say("ready: "+pawn.Awake()+" drafted="+pawn.Drafted+" down="+pawn.Downed+" combat="+ThingYunjianziSwordShadow.SwordsBusy(pawn,workNow)+" stunned="+pawn.stances.stunner.Stunned+" hurt="+c.HurtRecently(workNow));
            primaryFrame=Wall(94,96);spareFrame=Wall(96,96);
            var structure=Place<Building>(D("Wall"),93,95,ThingDefOf.WoodLog);
            structure.HitPoints-=50;
            ore=Place<Mineable>(D("MineableSteel"),92,96);
            crop=Place<Plant>(D("Plant_TreeOak"),93,97);
            bench=Place<Building_WorkTable>(D("TableStonecutter"),90,93,ThingDefOf.WoodLog);
            var dust=Place<Filth>(D("Filth_Dirt"),94,95);
            var snow=WorkCell(92,95);
            map.snowGrid.SetDepth(snow,1f);
            map.areaManager.SnowOrSandClear[snow]=true;
            pawn.skills.GetSkill(SkillDefOf.Construction).Level=20;
            Compare(JobDefOf.FinishFrame,primaryFrame);
            Compare(JobDefOf.Deconstruct,structure,"workLeft");
            Compare(JobDefOf.Repair,structure,"ticksToNextRepair");
            Compare(JobDefOf.CutPlant,crop,"workDone");
            Compare(JobDefOf.Mine,ore,"ticksToPickHit");
            Compare(JobDefOf.DoBill,bench,"workLeft");
            Compare(JobDefOf.Clean,dust,"cleaningWorkDone");
            Compare(JobDefOf.ClearSnow,snow,"workDone");
            Say("PASS all 8 work steps, flight time and sustained assistance");
            var loose=Place<Filth>(D("Filth_Dirt"),95,97);
            var extra=Place<Filth>(D("Filth_Dirt"),91,98);
            var outside=Place<Filth>(D("Filth_Dirt"),89,101);
            map.areaManager.Home[outside.Position]=false;
            var reserved=Place<Filth>(D("Filth_Dirt"),95,94);
            var job=JobMaker.MakeJob(JobDefOf.Clean,reserved);
            Req(pawn.Reserve(reserved,job,1,-1,null,false),"reservation");
            Elapse(620);
            SetWork(JobDefOf.FinishFrame,primaryFrame);
            for(int i=0;i<90;i++){
                Elapse(6);primaryFrame.workDone=0;WorkOne();array.WorkTick(c);
                Req(map.reservationManager.IsReserved(reserved),"test reservation released at "+i);
                Req(!map.areaManager.Home[WorkCell(89,101)],"test area changed at "+i);
                Req(!reserved.Destroyed && !outside.Destroyed,"protected area changed on "+i+" reserved destroyed="+reserved.Destroyed+" outside="+outside.Destroyed);
            }
            Req(!reserved.Destroyed && !outside.Destroyed,"stole reservation or outside home");
            Req(loose.Destroyed && extra.Destroyed && dust.Destroyed,"failed to clean "+loose.Destroyed+" "+extra.Destroyed+" "+dust.Destroyed);
            Req(spareFrame.workDone>0 && spareFrame.workDone<=spareFrame.WorkToBuild*.8f,"adjacent build");
            Say("PASS passive sweep, home area and reservations; nearby frame="+spareFrame.workDone+"/"+spareFrame.WorkToBuild);
            map.reservationManager.Release(reserved,pawn,job);
            SetWork(JobDefOf.ClearSnow,snow);
            var snow2=WorkCell(96,99);var snow3=WorkCell(95,95);
            map.areaManager.SnowOrSandClear[snow2]=true;
            map.snowGrid.SetDepth(snow2,.8f);map.snowGrid.SetDepth(snow3,.8f);
            Say("snow at start "+map.snowGrid.GetDepth(snow2)+"/"+map.snowGrid.GetDepth(snow3)+" reachable "+pawn.CanReserveAndReach(snow2,PathEndMode.Touch,Danger.Some)+" visible "+GenSight.LineOfSight(pawn.Position,snow2,map,true));
            for(int i=0;i<30;i++){
                Elapse(6);
                AccessTools.Field(worker.GetType(),"workDone").SetValue(worker,0f);
                WorkOne();
                array.WorkTick(c);
            }
            Say("snow at end "+map.snowGrid.GetDepth(snow2)+"/"+map.snowGrid.GetDepth(snow3));
            Req(map.snowGrid.GetDepth(snow2)<.01f && map.snowGrid.GetDepth(snow3)>.5f,"snow zones");
            Say("PASS clearing designated snow only");
            SetWork(JobDefOf.Mine,ore);
            var timer=AccessTools.Field(worker.GetType(),"ticksToPickHit");
            timer.SetValue(worker,500);
            WorkOne();Elapse(12);WorkOne();
            Req((int)timer.GetValue(worker)==497,"pre-combat assistance");
            var hostile=Enemy("Mech_Scyther",Faction.OfMechanoids);
            Elapse(6);array.WorkTick(c);WorkOne();
            Req((int)timer.GetValue(worker)==496,"enemy did not stop work");
            hostile.Destroy();
            Elapse(6);array.WorkTick(c);WorkOne();Elapse(12);WorkOne();
            Req((int)timer.GetValue(worker)==493,"failed to resume");
            Req(!pawn.GetGizmos().OfType<Command>().Any(g=>g.defaultLabel=="御剑助工" ||
                g.defaultLabel?.Contains("剑影齐指")==true),"retired sword commands");
            pawn.apparel.Remove(gear);
            Req(!c.WearingCloudSwordArray && c.WorkArray==null,"removed");
            pawn.apparel.Wear(gear);
            Say("PASS combat pause/resume, no extra commands and unequip");
            primaryFrame.workDone=0;
            var dirt=Place<Filth>(D("Filth_Dirt"),96,98);
            dirt.thickness=5;
            Elapse(630);
            Find.CameraDriver.SetRootPosAndSize(new Vector3(93,0,96),5);
            Find.Selector.ClearSelection();
            Messages.Clear();
            RecordWork=File.Exists(Path.Combine(dir,"record-work.flag"));
        }
        static TerrainDef DryFloor()=>DefDatabase<TerrainDef>.GetNamed("Concrete");
        static bool RecordWork;
        static void WorkFrames()
        {
            frame++;
            Messages.Clear();
            if(frame<10)return;
            int i=(frame-10)/2;
            int scene=i/40;
            int f=i%40;
            if(scene==3){
                pawn.drafter.Drafted=true;
                SetWork(JobDefOf.Mine,ore);
                var timer=AccessTools.Field(worker.GetType(),"ticksToPickHit");
                timer.SetValue(worker,500);
                for(int n=0;n<6;n++){Elapse(6);array.WorkTick(c);WorkOne();}
                Req((int)timer.GetValue(worker)==494,"drafted assistance");
                Say("PASS draft stops work");
                Say("PASS WORK");done=true;Application.Quit();return;
            }
            if(frame%2==0){
                if(f==0){
                    if(scene==0)SetWork(JobDefOf.Mine,ore);
                    if(scene==1)SetWork(JobDefOf.FinishFrame,primaryFrame);
                    if(scene==2)SetWork(JobDefOf.CutPlant,crop);
                    pawn.rotationTracker.FaceTarget(worker.job.targetA);
                }
                Elapse(3);
                if(scene==1)primaryFrame.workDone=0;
                if(scene==0)AccessTools.Field(worker.GetType(),"ticksToPickHit").SetValue(worker,500);
                WorkOne();
                if(f%2==0)array.WorkTick(c);
            }else{
                if(RecordWork)ScreenshotTaker.TakeNonSteamShot("jade"+i.ToString("D3"));
                else if(f==(scene==0?5:12))ScreenshotTaker.TakeNonSteamShot(new[]{"work-mine","work-build","work-harvest"}[scene]);
            }
        }
    }
}
