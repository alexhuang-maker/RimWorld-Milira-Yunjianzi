using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Sword effects always use the cyan channel of the shared glow/ribbon renderer.
    // Only the lightning spells choose their channel from the caster's realm.
    internal static class SwordPalette
    {
        internal const int Cyan = 0;
        internal static Color Edge => LightningPalette.Edge(Cyan);
        internal static Color Core => LightningPalette.Core(Cyan);
        internal static Color Glow(float alpha) => LightningPalette.Glow(Cyan, alpha);

        internal static void Sparks(Vector3 point, Map map)
        {
            if (!point.ShouldSpawnMotesAt(map)) return;
            point += new Vector3(Rand.Value - .5f, 0f, Rand.Value - .5f);
            var fleck = FleckMaker.GetDataStatic(point, map, FleckDefOf.MicroSparks, Rand.Range(.8f, 1.2f));
            fleck.instanceColor = Edge;
            fleck.rotationRate = Rand.Range(-12f, 12f);
            fleck.velocityAngle = Rand.Range(35, 45);
            fleck.velocitySpeed = 1.2f;
            map.flecks.CreateFleck(fleck);
        }
    }

    [StaticConstructorOnStartup]
    internal static class CloudSwordSpirit
    {
        static readonly Material Light = MaterialPool.MatFrom(
            "Yunjianzi/Apparel/CloudSwordArray/CloudSwordBlade", ShaderDatabase.TransparentPostLight);

        // One draw per sword. Only the two detached vanes rotate, so the edge
        // and the star keep their proportions even at full speed.
        const int Steps = 24;
        static readonly Mesh[] poses = new Mesh[Steps + 1];

        static readonly MaterialPropertyBlock Tint = new MaterialPropertyBlock();

        internal static void Draw(Matrix4x4 transform, int slot, float speed, float opacity = 1f)
        {
            float phase = (GenTicks.TicksGame % 183) * (2 * Mathf.PI / 183) + (slot / 2) * .85f;
            float open = .19f + .16f * Mathf.Sin(phase);
            int pose = Mathf.RoundToInt(Steps * Mathf.SmoothStep(open, 1f, speed));
            if (poses[pose] == null) poses[pose] = Build(pose);
            if (opacity >= 1f)
                Graphics.DrawMesh(poses[pose], transform, Light, 0);
            else if (opacity > 0f)
            {
                Tint.SetColor(ShaderPropertyIDs.Color, new Color(1f, 1f, 1f, opacity));
                Graphics.DrawMesh(poses[pose], transform, Light, 0, null, 0, Tint);
            }
        }

        static Mesh Build(int pose)
        {
            // Pixel coordinates in the 724 x 2172 master. The diagonal seams
            // run through the clear gaps between the wings and the jewel.
            var points = new Vector3[32];
            var uv = new Vector2[32];
            var faces = new int[48];
            int n = 0, f = 0;
            void Corner(float x, float y, int side)
            {
                uv[n] = new Vector2(x / 724, 1 - y / 2172);
                var point = new Vector3(x - 362, 0, 1086 - y);
                if (side != 0)
                {
                    var hinge = new Vector3(side * 94, 0, -516);
                    float angle = side * (5f - pose * (17f / Steps));
                    point = hinge + Quaternion.AngleAxis(angle, Vector3.up) * (point - hinge);
                }
                points[n++] = point / 2172f;
            }
            void Strip(int y0, int y1, int l0, int r0, int l1, int r1, int side = 0)
            {
                int i = n;
                Corner(l0, y0, side); Corner(r0, y0, side);
                Corner(l1, y1, side); Corner(r1, y1, side);
                faces[f++] = i; faces[f++] = i + 1; faces[f++] = i + 2;
                faces[f++] = i + 1; faces[f++] = i + 3; faces[f++] = i + 2;
            }
            Strip(0, 1200, 0, 724, 0, 724);
            Strip(1200, 1536, 272, 452, 272, 452);
            Strip(1536, 1680, 272, 452, 312, 412);
            Strip(1680, 2172, 0, 724, 0, 724);
            Strip(1200, 1536, 0, 272, 0, 272, -1);
            Strip(1536, 1680, 0, 272, 0, 312, -1);
            Strip(1200, 1536, 452, 724, 452, 724, 1);
            Strip(1536, 1680, 452, 724, 412, 724, 1);
            return new Mesh { name = "YJZ_CloudSword_" + pose, vertices = points, uv = uv, triangles = faces };
        }
    }
}
