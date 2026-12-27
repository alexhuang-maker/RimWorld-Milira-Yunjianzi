using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        // Temporary skills (e.g. Great Wish) never change the gate's two slots.
        internal string GatePath(int slot) => slot>=0 && slot<DaoPathCapacity && selectedDaoPaths!=null &&
            slot<selectedDaoPaths.Count ? selectedDaoPaths[slot] : null;
    }

    public sealed partial class JadeCourtyards
    {
        internal CompYunjianziCultivation GateMaster()
        {
            bool Eligible(CompYunjianziCultivation c) => c?.HasOpenedBoundScroll==true &&
                c.Pawn is { Dead:false, Destroyed:false } && c.Pawn.Faction==Faction.OfPlayer;
            // The protagonist remains the source of the learned paths while away from home.
            var main=GameComponent_YunjianziPursuit.Instance?.target?.TryGetComp<CompYunjianziCultivation>();
            if(Eligible(main))return main;
            CompYunjianziCultivation best=null;
            foreach(var c in map.GetComponent<HolyMap>().casters)
                if(Eligible(c) && c.Pawn.Map==map && (best==null || c.Pawn.thingIDNumber<best.Pawn.thingIDNumber))best=c;
            return best;
        }

        internal float WardReserve()=>WardReserve(out _);
        internal float WardReserve(out int capacity)
        {
            float total=0;
            capacity=0;
            foreach(var pool in nodes)
                if(pool.live && pool.upstream!=null)
                {
                    total+=pool.reserve;
                    capacity+=CompJadeSpring.ReserveMax;
                }
            return total;
        }

        // First check the full sum. A ward may combine partial stores, never debit a failed cast.
        internal void PayWard()
        {
            float left=GateWard.Cost;
            while(left>0)
            {
                CompJadeSpring fullest=null;
                foreach(var pool in nodes)
                    if(pool.live && pool.upstream!=null && pool.reserve>0 &&
                        (fullest==null || pool.reserve>fullest.reserve ||
                        (pool.reserve==fullest.reserve && pool.parent.thingIDNumber<fullest.parent.thingIDNumber)))
                        fullest=pool;
                if(fullest==null)break;
                float draw=Mathf.Min(left,fullest.reserve);
                fullest.reserve-=draw;
                left-=draw;
            }
        }

        internal bool Intruder(Pawn p) => p!=null && p.Spawned && p.Map==map && !p.Dead && !p.Downed &&
            p.Faction!=Faction.OfPlayer && !p.IsPrisoner && GenHostility.IsActiveThreatToPlayer(p);

        // One snapshot for both seats, rebuilt only when at least one intruder is eligible.
        // The gate's direct area and each connected pool are distinct courtyards.
        private readonly Dictionary<CompJadeSpring, (int urgent, int low)> wardAlerts = new();
        private bool alertsReady;

        internal static int WardDanger(Pawn p)
        {
            if (p.Downed) return 2;
            static int Rank(float current, float max) =>
                current <= 0f ? 2 : current <= max * .3f ? 1 : 0;

            var owner = p.TryGetComp<CompYunjianziCultivation>();
            if (owner?.ShieldMax is float capacity && capacity > 0f)
                return Rank(owner.Shield, capacity);
            var mech = p.TryGetComp<CompYunjianziShenji>();
            if (mech?.ShieldMax is float limit && limit > 0f)
                return mech.ShieldBrokenTicksRemaining > 0 ? 2 : Rank(mech.ShieldEnergy, limit);
            var shield = WaterSurge.PersonalShield(p);
            if (shield != null && shield.ShieldState != ShieldState.Disabled)
            {
                float max = shield.parent.GetStatValue(StatDefOf.EnergyShieldEnergyMax);
                if (max > 0f) return shield.ShieldState == ShieldState.Resetting ? 2 : Rank(shield.Energy, max);
            }
            return p.health.summaryHealth.SummaryHealthPercent <= .3f ? 1 : 0;
        }

        internal (int urgent, int low) AlertAt(IntVec3 cell)
        {
            if (!alertsReady)
            {
                alertsReady = true;
                wardAlerts.Clear();
                foreach (var p in map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer))
                {
                    if (p.Dead || p.IsPrisoner || p is WaterSpirit or MingshengGuardian or SuimingEcho ||
                        p.TryGetComp<CompThunderBeast>() != null) continue;
                    var link = AtCurrentRoutes(p.Position);
                    if (link.gate == null) continue;
                    int danger = WardDanger(p);
                    if (danger == 0) continue;
                    wardAlerts.TryGetValue(link.Source, out var count);
                    if (danger == 2) count.urgent++;
                    else count.low++;
                    wardAlerts[link.Source] = count;
                }
            }
            if (wardAlerts.Count == 0) return default;
            var court = AtCurrentRoutes(cell);
            return court.gate != null && wardAlerts.TryGetValue(court.Source, out var alert) ? alert : default;
        }

        internal void TickGateWards(int now)
        {
            var gate=Primary;
            if(gate==null)return;
            RefreshRoutes();
            foreach(var station in nodes)
                if(station.IsGate && !station.live)station.DismissWards();
            if(!gate.live)return;
            var master=GateMaster();
            alertsReady=false;
            for(int i=0;i<2;i++)gate.Ward(i).Tick(this,gate,master,i,now);
        }
    }

    public sealed partial class CompJadeSpring
    {
        private GateWard firstWard,secondWard;
        internal GateWard Ward(int slot) => slot==0 ? (firstWard??=new GateWard()) : (secondWard??=new GateWard());
        private void ExposeGateWards()
        {
            Scribe_Deep.Look(ref firstWard,"yjzFirstGateWard");
            Scribe_Deep.Look(ref secondWard,"yjzSecondGateWard");
        }
        internal void DismissWards()
        {
            firstWard?.Dismiss();
            secondWard?.Dismiss();
        }

        internal string WardReadout()
        {
            if(!Online)return "";
            var courts=parent.Map.GetComponent<JadeCourtyards>();
            courts.RefreshRoutes();
            var c=courts.GateMaster();
            float stored=courts.WardReserve(out int capacity);
            string State(int i)
            {
                var path=c?.GatePath(i);
                return path==null ? "未择道" : GateWard.Title(path)+" "+Ward(i).State(stored);
            }
            string balance=capacity>0?$"池灵 {stored:0.#} / {capacity}":"未接通聚元池";
            return $"全图护院 · {balance}  |  {State(0)}  ·  {State(1)}\n";
        }

        internal string WardDetails()
        {
            var c=parent.Map.GetComponent<JadeCourtyards>().GateMaster();
            var text=WardReadout()+$"同图迎敌，不受距离、房门、墙壁或屋顶限制。每席自动抽取 {GateWard.Cost} 点池灵，最多守院 {GateWard.Duration/60} 秒，从发动起冷却 {GateWard.Interval/60} 秒。";
            text+="\n守灯常驻。优先支援遇敌的接通院落，先看破盾或倒地人数，再看余盾不超过三成的人数。无盾者按健康判断。同等险情就近迎敌。";
            for(int i=0;i<2;i++)
                if(c?.GatePath(i) is string path)
                    text+="\n\n"+YunjianziSkills.DaoName(path)+" · "+GateWard.Title(path)+"\n"+GateWard.Tip(path);
            return text;
        }
    }
}
