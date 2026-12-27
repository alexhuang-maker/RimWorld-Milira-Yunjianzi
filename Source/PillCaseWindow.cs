using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using static Yunjianzi.AlchemyPillEffect;
using static Yunjianzi.BookInk;

namespace Yunjianzi
{
    internal sealed class PillCaseWindow : Window
    {
        private readonly CompYunjianziCultivation c;
        private readonly (Thing pill, int held, int available, AcceptanceReport report, string effect)[] stock;
        private Pawn Pawn => c.Pawn;
        protected override float Margin => 0;
        public override Vector2 InitialSize => new Vector2(646, 414);
        private int editing = -1;

        internal PillCaseWindow(CompYunjianziCultivation c)
        {
            this.c = c;
            forcePause = true;
            doWindowBackground = doCloseX = false;
            absorbInputAroundWindow = closeOnClickedOutside = true;
            stock = PillCase.Kinds.Select(id =>
            {
                var def = PillCase.Group(id).DefaultThingDef;
                var (nearest, available) = PillCase.Available(Pawn, def);
                int held = Pawn.inventory.Count(def);
                var pill = held > 0 ? Pawn.inventory.innerContainer.First(t => t.def == def) : nearest;
                return (pill, held, available, PillCase.Check(Pawn, pill, held > 0), Effect(id));
            }).ToArray();
        }

        private string Effect(string id) => id switch
        {
            Guiyuan => c.Energy >= c.EnergyMax - .001f ? "灵力已满" :
                $"回灵 +{Mathf.Min(c.EnergyMax - c.Energy, .4f * c.EnergyMax):0.##}",
            Xumai => HasTreatableInjury(Pawn) ? "疗伤至多 12 点" : "无伤可疗",
            Lingqi => c.Missing <= .001f ? "本境已圆满" : $"修为 +{Mathf.Min(c.Missing, c.PillGain):0.##}",
            Zuowang => c.zuowangTicks > 0 ? "药力尚存" : c.Missing <= .001f ? "本境已圆满" : "静修加速 6 小时",
            Ningshen => c.WornRobe is not { } robe ? "需穿道袍" :
                robe.CanAddFocus && robe.CanAddWash ? "重抽、洗纹各 +1" :
                robe.CanAddFocus ? "仅重抽 +1" : robe.CanAddWash ? "仅洗纹 +1" : "暂无收益",
            Daoyuan => c.HasDaoChoice ? "重选道途" : "尚未择道",
            _ => ""
        };

        private static void Label(Rect r, string text, Color color, bool left = false)
        {
            Text.Anchor = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            GUI.color = color;
            Widgets.Label(r, text);
            GUI.color = Color.white;
        }

        public override void DoWindowContents(Rect rect)
        {
            if (!PillCase.CanOpen(Pawn)) { Close(); return; }
            var color = GUI.color;
            var font = Text.Font;
            var anchor = Text.Anchor;
            bool wrap = Text.WordWrap;
            try
            {
                GUI.color = Color.white;
                Text.WordWrap = false;
                Page(rect,7f);
                Widgets.DrawBoxSolid(new Rect(12,46,622,28),Wash);
                Widgets.DrawBoxSolid(new Rect(12,76,622,328),Fade(Cream,.58f));
                Text.Font = GameFont.Medium;
                Label(new Rect(22,9,152,34), "随身丹匣", Ink, true);
                Text.Font = GameFont.Small;
                Label(new Rect(147,12,396,30), $"灵力  {c.Energy:0.#} / {c.EnergyMax:0.#}      修为  {c.EnergyMax:0.#} / {c.RealmEnergyCap:0.#}", Jade);
                if (ActionButton(new Rect(567,12,58,29), "关闭", Walnut)) { Close(); return; }
                Label(new Rect(24,48,90,24), "丹药", Walnut, true);
                Label(new Rect(133,48,127,24), "药效", Walnut, true);
                Label(new Rect(261,48,50,24), "随身", Walnut);
                Label(new Rect(311,48,50,24), "可取", Walnut);
                Label(new Rect(369,48,98,24), "常备", Walnut);
                Label(new Rect(474,48,76,24), "补货", Walnut);
                Label(new Rect(559,48,66,24), "用药", Walnut);
                TooltipHandler.TipRegion(new Rect(311,48,50,24),"地图上能抵达、未被禁用且可以预留的丹药，不含随身库存。");
                TooltipHandler.TipRegion(new Rect(369,48,181,24),"按常备量自动补货，设为 0 即停补。只补货，不会自动服药。");
                Rule(new Rect(12,74,622,1), Cinnabar);
                for (int i = 0; i < stock.Length; i++)
                    if (DrawRow(i, 76 + i * 47)) return;
                Rule(new Rect(12,360,622,1), Fade(Cinnabar,.68f));
                if (editing >= 0) DrawTargets();
                else Label(new Rect(12,365,622,36), c.CanFetchPill
                    ? "点常备数字可直接选数量，设为 0 停补。空闲时自动补货，点「取用」会去取药服下。"
                    : "征召或交战中只能服用随身丹药。点常备数字可调整补货数量。", Walnut);
            }
            finally
            {
                GUI.color = color;
                Text.Font = font;
                Text.Anchor = anchor;
                Text.WordWrap = wrap;
            }
        }

