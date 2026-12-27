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
        static void CheckSummonShieldLoad()
        {
            Bind();
            var spirits=map.mapPawns.AllPawnsSpawned.OfType<WaterSpirit>().Where(s=>s.owner==pawn).ToList();
            CompSummonShield AtSlot(int slot)=>spirits.Single(s=>s.slot==slot).GetComp<CompSummonShield>();
            Check(AtSlot(1).ShieldMax==600 && !AtSlot(1).Active && AtSlot(2).Active && AtSlot(2).ShieldEnergy==550,
                "reload preserves individual broken and partial shields");
            var guard=map.mapPawns.AllPawnsSpawned.OfType<MingshengGuardian>().First(g=>g.Ward==mech && g.PrayerMaster==null);
            Check(guard.Summoner==pawn && guard.GetComp<CompSummonShield>().Active,"reload preserves escort caster");
        }

        static void SummonShieldAudit(List<WaterSpirit> water, Pawn tide)
        {
            var units=new List<Pawn>{water[1],water[2],tide};
            Pawn Spawn(string id,int x)
            {
                var unit=PawnGenerator.GeneratePawn(PawnKindDef.Named(id),Faction.OfPlayer);
                if(unit is SuimingEcho echo)echo.Source=pawn;
                GenSpawn.Spawn(unit,Cell(x,7),map);
                return unit;
            }
            int offset=-15;
            foreach(var kind in new[]{"YJZ_ThunderBeast_Weak","YJZ_ThunderBeast","YJZ_ThunderBeast_Strong"})
            {
                var beast=Spawn(kind,offset++);
                beast.GetComp<CompThunderBeast>().Initialize(pawn);
                units.Add(beast);
            }
            foreach(var path in new[]{"thunder","holy"})
            {
                var gate=new GateWard();
                AccessTools.Method(typeof(GateWard),"Call").Invoke(gate,new object[]{path,4,pawn,Cell(offset++,7),Now});
                units.Add(gate.summon);
            }
            foreach(bool prayer in new[]{false,true})
            {
                var pos=Cell(offset++,7);
                AccessTools.Method(c.GetType(),"SpawnHolyGuard").Invoke(c,new object[]{mech,pos,prayer});
                units.Add(pos.GetFirstPawn(map));
            }
            units.Add(Spawn("YJZ_SuimingEcho",offset++));
            var mount=Spawn("YJZ_SkyWyvern_Golden",offset++);
            mount.GetComp<CompYunjianziSkyWyvern>().BindTo(pawn);
            units.Add(mount);
            var orphan=Spawn("YJZ_WaterSpirit",offset++);
            CompSummonShield Shield(Pawn p)=>p.GetComp<CompSummonShield>();
            void Shot(Pawn p)=>p.TakeDamage(new DamageInfo(DamageDefOf.Bullet,100,2));
            Check(units.All(p=>!p.kindDef.allowOldAgeInjuries && !p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any()),
                "summons spawn without random old wounds");
            Check(units.All(p=>p.AllComps.OfType<CompSummonShield>().Count()==1 && Shield(p).ShieldMax==0),
                "no inherited shields before learning");
            Perk(YunjianziSkills.ShenjiSummon);Perk(YunjianziSkills.ShenjiShield);
            Check(Shield(orphan).ShieldMax==0 && Shield(mech)==null && Shield(pawn)==null,"no unrelated or duplicate shields");
            foreach(var p in units)
            {
                var d=Shield(p);
                if(d.ShieldMax!=600 || d.ShieldEnergy!=600)throw new Exception(p+" missing basic shield "+d.ShieldMax);
                float Injury()=>p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h=>h.Severity);
                float before=Injury();
                Shot(p);
                Check(Standing(p) && d.ShieldEnergy==550 && Injury()==before,
                    $"{p.kindDef.defName} basic deflection energy={d.ShieldEnergy} standing={Standing(p)} injury={before}->{Injury()}");
            }
            var spirit=water[1];var shield=Shield(spirit);
            float InjuryTotal()=>spirit.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h=>h.Severity);
            float initial=InjuryTotal();
            Check(spirit.health.hediffSet.GetFirstHediffOfDef(WaterDefs.YJZ_WaterWard)?.Severity==48,"deflection preserves water layer");
            for(int i=0;i<11;i++)Shot(spirit);
            Check(!shield.Active && shield.ShieldEnergy==0 && Shield(water[2]).ShieldEnergy==550 &&
                InjuryTotal()==initial,"last point deflects, independent charge");
            WaterSurge.Refill(spirit);
            Check(shield.Active && shield.ShieldEnergy==48,"wave restarts depleted shield");
            Shot(spirit);
            Check(!shield.Active && InjuryTotal()==initial,"no overkill damage");
            GameDataSaveLoader.SaveGame("SummonShield");
            void Melee(Pawn target)=>target.TakeDamage(new DamageInfo(DamageDefOf.Cut,100,2,-1,null,null,Def("MeleeWeapon_Knife")));
            Melee(water[2]);
            Check(Shield(water[2]).ShieldEnergy==250,"basic melee cost 300");
            water[2].TakeDamage(new DamageInfo(DamageDefOf.EMP,12));
            Check(!Shield(water[2]).Active,"basic shield broken by EMP");
            var beam=DefDatabase<ThingDef>.GetNamedSilentFail("VaporizePowerBeam");
            if(beam!=null)BeamPairs(beam,"basic");
            Perk(YunjianziSkills.ShenjiDarkShield);
            foreach(var p in units)
            {
                var d=Shield(p);
                if(d.ShieldMax!=2000 || d.ShieldEnergy!=2000)throw new Exception(p+" missing advanced shield "+d.ShieldMax);
                p.TakeDamage(new DamageInfo(DamageDefOf.EMP,12));
                Shot(p);
                Check(Standing(p) && d.ShieldEnergy==1980,p.kindDef.defName+" advanced EMP immunity and deflection");
            }
            Melee(water[2]);
            Check(Shield(water[2]).ShieldEnergy==1930,"advanced melee cost 50");
            if(beam!=null)BeamPairs(beam,"dark");
            var skills=(List<string>)AccessTools.Field(c.GetType(),"learnedSkills").GetValue(c);
            skills.Remove(YunjianziSkills.ShenjiDarkShield);
            Check(units.All(p=>Shield(p).ShieldMax==600),"tier reverts with skill");
            skills.Remove(YunjianziSkills.ShenjiShield);
            Check(units.All(p=>!Shield(p).Active),"skill removal cancels shields");
        }

        // Optional MechFusion test. Keep both targets in the exact same cell.
        // Tick the actual orbital strike and the shields, without pawn AI, retreat or friendly support.
        static void BeamPairs(ThingDef beamDef,string tier)
        {
            const int samples=40;
            var center=Cell(15,-18);
            var gun=Def("Gun_HellpowerCannon");
            var boss=PawnGenerator.GeneratePawn(PawnKindDef.Named("Mech_Diabolus_Royalty"),Faction.OfMechanoids);
            GenSpawn.Spawn(boss,Cell(-10,0),map);
            int[] waters={0,0},machines={0,0};
            for(int seed=0;seed<samples;seed++)
            {
                var s=(WaterSpirit)PawnGenerator.GeneratePawn(WaterDefs.YJZ_WaterSpirit,Faction.OfPlayer);
                if(s.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any())throw new Exception("water spirit spawned injured");
                s.owner=pawn;s.until=Now+1440;
                GenSpawn.Spawn(s,center,map);WaterSurge.GiveWaterWard(s);
                var m=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Shenji_Tianjiang"),Faction.OfPlayer);
                GenSpawn.Spawn(m,center,map);
                var ms=m.GetComp<CompYunjianziShenji>();ms.BindTo(pawn);
                var ss=s.GetComp<CompSummonShield>();
                if(ms.ShieldMax!=ss.ShieldMax || !ss.Active || !Standing(m) || m.Position!=s.Position)
                    throw new Exception($"bad pairing {ms.ShieldMax} vs {ss.ShieldMax}");
                Rand.PushState(720395+seed);
                try
                {
                    for(int shot=0;shot<2;shot++)
                    {
                        var beam=(OrbitalStrike)GenSpawn.Spawn(beamDef,center,map);
                        beam.duration=600;beam.weaponDef=gun;beam.instigator=boss;beam.StartStrike();
                        var tick=(Action)AccessTools.Method(beam.GetType(),"Tick").CreateDelegate(typeof(Action),beam);
                        for(int i=0;i<600;i++)
                        {
                            At(Now+1);
                            if(Standing(s))
                            {
                                ss.CompTick();
                                if(shot==0 && i==359 && s.health.hediffSet.GetFirstHediffOfDef(WaterDefs.YJZ_WaterWard) is {} ward)
                                    s.health.RemoveHediff(ward);
                            }
                            if(Standing(m) && m.IsHashIntervalTick(60))ms.CompTick();
                            tick();
                        }
                        if(!beam.Destroyed)throw new Exception("beam still active");
                        if(Standing(s) && s.Position!=center || Standing(m) && m.Position!=center)
                            throw new Exception("target left center");
                        if(Standing(s))waters[shot]++;
                        if(Standing(m))machines[shot]++;
                        if(seed<2)Note($"{tier} seed {seed} beam {shot+1} water={ss.ShieldEnergy} shenji={ms.ShieldEnergy}");
                    }
                }
                finally
                {
                    Rand.PopState();
                    if(!s.Destroyed)s.Destroy();
                    if(!m.Destroyed)m.Destroy();
                }
            }
            if(!boss.Destroyed)boss.Destroy();
            Note($"BEAMS {tier} n={samples} water={waters[0]}/{waters[1]} shenji={machines[0]}/{machines[1]} after one/two");
            Check(waters[0]>=samples-2 && (tier!="dark" || waters[1]==samples),"survival "+tier);
        }
    }
}
