using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CloudFaith
    {
        private const int CurrentDoctrine = 1;
        private int doctrineVersion;
        internal static MemeDef Mercy => DefDatabase<MemeDef>.GetNamed("YJZ_MemeMercy");
        internal static MemeDef Sword => DefDatabase<MemeDef>.GetNamed("YJZ_MemeSword");
        internal int RelicIncome => ideo.PreceptsListForReading.OfType<Precept_Relic>()
            .Count(r => r.RelicInPlayerPossession) * 2;

        public override void LoadedGame()
        {
            if (!Founded || doctrineVersion >= CurrentDoctrine) return;
            // Keep the original Ideo, its role assignments and every pawn reference, including envoys.
            SetDoctrine(ideo);
            doctrineVersion = CurrentDoctrine;
        }

        private static void SetDoctrine(Ideo culture)
        {
            var vows = new[]{ Mercy, Sword };
            culture.memes.RemoveAll(m => m.category != MemeCategory.Structure);
            culture.memes.AddRange(vows);
            culture.SortMemesInDisplayOrder();
            culture.SetIcon(DefDatabase<IdeoIconDef>.GetNamed("YJZ_CloudSeal"),
                DefDatabase<ColorDef>.GetNamed("YJZ_CloudIvory"),clearPrimaryFactionColor:true);
            culture.descriptionLocked = true;
            culture.description = "紫府初开之夜，白鹤从团花里飞出，衔走了一封求雨的信。次日雨至，信也回来了。背面添了一行小字，问田边那户人家的屋顶补好了没有。\n\n后来兵祸临村。云间子在桥头守了一夜，天亮时，村里人看见她正给一个敌兵包扎。那人问她的剑呢。她指了指桥头，说，剑还在那里。";

            var precepts = culture.PreceptsListForReading;
            foreach (var old in precepts.Where(p => p.GetType() == typeof(Precept) &&
                !p.def.requiredMemes.NullOrEmpty() && !p.def.requiredMemes.Any(culture.HasMeme)).ToList())
                culture.RemovePrecept(old);
            foreach (var group in vows.SelectMany(v => v.requireOne))
            {
                var rule = group.First();
                foreach (var other in precepts.Where(p => p.def.issue == rule.issue && p.def != rule).ToList())
                    culture.RemovePrecept(other,true);
                if (!culture.HasPrecept(rule))
                    culture.AddPrecept(PreceptMaker.MakePrecept(rule),true,Faction.OfPlayer.def);
            }

            void Consecrate(string kind, string id)
            {
                var def = DefDatabase<PreceptDef>.GetNamed(kind);
                var thing = DefDatabase<ThingDef>.GetNamed(id);
                if (precepts.OfType<Precept_ThingDef>().Any(p => p.def == def && p.ThingDef == thing)) return;
                var sacred = (Precept_ThingDef)PreceptMaker.MakePrecept(def);
                sacred.ideo = culture;
                sacred.ThingDef = thing;
                culture.AddPrecept(sacred,true,Faction.OfPlayer.def);
                if (sacred is Precept_Relic)
                {
                    sacred.SetName(thing.label);
                    sacred.nameLocked = true;
                }
            }

            foreach (var animal in precepts.Where(p => p.def.defName == "AnimalVenerated").ToList())
                culture.RemovePrecept(animal,true);
            foreach (string stage in new[]{"Purple","Golden","Spirit"})
                Consecrate("AnimalVenerated","YJZ_SkyWyvern_Race_"+stage);

            // Keep generated objects and any relic already referenced by a hunt in a legacy save.
            foreach (var relic in precepts.OfType<Precept_Relic>().ToList())
                if (relic.CanGenerateRelic && !relic.TryGetLostByReformingWarning(out _))
                    culture.RemovePrecept(relic,true);
            foreach (string id in new[]{"YJZ_RelicPetition","YJZ_RelicMirror","YJZ_RelicBell"})
                Consecrate("IdeoRelic",id);
            culture.RecachePrecepts();
        }
    }
}
