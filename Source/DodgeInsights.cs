using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // The dodge branch of TryCastShot alone selects SoundDodge. Neither
    // ordinary misses nor shield absorption go through this method.
    [HarmonyPatch(typeof(Verb_MeleeAttack), "SoundDodge")]
    static class Patch_YJZ_DodgeInsights
    {
        static void Postfix(Verb_MeleeAttack __instance, Thing target)
        {
            if (target is Pawn defender && __instance.CasterPawn is Pawn attacker)
                defender.TryGetComp<CompYunjianziCultivation>()?.AfterDodge(attacker);
        }
    }

    // Roll only at a terminal event. A committed interception always
    // consumes the projectile, even if the dodge fails. Bullets that fly
    // through to Impact use the actual victim, including stray hits.
    [HarmonyPatch(typeof(Bullet), "Impact")]
    internal static class YJZBulletDodge
    {
        static readonly Func<Projectile,Thing,bool> CanHit =
            AccessTools.MethodDelegate<Func<Projectile,Thing,bool>>(AccessTools.Method(typeof(Projectile),"CanHit"));

        internal static float Chance(Pawn p) => Mathf.Clamp01(p.GetStatValue(StatDefOf.MeleeDodgeChance));

        internal static bool BeforeInterception(Projectile shot) =>
            shot is Bullet && shot.usedTarget.Thing is Pawn p && CanHit(shot,p) && TryDodge(shot,p);

        [HarmonyPriority(Priority.Last)]
        static bool Prefix(Bullet __instance, Thing hitThing, bool blockedByShield) =>
            blockedByShield || hitThing is not Pawn p || !TryDodge(__instance,p);

        static bool TryDodge(Projectile shot, Pawn defender)
        {
            if (!shot.Spawned || !defender.Spawned || defender.Map!=shot.Map ||
                shot.def.projectile.flyOverhead || shot.def.projectile.explosionRadius>0 ||
                defender.Dead || defender.Downed || !defender.Awake() || defender.stances?.stunner?.Stunned==true)
                return false;
            var c=defender.TryGetComp<CompYunjianziCultivation>();
            var source=shot.Launcher;
            if (c?.IsYunjianzi!=true || !LinkEffects.Enemy(source,defender) || !Rand.Chance(Chance(defender)))
                return false;

            // Consume the whole shot before starting counterattacks. Its
            // primary damage, extra damage and stagger must all be skipped.
            shot.Destroy();
            MoteMaker.ThrowText(defender.DrawPos,defender.Map,"TextMote_Dodge".Translate(),1.9f);
            c.AfterDodge(source);
            return true;
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        internal void AfterDodge(Thing attacker)
        {
            if (IsYunjianzi && Pawn.Spawned && !Pawn.Downed && LinkEffects.Enemy(attacker,Pawn))
                InvokeTraits(Omen.Dodge, attacker as Pawn, point:attacker.Position.ToVector3Shifted(), dodgeSource:attacker);
        }

        bool DodgeGift(Thing attacker, Vector3 origin, Insight x)
        {
            int n=x.amount;
            switch(x.id)
            {
                case Stitch.ParryReturn:
                    return LinkEffects.Cut(Pawn,attacker,n,Pawn.DrawPos);
                case Stitch.ParrySplit:
                    bool hit=false;
                    foreach (var p in LinkEffects.Foes(Pawn,origin.ToIntVec3(),5)
                        .Where(p=>p!=attacker).Take(3).ToArray())
                        hit |= LinkEffects.Cut(Pawn,p,n,origin);
                    return hit;
                case Stitch.ParryEscort:
                    if (!LinkEffects.Enemy(attacker,Pawn)) return false;
                    var escort=LinkEffects.Machines(Pawn).Where(p=>p.Position.InHorDistOf(Pawn.Position,12)
                        && GenSight.LineOfSight(p.Position,attacker.Position,p.Map))
                        .OrderBy(p=>p.Position.DistanceToSquared(Pawn.Position)).FirstOrDefault();
                    return escort!=null && LinkEffects.Cut(escort,attacker,n,escort.DrawPos);
                case Stitch.ParryCover:
                    var friend=Pawn.Map.mapPawns.AllPawnsSpawned.Where(p=>p!=Pawn && HolyLight.Ally(p,Pawn)
                        && p.Position.InHorDistOf(Pawn.Position,9) && !p.health.hediffSet.HasHediff(LinkDefs.YJZ_LinkCover))
                        .Select(p=>(p,ratio:LinkEffects.ShieldRatio(p))).Where(x=>x.ratio>=0)
                        .OrderBy(x=>x.ratio).Select(x=>x.p).FirstOrDefault();
                    if(friend==null)return false;
                    HolyLight.SetTimed(friend,LinkDefs.YJZ_LinkCover,1,360);
                    HolyLight.Sparks(friend,4);
                    return true;
                case Stitch.ParryTrap:
                    if(attacker is not Pawn enemy || !LinkEffects.Enemy(enemy,Pawn))return false;
                    CompWindBell.Bind(enemy,n);
                    return true;
                case Stitch.ParryVeil:
                    HolyLight.SetTimed(Pawn,LinkDefs.YJZ_LinkVeil,1,n);
                    return true;
                case Stitch.ParryBreeze:
                    foreach (var p in Pawn.Map.mapPawns.AllPawnsSpawned)
                        if (HolyLight.Ally(p,Pawn) && p.Position.InHorDistOf(Pawn.Position,6))
                            HolyLight.SetTimed(p,LinkDefs.YJZ_LinkBreeze,1,n);
                    return true;
                case Stitch.ParryCircle:
                    LinkEffects.Pulse(Pawn,n);
                    return true;
                default:return false;
            }
        }
    }

    static partial class LinkEffects
    {
        internal static bool Enemy(Thing t, Pawn owner) => t?.Spawned==true &&
            t.Map==owner.Map && t.HostileTo(owner) && !(t is Pawn { Dead:true });

        internal static IEnumerable<Pawn> Foes(Pawn owner, IntVec3 cell, float radius) =>
            owner.Map.mapPawns.AllPawnsSpawned.Where(p=>Enemy(p,owner) && !p.Downed &&
                p.Position.InHorDistOf(cell,radius) && GenSight.LineOfSight(cell,p.Position,p.Map))
                .OrderBy(p=>p.Position.DistanceToSquared(cell)).ThenBy(p=>p.thingIDNumber);

        internal static IEnumerable<Pawn> Machines(Pawn owner) => owner.Map.mapPawns.AllPawnsSpawned
            .Where(p=>!p.Downed && HolyLight.Ally(p,owner) && p.TryGetComp<CompYunjianziShenji>()?.IsBoundTo(owner)==true);

        // A follow-up has no weapon tag or verb. It cannot call the
        // sword-hit passives recursively or change the attacker's job.
        internal static bool Cut(Pawn owner, Thing target, int damage, Vector3 from)
        {
            if(!owner.Spawned || !Enemy(target,owner))return false;
            SuimingFX.SwordCut(owner.Map,target.DrawPos,from);
            target.TakeDamage(new DamageInfo(DamageDefOf.Cut,damage,.8f,-1f,owner));
            return true;
        }

        internal static void Pulse(Pawn center,int steps)
        {
            var cell=center.Position;
            center.Map.GetComponent<WaterMap>().CrestAt(cell,4,0);
            foreach(var p in Foes(center,cell,4).ToArray()) WaterSurge.Push(p,cell,steps);
        }
    }
}
