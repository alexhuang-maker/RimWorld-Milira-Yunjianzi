using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed class CompProperties_LegacyBrocade : CompProperties
    {
        public CompProperties_LegacyBrocade() => compClass=typeof(CompLegacyBrocade);
    }

    // Pre-split saves used one Def for a material, an uncut starter and a folded robe.
    // New material has no wardrobe. Only old items can ever enter this recovery path.
    public sealed class CompLegacyBrocade : ThingComp
    {
        private bool material=true;
        private CompCloudWardrobe old;
        internal bool Pending => old!=null;
        internal bool IsGarment => Pending && (old.Imprinted || old.Cut!=0);
        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref material,"yjzBrocadeMaterial",false);
            if(material)return;
            if(Scribe.mode==LoadSaveMode.LoadingVars)old=new CompCloudWardrobe{parent=parent};
            old?.PostExposeData();
        }
        public override string TransformLabel(string label)=>!Pending ? label :
            IsGarment ? "云间道袍（旧存档）" : "旧版衣料（待确认）";
        public override string CompInspectStringExtra()=>!Pending ? null : IsGarment ?
            "保留修习记录，落地后恢复为折叠道袍。" :
            "旧版开局衣料和织锦共用编号。请选择用途，确认前不会被炼制或吸收。";
        internal void KeepMaterial()
        {
            if(!Pending || IsGarment || !parent.Spawned || parent.Destroyed)return;
            material=true;
            old=null;
        }
        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            // Contents of a caravan or chest keep all serialized fields until safely dropped.
            if(IsGarment)parent.Map.GetComponent<LegacyRobeRecovery>().pending.Add(this);
        }
        internal void Recover()
        {
            if(old==null || !parent.Spawned || parent.Destroyed)return;
            var result=ThingMaker.MakeThing(YJZDefOf.YJZ_Item_FoldedCloudRobe);
            old.Transfer(result.TryGetComp<CompCloudWardrobe>());
            CompCloudWardrobe.ReplaceOnMap(parent,result);
        }
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if(old==null || !parent.Spawned)yield break;
            yield return new Command_Action{
                defaultLabel=IsGarment?"取回旧道袍":"认领旧版道袍",
                defaultDesc=IsGarment?"保留原有修习与换形冷却。":"仅供旧存档开匣后尚未裁衣的玩家。用这匹旧锦换回一件折叠道袍，不能再拆成织锦。",
                icon=CompCloudWardrobe.Icon(old.Cut),
                action=()=>{if(IsGarment)Recover();else Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    "旧版未裁的织锦与开局衣料无法区分。确定用这一匹认领道袍？认领后不能还原为炼材。",Recover));}
            };
            if(IsGarment)yield break;
            yield return new Command_Action{
                defaultLabel="留作云间织锦",
                defaultDesc="将旧版衣料确认为炼材。可供炼器和淬炼，不能再认领为道袍。",
                icon=parent.def.uiIcon,
                action=()=>Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    "确定将这匹旧版衣料留作云间织锦？确认后工坊可以取用，不能再认领为道袍。",KeepMaterial))
            };
        }
    }

    public sealed class LegacyRobeRecovery : MapComponent
    {
        internal readonly HashSet<CompLegacyBrocade> pending=new HashSet<CompLegacyBrocade>();
        public LegacyRobeRecovery(Map map):base(map){}
        public override void MapComponentTick()
        {
            if(pending.Count==0)return;
            foreach(var legacy in pending)
                if(legacy.parent.Map==map && legacy.IsGarment)legacy.Recover();
            pending.Clear();
        }
    }
}
