using System.Collections.Generic;
using UnityEngine;
using Verse;
using RimWorld;
namespace Yunjianzi
{
    public sealed class HolyWornNode : PawnRenderNode_Apparel
    {
        public HolyWornNode(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree)
            : base(pawn, props, tree) { }

        public override GraphicMeshSet MeshSetFor(Pawn pawn) => HumanlikeMeshPoolUtility.GetHumanlikeBodySetForPawn(pawn);

        protected override IEnumerable<Graphic> GraphicsFor(Pawn pawn)
        {
            yield return GraphicDatabase.Get<Graphic_Multi>(Props.texPath,
                ShaderDatabase.Cutout, Vector2.one, apparel.DrawColor);
        }
    }

    public sealed class HolyWornWorker : PawnRenderNodeWorker_Apparel_Body
    {
        public override Vector3 OffsetFor(PawnRenderNode node, PawnDrawParms parms, out Vector3 pivot)
        {
            var offset = base.OffsetFor(node, parms, out pivot);
            if (node.apparel?.TryGetComp<CompFireGourd>() != null)
            {
                offset.z += .095f;
                if (parms.facing == Rot4.South) offset.x -= .045f;
            }
            return offset;
        }

        public override bool CanDrawNow(PawnRenderNode node,PawnDrawParms parms) =>
            base.CanDrawNow(node,parms) && node.apparel?.TryGetComp<CompFireGourd>()?.Pouring != true && node.apparel?.TryGetComp<CompWindBell>()?.Open != true;
    }
}
