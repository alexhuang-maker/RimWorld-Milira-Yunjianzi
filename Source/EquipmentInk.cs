using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Thin cutout silhouette underneath the actual, already posed gear. Widths
    // are in 512px sprite space, independent of camera zoom and pawn scale.
    [StaticConstructorOnStartup]
    [HarmonyPatch(typeof(PawnRenderTree), nameof(PawnRenderTree.Draw))]
    internal static class EquipmentInk
    {
        private static readonly Dictionary<Texture, (Material ink, float width)> Styles = new();
        private static readonly Dictionary<(Mesh source, float width), Mesh> Shells = new();

        static EquipmentInk()
        {
            foreach (string facing in new[] { "_south", "_east", "_north" })
            {
                void Worn(string path, float width) => Register(path + facing, width);
                const string armor = "Apparel/Shenji/ShenjiArmor_";
                const string melee = "Apparel/ShenjiMelee/";
                Worn(armor + "Base_Female", 1.1f);
                Worn(armor + "Intermediate_Female", 2.1f);
                Worn(armor + "Final_Female", 2.1f);
                Worn(melee + "Armor_Lingwei_Female", 1.1f);
                Worn(melee + "Armor_Tianjiang_Female", 2.1f);
                Worn("Apparel/Shenji/JiuxiaoImmortalCrown", .8f);
                foreach (string pose in new[] { "_Ready", "_Holding", "_Disabled" })
                {
                    Worn(melee + "Shield_Lingwei" + pose, 1.85f);
                    Worn(melee + "Shield_Tianjiang" + pose, 1.85f);
                }
                Worn("Mingsheng/WornGourd", 1f);
                Worn("Mingsheng/WornNecklace", .62f);
                Worn("Lianyan/WornJade", 1f);
                Worn("Yinxun/WornBell", 1f);
            }
            Register("Weapons/ShenjiCannon_Gatling", 1.7f);
            Register("Weapons/ShenjiCannon_Gauss", 2.6f);
            Register("Weapons/ShenjiCannon_Legendary", 2.6f);
            Register("Weapons/ShenjiSpear_Lingwei", 2.1f);
            Register("Weapons/ShenjiSpear_Tianjiang", 2.1f);
            Register("Weapons/Zhuxie", 2.9f);
        }

        private static void Register(string path, float width)
        {
            var texture = ContentFinder<Texture2D>.Get("Yunjianzi/" + path, false);
            if (texture == null) return;
            var color = new Color(.085f, .074f, .095f, 1f);
            Styles[texture] = (MaterialPool.MatFrom(texture, ShaderDatabase.Cutout, color), width);
        }

        // Reuse the fitted collar and the native UV flip. Batch the offsets
        // into one mesh, shared by all pawns using this plane and line weight.
        private static Mesh Shell(Mesh plane, float width)
        {
            if (Shells.TryGetValue((plane, width), out Mesh shell)) return shell;
            const int sides = 8;
            Vector3[] points = plane.vertices;
            Vector2[] uv = plane.uv;
            int[] indices = plane.triangles;
            if (points.Length == 0 || uv.Length != points.Length || indices.Length == 0)
                return null;
            var vertices = new Vector3[points.Length * sides];
            var coords = new Vector2[vertices.Length];
            var tris = new int[indices.Length * sides];
            float radius = width * plane.bounds.size.x / 512f;
            for (int i = 0; i < sides; i++)
            {
                int offset = i * points.Length;
                float angle = i * (2f * Mathf.PI / sides);
                Vector3 delta = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                for (int j = 0; j < points.Length; j++)
                {
                    vertices[offset + j] = points[j] + delta;
                    coords[offset + j] = uv[j];
                }
                for (int j = 0; j < indices.Length; j++)
                    tris[i * indices.Length + j] = indices[j] + offset;
            }
            shell = new Mesh { name = "YJZ_EquipmentInk", vertices = vertices, uv = coords, triangles = tris };
            shell.RecalculateNormals();
            shell.RecalculateBounds();
            Shells.Add((plane, width), shell);
            return shell;
        }

        // Run after CloudCollars has fitted the actual draw mesh.
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(PawnDrawParms parms, List<PawnGraphicDrawRequest> ___drawRequests)
        {
            if (parms.pawn == null || parms.Statue || (parms.flags & PawnRenderFlags.Invisible) != 0) return;
            if (parms.pawn.kindDef?.defName != "YJZ_Yunjianzi" &&
                YunjianziShenjiGearPolicy.Model(parms.pawn.def?.defName) == 0) return;
            foreach (var request in ___drawRequests)
                if (request.node.apparel != null)
                    Draw(request.mesh, request.preDrawnComputedMatrix, request.material, parms.DrawNow);
        }

        internal static void Draw(Mesh mesh, Matrix4x4 matrix, Material source, bool drawNow, int layer = 0)
        {
            if (mesh == null || source == null || source.mainTexture == null ||
                !Styles.TryGetValue(source.mainTexture, out var style) || source.shader == ShaderDatabase.Invisible) return;
            Mesh shell = Shell(mesh, style.width);
            if (shell == null) return;
            // Less than half of a vanilla pawn layer. Leave the other clothes,
            // neck and weapon effects in their original depth order.
            matrix.m13 -= PawnRenderUtility.AltitudeForLayer(.45f);
            if (drawNow) GenDraw.DrawMeshNowOrLater(shell, matrix, style.ink, true);
            else Graphics.DrawMesh(shell, matrix, style.ink, layer);
        }
    }
}
