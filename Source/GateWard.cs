using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    // One paid activation per seat. Both the next cast and the in-progress cast
    // belong to the building, not the pawn, the selected path, or a single pool.
    public sealed class GateWard : IExposable
    {
        internal const int Cost=100,Duration=18*60,Interval=30*60;
        internal int until,ready;
        internal Pawn summon;
        private string path;
        private int nextPulse;
        private IntVec3 fire=IntVec3.Invalid;
        private readonly List<Pawn> victims=new List<Pawn>();

        public void ExposeData()
        {
            Scribe_Values.Look(ref path,"path");
            Scribe_Values.Look(ref until,"until");
            Scribe_Values.Look(ref ready,"ready");
            Scribe_Values.Look(ref nextPulse,"pulse");
            Scribe_Values.Look(ref fire,"fire",IntVec3.Invalid);
            Scribe_References.Look(ref summon,"guardian");
        }

        internal static string Title(string p)=>p switch
        {
            "thunder"=>"雷灵引霆","water"=>"潮灵护院","holy"=>"圣卫临庭",
            "fire"=>"地火封关","wind"=>"巽风追袭",_=>"未择道"
        };
        internal static string Tip(string p)=>p switch
        {
            "thunder"=>"唤一只随境界成长的雷灵近战，每三秒降雷，电击落点附近的敌人并干扰机械。与法宝雷灵共用同图上限。",
            "water"=>"唤强化水元素，出场披上 48 点水衣，每秒发射水弹，近敌时自动掀起五格浪潮。涟漪为友方提供同舟，破灭时爆发归潮。",
            "holy"=>"唤持盾圣光护卫，前三秒减伤 60%，近战迎敌，每三秒降下圣光，给身边的己方和自己张开护盾。",
            "fire"=>"每三秒在敌人脚下唤一片地火，喷发后每半秒灼伤留在火中的敌人。遇水和墙壁止，不引燃家园。",
            _=>"每两秒放出风刃，减慢目标移动和瞄准，并折向附近另一名敌人。"
        };
        internal string State(float reserve)
        {
            int now=HolyLight.Now;
            return until>now?$"守 {Mathf.CeilToInt((until-now)/60f)}秒":
                ready>now?$"冷却 {Mathf.CeilToInt((ready-now)/60f)}秒":reserve<Cost?"缺灵":"待命";
        }
        internal void Dismiss()
        {
            if(summon!=null && !summon.Destroyed && !summon.Dead)summon.Destroy();
            summon=null;
            path=null;
            until=nextPulse=0;
            fire=IntVec3.Invalid;
        }

        internal void Tick(JadeCourtyards courts,CompJadeSpring gate,CompYunjianziCultivation master,int slot,int now)
        {
            string selected=master?.GatePath(slot);
            if(path!=null && (path!=selected || now>=until ||
               (NeedsGuardian(path) && (summon?.Spawned!=true || summon.Map!=gate.parent.Map ||
                 summon.Dead || summon.Downed || summon.Faction!=Faction.OfPlayer))))Dismiss();
            if(selected==null || (path==null && (now<ready || courts.WardReserve()<Cost)))return;
            var target=FindIntruder(courts,gate,selected,out var station);
            if(target==null)
            {
                if(summon!=null)Hold();
                return;
            }
            if(path==null)
            {
                if(NeedsGuardian(selected) && !Call(selected,master.Realm,target,station,now))return;
                courts.PayWard();
                path=selected;
                until=now+Duration;
                ready=now+Interval;
                nextPulse=now;
                FleckMaker.Static(gate.location,gate.parent.Map,FleckDefOf.PsycastAreaEffect,1.7f);
            }
            if(summon!=null)
            {
                if(summon.stances.stunner.Stunned)return;
                if(station.IsValid)
                {
                    Hold();
                    summon.Position=station;
                    summon.Notify_Teleported();
                    FleckMaker.Static(station,summon.Map,FleckDefOf.PsycastAreaEffect,1.55f);
                }
                if(summon is WaterSpirit water)
                {
                    Hold();
                    water.GuardTide(target);
                    return;
                }
                if(summon.CurJobDef!=JobDefOf.AttackMelee || summon.CurJob?.targetA.Thing!=target)
                    MingshengGuardian.Pursue(summon,target);
            }
            if(now<nextPulse && path!="fire")return;
            switch(path)
            {
                case "fire": Erupt(courts,gate.parent,target,now);break;
                case "thunder": Thunder(courts,target,master.Realm);nextPulse=now+180;break;
                case "holy": Bless(target);nextPulse=now+180;break;
                case "wind": Gale(courts,gate.parent,target);nextPulse=now+120;break;
            }
        }

        private static bool NeedsGuardian(string p)=>p is "thunder" or "water" or "holy";
        // A connected pool funds the ward. It is never a range or sight requirement.
        // Prioritize invaded courtyards. Unconnected or distant threats stay eligible.
        private Pawn FindIntruder(JadeCourtyards courts,CompJadeSpring gate,string selected,out IntVec3 station)
        {
            var map=gate.parent.Map;
            Pawn best=null;
            (int urgent, int low) priority=default;
            int distance=int.MaxValue;
            station=IntVec3.Invalid;
            foreach(var entry in map.attackTargetsCache.TargetsHostileToColony)
            {
                if(entry.Thing is not Pawn p || !courts.Intruder(p) ||
                    (selected=="fire" && p.Position.GetTerrain(map).extinguishesFire))continue;
                var alert=courts.AlertAt(p.Position);
                int order=alert.CompareTo(priority);
                int d=gate.location.DistanceToSquared(p.Position);
                if(best!=null && (order<0 || order==0 &&
                    (d>distance || d==distance && p.thingIDNumber>=best.thingIDNumber)))continue;
                var arrival=IntVec3.Invalid;
                if(NeedsGuardian(selected) && (summon==null || !summon.Position.InHorDistOf(p.Position,10f) ||
                    !GenSight.LineOfSight(summon.Position,p.Position,map,true)))
                {
                    // An obstructed landing must not prevent us from defending the rest of the map.
                    arrival=Station(p,gate.location);
                    if(!arrival.IsValid)continue;
                }
                station=arrival;
                best=p;
                priority=alert;
                distance=d;
            }
            return best;
        }

        private static IntVec3 Station(Pawn target,IntVec3 gate)
        {
            var map=target.Map;
            var best=IntVec3.Invalid;
            int near=int.MaxValue;
            foreach(var p in GenRadial.RadialCellsAround(target.Position,2.9f,false))
            {
                int dist=gate.DistanceToSquared(p);
                if(dist>=near || !p.InBounds(map) || p.Fogged(map) || !p.Standable(map) ||
                    p.GetFirstPawn(map)!=null || !GenSight.LineOfSight(p,target.Position,map,true))continue;
                best=p;near=dist;
            }
            return best;
        }
        private bool Call(string selected,int realm,Pawn target,IntVec3 cell,int now)
        {
            var map=target.Map;
            if(selected=="thunder" && ThunderBeastLimit.Enforce(map)>=ThunderBeastLimit.MaximumPerMap)return false;
            var kind=selected switch { "water"=>WaterDefs.YJZ_WaterSpirit,"holy"=>HolyDefs.YJZ_HolyGuard,_=>ThunderBeastTier.ForRealm(realm) };
            var pawn=PawnGenerator.GeneratePawn(kind,Faction.OfPlayer);
            if(pawn is WaterSpirit water){water.gateWard=true;water.until=now+Duration;}
            else if(pawn is MingshengGuardian guardian){guardian.gateWard=true;guardian.End=now+Duration;}
            else
            {
                var beast=pawn.GetComp<CompThunderBeast>();
                beast.gateWard=true;
                beast.Initialize();
            }
            GenSpawn.Spawn(pawn,cell,map);
            if(!pawn.Spawned)return false;
            summon=pawn;
            if(pawn is WaterSpirit)
            {
                WaterSurge.GiveWaterWard(pawn);
                map.GetComponent<WaterMap>().CrestAt(cell,2,1);
            }
            else if(pawn is MingshengGuardian)HolyLight.Show(map,pawn.DrawPos,HolyDefs.YJZ_HolyVeil,1.8f);
            else map.GetComponent<ElementMotion>().Play(SpellShape.Fulgur,pawn.DrawPos,3.25f,3.25f,36);
            return true;
        }
        private void Hold()
        {
            var job=summon is WaterSpirit ? WaterDefs.YJZ_WaterPatrol :
                summon is MingshengGuardian ? HolyDefs.YJZ_HolyWatch : JobDefOf.Wait;
            if(summon.CurJobDef==job)return;
            var hold=JobMaker.MakeJob(job);
            if(job==JobDefOf.Wait)hold.expiryInterval=90;
            summon.jobs.StartJob(hold,JobCondition.InterruptForced);
        }

        // Snapshot before applying damage. Death can remove a pawn from the map mid-pulse.
        private void Nearby(JadeCourtyards courts,Map map,IntVec3 center,float range)
        {
            victims.Clear();
            foreach(var p in map.mapPawns.AllPawnsSpawned)
                if(p.Position.InHorDistOf(center,range) && courts.Intruder(p) &&
                    GenSight.LineOfSight(center,p.Position,map,true))victims.Add(p);
        }
        private void Thunder(JadeCourtyards courts,Pawn enemy,int realm)
        {
            var map=enemy.Map;
            var at=enemy.Position;
            // Use the bolt visual with no delayed explosion to avoid hitting new arrivals or props.
            YunjianziPurpleLightning.Strike(at,map,1f,summon,damage:0,realm:realm);
            Nearby(courts,map,at,2.5f);
            foreach(var p in victims)
            {
                YunjianziEmp.Apply(p,summon,10);
                if(p.Spawned && !p.Dead && !p.Downed)
                    p.TakeDamage(new DamageInfo(YJZDefOf.YJZ_ShenxiaoLightning,YunjianziStrength.Damage(14+realm*2),.6f,-1,summon));
            }
            victims.Clear();
        }

        private void Erupt(JadeCourtyards courts,Thing gate,Pawn enemy,int now)
        {
            var map=gate.Map;
            bool burst=now>=nextPulse || !fire.InBounds(map);
            if(burst){fire=enemy.Position;nextPulse=now+180;}
            var fx=map.GetComponent<SuimingEffects>();
            if(burst)
            {
                fx.Finish(fire.ToVector3Shifted(),FireFinish.Meteor);
                foreach(var d in GenAdj.AdjacentCells)
                {
                    var q=fire+d;
                    if(q.InBounds(map) && q.Walkable(map) && !q.GetTerrain(map).extinguishesFire &&
                        GenSight.LineOfSight(fire,q,map,true))fx.Finish(q.ToVector3Shifted(),FireFinish.Coal);
                }
            }
            else fx.Finish(fire.ToVector3Shifted(),FireFinish.Coal);
            Nearby(courts,map,fire,1.5f);
            foreach(var p in victims)
                if(courts.Intruder(p) && !p.Position.GetTerrain(map).extinguishesFire)
                    p.TakeDamage(new DamageInfo(SuimingDefs.YJZ_SuimingSpell,YunjianziStrength.Damage(burst?18:4),0,-1,gate));
            victims.Clear();
        }

        private void Bless(Pawn enemy)
        {
            var map=summon.Map;
            foreach(var ally in map.mapPawns.AllPawnsSpawned)
                if(ally.Faction==Faction.OfPlayer && !ally.Dead && !ally.Downed && ally.Position.InHorDistOf(summon.Position,4.5f) &&
                    GenSight.LineOfSight(summon.Position,ally.Position,map,true) && !ally.health.hediffSet.HasHediff(HolyDefs.YJZ_HolyWard))
                    map.GetComponent<HolyMap>().WatchWard(HolyLight.SetTimed(ally,HolyDefs.YJZ_HolyWard,18,210));
            HolyLight.Strike(enemy,summon,16);
        }

        private void Gale(JadeCourtyards courts,Thing source,Pawn enemy)
        {
            var map=enemy.Map;
            var at=enemy.Position;
            var fx=map.GetComponent<WindMap>();
            // Start the visible gust near its victim even when the gate is across the map.
            fx.Carry(Vector3.MoveTowards(enemy.DrawPos,source.DrawPos,7f),enemy.DrawPos);
            Nearby(courts,map,at,5);
            if(!enemy.health.hediffSet.HasHediff(WindDefs.YJZ_WindBind))
                HolyLight.SetTimed(enemy,WindDefs.YJZ_WindBind,1,150);
            enemy.TakeDamage(new DamageInfo(WindDefs.YJZ_WindCut,YunjianziStrength.Damage(19),.65f,-1,source));
            foreach(var p in victims)
                if(p!=enemy && courts.Intruder(p))
                {
                    fx.Carry(at.ToVector3Shifted(),p.DrawPos);
                    p.TakeDamage(new DamageInfo(WindDefs.YJZ_WindCut,YunjianziStrength.Damage(10),.5f,-1,source));
                    break;
                }
            victims.Clear();
        }
    }
}
