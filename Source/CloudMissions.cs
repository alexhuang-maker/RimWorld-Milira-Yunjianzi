using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace Yunjianzi
{
    internal enum CloudDuty { Gather, Preach, Explore }

    // Deep-save the original pawn in exactly one owner, outside the world pawn pool.
    // No world ticking, exit-map kidnapping logic, or automatic return timer.
    public sealed class CloudMission : IThingHolder, IExposable
    {
        internal ThingOwner<Pawn> holder;
        internal ThingDef target;
        internal CloudDuty duty;
        internal int home, due, trips, lastLetter;
        internal EnvoyReport opportunity;
        internal Pawn Member => holder.Count == 0 ? null : holder[0];
        public CloudMission() => holder = new ThingOwner<Pawn>(this,true);
        public IThingHolder ParentHolder => null;
        public ThingOwner GetDirectlyHeldThings() => holder;
        public void GetChildHolders(List<IThingHolder> children) =>
            ThingOwnerUtility.AppendThingHoldersFromThings(children,holder);

        public void ExposeData()
        {
            Scribe_Deep.Look(ref holder,"envoy",this);
            Scribe_Defs.Look(ref target,"product");
            Scribe_Values.Look(ref duty,"duty");
            Scribe_Values.Look(ref home,"homeMapId");
            Scribe_Values.Look(ref due,"nextShipment");
            Scribe_Values.Look(ref trips,"trips");
            Scribe_Values.Look(ref lastLetter,"lastCloudLetter");
            Scribe_Deep.Look(ref opportunity,"opportunity");
        }
    }

    internal static class CloudHarvest
    {
        private static List<ThingDef> minerals, crops;
        private static List<ThingDef> Products(IEnumerable<ThingDef> source) => source
            .Where(d => d?.category == ThingCategory.Item && !d.MadeFromStuff && d.stackLimit > 0)
            .Distinct().OrderBy(d => d.label).ToList();
        internal static List<ThingDef> Minerals => minerals ??= Products(
            ((GenStep_PreciousLump)GenStepDefOf.PreciousLump.genStep).mineables.Select(d => d.building?.mineableThing));
        internal static List<ThingDef> Crops => crops ??= Products(DefDatabase<ThingDef>.AllDefsListForReading
            .Where(d => d.plant is { Sowable:true, Harvestable:true }).Select(d => d.plant.harvestedThingDef));
        internal static bool Valid(ThingDef target) => Minerals.Contains(target) || Crops.Contains(target);
        internal static int Days(int realm) => Mathf.Clamp(8-realm,3,5);
        internal static int Cost(CloudDuty duty) => duty == CloudDuty.Explore ? 5 : 3;
        internal static string Name(CloudDuty duty) => duty switch {
            CloudDuty.Preach => "游方传道", CloudDuty.Explore => "探访遗迹", _ => "专心采集"
        };
        internal static string Details(CloudDuty duty) => duty switch {
            CloudDuty.Preach => "紫府 · 收成七成，各境基础香火 6 / 16 / 30",
            CloudDuty.Explore => "化神 · 收成七成，必得额外珍物",
            _ => "紫府 · 全额收成，按境界有机会得到珍物"
        };
        internal static int Level(Pawn p,SkillDef skill) =>
            p.skills?.GetSkill(skill) is { TotallyDisabled:false } record ? record.Level : -1;
        internal static int Incense(int realm,CloudDuty duty) => duty == CloudDuty.Preach
            ? (realm switch { 3=>6,4=>16,_=>30 }) : realm;
        internal static int Yield(Pawn p,ThingDef target,int realm,CloudDuty duty)
        {
            var skill = Minerals.Contains(target) ? SkillDefOf.Mining : SkillDefOf.Plants;
            float ability = 1f + Math.Max(0,Level(p,skill))*.025f;
            float budget = (180 + 90*(realm-3))*ability*(duty == CloudDuty.Gather ? 1f : .7f);
            return Mathf.Clamp(Mathf.RoundToInt(budget*1.15f/Mathf.Max(.5f,target.BaseMarketValue)),1,
                Math.Min(600,Math.Max(1,target.stackLimit)*12));
        }

        internal static bool Landing(int home, out Map map, out IntVec3 cell)
        {
            foreach (var candidate in Find.Maps.Where(m => m.IsPlayerHome && !m.IsPocketMap)
                .OrderByDescending(m => m.uniqueID == home))
            {
                // TradeDropSpot logs an error on a sealed ship. A missing safe
                // landing site is normal here and just postpones the shipment.
                var buildings = candidate.listerBuildings.allBuildingsColonist;
                var center = buildings.FirstOrDefault(b => b.def.IsOrbitalTradeBeacon && !b.Position.Roofed(candidate))?.Position
                    ?? buildings.FirstOrDefault(b => b.def == ListeningRoomDefs.YJZ_Decor_Crane)?.Position
                    ?? candidate.mapPawns.FreeColonistsSpawned.FirstOrDefault()?.Position ?? candidate.Center;
                if (DropCellFinder.TryFindDropSpotNear(center,candidate,out cell,false,false,70,
                    allowIndoors:false))
                {
                    map = candidate;
                    return true;
                }
            }
            map = null;
            cell = IntVec3.Invalid;
            return false;
        }

        internal static void Pack(ActiveTransporterInfo pod,ThingDef def,int count)
        {
            while (count > 0)
            {
                var item = ThingMaker.MakeThing(def);
                item.stackCount = Math.Min(count,def.stackLimit);
                count -= item.stackCount;
                pod.innerContainer.TryAdd(item,false);
            }
        }
    }

    public sealed partial class CloudFaith
    {
        internal string AwayBlock(Pawn p,Thing altar)
        {
            if (!Active) return "云间子暂不能主持道统";
            if (!Shrine(altar) || !altar.Map.IsPlayerHome) return "须在殖民地外派";
            if (!Colonist(p) || p.Map != altar.Map) return "须为本图成年自由殖民者";
            if (p == founder || p.TryGetComp<CompYunjianziCultivation>()?.IsYunjianzi == true) return "云间子主持道统";
            if (rescue?.State==QuestState.Ongoing && rescue.GetFirstPartOfType<QuestPart_CloudShelter>()?.maid==p)
                return "请先击退追兵";
            if (p == Teacher || ideo.GetRole(p) != null) return "请先卸任";
            if (!Devout(p)) return "须信奉本教且确信度达到 100%";
            if (p.Downed || p.InMentalState || p.Drafted || !p.Awake() || p.health.hediffSet.BleedRateTotal > 0)
                return "须清醒、未征召、无流血且行动自如";
            if (p.GetLord() != null || p.carryTracker?.CarriedThing != null)
                return "请先结束集体活动或放下搬运物";
            return null;
        }

        internal bool Dispatch(Pawn p,Thing altar,ThingDef target,CloudDuty duty)
        {
            if (AwayBlock(p,altar) != null || !CloudHarvest.Valid(target) || Realm < CloudHarvest.Cost(duty)) return false;
            var map = p.Map;
            var cell = p.Position;
            var m = new CloudMission { target=target, duty=duty, home=map.uniqueID,
                due=Now + TripDays(missions.Count)*GenDate.TicksPerDay };
            p.jobs.StopAll();
            p.DeSpawn();
            if (!m.holder.TryAdd(p,false))
            {
                GenSpawn.Spawn(p,cell,map);
                return false;
            }
            if (nextSummary == 0) RestartBatch();
            missions.Add(m);
            RefreshMembership();
            return true;
        }

        private void RefreshMembership()
        {
            Faction.OfPlayer.ideos.RecalculateIdeosBasedOnPlayerPawns();
            ideo?.RecacheColonistBelieverCount();
            Find.ColonistBar.MarkColonistsDirty();
        }

        internal bool Recall(CloudMission m,Thing altar,bool notify=true)
        {
            if (!Shrine(altar) || !altar.Map.IsPlayerHome || !missions.Contains(m)) return false;
            var map = altar.Map;
            var p = m.Member;
            if (p == null || !m.holder.TryDrop(p,altar.Position,map,ThingPlaceMode.Near,1,out _,
                nearPlaceValidator:c => c.Standable(map) && !c.Fogged(map) && !c.GetTerrain(map).exposesToVacuum &&
                    c.GetFirstPawn(map) == null && !c.ContainsStaticFire(map))) return false;
            missions.Remove(m);
            ReconcileKin();
            RefreshMembership();
            if (notify) Messages.Message($"{p.LabelShort}已应召归来。",p,MessageTypeDefOf.PositiveEvent,false);
            return true;
        }

        internal bool Change(CloudMission m,ThingDef target,CloudDuty duty)
        {
            if (!missions.Contains(m) || !Active || !CloudHarvest.Valid(target) || Realm < CloudHarvest.Cost(duty)) return false;
            if (m.target != target || m.duty != duty)
            {
                m.due = Now + TripDays(missions.IndexOf(m))*GenDate.TicksPerDay;
                m.target = target;
                m.duty = duty;
                ReconcileKin();
            }
            return true;
        }

        private static ThingDef Bonus(int realm)
        {
            var extras = new List<ThingDef>{ ThingDefOf.Jade,ThingDefOf.MedicineHerbal,ThingDefOf.ComponentIndustrial };
            if (realm >= 4) extras.AddRange(new[]{ThingDefOf.Gold,ThingDefOf.Plasteel,ThingDefOf.MedicineIndustrial});
            if (realm >= 5) extras.AddRange(new[]{ThingDefOf.ComponentSpacer,ThingDefOf.MedicineUltratech});
            return extras.RandomElement();
        }

        internal void Deliver(CloudMission m)
        {
            if (m.due > Now || !missions.Contains(m) || !Active || !CloudHarvest.Valid(m.target)) return;
            int realm = Realm;
            var duty = CloudHarvest.Cost(m.duty) <= realm ? m.duty : CloudDuty.Gather;
            int count = CloudHarvest.Yield(m.Member,m.target,realm,HarvestDuty(duty));
            // Tenths are shared across all people and trips, with no floating point drift.
            int credit = remainder + CloudHarvest.Incense(realm,duty)*12;
            int earned = credit / 10 + RoadBonus(m) + Spread(m);
            remainder = credit % 10;
            faith += earned;
            Record($"{m.Member.LabelShort} · {CloudHarvest.Name(duty)}",earned);
            QueueGoods(m.home,m.target,count);
            string cargo = $"{m.target.LabelCap} ×{count}";
            if (duty == CloudDuty.Explore || Rand.Chance(.25f+.2f*(realm-3)))
            {
                var reward = Bonus(realm);
                int extra = Math.Max(1,Mathf.RoundToInt(30*realm/reward.BaseMarketValue));
                QueueGoods(m.home,reward,extra);
                cargo += $"，另得{reward.label} ×{extra}";
            }
            m.trips++;
            m.due = Now + GenDate.TicksPerDay*TripDays(missions.IndexOf(m));
            m.opportunity = new EnvoyReport(m,duty);
            reports.Add(new CloudReport {
                name=m.opportunity.name, id=m.opportunity.id, home=m.home, incense=earned,
                detail=$"{m.opportunity.name} · {CloudHarvest.Name(duty)} 第 {m.trips} 趟 · 香火 +{earned} · {cargo}"
            });
        }
    }
}
