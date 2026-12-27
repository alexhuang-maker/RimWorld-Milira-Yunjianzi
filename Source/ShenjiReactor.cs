#if NET10_0_OR_GREATER
using MilianModification;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    // Milian Modification reads recipeMaker.factionPrerequisiteTags on every
    // fitting at game start and on load, including the gift-only reactor.
    // Supply metadata after vanilla has generated recipes, so the damaged
    // reactor never acquires a Make_ recipe or appears at a workbench.
    [StaticConstructorOnStartup]
    internal static class StarterReactorRecipeMetadata
    {
        static StarterReactorRecipeMetadata()
        {
            var damaged = DefDatabase<ThingDef>.GetNamed("YJZ_ReactorDamaged");
            damaged.recipeMaker ??= new RecipeMakerProperties();
        }
    }

    public sealed partial class CompYunjianziShenji
    {
        private bool starterReactorIssued;
        internal void EnsureStarterReactor()
        {
            if (starterReactorIssued || !Pawn.Spawned || Pawn.Faction!=Faction.OfPlayer ||
                Pawn.kindDef!=YJZDefOf.YJZ_Shenji || GameComponent_YunjianziPursuit.Instance?.companion!=Pawn) return;
            var slots=Pawn.GetComp<CompModification>();
            if (slots?.componentSlotInstalled==null || slots.componentSlotInRecipe==null) return;
            var item=(MilianComponentDef)DefDatabase<ThingDef>.GetNamed("YJZ_ReactorDamaged");
            const ComponentSlot chest=ComponentSlot.TorsoA;
            slots.componentSlotInstalled.TryGetValue(chest,out var installed);
            slots.componentSlotInRecipe.TryGetValue(chest,out var queued);
            if (installed==null && queued==null)
            {
                MilianModificationUtility.AddSlotToInstallRecipe(Pawn,chest,item);
                if (!slots.componentSlotInRecipe.TryGetValue(chest,out var order) || order!=item) return;
                MilianModificationUtility.InstallComponent(Pawn,item);
            }
            else if (ReactorFraction(installed)==0 && ReactorFraction(queued)==0)
            {
                // Preserve the companion's existing fitting or work order.
                var spare=ThingMaker.MakeThing(item);
                if (!GenPlace.TryPlaceThing(spare,Pawn.Position,Pawn.Map,ThingPlaceMode.Near)) { spare.Destroy();return; }
            }
            starterReactorIssued=true;
        }

        private static float ReactorFraction(MilianComponentDef item) => item?.defName switch
        {
            "YJZ_ReactorDamaged"=>.5f,
            "YJZ_ReactorIntact"=>1f,
            _=>0f
        };

        internal float ReactorPerDay
        {
            get
            {
                var slots=Pawn.GetComp<CompModification>()?.componentSlotInstalled;
                if (slots==null || !slots.TryGetValue(ComponentSlot.TorsoA,out var item)) return 0;
                float fraction=ReactorFraction(item);
                return fraction>0 && Pawn.health.hediffSet.HasHediff(item.milianComponent.installHediff)
                    ? Building_MechCharger.ChargePerDay*fraction : 0;
            }
        }

        internal void ReactorTick()
        {
            if (!starterReactorIssued) EnsureStarterReactor();
            var battery=Pawn.needs?.energy;
            if (battery==null || battery.currentCharger!=null || battery.CurLevel>=battery.MaxLevel || !Pawn.Spawned || Pawn.Dead) return;
            var rate=ReactorPerDay;
            if (rate>0) battery.CurLevel+=rate*60f/GenDate.TicksPerDay;
        }

        private string ReactorStatus()
        {
            var battery=Pawn.needs?.energy;
            if (battery==null) return "";
            float rate=ReactorPerDay;
            if (rate<=0) return "";
            string source=rate<Building_MechCharger.ChargePerDay ? "破损反应炉" : "完整反应炉";
            string gain=battery.currentCharger!=null ? "外接充电中" : $"日补 {rate:0.#} · 当前日耗 {battery.FallPerDay:0.#}";
            return $"{source} · {gain}\n";
        }
    }
}
#endif
