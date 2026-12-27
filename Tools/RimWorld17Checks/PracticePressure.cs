using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;
using UnityEngine;

namespace Yunjianzi
{
    // Optional PracticeAudit-only fixture. Reload the same inheritance save for every engagement.
    internal static partial class PracticeRuntime
    {
        static string[] plan;
        static string Ledger => Path.Combine(Folder,"defense.csv");
        static void StartPressure()
        {
            plan=File.ReadAllLines(Path.Combine(Folder,"pressure.plan")).Where(t=>!string.IsNullOrWhiteSpace(t)).ToArray();
            File.WriteAllText(Ledger,"seed,route,realm,mode,points,role,units,enemies,group,ticks,killed,threats,down,dead,repair,missing,wear,ownerHp,ownerDown,ownerDead,retreat,seatHp,reward,shield,rate,recall,unarmed\n");
            Reload(100);
        }
        static void Pressure()
        {
            if(phase==100)
            {
                Check(story.enabled && story.Home(pawn) && c.Realm==1 && c.EnergyMax==10,"same starting save");
                Note("interval "+GameComponent_YunjianziPursuit.Settings.raidInterval+" repair "+pawn.GetStatValue(StatDefOf.MechRepairSpeed)+" energy/hp "+mech.GetStatValue(StatDefOf.MechEnergyLossPerHP));
                foreach(string recipe in new[]{"YJZ_Gestate_Qingyu","YJZ_Make_ShenjiArmor_Base","YJZ_Make_Shenji_Assault"})
                {
                    var r=DefDatabase<RecipeDef>.GetNamed(recipe);
                    Note(recipe+" work "+r.workAmount+" forming "+r.formingTicks+" cycles "+r.gestationCycles+" "+string.Join(" ",r.ingredients.Select(x=>x.FixedIngredient.defName+":"+x.GetBaseCount())));
                }
                Note("Disassembly "+string.Join(" ",MechanitorUtility.IngredientsFromDisassembly(mech.def).Select(x=>x.thingDef.defName+":"+x.count)));
            }
            var a=plan[phase-100].Trim().Split(' ').Select(int.Parse).ToArray();
            Note("TEST "+phase+" "+plan[phase-100]);
            if(a[3]==8) CostRoute(a[0],a[1],a[2],a[4]);
            else if(a[3]==9) GuardChecks();
            else if(a[3]==7) RepairWork(a[4]);
            else Fight(a[0],a[1],a[2],a[3],a[4],a[5]);
            plan=File.ReadAllLines(Path.Combine(Folder,"pressure.plan")).Where(t=>!string.IsNullOrWhiteSpace(t)).ToArray();
            if(phase-99<plan.Length){Reload(phase+1);return;}
            Note("COMPLETE");done=true;Application.Quit();
        }
        static void Perk(string id)
        {
            if(c.HasLearned(id))return;
            c.Energy=c.EnergyMax;
            var n=YunjianziSkills.Get(id);
            c.TryLearnSkill(n);
            if(!c.HasLearned(id))throw new Exception(id+" "+c.SkillLockReason(n));
        }
        static bool Standing(Pawn p)=>p.Spawned&&!p.Dead&&!p.Downed;
        static void Aim(Pawn p,List<Pawn> enemies)
        {
            // Never replace an execution, grapple or other uninterruptible job.
            if(!Standing(p) || !p.jobs.IsCurrentJobPlayerInterruptible())return;
            var e=enemies.Where(Standing).OrderBy(q=>q.Position.DistanceToSquared(p.Position)).FirstOrDefault();
            if(e==null)return;
            bool melee=p==pawn || p.Position.AdjacentTo8WayOrInside(e.Position);
            var def=melee?JobDefOf.AttackMelee:JobDefOf.AttackStatic;
            if(p.CurJobDef==def && p.CurJob?.targetA.Thing==e)return;
            var j=JobMaker.MakeJob(def,e);
            j.playerForced=true;j.maxNumStaticAttacks=999;j.killIncappedTarget=true;
            j.expiryInterval=8000;j.endIfCantShootInMelee=false;
            p.jobs.StartJob(j,JobCondition.InterruptForced);
        }
        static bool ActiveGuard(Pawn p)=>p.TryGetComp<CompYunjianziShenji>()?.IsBoundTo(pawn)==true;
        // Mode 0: field duel. 1: closed retreat. 2: owner free to fight in a home raid.
        static void Fight(int seed,int route,int realm,int mode,int points,int role)
        {
            bool closed=mode==1 || mode==3;
            c.RealmHediff.Severity=realm;
            c.AddCultivation((closed?c.RealmEnergyCap:realm==2?100:realm==3?400:2000)-10,false);
            story.nextSiteTry=Now+600000;
            if(realm>=3)Flags();
            if(route==1 || mode==2 || mode==4)
                pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(YJZDefOf.YJZ_Weapon_Zhuxie));
            if(route==0)Perk(YunjianziSkills.Tread);
            if(route==1)
            {
                Perk(YunjianziSkills.ArrayCore);Perk(YunjianziSkills.SwordWard);
                Perk(YunjianziSkills.SwordEnchantment);
                if(realm>=3)Perk(YunjianziSkills.SwordShadowsI);
                if(realm>=4)Perk(YunjianziSkills.SwordShadowsII);
            }
            if(route==2)
            {
                Perk(YunjianziSkills.ShenjiSummon);Perk(YunjianziSkills.ShenjiShield);
                if(realm>=2)Perk(YunjianziSkills.ShenjiPairControl);
                if(realm>=3)Perk(YunjianziSkills.ShenjiDualControl);
                if(realm>=4){Perk(YunjianziSkills.ShenjiDarkShield);Perk(YunjianziSkills.ShenjiRecallRepair);}
            }
            var guards=new List<Pawn>{mech};
            if(route==2 && realm>=2)
            {
                foreach(var z in realm==2 ? new[]{1} : new[]{1,9})
                {
                    new ScenPart_YunjianziStartingShenji().GrantAt(pawn,Cell(0,z));
                    guards.Add(map.mapPawns.AllPawnsSpawned.Single(p=>ActiveGuard(p)&&!guards.Contains(p)));
                }
            }
            c.Energy=c.EnergyMax;c.Shield=c.ShieldMax;
            float before=c.EnergyMax;
            var seat=realm>=3?platform:cushion;
            Move(pawn,closed?seat.Position:Cell(mode==0&&route==2?10:0,5));
            Job close=null;
            if(closed)
            {
                close=JobMaker.MakeJob(YJZDefOf.YJZ_Breakthrough,seat.Position,seat);
                close.playerForced=true;pawn.jobs.StartJob(close,JobCondition.InterruptForced);
                for(int i=0;i<12;i++){At(Now+1);pawn.jobs.curDriver.DriverTick();}
                if(pawn.CurJob!=close)throw new Exception("retreat not started");
            }
            else pawn.drafter.Drafted=true;
            int k=0;
            foreach(var g in guards)
            {
                g.drafter.Drafted=true;Move(g,Cell(mode==0&&route==1?24:-2,new[]{5,1,9}[k++]));
            }
            float speed=pawn.GetStatValue(StatDefOf.MechRepairSpeed);
            var gear=guards.SelectMany(g=>g.apparel.WornApparel).ToList();
            int armor=gear.Sum(g=>g.HitPoints);
            Rand.PushState(seed);
            try
            {
                List<Pawn> enemies;
                if(mode!=0 && mode!=4)
                {
                    var w=new YunjianziWave{id="defense",points=points};
                    if(!YunjianziEntities.FireQuestWave(map,w,null))throw new Exception("no raid");
                    enemies=w.enemies;
                }
                else
                {
                    var e=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Entity_"+YunjianziEntities.Ids[role]),Faction.OfEntities);
                    GenSpawn.Spawn(e,Cell(-18,5),map);enemies=new List<Pawn>{e};
                }
                string group=string.Join("+",enemies.Select(e=>e.TryGetComp<CompYunjianziEntity>().Role));
                for(int i=0;i<enemies.Count;i++)Move(enemies[i],Cell(-18-i/5,5+(i%5)*2-(enemies.Count-1)));
                int begin=Now;
                int waveCount=1,engaged=0;
                while(true)
                {
                for(int i=0;i<(mode==3?12500:5200) && enemies.Any(Standing) && Standing(pawn);i++)
                {
                    if(i%60==0)
                    {
                        if(mode!=0||route==2)foreach(var g in guards)Aim(g,enemies);
                        if(!closed && (mode!=0 || route==1))Aim(pawn,enemies);
                        if(!guards.Any(Standing)&&mode==0&&route==2)break;
                    }
                    Find.TickManager.DoSingleTick();
                }
                engaged+=Now-begin;
                if(mode!=3 || !Standing(pawn) || pawn.CurJob!=close || waveCount>=role || enemies.Any(Standing)) break;
                // Advance the safe gap only. Keep all wounds, gear wear, cooldowns and remaining energy.
                int next=begin+GameComponent_YunjianziPursuit.Settings.raidInterval;
                for(;Now<next && pawn.CurJob==close;)
                {
                    At(Now+1);pawn.jobs.curDriver.DriverTick();
                    if(pawn.IsHashIntervalTick(60))c.CompTick();
                    foreach(var g in guards)
                        if(Standing(g)&&g.IsHashIntervalTick(60))g.TryGetComp<CompYunjianziShenji>().CompTick();
                }
                if(pawn.CurJob!=close)break;
                begin=Now;
                var wave=new YunjianziWave{id="repeat",points=points};
                if(!YunjianziEntities.FireQuestWave(map,wave,null))throw new Exception("no follow-up raid");
                for(int j=0;j<wave.enemies.Count;j++)Move(wave.enemies[j],Cell(-18-j/5,5+(j%5)*2-(wave.enemies.Count-1)));
                enemies.AddRange(wave.enemies);waveCount++;
                Note("repeat wave "+waveCount+" / "+enemies.Count);
                }
                if(mode==3)group="waves"+waveCount;
                int elapsed=engaged;
                Note("remaining "+string.Join(" ",enemies.Where(Standing).Select(e=>e.kindDef.defName+":"+e.health.summaryHealth.SummaryHealthPercent+":"+e.CurJobDef+":"+e.Position))+ " guard "+mech.CurJobDef+" "+mech.Position+" "+mech.health.summaryHealth.SummaryHealthPercent+" "+mech.equipment?.Primary?.def?.defName);
                int down=guards.Count(x=>x.Downed&&!x.Dead),dead=guards.Count(x=>x.Dead);
                int wear=armor-gear.Sum(g=>g.Destroyed?0:g.HitPoints);
                int repair=0,missing=0;
                int noGun=guards.Count(g=>!g.Dead&&g.equipment?.Primary==null);
                int recalls=guards.Count(g=>HarmonyLib.Traverse.Create(g.TryGetComp<CompYunjianziShenji>()).Field<int>("recallRepairReadyTick").Value>Now);
                float owner=pawn.Dead?0:pawn.health.summaryHealth.SummaryHealthPercent;
                int intact=closed && pawn.CurJob==close ? 1:0;
                foreach(var g in guards.Where(g=>!g.Dead))
                {
                    missing+=g.health.hediffSet.hediffs.OfType<Hediff_MissingPart>().Count();
                    while(MechRepairUtility.CanRepair(g)&&repair<1000){MechRepairUtility.RepairTick(g);g.health.HealthTickInterval(1);repair++;}
                }
                if(repair>=1000)Note("INVALID repair "+string.Join("+",guards.SelectMany(g=>g.health.hediffSet.hediffs).Select(h=>h.def.defName+":"+h.Severity)));
                string line=FormattableString.Invariant($"{seed},{route},{realm},{mode},{points},{role},{guards.Count},{enemies.Count},{group},{elapsed},{enemies.Count(e=>e.Dead)},{enemies.Count(Standing)},{down},{dead},{repair},{missing},{wear},{owner:F4},{(pawn.Downed?1:0)},{(pawn.Dead?1:0)},{intact},{(seat.Destroyed?0:seat.HitPoints)},{c.EnergyMax-before:F2},{c.Shield:F2},{speed:F3},{recalls},{noGun}");
                File.AppendAllText(Ledger,line+"\n");Note("RESULT "+line);
            }
            finally { Rand.PopState(); }
        }
    }
}
