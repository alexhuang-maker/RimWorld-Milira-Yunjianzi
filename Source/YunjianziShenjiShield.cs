using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziShenji
    {
        public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            absorbed = false;
            int now = Find.TickManager.TicksGame;
#if NET10_0_OR_GREATER
            if (TryGuard(dinfo, now))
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

            // EMP does not harm health, so it must be handled before that filter.
            bool emp = dinfo.Def == DamageDefOf.EMP;
            if (!emp && !dinfo.Def.harmsHealth) return;
            bool darkMatter = Cultivation != null && Cultivation.HasSkill(YunjianziSkills.ShenjiDarkShield);
            if (emp && darkMatter)
            {
                absorbed = true;
                dinfo.SetAmount(0f);
                lastShieldHitTick = now;
                return;
            }

            // Absence of isRanged is not evidence of melee: vanilla Bomb and
            // several mod energy attacks omit it. Follow the actual weapon /
            // melee tool metadata, as Milira Imperium's deflector does.
            bool melee = dinfo.Tool != null || dinfo.WeaponBodyPartGroup != null ||
                dinfo.WeaponLinkedHediff != null || dinfo.Weapon?.IsMeleeWeapon == true;
            float cost = emp ? shield : darkMatter ? (melee ? 50f : 20f) : (melee ? 300f : 50f);
            if(!emp)cost/=1+(melee?.04f*Weave(Stitch.Parry):.03f*Weave(Stitch.Deflect));
            shield = Mathf.Max(0f, shield - cost);

            // A deflection is a whole hit, including the hit that depletes the
            // last energy. Never leak a percentage of an arbitrarily large hit.
            // Solar EMP deliberately passes through after disrupting the shield.
            absorbed = !emp;
            if (absorbed) dinfo.SetAmount(0f);
            lastShieldHitTick = now;
            if (shield <= 0f)
            {
                shieldBrokenUntil = now + WeaveDelay(1200,Stitch.Reboot,.04f);
                if(shieldBrokenUntil<now+1200)Cultivation?.TraceWeave(Pawn,Stitch.Reboot);
                TryTriggerCloudCommandBurst();
            }
            if (Pawn != null && Pawn.Spawned)
                FleckMaker.Static(Pawn.Position, Pawn.Map, FleckDefOf.PsycastAreaEffect, .45f);
        }
    }
}
