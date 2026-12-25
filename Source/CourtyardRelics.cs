using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    // One active display per story. The physical keepsakes are never removed.
    public sealed partial class GameComponent_YunjianziPursuit
    {
        internal int display = -1;
        internal Thing remotePool;
        internal Bill voyageBill;
        internal bool leftForVoyage;
        internal static readonly string[] Keepsakes = { "未竟公理", "葬星碑骸", "无光日冕" };
        internal string DisplayName => display>=0 && display<3 && Cleared(display) ? Keepsakes[display] : "空置";
        internal bool HasDisplay(int id) => display==id && Cleared(id);
        internal bool MayForesee(Pawn p) => HasDisplay(0) && p!=null && target==p;
        internal bool ExtendsGate(SpringLink link, Map map) => link.gate == null && link.pool!=null &&
            link.pool.parent==remotePool && HasDisplay(1) && target?.Map==map &&
            target.CurJobDef==YJZDefOf.YJZ_Breakthrough && target.CurJob?.GetTarget(Verse.AI.TargetIndex.B).Thing is Building seat &&
            target.Position==seat.Position;

        private void ExposeDisplay()
        {
            if(Scribe.mode==LoadSaveMode.Saving)
            {
                if(remotePool?.Destroyed==true) remotePool=null;
                if(voyageBill!=null && voyageBill.billStack?.Bills.Contains(voyageBill)!=true) voyageBill=null;
            }
            Scribe_Values.Look(ref display,"yjz_relicDisplay",-1);
            Scribe_References.Look(ref remotePool,"yjz_relicPool");
            Scribe_References.Look(ref voyageBill,"yjz_voyageBill");
            Scribe_Values.Look(ref leftForVoyage,"yjz_leftForVoyage");
        }
        internal void SelectDisplay(int id,Thing pool=null,Bill bill=null)
        {
            if (id != -1 && (id<0 || id>=3 || !Cleared(id))) return;
            if (id==1 && (pool?.Spawned!=true || pool.Faction!=Faction.OfPlayer ||
                pool.TryGetComp<CompJadeSpring>() is not { IsGate:false })) return;
            if (id==2 && (bill?.billStack?.billGiver is not Building_AlchemyFurnace f ||
                !f.Spawned || f.Faction!=Faction.OfPlayer || target?.Map!=f.Map ||
                !f.BillStack.Bills.Contains(bill) || bill.suspended)) return;
            display=id;
            remotePool=id==1 ? pool : null;
            voyageBill=id==2 ? bill : null;
            leftForVoyage=false;
        }

        internal void DisplayMenu(CompJadeSpring selected)
        {
            var options=new List<FloatMenuOption>();
            var map=selected.parent.Map;
            if (Cleared(1))
                options.Add(new FloatMenuOption("葬星碑骸 · 闭关时让本院享受断联养护"+(selected.IsGate?"（请先选聚元池）":""),
                    selected.IsGate ? null : ()=>SelectDisplay(1,selected.parent)));
            if (Cleared(2))
            {
                var f=map.listerThings.ThingsOfDef(JadeGardenDefs.YJZ_AlchemyFurnace)
                    .OfType<Building_AlchemyFurnace>().FirstOrDefault(t=>t.Faction==Faction.OfPlayer);
                var orders=f?.BillStack.Bills;
                if (orders==null || !orders.Any(b=>!b.suspended) || target?.Map!=map)
                    options.Add(new FloatMenuOption("无光日冕 · 请在出发前备好未暂停的丹炉账单",null));
                else foreach (var bill in orders.Where(b=>!b.suspended))
                    options.Add(new FloatMenuOption($"无光日冕 · 离家后优先一次　{orders.IndexOf(bill)+1}. {bill.Label}",
                        ()=>SelectDisplay(2,bill:bill)));
            }
            if (Cleared(0))
                options.Add(new FloatMenuOption("未竟公理 · 重抽衣纹前预览下一手",()=>SelectDisplay(0)));
            if (display!=-1) options.Add(new FloatMenuOption("撤下陈列",()=>SelectDisplay(-1)));
            if (options.Count==0) Messages.Message("拔除葬星碑庭、吞日魔枢或曲理圣所后，可在这里陈列相应遗物。",MessageTypeDefOf.RejectInput,false);
            else Find.WindowStack.Add(new FloatMenu(options));
        }

        internal string DisplayTip => "按根除记录解锁，陈列一件，不消耗实物。换展会撤销之前的安排。\n" +
            (display==1 ? "闭关期间，同图须有运转的问道仪。选定的独立聚元池可养护神机，接通时不叠加。\n"+
                (remotePool?.Spawned==true ? "当前庭院 "+remotePool.Position : "原聚元池已移除，请重新指定。") :
             display==2 ? "外出期间优先安排一炉。照常投料，不打断正在炼制的丹药。回家后未使用的安排作废。\n"+
                (voyageBill==null ? "待重新指定" : "已选 "+voyageBill.Label) :
             display==0 ? "在灵宝鉴重抽衣纹时先看候选，确认才扣凝神。":"点击选择已解锁的遗物。");

        internal void TrackVoyage()
        {
            if (voyageBill==null) return;
            if (!HasDisplay(2) || voyageBill.billStack?.billGiver is not Building_AlchemyFurnace f ||
                !f.Spawned || f.Faction!=Faction.OfPlayer || !f.BillStack.Bills.Contains(voyageBill) || target==null || target.Dead)
            { voyageBill=null;return; }
            if (target.MapHeld!=f.Map) leftForVoyage=true;
            else if (leftForVoyage) voyageBill=null;
        }
        internal Bill PreferredBill(Building_AlchemyFurnace f) =>
            voyageBill!=null && voyageBill.billStack==f.BillStack && !voyageBill.suspended &&
            HasDisplay(2) && f.Faction==Faction.OfPlayer && target!=null && !target.Dead && target.MapHeld!=f.Map
                ? voyageBill : null;
    }

    public sealed partial class Building_AlchemyFurnace
    {
        public override void Notify_StartForming(Pawn billDoer)
        {
            base.Notify_StartForming(billDoer);
            var story=GameComponent_YunjianziPursuit.Instance;
            if(story!=null && ActiveBill!=null && ActiveBill==story.PreferredBill(this))
            {
                story.voyageBill=null;
                Messages.Message("无光日冕 · "+ActiveBill.Label+"已入炉，账单继续按原顺序安排。",this,MessageTypeDefOf.PositiveEvent,false);
            }
        }
    }

    // Give the vanilla ingredient search the preferred order only for this lookup.
    // Suspensions, work permissions and reservations still belong to the bill giver.
    [HarmonyPatch(typeof(WorkGiver_DoBill),"StartOrResumeBillJob")]
    internal static class VoyageBillPriority
    {
        internal static void Prefix(IBillGiver giver,out (Bill bill,int index) __state)
        {
            __state=default;
            if (giver is not Building_AlchemyFurnace f || f.ActiveBill!=null) return;
            var bill=GameComponent_YunjianziPursuit.Instance?.PreferredBill(f);
            if (bill==null) return;
            int index=f.BillStack.Bills.IndexOf(bill);
            if (index<=0) return;
            __state=(bill,index);
            f.BillStack.Reorder(bill,-index);
        }
        internal static void Finalizer((Bill bill,int index) __state)
        {
            var stack=__state.bill?.billStack;
            if(stack!=null && stack.Count>__state.index && stack[0]==__state.bill)
                stack.Reorder(__state.bill,__state.index);
        }
    }
}
