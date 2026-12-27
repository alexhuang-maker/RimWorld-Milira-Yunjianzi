using System;
using System.Buffers;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Work in the graphic's own UV space, before mip generation. The existing
    // rig, lighting, alpha and draw order then carry the line through each pose.
    internal static class BestiaryInk
    {
        internal enum Part { Stone, Bell, Fang, Plates, Talon, Mane, Fin, Ember, Feather }
        static readonly Dictionary<(Texture2D, Part), Texture2D> cache = new();

        internal static void Entity(string path, Color[] pixels, int width, int height, int direction)
        {
            switch (path)
            {
                case "Yunjianzi/Entities/Blade":
                case "Yunjianzi/Entities/Hunter":
                case "Yunjianzi/Entities/Shield":
                    Trace(pixels, width, height, Part.Stone, 2.55f * width / 724f);
                    break;
                case "Yunjianzi/Entities/Jellyfish":
                    Trace(pixels, width, height, Part.Bell, 1.85f * width / 724f);
                    break;
                case "Yunjianzi/Entities/Mortar":
                    Trace(pixels, width, height, Part.Fang, 1.55f * width / 724f);
                    break;
                case "Yunjianzi/Entities/Tomb":
                    Trace(pixels, width, height, Part.Plates, 1.25f * width / 724f, direction);
                    break;
            }
        }

        // Only the projected copy is warm. The real hair and wings stay white.
        internal static void Ember(Color[] pixels, int size) => Trace(pixels, size, size, Part.Ember, 1.18f);

        // Fixed library of four Heaven views, three water views, one claw and
        // the echo's wing cels. No pawn, pose mesh or projected portrait keys.
        internal static Texture2D Surface(Texture2D source, Part part)
        {
            if (source == null || source == BaseContent.BadTex) return source;
            if (cache.TryGetValue((source, part), out var found)) return found;
            // Echo wings are translucent and much smaller on screen than the
            // 1024px source. Keep the shared 8-frame animation at half size.
            int divisor = part == Part.Feather && source.width >= 1024 ? 2 : 1;
            int w = source.width / divisor, h = source.height / divisor;
            var previous = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var result = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = "YJZ_" + part + "_" + source.name,
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
            };
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                result.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                var pixels = result.GetPixels();
                // Keep the wing's original ink from showing through as a
                // second, black line inside the warm outline.
                if (part == Part.Feather)
                    for (int i=0; i<pixels.Length; i++)
                    {
                        var p = pixels[i];
                        if (p.a <= 0 || p.r >= .49f) continue;
                        float mix = 1 - p.r / .49f;
                        pixels[i] = Color.Lerp(p, new Color(.48f,.19f,.09f,p.a), mix);
                    }
                float radius = part switch
                {
                    Part.Mane => h * .0034f,
                    Part.Fin => h * .0039f,
                    Part.Talon => h * .0042f,
                    _ => h * .00225f
                };
                Trace(pixels, w, h, part, radius);
                result.SetPixels(pixels);
                result.Apply(true, true);
                cache.Add((source, part), result);
                return result;
            }
            catch
            {
                UnityEngine.Object.Destroy(result);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        // v runs down from the top of a single facing. Mirror-independent
        // masks keep the soft tentacles, water drops, mask and chains clear.
        static float Coverage(Part part, float x, float v)
        {
            static float Fade(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a,b,t));
            switch (part)
            {
                case Part.Bell: return 1 - Fade(.40f, .45f, v);
                case Part.Fang: return Fade(.59f, .66f, v) * Fade(.10f, .15f, x);
                case Part.Plates:
                    if (v < .34f) return 1;
                    return Fade(.16f, .23f, x) * (1 - Fade(.58f, .69f, v));
                case Part.Talon: return Fade(.62f, .75f, v);
                case Part.Fin: return 1 - Fade(.34f, .46f, v);
                case Part.Ember: return 1 - Fade(.44f, .58f, v);
                default: return 1;
            }
        }

        static void Trace(Color[] pixels, int w, int h, Part part, float radius, int direction = -1)
        {
            var ink = part switch
            {
                Part.Stone => new Color(.096f, .057f, .080f),
                Part.Mane => new Color(.035f, .088f, .088f),
                Part.Fin => new Color(.015f, .124f, .156f, .85f),
                Part.Ember => new Color(.51f, .125f, .025f, .87f),
                // Wing material already multiplies green and blue by .51 and .16.
                Part.Feather => new Color(.57f, .245f, .14f, .82f),
                _ => new Color(.136f, .078f, .088f)
            };
            // Dilate from the silhouette only. A maximum, rather than an
            // accumulated alpha, preserves the transparency of the projection.
            int span = Mathf.CeilToInt(radius + .5f);
            var coverage = ArrayPool<float>.Shared.Rent(pixels.Length);
            try
            {
                Array.Clear(coverage, 0, pixels.Length);
                for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int i = y*w+x;
                    float a = pixels[i].a;
                    if (a < .42f || (pixels[i-1].a >= a-.025f && pixels[i+1].a >= a-.025f
                        && pixels[i-w].a >= a-.025f && pixels[i+w].a >= a-.025f)) continue;
                    // The side mask of the Tomb faces outward, unlike the front.
                    if (part == Part.Plates && y < .65f*h &&
                        ((direction == 1 && x > .69f*w) || (direction == 3 && x < .31f*w))) continue;
                    float mask = Coverage(part, Mathf.Abs((x+.5f)/w-.5f), 1-(y+.5f)/h);
                    if (mask <= 0) continue;
                    for (int dy = -span; dy <= span; dy++)
                    for (int dx = -span; dx <= span; dx++)
                    {
                        if ((uint)(x+dx) >= w || (uint)(y+dy) >= h) continue;
                        int j = i + dy*w + dx;
                        if (pixels[j].a >= a) continue;
                        float weight = Mathf.Clamp01(radius + .5f - Mathf.Sqrt(dx*dx + dy*dy));
                        coverage[j] = Mathf.Max(coverage[j], weight * a * mask * ink.a);
                    }
                }
                for (int i = 0; i < pixels.Length; i++)
                {
                    var c = pixels[i];
                    float alpha = coverage[i];
                    if (alpha <= c.a) continue;
                    var edge = Color.Lerp(ink, c, c.a / alpha);
                    edge.a = alpha;
                    pixels[i] = edge;
                }
            }
            finally { ArrayPool<float>.Shared.Return(coverage); }
        }
    }

    // Keep vanilla's missing-west fallback, shader and flip flag.
    public sealed class Graphic_YunjianziWaterSpirit : Graphic_Multi
    {
        readonly Material[] views = new Material[4];
        public override Material MatNorth => views[0];
        public override Material MatEast => views[1];
        public override Material MatSouth => views[2];
        public override Material MatWest => views[3];
        public override void Init(GraphicRequest req)
        {
            base.Init(req);
            var originals = new[] { base.MatNorth, base.MatEast, base.MatSouth, base.MatWest };
            for (int i=0; i<views.Length; i++)
            {
                var tex = BestiaryInk.Surface((Texture2D)originals[i].mainTexture, BestiaryInk.Part.Fin);
                views[i] = MaterialPool.MatFrom(tex, req.shader, req.color);
            }
        }

        public override Graphic GetColoredVersion(Shader shader, Color first, Color second)
            => GraphicDatabase.Get<Graphic_YunjianziWaterSpirit>(path, shader, drawSize, first, second, data, maskPath);

        public override void TryInsertIntoAtlas(TextureAtlasGroup groupKey)
        {
            foreach (var m in views)
                GlobalTextureAtlasManager.TryInsertStatic(groupKey, (Texture2D)m.mainTexture, null);
        }
    }
}
