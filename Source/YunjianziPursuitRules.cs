using System;
namespace Yunjianzi
{
    public enum YunjianziNodeBattleStage { Uninitialized, Dormant, FirstDefense, Exposed, BossDefense, FinalExposed, Complete }
    // Deterministic transition rules shared with the regression harness.
    public static class YunjianziPursuitRules
    {
        public static int RemainingHealth(int health, float damage, bool defending, bool complete)
        {
            if(defending || complete || damage<=0 || float.IsNaN(damage))return health;
            return damage>=health?0:Math.Max(0,health-(int)Math.Ceiling(damage));
        }
        public static int HalfHealth(int maximum) => Math.Max(1,maximum/2);
        public static bool DefenseComplete(bool playerPresent,bool allWavesSucceeded,bool activeThreat)
            => playerPresent && allWavesSucceeded && !activeThreat;
        public static int LockTick(int start,bool surfaceDone) => start + 20 * 60000;
        public static int WarningTick(int start,bool surfaceDone) => start + (surfaceDone ? 15 : 10) * 60000;
    }
}
