using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Keep the standard building draw path for components, ghosts and packed trees.
    public sealed class Graphic_QibaoTree : Graphic_Single
    {
        public override void DrawWorker(Vector3 loc, Rot4 rot, ThingDef thingDef, Thing thing, float extraRotation)
        {
            if (!(thing is Building_QibaoTree tree) || !tree.Spawned || rot != Rot4.North || extraRotation != 0)
            {
                base.DrawWorker(loc, rot, thingDef, thing, extraRotation);
                return;
            }
            Mesh mesh = tree.Breeze.Sample(tree, drawSize);
            DrawMeshInt(mesh, loc + DrawOffset(rot), QuatFromRot(rot), MatAt(rot, tree));
        }
    }

    // Coordinates follow the 1024 x 1536 sheet, measured from the upper left.
    internal sealed class QibaoBreeze
    {
        const int Step = 32, Cols = 1024 / Step, Rows = 1536 / Step;
        const float Tau = 2 * Mathf.PI;
        readonly Vector3[] vertices = new Vector3[(Cols + 1) * (Rows + 1)];
        readonly Mesh mesh;
        int sampled = -1;
        float pulse, drift, strength;

        internal QibaoBreeze()
        {
            var uv = new Vector2[vertices.Length];
            var triangles = new int[Cols * Rows * 6];
            int k = 0;
            for (int row = 0; row <= Rows; row++)
            for (int col = 0; col <= Cols; col++)
            {
                int a = row * (Cols + 1) + col, b = a + Cols + 1;
                uv[a] = new Vector2(col / (float)Cols, 1 - row / (float)Rows);
                if (col == Cols || row == Rows) continue;
                triangles[k++] = a; triangles[k++] = a + 1; triangles[k++] = b;
                triangles[k++] = a + 1; triangles[k++] = b + 1; triangles[k++] = b;
            }
            mesh = new Mesh { name = "YJZ_QibaoCrown", vertices = vertices, uv = uv, triangles = triangles };
        }

        internal void Release() => Object.Destroy(mesh);

        internal Mesh Sample(Building_QibaoTree tree, Vector2 size)
        {
            int tick = GenTicks.TicksGame;
            if (sampled == tick) return mesh;
            sampled = tick;
            float seed = (tree.thingIDNumber % 97) * (Tau / 97);
            float swell = Mathf.Sin((tick % 551) * (Tau / 551) + seed);
            drift = (tick % 387) * (Tau / 387) - seed;
            pulse = (tick % 251) * (Tau / 251) + .54f * swell + seed;
            float wind = Mathf.Clamp01(tree.Map.windManager.WindSpeed * .5f);
            strength = (.74f + .42f * wind) * (.72f + .28f * swell);

            for (int col = 0; col <= Cols; col++)
            {
                int x = col * Step;
                var wave = new Wave(this, x);
                for (int row = 0; row <= Rows; row++)
                {
                    int y = row * Step;
                    Vector2 d = wave.At(x, y);
                    vertices[row * (Cols + 1) + col] = new Vector3(
                        (x + d.x - 512) * (size.x / 1024), 0, (768 - y - d.y) * (size.y / 1536));
                }
            }
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            return mesh;
        }

        internal Vector2 Offset(float x, float y) => new Wave(this, x).At(x, y);

        // A passing gust reaches the three boughs at different times. Evaluate
        // the oscillations once per column, including the pendants' slower return.
        readonly struct Wave
        {
            readonly float crown, right, left, sway, swing;
            internal Wave(QibaoBreeze breeze, float x)
            {
                float phase = breeze.pulse - x * .00135f;
                float air = Mathf.Sin(breeze.drift - x * .00065f);
                float force = breeze.strength;
                sway = force * air;
                crown = force * Mathf.Sin(phase) + .46f * sway;
                right = force * Mathf.Sin(phase - .52f) + .32f * sway;
                left = force * Mathf.Sin(phase - .93f) + .42f * sway;
                swing = force * Mathf.Sin(phase - 1.18f) + .35f * sway;
            }

            static float Ramp(float a, float b, float v) => Mathf.SmoothStep(0, 1, (v - a) / (b - a));

            internal Vector2 At(float x, float y)
            {
                if (y >= 1088) return Vector2.zero;
                float top = Ramp(445, 229, y);
                float mid = Ramp(469, 687, x) * Ramp(322, 484, y) * Ramp(805, 558, y);
                float low = Ramp(529, 321, x) * Ramp(557, 759, y) * Ramp(1020, 824, y);
                float tip = Ramp(66, 421, Mathf.Abs(x - 505));
                float dx = 3.4f * sway * Ramp(1088, 220, y)
                    + (7 + 8 * tip) * top * crown + 10 * mid * right + 8 * low * left;
                float dy = (x - 505) * .011f * (top * crown + mid * right + low * left);

                // Gold fruit and jade drops rotate about their own suspension points.
                if (y > 346 && y < 580 && x < 462)
                    Hang(x, y, x < 364 ? 296 : 401, x < 364 ? 372 : 402, crown, ref dx, ref dy);
                else if (y > 562 && y < 787 && x > 634)
                    Hang(x, y, x < 736 ? 700 : 800, x < 736 ? 650 : 582, right, ref dx, ref dy);
                else if (y > 800 && x < 418)
                    Hang(x, y, x < 235 ? 194 : 324, x < 235 ? 855 : 858, left, ref dx, ref dy);
                return new Vector2(dx, dy);
            }

            void Hang(float x, float y, float pivot, float hook, float branch, ref float dx, ref float dy)
            {
                float h = y - hook;
                float weight = Ramp(-15, 42, h) * Ramp(96, 62, Mathf.Abs(x - pivot));
                float angle = .081f * swing;
                dx = Mathf.Lerp(dx, 3 * sway + 4 * branch + h * angle, weight);
                dy = Mathf.Lerp(dy, -(x - pivot) * angle - .5f * h * angle * angle, weight);
            }
        }
    }
}
