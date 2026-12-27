using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    [StaticConstructorOnStartup]
    internal static class HolyArt
    {
        private const float Tau = 2 * Mathf.PI;
        private static readonly Vector3 Up = Vector3.forward;
        private static readonly Vector3 Right = Vector3.right;
        private static readonly Material Feather = Paper("Feather"), Silk = Paper("Crossing"),
            Veil = Paper("Veil"), Lotus = Paper("Lotus"), Beam = Paper("Beam");
        private static readonly MaterialPropertyBlock tint = new MaterialPropertyBlock();
        private static Material Paper(string name) =>
            MaterialPool.MatFrom("Yunjianzi/Mingsheng/" + name, ShaderDatabase.TransparentPostLight);

        // One dynamic mesh for all the light on the visible map. U goes from
        // amber penumbra to ivory core, V carries per-point intensity. Strokes
        // can fade along their length without allocating a material per spark.
        private static readonly Material light = Brush();
        private static readonly Mesh mesh = new Mesh { name = "YJZ Holy radiance" };
        private static readonly List<Vector3> vertices = new List<Vector3>(4096);
        private static readonly List<Vector2> uv = new List<Vector2>(4096);
        private static readonly List<int> indices = new List<int>(12288);
        private static readonly float air = AltitudeLayer.MoteOverhead.AltitudeFor() + .015f;
        private static readonly float behind = AltitudeLayer.Filth.AltitudeFor() + .025f;

        private static Material Brush()
        {
            const int width = 128, height = 32;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { name = "YJZ Ivory light", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var colors = new Color[width * height];
            for (int i = 0; i < colors.Length; i++)
            {
                float x = (i % width - 63.5f) / 63.5f, v = (i / width) / 31f;
                float hot = Mathf.Exp(-86 * x * x);
                colors[i] = new Color(1, .59f + .34f * hot, .14f + .54f * hot,
                    v * (.68f * hot + .32f * Mathf.Exp(-5 * x * x)));
            }
            tex.SetPixels(colors);
            tex.Apply(false, true);
            return MaterialPool.MatFrom(tex, ShaderDatabase.MoteGlow, Color.white);
        }

        internal static void Begin() { vertices.Clear(); uv.Clear(); indices.Clear(); }
        internal static void Flush()
        {
            if (indices.Count == 0) return;
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            Graphics.DrawMesh(mesh, Matrix4x4.identity, light, 0);
        }

        private static void Pair(Vector3 p, Vector3 normal, float alpha, bool start)
        {
            int k = vertices.Count;
            if (k >= 65000) return;
            vertices.Add(p - normal); vertices.Add(p + normal);
            float v = Mathf.Clamp01(alpha);
            uv.Add(new Vector2(0, v)); uv.Add(new Vector2(1, v));
            if (start) return;
            indices.Add(k - 2); indices.Add(k - 1); indices.Add(k);
            indices.Add(k); indices.Add(k - 1); indices.Add(k + 1);
        }

        private static Vector3 Across(Vector3 d) => new Vector3(-d.z, 0, d.x).normalized;
        private static Vector3 Dir(float a) => new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
        private static float Ease(float t) => Mathf.SmoothStep(0, 1, t);
        private static float Pulse(float t) => Mathf.Sin(Mathf.PI * Mathf.Clamp01(t));
        private static Vector3 At(Vector3 p, bool back = false) { p.y = back ? behind : air; return p; }

        private static void Stroke(Vector3 a, Vector3 b, float width, float intensity, float peak = .5f)
        {
            if (intensity < .01f || width < .001f) return;
            var n = Across(b - a) * width;
            Pair(a, n * .03f, 0, true);
            Pair(Vector3.Lerp(a, b, peak), n, intensity, false);
            Pair(b, n * .03f, 0, false);
        }

        private static void Curve(Vector3 a, Vector3 c, Vector3 b, float width, float intensity, int steps = 12)
        {
            if (intensity < .01f) return;
            for (int i = 0; i <= steps; i++)
            {
                float u = (float)i / steps, w = Pulse(u);
                var l = Vector3.Lerp(a, c, u); var r = Vector3.Lerp(c, b, u);
                Pair(Vector3.Lerp(l, r, u), Across(r - l) * (width * (.22f + .78f * w)), intensity * w, i == 0);
            }
        }

        private static void Gleam(Vector3 p, float size, float alpha, float yaw = 0)
        {
            var a = Dir(yaw) * size;
            var b = Across(a) * size;
            Stroke(p - a, p + a, size * .12f, alpha);
            Stroke(p - b * .63f, p + b * .63f, size * .15f, alpha);
            Stroke(p - a * .68f, p + a * .68f, size * .56f, alpha * .65f);
        }

        private static void Print(Material mat, Vector3 p, float w, float h, float alpha, float angle = 0, bool flip = false)
        {
            if (alpha < .015f) return;
            tint.SetColor(ShaderPropertyIDs.Color, new Color(1, 1, 1, Mathf.Clamp01(alpha)));
            Graphics.DrawMesh(flip ? MeshPool.plane10Flip : MeshPool.plane10,
                Matrix4x4.TRS(p, Quaternion.AngleAxis(angle, Vector3.up), new Vector3(w, 1, h)), mat, 0, null, 0, tint);
        }

        // Independent tips, asymmetric drift and staggered lifetimes. The same
        // simulation tick always reconstructs the same pose, including on pause.
        private static void Drift(Vector3 p, float time, float spread, float height, int count, float alpha)
        {
            for (int i = 0; i < count; i++)
            {
                float u = Mathf.Repeat(time * (.8f + .13f * (i % 4)) + i * .618f, 1);
                float a = i * 2.4f + time * 1.6f, r = (.48f + .5f * Pulse(u)) * spread;
                var q = p + Right * (Mathf.Sin(a) * r) + Up * (u * height + .19f * Mathf.Cos(a));
                var d = new Vector3(.043f * Mathf.Cos(a), 0, .075f + .025f * (i % 4));
                Stroke(q - d, q + d, .045f + .016f * (i % 3), Pulse(u) * alpha);
                if (i % 4 == 0) Gleam(q, .17f, Pulse(u) * alpha * .85f);
            }
        }

        private static void Flower(Vector3 p, float radius, float turn, float alpha, int count)
        {
            if (alpha < .01f) return;
            for (int i = 0; i < count; i++)
            {
                float a = turn + i * Tau / count;
                Vector3 d = Dir(a) * radius, n = Dir(a + Mathf.PI * .5f) * (radius * .47f);
                d.z *= .49f; n.z *= .49f;
                var tip = p + d;
                Curve(p + d * .17f, p + d * .53f + n, tip, .063f, alpha);
                Curve(p + d * .17f, p + d * .53f - n, tip, .063f, alpha);
                Gleam(tip, .14f, alpha);
            }
        }

        private static void Wings(Vector3 p, float reach, float open, float alpha, int feathers)
        {
            if (alpha < .01f) return;
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < feathers; i++)
            {
                float f = (float)i / Mathf.Max(1, feathers - 1);
                float angle = Mathf.Lerp(1.47f - .18f * f, .99f - 1.16f * f, open);
                float length = reach * (1 - .3f * f);
                var d = new Vector3(side * Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var root = p + Right * (side * .32f) - Up * (f * .15f);
                var tip = root + d * length;
                float size = length * .87f;
                Print(Feather, (tip + root) * .5f, size, size, alpha, side * (45 - angle * Mathf.Rad2Deg), side < 0);
                Stroke(root, tip, .12f, alpha * .85f);
                Gleam(tip, .19f + .12f * (1 - f), alpha * .9f);
            }
        }

        internal static void Prayer(Vector3 at,int age,float lift)
        {
            float born=Ease(age/28f),charge=Ease(age/180f),breath=Mathf.Sin(age*.057f);
            float crest=Pulse((age-163)/48f),open=Ease((age-25)/65f);
            var foot=At(at,true)-Up*.57f;
            var heart=foot+Up*(.78f+lift);
            float radius=born*(.83f+.44f*charge+.045f*breath);
            Flower(foot,radius,age*.009f,born*(.57f+.27f*charge),6);
            Print(Lotus,foot+Up*.17f,radius*2.04f,radius*1.12f,.45f*born);
            // Ascending curtains stay behind the face. Each side unfolds in
            // three strokes and gathers around a single suspended light.
            var crown=heart+Up*(1.42f+.19f*charge+.046f*breath);
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 side=s*Right;
                for(int i=0;i<3;i++)
                {
                    float u=Ease((age-12-i*14)/62f);
                    var root=foot+side*(.33f+.12f*i);
                    var tip=heart+side*((.56f+.47f*i+.06f*breath)*u)+Up*((1.46f-.36f*i+.14f*crest)*u);
                    var ctrl=heart+side*((.43f+.39f*i)*u)-Up*.22f;
                    Curve(root,ctrl,tip,.22f,u*(.44f+.24f*crest));
                    Curve(root,ctrl+side*.17f,tip,.067f,.86f*u);
                    var d=tip-ctrl;
                    Print(Feather,tip-d*.26f,.82f,.82f,u*.66f,s*(45-Mathf.Atan2(d.z,Mathf.Abs(d.x))*Mathf.Rad2Deg),s<0);
                    Gleam(tip,.16f+.08f*crest,u*.84f);
                }
                var high=crown+Up*(1.42f+.27f*breath)+side*(.23f+.25f*breath);
                Stroke(foot+side*.26f,high,.57f,open*(.24f+.24f*crest),.29f);
                var n=side*(1.46f+.10f*breath);
                Curve(foot+n*.44f,heart+n*1.41f,crown,.064f,open*(.62f+.33f*charge),24);
                float k=Mathf.Repeat(age/99f+(s+1)*.25f,1);
                var bead=Vector3.Lerp(Vector3.Lerp(foot+n*.44f,heart+n*1.41f,k),Vector3.Lerp(heart+n*1.41f,crown,k),k);
                Gleam(bead,.23f,open*Pulse(k));
            }
            Drift(At(foot),age/86f,.96f+.44f*charge,2.12f,15,born*.85f);
            Gleam(crown,open*(.29f+.12f*charge+.45f*crest),open);
            if(crest>0)Stroke(foot,crown+Up*2,.42f,crest*.68f);
        }

        internal static void Mandate(Vector3 at,int age,int id,int stage,float reserve,Vector3 source)
        {
            bool mech=stage==2;
            float born=Ease(age/24f),open=stage==0?0:Ease((age-179)/20f);
            float accent=Pulse((age-179)/42f),phase=(age+id%101)*.058f;
            float shine=born*(.53f+.2f*reserve+.12f*Mathf.Sin(phase)+.17f*accent);
            var root=At(at,true)-Up*.46f;
            float span=(mech?.71f:.52f)+.08f*open+.07f*accent;
            if(mech)Wings(root+Up*.56f,.86f+.065f*Mathf.Sin(phase)+.18f*accent,
                open*(.92f+.057f*Mathf.Sin(phase)),open*(.63f+.23f*reserve),3);
            for(int s=-1;s<=1;s+=2)
            {
                var side=Right*s;
                var tip=root+side*span+Up*(.34f+.18f*open+.09f*Mathf.Sin(phase));
                Curve(root-side*.1f,root+side*span*.86f-Up*.18f,tip,.095f,shine,9);
                if(mech)
                {
                    var edge=root+side*.29f+Up*.59f;
                    Curve(root+side*.27f,tip+side*.23f,edge,.13f,shine*open,9);
                }
            }
            Drift(At(root),age/82f+id%31,span,.96f,mech?5:3,shine);
            if(accent>0)Stroke(root,root+Up*2.54f,.5f,.79f*accent);
            // A passing glint carries the blessing. Never draw a beam across a map.
            float pass=Mathf.Repeat(age+id%73,171f);
            if(source!=default && pass<47f)Stream(source+Up*.22f,at,pass/47f,id%2==0?.8f:-.8f);
        }

        internal static void Release(Vector3 at, float t, int prayerAge)
        {
            float open = Ease(t * 1.7f), alpha = 1 - Ease(t);
            var p = At(at, true);
            Wings(p + Up * .18f, 1.14f + 1.24f * open, 1, alpha, 3);
            Flower(p - Up * .34f, 1.27f + 1.65f * open, prayerAge * .009f + .52f * t, alpha, 6);
            Drift(At(p), t, 1.85f, 1.8f, 16, alpha);
        }

        internal static void Ward(Vector3 at, int left, float strength)
        {
            float age = 360 - left, bright = 1 - Ease(age / 52f);
            float fade = Ease(left / 30f), alpha = fade * (.19f + .21f * strength + .52f * bright);
            var p = At(at) - Up * .02f;
            float w = .64f + .13f * bright + .035f * Mathf.Sin(left * .061f);
            Print(Veil, p, w * 2, 1.42f, alpha * .64f);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var d = Right * (sign * w);
                Curve(p + d * .54f - Up * .58f, p + d * 1.4f, p + d * .49f + Up * .62f, .071f, alpha);
                Gleam(p + d * .96f, .145f + .11f * bright, alpha);
            }
        }

        internal static void Wish(Vector3 at, int age)
        {
            float cut = Ease((1200 - age) / 64f), open = Ease(age / 33f);
            float radiance = Ease(age / 13f) * (1 - Ease((age - 52) / 55f));
            float breath = Mathf.Sin(age * .058f);
            var foot = At(at, true) - Up * .37f;
            var p = foot + Up * .57f;
            if (age < 108)
            {
                // Cathedral of slanting shafts behind the pawn. The focus stays
                // at the feet while the vanes unfold out from the shoulders.
                for (int i = -3; i <= 3; i++)
                {
                    var q = foot + Right * (i * .37f * open);
                    float h = 6.2f - .88f * Mathf.Abs(i);
                    var top = q + Up * h + Right * (i * .54f);
                    Stroke(q, top, i == 0 ? 1.4f : .42f, radiance * .41f, .18f);
                    Stroke(q, top, .094f, radiance * .83f, .24f);
                }
                Flower(foot, .65f + 2.65f * open, .41f + age * .011f, radiance * .94f, 10);
                Print(Lotus, foot + Up * 1.18f, 4.7f, 3.4f, radiance);
                Gleam(At(p) + Up * (2.57f - 1.19f * open), 1.4f * radiance, radiance);
            }
            float wings = cut * Ease(age / 18f);
            Wings(p, 1.08f + .07f * breath + 2.32f * radiance, open * (.93f + .05f * breath),
                wings * (.52f + .44f * radiance), 3);
            if (age < 108)
                Wings(p - Up * .15f, 2.26f * open, open * .97f, radiance * .86f, 4);
            Drift(At(foot), age / 83f, 1.08f, 1.85f, 7, wings * .57f);
            if (age < 108)
                Drift(At(foot), age / 83f, 2.4f + .85f * radiance, 3.6f, 23, radiance);
            if (age > 1136)
                Flower(foot, 1.48f * cut, age * .022f, Pulse(cut), 8);
        }

        internal static void Edge(Vector3 at, float t, int style, float strength)
        {
            var p = At(at);
            float alpha = (1 - Ease(t)) * (.71f + .29f * strength);
            var d = Dir(.65f + style * .77f) * (.55f + .48f * strength);
            Stroke(p - d * (1 - t), p + d * (.58f + t), .11f, alpha);
            Gleam(p + d * t * .6f, .39f, alpha);
            if (strength >= .99f) Stroke(p - Across(d) * .63f, p + Across(d) * .63f, .12f, alpha);
        }

        internal static void Pillar(Vector3 at, float t, int seed)
        {
            // A contact flash on the damage tick, then an offset, narrowing
            // shaft at the world-space impact even if the target has died.
            float delay = (seed % 7) * .025f;
            float u = Mathf.Clamp01((t - delay) / (1 - delay));
            float fire = Ease(u * 7f) * (1 - Ease((u - .22f) * 1.36f));
            float h = 4.85f + (seed % 5) * .31f;
            var p = At(at) - Up * .21f;
            var top = p + new Vector3(.89f + .09f * (seed % 3), 0, h);
            var fall = Vector3.Lerp(top, p, Ease(u * 4.4f));
            Gleam(p + Up * .35f, 1.02f - .62f * t, 1 - Ease(t));
            Gleam(fall, .82f, fire);
            // A little non-additive amber silk keeps the edges on white animals.
            tint.SetColor(ShaderPropertyIDs.Color, new Color(1, .65f, .19f, fire * .78f));
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(p + Up * 1.66f + Right * .31f,
                Quaternion.AngleAxis(10, Vector3.up), new Vector3(1.79f, 1, 4.19f)), Beam, 0, null, 0, tint);
            Stroke(p, top, .76f, fire * .82f, .36f);
            Stroke(p, top, .19f, fire, .38f);
            Stroke(fall, top, .105f, fire, .23f);
            float spray = Ease((u - .12f) * 3.7f);
            for (int k = -1; k <= 1; k += 2)
            {
                var d = Right * (k * (.16f + .32f * spray));
                Stroke(p + d * .19f, top + d, .068f, fire, .47f);
                var q = p + d * 2.5f + Up * (1.18f * spray - .34f * u);
                Curve(p, p + d * 2.1f + Up * .08f, q, .12f, fire);
                Gleam(q, .36f, fire * spray);
                Print(Feather, q - (q - p) * .23f, .78f, .78f, Pulse(u) * .85f, k * (9 - u * 42), k < 0);
            }
            Drift(p, u + delay, .82f, 1.75f, 6, Pulse(u));
        }

        internal static void Answer(Vector3 at, float t)
        {
            float alpha = Ease(t * 9) * (1 - Ease((t - .53f) * 2.2f));
            var p = At(at) + Up * .24f;
            for (int i = 0; i < 10; i++)
            {
                float a = i * Tau / 10 + t * 1.23f;
                var d = Dir(a);
                float radius = .47f + 1.13f * Ease(t * 3f) + .6f * Ease((t - .6f) * 2.5f);
                var q = p + d * radius;
                var tail = p + Dir(a - .54f) * (radius - .16f);
                Curve(tail, q - Across(d) * .44f, q, .069f, alpha);
                Gleam(q, .39f, alpha, a);
                Stroke(q - d * .14f, q + d * .14f, .119f, alpha);
            }
            Flower(At(at, true) - Up * .3f, 1.97f * Ease(t * 2.5f), -t, alpha * .7f, 5);
        }

        internal static void Stream(Vector3 from, Vector3 at, float t, float bend)
        {
            var start = At(from) - Up * .13f; var end = At(at) - Up * .13f;
            var delta = end - start;
            float length = delta.magnitude;
            if (length < .25f) return;
            var edge = delta.normalized * Mathf.Min(.59f, length * .19f);
            start += edge;
            end -= edge;
            var n = Across(delta);
            var mid = (start + end) * .5f + n * (bend * Mathf.Min(2.1f, length * .34f));
            Vector3 On(float u) => Vector3.Lerp(Vector3.Lerp(start, mid, u), Vector3.Lerp(mid, end, u), u);
            float head = Ease(t * 1.37f), tail = Ease((t - .25f) * 1.37f);
            var a = On(tail); var b = On(head);
            float fade = 1 - Ease((t - .69f) * 3.3f);
            if (length < 22)
            {
                Curve(start, mid, end, .067f, Pulse(t) * .65f, 22);
                var c = a + Vector3.Lerp(mid - start, end - mid, tail) * (head - tail);
                Curve(a, c, b, .157f, fade, 18);
                Curve(a, c + n * .25f, b, .064f, fade);
                Gleam(b, .53f, fade);
                for (int i = 0; i < 5; i++)
                    Gleam(On(Mathf.Lerp(tail, head, i * .2f)) + n * (.085f * Mathf.Sin(36*t + i)), .14f, fade);
            }
            Gleam(start, .55f, 1 - Ease(t * 3));
            Gleam(end, .83f, Pulse((t - .51f) * 2.05f));
        }

        internal static void Crossing(Vector3 at, float t, bool flip)
        {
            float fade = 1 - Ease(t);
            var p = At(at, true);
            Print(Silk, p + Up * (.07f + .71f * t), 1.49f - .62f * t, 2.04f, fade, 0, flip);
            Drift(At(p) - Up * .46f, t, .78f, 1.97f, 9, fade);
            Stroke(p - Up * .62f, p + Up * 2.84f, .32f, fade, .26f);
        }

        internal static void Mend(Vector3 at, float t)
        {
            var p = At(at) - Up * .32f;
            float rise = Ease(t), alpha = Pulse(t);
            Flower(At(p, true), 1.08f * Ease(2*t), t * .79f, alpha, 6);
            for (int s = -1; s <= 1; s += 2)
            {
                var tip = p + Right * (s * .48f) + Up * (rise * 1.97f);
                Curve(p, p + Right * (s * 1.45f) + Up * .56f, tip, .109f, alpha);
                Gleam(tip, .3f, alpha);
            }
            Drift(p, t, .72f, 2.04f, 8, alpha);
        }

        internal static void Praise(Vector3 at, float t, int stacks)
        {
            var p = At(at);
            float alpha = Ease(t * 4) * (1 - Ease((t - .67f) * 3));
            for (int i = 0; i < stacks; i++)
            {
                float x = (i - (stacks - 1) * .5f) * .38f;
                var q = p + Right * x + Up * (.75f + .51f * Ease(t * 3) - .31f * Mathf.Abs(x) + .13f * t);
                Stroke(q - Up * .18f, q + Up * .18f, .125f, alpha);
                Gleam(q, .27f, alpha);
            }
        }

        internal static void Deflect(Vector3 at, Vector3 from, float t, bool shatter)
        {
            var p = At(at); var d = At(from) - p;
            d = d.sqrMagnitude < .001f ? Up : d.normalized;
            var n = Across(d);
            float alpha = 1 - Ease(t);
            var q = p + d * (.63f + .21f * t);
            Curve(p - n * .77f, q + d * .56f, p + n * .77f, .21f, alpha);
            Gleam(q, .73f, alpha);
            if (!shatter) return;
            for (int i = 0; i < 11; i++)
            {
                var v = Dir(i * 2.4f);
                var chip = p + v * (.59f + Ease(t) * (.64f + (i % 3) * .2f));
                Stroke(chip, chip + v * .31f, .12f, alpha);
            }
        }

        internal static void Arrive(Vector3 at, float t)
        {
            var p = At(at, true) - Up * .41f;
            Print(Beam, p + Up * 1.36f, 2.2f, 3.5f, 1 - Ease(t));
            Wings(p + Up * .59f, 1.58f, Ease(t * 2), Pulse(t), 3);
            Drift(At(p), t, 1.36f, 2.03f, 12, Pulse(t));
        }

        internal static void Depart(Vector3 at, float t)
        {
            var p = At(at);
            for (int i = -2; i <= 2; i++)
            {
                float x = i * (.19f + .4f * Ease(t));
                var q = p + Right * x + Up * (t * (2.08f - Mathf.Abs(x)) + .17f * Mathf.Cos(i * 3));
                Print(Feather, q, .64f, .64f, 1 - Ease(t), 38 * i * t, i < 0);
                Gleam(q, .35f, 1 - Ease(t));
            }
            Drift(p, t, .82f, 2.29f, 11, 1 - Ease(t));
        }

        internal static void Push(Vector3 at, Vector3 from, float t)
        {
            var p = At(from); var d = At(at) - p; var n = Across(d);
            var q = p + d * Ease(t * 1.8f);
            float alpha = 1 - Ease(t);
            Curve(q - n - d * .46f, q + d * 1.13f, q + n - d * .46f, .2f, alpha);
            for (int i = -1; i <= 1; i++)
                Stroke(p + n * (i * .37f), q + n * (i * .45f) + d * .49f, .13f, alpha);
            Gleam(q, .58f, alpha);
        }
    }
}
