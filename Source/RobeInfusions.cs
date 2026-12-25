using System;
using System.Collections.Generic;
using System.Linq;
using static Yunjianzi.Stitch;

namespace Yunjianzi
{
    // Each bit represents one infusion held by this robe, shared by all its cuts.
    [Flags]
    internal enum Infusion { None = 0, Grain = 1, Bloom = 2, Fungus = 4 }

    public sealed partial class CompCloudWardrobe
    {
        internal Infusion infusions;
        internal bool HasInfusion(Infusion kind) =>
            (kind == Infusion.Grain || kind == Infusion.Bloom || kind == Infusion.Fungus) &&
            (infusions & kind) != 0;

        internal static Infusion InfusionOf(string pill) => pill switch
        {
            AlchemyPillEffect.Lingqi or AlchemyPillEffect.Guiyuan => Infusion.Grain,
            AlchemyPillEffect.Xumai or AlchemyPillEffect.Ningshen => Infusion.Bloom,
            AlchemyPillEffect.Zuowang or AlchemyPillEffect.Daoyuan => Infusion.Fungus,
            _ => Infusion.None
        };

        // The original offer owns the school and grade of each slot. Only names
        // change. Deriving the preview from it keeps both hands stable on reload.
        private static readonly Dictionary<Infusion,Stitch[]> Themes = new Dictionary<Infusion,Stitch[]>
        {
            [Infusion.Grain] = new[] {
                Dynamo, Repair, Siphon, Relay, Workshop, Reboot,
                Return, Still, Knit, Mend, Truce, Rescue,
                Spring, Rebate, Dew, Low, Cycle, Tide, GoldThread, ShareScent, Aftertaste },
            [Infusion.Bloom] = new[] {
                Capacity, Deflect, Parry, Hull, Escort, Formation,
                Wall, Guard, Mountain, Close, Far, Ash, Last,
                Practice, Focus, Song, Pure, Mirror, Shell, Rekindle, Salve, Lingering },
            [Infusion.Fungus] = new[] {
                Gun, Lance, Hunt, Cull, Breach, Ambush, Salvo, Beam, Scout, Link, Jump, Recall,
                Rescue, Recoil, Shatter, Last, Return, Truce, Guard,
                Tempo, Overflow, Shell, Element, Cycle, Rebate, Torch, ThunderSeed, Blend }
        };

        internal static int[] GuideCards(RobePath path, IList<int> original, Infusion kind, int replacing = 0)
        {
            if (!Themes.TryGetValue(kind, out var pool) || original?.Count != 3) return Array.Empty<int>();
            int key = (int)kind;
            foreach (int card in original) key = unchecked(key * 397 ^ card);
            var random = new Random(key);
            var cards = new int[3];
            for (int i = 0; i < 3; i++)
            {
                int id = original[i] / 4, school = RobePath.School(id);
                var options = RobePath.Pools[school].Where(v => Insight.Grade(v)==original[i]%4 &&
                    (pool.Contains((Stitch)v) || Insight.For(v)?.Theme==kind) &&
                    (replacing==0 || v!=replacing/4) && path.CanImprove((Stitch)v) &&
                    !cards.Any(c=>c!=0 && c/4==v) && !original.Any(c=>c/4==v)).ToArray();
                cards[i] = options.Length==0 ? original[i] : options[random.Next(options.Length)]*4+original[i]%4;
            }
            return cards;
        }

        internal bool MatchesOffer(IList<int> cards, int choice, Infusion kind, int replacing=0) =>
            Active.Eligible(choice) && (kind == Infusion.None ? cards.Contains(choice) :
            HasInfusion(kind) && GuideCards(Active,cards,kind,replacing).Contains(choice));
    }
}
