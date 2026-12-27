using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal static class ElementSkillArt
    {
        private static readonly Dictionary<string, string> files = new Dictionary<string, string>
        {
            { YunjianziSkills.SummonZhuxie, "SummonZhuxie" }, { YunjianziSkills.BlinkStrike, "BlinkStrike" },
            { YunjianziSkills.SwordRain, "SwordRain" }, { YunjianziSkills.ShenjiSummon, "SummonShenji" },
            { YunjianziSkills.ArrayCore, "ImmortalArray" }, { YunjianziSkills.ArrayTeleport, "ArrayTeleport" },
            { YunjianziSkills.ArrayStorm, "ThunderWind" },
            { YunjianziSkills.FireVolley, "FireVolley" }, { YunjianziSkills.MeteorRain, "MeteorRain" },
            { YunjianziSkills.FlameEcho, "FireEcho" }, { YunjianziSkills.Wave, "WaterWave" },
            { YunjianziSkills.Prayer, "HolyPrayer" }, { YunjianziSkills.Guard, "HolyGuard" },
            { YunjianziSkills.Wish, "GreatWish" }, { YunjianziSkills.WindOrder, "WindOrder" },
            { YunjianziSkills.WindChorus, "WindChorus" }
        };
        private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        internal static Texture2D For(string id)
        {
            if (!files.TryGetValue(id, out var name)) return null;
            if (!cache.TryGetValue(id, out var art))
                cache[id] = art = ContentFinder<Texture2D>.Get("Yunjianzi/UI/Abilities/" + name);
            return art;
        }
    }

    // Handle the toggle before the vanilla disabled-command check, including during cooldown.
    internal sealed class Command_ElementCycle : Command_Action
    {
        internal Action Toggle;
        internal string Status;
        public override string TopRightLabel => Status;
        protected override GizmoResult GizmoOnGUIInt(Rect bounds, GizmoRenderParms parms)
        {
            var input = Event.current;
            if (input != null && input.type == EventType.MouseDown && input.button == 1 &&
                bounds.Contains(input.mousePosition))
            {
                Toggle();
                input.Use();
                return new GizmoResult(GizmoState.Mouseover, null);
            }
            return base.GizmoOnGUIInt(bounds, parms);
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        private bool autoFireVolley, autoWaterWave;
        private void ExposeCastPreferences()
        {
            ExposeBattleChoices();
            Scribe_Values.Look(ref autoFireVolley, "suimingAutoVolley");
            Scribe_Values.Look(ref autoWaterWave, "waterAutoWave");
        }
        private bool CanCastElement => Pawn.Spawned && !Pawn.Dead && !Pawn.Downed && Pawn.Awake() &&
            Pawn.stances?.stunner.Stunned != true;
        private bool CanCycleElement => !Praying && CanCastElement && Pawn.Drafted && Pawn.Faction == Faction.OfPlayer && !Pawn.InMentalState;
        private static string CombatSeconds(int ticks) => (Mathf.CeilToInt(Math.Max(0,ticks)/6f)*.1f).ToString("0.0") + " 秒";
        private static string CooldownText(int ready) => "冷却剩余 " + CombatSeconds(ready-HolyLight.Now);
        // Scale with earned capacity, never with remaining energy or the next realm cap.
        private int ScaledCost(int minimum, double percent) =>
            Math.Max(minimum, (int)Math.Ceiling(EnergyMax * percent / 100d));

        internal int ElementCost(string id)
        {
            switch (id)
            {
                case YunjianziSkills.ArrayCore: return (int)DomainCost;
                case YunjianziSkills.ArrayTeleport: return ScaledCost(100, 3);
                case YunjianziSkills.ArrayStorm: return ScaledCost(500, 7);
                case YunjianziSkills.BlinkStrike: return ScaledCost(20, 2.5);
                case YunjianziSkills.SwordRain: return ScaledCost(80, 8);
                case YunjianziSkills.FireVolley:
                    return 4 + Math.Max(1, orbitStars) * Math.Max(3, Mathf.CeilToInt(EnergyMax * .01f));
                case YunjianziSkills.Ocean: return Math.Max(12, Mathf.CeilToInt(EnergyMax * .10f));
                case YunjianziSkills.Wave:
                    float fraction = HasSkill(YunjianziSkills.HighTide) ? .08f : .06f;
                    return Math.Max(12, Mathf.CeilToInt(EnergyMax * fraction));
                case YunjianziSkills.MeteorRain: return Math.Max(80, Mathf.CeilToInt(EnergyMax * .04f));
                case YunjianziSkills.FlameEcho: return Math.Max(120, Mathf.CeilToInt(EnergyMax * .05f));
                case YunjianziSkills.Guard: return Math.Max(60, Mathf.CeilToInt(EnergyMax * .025f));
                case YunjianziSkills.Wish: return Math.Max(180, Mathf.CeilToInt(EnergyMax * .06f));
                default: return 0;
            }
        }
        private void DescribeCast(Command_Action cmd, string id)
        {
            int cost = ElementCost(id);
            if (cost == 0) return;
            cmd.defaultDesc += "\n\n施放消耗 " + cost + " 点灵力。";
            if (Energy + .001f < cost) cmd.Disable("灵力不足，需要 " + cost + " 点。");
        }
        private Command_ElementCycle FollowCommand(string label,string id,string desc,string mode,bool enabled,
            Action toggle,Action cast,int ready=0)
        {
            var cmd=new Command_ElementCycle
            {
                defaultLabel=label, Status=enabled ? mode : null,
                defaultDesc=desc+"\n左键施放，右键切换「"+mode+"」。当前"+(enabled ? "已开启。" : "已关闭。"),
                icon=ElementSkillArt.For(id), Toggle=toggle, action=cast
            };
            if(id==YunjianziSkills.FlameEcho || id==YunjianziSkills.Guard)
                cmd.defaultDesc+="\n联动沿用技能自身消耗和冷却。"+FollowUpReserveTip;
            DescribeCast(cmd,id);
            if(!CanCastElement)cmd.Disable("需要清醒且能行动。");
            else if(ready>HolyLight.Now)cmd.Disable(CooldownText(ready));
            return cmd;
        }

        private Command_ElementCycle CycleCommand(string label, string id, string desc, bool enabled, Action toggle, Action cast)
        {
            var cmd = new Command_ElementCycle
            {
                defaultLabel = label, Status = enabled ? "自动" : null,
                defaultDesc = desc + "\n左键手动施放，右键切换征召时自动施放。当前" + (enabled ? "已开启。" : "已关闭。"),
                icon = ElementSkillArt.For(id), Toggle = toggle, action = cast
            };
            DescribeCast(cmd, id);
            return cmd;
        }
    }
}
