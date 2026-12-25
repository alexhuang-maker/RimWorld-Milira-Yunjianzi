using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    // Exclude legacy robes and unclassified starter cloth from both ingredient filters.
    public sealed class SpecialThingFilterWorker_ImprintedBrocade : SpecialThingFilterWorker
    {
        public override bool CanEverMatch(ThingDef def) => def?.defName == YunjianziSkills.CloudBrocade;
        public override bool Matches(Thing t) => CanEverMatch(t.def) && t.TryGetComp<CompLegacyBrocade>()?.Pending == true;
    }

    internal static class MaterialLinks
    {
        internal static bool Linked(ThingDef d) => RobeOffering.Refined(d) || RobeOffering.GardenHarvest(d);

        internal static string Tip(CompYunjianziCultivation c, Bill bill)
        {
            var lines=new List<string>();
            foreach (var part in bill.recipe.ingredients)
            {
                if (!part.IsFixedIngredient) continue;
                var d=part.FixedIngredient;
                if (!Linked(d)) continue;
                int need=part.CountRequiredOfFor(d,bill.recipe,bill);
                int stock=c.Stock(d.defName);
                string origin=d.defName switch
                {
                    "YJZ_CloudGrain" => "收获云穗稻",
                    "YJZ_MoonBloom" => "收获望舒兰",
                    "YJZ_Lingzhi" => "收获赤灵芝",
                    _ => "紫府参悟「丹器」后在仙器炼制台亲制"
                };
                if (d.defName==YunjianziSkills.CloudBrocade) origin+="，折叠道袍不能代替";
                lines.Add($"{d.label} ×{need}　储存区可用 {stock}"+(stock<need ? $"，还差 {need-stock}" : "")+"\n"+origin);
            }
            return string.Join("\n",lines);
        }
    }
}
