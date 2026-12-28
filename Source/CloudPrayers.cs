using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CloudFaith
    {
        internal const int PrayerCost=12, PrayerRate=24, RainCost=20, GoldCost=20, SpiritCost=60;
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

        internal bool Charges(Pawn p)=>ModsConfig.IdeologyActive && Founded && founder==p && Realm is 3 or 4;
        internal int GuardCost(Pawn p)=>!Charges(p)?0:Realm==3?GoldCost:SpiritCost;
        internal int Price(Pawn p,bool guard)=>!Charges(p)?0:BasePrice(Realm)+(guard?GuardCost(p):0);
        internal string Quote(Pawn p) => !Charges(p) ? "" : !Active ?
            "道统暂歇，须由信奉本教的云间子恢复自由并主持道统。" :
            $"{(Realm==3?"凝结金丹":"冲击化神")}　焚香 {BasePrice(Realm)} · 万家护法另需 {GuardCost(p)} · 当前 {faith}";
        internal string Shortfall(int cost)=>$"尚缺 {cost-faith} 点香火。门人供奉、遣徒下山或回应山下祈愿均可获得。";
        internal bool CanPay(Pawn p,bool guard)=>Charges(p) ? Active && faith>=Price(p,guard) : !guard;
        internal void WarnBefore(int cost,System.Action action)
        {
            int threshold=BasePrice(Realm);
            if (threshold>0 && faith>=threshold && faith-cost<threshold)
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    $"施术后余 {faith-cost}，距{(Realm==3?"结丹":"化神")}还差 {threshold-faith+cost} 点香火",action));
            else action();
        }
    }
}
