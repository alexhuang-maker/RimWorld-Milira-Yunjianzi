using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Animated geometry rather than a static beam picture: all layers follow the
    // same clipped ray used by the sweep's hit detection.
    [StaticConstructorOnStartup]
    internal static class SanyuanBeamVfx
    {
        internal static readonly Material Ribbon = CreateRibbon();
        private static readonly Texture2D StarTexture = CreateStar();
        private static readonly Material Star = MaterialPool.MatFrom(StarTexture, ShaderDatabase.MoteGlow, Color.white);
        private static readonly Material RearStar = MaterialPool.MatFrom(StarTexture, ShaderDatabase.MoteGlow, Color.white, SanyuanAppearance.RearJadeQueue + 1);
        private static readonly MaterialPropertyBlock Tint = new MaterialPropertyBlock();
        internal static readonly Color Jade = new Color(.09f, 1f, .91f);
        private static readonly Color Pearl = new Color(.83f, 1f, .99f);
        internal const float OrbitRadius = .445f;
        private static readonly Mesh Flare = CreateStrip(false);
        private static readonly Mesh Trail = CreateStrip(true);

        // A short flared section shared by the core, glow and trailing rays.
        // Its far edge matches the width and UVs of the straight ribbon.
        private static Mesh CreateStrip(bool orbit)
        {
            const int steps = 10;
            var points = new Vector3[(steps + 1) * 2];
            var uv = new Vector2[points.Length];
            var triangles = new int[steps * 6];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float r = orbit ? .019f*Mathf.Pow(t,.72f) : Mathf.SmoothStep(.055f, .5f, t);
                int j = i * 2;
                if (orbit)
                {
                    float angle = (t-1f)*1.13f;
                    var radial = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    points[j] = radial*(OrbitRadius-r);
                    points[j+1] = radial*(OrbitRadius+r);
                }
                else
                {
                    points[j] = new Vector3(-r,0,t);
                    points[j+1] = new Vector3(r,0,t);
                }
                uv[j] = new Vector2(0,t);
                uv[j+1] = new Vector2(1,t);
                if (i == steps) break;
                int k = i * 6;
                triangles[k] = j; triangles[k+1] = j+2; triangles[k+2] = j+1;
                triangles[k+3] = j+1; triangles[k+4] = j+2; triangles[k+5] = j+3;
            }
            return new Mesh { name=orbit ? "YJZ_SanyuanOrbit" : "YJZ_SanyuanFlare", vertices=points, uv=uv, triangles=triangles };
        }

        internal static void OrbitTrail(Matrix4x4 matrix, float opacity)
        {
            Tint.SetColor("_Color", new Color(Jade.r,Jade.g,Jade.b,opacity));
            Graphics.DrawMesh(Trail,matrix,Ribbon,0,null,0,Tint);
        }

        private static Material CreateRibbon()
        {
            Texture2D texture = new Texture2D(64, 1, TextureFormat.RGBA32, false);
            texture.name = "YJZ_SanyuanBeamGradient";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[64];
            for (int i = 0; i < pixels.Length; i++)
            {
                float distance = Mathf.Abs(i / 63f * 2f - 1f);
                pixels[i] = new Color(1f, 1f, 1f, Mathf.Pow(1f - distance, 1.7f));
            }
            texture.SetPixels(pixels); texture.Apply(false, true);
            return MaterialPool.MatFrom(texture, ShaderDatabase.MoteGlow, Color.white);
        }

        internal static void Line(Vector3 start, Vector3 end, float width, Color color, float opacity)
        {
            end.y = start.y;
            Vector3 delta = end - start;
            if (delta.sqrMagnitude < .0001f) return;
            Tint.SetColor("_Color", new Color(color.r, color.g, color.b, opacity));
            Matrix4x4 matrix = Matrix4x4.TRS((start + end) * .5f, Quaternion.LookRotation(delta), new Vector3(width, 1f, delta.magnitude));
            Graphics.DrawMesh(MeshPool.plane10, matrix, Ribbon, 0, null, 0, Tint);
        }

        // Use continuous light falloff at every scale, including the tiny
        // sockets. The paired slivers echo the engraved rim of the instrument.
        private static Texture2D CreateStar()
        {
            const int n = 192;
            var tex = new Texture2D(n,n,TextureFormat.RGBA32,true) {
                name="YJZ_SanyuanStarlight", wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear
            };
            var pixels = new Color[n*n];
            float Glow(float x) => Mathf.Exp(-x*x);
            float RayLight(float d,float r)
            {
                float width = .012f + .052f * Mathf.Exp(-r*7f);
                return Glow(d/width) * Mathf.Clamp01(1f-r);
            }
            for (int y=0;y<n;y++)
            for (int x=0;x<n;x++)
            {
                float u = Mathf.Abs((2*x+1f)/n-1f), v = Mathf.Abs((2*y+1f)/n-1f);
                float r = Mathf.Sqrt(u*u+v*v);
                float light = 1.3f*Glow(10f*r) + .55f*Glow(4.5f*r) + .19f*Glow(2.6f*r);
                light += 1.25f*RayLight(u,r) + .87f*RayLight(.5f*u-.866f*v,1.48f*r);
                float rim = Mathf.Clamp01((v-.06f)*5f);
                light += rim*(.68f*Glow((r-.257f)*76f) + .38f*Glow((r-.335f)*98f));
                pixels[y*n+x] = new Color(1f,1f,1f,Mathf.Clamp01(light));
            }
            tex.SetPixels(pixels);
            tex.Apply(true,true);
            return tex;
        }

        internal static void Starlight(Vector3 position, float diameter, float angle, float opacity, bool rear = false)
        {
            Tint.SetColor("_Color",new Color(.41f,1f,.97f,opacity));
            var matrix = Matrix4x4.TRS(position,Quaternion.AngleAxis(angle,Vector3.up),new Vector3(diameter,1,diameter));
            Graphics.DrawMesh(MeshPool.plane10,matrix,rear ? RearStar : Star,0,null,0,Tint);
        }

        private static void Diamond(Vector3 position, Vector3 forward, Vector3 side, float size, float alpha)
        {
            Vector3 a = position + forward * size, b = position + side * size * .42f;
            Vector3 c = position - forward * size, d = position - side * size * .42f;
            Line(a, b, .045f, Jade, alpha); Line(b, c, .045f, Jade, alpha);
            Line(c, d, .045f, Jade, alpha); Line(d, a, .045f, Jade, alpha);
        }

        private static void Ray(Vector3 start, Vector3 end, float width, Color color, float opacity)
        {
            end.y = start.y;
            var delta = end - start;
            float length = delta.magnitude;
            if (length < .01f) return;
            // Both tapers stay inside the clipped length, even when the third
            // sweep has only just emerged and there is no straight section yet.
            float flare = Mathf.Min(.78f,length*.57f);
            float tip = Mathf.Min(.56f,length-flare);
            var tangent = delta / length;
            width *= Mathf.Min(1f,length/.95f);
            Tint.SetColor("_Color", new Color(color.r,color.g,color.b,opacity));
            var matrix = Matrix4x4.TRS(start,Quaternion.LookRotation(tangent),new Vector3(width,1,flare));
            Graphics.DrawMesh(Flare,matrix,Ribbon,0,null,0,Tint);
            matrix = Matrix4x4.TRS(end,Quaternion.LookRotation(-tangent),new Vector3(width,1,tip));
            Graphics.DrawMesh(Flare,matrix,Ribbon,0,null,0,Tint);
            if (length > flare+tip) Line(start + tangent*flare,end - tangent*tip,width,color,opacity);
        }

        private static void Feed(Vector3 source, Vector3 head, Vector3 focus, Vector3 forward, Vector3 aim, float strength)
        {
            // Follow the rim before peeling off along the outgoing ray. Choose
            // the route against the fixed aim so crossing the opposite socket
            // mid-sweep never flips the entire arc from one side to the other.
            var offset = source - head;
            float radius = offset.magnitude;
            float angle = Mathf.Atan2(offset.z, offset.x);
            float targetAngle = Mathf.Atan2(aim.z, aim.x);
            float sweep = Mathf.DeltaAngle(angle*Mathf.Rad2Deg,targetAngle*Mathf.Rad2Deg)
                + Mathf.DeltaAngle(targetAngle*Mathf.Rad2Deg,Mathf.Atan2(forward.z, forward.x)*Mathf.Rad2Deg);
            sweep *= Mathf.Deg2Rad;
            float reach = (focus - head).magnitude;
            var previous = source;
            int steps = 5 + Mathf.CeilToInt(Mathf.Abs(sweep)*4);
            for (int i = 1; i <= steps; i++)
            {
                float t = i/(float)steps;
                float theta = angle + sweep*t*(2f-t);
                float r = Mathf.Lerp(radius,reach,t*t);
                var p = head + new Vector3(Mathf.Cos(theta)*r,0,Mathf.Sin(theta)*r);
                Line(previous,p,.092f + .045f*t,Jade,strength*(.65f+.33f*t));
                previous = p;
            }
        }

        internal static void Draw(Pawn wearer, Vector3 end, Vector3 aim, int pass, int age, IReadOnlyList<Vector3> trail)
        {
            var head = wearer.DrawPos + wearer.Drawer.renderer.BaseHeadOffsetAt(wearer.Rotation);
            var source = SanyuanAppearance.EmitterPosition(wearer, pass);
            head.y = source.y = end.y = wearer.DrawPos.y - .008f;
            Vector3 forward = end - head;
            float distance = forward.magnitude;
            if (distance < .53f || age == 0) return;
            forward /= distance;
            Vector3 side = new Vector3(-forward.z, 0f, forward.x);
            float focusDistance = Mathf.Min(1.56f, distance * .72f);
            Vector3 start = head + forward * focusDistance;
            float length = distance - focusDistance;
            float strength = Mathf.SmoothStep(0,1,Mathf.Min(age,SanyuanRules.SweepTicks-age)/4f);
            strength *= Mathf.SmoothStep(0f,1f,(distance-.53f)/.92f);
            float time = age / 60f;
            float pulse = 1f + .08f * Mathf.Sin(age * .8f);
            float power = pass == 2 ? 1.3f : 1f;
            Feed(source,head,start,forward,aim,strength);
            start.y = end.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            float starAngle = Mathf.Atan2(-forward.z,forward.x)*Mathf.Rad2Deg;
            Starlight(start,1.34f*(1f+(pulse-1f)*.4f)*Mathf.Sqrt(power),starAngle,strength);
            // Recent ray positions form the fading fan behind the moving beam.
            for (int i = 0; i < trail.Count; i++)
                if (Vector3.Dot(trail[i]-start,forward) > .1f)
                    Ray(start,trail[i],.65f,Jade,strength*(.025f + .075f*(i+1)/trail.Count));
            Ray(start, end, 1.05f * power, Jade, .22f*strength);
            Ray(start, end, .42f * power * pulse, Jade, .85f*strength);
            Ray(start, end, .19f * power, Pearl, strength);
            // Fine animated jade filaments, clipped short of the impact surface.
            float spread = Mathf.SmoothStep(0,1,(length-1f)/6f);
            int segments = Mathf.Clamp(Mathf.CeilToInt(length*1.2f),8,24);
            for (int strand = 0; strand < 2 && spread > .01f; strand++)
            {
                Vector3 previous = start;
                for (int i = 1; i <= segments; i++)
                {
                    float t = i / (float)segments;
                    float offset = Mathf.Sin(t * Mathf.Min(4f*Mathf.PI,length*.65f) - time * 12f + strand * Mathf.PI)
                        * .30f * spread * Mathf.Sin(t * Mathf.PI);
                    Vector3 current = Vector3.Lerp(start, end, t) + side * offset;
                    Line(previous, current, .035f, Jade, .65f*strength*spread); previous = current;
                }
            }
            Starlight(end,.88f*power,starAngle,strength*Mathf.Clamp01(length));
            if (spread < .01f) return;
            // Travelling geometric motes communicate direction even in the straight pass.
            for (int i = 0; i < 4; i++)
            {
                float t = Mathf.Repeat(time * 1.7f + i * .25f, 1f);
                if (length * t < .6f || length * (1f - t) < .6f) continue;
                Vector3 p = Vector3.Lerp(start, end, t) + side * (i % 2 == 0 ? .48f : -.48f);
                Diamond(p, forward, side, .13f, .8f*strength*spread);
            }
            // A pair of fading whiskers folds into the bright tip.
            for (int i = -1; i <= 1; i+=2)
            {
                var wing = end + side*(i*.36f*spread) - forward*(.47f*spread);
                Line(wing,end,.063f,Jade,.9f*strength*spread);
                Line(wing,wing-forward*(.31f*spread),.036f,Jade,.62f*strength*spread);
            }
        }
    }
}
