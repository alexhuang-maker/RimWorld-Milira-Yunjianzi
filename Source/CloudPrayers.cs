using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CloudFaith
    {
        internal const int PrayerCost=12, PrayerRate=24, RainCost=20, GoldCost=24, SpiritCost=60;
        internal const float GuardWork=2f/3f, GuardRetention=.9f;
        internal int prayerTicks;
        internal int PrayerFor(Pawn pawn) => prayerTicks>0 && founder==pawn && Active ? prayerTicks : 0;
        internal string PrayerBlock => !Active ? "道统暂歇" : prayerTicks > 0 ? "尚有余愿" :
            founder.TryGetComp<CompYunjianziCultivation>().Missing <= .001f ? "当前境界已圆满" : null;

        internal void Pray()
        {
            if (faith<PrayerCost || PrayerBlock!=null) return;
            prayerTicks=6*GenDate.TicksPerHour;
            faith-=PrayerCost;
        }

        internal IEnumerable<Pawn> Wounded(Thing altar)
        {
            if (!Active || !Shrine(altar)) yield break;
            foreach (var p in altar.Map.mapPawns.AllPawnsSpawned)
                if (!p.Dead && p.RaceProps.Humanlike && p.RaceProps.IsFlesh &&
                    (p.IsColonist || p.IsPrisonerOfColony) &&
                    p.health.hediffSet.hediffs.Any(h => h is Hediff_Injury && !h.IsPermanent() && h.Severity > 0))
                    yield return p;
        }

        internal void Heal(Thing altar)
        {
            if (faith<RainCost) return;
            var patients=Wounded(altar).ToList();
            if (patients.Count==0) return;
            faith-=RainCost;
            foreach (var p in patients) HolyLight.Restore(p,12);
            Messages.Message($"甘霖济伤 · {patients.Count} 人的伤势好转了。",altar,MessageTypeDefOf.PositiveEvent,false);
        }

        internal int GuardCost(Pawn pawn) => pawn!=founder || !Active ? 0 :
            Realm switch { 3=>GoldCost, 4=>SpiritCost, _=>0 };
        internal bool TryGuard(Pawn pawn,int expected)
        {
            int cost=GuardCost(pawn);
            if (cost==0 || expected!=Realm || faith<cost) return false;
            faith-=cost;
            return true;
        }
    }
}
