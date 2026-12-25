using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Fit the continuous painted shoreline to the 5 x 3 footprint. The atlas
    // has transparent margins, and its wider end and narrow end have different
    // centrelines. Measure the banks once; do not stamp 15 copies of the pool.
    [StaticConstructorOnStartup]
    internal static class GourdSurface
    {
        private static readonly Mesh[] strips = new Mesh[4 * 32 * 2];

        internal static void Draw(int pattern, int frame, bool mirror, Matrix4x4 matrix)
        {
            int i = Mathf.Clamp(pattern - 1, 0, 3);
            int slot = (i * 32 + frame) * 2 + (mirror ? 1 : 0);
            var mesh = strips[slot];
            if (mesh == null) strips[slot] = mesh = Make(i, frame, mirror);
            ElementMotionArt.Draw((SpellShape)((int)SpellShape.Spill + i), mesh, matrix);
        }

        private static Mesh Make(int index, int frame, bool mirror)
        {
            // Cooling frames keep the same registration as the mature fire.
            byte[] mask = index == 0 ? GourdSpillMask.Bits : GourdPoolMasks.Bits;
            int offset = (Mathf.Max(0, index - 1) * 32 + Mathf.Min(21, frame)) * 64;
            int left = 32, right = 0;
            var top = new int[32];
            var bottom = new int[32];
            for (int x = 0; x < 32; x++)
            {
                top[x] = 16;
                for (int y = 0; y < 16; y++)
                {
                    if ((mask[offset + y * 4 + (x >> 3)] & (1 << (x & 7))) == 0) continue;
                    left = Mathf.Min(left, x); right = Mathf.Max(right, x + 1);
                    top[x] = Mathf.Min(top[x], y); bottom[x] = y + 1;
                }
            }

            var v = new Vector3[66]; var uv = new Vector2[66]; var triangles = new int[192];
            if (right <= left) { left = 0; right = 32; }
            // Fit a smooth centreline through three sections. Following each
            // individual mask column causes sawteeth on the narrow lip.
            Vector2 Banks(float t)
            {
                int column = Mathf.RoundToInt(Mathf.Lerp(left, right, t));
                float lo = 0, hi = 0, weight = 0;
                for (int k = column - 2; k <= column + 1; k++)
                {
                    if (k < 0 || k >= 32 || bottom[k] <= top[k]) continue;
                    float w = k == column || k == column - 1 ? 2 : 1;
                    hi += top[k] * w; lo += bottom[k] * w; weight += w;
                }
                return weight > 0 ? new Vector2((lo + hi) / (2 * weight), (lo - hi) / weight) : new Vector2(8,16);
            }
            var a = Banks(.21f); var c = Banks(.79f);
            var control = 2 * Banks(.5f) - .5f * (a + c);
            for (int j = 0; j <= 32; j++)
            {
                int x = mirror ? 32 - j : j;
                float u0 = (x - left) / (float)(right - left);
                float alongCurve = Mathf.Clamp01((u0 - .10f) / .8f);
                Vector2 banks = Vector2.Lerp(Vector2.Lerp(a, control, alongCurve), Vector2.Lerp(control, c, alongCurve), alongCurve);
                // The authored masks include a safety margin beyond the paint.
                float mid = banks.x, span = Mathf.Max(4f, banks.y * .81f);
                float along = (u0 - .5f) * (mirror ? -1.13f : 1.13f);
                int b = j * 2;
                v[b] = new Vector3(along, 0, (mid - 16) / span);
                v[b + 1] = new Vector3(along, 0, mid / span);
                float u = (frame % 8 + x / 32f) / 8;
                uv[b] = new Vector2(u, (3 - frame / 8) / 4f);
                uv[b + 1] = new Vector2(u, (4 - frame / 8) / 4f);
                if (j == 32) continue;
                int t = j * 6;
                triangles[t] = b; triangles[t+1] = b+1; triangles[t+2] = b+2;
                triangles[t+3] = b+2; triangles[t+4] = b+1; triangles[t+5] = b+3;
            }
            return new Mesh { name = "YJZ continuous fire pool", vertices = v, uv = uv, triangles = triangles };
        }
    }
}
