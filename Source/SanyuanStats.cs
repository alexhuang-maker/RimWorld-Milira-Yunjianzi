using RimWorld;
using Verse;

namespace Yunjianzi
{
    // High consciousness also boosts Moving. Dampen its excess in MoveSpeed
    // only, keeping injuries, equipment and temporary speed factors meaningful.
    public sealed class StatPart_CultivatorPace : StatPart
    {
        private static float Factor(StatRequest req)
        {
            if (req.Thing is not Pawn p || p.health == null ||
                p.TryGetComp<CompYunjianziCultivation>() is not { IsYunjianzi: true, HasOpenedBoundScroll: true }) return 1f;
            float moving = p.health.capacities.GetLevel(PawnCapacityDefOf.Moving);
            return moving <= 1.2f ? 1f : (1.2f + (moving - 1.2f) * .15f) / moving;
        }
        public override void TransformValue(StatRequest req,ref float val) => val *= Factor(req);
        public override string ExplanationPart(StatRequest req)
        {
            float f = Factor(req);
            return f < 1f ? $"御风 · 移动能力超出 120% 的部分按 15% 折算为移速 ×{f:P1}" : null;
        }
    }

    public sealed class StatPart_ShenjiMarch : StatPart
    {
        private static float Factor(StatRequest req)
        {
            if (req.Thing is not Pawn p || !p.Spawned || !p.RaceProps.IsMechanoid) return 1f;
            return p.TryGetComp<CompYunjianziShenji>()?.MarchFactor() ?? 1f;
        }

        public override void TransformValue(StatRequest req,ref float val) => val *= Factor(req);
        public override string ExplanationPart(StatRequest req) => Factor(req) switch
        {
            CompYunjianziShenji.BurstFactor => "神行 · 冲阵 ×250%",
            CompYunjianziShenji.CombatFactor => "神行 · 接战 ×120%",
            _ => null
        };
    }

    public sealed class StatPart_SanyuanWork : StatPart
    {
        internal const float Radius = 18f, Factor = 1.15f;
        private static bool Boosted(StatRequest req)
        {
            if (req.Thing is not Pawn p || !p.Spawned || !p.RaceProps.IsMechanoid ||
                p.Faction != Faction.OfPlayer || p.Dead || p.Downed || p.InMentalState) return false;
            // Query the current wearer at stat evaluation time. A second instrument
            // cannot stack, and leaving the radius needs no lingering hediff.
            var local = p.Map.GetComponent<HolyMap>();
            if (local == null) return false;
            foreach (var c in local.casters)
            {
                var wearer = c.Pawn;
                if (wearer.Spawned && wearer.Map == p.Map && wearer.Faction == p.Faction &&
                    p.Position.InHorDistOf(wearer.Position, Radius) && c.Sanyuan?.Active == true)
                    return true;
            }
            return false;
        }

        public override void TransformValue(StatRequest req, ref float val)
        {
            if (Boosted(req)) val *= Factor;
        }

        public override string ExplanationPart(StatRequest req) =>
            Boosted(req) ? "三垣秘仪斗 · 百工同调 ×115%" : null;
    }
    // A precept offset is multiplied by Social in GetValueUnfinalized. Apply
    // percentage points after that skill factor and before the usual clamp.
    public sealed class StatPart_CloudNegotiator : StatPart
    {
        public float offset;
        private static bool Applies(StatRequest req)=>req.Thing is Pawn p && p.Ideo!=null &&
            p.Ideo==CloudFaith.Instance?.ideo && p.Ideo.HasMeme(CloudFaith.Mercy);
        public override void TransformValue(StatRequest req,ref float val)
        {
            if (Applies(req)) val+=offset;
        }
        public override string ExplanationPart(StatRequest req)=>Applies(req) ?
            $"{CloudFaith.Mercy.label} +{offset.ToStringPercent()}" : null;
    }

    // Human believers already get the precept through StatWorker. A bound
    // machine has no Ideo. Use the same factors before vanilla clamps the stat.
    public sealed class StatPart_BoundDoctrine : StatPart
    {
        private float Factor(StatRequest req, out string name)
        {
            name = null;
            if (req.Thing is not Pawn p || !p.RaceProps.IsMechanoid || p.Faction != Faction.OfPlayer ||
                p.Dead || p.TryGetComp<CompYunjianziShenji>() is not { } machine ||
                CloudFaith.Instance is not { Active:true } faith || !machine.IsBoundTo(faith.founder) ||
                p.Ideo == faith.ideo) return 1f;
            if (parentStat == StatDefOf.ResearchSpeed && !YunjianziShenjiResearch.CanResearch(p)) return 1f;
            if (parentStat == StatDefOf.MedicalTendQuality &&
                !p.RaceProps.mechEnabledWorkTypes.NotNullAndContains(WorkTypeDefOf.Doctor)) return 1f;
            foreach (var rule in faith.ideo.PreceptsListForReading)
            {
                if (rule.def.defName != "YJZ_PreceptMercy" && rule.def.defName != "YJZ_PreceptSword") continue;
                float n = rule.def.statFactors.GetStatFactorFromList(parentStat);
                if (n != 1f) { name = rule.def.label; return n; }
            }
            return 1f;
        }

        public override void TransformValue(StatRequest req, ref float val) => val *= Factor(req, out _);
        public override string ExplanationPart(StatRequest req)
        {
            var f = Factor(req, out string name);
            return name == null ? null : $"{name} ×{f.ToStringPercent()}";
        }
    }
}
