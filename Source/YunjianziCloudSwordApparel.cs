using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed class CompProperties_CloudSwordArray : CompProperties
    {
        public int swordCount = 6;
        public float radius = 1.22f;

        public CompProperties_CloudSwordArray()
        {
            compClass = typeof(CompCloudSwordArray);
        }
    }

    [StaticConstructorOnStartup]
    public sealed class CompCloudSwordArray : ThingComp
    {
        private static readonly Material Sword = MaterialPool.MatFrom(
            "Yunjianzi/Weapons/CloudArrayEdge", ShaderDatabase.TransparentPostLight);

        private CompProperties_CloudSwordArray Props => (CompProperties_CloudSwordArray)props;

        public override void CompDrawWornExtras()
        {
            Pawn pawn = (parent as Apparel)?.Wearer;
            if (pawn == null || !pawn.Drafted || !pawn.Spawned || pawn.Dead || pawn.Downed) return;

            int away=0;
            foreach(var thing in pawn.Map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Projectile_SwordShadow))
                if(thing is ThingYunjianziSwordShadow sword && sword.Owner==pawn && sword.Away && sword.ShadowIndex<6)
                    away|=1<<sword.ShadowIndex;
            for(int i=0;i<Props.swordCount;i++)
            {
                if((away&(1<<i))!=0)continue;
                var point=Slot(pawn,i,Props.radius,(Props.swordCount+1)/2,out var tilt,out var length,out var visible);
                if(!visible)continue;
                var blade=Matrix4x4.TRS(point,tilt,new Vector3(length*(pawn.Rotation.IsHorizontal?1.22f:1.35f),1,length));
                Graphics.DrawMesh(MeshPool.plane10,blade,Sword,0);
            }
        }

        internal static Vector3 Slot(Pawn pawn,int i,float radius,int pairs,out Quaternion tilt,out float length,out bool visible)
        {
            Vector3 center = pawn.DrawPos;
            Rot4 facing = pawn.Rotation;
            bool horizontal = facing.IsHorizontal;
            // Side views show the near rank only; the far three are occluded by it.
            center.y += facing == Rot4.North ? .04f : -.018f;
            int pair = i / 2;
            float side = i % 2 == 0 ? -1f : 1f;
            if (facing == Rot4.North || facing == Rot4.West) side = -side;
            float spread = pairs <= 1 ? 0f : pair / (float)(pairs - 1);
            float hover = Mathf.Sin(Find.TickManager.TicksGame * .035f + pair * .94f) * .052f;
            bool far = horizontal && (facing == Rot4.East ? side < 0 : side > 0);
            visible=!far;
            Vector3 local = new Vector3(side * radius * (.55f + .68f * spread),
                far ? -.004f : 0f, -.25f + .58f * spread + hover + (horizontal ? (far ? .14f : -.14f) : 0f));
            length = .92f + .23f * spread;
            tilt = Quaternion.AngleAxis(180f - side * (12f + 17f * spread), Vector3.up);
            if (horizontal)
            {
                float rear = facing == Rot4.East ? -1f : 1f;
                local.x = rear * (.83f + .38f * pair + (far ? .12f : 0f));
                local.z = -.20f + .18f * pair + (far ? .22f : 0f) + hover;
                tilt = Quaternion.AngleAxis(180f - rear * (14f + 9f * pair + (far ? 4f : 0f)), Vector3.up);
            }
            float wave=Find.TickManager.TicksGame*.046f+pair*1.18f+side*.47f;
            float bank=Mathf.Sin(wave);
            local.x+=side*.076f*Mathf.Cos(wave);
            local.z+=bank*.076f;
            tilt*=Quaternion.AngleAxis(6*bank,Vector3.up);
            return center+local;
        }
    }
}
