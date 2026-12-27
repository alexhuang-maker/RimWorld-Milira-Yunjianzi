using System;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        internal string RetreatDefense(Building building, CompYunjianziMeditationSeat seat, bool home)
        {
            var units = Pawn.Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer)
                .Where(p=>!p.Downed && !p.Dead && p.TryGetComp<CompYunjianziShenji>()?.IsBoundTo(Pawn)==true).ToList();
            int armed = units.Count(p=>p.equipment?.Primary!=null);
            string s = $"本图可行动的绑定神机 {units.Count} 台，持械 {armed} 台。";
            var court=Pawn.Map.GetComponent<JadeCourtyards>();
            var gate=court.Primary;
            if(gate?.Online==true)
                s+="\n"+gate.WardReadout().TrimEnd()+"。";
            if (!home) return s;
            int near = units.Count(p=>p.Position.InHorDistOf(building.Position,GuardRadius));
            int flags = building.def == YunjianziOptionalBuildingDefs.WhiteJadePlatform ? seat.LinkedBannerCount : 0;
            if (flags > 0)
            {
                float reserve = 1-GuardShare(flags);
                s += $"\n台旁 {GuardRadius} 格内有 {near} 台。{flags} 旗护关可借剑罡抵挡驻地追兵，至少为本人留 {reserve:0.#%}，五格内可反击。";
            }
            if (Pawn.Map.mapPawns.AllPawnsSpawned.Any(p=>!p.Dead && !p.Downed &&
                p.TryGetComp<CompYunjianziEntity>()?.residenceRaider==true && p.HostileTo(Pawn)))
                s += "\n已有追兵在场，休整不会让他们撤退。";
            return s;
        }

        internal const int GuardRadius = 14;
        internal static float GuardShare(int flags) => Math.Min(4,Math.Max(0,flags)) / 8f;
        // Only a bound unit's uncovered damage from a home pursuit can draw from the
        // owner's existing shield. No extra reservoir to refill by reloading or reordering.
        internal bool CoverRetreat(Pawn unit, Pawn attacker, ref DamageInfo hit, int now)
        {
            Pawn owner = Pawn;
            if (owner?.Spawned != true || owner.Dead || owner.Downed || owner.Faction != Faction.OfPlayer ||
                owner.jobs?.curDriver is not JobDriver_YunjianziBreakthrough job ||
                !unit.Spawned || unit.Map != owner.Map || unit.Faction != owner.Faction ||
                !unit.Position.InHorDistOf(owner.Position,GuardRadius) ||
                !attacker.Spawned || attacker.Map != owner.Map || !attacker.HostileTo(owner) ||
                GameComponent_YunjianziPursuit.Instance?.Home(owner) != true) return false;
            int flags = job.GuardBanners;
            if (flags <= 0) return false;
            float available = Shield - ShieldMax * (1f - GuardShare(flags));
            float spend = Math.Min(available,hit.Amount);
            if (spend <= 0) return false;
            Shield -= spend;
            lastDamageTick = now;
            hit.SetAmount(hit.Amount - spend);
            FleckMaker.Static(unit.Position,unit.Map,FleckDefOf.PsycastAreaEffect,.45f);
            // A close attacker can be struck by the ward. Credit the defender, never
            // award personal sword merit, and avoid returning damage to ranged snipers.
            if (unit.Position.InHorDistOf(attacker.Position, 5f) && !attacker.Downed &&
                GenSight.LineOfSight(unit.Position,attacker.Position,unit.Map))
                attacker.TakeDamage(new DamageInfo(DamageDefOf.Cut,YunjianziStrength.Damage(Math.Min(40f,spend)),.50f,-1,unit));
            return hit.Amount <= 0f;
        }
    }

    public sealed partial class GameComponent_YunjianziPursuit
    {
        internal int RetreatWaves(float hours, bool rest)
        {
            int safe = Math.Max(rest && CanRest ? 4*GenDate.TicksPerDay : 0, EarliestRaid-Now);
            int exposed = (int)Math.Round(hours*GenDate.TicksPerHour)-safe;
            return exposed <= 0 ? 0 : 1+(exposed-1)/Math.Max(1,Settings.raidInterval);
        }

        internal string RetreatForecast(float hours, bool rest)
        {
            if (!Find.Storyteller.difficulty.allowBigThreats || !ModsConfig.AnomalyActive)
                return "当前设置下不会派出新的驻地追兵。";
            int waves=RetreatWaves(hours,rest);
            float wait=Math.Max(rest && CanRest ? 96f : 0f,(EarliestRaid-Now)/(float)GenDate.TicksPerHour);
            if (rest && CanRest && RetreatWaves(hours,false)==0)
                return "照常闭关也能避开新追兵，建议保留休整。";
            if (waves==0) return "按当前进度，闭关期间预计不会有新的驻地追兵。其他威胁照常。";
            return $"新追兵最早约 {wait:0.#} 小时后到达，闭关期间预计最多 {waves} 波。请先安排留守。";
        }
    }
}
