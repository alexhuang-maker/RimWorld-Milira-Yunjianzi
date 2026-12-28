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
        internal int StudyPrice => Level(Palace.Mind) is >0 and var rank ? 10-rank : PrayerCost;
        internal int RainPrice => Level(Palace.Rain) is >0 and var rank ? 18-2*rank : RainCost;
        internal int prayerTicks;
        internal int PrayerFor(Pawn pawn) => prayerTicks>0 && founder==pawn && Active ? prayerTicks : 0;
        internal string PrayerBlock => !Active ? "道统暂歇" : prayerTicks > 0 ? "尚有余愿" :
            founder.TryGetComp<CompYunjianziCultivation>().Missing <= .001f ? "当前境界已圆满" : null;

        internal void Pray()
        {
            if (faith<StudyPrice || PrayerBlock!=null) return;
            prayerTicks=6*GenDate.TicksPerHour;
            faith-=StudyPrice;
            Record("众愿明心",-StudyPrice);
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
            if (faith<RainPrice) return;
            var patients=Wounded(altar).ToList();
            if (patients.Count==0) return;
            faith-=RainPrice;
            Record("甘霖济伤",-RainPrice);
            foreach (var p in patients) HolyLight.Restore(p,12);
            Messages.Message($"甘霖济伤 · {patients.Count} 人的伤势好转了。",altar,MessageTypeDefOf.PositiveEvent,false);
        }

        internal bool Charges(Pawn p)=>ModsConfig.IdeologyActive && Founded && founder==p && Realm is 3 or 4;
        internal int GuardCost(Pawn p)=>!Charges(p)?0:Realm==3?GoldCost:SpiritCost;
        internal int Price(Pawn p,bool guard)=>guard?GuardCost(p):0;
        internal string HallBlock(Pawn p)
        {
            if(!Charges(p))return null;
            if(!Active)return "道统暂歇，须由信奉本教的云间子恢复自由并主持道统。";
            int rank=Level(Palace.Heart);
            if(rank>=Realm-1)return null;
            var goal=Realm==3?"结丹":"化神";
            return rank==0?$"{goal}需{Realm-1}级紫薇殿。请从云鹤团花进入内景，先花 30 香火建殿。":
                $"{goal}需{Realm-1}级紫薇殿。现为{rank}级，下一次升殿需 {HallPrice(rank)} 香火。";
        }
        internal string Quote(Pawn p) => !Charges(p) ? "" : HallBlock(p)??
            $"紫薇殿{Level(Palace.Heart)}级 · 普通闭关免费，万家护法需 {GuardCost(p)} 香火 · 当前 {faith}";
        internal string Shortfall(int cost)=>$"尚缺 {cost-faith} 点香火。门人供奉、遣徒下山或回应山下祈愿均可获得。";
        internal bool CanPay(Pawn p,bool guard)=>Charges(p) ? HallBlock(p)==null && faith>=Price(p,guard) : !guard;
        internal void WarnBefore(int cost,System.Action action)
        {
            int rank=Level(Palace.Heart);
            bool guard=Charges(founder)&&rank>=Realm-1;
            int threshold=!Charges(founder)?0:guard?GuardCost(founder):rank==0?30:HallPrice(rank);
            if (threshold>0 && faith>=threshold && faith-cost<threshold)
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    $"花费后余 {faith-cost}，距{(guard?"万家护法":rank==0?"初建紫薇殿":"紫薇殿升阶")}还差 {threshold-faith+cost} 点香火",action));
            else action();
        }
    }
}
