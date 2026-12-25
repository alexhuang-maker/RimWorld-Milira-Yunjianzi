using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Fit only the worn render requests. Inventory art, body textures, poses,
    // facial animation and the pawn's shared MeshPool planes remain unmodified.
    [StaticConstructorOnStartup]
    [HarmonyPatch(typeof(PawnRenderTree), nameof(PawnRenderTree.Draw))]
    internal static class CloudCollars
    {
        // Points use 512px sprite coordinates (source x,y, worn x,y).
        // Build only once per original plane, on the drawing thread.
        private sealed class Pattern
        {
            readonly Vector4[] grid;
            readonly int width;
            readonly Dictionary<Mesh, Mesh> fitted = new Dictionary<Mesh, Mesh>();
            static readonly float[] rows = { 0, 217, 225, 235, 247, 260, 276, 512 };

            Pattern(int width, Vector4[] grid)
            {
                this.width = width;
                this.grid = grid;
            }

            public static Pattern Symmetric(float seam, params Vector4[] edge)
            {
                int centre = edge.Length - 1;
                var contour = new Vector4[2 * centre + 1];
                for (int i = 0; i < centre; i++)
                {
                    var p = edge[i];
                    contour[centre - i] = new Vector4(seam - p.x, p.y, 255.5f - p.z, p.w);
                    contour[centre + i] = new Vector4(seam + p.x, p.y, 255.5f + p.z, p.w);
                }
                contour[contour.Length - 1] = new Vector4(512, 0, 512, 0);
                return Collar(contour);
            }

            // The first row is a real opening. Skin/metal and its lighting
            // show through from the body. Blend back to the unaltered chest.
            public static Pattern Collar(params Vector4[] edge)
            {
                var grid = new Vector4[edge.Length * rows.Length];
                for (int i = 0; i < edge.Length; i++)
                {
                    var p = edge[i];
                    for (int row = 0; row < rows.Length; row++)
                    {
                        float y = row == 0 ? p.y : rows[row];
                        float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(211, 276, y));
                        grid[row * edge.Length + i] = new Vector4(p.x, y,
                            Mathf.Lerp(p.x, p.z, weight), y + (p.w - p.y) * weight);
                    }
                }
                return new Pattern(edge.Length, grid);
            }

            // A row describes (height, width fraction, sideways shift). Only
            // taper the underlayers where the fitted garment covers the body.
            public static Pattern Under(params (int y, float scale, int shift)[] profile)
            {
                // Use narrow columns across the outline. Two triangles spanning
                // an entire scanline would shear the neck when its width changes.
                const int cols = 33;
                var grid = new Vector4[profile.Length * cols];
                for (int i = 0; i < profile.Length; i++)
                {
                    var (y, scale, shift) = profile[i];
                    for (int j = 0; j < cols; j++)
                    {
                        float x = 512f * j / (cols - 1);
                        grid[i * cols + j] = new Vector4(x, y, 256 + shift + (x - 256) * scale, y);
                    }
                }
                return new Pattern(cols, grid);
            }

            public Mesh Fit(Mesh plane)
            {
                if (fitted.TryGetValue(plane, out var result)) return result;
                if (plane.vertexCount != 4) return plane;
                var corners = plane.vertices;
                var uv = plane.uv;
                if (uv.Length != 4) return plane;
                bool flip = uv[0] == Vector2.right && uv[2] == Vector2.up;
                if (!flip && (uv[0] != Vector2.zero || uv[2] != Vector2.one)) return plane;

                // Follow the actual UV orientation, including vanilla west flips.
                var vertices = new Vector3[grid.Length];
                var coords = new Vector2[grid.Length];
                var tris = new int[(width - 1) * (grid.Length / width - 1) * 6];
                int k = 0;
                for (int i = 0; i < grid.Length; i++)
                {
                    int col = i % width;
                    var p = grid[flip ? i + width - 1 - 2 * col : i];
                    float u = (flip ? 512f - p.z : p.z) / 512f;
                    float v = 1f - p.w / 512f;
                    vertices[i] = Vector3.Lerp(Vector3.Lerp(corners[0], corners[3], u),
                        Vector3.Lerp(corners[1], corners[2], u), v);
                    coords[i] = new Vector2(p.x / 512f, 1f - p.y / 512f);
                    if (i < width || col == 0) continue;
                    tris[k++] = i - 1; tris[k++] = i - width - 1; tris[k++] = i - width;
                    tris[k++] = i - 1; tris[k++] = i - width; tris[k++] = i;
                }
                result = new Mesh { name = "YJZ_FittedCollar", vertices = vertices, uv = coords, triangles = tris };
                result.RecalculateNormals();
                result.RecalculateBounds();
                fitted.Add(plane, result);
                fitted.Add(result, result);
                return result;
            }
        }

        private static readonly Dictionary<Texture, Pattern> patterns = new Dictionary<Texture, Pattern>();
        private static readonly Pattern sideRobe = Pattern.Under(
            (0,1,0),(160,1,0),(181,.98f,5),(193,.78f,9),(205,.48f,13),
            (227,.30f,14),(250,.26f,14),(302,.35f,14),(372,.51f,11),(421,.82f,6),(455,1,0),(512,1,0));
        private static readonly Pattern backRobe = Pattern.Under(
            (0,1,0),(178,1,0),(192,.76f,0),(206,.44f,0),(228,.60f,0),
            (292,.68f,0),(342,.63f,0),(420,.90f,0),(458,1,0),(512,1,0));
        // Each side sprite is a complete suit including boots. Keep the real
        // neck down to the collar; the original chassis below would add a
        // second calf outside the greave. Only used with a drawn suit.
        private static readonly Pattern sideArmour = Pattern.Under(
            (0,1,0),(174,1,0),(191,.87f,3),(211,.68f,0));
        private static readonly Pattern bodyArmour = Pattern.Under(
            (0,1,0),(182,1,0),(196,.84f,0),(220,.68f,0),(241,.52f,0),
            (269,.52f,0),(310,.68f,0),(347,.86f,0),(378,1,0),(512,1,0));
        // These back views include the whole skirt, knee joints and heels.
        // End the underlying chassis inside the solid waist, as for sideArmour.
        private static readonly Pattern rearSuit = Pattern.Under(
            (0,1,0),(182,1,0),(196,.84f,0),(220,.68f,0),(241,.52f,0),(269,.52f,0));

        static CloudCollars()
        {
            // The tips disappear under the jaw. Follow the gold facing down
            // toward the centre, preserving the distinct round and cross cuts.
            Robe(0, 255, 20, 15, 195, 10, 201, 204, 198);
            Robe(1, 254, 11,  8, 197,  5, 198, 199, 196);
            Robe(2, 254, 22, 15, 201,  8, 209, 216, 202);
            Robe(3, 254, 24, 18, 202, 11, 207, 211, 199);
            Robe(4, 255, 12,  9, 196,  5, 197, 198, 196);
            Robe(5, 255, 24, 18, 202, 11, 207, 211, 199);
            Robe(6, 254, 14, 10, 198,  6, 202, 207, 199);
            Robe(7, 254, 18, 12, 200,  7, 204, 207, 199);
            Robe(8, 255, 23, 17, 202, 11, 206, 210, 199);
            Robe(9, 255, 15, 10, 200,  6, 204, 209, 200);

            Armour("Shenji/ShenjiArmor_Base", 255.5f, 196, false);
            Armour("Shenji/ShenjiArmor_Intermediate", 256, 199, true);
            Armour("Shenji/ShenjiArmor_Final", 257, 198, true);
            Armour("ShenjiMelee/Armor_Lingwei", 256, 198, false);
            Armour("ShenjiMelee/Armor_Tianjiang", 258, 197, false);
        }

        private static void Register(string path, Pattern pattern)
        {
            var texture = ContentFinder<Texture2D>.Get(path, false);
            if (texture != null) patterns[texture] = pattern;
        }

        private static void Armour(string name, float seam, float depth, bool integratedClasp)
        {
            string path = "Yunjianzi/Apparel/" + name + "_Female_";
            // The gold trim and the centre stone keep their original aspect.
            Register(path + "south", Pattern.Symmetric(seam,
                new Vector4(0, depth, 0, depth),
                new Vector4(7, depth - 1, 7, depth - 1),
                new Vector4(12, depth - 3, 12, depth - 3),
                new Vector4(16, 190, 16, 190),
                new Vector4(19, 184, 19, 184),
                new Vector4(26, 163, 26, 163),
                new Vector4(48, 144, 48, 144),
                Vector4.zero));
            Register(path + "north", Pattern.Symmetric(255.5f,
                new Vector4(0, 197, 0, 197), new Vector4(9, 196, 9, 196),
                new Vector4(16, 192, 16, 192), new Vector4(20, 185, 20, 185),
                new Vector4(32, 153, 32, 153), Vector4.zero));

            // A small uniform shift leaves a gap where the neck meets the chin.
            if (integratedClasp)
            {
                // The new cloak has a painted clasp and continuous cuirass.
                // Cut only the collar opening. Keep every visible vertex at 1:1.
                Register(path + "east", Pattern.Collar(
                    Vector4.zero, new Vector4(220, 146, 220, 146),
                    new Vector4(235, 165, 235, 165), new Vector4(251, 182, 251, 182),
                    new Vector4(264, 188, 264, 188), new Vector4(274, 179, 274, 179),
                    new Vector4(282, 151, 282, 151), new Vector4(512, 0, 512, 0)));
                return;
            }
            const float move = 6;
            Register(path + "east", Pattern.Collar(
                Vector4.zero, new Vector4(145, 115, 145, 115),
                new Vector4(189, 145, 189, 145 + move * .35f),
                new Vector4(228, 156, 228, 156 + move),
                new Vector4(238, 174 - move, 238, 174),
                new Vector4(248, 187 - move, 248, 187),
                new Vector4(257, 193 - move, 257, 193),
                new Vector4(268, 196 - move, 268, 196),
                new Vector4(276, 193 - move, 276, 193),
                new Vector4(286, 167 - move, 286, 167),
                new Vector4(307, 142, 307, 142 + move),
                new Vector4(356, 120, 356, 120), new Vector4(512, 0, 512, 0)));
        }

        private static void RobeProfile(string path, int id)
        {
            // The profile drawings put some stand collars further forward.
            // Bring the inner edge back behind the chin, without moving sleeves.
            float shift = id == 0 || id == 3 || id == 5 || id == 8 ? 12 : 7;
            Register(path + "_Female_east", Pattern.Collar(
                Vector4.zero, new Vector4(180, 140, 180, 140),
                new Vector4(222, 161, 222, 161), new Vector4(239, 172, 237, 172),
                new Vector4(253, 181, 241, 181), new Vector4(262, 185, 250, 189),
                new Vector4(272, 187, 260, 194), new Vector4(281, 188, 270, 196),
                new Vector4(289, 178, 289 - shift, 187),
                new Vector4(305, 164, 300, 170), new Vector4(338, 142, 338, 142),
                new Vector4(512, 0, 512, 0)));
            Register(path + "_Female_north", Pattern.Symmetric(255.5f,
                new Vector4(0, 192, 0, 197), new Vector4(10, 191, 10, 194),
                new Vector4(16, 189, 20, 185), new Vector4(23, 179, 28, 172),
                new Vector4(37, 164, 42, 158), new Vector4(60, 146, 60, 146),
                Vector4.zero));
        }

        private static void Robe(int id, float centre, float outer, float inner, float rim,
            float mid, float slope, float baseY, float drop)
        {
            string path = id == 0 ? "Yunjianzi/Apparel/YunjianziRobe" : CompCloudWardrobe.Folder + "R" + id;
            RobeProfile(path, id);
            var tex = ContentFinder<Texture2D>.Get(path + "_Female_south", false);
            if (tex == null) return;
            // Leave room for the 43px body neck. Wide stand collars also
            // need the shoulder raised to meet the neck at the outer seam.
            bool stand = id == 3 || id == 5 || id == 8;
            float shoulder = stand ? 21 : id == 2 ? 15 : 11;
            float rimLift = rim - 185;
            float lift = baseY - drop;
            float span = Mathf.Max(17, inner);
            float widen = Mathf.Max(3, span - inner + 1);
            float middle = Mathf.Lerp(mid, span * .60f, .84f);
            float bend = Mathf.Lerp(lift, rimLift, .27f);
            float y1 = slope - bend;
            patterns.Add(tex, Pattern.Symmetric(centre,
                new Vector4(0, baseY, 0, drop),
                new Vector4(mid * .5f, Mathf.Lerp(baseY, slope, .32f), middle * .5f, Mathf.Lerp(drop, y1, .32f)),
                new Vector4(mid, slope, middle, y1),
                new Vector4((inner + mid) * .5f, (rim + slope) * .5f, (span + middle) * .5f, Mathf.Lerp(y1, 185, .43f)),
                new Vector4(inner, rim, span, 185),
                new Vector4(outer, 190, outer + widen, 190 - shoulder),
                new Vector4(outer + 12, 172, outer + 12 + widen, 172 - shoulder),
                new Vector4(52, 160, 52 + .65f * widen, 160 - shoulder * .78f),
                new Vector4(74, 145, 74 + .19f * widen, 145 - shoulder * .30f),
                new Vector4(106, 120, 106, 120),
                Vector4.zero));
        }

        private static void Prefix(PawnDrawParms parms, List<PawnGraphicDrawRequest> ___drawRequests)
        {
            var pawn = parms.pawn;
            bool robe = pawn?.kindDef?.defName == "YJZ_Yunjianzi";
            if (!robe && YunjianziShenjiGearPolicy.Model(pawn?.def?.defName) == 0) return;
            Pattern under = parms.facing.IsHorizontal ? (robe ? sideRobe : sideArmour)
                : !robe ? bodyArmour : parms.facing == Rot4.North ? backRobe : null;

            // The cloth must actually be present in this draw pass. In particular
            // leave undressed pawns, hidden apparel and bare portraits alone.
            int body = -1, lining = -1;
            bool dressed = false;
            for (int i = 0; i < ___drawRequests.Count; i++)
            {
                var r = ___drawRequests[i];
                if (r.mesh == null || r.material == null) continue;
                string label = r.node.Props?.debugLabel;
                if (label == "Body") { body = i; continue; }
                if (label == "Milian_Lining" || r.node.apparel?.def == YJZDefOf.Milian_Lining) { lining = i; continue; }
                if (robe && r.node.apparel == null) continue;
                var tex = r.material.mainTexture;
                if (tex == null || !patterns.TryGetValue(tex, out var pattern)) continue;
                if (!robe && parms.facing == Rot4.North &&
                    (label == "YJZ_Apparel_ShenjiArmor_Intermediate" ||
                     label == "YJZ_Apparel_ShenjiMeleeArmor_Lingwei" ||
                     label == "YJZ_Apparel_ShenjiMeleeArmor_Tianjiang"))
                    under = rearSuit;
                Replace(___drawRequests, i, pattern);
                dressed = true;
            }
            if (!dressed || under == null) return;
            if (body >= 0) Replace(___drawRequests, body, under);
            if (lining >= 0) Replace(___drawRequests, lining, under);
        }

        private static void Replace(List<PawnGraphicDrawRequest> requests, int i, Pattern pattern)
        {
            var r = requests[i];
            var mesh = pattern.Fit(r.mesh);
            if (mesh != r.mesh)
                requests[i] = new PawnGraphicDrawRequest(r.node, mesh, r.material)
                    { preDrawnComputedMatrix = r.preDrawnComputedMatrix };
        }
    }
}
