using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public enum CrowAction { Idle, Rise, Lock, Dive, WellWarning, Well, Swallow, Feathers, Nova, Recovery }
    public class CompProperties_Crow:CompProperties { public CompProperties_Crow():base(typeof(CompCrow)){} }
    public class CompCrow:ThingComp
    {
        public CrowAction action;
        public int started,until,nextSkill,sequence,charge,strikeIndex;
        public bool enraged;
        public Pawn target;
        public IntVec3 aim=IntVec3.Invalid,routeStart=IntVec3.Invalid,routeEnd=IntVec3.Invalid;
        public List<IntVec3> strikes=new List<IntVec3>();
        public List<int> diveHits=new List<int>();
        public Pawn Pawn=>(Pawn)parent;
        int Now=>Find.TickManager.TicksGame;
        public bool Active=>Pawn.Spawned&&!Pawn.Dead&&!Pawn.Downed;
        public bool Airborne=>Active&&action!=CrowAction.Recovery;
        public bool Busy=>action!=CrowAction.Idle;
        public bool Swallowing=>Active&&action==CrowAction.Swallow&&Now<until&&Pawn.stances?.stunner.Stunned!=true;
        public float Height=>action==CrowAction.Rise?Mathf.SmoothStep(0,2,(Now-started)/60f):
            action==CrowAction.Lock?2:action==CrowAction.Dive?Mathf.SmoothStep(2,0,(Now-started)/72f):0;

        // Keep collision and strikes on the original grid. Render the bird
        // and its wake along the continuous route between cell crossings.
        internal Vector3 FlightOffset
        {
            get
            {
                if(action!=CrowAction.Dive||!routeStart.IsValid||!routeEnd.IsValid)return Vector3.zero;
                var point=Vector3.Lerp(routeStart.ToVector3Shifted(),routeEnd.ToVector3Shifted(),(Now-started)/72f);
                var delta=(point-Pawn.Drawer.tweener.TweenedPos).WithY(0);
                return delta.sqrMagnitude<2.25f?delta:Vector3.zero;
            }
        }
        public override void PostExposeData()
        {
            Scribe_Values.Look(ref action,"crowAction");Scribe_Values.Look(ref started,"crowStarted");Scribe_Values.Look(ref until,"crowUntil");
            Scribe_Values.Look(ref nextSkill,"crowNextSkill");Scribe_Values.Look(ref sequence,"crowSequence");Scribe_Values.Look(ref charge,"crowCharge");
            Scribe_Values.Look(ref strikeIndex,"crowStrikeIndex");Scribe_Values.Look(ref enraged,"crowEnraged");Scribe_References.Look(ref target,"crowTarget");
            Scribe_Values.Look(ref aim,"crowAim",IntVec3.Invalid);Scribe_Values.Look(ref routeStart,"crowRouteStart",IntVec3.Invalid);Scribe_Values.Look(ref routeEnd,"crowRouteEnd",IntVec3.Invalid);
            Scribe_Collections.Look(ref strikes,"crowStrikes",LookMode.Value);Scribe_Collections.Look(ref diveHits,"crowDiveHits",LookMode.Value);
            if(Scribe.mode==LoadSaveMode.PostLoadInit){if(strikes==null)strikes=new List<IntVec3>();if(diveHits==null)diveHits=new List<int>();}
        }
        private static GameConditionDef NightDef=>DefDatabase<GameConditionDef>.GetNamed("YJZ_CrowNight");
        private void EnsureNight()
        {
            var manager=Pawn.Map.gameConditionManager;
            var night=NightDef;
            if(!manager.ActiveConditions.Any(condition=>condition.def==night))
                manager.RegisterCondition(GameConditionMaker.MakeConditionPermanent(night));
        }
        public void OnPawnSpawned(bool loaded)
        {
            if(!loaded)nextSkill=Now+180;
            if(Pawn.Spawned && !Pawn.Dead)EnsureNight();
            if(Airborne)Pawn.flight?.StartFlying();
        }
        public override void PostDeSpawn(Map map,DestroyMode mode=DestroyMode.Vanish)
        {
            base.PostDeSpawn(map,mode);
            // Pawn.DeSpawn deregisters the pawn after this callback. Only lift our
            // map-local night when the last living crow has actually gone.
            if(map.mapPawns.AllPawnsSpawned.Any(p=>p!=Pawn && p.Spawned && !p.Dead && p.TryGetComp<CompCrow>()!=null))return;
            var night=NightDef;
            map.gameConditionManager.ActiveConditions.FirstOrDefault(condition=>condition.def==night)?.End();
        }
        public IEnumerable<Pawn> Enemies(float range=40)=>Pawn.Map.mapPawns.AllPawnsSpawned.Where(p=>p!=Pawn&&!p.Dead&&!p.Downed&&p.HostileTo(Pawn)&&p.Position.DistanceTo(Pawn.Position)<=range);
        public bool OpenTarget(Pawn p)=>p!=null&&p.Spawned&&p.Map==Pawn.Map&&!p.Dead&&!p.Downed&&p.HostileTo(Pawn)&&!p.Position.Roofed(Pawn.Map);
        void SetAction(CrowAction value,int duration)
        {
            action=value;started=Now;until=Now+duration;Pawn.pather?.StopDead();
            Pawn.stances?.SetStance(new Stance_Cooldown(duration,new LocalTargetInfo(Pawn.Position),null));
        }
        public void Finish(int recovery=0)
        {
            target=null;charge=0;strikes.Clear();diveHits.Clear();strikeIndex=0;
            if(recovery>0){SetAction(CrowAction.Recovery,recovery);LandSafely();}
            else {action=CrowAction.Idle;until=0;nextSkill=Now+(enraged?360:480);}
        }
        void LandSafely()
        {
            if(!Pawn.Position.Standable(Pawn.Map))
            {
                var cell=Pawn.Map.AllCells.Where(c=>c.Standable(Pawn.Map)).OrderBy(c=>c.DistanceToSquared(Pawn.Position)).DefaultIfEmpty(IntVec3.Invalid).First();
                if(cell.IsValid){Pawn.Position=cell;Pawn.Notify_Teleported(false);}
            }
            Pawn.flight?.ForceLand();
        }
        public bool Begin(CrowAction requested,Pawn victim)
        {
            if(!Active||victim==null||!victim.Spawned||victim.Map!=Pawn.Map||!victim.HostileTo(Pawn))return false;
            if(requested==CrowAction.Rise&&!OpenTarget(victim))return false;
            target=victim;aim=victim.Position;strikeIndex=charge=0;strikes.Clear();diveHits.Clear();
            Pawn.rotationTracker.FaceCell(aim);
            if(requested==CrowAction.Rise)SetAction(CrowAction.Rise,60);
            else if(requested==CrowAction.WellWarning)SetAction(CrowAction.WellWarning,90);
            else if(requested==CrowAction.Swallow)SetAction(CrowAction.Swallow,180);
            else if(requested==CrowAction.Feathers)
            {
                var choices=Enemies(35).Where(p=>GenSight.LineOfSight(Pawn.Position,p.Position,Pawn.Map)).OrderBy(p=>p.Position.DistanceToSquared(aim)).ToList();
                if(choices.Count==0)return false;
                for(int i=0;i<3;i++)strikes.Add(choices[i%choices.Count].Position);
                SetAction(CrowAction.Feathers,150);
            }
            else if(requested==CrowAction.Nova){aim=Pawn.Position;SetAction(CrowAction.Nova,150);}
            else return false;
            return true;
        }
        bool LockRoute()
        {
            if(!OpenTarget(target))return false;
            aim=target.Position;routeStart=Pawn.Position;
            var dir=(aim.ToVector3Shifted()-routeStart.ToVector3Shifted()).normalized;
            if(aim.DistanceTo(routeStart)<4)return false;
            routeEnd=IntVec3.Invalid;
            for(int d=8;d>=2;d--)
            {
                var cell=(aim.ToVector3Shifted()+dir*d).ToIntVec3();
                if(!cell.InBounds(Pawn.Map)||!cell.Standable(Pawn.Map)||cell.Roofed(Pawn.Map))continue;
                // Do not phase through mountains or buildings. Flying over unroofed terrain is allowed.
                if(!GenSight.LineOfSight(routeStart,cell,Pawn.Map))continue;
                routeEnd=cell;break;
            }
            if(!routeEnd.IsValid)return false;
            for(int i=1;i<=5;i++)strikes.Add(Vector3.Lerp(routeStart.ToVector3Shifted(),routeEnd.ToVector3Shifted(),i/6f).ToIntVec3());
            SetAction(CrowAction.Lock,90);return true;
        }
        public override void CompTick()
        {
            if(!Active)return;
            if(Pawn.IsHashIntervalTick(120))EnsureNight();
            if(Pawn.stances?.stunner.Stunned==true){if(Busy)Finish();return;}
            if(!enraged&&Pawn.health.summaryHealth.SummaryHealthPercent<=.5f)
            {
                enraged=true;BossVfx.Emit(Pawn.Map,BossVfxKind.CrowPhase,Pawn.DrawPos,Pawn.DrawPos,3,75,0,Pawn);
                Messages.Message("吞日乌皇的角根崩裂，黑日开始坍缩。",Pawn,MessageTypeDefOf.ThreatBig);
            }
            if(Airborne&&!Pawn.Flying)Pawn.flight?.StartFlying();
            if(action==CrowAction.Idle)
            {
                if(Now<nextSkill||!Pawn.IsHashIntervalTick(30))return;
                var enemies=Enemies().Where(p=>GenSight.LineOfSight(Pawn.Position,p.Position,Pawn.Map)).ToList();
                if(enemies.Count==0)return;
                CrowAction skill=new[]{CrowAction.Rise,CrowAction.WellWarning,CrowAction.Swallow,CrowAction.Feathers,CrowAction.Nova}[sequence++%(enraged?5:4)];
                var victim=(skill==CrowAction.Rise?enemies.Where(OpenTarget):enemies).OrderBy(p=>p.Position.DistanceToSquared(Pawn.Position)).FirstOrDefault();
                if(victim==null||!Begin(skill,victim))nextSkill=Now+120;
                return;
            }
            Pawn.pather?.StopDead();
            if((action==CrowAction.WellWarning||action==CrowAction.Well)&&(Now-started)%8==0)
            {
                // Reuse Milira's gravitational-trap distortion. Repeated contractions mark a sustained well.
                var def=DefDatabase<FleckDef>.GetNamed("YJZ_CrowGravityDistortion");
                var data=FleckMaker.GetDataStatic(aim.ToVector3Shifted(),Pawn.Map,def,(enraged?6f:5f)/6f);
                data.instanceColor=new Color(1,1,1,action==CrowAction.WellWarning?.4f:1f);
                Pawn.Map.flecks.CreateFleck(data);
            }
            if(action==CrowAction.Rise&&Now>=until){if(!LockRoute())Finish(60);return;}
            if(action==CrowAction.Lock&&Now>=until)
            {
                if(!OpenTarget(target)||!GenSight.LineOfSight(routeStart,routeEnd,Pawn.Map)){Finish(60);return;}
                SetAction(CrowAction.Dive,72);return;
            }
            if(action==CrowAction.Dive)
            {
                float t=Mathf.Clamp01((Now-started)/72f);
                IntVec3 cell=Vector3.Lerp(routeStart.ToVector3Shifted(),routeEnd.ToVector3Shifted(),t).ToIntVec3();
                if(!cell.InBounds(Pawn.Map)||cell.GetEdifice(Pawn.Map)?.def.Fillage==FillCategory.Full){Finish(90);return;}
                if(cell!=Pawn.Position)
                {
                    Pawn.rotationTracker.FaceCell(routeEnd);
                    Pawn.Position=cell;
                    // The route is already interpolated. Don't accumulate a second
                    // spring behind it, or the body snaps back on landing.
                    Pawn.Notify_Teleported(endCurrentJob:false,resetTweenedPos:true);
                }
                if((Now-started)%4==0)
                {
                    var point=Pawn.DrawPos+FlightOffset;
                    BossVfx.Emit(Pawn.Map,BossVfxKind.CrowWake,point+new Vector3(0,0,Height),point,5.4f*(1-Height*.12f),24,0,Pawn);
                }
                while(strikeIndex<strikes.Count&&t>=(strikeIndex+1)/6f)Impact(strikes[strikeIndex++],1.8f,enraged?42:34,true,true);
                if(Now>=until)Finish(90);return;
            }
            if(action==CrowAction.WellWarning&&Now>=until){SetAction(CrowAction.Well,300);return;}
            if(action==CrowAction.Well)
            {
                if((Now-started)%30==0)Pull(aim,enraged?6:5);
                if((Now-started)%60==0)Impact(aim,1.3f,enraged?14:10);
                if(Now>=until)Finish();return;
            }
            if(action==CrowAction.Swallow&&Now>=until)
            {
                foreach(var p in Enemies(12).Where(p=>InFront(p.DrawPos)&&GenSight.LineOfSight(Pawn.Position,p.Position,Pawn.Map)).ToList())
                    p.TakeDamage(new DamageInfo(DamageDefOf.Blunt,22+charge*5,.65f,-1,Pawn));
                BossVfx.Emit(Pawn.Map,BossVfxKind.CrowExhale,Pawn.DrawPos,aim.ToVector3Shifted(),charge,42,0,Pawn);Finish(90);return;
            }
            if(action==CrowAction.Feathers)
            {
                while(strikeIndex<strikes.Count&&Now-started>=90+strikeIndex*30)Impact(strikes[strikeIndex++],2,enraged?38:30);
                if(Now>=until)Finish();return;
            }
            if(action==CrowAction.Nova)
            {
                if(Now-started>=60&&(Now-started)%30==0)Pull(aim,9);
                if(Now>=until){Impact(aim,3.5f,65);Finish(150);}return;
            }
            if(action==CrowAction.Recovery&&Now>=until)Finish();
        }
        void Pull(IntVec3 center,float radius)
        {
            foreach(var p in Enemies(50).Where(p=>p.Position.DistanceTo(center)<=radius&&p.Position!=center).ToList())
            {
                if(!GenSight.LineOfSight(center,p.Position,Pawn.Map))continue;
                var next=p.Position+new IntVec3(Math.Sign(center.x-p.Position.x),0,Math.Sign(center.z-p.Position.z));
                if(!next.InBounds(Pawn.Map)||!next.Standable(Pawn.Map)||next.GetFirstPawn(Pawn.Map)!=null||!GenSight.LineOfSight(p.Position,next,Pawn.Map))continue;
                p.Position=next;p.Notify_Teleported(false);
            }
        }
        void Impact(IntVec3 center,float radius,float amount,bool roofsProtect=false,bool once=false)
        {
            if(!center.InBounds(Pawn.Map)||(roofsProtect&&center.Roofed(Pawn.Map)))return;
            foreach(var p in Enemies(60).Where(p=>p.Position.DistanceTo(center)<=radius&&(!roofsProtect||!p.Position.Roofed(Pawn.Map))&&GenSight.LineOfSight(center,p.Position,Pawn.Map)).ToList())
            {
                if(once&&diveHits.Contains(p.thingIDNumber))continue;
                if(once)diveHits.Add(p.thingIDNumber);
                p.TakeDamage(new DamageInfo(DamageDefOf.Blunt,amount,.65f,-1,Pawn));
            }
            BossVfx.Emit(Pawn.Map,action==CrowAction.Well?BossVfxKind.WellBeat:action==CrowAction.Nova?BossVfxKind.CrowNova:BossVfxKind.FeatherImpact,center.ToVector3Shifted(),center.ToVector3Shifted(),radius,action==CrowAction.Nova?75:42,0,Pawn);
        }
        public bool InFront(Vector3 at)
        {
            var facing=aim.ToVector3Shifted()-Pawn.Position.ToVector3Shifted();facing.y=0;
            var dir=at-Pawn.Position.ToVector3Shifted();dir.y=0;
            return facing.sqrMagnitude>.01f&&Vector3.Dot(facing.normalized,dir.normalized)>=.5f;
        }
        public bool Intercept(Projectile projectile,Vector3 previous,Vector3 next)
        {
            if(!Swallowing||projectile.Launcher==null||!projectile.Launcher.HostileTo(Pawn))return false;
            Vector3 center=Pawn.Position.ToVector3Shifted(),a=previous-center,b=next-center;a.y=b.y=0;
            Vector3 delta=b-a;float len=delta.sqrMagnitude;if(len<.00001f)return false;
            float t=Mathf.Clamp01(-Vector3.Dot(a,delta)/len);Vector3 near=a+delta*t;
            if(near.sqrMagnitude>49||Vector3.Dot(a,delta)>=0)return false;
            // First segment/radius intersection, including projectiles fired inside the sector.
            float hit=0;float disc=Mathf.Pow(Vector3.Dot(a,delta),2)-len*(a.sqrMagnitude-49);
            if(a.sqrMagnitude>49)hit=(-Vector3.Dot(a,delta)-Mathf.Sqrt(Mathf.Max(0,disc)))/len;
            var at=Vector3.Lerp(previous,next,Mathf.Clamp01(hit));
            if(!InFront(at)||!GenSight.LineOfSight(Pawn.Position,at.ToIntVec3(),Pawn.Map))return false;
            charge=Math.Min(8,charge+1);BossVfx.Emit(Pawn.Map,BossVfxKind.CrowAbsorb,at,BossVfx.Mouth(this),1,24,0,Pawn);return true;
        }
        public override void PostPreApplyDamage(ref DamageInfo dinfo,out bool absorbed)
        {absorbed=false;if(action==CrowAction.Recovery)dinfo.SetAmount(dinfo.Amount*1.35f);}
        public override string CompInspectStringExtra()
        {
            string[] labels={"低空游猎","振翼升空","锁定露天目标 · 航线已固定","黑日俯冲","引力井即将形成","引力井","吞光之喙","黑羽落星","黑日崩落","落地喘息 · 承伤提高35%"};
            return (enraged?"黑日坍缩 · 第二阶段\n":"")+labels[(int)action]+(action==CrowAction.Swallow?$" · 吞噬 {charge}/8":"");
        }
        public override void PostDraw()
        {BossVfx.DrawCrow(this);}
    }
    public class JobGiver_YunjianziCrow:ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            var c=pawn.TryGetComp<CompCrow>();if(c==null||!c.Active)return null;
            if(c.Busy)return JobMaker.MakeJob(JobDefOf.Wait,Math.Max(30,c.until-Find.TickManager.TicksGame));
            var enemy=c.Enemies(70).OrderBy(p=>p.Position.DistanceToSquared(pawn.Position)).FirstOrDefault();if(enemy==null)return null;
            if(enemy.Position.DistanceTo(pawn.Position)<3)return null;
            var cells=GenRadial.RadialCellsAround(enemy.Position,12,true).Where(x=>x.InBounds(pawn.Map)&&x.Standable(pawn.Map)&&!x.Roofed(pawn.Map)&&x.DistanceTo(enemy.Position)>=7&&GenSight.LineOfSight(x,enemy.Position,pawn.Map)&&pawn.CanReach(x,PathEndMode.OnCell,Danger.Deadly)).ToList();
            if(cells.Count==0)return null;var job=JobMaker.MakeJob(JobDefOf.Goto,cells.RandomElement());job.flying=true;job.expiryInterval=150;job.checkOverrideOnExpire=true;return job;
        }
    }
    public class CompProperties_CrowMaw:CompProperties_ProjectileInterceptor
    {public CompProperties_CrowMaw(){compClass=typeof(CompCrowMaw);radius=7;hitPoints=-1;interceptGroundProjectiles=interceptAirProjectiles=true;}}
    public class CompCrowMaw:CompProjectileInterceptor
    {public override void PostDraw(){}public override string CompInspectStringExtra()=>null;}
    [HarmonyPatch(typeof(CompProjectileInterceptor),nameof(CompProjectileInterceptor.CheckIntercept))]
    public static class CrowProjectileMaw
    {
        static bool Prefix(CompProjectileInterceptor __instance,Projectile projectile,Vector3 lastExactPos,Vector3 newExactPos,ref bool __result)
        {if(!(__instance is CompCrowMaw))return true;__result=__instance.parent.TryGetComp<CompCrow>()?.Intercept(projectile,lastExactPos,newExactPos)==true;return false;}
    }
    [HarmonyPatch(typeof(CompProjectileInterceptor),"Active",MethodType.Getter)]
    public static class CrowMawActive
    {static bool Prefix(CompProjectileInterceptor __instance,ref bool __result){if(!(__instance is CompCrowMaw))return true;__result=__instance.parent.TryGetComp<CompCrow>()?.Swallowing==true;return false;}}
    [HarmonyPatch(typeof(Pawn_FlightTracker),nameof(Pawn_FlightTracker.FlightTick))]
    public static class CrowFlightDuration
    {static void Prefix(Pawn ___pawn,ref int ___flyingTicks){if(___pawn.TryGetComp<CompCrow>()?.Airborne==true)___flyingTicks=-1;}}
    [HarmonyPatch(typeof(Pawn_FlightTracker),nameof(Pawn_FlightTracker.Notify_JobStarted))]
    public static class CrowFlightJobs
    {static bool Prefix(Pawn ___pawn,Job job){if(___pawn.TryGetComp<CompCrow>()?.Airborne!=true)return true;job.flying=true;return false;}}
    [HarmonyPatch(typeof(Pawn_FlightTracker),nameof(Pawn_FlightTracker.ForceLand))]
    public static class CrowFlightLanding
    {static bool Prefix(Pawn ___pawn)=>___pawn.TryGetComp<CompCrow>()?.Airborne!=true;}
    [HarmonyPatch(typeof(Pawn_FlightTracker),"get_CanFlyNow")]
    public static class CrowFlightRecovery
    {static void Postfix(Pawn ___pawn,ref bool __result){if(___pawn.TryGetComp<CompCrow>()?.action==CrowAction.Recovery)__result=false;}}
    public class PawnRenderNodeWorker_Crow:PawnRenderNodeWorker_YunjianziEntity
    {
        public override Vector3 OffsetFor(PawnRenderNode node,PawnDrawParms parms,out Vector3 pivot)
        {
            var result=base.OffsetFor(node,parms,out pivot);
            var c=parms.pawn.TryGetComp<CompCrow>();
            if(c?.Active==true&&!parms.flags.FlagSet(PawnRenderFlags.Portrait))
                result+=c.FlightOffset+new Vector3(0,0,c.Height);
            return result;
        }
        public override Vector3 ScaleFor(PawnRenderNode node,PawnDrawParms parms)
        {var result=base.ScaleFor(node,parms);var c=parms.pawn.TryGetComp<CompCrow>();return c?.Active==true&&!parms.flags.FlagSet(PawnRenderFlags.Portrait)?result*(1-c.Height*.12f):result;}
    }
}
