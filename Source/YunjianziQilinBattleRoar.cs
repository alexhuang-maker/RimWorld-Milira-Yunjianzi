using System;

namespace Yunjianzi
{
    // Keep combat-entry detection independent of rendering and pawn APIs.
    internal sealed class QilinBattleRoarState
    {
        internal const int DurationTicks = 900;
        internal const int CooldownTicks = 3600;
        internal const int RushTicks = 360;
        internal const int DisengageTicks = 600;
        internal const int GuardRadius = 25;
        public bool WasInCombat;
        public int ReadyTick;

        // Once per encounter, independently of the longer attack-buff cooldown.
        internal bool BeginRush { get; private set; }

        internal bool TryEnterCombat(int now, bool inCombat, bool canRoar)
        {
            BeginRush = inCombat && canRoar && !WasInCombat;
            WasInCombat = inCombat && (WasInCombat || canRoar);
            if (!BeginRush || now < ReadyTick) return false;
            ReadyTick = now + CooldownTicks;
            return true;
        }

        internal static int AttackInterval(int normalTicks, bool empowered)
        {
            // 50% more attacks means two thirds of the recovery time.
            return Math.Max(1, empowered ? (normalTicks * 2 + 2) / 3 : normalTicks);
        }
    }
}
