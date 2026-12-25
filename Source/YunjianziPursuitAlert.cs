using System;
using RimWorld;
using Verse;
using UnityEngine;

namespace Yunjianzi
{
    public sealed class Alert_YunjianziPursuit : Alert
    {
        private GameComponent_YunjianziPursuit Story => GameComponent_YunjianziPursuit.Instance;
        private int Remaining => Story == null ? 0 : Math.Max(0, Story.EarliestRaid - GameComponent_YunjianziPursuit.Now);
        public Alert_YunjianziPursuit() { defaultPriority=AlertPriority.High; }
        private bool Away => !Story.IsPursuitResidence(Story.target?.Map);
        protected override Color BGColor => Story!=null && !Away && Remaining <= GenDate.TicksPerDay ? Alert_Critical.BgColor() : Color.clear;
        public override AlertReport GetReport()
        {
            var s=Story;
            if(s==null || !s.enabled || !s.initialized || s.finished || s.target==null || s.target.Dead || s.target.Faction!=Faction.OfPlayer) return false;
            return s.CanRest || s.quietUntil>GameComponent_YunjianziPursuit.Now || s.locked || GameComponent_YunjianziPursuit.Now>=YunjianziPursuitRules.WarningTick(s.cycleStart,s.SurfaceDone);
        }
        public override string GetLabel() => Story?.CanRest==true && Story.Home(Story.target) && Story.target.TryGetComp<CompYunjianziCultivation>()?.Realm>=5 && !Story.locked ? "邪引已断 · 可休整 96 小时" :
            Story!=null && Away ? "邪物追杀·云间子在外" :
            (Story?.quietUntil>GameComponent_YunjianziPursuit.Now ? "休整·追兵最早抵达：" : Story?.locked==true ? "邪物追杀·下次袭击：" : "邪物追杀·驻地锁定：") + Remaining.ToStringTicksToPeriod(allowSeconds:false);
        public override TaggedString GetExplanation() => "魔神一旦认准驻地，追兵就会反复上门。\n\n外出时，追兵不会来袭，倒计时照走。若时间已过，回到原驻地就可能立即遇敌。迁往新驻地可重新获得准备时间。\n\n"+Story?.PressureText()+(Story?.CanRest==true ? "\n金丹在白玉台闭关时启用。化神后，选中驻地的云间子使用「驻地休整」。":"");
    }
}