        public override void OnCancelKeyPressed()
        {
            if (editing < 0) { base.OnCancelKeyPressed(); return; }
            editing = -1;
            Event.current.Use();
        }

        private void DrawTargets()
        {
            string id = PillCase.Kinds[editing];
            var group = PillCase.Group(id);
            int target = Pawn.inventoryStock.GetDesiredCountForGroup(group);
            Label(new Rect(22,366,132,36),group.DefaultThingDef.label+" · 常备",Cinnabar,true);
            float step = 411f / (group.max+1);
            for (int n=0; n<=group.max; n++)
                if (ActionButton(new Rect(151+n*step,369,step-4,30),n==0 ? "停补" : n.ToString(),n==target ? Cinnabar : Walnut,solid:n==target))
                {
                    if (n != target) PillCase.SetTarget(Pawn,id,n);
                    editing=-1;
                    return;
                }
            if (ActionButton(new Rect(567,369,58,30),"取消",Walnut)) editing=-1;
        }

        internal static string RestockLabel(int target, int held, int available)
        {
            if (target == 0) return "停补";
            if (held >= target) return "已备齐";
            int shortfall = target - held - available;
            return shortfall > 0 ? $"缺 {shortfall} 枚" : $"待补 {target-held}";
        }

        private bool DrawRow(int i, float y)
        {
            string id = PillCase.Kinds[i];
            var group = PillCase.Group(id);
            var def = group.DefaultThingDef;
            var (pill, held, available, report, effect) = stock[i];
            var row = new Rect(15,y,616,46);
            if (editing == i) Widgets.DrawBoxSolid(row, Chosen);
            else if (Mouse.IsOver(row)) Widgets.DrawBoxSolid(row, Wash);
            else if (i % 2 == 0) Widgets.DrawBoxSolid(row, Fade(Walnut,.042f));
            Widgets.DrawTextureFitted(new Rect(25,y+8,30,30),def.uiIcon,1f);
            Label(new Rect(66,y,66,46), def.label, Ink, true);
            Label(new Rect(133,y,127,46), effect, Walnut, true);
            Label(new Rect(261,y,50,46), held.ToString(), held > 0 ? Jade : Walnut);
            Label(new Rect(311,y,50,46), available.ToString(), Walnut);
            TooltipHandler.TipRegion(new Rect(15,y,345,46), def.description);

            int target = Pawn.inventoryStock.GetDesiredCountForGroup(group);
            if (ActionButton(new Rect(369,y+9,29,28), "−", Walnut, target > 0)) { editing=-1; PillCase.SetTarget(Pawn,id,target-1); }
            var number = new Rect(401,y+8,34,30);
            if (ActionButton(number,target.ToString(),editing == i ? Cinnabar : Ink,solid:editing==i)) editing = editing == i ? -1 : i;
            TooltipHandler.TipRegion(number,"点击直接选择常备量。设为 0 停补。");
            if (ActionButton(new Rect(438,y+9,29,28), "+", Walnut, target < group.max)) { editing=-1; PillCase.SetTarget(Pawn,id,target+1); }
            var restock = new Rect(474,y,76,46);
            Label(restock, RestockLabel(target,held,available), target == 0 ? Walnut : held+available < target ? Cinnabar : Jade);
            TooltipHandler.TipRegion(restock, target == 0 ? "已停补，仍可手动服药。" : held >= target ? "随身数量已达到常备量。" :
                $"还需补 {target-held} 枚，地图上可取 {available} 枚。\n空闲时按随身物资规则补货。缺药时可在炼丹炉安排炼制。");

            var action = new Rect(559,y+7,66,32);
            string name = held > 0 ? "服用" : available == 0 ? "缺药" : c.CanFetchPill ? "取用" : "需随身";
            TooltipHandler.TipRegion(action, report.Accepted
                ? (held > 0 ? "原地服用一枚。" : "前往最近的可用丹药处服用一枚。")
                : report.Reason ?? "当前无法服丹。");
            if (!ActionButton(action,name,id == Daoyuan ? Cinnabar : Jade,report.Accepted,solid:true)) return false;
            Close();
            PillCase.Use(Pawn,pill,held > 0);
            return true;
        }
    }
}
