using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    [HarmonyPatch(typeof(GenConstruct), nameof(GenConstruct.CanConstruct),
        new[] { typeof(Thing), typeof(Pawn), typeof(bool), typeof(bool), typeof(JobDef) })]
    internal static class JadeConstruction
    {
        internal static AcceptanceReport Check(BuildableDef def)
        {
            int required = def?.defName switch
            {
                "YJZ_Decor_Crane" => CloudFaith.Instance?.Founded == true ? 0 : 3,
                "YJZ_Building_SpiritConvergencePool" => 3,
                "YJZ_Building_CelestialDaoGate" or "YJZ_EngineRefit" => 4,
                _ => 0
            };
            if (required == 0) return AcceptanceReport.WasAccepted;

            // The colony unlocks construction, even when its cultivator is travelling.
            foreach (var pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists)
            {
                var c = pawn.TryGetComp<CompYunjianziCultivation>();
                if (c?.IsYunjianzi == true && c.Realm >= required)
                    return AcceptanceReport.WasAccepted;
            }
            if (def == ListeningRoomDefs.YJZ_Decor_Crane) return "云间子达到紫府境后可铺设云鹤团花，开宗立教。";
            return required == 3 ? "云间子达到紫府境后解锁青灵聚元池。"
                : "云间子达到金丹境后解锁云阙问道仪。";
        }

        internal static AcceptanceReport CheckWork(Thing site)
        {
            if (site.def.entityDefToBuild == null || site is Blueprint_Install || site.Faction != Faction.OfPlayer)
                return AcceptanceReport.WasAccepted;
            return Check(site.def.entityDefToBuild);
        }

        // Pre-existing plans keep their materials until the realm requirement is met.
        private static void Postfix(Thing t, ref bool __result)
        {
            if (!__result) return;
            var check = CheckWork(t);
            if (check.Accepted) return;
            JobFailReason.Is(check.Reason);
            __result = false;
        }
    }

    [HarmonyPatch(typeof(Designator_Build), nameof(Designator_Build.GizmoOnGUI))]
    internal static class JadeConstructionMenu
    {
        // The architect caches designators. Only disable them for this draw/input pass.
        private static void Prefix(Designator_Build __instance, Vector2 topLeft, float maxWidth,
            out (bool disabled, string reason)? __state)
        {
            __state = null;
            var check = JadeConstruction.Check(__instance.PlacingDef);
            if (check.Accepted) return;

            __state = (__instance.Disabled, __instance.disabledReason);
            __instance.Disable(check.Reason);
            // Designator suppresses the normal Command tooltip.
            var bounds = new Rect(topLeft.x, topLeft.y, __instance.GetWidth(maxWidth), Gizmo.Height);
            TooltipHandler.TipRegion(bounds, check.Reason);
        }

        private static void Postfix(Designator_Build __instance, (bool disabled, string reason)? __state)
        {
            if (__state is { } prior)
            {
                __instance.Disabled = prior.disabled;
                __instance.disabledReason = prior.reason;
            }
        }
    }

    [HarmonyPatch(typeof(Designator_Build), nameof(Designator_Build.DrawIcon))]
    internal static class JadeConstructionIcon
    {
        // Widgets.DefIcon drops the button's grayscale material for ThingDefs.
        private static bool Prefix(Designator_Build __instance, Rect rect, Material buttonMat)
        {
            if (!__instance.Disabled || __instance.PlacingDef is not ThingDef def ||
                (def != ListeningRoomDefs.YJZ_Decor_Crane &&
                 def != YunjianziOptionalBuildingDefs.SpiritConvergencePool &&
                 def != YunjianziOptionalBuildingDefs.CelestialDaoGate)) return true;

            rect.position += Vector2.Scale(def.uiIconOffset, rect.size);
            Widgets.DrawTextureFitted(rect, __instance.ResolvedIcon(), .85f * GenUI.IconDrawScale(def),
                def.graphicData.drawSize, __instance.iconTexCoords, def.uiIconAngle, buttonMat, .6f);
            return false;
        }
    }

    public class PlaceWorker_Realm : PlaceWorker
    {
        public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map,
            Thing thingToIgnore = null, Thing thing = null)
        {
            var moving = thing?.GetInnerIfMinified() ?? thingToIgnore?.GetInnerIfMinified();
            if (moving is Building && moving.def == checkingDef) return AcceptanceReport.WasAccepted;
            return JadeConstruction.Check(checkingDef);
        }
    }

    public sealed class PlaceWorker_SpringRange : PlaceWorker_Realm
    {
        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            var map = Find.CurrentMap;
            if (map == null || !center.InBounds(map)) return;
            bool gate = def == YunjianziOptionalBuildingDefs.CelestialDaoGate;
            GenDraw.DrawRadiusRing(center, gate ? CompJadeSpring.GateRadius : CompJadeSpring.PoolRadius,
                new Color(.38f,.89f,.78f,.55f), c => GenSight.LineOfSight(center,c,map,true));
            var network = map.GetComponent<JadeCourtyards>();
            network.RefreshRoutes();
            foreach (var n in network.nodes)
            {
                if (!n.live || n.parent == thing || (gate ? n.IsGate : !n.IsGate && n.upstream == null) ||
                    !center.InHorDistOf(n.location, CompJadeSpring.RelayRadius)) continue;
                // Repositioning a relay must not offer its own downstream branch as a source.
                var source = n;
                if (!gate && thing != null)
                    while (source != null && source.parent != thing) source = source.upstream;
                if (!gate && thing != null && source != null) continue;
                GenDraw.DrawLineBetween(center.ToVector3Shifted(), n.parent.DrawPos, SimpleColor.Cyan, .055f);
            }
        }
    }

    public sealed class PlaceWorker_UniqueDaoGate : PlaceWorker
    {
        public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map,
            Thing thingToIgnore = null, Thing thing = null)
        {
            var moving=thing?.GetInnerIfMinified() ?? thingToIgnore?.GetInnerIfMinified();
            if (checkingDef!=YunjianziOptionalBuildingDefs.CelestialDaoGate && !CompDaoRefit.Converted(moving))
                return AcceptanceReport.WasAccepted;
            return Available(map,moving,thingToIgnore);
        }

        internal static AcceptanceReport Available(Map map,Thing except=null,Thing ignore=null)
        {
            var gate=YunjianziOptionalBuildingDefs.CelestialDaoGate;
            const string conflict="本图已有问道仪或建造、改造计划。每张地图限一座。";
            bool Exists(ThingDef def,bool engineOnly=false)
            {
                if(def==null)return false;
                var things=def==ThingDefOf.MinifiedThing ? map.listerThings.ThingsInGroup(ThingRequestGroup.MinifiedThing) :
                    map.listerThings.ThingsOfDef(def);
                foreach(var t in things)
                {
                    if(t==ignore || t==except)continue;
                    var inner=t is Blueprint_Install plan ? plan.ThingToInstall : t.GetInnerIfMinified();
                    if(inner==null || inner==except || inner==ignore)continue;
                    if(t is not MinifiedThing && t.Faction!=Faction.OfPlayer)continue;
                    if(!engineOnly || inner.def==gate || CompDaoRefit.Converted(inner))return true;
                }
                return false;
            }
            if(Exists(gate) || Exists(gate.blueprintDef) || Exists(gate.frameDef) ||
               Exists(gate.installBlueprintDef) || Exists(gate.minifiedDef,true))return conflict;
            if(ModsConfig.OdysseyActive)
            {
                var engine=ThingDefOf.GravEngine;
                if(Exists(engine,true) || Exists(engine.installBlueprintDef,true) || Exists(engine.minifiedDef,true) ||
                   Exists(CompDaoRefit.Project?.frameDef) || Exists(CompDaoRefit.Project?.blueprintDef))return conflict;
            }
            return AcceptanceReport.WasAccepted;
        }
    }

    // Legacy duplicates stay intact and may be moved to other maps.
    public sealed class CompDaoGatePower : CompPowerPlant
    {
        protected override float DesiredPowerOutput =>
            parent.GetComp<CompJadeSpring>().Standby ? 0f : base.DesiredPowerOutput;
    }

    internal static class JadeVoyage
    {
        internal const string Bonus = "问道仪护航 · 航程 +25%  起飞冷却 −25%";

        internal static Building_GravEngine Ship(CompJadeSpring gate)
        {
            if (!ModsConfig.OdysseyActive || gate?.IsGate != true || !gate.Online) return null;
            if(gate.parent is Building_GravEngine own && Boosted(own))return own;
            foreach (var t in gate.parent.Map.listerThings.ThingsOfDef(ThingDefOf.GravEngine))
                if (t is Building_GravEngine engine && Boosted(engine)) return engine;
            return null;
        }

        internal static bool Aboard(CompJadeSpring gate) => Ship(gate) != null;

        internal static bool Boosted(Building_GravEngine engine)
        {
            if (!ModsConfig.OdysseyActive || !engine.Spawned || engine.Faction != Faction.OfPlayer) return false;
            var gate = engine.Map.GetComponent<JadeCourtyards>().Primary;
            return gate?.Online == true && engine.OnValidSubstructure(gate.parent);
        }
    }

    [HarmonyPatch(typeof(Building_GravEngine), nameof(Building_GravEngine.MaxLaunchDistance), MethodType.Getter)]
    internal static class DaoGateRange
    {
        private static void Postfix(Building_GravEngine __instance, ref int __result)
        {
            if (__result > 0 && JadeVoyage.Boosted(__instance)) __result = Mathf.FloorToInt(__result * 1.25f);
        }
    }

    [HarmonyPatch(typeof(Building_GravEngine), nameof(Building_GravEngine.ConsumeFuel))]
    internal static class DaoGateRecovery
    {
        private static void Prefix(Building_GravEngine __instance, out int __state) =>
            __state = __instance.cooldownCompleteTick;

        private static void Postfix(Building_GravEngine __instance, int __state)
        {
            int now = GenTicks.TicksGame;
            int until = __instance.cooldownCompleteTick;
            if (until != __state && until > now && JadeVoyage.Boosted(__instance))
                __instance.cooldownCompleteTick = now + Mathf.RoundToInt((until - now) * .75f);
        }
    }

    [HarmonyPatch(typeof(Building_GravEngine), nameof(Building_GravEngine.GetInspectString))]
    internal static class DaoGateShipInfo
    {
        private static void Postfix(Building_GravEngine __instance, ref string __result)
        {
            if (JadeVoyage.Boosted(__instance)) __result += "\n" + JadeVoyage.Bonus;
        }
    }
}
