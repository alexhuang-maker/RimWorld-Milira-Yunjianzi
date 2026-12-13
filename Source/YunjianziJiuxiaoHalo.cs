#if NET10_0_OR_GREATER
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Uncrowned heads use MilianHalo's original (306,210) atlas anchor and
    // 0.48 vertical offset. Only the projecting crown needs clearance.
    public sealed class PawnRenderNodeWorker_JiuxiaoHalo : PawnRenderNodeWorker
    {
        public override Vector3 OffsetFor(PawnRenderNode node, PawnDrawParms parms, out Vector3 pivot)
        {
            Vector3 offset = base.OffsetFor(node, parms, out pivot);
            var worn = parms.pawn.apparel?.WornApparel;
            if (worn == null) return offset;
            foreach (var item in worn)
            {
                if (item.def != YJZDefOf.YJZ_Apparel_JiuxiaoImmortalCrown) continue;
                bool side = parms.facing.IsHorizontal;
                bool left = parms.facing == Rot4.West || parms.facing == Rot4.North;
                offset.x += (left ? -1f : 1f) * (side ? 0.033f : 0.143f);
                offset.z += side ? 0.044f : 0.033f;
                break;
            }
            return offset;
        }
    }
}
#endif
