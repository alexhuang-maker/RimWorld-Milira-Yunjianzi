#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed partial class ThingYunjianziSwordShadow
    {
        internal static bool SwordsBusy(Pawn wearer,int now)
        {
            if(Enemies(wearer,now).Count!=0)return true;
            foreach(Thing t in wearer.Map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Projectile_SwordShadow))
                if(t is ThingYunjianziSwordShadow blade && blade.owner==wearer && blade.shadowIndex<6 && blade.Away)return true;
            return false;
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        internal CompCloudSwordArray WorkArray
        {
            get
            {
                if(Pawn.apparel==null)return null;
                foreach(var item in Pawn.apparel.WornApparel)
                    if(item.def==YJZDefOf.YJZ_Apparel_CloudSwordArray)return item.TryGetComp<CompCloudSwordArray>();
                return null;
            }
        }
        internal bool HurtRecently(int now) => now-lastDamageTick<180;
    }

    internal enum SwordTask { None, Build, Dismantle, Repair, Reap, Mine, Craft, Clean, Snow }

    // Only the actual work step receives extra effort. Movement, waiting for
    // ingredients, product creation and completion checks all stay with the game.
    [HarmonyPatch(typeof(JobDriver),"SetupToils")]
    internal static class SwordWorkToils
    {
        private static readonly AccessTools.FieldRef<JobDriver_Repair,float> RepairWait =
            AccessTools.FieldRefAccess<JobDriver_Repair,float>("ticksToNextRepair");
        private static readonly AccessTools.FieldRef<JobDriver_ClearSnowAndSand,float> SnowProgress =
            AccessTools.FieldRefAccess<JobDriver_ClearSnowAndSand,float>("workDone");

        static SwordTask Kind(JobDriver driver) => driver switch {
            JobDriver_ConstructFinishFrame => SwordTask.Build,
            JobDriver_Deconstruct => SwordTask.Dismantle,
            JobDriver_Repair => SwordTask.Repair,
            JobDriver_PlantHarvest or JobDriver_PlantCut => SwordTask.Reap,
            JobDriver_Mine => SwordTask.Mine,
            JobDriver_DoBill => SwordTask.Craft,
            JobDriver_CleanFilth => SwordTask.Clean,
            JobDriver_ClearSnowAndSand => SwordTask.Snow,
            _ => SwordTask.None
        };

        static void Postfix(JobDriver __instance,List<Toil> ___toils)
        {
            var task=Kind(__instance);
            if(task==SwordTask.None)return;
            var c=__instance.pawn?.TryGetComp<CompYunjianziCultivation>();
            if(c?.IsYunjianzi!=true)return;
            foreach(var toil in ___toils)
            {
                if(task==SwordTask.Craft){
                    if(toil.debugName!=nameof(Toils_Recipe.DoRecipeWork))continue;
                }else if(task is SwordTask.Clean or SwordTask.Snow){
                    if(toil.defaultCompleteMode!=ToilCompleteMode.Never)continue;
                }else if(toil.activeSkill==null)continue;

                // Repair runs per fixed tick and clearing ignores the interval in 1.7.
                // Give those steps credit before vanilla's one and only completion.
                if(__instance is JobDriver_Repair repair && toil.tickAction!=null){
                    toil.AddPreTickAction(()=>{
                        if(Assisting())RepairWait(repair)-=repair.pawn.GetStatValue(StatDefOf.ConstructionSpeed)*1.7f;
                    });
                }else if(toil.tickIntervalAction!=null){
                    var work=toil.tickIntervalAction;
                    toil.tickIntervalAction=delta=>{
                        if(Assisting()){
                            if(__instance is JobDriver_ClearSnowAndSand snow)
                                SnowProgress(snow)+=snow.pawn.GetStatValue(StatDefOf.GeneralLaborSpeed);
                            else delta*=2;
                        }
                        work(delta);
                    };
                }
            }
            bool Assisting() => c.WorkArray?.Focus(c,__instance,task)==true;
        }
    }

    public sealed partial class CompCloudSwordArray
    {
        private int checkedAt=-100, checkedMap=-1;
        private bool clear;
        private readonly Sortie pair=new Sortie();
        private readonly Sortie[] cleaners={new Sortie(),new Sortie()};
        internal bool Sweeping(Thing t) => pair.target.Thing == t || cleaners[0].target.Thing == t || cleaners[1].target.Thing == t;
        private readonly Sortie helper=new Sortie();
        private int nextScan;

        // No new map things or invisible pawns. These transient assignments can
        // be rebuilt from the wearer's active job and the current map on load.
        private sealed class Sortie
        {
            internal LocalTargetInfo target;
            internal SwordTask task;
            internal int started, last;
            internal float effort;
            internal int flight;
            internal Vector3 workOffset;
            internal bool Assigned => task!=SwordTask.None;
            internal bool Landed(int now) => now-started>=flight;
            internal void Launch(Pawn p,LocalTargetInfo where,SwordTask kind,int now)
            {
                target=where; task=kind; started=last=now; effort=0;
                workOffset=SwordWorkArt.SurfaceOffset(where.Thing);
                flight=8+Mathf.CeilToInt(where.Cell.DistanceTo(p.Position)*1.8f);
            }
            internal void Reset(){target=LocalTargetInfo.Invalid;task=SwordTask.None;effort=0;}
        }

        public override void Notify_Unequipped(Pawn pawn)
        {
            Stop();
            base.Notify_Unequipped(pawn);
        }
        private void Stop()
        {
            Array.Clear(workBlades,0,workBlades.Length);
            pair.Reset();helper.Reset();
            foreach(var s in cleaners)s.Reset();
            checkedAt=-100;nextScan=0;
        }
        private bool CanHelp(CompYunjianziCultivation c,int now)
        {
            var p=c.Pawn;
            if(!p.Spawned || p.Faction!=Faction.OfPlayer || p.Drafted || p.Dead ||
                p.Downed || p.InMentalState || !p.Awake() || p.stances?.stunner?.Stunned==true ||
                c.HurtRecently(now) || p.mindState?.enemyTarget!=null || (parent as Apparel)?.Wearer!=p)return false;
            if(checkedMap!=p.Map.uniqueID || now<checkedAt || now-checkedAt>=6)
            {
                if(checkedMap!=p.Map.uniqueID || now<checkedAt)Stop();
                checkedMap=p.Map.uniqueID;checkedAt=now;
                clear=!ThingYunjianziSwordShadow.SwordsBusy(p,now);
            }
            return clear;
        }

        internal bool Focus(CompYunjianziCultivation c,JobDriver driver,SwordTask task)
        {
            var p=c.Pawn;
            int now=Find.TickManager.TicksGame;
            if(driver.ended || p.jobs.curDriver!=driver || !CanHelp(c,now))return false;
            var target=driver.job.targetA;
            if(!target.IsValid || !target.Cell.InBounds(p.Map) || !target.Cell.InHorDistOf(p.Position,10))return false;
            if(target.HasThing && (!target.Thing.Spawned || target.Thing.Map!=p.Map || target.Thing is Pawn))return false;
            if(task==SwordTask.Craft && (target.Thing is not Building_WorkTable ||
               driver.job.bill is not Bill_Production || driver.job.RecipeDef?.IsSurgery!=false))return false;
            if(pair.task!=task || pair.target!=target || now-pair.last>12)
                pair.Launch(p,target,task,now);
            pair.last=now;
            return pair.Landed(now);
        }

        private const int Step=6;
        internal void WorkTick(CompYunjianziCultivation c)
        {
            int now=Find.TickManager.TicksGame;
            var p=c.Pawn;
            if(!CanHelp(c,now)){Stop();return;}
            if(pair.Assigned && (now-pair.last>12 || p.CurJob==null || pair.target!=p.CurJob.targetA))pair.Reset();
            if(helper.Assigned && (pair.task!=helper.task || helper.target==pair.target))helper.Reset();
            bool sweep=!p.WorkTypeIsDisabled(WorkTypeDefOf.Cleaning);
            foreach(var s in cleaners)
                if(!sweep || (pair.Assigned && pair.target==s.target))s.Reset();else Advance(s,p,now);
            Advance(helper,p,now);
            if(now<nextScan)return;
            nextScan=now+60;
            if(sweep && p.Map.listerFilthInHomeArea.FilthInHomeArea.Count==0)sweep=false;
            if(sweep || pair.task is SwordTask.Build or SwordTask.Snow)Scan(p,now,sweep);
        }

        private void Scan(Pawn p,int now,bool sweep)
        {
            bool spare=!helper.Assigned && pair.task is SwordTask.Build or SwordTask.Snow;
            bool clean=sweep && (!cleaners[0].Assigned || !cleaners[1].Assigned);
            if(!spare && !clean)return;
            int n=GenRadial.NumCellsInRadius(10f);
            var map=p.Map;
            for(int i=0;i<n;i++)
            {
                IntVec3 cell=p.Position+GenRadial.RadialPattern[i];
                if(!cell.InBounds(map) || cell.Fogged(map))continue;
                if(spare && pair.task==SwordTask.Snow && cell!=pair.target.Cell && Valid(p,cell,SwordTask.Snow)){
                    helper.Launch(p,cell,SwordTask.Snow,now);
                    spare=false;
                }
                if((clean && map.areaManager.Home[cell]) || (spare && pair.task==SwordTask.Build)){
                    foreach(var thing in cell.GetThingList(map)){
                        if(clean && thing is Filth && thing!=cleaners[0].target.Thing && thing!=cleaners[1].target.Thing &&
                           thing!=pair.target.Thing && Valid(p,thing,SwordTask.Clean)){
                            var s=cleaners[0].Assigned?cleaners[1]:cleaners[0];
                            s.Launch(p,thing,SwordTask.Clean,now);
                            clean=!cleaners[0].Assigned || !cleaners[1].Assigned;
                        }
                        if(spare && pair.task==SwordTask.Build && thing is Frame && thing!=pair.target.Thing && Valid(p,thing,SwordTask.Build)){
                            helper.Launch(p,thing,SwordTask.Build,now);
                            spare=false;
                        }
                    }
                }
                if(!spare && !clean)break;
            }
        }

        private static bool Valid(Pawn p,LocalTargetInfo loc,SwordTask task)
        {
            Map map=p.Map;
            Thing thing=loc.Thing;
            if(thing!=null && (!thing.Spawned || thing.Map!=map || thing.IsForbidden(p) || thing.IsBurning()))return false;
            IntVec3 cell=loc.Cell;
            if(!cell.InBounds(map) || !cell.InHorDistOf(p.Position,10f) || cell.Fogged(map) || cell.IsForbidden(p))return false;
            if(task==SwordTask.Clean && (thing is not Filth f || !map.areaManager.Home[cell] || f.TicksSinceThickened<600))return false;
            if(task==SwordTask.Snow && (!map.areaManager.SnowOrSandClear[cell] ||
                (map.snowGrid.GetDepth(cell)<.2f && cell.GetSandDepth(map)<.2f)))return false;
            if(task==SwordTask.Build && (thing is not Frame frame || frame.Faction!=p.Faction ||
                !frame.IsCompleted() || frame.workDone>=frame.WorkToBuild*.8f))return false;
            if(map.reservationManager.IsReserved(loc) || !GenSight.LineOfSight(p.Position,cell,map,true) ||
                !p.CanReserveAndReach(loc,PathEndMode.Touch,Danger.Some))return false;
            return task!=SwordTask.Build || GenConstruct.CanConstruct(thing,p);
        }

        private static void Advance(Sortie s,Pawn p,int now)
        {
            if(!s.Assigned || !s.Landed(now))return;
            if(!Valid(p,s.target,s.task)){s.Reset();return;}
            var at=s.target.Cell;
            var map=p.Map;
            if(s.task==SwordTask.Build){
                var frame=(Frame)s.target.Thing;
                float amount=Step*.85f*p.GetStatValue(StatDefOf.ConstructionSpeed);
                if(frame.Stuff!=null)amount*=frame.Stuff.GetStatValueAbstract(StatDefOf.ConstructionSpeedFactor);
                frame.workDone=Mathf.Min(frame.WorkToBuild*.8f,frame.workDone+amount);
                if(frame.workDone>=frame.WorkToBuild*.8f)s.Reset();
            }else if(s.task==SwordTask.Snow){
                s.effort+=Step*p.GetStatValue(StatDefOf.GeneralLaborSpeed);
                if(s.effort<50f*(map.snowGrid.GetDepth(at)+at.GetSandDepth(map)))return;
                map.snowGrid.SetDepth(at,0f);map.sandGrid?.SetDepth(at,0f);
                s.Reset();
            }else{
                var f=(Filth)s.target.Thing;
                float cost=at.GetTerrain(map).GetStatValueAbstract(StatDefOf.CleaningTimeFactor);
                s.effort+=Step*.7f*p.GetStatValue(StatDefOf.CleaningSpeed)/(cost>0?cost:1f);
                if(s.effort<=f.def.filth.cleaningWorkToReduceThickness)return;
                f.ThinFilth();
                if(f.Destroyed)s.Reset();else s.effort=0;
            }
        }
    }
}
#endif
