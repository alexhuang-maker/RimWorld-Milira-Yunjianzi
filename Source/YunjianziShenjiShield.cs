using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // The hull, equipment and weave callbacks remain exclusive to actual Shenji.
    internal static class ShenjiDeflection
    {
        internal const int RebootTicks = 1200;
        internal static int Tier(CompYunjianziCultivation c) =>
            c?.HasSkill(YunjianziSkills.ShenjiShield) != true ? 0 :
            c.HasSkill(YunjianziSkills.ShenjiDarkShield) ? 2 : 1;
        internal static float Capacity(int tier) => tier == 2 ? 2000f : tier == 1 ? 600f : 0f;
        internal static float Recharge(float maximum) => maximum / 40f;

        // Call only while the shield has energy. The last point deflects a whole hit.
        internal static bool Block(Pawn pawn, ref DamageInfo dinfo, bool dark, ref float energy,
            ref int lastHit, int now, CompYunjianziShenji gear = null)
        {
            bool emp = dinfo.Def == DamageDefOf.EMP;
            if (!emp && !dinfo.Def.harmsHealth) return false;
            lastHit = now;
            if (emp && dark)
            {
                dinfo.SetAmount(0f);
                return true;
            }

            // Bomb and several mod energy attacks omit isRanged. Only explicit
            // melee metadata should apply the higher melee cost.
            bool melee = dinfo.Tool != null || dinfo.WeaponBodyPartGroup != null ||
                dinfo.WeaponLinkedHediff != null || dinfo.Weapon?.IsMeleeWeapon == true;
            float cost = emp ? energy : dark ? (melee ? 50f : 20f) : (melee ? 300f : 50f);
            if (!emp && gear != null)
            {
                cost /= 1f + (melee ? .04f * gear.Weave(Stitch.Parry) : .03f * gear.Weave(Stitch.Deflect));
                cost = gear.WindShieldCost(dinfo,now,cost,melee);
                if (gear.ProtectShield(dinfo,now,cost,melee))
                {
                    dinfo.SetAmount(0f);
                    return true;
                }
            }
            energy = Mathf.Max(0f, energy - cost);
            if (!emp) dinfo.SetAmount(0f);
            if (pawn?.Spawned == true)
                FleckMaker.Static(pawn.Position, pawn.Map, FleckDefOf.PsycastAreaEffect, .45f);
            return !emp;
        }
    }

    public sealed partial class CompYunjianziShenji
    {
        public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            absorbed = false;
            int now = Find.TickManager.TicksGame;
#if NET10_0_OR_GREATER
            if (TryGuard(dinfo, now) || GuardProjection(dinfo,now) || TryFlagGuard(dinfo,now))
            {
                absorbed = true;
                dinfo.SetAmount(0f);
                return;
            }
#endif
            if (dinfo.Def == null || dinfo.Amount <= 0f) return;
            if (shield <= 0 || ShieldMax <= 0 || now < shieldBrokenUntil)
            {
                WeaveArmor(ref dinfo);
                if (dinfo.Def.harmsHealth && dinfo.Def != DamageDefOf.EMP &&
                    dinfo.Instigator is Pawn attacker && attacker.TryGetComp<CompYunjianziEntity>()?.residenceRaider == true)
                    absorbed = Cultivation?.CoverRetreat(Pawn, attacker, ref dinfo, now) == true;
                return;
            }

            absorbed = ShenjiDeflection.Block(Pawn, ref dinfo, RequiredShieldModelVersion == 2,
                ref shield, ref lastShieldHitTick, now, this);
            if (shield <= 0f)
            {
                shieldBrokenUntil = now + WeaveDelay(ShenjiDeflection.RebootTicks,Stitch.Reboot,.04f);
                if(shieldBrokenUntil<now+ShenjiDeflection.RebootTicks)Cultivation?.TraceWeave(Pawn,Stitch.Reboot);
                TryTriggerCloudCommandBurst();
            }
        }
    }
}
