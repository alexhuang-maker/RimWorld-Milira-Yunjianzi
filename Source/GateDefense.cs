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

        internal void TickGateWards(int now)
        {
            var gate=Primary;
            if(gate==null)return;
            RefreshRoutes();
            foreach(var station in nodes)
                if(station.IsGate && !station.live)station.DismissWards();
            if(!gate.live)return;
            var master=GateMaster();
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
            for(int i=0;i<2;i++)
                if(c?.GatePath(i) is string path)
                    text+="\n\n"+YunjianziSkills.DaoName(path)+" · "+GateWard.Title(path)+"\n"+GateWard.Tip(path);
            return text;
        }
    }
}
