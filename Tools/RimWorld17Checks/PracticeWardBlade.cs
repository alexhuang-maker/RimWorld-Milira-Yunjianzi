using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        // -YJZPracticeAudit -YJZWardAndBlade in a disposable save folder.
        static void WardAndBlade()
        {
            var net = map.GetComponent<JadeCourtyards>();
            foreach (var p in map.mapPawns.AllPawnsSpawned.Where(net.Intruder).ToList()) p.DeSpawn();
            WardRealm(4);
            c.AddCultivation(c.Missing, false);
            Perk(YunjianziSkills.SummonZhuxie);
            Perk(YunjianziSkills.SwordWard);
            Perk(YunjianziSkills.ShenjiSummon);
            Perk(YunjianziSkills.ShenjiShield);
            pawn.equipment.DestroyAllEquipment();
            pawn.equipment.AddEquipment(ShareGear("YJZ_Weapon_Zhuxie"));
            c.Shield = 500f;
            var injury = pawn.health.AddHediff(HediffDefOf.Cut,pawn.RaceProps.body.corePart);
            injury.Severity = 5;
            float Strike(Thing victim, float amount, bool sword=true)
            {
                var hit = new DamageInfo(DamageDefOf.Cut,amount,4f,-1,pawn,
                    (victim as Pawn)?.RaceProps.body.corePart, sword ? YJZDefOf.YJZ_Weapon_Zhuxie : null);
                hit.SetIgnoreArmor(true);
                return victim.TakeDamage(hit).totalDamageDealt;
            }
            var victim = WardAttacker(1,6);
            Check(Strike(victim,8)>0 && c.Shield==500,"unlearned sword grants no ward");
            Perk(YunjianziSkills.SwordHealing);
            float start=c.Shield;
            float actual=Strike(victim,12);
            Check(actual>0 && Math.Abs(c.Shield-start-actual)<.001f && injury.Severity==5,
                $"melee actual={actual} ward={c.Shield-start}, wound unchanged");
            start=c.Shield;
            Strike(victim,2,false);
            Strike(victim,0);
            Strike(Place<Building>("Wall",2,8,ThingDefOf.Steel),5);
            Check(c.Shield==start,"untagged secondary, zero and building excluded");
            if (victim.Spawned) victim.DeSpawn();
            victim=WardAttacker(2,6);
            actual=Strike(victim,10000);
            Check(victim.Dead && actual>0 && actual<10000 && Math.Abs(c.Shield-start-actual)<.001f,
                $"lethal hit only credits actual={actual}, ward={c.Shield-start}");
            victim=WardAttacker(3,6);
            c.Shield=c.ShieldMax-1;
            Strike(victim,10);
            Check(c.Shield==c.ShieldMax,"ward capped");
            c.Shield=0;
            c.OnShadowProjectileHit(victim,0);
            Check(c.Shield>0,"ordinary sword shadow can recover empty ward");
            var echo=(SuimingEcho)PawnGenerator.GeneratePawn(SuimingDefs.YJZ_SuimingEcho,Faction.OfPlayer);
            echo.Source=pawn;
            GenSpawn.Spawn(echo,Cell(4,6),map);
            start=c.Shield;
            echo.Strike(victim,false);
            Check(c.Shield>start && c.Shield-start<=c.SwordDamage+1,"echo returns sword damage to owner once");
            if(victim.Spawned)victim.DeSpawn();
            echo.DeSpawn();
            var guard=mech.TryGetComp<CompYunjianziShenji>();
            var field=AccessTools.Field(typeof(CompYunjianziShenji),"shield");
            field.SetValue(guard,guard.ShieldMax);
            Check(guard.ShieldMax>0 && JadeCourtyards.WardDanger(mech)==0,"full shield mech safe");
            var gate=SetNode(WardGateId,-15,-12);
            var pool=SetNode(WardPoolId,4,-12);
            var remote=SetNode(WardPoolId,24,-12);
            var solo=SetNode(WardPoolId,22,20);
            Move(pawn,Cell(23,-9));
            Move(mech,Cell(25,-9));
            var near=WardAttacker(-10,-12);
            var far=WardAttacker(22,-12);
            ChooseWards("water");
            pool.reserve=200;
            c.Shield=c.ShieldMax;
            net.TickGateWards(Now);
            var tide=gate.Ward(0).summon;
            Check(tide!=null && tide.Position.InHorDistOf(Cell(-10,-12),3) && pool.reserve==100,
                "full wards use original nearest order and pay once");
            int ready=gate.Ward(0).ready;
            Move(near,Cell(-10,-12));
            c.Shield=c.ShieldMax*.30f;
            net.TickGateWards(Now);
            Check(tide.Position.InHorDistOf(Cell(22,-12),3) && net.AlertAt(far.Position).low==1,
                "30 percent sword ward wins over nearer enemy before injury or downing");
            Move(far,Cell(22,-12));
            c.Shield=c.ShieldMax;
            field.SetValue(guard,0f);
            net.TickGateWards(Now);
            Check(net.AlertAt(far.Position).urgent==1 && tide.Position.InHorDistOf(far.Position,5),
                "broken mech shield still guards farther courtyard");
            Move(pawn,Cell(-12,-10));
            c.Shield=c.ShieldMax*.2f;
            net.TickGateWards(Now);
            Check(tide.Position.InHorDistOf(far.Position,5),"broken shield precedes low shield");
            Move(mech,Cell(23,20));
            var isolated=WardAttacker(25,20);
            net.TickGateWards(Now);
            Check(net.AlertAt(isolated.Position)==default && tide.Position.InHorDistOf(near.Position,5),
                "standalone pool excluded, connected gate area protected");
            Check(pool.reserve==100 && gate.Ward(0).ready==ready && gate.Ward(1).ready==0,
                "priority changes add no activation, seat or cooldown");
        }
    }
}
