using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    // Vanilla still decides when a pawn is free to work. Only move this conditional
    // scan within normal work, and only if the pawn already has Hauling enabled.
    public sealed class WorkGiver_PriorityAlchemy : WorkGiver_FuelAlchemy { }

    [HarmonyPatch(typeof(Pawn_WorkSettings),"CacheWorkGiversInOrder")]
    internal static class PriorityAlchemyWork
    {
        private static void Postfix(List<WorkGiver> ___workGiversInOrderNormal)
        {
            var list=___workGiversInOrderNormal;
            int index=list.FindIndex(g=>g is WorkGiver_PriorityAlchemy);
            if (index<=0) return;
            int first=0;
            while (first<index && (list[first].def.emergency ||
                list[first].def.workType==WorkTypeDefOf.Firefighter || list[first].def.workType==WorkTypeDefOf.Doctor)) first++;
            if (first==index) return;
            var giver=list[index];
            list.RemoveAt(index);
            list.Insert(first,giver);
        }
    }

    public sealed partial class Building_AlchemyFurnace
    {
        internal bool Urgent => Offering!=null || (autoFeed && stoke && fireTicks<6*GenDate.TicksPerHour &&
            ActiveBill?.State==FormingState.Forming && !ActiveBill.suspended && CanWork());

        private bool MayCollectMarked(Corpse body) => takeForbiddenEnemies &&
            body.InnerPawn?.Faction?.HostileTo(Faction.OfPlayer)==true;

        internal bool CanFetch(Corpse body,Pawn worker,bool automatic)
        {
            if (body==null || !body.Spawned || body.Map!=Map || body.Position.Fogged(Map) ||
                body.IsBurning() || body.Position.IsForbidden(worker)) return false;
            // The opt-in only covers the original mark on hostile remains. Never
            // clear map-wide prohibitions or change the pawn's allowed area.
            return body.IsForbidden(Faction.OfPlayer)
                ? automatic && MayCollectMarked(body)
                : !body.IsForbidden(worker);
        }

        internal Pawn Carrier
        {
            get
            {
                if (Spawned)
                    foreach (var p in Map.mapPawns.AllPawnsSpawned)
                        if (p.CurJob?.def.driverClass==typeof(JobDriver_FuelAlchemy) && p.CurJob.targetB.Thing==this)
                            return p;
                return null;
            }
        }

        // Don't make every worker run a path search when all corpses are off limits.
        internal bool HasCandidate()
        {
            foreach (var item in Map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse))
            {
                if (item is not Corpse body || !body.Spawned || body.Position.Fogged(Map) ||
                    body.IsBurning() || Map.reservationManager.IsReserved(body) ||
                    (body.IsForbidden(Faction.OfPlayer) && !MayCollectMarked(body))) continue;
                if (Accepts(body,true)) return true;
            }
            return false;
        }

        internal string FeedStatus()
        {
            var carrier=Carrier;
            if (carrier!=null) return "添火中 · "+carrier.LabelShortCap+"正在搬运";
            if (fireTicks>=FireCapacity) return "添火 · 丹火已满";
            if (Offering!=null) return "优先添火 · 已指定"+Offering.LabelShortCap;
            if (!autoFeed) return "自动添火 · 已关闭";
            if (!stoke) return "自动添火 · 封火暂停";
            if (!NeedsFuel || this.IsForbidden(Faction.OfPlayer)) return "自动添火 · 丹炉不可用";
            bool marked=false,manual=false,dry=false,oversize=false,busy=false;
            foreach (var item in Map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse))
            {
                if (item is not Corpse body || !body.Spawned || body.Position.Fogged(Map) || body.IsBurning()) continue;
                if (body.Bugged || !FuelFilter.Allows(body)) continue;
                int value=FuelValue(body,out var reason);
                if (value<=0) { dry|=reason==DryRemains; continue; }
                if (!AutoFaction(body.InnerPawn))
                {
                    if (!body.IsForbidden(Faction.OfPlayer) && !Map.reservationManager.IsReserved(body)) manual=true;
                    continue;
                }
                if (value>FireCapacity-fireTicks) { oversize=true; continue; }
                if (body.IsForbidden(Faction.OfPlayer) && !MayCollectMarked(body)) { marked=true; continue; }
                if (Map.reservationManager.IsReserved(body)) { busy=true; continue; }
                return Urgent ? "优先添火 · 等待搬运" : "自动备火 · 等待搬运";
            }
            if (busy) return "自动添火 · 尸体已被占用";
            if (oversize) return "自动添火 · 等待炉中腾出余量";
            if (marked) return "自动添火 · 可用尸体已被禁用";
            if (manual) return "自动添火 · 非敌对遗体需手动指定";
            if (dry) return "自动添火 · 暂无可用尸体，白骨无法添火";
            return "自动添火 · 等待符合筛选的尸体";
        }

        private static bool AutoFaction(Pawn p) => p!=null &&
            (p.Faction==null ? !p.RaceProps.Humanlike : p.Faction.HostileTo(Faction.OfPlayer));

        private bool IsAutoFuel(Corpse body) =>
            !body.Bugged && FuelFilter.Allows(body) && AutoFaction(body.InnerPawn);

        private bool AvailableNow(Pawn p)
        {
            if (p.Faction!=Faction.OfPlayer || p.Dead || p.Downed || p.Drafted || p.InMentalState || !p.Awake() ||
                p.jobs==null || p.carryTracker?.CarriedThing!=null || p.CurJob?.playerForced==true ||
                p.jobs.jobQueue.Count>0 || p.workSettings?.WorkIsActive(WorkTypeDefOf.Hauling)!=true ||
                p.WorkTypeIsDisabled(WorkTypeDefOf.Hauling) || !p.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation) ||
                !p.jobs.IsCurrentJobPlayerInterruptible()) return false;
            if (!p.IsColonistPlayerControlled && !(p.IsColonyMech && p.GetMechWorkMode()==MechWorkModeDefOf.Work)) return false;
            if (p.CurJob==null || p.mindState.IsIdle || p.CurJobDef.isIdle) return true;
            var work=p.CurJob.workGiverDef;
            return work!=null && !work.emergency && work.workType!=WorkTypeDefOf.Firefighter &&
                work.workType!=WorkTypeDefOf.Doctor && work.workType!=WorkTypeDefOf.Warden;
        }

        // Explicit command only. Routine refilling never interrupts a running task.
        internal bool DispatchNow()
        {
            if (!NeedsFuel || Carrier!=null) return false;
            var scanner=(WorkGiver_FuelAlchemy)DefDatabase<WorkGiverDef>.GetNamed("YJZ_HaulAlchemyFuel").Worker;
            foreach (var p in Map.mapPawns.AllPawnsSpawned.Where(AvailableNow)
                .OrderBy(p=>p.CurJob==null || p.mindState.IsIdle || p.CurJobDef.isIdle ? 0 : 1)
                .ThenBy(p=>p.Position.DistanceToSquared(InteractionCell)))
            {
                var job=scanner.JobOnThing(p,this);
                if (job==null) continue;
                job.workGiverDef=scanner.def;
                if (p.jobs.TryTakeOrderedJob(job)) return true;
            }
            string explanation=Offering!=null || HasCandidate() ? "。未找到能立即往返的搬运者。" : "。";
            Messages.Message(FeedStatus()+explanation,this,MessageTypeDefOf.RejectInput,false);
            return false;
        }
    }
}
