using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    [HarmonyPatch(typeof(PawnRenderTree), nameof(PawnRenderTree.Draw))]
    internal static class SuimingEchoAppearance
    {
        internal static SuimingEcho Capturing;
        private static readonly Material[] heads = new Material[4];
        internal static void PrepareHead(Rot4 facing)
        {
            if (heads[facing.AsInt] != null) return;
            string dir = facing == Rot4.North ? "north" : facing == Rot4.South ? "south" :
                facing == Rot4.East ? "east" : "west";
            var original = ContentFinder<Texture2D>.Get("Yunjianzi/Pawn/Head/YunjianziHead_" + dir);
            if (facing == Rot4.North)
            {
                heads[facing.AsInt] = MaterialPool.MatFrom(original, ShaderDatabase.Cutout, Color.white);
                return;
            }
            var old = RenderTexture.active;
            var copy = RenderTexture.GetTemporary(original.width, original.height, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(original, copy);
                RenderTexture.active = copy;
                var head = new Texture2D(original.width, original.height, TextureFormat.RGBA32, false);
                head.ReadPixels(new Rect(0, 0, head.width, head.height), 0, 0);
                var skin = head.GetPixels32();
                var clean = (Color32[])skin.Clone();
                // Landmark coordinates on the original 512px head artwork. West
                // uses the same right-facing UVs as east; the pawn mesh mirrors it.
                for (int y = 3; y < head.height - 3; y++)
                for (int x = 3; x < head.width - 3; x++)
                {
                    int i = y * head.width + x;
                    float u = (x + .5f) * 512f / head.width;
                    float v = (head.height - y - .5f) * 512f / head.height;
                    bool front = facing == Rot4.South;
                    if (v < 248 || v > 315 || u < (front ? 202 : 247) || u > (front ? 309 : 300)) continue;
                    if (v > 299 && (u < (front ? 245 : 271) || u > (front ? 267 : 291))) continue;
                    if (skin[i].a < 252 || skin[i-3].a < 245 || skin[i+3].a < 245 ||
                        skin[i-3*head.width].a < 245 || skin[i+3*head.width].a < 245) continue;
                    // Match the native cheek gradient, retaining the source alpha
                    // and the contour at the nose, ears and chin.
                    float cheek = Mathf.SmoothStep(0, 1, (v - 249f) / 35f);
                    clean[i] = Color32.Lerp(new Color32(255,201,184,255), new Color32(255,248,239,255), cheek);
                    clean[i].a = skin[i].a;
                }
                head.SetPixels32(clean); head.Apply(false, true);
                head.wrapMode = TextureWrapMode.Clamp;
                heads[facing.AsInt] = MaterialPool.MatFrom(head, ShaderDatabase.Cutout, Color.white);
            }
            finally { RenderTexture.active = old; RenderTexture.ReleaseTemporary(copy); }
        }

        // Swap just the existing head draw request for the duration of the
        // off-screen capture. The render tree supplies its normal transform,
        // hair occlusion and clothing order; no geometry is added to the face.
        private static void Prefix(PawnDrawParms parms, List<PawnGraphicDrawRequest> ___drawRequests,
            out Dictionary<int, PawnGraphicDrawRequest> __state)
        {
            __state = null;
            if (Capturing == null || parms.pawn != Capturing.Source) return;
            for (int i = 0; i < ___drawRequests.Count; i++)
            {
                var entry = ___drawRequests[i];
                if (entry.material == null) continue;
                // Facial Animation submits real eyes, lids, brows and mouths as
                // separate requests above the head. Keep its own skin and skull.
                var nodeType = entry.node?.GetType();
                if (nodeType == null) continue;
                // Never bake a source pawn's flight keyframe into a different
                // facing or into the small portrait-sized projection.
                string textureName = entry.material.mainTexture?.name;
                string path = entry.node.PrimaryGraphic?.path;
                bool halo = textureName?.Contains("YunjianziHalo") == true ||
                    path?.Contains("YunjianziHalo") == true;
                if (halo) Capturing.hasFireHalo = true;
                // Milira draws the folded front and behind layers separately
                // from its animated WingBinding. All four survive a portrait.
                bool folded = entry.node.Props.debugLabel is "left wing" or "right wing"
                    or "left wing behind" or "right wing behind";
                bool removeFeature = halo || (folded && Capturing.HasFlyingWings) ||
                    entry.node.Props.tagDef?.defName=="Milira_WingBinding" ||
                    textureName?.Contains("Milira_Fly") == true;
                if (nodeType.FullName == "FacialAnimation.NLFacialAnimationPartNode")
                {
                    string controller = AccessTools.Field(nodeType, "controller")?.GetValue(entry.node)?.GetType().Name;
                    removeFeature = controller == "EyeballControllerComp" || controller == "LidControllerComp" ||
                        controller == "LidOptionControllerComp" || controller == "MouthControllerComp" ||
                        controller == "BrowControllerComp" || controller == "EmotionControllerComp";
                }
                if (!removeFeature && !(entry.node is PawnRenderNode_Head) && entry.node.Props.tagDef != PawnRenderNodeTagDefOf.Head) continue;
                (__state ??= new Dictionary<int, PawnGraphicDrawRequest>()).Add(i, entry);
                entry.material = removeFeature ? null : heads[parms.facing.AsInt];
                ___drawRequests[i] = entry;
            }
        }
        private static void Finalizer(List<PawnGraphicDrawRequest> ___drawRequests, Dictionary<int, PawnGraphicDrawRequest> __state)
        {
            if (__state == null) return;
            foreach (var saved in __state) ___drawRequests[saved.Key] = saved.Value;
        }

        internal static void Tint(Color[] pixels)
        {
            var shadow = new Color(.32f, .072f, .028f);
            var red = new Color(.85f, .27f, .09f);
            var gold = new Color(1f, .72f, .35f);
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                float l = p.grayscale;
                Color warm = l < .60f ? Color.Lerp(shadow, red, l / .60f) : Color.Lerp(red, gold, (l-.60f) / .40f);
                warm.a = p.a * .68f;
                pixels[i] = warm;
            }
        }
    }

    public sealed partial class SuimingEcho
    {
        // The original halo is a head addon. Only replace it when the caster
        // actually rendered it, and keep the new flame outside the portrait crop.
        internal bool hasFireHalo;
        static Material fireHalo;

        void DrawFireHalo(Vector3 root)
        {
            if (fireHalo == null)
                fireHalo = MaterialPool.MatFrom("Yunjianzi/Suiming/EchoHalo", ShaderDatabase.TransparentPostLight);
            int now = Find.TickManager.TicksGame;
            float phase = (now % 96 + thingIDNumber % 96) * (2f * Mathf.PI / 96f);
            // Milira adult halos sit at the temple. Front and east present
            // the descending diagonal, north and west the reverse diagonal.
            float side = Rotation == Rot4.North || Rotation == Rot4.West ? -1f : 1f;
            float flare = Mathf.Clamp01(1f - Mathf.Abs(now - strokeStart - 5) / 8f);
            float x = Rotation.IsHorizontal ? .213f : .244f;
            var center = root + new Vector3(x * side, .048f, .71f + .009f * Mathf.Sin(phase));
            float size = .506f + .022f * flare;
            float width = Rotation.IsHorizontal ? .91f * size : size;
            var mesh = side < 0f ? MeshPool.plane10Flip : MeshPool.plane10;
            Graphics.DrawMesh(mesh, Matrix4x4.TRS(center, Quaternion.identity, new Vector3(width,1,size)), fireHalo, 0);

            float glint = Mathf.Pow(Mathf.Max(0, Mathf.Cos(phase)), 8f);
            var ring = center + new Vector3(-.023f * width * side, .002f, .014f * size);
            BossVfx.FireHaloCore(ring, side, width, size, glint, flare);
        }
    }

    public static partial class BossVfx
    {
        // The painted edges are thinner than one texel at pawn zoom. Keep
        // their bright core legible with the same diagonal as the two flares.
        static readonly Mesh haloLine = BandMesh(1,1,.199f);
        static readonly Mesh haloFlame = BandMesh(2,.68f,.177f);
        static readonly Mesh haloRays = FireHaloRays();
        static Mesh FireHaloRays()
        {
            var points = new List<Vector3>();
            // Short outer spokes taper away from the rim. Leave the eye
            // open even when the whole effect is only a few pixels across.
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                float x = Mathf.Cos(a), z = Mathf.Sin(a);
                var foot = new Vector3(.338f*x,0,.14f*z);
                var normal = new Vector3(x,0,1.48f*z).normalized;
                var tangent = new Vector3(normal.z,0,-normal.x);
                float length = i % 3 == 0 ? .172f : i % 3 == 1 ? .118f : .076f;
                points.Add(foot + normal * length);
                points.Add(foot + tangent * .036f);
                points.Add(foot - normal * .029f);
                points.Add(foot - tangent * .036f);
            }
            return Facets(points,"EchoSunRays");
        }
        internal static void FireHaloCore(Vector3 p, float side, float w, float h, float glint, float flare)
        {
            var axis = new Vector3(.25f*w*side, 0, -.236f*h);
            float yaw = Mathf.Atan2(-axis.z * side, Mathf.Abs(axis.x)) * Mathf.Rad2Deg;
            float radius = axis.magnitude;
            var gold = new Color(1f,.39f,.045f);
            var light = new Color(1f,.94f,.72f);
            MeshAt(haloFlame,p,new Vector3(radius*1.09f,1,h*.211f),yaw,gold);
            float r = h * (.98f + .045f * glint + .06f * flare);
            p.y += .001f;
            MeshAt(haloRays,p,new Vector3(r,1,r),yaw,light);
            MeshAt(haloLine,p,new Vector3(radius*1.09f,1,h*.15f),yaw,light);
            p.y += .001f;
            var ray = new Vector3(.094f + .025f*glint + .039f*flare,1,.044f);
            MeshAt(Glint,p+axis,ray,yaw,light);
            MeshAt(Glint,p-axis,new Vector3(.082f,1,.038f),yaw,light);
        }
    }
}
