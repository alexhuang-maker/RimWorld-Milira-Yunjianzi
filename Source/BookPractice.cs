using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed partial class Window_YunjianziCultivationTree
    {
        // The book pauses the game. Resolve a seat once for the preview and again
        // on click, rather than doing reachability checks on every repaint.
        private (Building seat, string label, string tip)? practice;

        internal (Building seat, string label, string tip) PracticeAction()
        {
            var pawn = comp.Pawn;
            if (!comp.HasOpenedBoundScroll || pawn?.Spawned != true || pawn.Map != Find.CurrentMap ||
                pawn.Faction != Faction.OfPlayer || pawn.Dead)
                return (null,"无法修行","研读《问道录》后，可在所在地图上安排修行。");
            if (pawn.CurJobDef == YJZDefOf.YJZ_Breakthrough)
                return (null,"正在闭关","已安排闭关。入定后如需迎敌，可选中云间子使用「强行出关」。");
            if (pawn.Drafted || pawn.mindState?.enemyTarget != null)
                return (null,"战斗中","解除征召并脱离交战后可安排修行。");
            if (!pawn.IsColonistPlayerControlled || pawn.Downed || !pawn.Awake() || pawn.InMentalState ||
                pawn.stances.stunner.Stunned || comp.Praying || !pawn.jobs.IsCurrentJobPlayerInterruptible())
                return (null,"暂不可修行","需要清醒、行动自如，且当前事务可以中断。");

            if(comp.AtRetreatCap && comp.RetreatBlock is string block)return (null,"破境条件",block);
            bool closing = comp.CanBreakthrough;
            if (!closing && pawn.CurJobDef == YJZDefOf.YJZ_Meditate)
                return (null,"正在打坐","已安排打坐。悬停灵力条可查看修行估时。");
            if (!closing && comp.Missing <= .001f && comp.Energy >= comp.EnergyMax-.001f && !comp.NeedsRobePractice)
                return (null,"修行圆满","灵力和修为已满，当前无需打坐。");

            var seat = comp.BestSeat(closing);
            if (seat?.parent is not Building building)
            {
                var missing = comp.MissingPracticeSpot(closing);
                return (null, missing.label, missing.tip);
            }
            string target = $"{building.LabelShortCap}（{building.Position.x}, {building.Position.z}）";
            return closing
                ? (building, "闭关突破", $"前往{target}，突破至{CompYunjianziCultivation.RealmName(comp.Realm+1)}约需 {comp.RetreatHours(seat):0.##} 小时。\n点击查看闭关安排，确认后才会出发。")
                : (building, "打坐修行", $"前往{target}打坐，修行效率 ×{seat.TotalRecoveryFactor:0.##}。\n优先选择修行效率高的蒲团或修行台，效率相同时就近打坐。");
        }

        private bool DrawPracticeShortcut(Rect rect)
        {
            var shown = practice ??= PracticeAction();
            TooltipHandler.TipRegion(rect,shown.tip);
            if (!BookInk.ActionButton(rect,shown.label,BookInk.Jade,shown.seat != null,solid:true)) return false;
            var current = PracticeAction();
            practice = current;
            if (current.seat == null || current.seat != shown.seat || current.label != shown.label) return false;
            Close();
            comp.BeginMeditationOrBreakthrough(current.seat);
            return true;
        }
    }
}
