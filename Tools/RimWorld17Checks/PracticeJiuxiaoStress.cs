using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Verse;
using RimWorld;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziShenji
    {
        internal Pawn[] AuditEnemies(IntVec3 center,float radius,bool reference)
        {
            if(!reference)return Enemies(center,radius);
            return Pawn.Map.mapPawns.AllPawnsSpawned.Where(p=>HostileUnit(p)&&p.Position.InHorDistOf(center,radius))
                .OrderBy(p=>p.Position.DistanceToSquared(center)).ThenBy(p=>p.thingIDNumber).ToArray();
        }
    }

    // Run under -YJZPracticeAudit -YJZJiuxiaoAudit -YJZChipStress in an isolated save directory.
    internal static partial class PracticeRuntime
    {
        static int chipShots, stressCaster, stressFriend, stressWall, stressStart;
        static float shieldBefore;
        static int wallBefore;
        static readonly List<float> penetrations = new();
        static readonly List<float> chipAmounts = new();
        static int chipFriendlyHits;
        static readonly Action<Projectile,int> Travel = AccessTools.MethodDelegate<Action<Projectile,int>>(
            AccessTools.Method(typeof(Projectile),"TickInterval"));

        static void TrackPrimary(Verb_LaunchProjectile __instance,bool __result)
        {
            if (__result && __instance.Caster?.thingIDNumber==stressCaster) chipShots++;
        }

        static void TrackChip(Pawn enemy,DamageInfo damage)
        {
            if(damage.Def!=DamageDefOf.Bullet || damage.Instigator?.thingIDNumber!=stressCaster)return;
            if(!enemy.HostileTo(damage.Instigator))chipFriendlyHits++;
            penetrations.Add(damage.ArmorPenetrationInt);
            chipAmounts.Add(damage.Amount);
        }

        static Projectile_JiuxiaoStarfall[] Meteors()=>map.listerThings.ThingsOfDef(
            YJZDefOf.YJZ_Projectile_JiuxiaoStarfall).Cast<Projectile_JiuxiaoStarfall>().ToArray();

        static void StressShot()
        {
            var r=General("Starseer",-16,-15);
            var ally=General("Windstep",3,-14);
            var wall=Place<Building>("Wall",2,-15,ThingDefOf.Steel);
            var foe=ChipFoe(3,-15);
            map.roofGrid.SetRoof(foe.Position,RoofDefOf.RoofConstructed);
            stressCaster=r.Pawn.thingIDNumber;
            stressFriend=ally.Pawn.thingIDNumber;
            stressWall=wall.thingIDNumber;
            wallBefore=wall.HitPoints;
            ally.AuditShield(ally.ShieldMax);
            shieldBefore=ally.ShieldEnergy;
            int begin=Now;
            r.contactUntil=Now+1200;
            for(int i=0;i<479;i++){At(begin+i);r.AuditRun();}
            Check(Meteors().Length==0 && r.AuditStars.remaining==1,"充能前479刻不发射");
            At(begin+479);
            ChipAim(r.Pawn,foe);
            var aim=r.Pawn.stances.curStance;
            r.AuditRun();
            var shots=Meteors();
            Check(shots.Length==5 && shots.All(s=>s.intendedTarget.Thing==foe && s.def.projectile.flyOverhead &&
                s.def.projectile.arcHeightFactor==5 && s.def.projectile.explosionRadius==1.8f && s.EquipmentDef==null) &&
                shots.Select(s=>s.salvo).Distinct().Count()==1 && shots.Select(s=>s.lane).Distinct().Count()==5,
                "第480刻高抛五发，单一目标集火");
            Check(r.Pawn.stances.curStance==aim && r.AuditStars.remaining==480,"齐射保持主武器预热");
            foreach(var shot in shots)Travel(shot,25);
            Check(Meteors().Length==5,"越过前排飞行");
            Travel(shots[0],100);
            Check(penetrations.Count==1 && foe.health.hediffSet.HasHediff(YJZDefOf.YJZ_Hediff_JiuxiaoStarSeal),
                "首发实际命中挂印");
            Find.CameraDriver.SetRootPosAndSize(Cell(-4,-15).ToVector3Shifted(),9);
        }

        static void CheckFlight()
        {
            var shots=Meteors();
            Check(shots.Length==4 && shots.All(s=>s.Launcher?.thingIDNumber==stressCaster),"读档保留四枚在途弹与发射者");
            var field=map.GetComponent<JiuxiaoField>();
            var ally=field.units.Single(u=>u.Pawn.thingIDNumber==stressFriend);
            var wall=map.listerThings.AllThings.Single(t=>t.thingIDNumber==stressWall);
            Note($"读档时友机盾 {ally.ShieldEnergy}/{shieldBefore} 掩体 {wall.HitPoints}/{wallBefore} 屋顶 {Cell(3,-15).GetRoof(map)}");
            foreach(var shot in shots)Travel(shot,100);
            Note($"落地后余弹 {Meteors().Length} 友军命中 {chipFriendlyHits} 友机盾 {ally.ShieldEnergy}/{shieldBefore} 掩体 {wall.HitPoints}/{wallBefore} 屋顶 {Cell(3,-15).GetRoof(map)}");
            Check(Meteors().Length==0 && chipFriendlyHits==0 && wall.HitPoints==wallBefore && ally.ShieldEnergy==shieldBefore &&
                Cell(3,-15).GetRoof(map)==RoofDefOf.RoofConstructed,"越墙落地不伤友机、建筑与薄屋顶");
            Note("AP "+string.Join(", ",penetrations));
            Check(penetrations.Count==5 && chipAmounts.All(v=>v==28f) &&
                penetrations.Select((ap,i)=>Math.Abs(ap-(.85f+.15f*Math.Min(3,i)))<.001f).All(x=>x),"存读后同轮28伤、穿甲三层封顶");
            var gun=field.units.Single(u=>u.Pawn.thingIDNumber==stressCaster);
            Check(gun.AuditStars.remaining==480,"星陨伤害不自充");
            var extra=ChipFoe(5,-16);
            ChipFoe(6,-15);
            gun.Pawn.stances.CancelBusyStanceSoft();
            gun.AuditReady(1);
            gun.AuditRun();
            Check(Meteors().Length==5 && Meteors().Any(s=>s.intendedTarget.Thing==extra) &&
                Meteors().Select(s=>s.intendedTarget.Thing).Distinct().Count()>=2,"五格内多目标分配");
        }

        static void LiveFire()
        {
            var r=General("Starseer",10,-12);
            var a=General("CloudCommandChip",10,-8);
            var w=General("Windstep",8,-8);
            var foe=ChipFoe(20,-12);
            var other=ChipFoe(22,-10);
            var third=ChipFoe(20,-8);
            foreach(var p in new[]{foe,other,third})p.stances.stunner.StunFor(120,pawn,false,false);
            stressCaster=r.Pawn.thingIDNumber;
            chipShots=0;
            var verb=r.Pawn.equipment.PrimaryEq.PrimaryVerb;
            r.contactUntil=Now+1200;
            r.AuditReady(480);
            Check(verb.TryStartCastOn(foe),"九霄神光仪实机起射");
            for(int i=0;i<30 && chipShots<2;i++)Find.TickManager.DoSingleTick();
            Check(chipShots==2,"实机进入八连发");
            var pose=r.Pawn.stances.curStance;
            var job=r.Pawn.CurJob;
            r.AuditReady(1);
            r.AuditRun();
            Check(Meteors().Length==5 && pose==r.Pawn.stances.curStance && job==r.Pawn.CurJob,
                "连射中齐射未切换姿态或任务");
            for(int i=0;i<30 && chipShots<8;i++)Find.TickManager.DoSingleTick();
            Check(chipShots==8,"主武器八发完整打出");
            Check(r.AuditStars.nextSeal>Now,"主束与星陨实战挂印");
            var grid=map.GetComponent<JiuxiaoField>();
            var trio=new[]{r,a,w};
            Check(trio.All(u=>u.AuditWard?.lit==true),"三机编队共用点灯");
            for(int i=0;i<18;i++) ChipFoe(-15+i%6,7+i/6);
            foreach(var radius in new[]{3f,12f,35f,45f})
                Check(r.AuditEnemies(Cell(-12,7),radius,false).SequenceEqual(r.AuditEnemies(Cell(-12,7),radius,true)),
                    "敌群筛选及稳定顺序 "+radius);
            foreach(var p in trio) p.contactUntil=Now+1200;
            var boss=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Entity_Reincarnation"),Faction.OfEntities);
            GenSpawn.Spawn(boss,Cell(22,-4),map);
            Check(boss.HostileTo(r.Pawn),"化神邪物敌对");
            var order=JobMaker.MakeJob(JobDefOf.AttackMelee,third);
            order.playerForced=true;
            w.Pawn.jobs.StartJob(order,Verse.AI.JobCondition.InterruptForced);
            Find.CameraDriver.SetRootPosAndSize(Cell(16,-9).ToVector3Shifted(),10);
            stressStart=Now;
        }

        // Keep the controlled firing-range checks. A second fight uses a live
        // Royalty cluster, with a lord and buildings, on a clean copy of ChipStart.
        static CompYunjianziShenji[] squad;
        static int lastRefund,lastDispatch,refunds,dispatches;
        static void StartClusterFight()
        {
            Bind();
            MechClusterSketch sketch=null;
            Rand.PushState(122817);
            try
            {
                for(int i=0;i<12;i++)
                {
                    sketch=MechClusterGenerator.GenerateClusterSketch(2400f,map,startDormant:false,forceNoConditionCauser:true);
                    if(sketch.pawns?.Count>=2)break;
                }
            }
            finally{Rand.PopState();}
            Check(sketch?.pawns?.Count>=2,"原版集群包含机械守军");
            var cluster=MechClusterUtility.SpawnCluster(Cell(20,12),map,sketch,dropInPods:false);
            var attackers=cluster.OfType<Pawn>().Where(p=>p.Spawned && p.HostileTo(pawn)).ToArray();
            int buildings=cluster.OfType<Building>().Count(b=>b.Spawned);
            Check(attackers.Length>=2 && buildings>0,$"集群实际落地 {buildings} 建筑、{attackers.Length} 守军");
            var boss=PawnGenerator.GeneratePawn(PawnKindDef.Named("YJZ_Entity_Reincarnation"),Faction.OfEntities);
            GenSpawn.Spawn(boss,Cell(11,5),map);
            var star=General("Starseer",-2,8);
            var wind=General("Windstep",1,12);
            var ward=General("CloudCommandChip",-2,15);
            squad=new[]{star,wind,ward};
            stressCaster=star.Pawn.thingIDNumber;
            stressStart=Now;
            chipShots=chipFriendlyHits=lastRefund=lastDispatch=refunds=dispatches=0;
            penetrations.Clear();
            chipAmounts.Clear();
            var front=attackers.OrderBy(p=>p.Position.DistanceToSquared(wind.Pawn.Position)).First();
            void Attack(CompYunjianziShenji u,Pawn target,JobDef kind)
            {
                var job=JobMaker.MakeJob(kind,target);
                job.playerForced=true;
                u.Pawn.jobs.StartJob(job,Verse.AI.JobCondition.InterruptForced);
            }
            Attack(star,boss,JobDefOf.AttackStatic);
            Attack(wind,front,JobDefOf.AttackMelee);
            Attack(ward,front,JobDefOf.AttackStatic);
            Find.CameraDriver.SetRootPosAndSize(Cell(10,10).ToVector3Shifted(),18);
        }

        static bool ClusterFight()
        {
            for(int i=0;i<4;i++)
            {
                Find.TickManager.DoSingleTick();
                int refund=squad[0].AuditStars?.nextReturn??0;
                int dispatch=squad[2].AuditWard?.dispatch??0;
                if(refund>lastRefund)
                {
                    if(lastRefund!=0)Check(refund-lastRefund>=360,"集群实战返冷间隔不低于六秒");
                    refunds++;
                    lastRefund=refund;
                }
                if(dispatch>lastDispatch)
                {
                    if(lastDispatch!=0)
                    {
                        Check(dispatch-lastDispatch>=360,"集群实战扰阵间隔不低于六秒");
                        dispatches++;
                    }
                    lastDispatch=dispatch;
                }
            }
            int elapsed=Now-stressStart;
            if(elapsed==120 || elapsed==600)ScreenCapture.CaptureScreenshot(Path.Combine(Folder,$"cluster-{elapsed}.png"));
            if(elapsed<1200)return false;
            Note($"原版集群与永生轮回 {elapsed} 刻，主武器 {chipShots} 发，星陨命中 {penetrations.Count}，返冷 {refunds} 次，扰阵计时 {dispatches} 次");
            Check(chipShots>0 && penetrations.Count>0 && chipFriendlyHits==0,"集群实战主武器与齐射均生效，无星陨误伤");
            Check(squad[1].AuditWind?.ready>stressStart && dispatches>0,"集群实战踏云与扰阵均已启动");
            return true;
        }

        static bool StressTest()
        {
            if(phase==0)
            {
                PrepareChips();
                var h=new Harmony("local.yjz.practice.chipstress");
                h.Patch(AccessTools.Method(typeof(Verb_LaunchProjectile),"TryCastShot"),
                    postfix:new HarmonyMethod(typeof(PracticeRuntime),nameof(TrackPrimary)));
                h.Patch(AccessTools.Method(typeof(JiuxiaoImpact),nameof(JiuxiaoImpact.Apply)),
                    prefix:new HarmonyMethod(typeof(PracticeRuntime),nameof(TrackChip)));
                GameDataSaveLoader.SaveGame("ChipStart");
                StressShot();
                phase=6200;frame=0;return false;
            }
            if(phase==6200)
            {
                if(frame<30)return false;
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"meteor.png"));
                GameDataSaveLoader.SaveGame("JiuxiaoMidFlight");
                Reload(6201,"JiuxiaoMidFlight");return false;
            }
            if(phase==6201)
            {
                Bind();
                CheckFlight();
                Reload(6202,"ChipStart");return false;
            }
            if(phase==6202)
            {
                Bind();
                LiveFire();
                phase=6203;frame=0;return false;
            }
            if(phase==6204)
            {
                StartClusterFight();
                phase=6205;frame=0;return false;
            }
            if(phase==6205)return ClusterFight();
            for(int i=0;i<4;i++)Find.TickManager.DoSingleTick();
            if(Now-stressStart==40 || Now-stressStart==400)
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"squad-"+(Now-stressStart)+".png"));
            if(Now-stressStart<600)return false;
            var field=map.GetComponent<JiuxiaoField>();
            Check(field.units.Any(u=>u.AuditWind?.ready>stressStart),"实战投矛后自动踏云");
            Check(field.units.Any(u=>u.AuditWard?.dispatch>Now),"六秒扰阵时钟续转");
            Check(chipFriendlyHits==0,"实战无星陨误伤");
            Note("三机实战 "+(Now-stressStart)+" 刻，主武器 "+chipShots+" 发，星陨命中 "+penetrations.Count);
            if(!ModsConfig.RoyaltyActive)return true;
            Reload(6204,"ChipStart");return false;
        }
    }
}
