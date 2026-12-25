using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Odyssey systems use exact GravEngine def checks for boarding, ship placement and quests.
    // The architect entry supplies the costs; a completed building uses the real engine identity.
    public sealed class Building_DaoEngineProject : Building_GravEngine
    {
        public override void PostMake()
        {
            def=ThingDefOf.GravEngine;
            base.PostMake();
            GetComp<CompDaoRefit>().Complete();
        }
    }

    public sealed partial class CompDaoRefit : ThingComp
    {
        internal bool installed;
        internal Frame plan;
        internal static ThingDef Project => DefDatabase<ThingDef>.GetNamedSilentFail("YJZ_EngineRefit");
        internal static bool Converted(Thing thing) => thing is Building_GravEngine engine &&
            engine.GetComp<CompDaoRefit>()?.installed==true;

        public override void PostExposeData()
        {
            base.PostExposeData();
            if(Scribe.mode==LoadSaveMode.Saving && plan?.Destroyed==true)plan=null;
            Scribe_Values.Look(ref installed,"yjzEngineGate");
            Scribe_References.Look(ref plan,"yjzRefitFrame");
            // ThingWithComps calls PostExposeData in list order. Restore the extra
            // components here so their save fields participate in the same pass.
            if(installed && Scribe.mode==LoadSaveMode.LoadingVars)Attach();
        }

        private void Attach()
        {
            if(parent.GetComp<CompJadeSpring>()!=null)return;
            var gate=YunjianziOptionalBuildingDefs.CelestialDaoGate;
            int first=parent.AllComps.Count;
            foreach(var props in gate.comps)
            {
                var type=props.compClass;
                if(type!=typeof(CompJadeSpring) && type!=typeof(CompDaoGatePower) &&
                    type!=typeof(CompFlickable) && type!=typeof(CompBreakdownable))continue;
                if(type==typeof(CompFlickable) && parent.GetComp<CompFlickable>()!=null ||
                    type==typeof(CompBreakdownable) && parent.GetComp<CompBreakdownable>()!=null)continue;
                var comp=(ThingComp)Activator.CreateInstance(type);
                comp.parent=parent;
                parent.AllComps.Add(comp);
                comp.Initialize(props);
            }
            foreach(var stat in DaoEngineStats.Stats)stat.Worker.ClearCacheForThing(parent);
            if(Scribe.mode==LoadSaveMode.LoadingVars)return;
            for(int i=first;i<parent.AllComps.Count;i++)parent.AllComps[i].PostPostMake();
            if(!parent.Spawned)return;
            for(int i=first;i<parent.AllComps.Count;i++)parent.AllComps[i].PostSpawnSetup(false);
            parent.GetComp<CompDaoGatePower>().UpdateDesiredPowerOutput();
        }

        internal void Complete()
        {
            if(installed)return;
            float health=parent.HitPoints/(float)Math.Max(1,parent.MaxHitPoints);
            installed=true;
            Attach();
            parent.HitPoints=Math.Max(1,Mathf.RoundToInt(parent.MaxHitPoints*health));
            plan=null;
            if(parent.Spawned)
            {
                ((Building_GravEngine)parent).ForceSubstructureDirty();
                parent.Map.mapDrawer.MapMeshDirty(parent.Position,MapMeshFlagDefOf.Things);
                FleckMaker.Static(parent.Position,parent.Map,FleckDefOf.PsycastAreaEffect,3.6f);
                Messages.Message("云阙问道仪改造完成。逆重引擎已接管洞府，原有航行状态保留。",parent,MessageTypeDefOf.PositiveEvent,false);
            }
        }

        public override string TransformLabel(string label) => installed ? YunjianziOptionalBuildingDefs.CelestialDaoGate.label : label;
    }

    [StaticConstructorOnStartup]
    internal static class DaoEngineStats
    {
        internal static readonly StatDef[] Stats={StatDefOf.MaxHitPoints,StatDefOf.Beauty,StatDefOf.Mass,StatDefOf.MarketValue};
        static DaoEngineStats()
        {
            if(!ModsConfig.OdysseyActive)return;
            foreach(var stat in Stats)
            {
                stat.parts??=new List<StatPart>();
                stat.parts.Add(new StatPart_DaoEngine{parentStat=stat});
            }
        }
    }

    public sealed class StatPart_DaoEngine : StatPart
    {
        public override void TransformValue(StatRequest req,ref float val)
        {
            if(CompDaoRefit.Converted(req.Thing))
                val=YunjianziOptionalBuildingDefs.CelestialDaoGate.GetStatValueAbstract(parentStat);
        }
        public override string ExplanationPart(StatRequest req)=>CompDaoRefit.Converted(req.Thing)?"云阙问道仪改造":null;
    }

    // Vanilla looks up both switch sounds on the shared ThingDef. Engines receive
    // their generator per instance, so only fill a missing result for a converted engine.
    [HarmonyPatch(typeof(CompPowerTrader),nameof(CompPowerTrader.PowerOn),MethodType.Setter)]
    internal static class DaoEngineSwitchSounds
    {
        private static CompProperties Resolve(CompProperties configured,CompPowerTrader actual)
            => configured ?? (actual is CompDaoGatePower ? actual.props : null);

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var fallback=AccessTools.Method(typeof(DaoEngineSwitchSounds),nameof(Resolve));
            foreach(var ins in instructions)
            {
                yield return ins;
                if(ins.operand is MethodInfo m && m.Name=="CompDefForAssignableFrom" && m.IsGenericMethod &&
                    m.GetGenericArguments()[0]==typeof(CompPowerTrader))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call,fallback);
                }
            }
        }
    }

    // Discover the new generator without making every vanilla engine a transmitter.
    [HarmonyPatch(typeof(GridsUtility),nameof(GridsUtility.GetTransmitter))]
    internal static class DaoEngineGrid
    {
        private static void Postfix(IntVec3 c,Map map,ref Building __result)
        {
            if(__result==null && map.edificeGrid[c] is Building_GravEngine engine && CompDaoRefit.Converted(engine))
                __result=engine;
        }
    }

    [HarmonyPatch(typeof(Building_GravEngine),nameof(Building_GravEngine.BaseLabel),MethodType.Getter)]
    internal static class DaoEngineLabel
    {
        private static void Postfix(Building_GravEngine __instance,ref string __result)
        {
            if(CompDaoRefit.Converted(__instance))__result=YunjianziOptionalBuildingDefs.CelestialDaoGate.LabelCap;
        }
    }

    [HarmonyPatch(typeof(Building_GravEngine),"DrawAt")]
    internal static class DaoEngineView
    {
        private static bool Prefix(Building_GravEngine __instance,Vector3 drawLoc,bool flip)
        {
            if(!CompDaoRefit.Converted(__instance))return true;
            drawLoc.z+=1f;
            var def=YunjianziOptionalBuildingDefs.CelestialDaoGate;
            def.graphic.Draw(drawLoc,__instance.Rotation,__instance);
            foreach(var comp in __instance.AllComps)comp.DrawAt(drawLoc,flip);
            foreach(var comp in __instance.AllComps)comp.PostDraw();
            return false;
        }
    }

    [HarmonyPatch(typeof(Building_GravEngine),nameof(Building_GravEngine.Graphic),MethodType.Getter)]
    internal static class DaoEngineGraphic
    {
        private static void Postfix(Building_GravEngine __instance,ref Graphic __result)
        {
            if(CompDaoRefit.Converted(__instance))__result=YunjianziOptionalBuildingDefs.CelestialDaoGate.graphic;
        }
    }
}
