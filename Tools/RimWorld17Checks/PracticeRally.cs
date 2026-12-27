using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        internal bool AuditSwordFactors(float normal, float landing) =>
            Mathf.Abs(ShadowDamage-SwordDamage*normal)<.01f && Mathf.Abs(RainShadowDamage-SwordDamage*landing)<.01f;
    }

    internal static partial class PracticeRuntime
    {
        static int marchStart,heroArrival,guardArrival,heroHit,guardHit,guardGap;
        static float heroHarm,guardHarm;
        static int firstGuardShot,starterBattlesWithHits;
        static void RallyLaunch(Thing launcher)
        {
            if(rallyTargets!=null && firstGuardShot<0 && launcher is Pawn p && ActiveGuard(p))
                firstGuardShot=Now-marchStart;
        }
        static List<Pawn> rallyTargets;
        static void RallyTrace(Thing __instance,DamageInfo dinfo,DamageWorker.DamageResult __result)
        {
            if (rallyTargets==null || __instance is not Pawn target || !rallyTargets.Contains(target) ||
                __result==null || __result.totalDamageDealt<=0 || dinfo.Instigator is not Pawn attacker)return;
            if(attacker==pawn)
            {
                if(heroHit<0)heroHit=Now-marchStart;
                heroHarm+=__result.totalDamageDealt;
            }
            if(ActiveGuard(attacker))
            {
                if(guardHit<0)guardHit=Now-marchStart;
                guardHarm+=__result.totalDamageDealt;
            }
        }
        static void March(Pawn p,int z)
        {
            p.drafter.Drafted=true;
            Move(p,Cell(-20,z));
            var j=JobMaker.MakeJob(JobDefOf.Goto,Cell(20,z));
            j.playerForced=true;j.locomotionUrgency=LocomotionUrgency.Jog;
            p.jobs.StartJob(j,JobCondition.InterruptForced);
        }
        static Pawn[] RallyTeam()=>map.mapPawns.AllPawnsSpawned.Where(ActiveGuard).OrderBy(p=>p.thingIDNumber).ToArray();
        static void PrepareRally(int realm)
        {
            WardRealm(realm);c.AddCultivation(c.Missing,false);
            Perk(YunjianziSkills.ShenjiSummon);Perk(YunjianziSkills.ShenjiPairControl);
            Perk(YunjianziSkills.SwordShadowsI);
            if(realm>=4)Perk(YunjianziSkills.SwordShadowsII);
            if(realm>=5)Perk(YunjianziSkills.SwordShadowsIII);
            if(realm>=5)pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(YJZDefOf.YJZ_Apparel_CloudSwordArray),true);
            pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(Def("YJZ_Apparel_SanyuanMiyi")),true);
            if ((phase>=2005 && phase<=2007) || phase>=2012)
            {
                Perk(YunjianziSkills.ShenjiGatling);Perk(YunjianziSkills.ShenjiGauss);
                Perk(YunjianziSkills.ShenjiLegendaryFirepower);Perk(YunjianziSkills.ShenjiRicochetLaser);
                if (phase>=2012){Perk(YunjianziSkills.ShenjiDualControl);Perk(YunjianziSkills.ShenjiQuadControl);}
                mech.DeSpawn();
                for(int i=0;i<(phase>=2012?9:2);i++)
                {
                    var g=PawnGenerator.GeneratePawn(YJZDefOf.YJZ_Shenji_Tianjiang,Faction.OfPlayer);
                    g.equipment.DestroyAllEquipment();
                    g.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(Def("YJZ_Weapon_Shenji_Legendary")));
                    GenSpawn.Spawn(g,Cell(7,8+i),map);
                    g.GetComp<CompYunjianziShenji>().BindTo(pawn);
                    mech=g;
                }
            }
            else new ScenPart_YunjianziStartingShenji().GrantAt(pawn,Cell(0,8));
            c.Energy=c.EnergyMax;
            Check(c.Sanyuan?.Active==true && RallyTeam().Length==(phase>=2012?9:2),"bound shenji + Sanyuan");
        }
        static int savedReady;
        static void CompleteRally()
        {
            int start=Now;
            for(int i=0;i<SanyuanGate.OpenTicks;i++)Find.TickManager.DoSingleTick();
            Check(c.rallyReady==start+SanyuanGate.OpenTicks+1800,"cooldown starts at landing");
        }
        static bool RallyEdge()
        {
            if (phase==2011)
            {
                var restored=RallyTeam();
                Check(restored.Length==9 && c.rallyReady==savedReady && restored.All(p=>p.GetComp<CompYunjianziShenji>().rushUntil==savedReady-1320) &&
                    c.RallyCommand(c.Sanyuan).Disabled && c.Rally(c.Sanyuan)==0,"nine rush timers and caller cooldown survive reload");
                var first=restored[0];
                var j=JobMaker.MakeJob(JobDefOf.Goto,Cell(-20,14));j.playerForced=true;
                first.jobs.StartJob(j,JobCondition.InterruptForced);
                int begin=Now;
                for(int i=0;i<400 && first.Position!=Cell(-20,14);i++)Find.TickManager.DoSingleTick();
                Note($"rush across {first.Position.DistanceTo(pawn.Position):0} cells in {Now-begin} ticks");
                Check(first.Position==Cell(-20,14) && Now-begin<390 && first.GetComp<CompYunjianziShenji>().MarchFactor()==1.2f,"post-teleport speed away from owner");
                At(savedReady-1320);
                Check(first.GetComp<CompYunjianziShenji>().MarchFactor()==1 && c.RallyCommand(c.Sanyuan).Disabled,"rush expired independently");
                At(savedReady);
                Check(!c.RallyCommand(c.Sanyuan).Disabled && c.Rally(c.Sanyuan)==9,"cooldown expiry and repeat rally");
                CompleteRally();
                Reload(52);return false; // exercise the existing jump and midair save/load checks
            }
            PrepareRally(5);
            pawn.drafter.Drafted=true;
            Move(pawn,Cell(16,14));var team=RallyTeam();
            var artifact=c.Sanyuan;
            var button=artifact.CompGetWornGizmosExtra().OfType<Command_Action>().Single(z=>z.defaultLabel=="三垣集结");
            Check(!button.Disabled,"separate wearable command at zero volley charge");
            c.Energy=0;
            button.action();
            Check(c.RallyCommand(artifact).Disabled && c.rallyReady==0,"stale command cannot cast without spirit");
            c.Energy=c.EnergyMax;
            if (phase==2009)
            {
                foreach(var v in GenAdj.AdjacentCells)
                    Place<Building>("Wall",16+v.x,14+v.z,ThingDefOf.Steel);
                Check(c.Rally(artifact)==0 && c.Energy==c.EnergyMax && c.rallyReady==0,"sealed room rejects, no cost or cooldown");
                (Cell(15,14).GetEdifice(map)).Destroy();
                Place<Building>("Wall",14,14,ThingDefOf.Steel);
                team[0].stances.stunner.StunFor(100,pawn);
                var previous=team[0].Position;
                Check(c.Rally(artifact)==1,"only the available machine opens a seal");
                CompleteRally();
                Check(team[0].Position==previous && team[1].Position==Cell(15,14),"one clear landing, stunned shenji excluded");
                Reload(2010);return false;
            }
            Perk(YunjianziSkills.ShenjiDualControl);Perk(YunjianziSkills.ShenjiQuadControl);
            for (int i=0;i<7;i++)new ScenPart_YunjianziStartingShenji().GrantAt(pawn,Cell(-18,i+9));
            team=RallyTeam();March(team[1],12);
            Check(team.Length==9 && !team[0].Drafted && team[1].Drafted,"mixed working and drafted team");
            button.action();
            CompleteRally();
            Note($"rallied {team.Count(g=>g.Drafted)} controlled {team.Count(g=>MechanitorUtility.CanDraftMech(g))}");
            Check(team.All(g=>g.Drafted && g.CurJobDef!=JobDefOf.Goto && g.Position.InHorDistOf(pawn.Position,5)) &&
                team.Select(g=>g.Position).Distinct().Count()==9,"all nine rallied, old march stopped, distinct destinations");
            savedReady=c.rallyReady;
            Save(2011,"PracticeRally");return false;
        }
        static void CoverAndFollow()
        {
            PrepareRally(5);
            Move(pawn,Cell(16,14));
            var team=RallyTeam();
            var first=team[0];
            Move(first,Cell(-18,14));
            var follow=JobMaker.MakeJob(JobDefOf.FollowClose,pawn);
            follow.followRadius=4;follow.expiryInterval=1200;
            first.jobs.StartJob(follow,JobCondition.InterruptForced);
            int start=Now;
            for(int t=0;t<80;t++)Find.TickManager.DoSingleTick();
            Check(first.GetComp<CompYunjianziShenji>().MarchFactor()==1f && first.CurJobDef==JobDefOf.FollowClose,"no passive escort boost");
            while(Now-start<720 && !first.Position.InHorDistOf(pawn.Position,5))Find.TickManager.DoSingleTick();
            Note($"escort ticks={Now-start} gap={first.Position.DistanceTo(pawn.Position):F1} job={first.CurJobDef}");
            Check(first.Position.InHorDistOf(pawn.Position,5) && !first.Drafted,"undrafted FollowClose still follows");
            March(first,12);
            Check(first.GetComp<CompYunjianziShenji>().MarchFactor()==1f,"unrelated travel stays at normal speed");
            var e=WardAttacker(22,14);
            float Hit(Pawn from)
            {
                c.Shield=0;
                var info=new DamageInfo(DamageDefOf.Bullet,50,1,-1,from);
                c.PostPreApplyDamage(ref info,out _);
                return info.Amount;
            }
            Check(Hit(e)==50,"no cover before shooting");
            e.TakeDamage(new DamageInfo(DamageDefOf.Bullet,10,2,-1,team[0]));
            Check(c.Sanyuan.CoverTicks==180 && Hit(e)==40,"real shenji hit protects owner");
            At(Now+100);
            e.TakeDamage(new DamageInfo(DamageDefOf.Bullet,10,2,-1,team[1]));
            Check(c.Sanyuan.CoverTicks==180 && Hit(e)==40 && Hit(team[0])==50,"refresh without stacking or reducing friendly damage");
            At(Now+180);
            Check(Hit(e)==50,"cover expires");
            var old=c.Sanyuan;
            pawn.apparel.Remove((Apparel)old.parent);
            Check(c.Rally(old)==0 && c.rallyReady==0,"unequipped command rejected");
        }
        static bool RallyAudit()
        {
            // 2000-04 starter pair, 2005-07 Tianjiang pair, 2012-14 nine Tianjiang against moving enemies.
            if(phase==2008){CoverAndFollow();Reload(2009);return false;}
            if(phase>=2009 && phase<=2011)return RallyEdge();
            if(phase==2000)
            {
                starterBattlesWithHits=0;
                var trace=new Harmony("local.yjz.practice.rally");
                trace.Patch(AccessTools.Method(typeof(Projectile),"Launch",new[]{typeof(Thing),typeof(Vector3),
                    typeof(LocalTargetInfo),typeof(LocalTargetInfo),typeof(ProjectileHitFlags),typeof(bool),typeof(Thing),typeof(ThingDef)}),
                    prefix:new HarmonyMethod(typeof(PracticeRuntime),nameof(RallyLaunch)));
                trace.Patch(AccessTools.Method(typeof(Thing),"TakeDamage"),
                    postfix:new HarmonyMethod(typeof(PracticeRuntime),nameof(RallyTrace)));
            }
            int realm=phase==2000?3:phase==2001?4:5;
            Rand.PushState(1802+Math.Max(0,(phase-2002)%3));
            try
            {
                PrepareRally(realm);
                Check(c.AuditSwordFactors(realm==5?.55f:realm==4?.07f:.11f,realm==5?.70f:realm==4?.05f:.08f),"ordinary and landing sword factors");
                var team=RallyTeam();
                Note($"R{realm} blades={c.ShadowCount} speed={pawn.GetStatValue(StatDefOf.MoveSpeed):F2}/{mech.GetStatValue(StatDefOf.MoveSpeed):F2} hitFactor={pawn.GetStatValue(StatDefOf.IncomingDamageFactor):F2} sword={c.SwordDamage:F1}");
                March(pawn,14);March(team[0],12);March(team[1],16);
                marchStart=Now;heroArrival=guardArrival=heroHit=guardHit=firstGuardShot=-1;heroHarm=guardHarm=0;
                for(int i=0;i<1200 && (heroArrival<0||guardArrival<0);i++)
                {
                    Find.TickManager.DoSingleTick();
                    if(i==10)Check(team[0].GetComp<CompYunjianziShenji>().MarchFactor()==1f,"uncontested march at normal speed");
                    if(i==10)Note($"flight={pawn.Flying}/{pawn.RaceProps.flightSpeedFactor} step={pawn.TicksPerMoveCardinal:F2}/{team[0].TicksPerMoveCardinal:F2} march x{team[0].GetComp<CompYunjianziShenji>().MarchFactor():F2}");
                    if(heroArrival<0 && pawn.Position==Cell(20,14))
                    {
                        heroArrival=Now-marchStart;
                        guardGap=Cell(20,12).x-team[0].Position.x;
                    }
                    if(guardArrival<0 && team[0].Position==Cell(20,12))guardArrival=Now-marchStart;
                }
                Note($"march hero={heroArrival} guard={guardArrival} lag={guardGap} end={pawn.Position}/{team[0].Position} jobs={pawn.CurJobDef}/{team[0].CurJobDef}");
                Move(pawn,Cell(0,14));
                rallyTargets=new List<Pawn>();
                for(int i=0;i<12;i++)
                {
                    var hostile=WardAttacker(12+2*(i/4),11+2*(i%4));
                    if(phase<2012)hostile.stances.stunner.StunFor(950,pawn);
                    rallyTargets.Add(hostile);
                }
                marchStart=Now;
                for(int i=0;i<team.Length;i++)Move(team[i],Cell(-38,12+i));
                float startingSpirit=c.Energy;
                int count=c.Rally(c.Sanyuan);
                CompleteRally();
                Note($"opening {team[0].stances.curStance.GetType().Name} {(team[0].stances.curStance as Stance_Busy)?.ticksLeft} quick={team[0].GetComp<CompYunjianziShenji>().quickOpening}");
                Note($"rally={count} available={team[0].Awake()} controllable={MechanitorUtility.CanDraftMech(team[0]).Accepted} current={team[0].CurJobDef} positions={string.Join(",",team.Select(g=>g.Position))}");
                Check(count==team.Length && team.All(g=>g.Position.InHorDistOf(pawn.Position,5)) && team[0].Position!=team[1].Position &&
                    c.Energy==startingSpirit-Mathf.Ceil(c.EnergyMax*.04f),"distant rally, distinct landings, one spirit cost");
                Check(c.Rally(c.Sanyuan)==0 && c.rallyReady==Now+1800,"no repeat");
                for(int i=0;i<900 && rallyTargets.Any(Standing);i++)
                {
                    // Let a machine already aiming on arrival finish the shot. Immediately
                    // replacing its wait job interrupts the actual first volley.
                    if(i%15==0)foreach(var g in team)
                        if(g.CurJobDef!=JobDefOf.Goto && g.stances.curStance is not Stance_Warmup)
                            Aim(g,rallyTargets);
                    Find.TickManager.DoSingleTick();
                }
                Note($"S{phase} firstHero={heroHit} firstTeam={guardHit} firstShot={firstGuardShot} hero={heroHarm:F1} team={guardHarm:F1} ticks={Now-marchStart} standing={rallyTargets.Count(Standing)}");
                Check(team.Any(m=>!m.GetComp<CompYunjianziShenji>().quickOpening),"fast opening used");
                rallyTargets=null;
                Check(heroArrival>0 && guardArrival>0 && guardGap>=0 && guardGap<=22,"40 cells, bounded travel gap");
                // A starter rifle can miss even after an accelerated first shot.
                // Verify that it actually fired and count damaging volleys across all three seeds.
                if(phase>=2002 && phase<=2004)
                {
                    Check(firstGuardShot>=0 && firstGuardShot<60,"starter fired within 1s of request");
                    if(guardHit>=0)starterBattlesWithHits++;
                    if(phase==2004)Check(starterBattlesWithHits>=2,"starter landed hits in at least two of three Huashen battles");
                }
                else Check(guardHit>=0,"first hit");
            }
            finally { Rand.PopState(); }
            Reload(phase==2007 ? 2012 : phase==2014 ? 2008 : phase+1);return false;
        }
    }
}