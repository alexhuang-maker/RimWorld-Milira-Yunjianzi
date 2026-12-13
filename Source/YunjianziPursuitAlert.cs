using System;
using RimWorld;
using Verse;
using UnityEngine;

namespace Yunjianzi
{
    public sealed class Alert_YunjianziPursuit : Alert
    {
        private GameComponent_YunjianziPursuit Story => GameComponent_YunjianziPursuit.Instance;
        private int Remaining => Story == null ? 0 : Math.Max(0, (Story.locked ? Story.nextRaid : YunjianziPursuitRules.LockTick(Story.cycleStart, Story.SurfaceDone)) - GameComponent_YunjianziPursuit.Now);
        public Alert_YunjianziPursuit() { defaultPriority=AlertPriority.High; }
        private bool Away => !Story.IsPursuitResidence(Story.target?.Map);
        protected override Color BGColor => Story!=null && !Away && Remaining <= GenDate.TicksPerDay ? Alert_Critical.BgColor() : Color.clear;
        public override AlertReport GetReport()
        {
            var s=Story;
            if(s==null || !s.enabled || !s.initialized || s.finished || s.target==null || s.target.Dead || s.target.Faction!=Faction.OfPlayer) return false;
            return s.locked || GameComponent_YunjianziPursuit.Now>=YunjianziPursuitRules.WarningTick(s.cycleStart,s.SurfaceDone);
        }
        public override string GetLabel() => Story!=null && Away ? "邪物追杀·云间子在外" :
            (Story?.locked==true ? "邪物追杀·下次袭击：" : "邪物追杀·驻地锁定：") + Remaining.ToStringTicksToPeriod(allowSeconds:false);
        public override TaggedString GetExplanation() => "魔神正在追索云间子。驻地被锁定后，追兵会反复来袭。\n\n云间子外出时不会引来驻地追兵，但追踪时间仍在流逝。若返回原驻地时限已过，追兵最快会在她回来时抵达。迁往新驻地可重新获得准备时间。";
    }
}
