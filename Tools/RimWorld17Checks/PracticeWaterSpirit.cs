using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static void CheckWaterBar()
        {
            var labels=pawn.GetGizmos().OfType<Command>().Select(g=>g.defaultLabel).ToList();
            Check(labels.Count(n=>n=="召唤水灵")==1 && labels.Contains("排浪") &&
                !labels.Contains("水灵起浪") && !labels.Contains("水灵爆发") && !labels.Contains("归潮") &&
                c.WaterCommands().OfType<Command>().Count()==2,
                "summoner retains wave and summon only, no manual spirit burst");
        }

        static void CheckPatrolSurge(WaterSpirit first,WaterSpirit second)
        {
            Move(first,Cell(10,-14));Move(second,Cell(-10,-14));
            first.Patrol();
            Check(first.Ready==0,"empty patrol spends no cooldown");
            var wall=Place<Building>("Wall",11,-14,ThingDefOf.Steel);
            var foe=ChipFoe(13,-14);
            first.Patrol();
            Check(first.Ready==0 && foe.Position==Cell(13,-14),"blocked target spends no cooldown");
            wall.Destroy();
            first.Patrol();
            int ready=first.Ready;
            Check(ready==Now+180 && second.Ready==0 && foe.Position==Cell(15,-14),
                "patrol automatically pushes at three cells and starts only its own three-second timer");
            At(Now+30);
            var fresh=ChipFoe(13,-14);
            first.Patrol();
            Move(foe,Cell(-13,-14));
            second.Patrol();
            Check(first.Ready==ready && fresh.Position==Cell(13,-14) && second.Ready==Now+180,
                "second spirit can surge while the first is cooling down");
            foe.DeSpawn();fresh.DeSpawn();
        }

        static void CheckWaterPatrolLoad()
        {
            CheckWaterBar();
            var spirits=map.mapPawns.AllPawnsSpawned.OfType<WaterSpirit>().Where(s=>s.owner==pawn).ToList();
            var first=spirits.Single(s=>s.slot==1);
            var second=spirits.Single(s=>s.slot==2);
            Check(second.Ready-first.Ready==30 && first.Ready>Now,"save retains staggered patrol timers");
            var foe=ChipFoe(13,-14);
            At(first.Ready-1);first.Patrol();
            Check(foe.Position==Cell(13,-14),"loading does not skip cooldown");
            At(first.Ready);first.Patrol();
            Check(foe.Position==Cell(15,-14) && first.Ready==Now+180,"surge resumes at cooldown expiry");
            first.Kill(null);
            Check(foe.Position==Cell(19,-14),"defeat automatically triggers the final tide during surge cooldown");
        }

        static void WaterSpiritAudit()
        {
            Setup();
            WardRealm(4);c.AddCultivation(c.Missing,false);c.Energy=c.EnergyMax;
            Perk(YunjianziSkills.Tread);Perk(YunjianziSkills.Wave);
            var jade=(Apparel)ThingMaker.MakeThing(Def("YJZ_Apparel_WaterJade"));
            pawn.apparel.Wear(jade,true);
            var summon=pawn.GetGizmos().OfType<Command_Action>().Single(g=>g.defaultLabel=="召唤水灵");
            Check(!summon.Disabled,"manual summon available before patrol");
            summon.action();
            var spirits=map.mapPawns.AllPawnsSpawned.OfType<WaterSpirit>().Where(s=>s.owner==pawn).OrderBy(s=>s.slot).ToList();
            CheckWaterBar();
            Hediff Ward(WaterSpirit s)=>s.health.hediffSet.GetFirstHediffOfDef(WaterDefs.YJZ_WaterWard);
            bool Protected(WaterSpirit s)=>Ward(s)?.Severity==48 && Ward(s).TryGetComp<HediffComp_Disappears>().ticksToDisappear==360;
            Check(spirits.Count==3 && spirits.All(s=>Protected(s) && s.until==Now+1440)
                && jade.GetComp<CompWaterJade>().ready==Now+2400,"three independent 48-point wards for 360 ticks, summon 1440, cooldown 2400");

            var gate=new GateWard();
            AccessTools.Method(typeof(GateWard),"Call").Invoke(gate,new object[]{"water",4,pawn,Cell(9,9),Now});
            Check(gate.summon is WaterSpirit w && w.gateWard && Protected(w) && w.until==Now+GateWard.Duration,
                "gate guardian keeps one 48-point ward and its original duration");
            void Hit(WaterSpirit s)=>s.TakeDamage(new DamageInfo(DamageDefOf.Bullet,12f,.25f));
            var first=spirits[0];
            float Injuries()=>first.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h=>h.Severity);
            float initial=Injuries();
            for(int i=1;i<=4;i++)
            {
                Hit(first);
                Check((Ward(first)?.Severity??0)==48-12*i && Injuries()==initial,
                    "ward absorbs hit "+i);
            }
            Hit(first);
            Check(!Standing(first) || Injuries()>initial,"after shield depletion damage reaches the body");
            Check(spirits.Skip(1).All(Protected),"damage does not drain other spirits' wards");

            // One burst per fresh pawn, no tick advance. Reset random hit locations for each comparison.
            var race=spirits[1].RaceProps;
            float scale=race.baseHealthScale;
            Check(scale==3,"water spirit health scale 3");
            int Burst(float bodyScale,bool ward,int seed)
            {
                WaterSpirit s=null;
                Rand.PushState(81245+seed);
                try
                {
                    race.baseHealthScale=bodyScale;
                    s=(WaterSpirit)PawnGenerator.GeneratePawn(WaterDefs.YJZ_WaterSpirit,Faction.OfPlayer);
                    GenSpawn.Spawn(s,Cell(15,15),map);
                    if(ward)WaterSurge.GiveWaterWard(s);
                    if(seed==0)Note($"scale={bodyScale} ward={ward} torso={s.RaceProps.body.corePart.def.GetMaxHealth(s)}");
                    Rand.PushState(97107+seed);
                    try
                    {
                        int hits=0;
                        while(Standing(s) && hits<100){Hit(s);hits++;}
                        if(Standing(s))throw new Exception("burst limit exceeded");
                        return hits;
                    }
                    finally{Rand.PopState();}
                }
                finally
                {
                    race.baseHealthScale=scale;
                    if(s!=null && !s.Destroyed)s.Destroy();
                    Rand.PopState();
                }
            }
            const int samples=40;
            double Mean(float factor,bool ward)=>Enumerable.Range(0,samples).Average(i=>Burst(factor,ward,i));
            double old=Mean(2,false),bare=Mean(scale,false),oldGate=Mean(2,true),guarded=Mean(scale,true);
            Note($"12 damage bullets, AP 0.25, {samples} seeds each, mean hits to down incl. final hit: old={old:F2} bare={bare:F2} oldGate={oldGate:F2} protected={guarded:F2}");
            Check(bare>old && guarded>oldGate && guarded>bare,"both variants withstand more hits");
            CheckPatrolSurge(spirits[1],spirits[2]);
            SummonShieldAudit(spirits,gate.summon);
        }
    }
}
