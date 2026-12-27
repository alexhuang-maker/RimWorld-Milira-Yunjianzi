using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static int[] wardEchoIds;
        static float[] echoCharges;
        static float echoActualCut;

        static void TrackEchoCut(DamageInfo dinfo, DamageWorker.DamageResult __result)
        {
            if (dinfo.Instigator is SuimingEcho && dinfo.Def == DamageDefOf.Cut)
                echoActualCut += __result.totalDamageDealt;
        }

        // -YJZPracticeAudit -YJZEchoWardAudit in a disposable game.
        static void EchoWardAudit()
        {
            WardRealm(5);
            c.AddCultivation(c.Missing,false);
            Perk(YunjianziSkills.SummonZhuxie);
            Perk(YunjianziSkills.SwordWard);
            c.LearnFixture(YunjianziSkills.FlameEcho);
            pawn.equipment.DestroyAllEquipment();
            pawn.equipment.AddEquipment(ShareGear("YJZ_Weapon_Zhuxie"));
            c.Energy=c.EnergyMax;
            c.Shield=0;
            for(int i=0;i<5;i++)SuimingFire.Kindle(map,Cell(i+2,6),pawn);
            AccessTools.Method(c.GetType(),"CastFireEchoes").Invoke(c,new object[]{false});
            var echoes=map.mapPawns.AllPawnsSpawned.OfType<SuimingEcho>().Where(e=>e.Source==pawn).ToArray();
            var guards=echoes.Select(e=>e.GetComp<CompEchoSwordWard>()).ToArray();
            var max=c.ShieldMax*.5f;
            Check(echoes.Length==5 && max>0 && c.Shield==0 && guards.All(g=>g.Maximum==max && g.Current==max),
                $"five full independent sword wards {max} / owner max {c.ShieldMax}, owner empty");
            Check(echoes.All(e=>e.AllComps.FindIndex(x=>x is CompSummonShield)<e.AllComps.FindIndex(x=>x is CompEchoSwordWard)) &&
                pawn.TryGetComp<CompEchoSwordWard>()==null && mech.TryGetComp<CompEchoSwordWard>()==null,"deflection before echo-only ward");
            var a=echoes[0];var b=echoes[1];
            var wa=guards[0];var wb=guards[1];
            float Hit(Pawn p,float amount)
            {
                var info=new DamageInfo(DamageDefOf.Bullet,amount,4f,-1,null,p.RaceProps.body.corePart);
                info.SetIgnoreArmor(true);
                return p.TakeDamage(info).totalDamageDealt;
            }
            c.Shield=300;
            Check(Hit(a,110)==0 && wa.Current==max-110 && c.Shield==300 && guards.Skip(1).All(g=>g.Current==max),
                "hit spends only victim's ward");
            Check(Hit(a,wa.Current)==0 && wa.Current==0 && Standing(a),"exact break absorbs the last point");
            Check(Hit(b,wb.Current+7)==7 && wb.Current==0 && c.Shield==300,"only seven excess damage reach flesh");
            var watch=new Harmony("YJZ.Tests.EchoSwordWard");
            var take=AccessTools.Method(typeof(Thing),nameof(Thing.TakeDamage));
            watch.Patch(take,postfix:new HarmonyMethod(typeof(PracticeRuntime),nameof(TrackEchoCut)));
            int enemy=0;
            float Swing(SuimingEcho echo,bool shadow)
            {
                var target=WardAttacker(-10+enemy++,7);
                echoActualCut=0f;
                echo.Strike(target,shadow);
                if(target.Spawned)target.DeSpawn();
                if(echoActualCut<=0)throw new Exception("no actual sword injury");
                return echoActualCut;
            }
            try
            {
                Swing(a,false);
                Check(wa.Current==0 && c.Shield==300,"no recovery without Blood Offering");
                Perk(YunjianziSkills.SwordHealing);
                c.Shield=0;
                float hit=Swing(a,false);
                Check(wa.Current==hit && c.Shield==hit && wb.Current==0,
                    $"direct cut actual={hit}, owner={c.Shield}, attacking echo={wa.Current}, other={wb.Current}");
                float shadowHit=Swing(b,true);
                Check(wa.Current==hit && wb.Current==shadowHit && c.Shield==hit+shadowHit,
                    $"shadow actual={shadowHit}, owner={c.Shield}, attacking echo={wb.Current}");
                c.Shield=c.ShieldMax;
                float before=wa.Current;
                float more=Swing(a,true);
                Check(wa.Current==before+more && c.Shield==c.ShieldMax,"full owner does not suppress self recovery");
                c.Shield=0;
                float third=Swing(echoes[2],false);
                Check(c.Shield==third && guards[2].Current==max,"full echo does not suppress owner recovery");
                wa.Restore(max);
                Hit(a,1);
                c.Shield=c.ShieldMax-1;
                Swing(a,false);
                Check(wa.Current==max && c.Shield==c.ShieldMax,"both independent caps");
                Hit(a,max);
                c.Shield=0;
                var wall=Place<Building>("Wall",12,12,ThingDefOf.Steel);
                a.Strike(wall,false);
                Check(wa.Current==0 && c.Shield==0,"building and added fire damage excluded");
                var victim=WardAttacker(-12,9);
                var info=new DamageInfo(DamageDefOf.Cut,10000f,4,-1,a,victim.RaceProps.body.corePart,YJZDefOf.YJZ_Weapon_Zhuxie);
                info.SetIgnoreArmor(true);
                var lethal=c.DealSwordCut(victim,info);
                Check(victim.Dead && lethal.totalDamageDealt>0 && lethal.totalDamageDealt<max &&
                    wa.Current==lethal.totalDamageDealt && c.Shield==lethal.totalDamageDealt,"lethal damage credited once, excluding overkill");
                before=wa.Current;
                c.Shield=0;
                var foe=WardAttacker(-14,8);
                c.OnShadowProjectileHit(foe,0);
                Check(c.Shield>0 && wa.Current==before,"owner attacks cannot heal other bodies");
                if(foe.Spawned)foe.DeSpawn();
            }
            finally{watch.Unpatch(take,HarmonyPatchType.Postfix,watch.Id);}

            c.LearnFixture(YunjianziSkills.ShenjiSummon,YunjianziSkills.ShenjiShield);
            var deflect=a.GetComp<CompSummonShield>();
            float left=wa.Current;
            Check(deflect.Active && Hit(a,500)==0 && deflect.ShieldEnergy==550 && wa.Current==left,"deflection preserves sword ward");
            for(int i=0;i<11;i++)Hit(a,100);
            Check(!deflect.Active && wa.Current==left && Hit(a,left)==0 && wa.Current==0,"breaking hit cannot double charge");
            Check(wa.CompInspectStringExtra().Contains("化身剑罡"),"inspect text");
            wardEchoIds=echoes.Select(e=>e.thingIDNumber).ToArray();
            echoCharges=guards.Select(g=>g.Current).ToArray();
            Check(echoCharges[0]==0 && echoCharges[1]>0 && echoCharges[1]<max && echoCharges[2]==max,"mixed charge before reload");
        }

        static void CheckEchoWardLoad()
        {
            Bind();
            var echoes=map.mapPawns.AllPawnsSpawned.OfType<SuimingEcho>().Where(e=>e.Source==pawn).ToList();
            Check(echoes.Count==5 && echoes.All(e=>e.GetComp<CompEchoSwordWard>().Current==echoCharges[Array.IndexOf(wardEchoIds,e.thingIDNumber)]),
                "reload preserves all five wards, including zero");
            var a=echoes.Single(e=>e.thingIDNumber==wardEchoIds[0]);
            Check(!a.GetComp<CompSummonShield>().Active,"deflection reboot is separate and saved");
            var target=WardAttacker(-9,9);
            c.Shield=0;
            a.Strike(target,true);
            Check(c.Shield>0 && c.Shield==a.GetComp<CompEchoSwordWard>().Current,"shadow can replenish both after reload");
        }
    }
}
