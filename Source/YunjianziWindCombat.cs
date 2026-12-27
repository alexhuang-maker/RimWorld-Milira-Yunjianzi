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
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    internal static class WindDamage
    {
        [ThreadStatic] private static bool payingWind;
        internal struct Hit { public Map map; public CompYunjianziCultivation sword; }
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Thing __instance,ref DamageInfo dinfo,ref DamageWorker.DamageResult __result,out Hit __state)
        {
            __state=default;
            if(__instance is not Pawn p || !p.Spawned || dinfo.Amount<=0 || !dinfo.Def.harmsHealth)return true;
            __state.map=p.Map;
            if(dinfo.Instigator is Pawn attacker)
            {
                if(dinfo.Weapon==YJZDefOf.YJZ_Weapon_Zhuxie && attacker.TryGetComp<CompYunjianziCultivation>() is {} c &&
                    c.WindActive && WindDefs.Enemy(p,attacker))
                {__state.sword=c;c.PrepareWindSword(p,ref dinfo);}
                if(!dinfo.Def.isRanged && (dinfo.Tool!=null || dinfo.Weapon?.IsMeleeWeapon==true || dinfo.WeaponBodyPartGroup!=null))
                    foreach(var caster in p.Map.GetComponent<HolyMap>().casters)
                        if(caster.Parry(p,attacker))
                        {__result=new DamageWorker.DamageResult();return false;}
            }
            var ward=p.health.hediffSet.GetFirstHediffOfDef(WindDefs.YJZ_WindWard);
            if(ward!=null)
            {
                float absorbed=Mathf.Min(dinfo.Amount,ward.Severity);
                if(absorbed>=ward.Severity)p.health.RemoveHediff(ward);else ward.Severity-=absorbed;
                dinfo.SetAmount(dinfo.Amount-absorbed);
                if(dinfo.Amount<=0){__result=new DamageWorker.DamageResult();return false;}
            }
            return true;
        }
        private static void Postfix(Thing __instance,DamageInfo dinfo,DamageWorker.DamageResult __result,Hit __state)
        {
            if(__state.map==null || __result==null || __result.totalDamageDealt<=0 || __instance is not Pawn p)return;
            if(payingWind || WindDefs.IsWindCut(dinfo.Def))return;
            __state.sword?.MarkBySword(p);
            foreach(var c in __state.map.GetComponent<HolyMap>().casters)
            {
                if(!c.WindOrderActive || !c.WindActive || !WindDefs.Related(dinfo.Instigator,c.Pawn))continue;
                float damage = c.WindDamageFor(p,dinfo.Instigator);
                if (damage <= 0f) continue;
                if(!p.Dead && p.Spawned)
                {
                    c.SweepWind(p);
                    Cut(c,p,dinfo.Instigator.DrawPos,damage);
                }
                if(p.Dead || p.Destroyed)c.RelayWind(p);
            }
        }
        internal static void Cut(CompYunjianziCultivation caster,Pawn victim,Vector3 from,float damage,bool vortexHit=false)
        {
            if(payingWind || damage<=0f || victim.Dead || !victim.Spawned || victim.Map!=caster.Pawn.Map)return;
            payingWind=true;
            try
            {
                var fx=victim.Map.GetComponent<WindMap>();
                if(!vortexHit)fx.Shear(victim,from,true);
                fx.Touch(victim.DrawPos,victim.DrawPos-from);
                var type=vortexHit ? WindDefs.YJZ_WindVortex : WindDefs.YJZ_WindCut;
                victim.TakeDamage(new DamageInfo(type,damage,.7f,-1,caster.Pawn));
            }
            finally{payingWind=false;}
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.Kill))]
    internal static class WindRelay
    {
        private static void Prefix(Pawn __instance,out Map __state)=>__state=__instance.Map;
        private static void Postfix(Pawn __instance,Map __state)
        {
            if(__state==null || !__instance.Dead)return;
            foreach(var c in __state.GetComponent<HolyMap>().casters)c.RelayWind(__instance);
        }
    }
    [HarmonyPatch(typeof(Projectile),"CheckForFreeInterceptBetween")]
    internal static class WindIntercept
    {
        private static bool Prefix(Projectile __instance,Vector3 lastExactPos,Vector3 newExactPos,ref bool __result)
        {
            if(__instance is not Bullet || __instance.def.projectile.explosionRadius>0 || __instance.Launcher==null)return true;
            foreach(var c in __instance.Map.GetComponent<HolyMap>().casters)
                if(c.WindActive && c.Bell?.Intercept(c,__instance.Launcher,lastExactPos,newExactPos)==true)
                {__instance.Destroy();__result=true;return false;}
            return true;
        }
    }
    [HarmonyPatch(typeof(ShotReport),nameof(ShotReport.HitReportFor))]
    internal static class WindCover
    {
        static readonly AccessTools.StructFieldRef<ShotReport,float> cover=AccessTools.StructFieldRefAccess<ShotReport,float>("coversOverallBlockChance");
        private static void Postfix(Thing caster,LocalTargetInfo target,ref ShotReport __result)
        {
            if(target.Pawn==null || caster.Map==null)return;
            foreach(var c in caster.Map.GetComponent<HolyMap>().casters)
                if(c.WindActive && c.WindTarget==target.Pawn && c.HasSkill(YunjianziSkills.ClearCover) && WindDefs.Related(caster,c.Pawn))
                {cover(ref __result)*=.5f;return;}
        }
    }
    [HarmonyPatch(typeof(Pawn),"TicksPerMove")]
    internal static class WindMove
    {
        private static void Postfix(Pawn __instance,ref float __result)
        {
            if(!__instance.Spawned || __instance.pather?.Moving!=true)return;
            var dest=__instance.pather.Destination.Cell;
            foreach(var c in __instance.Map.GetComponent<HolyMap>().casters)
            {
                var target=c.WindTarget;
                if(target!=null && c.WindActive && c.HasSkill(YunjianziSkills.EastWind) && HolyLight.Ally(__instance,c.Pawn) &&
                    dest.DistanceToSquared(target.Position)<__instance.Position.DistanceToSquared(target.Position))
                {__result/=(float)1.25;return;}
            }
        }
    }
    [HarmonyPatch(typeof(Pawn_StanceTracker),nameof(Pawn_StanceTracker.SetStance))]
    internal static class WindOpeningStance
    {
        private static void Prefix(Pawn_StanceTracker __instance,Stance newStance)
        {
            if(newStance is not Stance_Busy busy || busy.verb?.CasterPawn is not Pawn p || !p.Spawned)return;
            // Vanilla melee has no wind-up; its first recovery is the adjustable part of the attack.
            if(newStance is not Stance_Warmup && !(newStance is Stance_Cooldown && busy.verb.IsMeleeAttack))return;
            p.TryGetComp<CompYunjianziShenji>()?.QuickStart(busy);
            if (busy.focusTarg.Pawn == null) return;
            foreach(var c in p.Map.GetComponent<HolyMap>().casters)
                if(c.WindActive && c.BorrowOpening(p,busy.focusTarg.Pawn))
                {busy.ticksLeft=Mathf.Max(1,Mathf.RoundToInt(busy.ticksLeft*.7f));break;}
        }
    }
}
