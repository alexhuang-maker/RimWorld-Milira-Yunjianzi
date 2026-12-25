using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // The ship uses its own facility link and checks the entire 2x2 footprint.
    // A switch on the generator must not disconnect the fuel reservoir.
    public sealed class CompPoolTank : CompGravshipFacility
    {
        public override bool CanBeActive => parent.Spawned && engine?.Spawned == true &&
            engine.Map == parent.Map && engine.Faction == parent.Faction && engine.OnValidSubstructure(parent);

        public override string CompInspectStringExtra() => !parent.Spawned ? null :
            CanBeActive ? "已接入逆重引擎 · 可独立供油" : "未接入船体 · 仅手动加注";

        public override void PostDrawExtraSelectionOverlays()
        {
            if (CanBeActive) base.PostDrawExtraSelectionOverlays();
            if (!parent.Spawned) return;
            DrawSeatLinks(YunjianziOptionalBuildingDefs.MeditationCushion);
            DrawSeatLinks(YunjianziOptionalBuildingDefs.WhiteJadePlatform);
        }

        private void DrawSeatLinks(ThingDef def)
        {
            foreach (var seat in YunjianziOptionalBuildingDefs.ThingsOfDef(parent.Map,def))
                if (seat.Position.InHorDistOf(parent.Position,CompJadeSpring.PoolRadius) && SpringLink.At(seat).pool?.parent == parent)
                    GenDraw.DrawLineBetween(parent.TrueCenter(),seat.TrueCenter());
        }
    }

    // Vanilla checks component types before checking footprints. A land pool can
    // be linked for proximity but must not clear the missing-tank warning.
    [HarmonyPatch(typeof(Building_GravEngine), nameof(Building_GravEngine.MissingComponents), MethodType.Getter)]
    internal static class PoolTankRequirement
    {
        private static void Postfix(Building_GravEngine __instance, ref List<GravshipComponentTypeDef> __result)
        {
            if (!ModsConfig.OdysseyActive || !__instance.Spawned) return;
            GravshipComponentTypeDef missing = null;
            foreach (var part in __instance.GravshipComponents)
            {
                if (part is not CompPoolTank pool) continue;
                if (pool.CanBeActive) return;
                missing = pool.Props.componentTypeDef;
            }
            if (missing?.requiredForLaunch != true || __result.Contains(missing)) return;
            foreach (var part in __instance.GravshipComponents)
                if (part is not CompPoolTank && part.Props.componentTypeDef == missing) return;
            // Leave the engine's cache alone, so a floor extension takes effect immediately.
            __result = new List<GravshipComponentTypeDef>(__result) { missing };
        }
    }

    public sealed partial class CompYunjianziMeditationSeat
    {
        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (ModsConfig.OdysseyActive && SpringLink.At(parent).pool is CompJadeSpring pool)
                GenDraw.DrawLineBetween(parent.TrueCenter(),pool.parent.TrueCenter());
        }
    }

    public sealed class CompProperties_PoolFuel : CompProperties_Refuelable
    {
        public CompProperties_PoolFuel() => compClass = typeof(CompPoolFuel);

        public override void ResolveReferences(ThingDef parentDef)
        {
            var small = DefDatabase<ThingDef>.GetNamed("ChemfuelTank").GetCompProperties<CompProperties_Refuelable>();
            fuelCapacity = initialConfigurableTargetFuelLevel = 2f * small.fuelCapacity;
            base.ResolveReferences(parentDef);
        }
    }

    // Keep the vanilla target slider, refuel toggle and keyboard shortcuts.
    internal sealed class Gizmo_PoolStores : Gizmo_SetFuelLevel
    {
        private readonly CompJadeSpring pool;
        internal Gizmo_PoolStores(CompPoolFuel fuel, CompJadeSpring pool) : base(fuel) => this.pool = pool;
        protected override float Width => 284f;

        protected override void DrawHeader(Rect headerRect, ref bool mouseOverElement)
        {
            var fuel = new Rect(headerRect.x, headerRect.y, 94f, headerRect.height);
            base.DrawHeader(fuel, ref mouseOverElement);
            var spirit = headerRect;
            spirit.xMin = fuel.xMax + 8f;
            var fill = spirit.ContractedBy(1f);
            fill.width *= Mathf.Clamp01(pool.reserve / CompJadeSpring.ReserveMax);
            Widgets.DrawBoxSolid(spirit, new Color(.06f,.15f,.19f));
            Widgets.DrawBoxSolid(fill, new Color(.12f,.39f,.40f));
            var anchor = Text.Anchor;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(spirit, $"池灵 {Mathf.FloorToInt(pool.reserve)} / {CompJadeSpring.ReserveMax}   " + (pool.Online ? "施术" : "停转"));
            Text.Anchor = anchor;
            if (Mouse.IsOver(spirit))
            {
                mouseOverElement = true;
                Widgets.DrawHighlight(spirit);
                TooltipHandler.TipRegion(spirit, pool.SpiritTip);
            }
            if (pool.Online && Widgets.ButtonInvisible(spirit)) pool.OpenRites();
        }
    }

    public sealed class CompPoolFuel : CompRefuelable, IThingGlower
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (var gizmo in base.CompGetGizmosExtra())
                yield return gizmo is Gizmo_SetFuelLevel && parent.GetComp<CompJadeSpring>() is { } pool
                    ? new Gizmo_PoolStores(this, pool) : gizmo;
        }

        // The pool glows from its own power, even with an empty ship tank.
        bool IThingGlower.ShouldBeLitNow() => true;

        public override void PostExposeData()
        {
            base.PostExposeData();
            // Vanilla omits a false auto-refuel flag. Distinguish that from a pre-tank save.
            bool hadTank = true;
            Scribe_Values.Look(ref hadTank, "yjzPoolHasTank");
            if (Scribe.mode == LoadSaveMode.LoadingVars && !hadTank) allowAutoRefuel = true;
        }
    }

    [HarmonyPatch(typeof(CompRefuelable),nameof(CompRefuelable.ShouldAutoRefuelNow),MethodType.Getter)]
    internal static class PoolShipRefuel
    {
        private static void Postfix(CompRefuelable __instance, ref bool __result)
        {
            if (__result && __instance is CompPoolFuel)
                __result = __instance.parent.GetComp<CompPoolTank>().CanBeActive;
        }
    }

    public sealed class CompPoolPower : CompPowerPlant
    {
        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            refuelableComp = null;
        }

        public override void ReceiveCompSignal(string signal)
        {
            if (signal != CompRefuelable.RanOutOfFuelSignal) base.ReceiveCompSignal(signal);
        }
    }
}
