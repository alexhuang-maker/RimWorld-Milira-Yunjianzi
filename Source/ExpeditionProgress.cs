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
        internal const string RespiteNotice = "驻地休整已开始。未来 96 小时不会有新的驻地追兵，其他威胁仍在。";
        internal bool BeginRespite(Pawn p, bool notify = true)
        {
            if (!CanRest || !Home(p) || p.TryGetComp<CompYunjianziCultivation>()?.Realm < 4) return false;
            respiteUsed = true;
            quietUntil = Math.Max(quietUntil, Now + 4 * GenDate.TicksPerDay);
            if (notify) Messages.Message(RespiteNotice,p,MessageTypeDefOf.PositiveEvent,false);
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
            string body = id == 1 && !Witnessing(nodes.FirstOrDefault(n => n.index == id))
                ? DistantTombVictory : Text("Cleared"+id);
            if (id == Route[0]) return body+"\n\n【行程】地表还剩一座邪阵。归家后至少 24 小时内不会有新的驻地追兵。可在洞府总览陈列战果。";
            if (id == Route[1]) return body+"\n\n【行程】"+Text("SurfaceDone")+"\n"+
                (locked?"魔神仍锁定着驻地。":"本轮追踪自迁入驻地起算，第 15 天预警，第 20 天锁定。")+
                "可在闭关冲击化神时启用一次 96 小时的驻地休整。若未使用，化神后也可在驻地主动启用。";
            return body + (id==Route[2] ? "\n\n【行程】天外还剩两座邪阵，魔神仍能追踪驻地。" : "\n\n【行程】天外仅余最后一座邪阵。摧毁它即可结束魔神的追杀。");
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
