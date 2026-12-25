using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompDaoRefit
    {
        internal bool Working=>plan?.Spawned==true && plan.Map==parent.Map && plan.def==Project.frameDef;

        private AcceptanceReport Eligible()
        {
            if(installed || !parent.Spawned || parent.Faction!=Faction.OfPlayer || Project?.frameDef==null)
                return "需选中本方已安放的逆重引擎。";
            if(Working)return "改造正在进行。";
            var realm=JadeConstruction.Check(Project);
            if(!realm.Accepted)return realm;
            return PlaceWorker_UniqueDaoGate.Available(parent.Map);
        }

        private IntVec3 Site()
        {
            var map=parent.Map;
            // Keep the engine in service. Never place the temporary worksite over cargo,
            // an existing structure, a pawn or a ship component.
            foreach(var cell in parent.OccupiedRect().ExpandedBy(1).EdgeCells)
            {
                if(!cell.InBounds(map) || cell.Fogged(map) || !cell.Standable(map) ||
                    cell.GetThingList(map).Any(t=>t is Building or Blueprint or Pawn or Plant ||
                        t.def.category==ThingCategory.Item || t is Fire))continue;
                if(GenConstruct.CanPlaceBlueprintAt(Project,cell,Rot4.North,map).Accepted)return cell;
            }
            return IntVec3.Invalid;
        }

        internal Frame StartRefit()
        {
            var ok=Eligible();
            if(!ok.Accepted){Messages.Message(ok.Reason,parent,MessageTypeDefOf.RejectInput,false);return null;}
            var pos=Site();
            if(!pos.IsValid)
            {
                Messages.Message("请在引擎紧邻的外圈留一格空地，供工人搬料施工。",parent,MessageTypeDefOf.RejectInput,false);
                return null;
            }
            var frame=(Frame)ThingMaker.MakeThing(Project.frameDef);
            frame.SetFactionDirect(parent.Faction);
            GenSpawn.Spawn(frame,pos,parent.Map);
            if(!frame.Spawned)return null;
            plan=frame;
            Messages.Message("已安排问道仪改造。建造人员将向引擎旁的工程框架运送材料。",frame,MessageTypeDefOf.TaskCompletion,false);
            return frame;
        }

        internal void CancelRefit()
        {
            if(Working)plan.Destroy(DestroyMode.Cancel);
            plan=null;
        }

        public override void PostDeSpawn(Map map,DestroyMode mode=DestroyMode.Vanish)
        {
            if(!parent.BeingTransportedOnGravship && plan?.Spawned==true && plan.Map==map)
            {
                plan.Destroy(DestroyMode.Cancel);
                plan=null;
            }
            base.PostDeSpawn(map,mode);
        }

        private string Quote()
        {
            var def=Project;
            string cost=string.Join("、",def.CostListAdjusted(null).Select(c=>$"{c.thingDef.label} ×{c.count}"));
            return $"保留原引擎、船名、冷却和船体连接，完工后由云阙问道仪兼管航行与洞府。每图限一座。\n\n"+
                $"云间子达到金丹境后可改造。需要建造 {def.constructionSkillPrerequisite} 级，工作量 {def.GetStatValueAbstract(StatDefOf.WorkToBuild):0}。\n{cost}\n\n"+
                "在引擎旁占用一格施工。工人会自动备料，施工期间仍可使用引擎。取消工程退还已交材料。";
        }

        public override string CompInspectStringExtra()=>!installed && Working?
            $"问道仪改造 · {(plan.IsCompleted()?$"施工 {plan.PercentComplete:0%}":"等待备料")}":null;

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if(installed || !parent.Spawned || parent.Faction!=Faction.OfPlayer || Project==null)yield break;
            var icon=YunjianziOptionalBuildingDefs.CelestialDaoGate.uiIcon;
            if(Working)
            {
                yield return new Command_Action{defaultLabel="取消问道仪改造",icon=icon,
                    defaultDesc="取消工程并退回框架中的材料。原引擎继续运转。",
                    action=()=>Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        "取消问道仪改造？已投入的工时将失去，已送达的材料会退回。",CancelRefit))};
                yield break;
            }
            string desc=Quote();
            var command=new Command_Action{defaultLabel="改造成问道仪",icon=icon,defaultDesc=desc,
                action=()=>Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(desc+"\n\n开始改造这台逆重引擎？",()=>StartRefit()))};
            var check=Eligible();
            if(!check.Accepted)command.Disable(check.Reason);
            yield return command;
        }
    }

    // Hidden architect entries normally belong to an ideology. This particular
    // frame is an upgrade order issued by the player on their own engine.
    [HarmonyPatch(typeof(Ideo),nameof(Ideo.MembersCanBuild))]
    internal static class DaoRefitIsNotPrecept
    {
        private static void Postfix(Thing thing,ref bool __result)
        {
            if(!__result && thing is Frame && thing.def.entityDefToBuild?.defName=="YJZ_EngineRefit")
                __result=true;
        }
    }

    [HarmonyPatch(typeof(Frame),nameof(Frame.CompleteConstruction))]
    internal static class FinishDaoRefit
    {
        private static bool Prefix(Frame __instance)
        {
            if(!JadeConstruction.CheckWork(__instance).Accepted)return false;
            if(__instance.def.entityDefToBuild?.defName!="YJZ_EngineRefit")return true;
            var frame=__instance;
            if(!frame.Spawned || !frame.IsCompleted())return false;
            var map=frame.Map;
            var owner=map.listerThings.ThingsOfDef(ThingDefOf.GravEngine)
                .Select(t=>t.TryGetComp<CompDaoRefit>()).FirstOrDefault(c=>c?.plan==frame);
            if(owner==null || owner.installed || owner.parent.Faction!=Faction.OfPlayer ||
                !PlaceWorker_UniqueDaoGate.Available(map,frame).Accepted)
            {
                frame.Destroy(DestroyMode.Cancel);
                Messages.Message("改造目标已移动或本图已有问道仪，工程材料已退回。",MessageTypeDefOf.RejectInput,false);
                return false;
            }
            owner.Complete();
            frame.resourceContainer.ClearAndDestroyContents();
            frame.Destroy();
            return false;
        }
    }

    // A vanilla failure would make an independent blueprint without an engine owner.
    [HarmonyPatch(typeof(Frame),nameof(Frame.FailConstruction))]
    internal static class RetryDaoRefit
    {
        private static bool Prefix(Frame __instance)
        {
            if(__instance.def.entityDefToBuild?.defName!="YJZ_EngineRefit")return true;
            __instance.workDone=0;
            Messages.Message("问道仪调试失误，需要重新施工。已交付的材料保留。",__instance,MessageTypeDefOf.NegativeEvent,false);
            return false;
        }
    }
}
