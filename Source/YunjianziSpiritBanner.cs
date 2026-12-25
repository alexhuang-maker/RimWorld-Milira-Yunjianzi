using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed class CompProperties_SpiritBanner : CompProperties
    {
        public GraphicData graphicData;
        public CompProperties_SpiritBanner() => compClass = typeof(CompSpiritBanner);
    }

    // Only the pedestal is printed on the map. A faint luminous pass keeps the
    // cloud seal readable through the translucent veil in both sun and shade.
    [StaticConstructorOnStartup]
    public sealed class CompSpiritBanner : ThingComp
    {
        private const float Tau = 2f * Mathf.PI;
        private static readonly MaterialPropertyBlock Tint = new MaterialPropertyBlock();
        private Material light;

        public override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (!parent.Spawned) return;
            var data = ((CompProperties_SpiritBanner)props).graphicData;
            var veil = data.Graphic.MatSingle;
            if (light == null) light = MaterialPool.MatFrom(data.texPath, ShaderDatabase.MoteGlow, Color.white);

            int tick = GenTicks.TicksGame + (parent.thingIDNumber & 1023) * 37;
            float cycle = Tau * (tick % 288) / 288f;
            float breath = .5f + .5f * Mathf.Sin(cycle);
            drawLoc.y = AltitudeLayer.BuildingOnTop.AltitudeFor() + .003f;
            Vector3 p = drawLoc + data.drawOffset;
            p.z += .046f * Mathf.Sin(cycle);
            float w = data.drawSize.x, h = data.drawSize.y;
            Draw(veil, p, w, h, new Color(.90f, 1f, 1f, .52f + .075f*breath));
            p.y += .002f;
            Draw(light, p, w, h, new Color(1f, 1f, 1f, .18f + .045f*breath));

            // The pearl on the base stays put. Only the light drifts upwards.
            Vector3 pearl = drawLoc + parent.def.graphicData.drawOffset;
            pearl.z -= (370f / 512 - .5f) * parent.def.graphicData.drawSize.y;
            pearl.y += .006f;
            Draw(SpringView.Art.Soft, pearl, .32f, .32f, new Color(.43f, 1f, .94f, .6f));
            Draw(SpringView.Art.Soft, pearl + new Vector3(0,0,.22f), .13f, .68f,
                new Color(.60f, 1f, .95f, .29f + .14f*breath));
            for (int i=0; i<6; i++)
            {
                int life = 132 + 9*i;
                float t = Mathf.Repeat((tick % life)/(float)life + i/6f, 1);
                float side = i%2 == 0 ? 1 : -1;
                float x = side * (.04f + .34f * Mathf.SmoothStep(0,1,t)) + .05f*Mathf.Sin(t*Tau + i);
                float envelope = Mathf.Sin(t*Mathf.PI);
                float size = (.025f + .027f*envelope) * (i%3 == 0 ? 1.5f : 1f);
                var spark = pearl + new Vector3(x, .002f, t*(1.51f + .065f*i));
                Draw(i%3 == 0 ? SpringView.Art.StarGlint : SpringView.Art.Bead, spark, size*.72f, size,
                    new Color(.80f,1f,1f,.9f*envelope));
            }
        }

        private static void Draw(Material mat, Vector3 pos, float width, float height, Color color)
        {
            Tint.SetColor(ShaderPropertyIDs.Color, color);
            var matrix = Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(width,1,height));
            Graphics.DrawMesh(MeshPool.plane10, matrix, mat, 0, null, 0, Tint);
        }
    }
}