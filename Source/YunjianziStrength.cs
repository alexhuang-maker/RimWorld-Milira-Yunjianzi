using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed class YunjianziStrengthSettings : ModSettings
    {
        internal const int DefaultPercent = 30;
        internal const int DefaultDamagePercent = 40;
        internal int recovery = DefaultPercent, practice = DefaultPercent,
            pool = DefaultPercent, damage = DefaultDamagePercent;

        public override void ExposeData()
        {
            base.ExposeData();
            Percent(ref recovery, "baseRecoveryPercent");
            Percent(ref practice, "basePracticePercent");
            Percent(ref pool, "poolGatherPercent");
            Percent(ref damage, "baseDamagePercent", DefaultDamagePercent);
        }

        private static void Percent(ref int value, string key, int defaultValue = DefaultPercent)
        {
            Scribe_Values.Look(ref value, key, defaultValue);
            if (Scribe.mode == LoadSaveMode.LoadingVars) value = Mathf.Clamp(value, 10, 200);
        }

        internal void ResetDefaults()
        {
            recovery = practice = pool = DefaultPercent;
            damage = DefaultDamagePercent;
        }

        internal void SetAll(int value) => recovery = practice = pool = damage = value;
    }

    // Apply these only to base values. Never rescale stored progress, a percentage
    // bonus, an already modified sword hit, or damage copied from a previous hit.
    internal static class YunjianziStrength
    {
        internal static YunjianziStrengthSettings Settings { get; set; } = new YunjianziStrengthSettings();
        internal static float Recovery => Settings.recovery / 100f;
        internal static float Practice => Settings.practice / 100f;
        internal static float PoolPerHour => 20f * (Settings.pool / 100f);
        internal static float Damage(float basis) => basis * (Settings.damage / 100f);
        internal static int Blast(float basis) => Mathf.Max(1, Mathf.RoundToInt(Damage(basis)));

        // Native melee carries a race or weapon Def. Custom spells and flat
        // affix cuts carry neither. A shenji explosion/beam can omit the gun.
        internal static bool IsUnitAttack(Pawn source, CompYunjianziShenji machine, DamageInfo hit)
        {
            if (machine != null)
                return hit.Weapon != null || hit.Def == DamageDefOf.Bomb ||
                       hit.Def.defName is "YJZ_ShenjiRadiance" or "Milira_PlasmaBomb";
            return hit.Weapon != null && (hit.Weapon == source.def || hit.Weapon.IsMeleeWeapon) &&
                (source is MingshengGuardian || source.TryGetComp<CompThunderBeast>() != null ||
                 source.TryGetComp<CompYunjianziSkyWyvern>() != null);
        }
    }

    public sealed partial class YunjianziLegacyDefLoader
    {
        public override string SettingsCategory() => "米莉拉私人拓展 · 云间子";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var s = YunjianziStrength.Settings;
            var list = new Listing_Standard();
            list.Begin(inRect);
            list.Label("云间子 · 基础强度");
            list.Label("100% 为调整前的数值。调整后对所有存档生效，保留当前进度、境界上限、词条和装备加成。");
            list.GapLine();
            void Scale(string label, ref int value)
            {
                list.Label($"{label}    {value}%");
                value = Mathf.RoundToInt(list.Slider(value, 10f, 200f) / 5f) * 5;
                list.Gap(5f);
            }
            Scale("回灵   ·   自然恢复、打坐和抚筝回灵", ref s.recovery);
            Scale("修为积累   ·   满灵修行与击杀的基础收益", ref s.practice);
            Scale("池灵积蓄   ·   聚元池运转时的自然积蓄", ref s.pool);
            Scale("基础伤害   ·   剑诀、道途、神机、召唤与洞府防御", ref s.damage);
            list.GapLine();
            list.Label($"不计加成时，每小时日常回灵 {5f * YunjianziStrength.Recovery:0.##}%，戒备回灵 {2f * YunjianziStrength.Recovery:0.##}%，每座聚元池积蓄 {YunjianziStrength.PoolPerHour:0.##} 点池灵。");
            list.Label("各项上限、技能消耗、丹药固定收益、敌方强度均保持原值。");
            list.Gap(6f);
            var buttons = list.GetRect(34f);
            buttons.width = (buttons.width - 12f) / 2f;
            if (Widgets.ButtonText(buttons, $"恢复默认  ·  伤害 {YunjianziStrengthSettings.DefaultDamagePercent}%  其余 {YunjianziStrengthSettings.DefaultPercent}%")) s.ResetDefaults();
            buttons.x += buttons.width + 12f;
            if (Widgets.ButtonText(buttons, "原有强度  ·  全部 100%")) s.SetAll(100);
            list.End();
        }
    }
}
