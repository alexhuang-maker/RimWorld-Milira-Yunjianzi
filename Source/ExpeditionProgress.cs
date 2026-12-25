using System;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed partial class GameComponent_YunjianziPursuit
    {
        // Node IDs are permanent. They name the Def, relic, guardian and saved quest.
        // Only the itinerary changes. Maps already created under the old rules keep it.
        private static readonly int[] Expedition = { 1, 2, 0, 3, 4 };
        private static readonly int[] Original = { 0, 1, 2, 3, 4 };
        internal bool earlyExpedition = true;
        private int[] Route => earlyExpedition ? Expedition : Original;
        internal bool IsSurface(int id) => id == Route[0] || id == Route[1];
        internal bool Cleared(int id) => nodes.Any(n => n.index == id && n.complete);
        public bool SurfaceDone => Cleared(Route[0]) && Cleared(Route[1]);
        internal int NextDestination()
        {
            foreach (int id in Route)
                if (!Cleared(id)) return id;
            return -1;
        }

        private bool awaitingReturn, respiteUsed;
        internal int quietUntil;
        internal int EarliestRaid => Math.Max(quietUntil, locked ? nextRaid :
            YunjianziPursuitRules.LockTick(cycleStart, SurfaceDone));
        internal bool CanRest => enabled && !finished && SurfaceDone && !respiteUsed;
        internal bool Home(Pawn p) => p != null && target == p && !p.Dead && p.Spawned &&
            p.Faction == Faction.OfPlayer && IsPursuitResidence(p.Map);
        internal bool BeginRespite(Pawn p)
        {
            if (!CanRest || !Home(p) || p.TryGetComp<CompYunjianziCultivation>()?.Realm < 4) return false;
            respiteUsed = true;
            quietUntil = Math.Max(quietUntil, Now + 4 * GenDate.TicksPerDay);
            Messages.Message("地表邪引已断，驻地追兵将在九十六小时内失去踪迹。其他威胁仍在。",p,MessageTypeDefOf.PositiveEvent,false);
            return true;
        }
        internal void ArriveHome()
        {
            if (!awaitingReturn) return;
            awaitingReturn = false;
            quietUntil = Math.Max(quietUntil, Now + GenDate.TicksPerDay);
            Messages.Message("首战告捷，归来后二十四小时内不会有新的驻地追兵。",target,MessageTypeDefOf.PositiveEvent,false);
        }
        internal string PressureText()
        {
            if (!enabled || finished) return finished ? "五处节点已毁，追杀结束。" : "";
            if (awaitingReturn) return "归家后至少有 24 小时休整。";
            int remaining = Math.Max(0,EarliestRaid - Now);
            return $"驻地追兵最早约 {remaining/(float)GenDate.TicksPerHour:0.#} 小时后抵达。" +
                (quietUntil > Now ? $"  休整还剩 {(quietUntil-Now)/(float)GenDate.TicksPerHour:0.#} 小时。" : "") +
                (CanRest ? "  可启用一次 96 小时休整。" : "");
        }
        private void OnVictory(int id)
        {
            if (id == Route[0]) awaitingReturn = true;
            if (id == Route[1] && !locked)
            {
                nextRaid = YunjianziPursuitRules.LockTick(cycleStart,true);
                nextReminder = nextRaid + 8 * GenDate.TicksPerDay;
                warned = false;
            }
            if (id == Route[4]) { quietUntil=0; awaitingReturn=false; }
        }
        internal string VictoryMessage(int id)
        {
            string body = Text("Cleared"+id);
            if (id == Route[0]) return body+"\n\n【行程】地表还剩一处。归家后，驻地至少有二十四小时不受追兵侵扰。可在洞府总览陈列战果。";
            if (id == Route[1]) return body+"\n\n【行程】地表两处节点已拔除。可在闭关时启用一次九十六小时休整，化神后也可在驻地主动启用。"+
                (locked?"原来的锁定仍在。":"下一轮第十五天预警，第二十天锁定。")+"\n天外还有三处节点，需达到化神才能前往。";
            return body + (id==Route[2] ? "\n\n【行程】天外还剩两处节点。" : "\n\n【行程】天外还剩最后一处节点。");
        }
        private void ExposeExpedition()
        {
            Scribe_Values.Look(ref earlyExpedition,"yjz_earlyExpedition",false,true);
            Scribe_Values.Look(ref awaitingReturn,"yjz_awaitingReturn");
            Scribe_Values.Look(ref quietUntil,"yjz_quietUntil");
            Scribe_Values.Look(ref respiteUsed,"yjz_respiteUsed");
            ExposeDisplay();
            if (Scribe.mode == LoadSaveMode.PostLoadInit && nodes.Count==0) earlyExpedition=true;
        }
    }
}
