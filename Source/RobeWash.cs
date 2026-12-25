using System;
using System.Linq;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompCloudWardrobe
    {
        // Only a pill adds washes. Ordinary meditation still fills focus alone.
        internal int washes;
        internal bool CanAddFocus => focus <= 2 * FocusCost;
        internal bool CanAddWash => washes < 3;

        internal bool BeginWash(Pawn user, int expectedCut, int slot, int original)
        {
            if (!CanUse(user) || expectedCut != Cut || washes <= 0) return false;
            var path = Active;
            if (path.Washing || slot < 0 || slot >= Math.Min(path.Level,Limit) ||
                slot >= path.picks.Count || path.picks[slot] != original || original%4 == 0 ||
                !RobePath.Pools[0].Contains(original/4)) return false;

            int itemSeed = seed == 0 ? parent.thingIDNumber : seed;
            int rollSeed = unchecked(itemSeed * 389 ^ (path.washRoll + 1) * 104729 ^ slot * 503 ^ 0x35a94b);
            var cards = path.Hand(Group,rollSeed,replacing:original).ToList();
            // Freeze the actual offer. Closing, recutting or reloading must never reroll it.
            path.washCards = cards;
            path.washSlot = slot;
            path.washOld = original;
            path.washRoll++;
            washes--;
            return true;
        }

        // A zero choice keeps the old stitch. The cost was paid when revealing the hand.
        internal bool FinishWash(Pawn user, int expectedCut, int roll, int choice, Infusion kind=Infusion.None)
        {
            if (!CanUse(user) || expectedCut != Cut) return false;
            var path = Active;
            if (!path.Washing || roll != path.washRoll) return false;
            if (choice != 0)
            {
                int oldId = path.washOld / 4;
                if (path.washSlot >= Math.Min(path.Level,Limit) || !MatchesOffer(path.washCards,choice,kind,path.washOld) ||
                    !RobePath.Pools[0].Contains(choice/4) || choice/4 == oldId || choice%4 < path.washOld%4)
                    return false;
                path.ForgetPulse((Stitch)oldId);
                path.picks[path.washSlot] = choice;
                if(!path.washCards.Contains(choice))infusions &= ~kind;
                if (!path.picks.Any(v=>v/4 == oldId))
                {
                    path.ClearMedicine((Stitch)oldId);
                    if (oldId == (int)Stitch.Dew) path.dew = 0;
                    if (oldId == (int)Stitch.Cycle) path.casts = 0;
                    if (oldId == (int)Stitch.Mend) path.healing = 0;
                }
                var c = user.TryGetComp<CompYunjianziCultivation>();
                if (c!=null) c.Shield = Math.Min(c.Shield,c.ShieldMax);
            }
            path.washSlot = -1;
            path.washOld = 0;
            path.washCards = null;
            return true;
        }
    }
}
