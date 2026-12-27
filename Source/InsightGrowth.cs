using System;
using Verse;

namespace Yunjianzi
{
    // One threshold per earned choice. Both the sword's slot count and each robe
    // cut store RobePath XP, while the sword's partial progress lives in zMerit.
    internal sealed class InsightGrowth
    {
        internal static readonly InsightGrowth Sword = new InsightGrowth(81, 12, 2);
        internal static readonly InsightGrowth Robe = new InsightGrowth(100, 200, 4);

        private const int MaxLevel = 50;
        private readonly int[] original = new int[MaxLevel + 1];
        private readonly int[] current = new int[MaxLevel + 1];

        private InsightGrowth(int first, int step, int lateFactor)
        {
            for (int level = 1; level <= MaxLevel; level++)
            {
                int baseCost = first + step * (level - 1);
                int late = Math.Max(0, level - 10);
                original[level] = original[level - 1] + baseCost;
                current[level] = current[level - 1] + baseCost + lateFactor * late * late;
            }
        }

        internal int Cost(int level) => current[Math.Max(0, Math.Min(level, MaxLevel))];
        internal int LevelAt(int points) => LevelAt(current, points);

        private static int LevelAt(int[] thresholds, int points)
        {
            int lo = 0, hi = MaxLevel;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (thresholds[mid] <= points) lo = mid;
                else hi = mid - 1;
            }
            return lo;
        }

        // Read beside each legacy counter, including folded or unequipped items.
        // LoadingVars assigns zero for a missing key. Every new save writes 1.
        internal static bool LoadingLegacy()
        {
            int version = 1;
            Scribe_Values.Look(ref version, "yjzGrowthVersion");
            return Scribe.mode == LoadSaveMode.LoadingVars && version == 0;
        }

        internal int Migrate(int points, out int before, out int after)
        {
            int level = LevelAt(original, points);
            before = after = 0;
            if (level == MaxLevel) return current[level];
            before = Math.Max(0, points - original[level]);
            int oldSpan = original[level + 1] - original[level];
            int newSpan = current[level + 1] - current[level];
            // Rounding must never grant a choice on load.
            after = Math.Min(newSpan - 1, (int)(((long)before * newSpan + oldSpan / 2) / oldSpan));
            return current[level] + after;
        }
    }
}
