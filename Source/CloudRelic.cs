using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        internal int OriginalSwordId => swordBook != null && swordBook.seed != Pawn.thingIDNumber ? swordBook.seed : 0;
    }

    public sealed partial class CloudFaith
    {
        // Rebuild the physical index from the sword comp, including nested inventories,
        // caravans and mission holders. Never deep-save another copy or edit the book.
        private readonly Dictionary<int,ThingWithComps> blades = new();
        internal int swordId;
        internal bool SwordKnown => swordId != 0 || blades.Count > 0;
        internal void RecordSword(ThingWithComps sword)
        {
            if (sword.thingIDNumber > 0) blades[sword.thingIDNumber] = sword;
        }
        internal ThingWithComps LocateSword(Pawn owner)
        {
            if (swordId == 0)
            {
                var held = owner?.equipment?.Primary;
                if (held?.def == YJZDefOf.YJZ_Weapon_Zhuxie) RecordSword(held);
                int prior = owner?.TryGetComp<CompYunjianziCultivation>()?.OriginalSwordId ?? 0;
                if (prior > 0) swordId = prior;
                else if (held?.def == YJZDefOf.YJZ_Weapon_Zhuxie) swordId = held.thingIDNumber;
                else if (blades.Count == 1) swordId = blades.Keys.Single();
            }
            return blades.TryGetValue(swordId, out var sword) && !sword.Destroyed ? sword : null;
        }
        internal string SwordStatus
        {
            get
            {
                var sword = LocateSword(founder);
                if (sword == null) return "诛邪 · 行踪未明";
                if (founder?.equipment?.Primary == sword || founder?.inventory?.innerContainer.Contains(sword) == true)
                    return "诛邪 · 随身";
                if (sword.MapHeld is Map map) return "诛邪 · 藏于"+map.Parent.Label;
                return sword.holdingOwner == null ? "诛邪 · 行踪未明" : "诛邪 · 随身";
            }
        }

        internal string HistoryText => string.Concat(ideo.PreceptsListForReading.OfType<Precept_Relic>()
            .Where(p => p.GeneratedRelic != null).Select(p => "\n\n历史遗物 · "+p.ThingDef.label));
        internal string LedgerTitle => $"香火 {faith} · 每日供奉 +{Daily}" +
            (!Active||Realm>=5 ? "" : Level(Palace.Heart)==0 ? " · 待建紫薇殿" :
                Level(Palace.Heart)<Realm-1 ? $" · 升殿尚缺 {System.Math.Max(0,HallPrice(Level(Palace.Heart))-faith)}" :
                $" · {(Realm==3?"结丹":"化神")}殿级已足");
        internal static int HallPrice(int rank) => rank switch { 1 => 30, 2 => 150, _ => 0 };

        internal void RetireUnclaimed()
        {
            foreach (var relic in ideo.PreceptsListForReading.OfType<Precept_Relic>().Where(p =>
                p.CanGenerateRelic && !p.TryGetLostByReformingWarning(out _)).ToList())
                ideo.RemovePrecept(relic,true);
        }
    }

    // An already-active relic hunt must be allowed to finish. Stop only the
    // initial random selection, without making its relic unavailable to it.
    [HarmonyPatch(typeof(QuestNode_Root_RelicHunt), "TryGetRandomPlayerRelic")]
    internal static class CloudRelicHunt
    {
        private static bool Prefix(ref Precept_Relic relic, ref bool __result)
        {
            if (CloudFaith.Instance is not { Founded:true } f || Faction.OfPlayer.ideos.PrimaryIdeo != f.ideo) return true;
            relic = null;
            __result = false;
            return false;
        }
    }
}
