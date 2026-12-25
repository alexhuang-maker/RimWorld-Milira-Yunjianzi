using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // A manual shot has no projectile. An automatic shot's simulated cell can
    // lag behind its arc by several map cells. Cull neither by the source cell.
    public sealed class SwordPoolFlights : MapComponent
    {
        private ThingDef poolDef, shellDef;
        public SwordPoolFlights(Map map) : base(map) { }
        public override void MapComponentDraw()
        {
            if (map != Find.CurrentMap) return;
            poolDef ??= ThingDef.Named("YJZ_Building_SwordRainTurret");
            shellDef ??= ThingDef.Named("YJZ_Projectile_SwordRainCasket");
            foreach (var pool in map.listerThings.ThingsOfDef(poolDef))
                if (pool is Building_YunjianziSwordRainTurret turret) turret.DrawManualFlight(GenTicks.TicksGame);
            foreach (var shell in map.listerThings.ThingsOfDef(shellDef))
                if (shell is ProjectileYunjianziSwordRainShell shot) shot.DrawFlight();
        }
    }

    // One emissive ribbon mesh per visible effect. DrawMesh queues references until
    // the camera renders, so simultaneous strikes cannot share a writable mesh.
    [StaticConstructorOnStartup]
    internal static class SwordPoolArt
    {
        const int Jade = 0, Ice = 1;
        const float Tau = 2f * Mathf.PI;
        static readonly Material Light = RibbonLight();
        static readonly Material MainBlade = MaterialPool.MatFrom(
            "Yunjianzi/Buildings/Security/SwordNurturingPool_Sword", ShaderDatabase.TransparentPostLight);
        static readonly MaterialPropertyBlock Tint = new MaterialPropertyBlock();
        static readonly List<Vector3> Points = new List<Vector3>(3072);
        static readonly List<Vector2> UV = new List<Vector2>(3072);
        static readonly List<int> Faces = new List<int>(9216);
        static readonly List<Mesh> Pool = new List<Mesh>();
        static int lastFrame = -1, used;

        static Material RibbonLight()
        {
            const int w = 96, h = 32;
            var tex = new Texture2D(w * 2, h, TextureFormat.RGBA32, false) {
                name = "YJZ Sword pool light", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[w * 2 * h];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (i % w - 47.5f) / 47.5f;
                float core = Mathf.Exp(-110f * x * x);
                Color color = i / w % 2 == Jade ? SwordPalette.Edge : new Color(.16f,.58f,1f);
                color = Color.Lerp(color, SwordPalette.Core, core);
                color.a = (i / (2 * w) / 31f) * (.64f * core + .36f * Mathf.Exp(-5.5f * x * x));
                pixels[i] = color;
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return MaterialPool.MatFrom(tex, ShaderDatabase.MoteGlow, Color.white);
        }

        static void Flush()
        {
            if (Points.Count == 0) return;
            if (lastFrame != Time.frameCount) { used = 0; lastFrame = Time.frameCount; }
            if (used == Pool.Count) Pool.Add(new Mesh { name = "YJZ Sword pool ribbons" });
            var mesh = Pool[used++];
            mesh.Clear();
            mesh.SetVertices(Points);
            mesh.SetUVs(0, UV);
            mesh.SetTriangles(Faces, 0);
            Graphics.DrawMesh(mesh, Matrix4x4.identity, Light, 0);
            Points.Clear(); UV.Clear(); Faces.Clear();
        }

        static Vector3 Dir(float angle) => new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
        static Vector3 Side(Vector3 v) => new Vector3(-v.z,0,v.x);
        static float Ease(float t) => Mathf.SmoothStep(0,1,t);
        static float Out(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t),3);
        static void Edge(Vector3 p, Vector3 w, float strength, int ink, bool first)
        {
            int k = Points.Count;
            Points.Add(p - w); Points.Add(p + w);
            float v = (.5f + 31f * Mathf.Clamp01(strength)) / 32f;
            UV.Add(new Vector2(.5f * ink + .003f,v)); UV.Add(new Vector2(.5f * ink + .497f,v));
            if (first) return;
            Faces.Add(k-2); Faces.Add(k-1); Faces.Add(k);
            Faces.Add(k); Faces.Add(k-1); Faces.Add(k+1);
        }

        static void Sweep(Vector3 a, Vector3 c, Vector3 b, float width, float power, int ink, int steps = 16)
        {
            if (power < .015f) return;
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                float taper = 4 * u * (1-u);
                Vector3 l = Vector3.Lerp(a,c,u), r = Vector3.Lerp(c,b,u);
                Edge(Vector3.Lerp(l,r,u), Side(r-l).normalized * (taper * width), power * Mathf.Sqrt(taper), ink, i==0);
            }
        }

        static void Arc(Vector3 p, float radius, float start, float span, float width, float power, int ink, float aspect=1f)
        {
            if (power < .015f) return;
            for (int i = 0; i <= 22; i++)
            {
                float u = i/22f;
                var d = Dir(start + span*u);
                d.z *= aspect;
                float w = Mathf.Sin(Mathf.PI*u);
                Edge(p + d*radius, -d * (width*w), power * Mathf.Sqrt(w), ink, i==0);
            }
        }

        static void Glint(Vector3 p, float size, float power, int ink, float angle = 0)
        {
            Vector3 a = Dir(angle)*size, b = Side(a);
            Sweep(p-a*.75f,p,p+a*.75f,size*.14f,power,ink,2);
            Sweep(p-b,p,p+b,size*.13f,power,ink,2);
            Sweep(p-a,p,p+a,size*.8f,power*.48f,ink,2);
        }

        // The painting points north. Pivot at the tip so damage and contact coincide.
        static void Sword(Vector3 tip, Vector3 forward, float length, float alpha)
        {
            if (alpha <= .015f) return;
            var q = Quaternion.AngleAxis(Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg,Vector3.up);
            var matrix = Matrix4x4.TRS(tip - forward*(length*.48f),q,new Vector3(length,1,length));
            CloudSwordSpirit.Draw(matrix,0,1f,alpha);
        }

        // The white jade blade is painted point down. Keep its guard and the
        // point on the same local axes from the socket all the way to contact.
        static void MainSword(Vector3 center, float tilt, float scale, float opacity)
        {
            if (opacity <= .005f) return;
            var rotation = Quaternion.AngleAxis(-tilt,Vector3.up);
            Tint.SetColor(ShaderPropertyIDs.Color,new Color(1,1,1,opacity));
            Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(center,rotation,
                new Vector3(.72f*scale,1,1.42f*scale)),MainBlade,0,null,0,Tint);
            var axis = rotation*Vector3.forward * scale;
            center.y += .005f;
            Glint(center+axis*.311f,.18f*scale,opacity,Jade);
            Sweep(center-axis*.67f,center-axis*.26f,center+axis*.24f,.145f*scale,opacity*.69f,Jade);
        }

        const float Sky = 3.18f, SkyScale = 1.44f;
        static Vector3 Path(Vector3 from, Vector3 to, float t)
        {
            float rise = Ease(t/.36f);
            float u = Ease((t-.22f)/.78f);
            var p = Vector3.Lerp(from,to,u);
            float arc = Mathf.Sin(Mathf.PI*u);
            p.x += arc * (Mathf.Abs(to.x-from.x)<1.5f ? 1.38f : .16f);
            p.z += 1.43f*rise + 1.14f*arc;
            return p;
        }

        internal static void Fly(Vector3 socket, Vector3 destination, int age, int duration)
        {
            float t = Mathf.Clamp01(age/(float)duration);
            var from = Building_YunjianziSwordRainTurret.HoveringSwordDrawPos(socket,GenTicks.TicksGame-age);
            from.y += .024f;
            destination.y = from.y;
            destination.z += Sky-1.43f;
            float side = destination.x < from.x ? -1f : 1f;
            float bank = Mathf.Sin(Mathf.PI*Ease((t-.18f)/.82f));
            var center = Path(from,destination,t);
            float scale = 1f + (SkyScale-1f)*Ease(t) - .38f*bank;
            float power = Ease(t*5f)*(1f-Ease((t-.8f)*5f));
            // Sample earlier positions along the arc. Two filaments corkscrew
            // round the broad wake, converging as the blade turns point down.
            for (int j=-1;j<=1;j++)
            {
                float tail = Mathf.Min(t, Mathf.Min(.31f, 23f/duration));
                for (int i=0;i<=24;i++)
                {
                    float v = i/24f, k=t-tail*(1-v);
                    Vector3 c = Path(from,destination,k);
                    Vector3 n = Side(Path(from,destination,k+.006f)-Path(from,destination,k-.006f)).normalized;
                    float w = Mathf.Sin(Mathf.PI*v);
                    c += n*(j*.27f*w*Mathf.Sin(17*k + 2*v));
                    Edge(c,n*((j==0?.20f:.062f)*w),power*(.36f+.62f*v),j<0?Ice:Jade,i==0);
                }
            }
            MainSword(center,side*68f*bank,scale,1);
            Flush();
        }

        internal static void Reform(Vector3 pool, Vector3 sword, float t)
        {
            pool.y = sword.y+.01f;
            var glow = 1f-Ease(t);
            for(int i=0;i<3;i++)
                Arc(pool,.18f+.53f*glow,i*Tau/3f+t*3f,1.9f,.085f,glow,Jade,.82f);
            sword.z += .42f*glow;
            MainSword(sword,0,1,Ease(t*1.35f));
            Glint(sword,.52f,Mathf.Sin(t*Mathf.PI),Ice);
            Flush();
        }

        static void Plunge(Vector3 p,int age)
        {
            if (age>=76) return;
            float t = Mathf.Clamp01(age/26f);
            float fall = t*t*t;
            float size = SkyScale+.25f*fall-.39f*Ease((age-26)/10f);
            float height = Mathf.Lerp(Sky,.676f*size,fall)+.15f*Mathf.Sin(t*Mathf.PI);
            var center = p+Vector3.forward*height;
            float fade = 1f-Ease((age-66)/10f);
            float rush = Ease(t)*(1f-Ease((age-26)/12f));
            for (int j=-1;j<=1;j+=2)
            {
                Vector3 edge = Vector3.right*j;
                var root = center+edge*.44f;
                Sweep(root+Vector3.forward*(1.9f+fall),root+edge*.31f,center-Vector3.forward*.98f,
                    .105f,rush,Jade);
            }
            MainSword(center,0,size,fade);
            Glint(center-Vector3.forward*(.67f*size),.29f+.23f*fall,rush,Ice);
        }

        internal static void Cast(Vector3 p, Vector3 sword, int ticksLeft, int releaseAge)
        {
            float time = GenTicks.TicksGame % 144 / 144f;
            bool fired = releaseAge >= 0;
            float t = Mathf.Clamp01(releaseAge/24f);
            float charge = fired ? 1 : Ease(1f - ticksLeft/144f);
            float strength = fired ? 1 - Ease(t) : .46f + .54f*charge;
            p.y = sword.y + .01f;
            p.z += .03f;
            float radius = fired ? .65f + .94f*Out(t) : .86f - .28f*charge;
            for (int i=0; i<3; i++)
            {
                float a = Tau*(i/3f + time);
                Arc(p,radius,a,1.96f,.085f,strength,Jade,.84f);
                Arc(p,radius+.05f,-a,1.36f,.035f,strength,Ice,.84f);
                Vector3 d = Dir(a);
                d.z *= .84f;
                Glint(p+d*radius,.105f,strength,Ice);
            }
            for (int j=-1; j<=1; j+=2)
            {
                Vector3 side = Vector3.right*j;
                Vector3 tip = p + side*(.42f + .35f*t + .13f*(1f-charge))
                    + Vector3.forward*(.52f + charge*.68f + 2.5f*t*t);
                Vector3 direction = (Vector3.forward + side*(.33f -.23f*charge)).normalized;
                float length = .62f + .38f*charge;
                Sword(tip,direction,length,strength*.86f);
                Sweep(p, p + side*(.78f + t),tip,.095f,strength,Jade);
                Glint(tip,.115f + .08f*charge,strength,Ice);
            }
            if (fired) Glint(sword + Vector3.forward*.31f,.76f*(1f-t),strength,Ice);
            Flush();
        }

        // An inward-turning seal marks the existing damage radius. The first cut
        // stays on the floor until the second blade ignites their intersection.
        internal static void Strike(Vector3 p, int age, float radius)
        {
            if (age < 0 || age >= ThingYunjianziCrossSwordStrike.EndTick) return;
            p.y = AltitudeLayer.MoteOverhead.AltitudeFor() + .025f;
            float enter = Out(age/17f);
            float last = Mathf.Clamp01((age-72)/28f);
            float seal = enter*(1f-Ease(last*1.8f));
            float ring = radius*(1.12f-.12f*enter+.09f*Out(last));
            for (int i=0; i<8; i++)
            {
                float a = Tau*i/8f + .012f*age;
                Arc(p,ring,a,.76f,.06f,.72f*seal,Jade);
                Arc(p,ring*.9f,-a,.63f,.032f,.62f*seal,Ice);
                Glint(p+Dir(a)*ring,i%2==0?.225f:.135f,seal,Ice,a);
            }

            float surge = Ease((age-64)/8f) * (1f-Ease(last*1.6f));
            Plunge(p,age);
            Cut(p, age, 1, last, surge);
            Cut(p, age-40, -1, last, surge);
            if (age>=66 && age<72) Glint(p,.48f + .6f*surge,.8f,Jade);
            if (age>=72)
            {
                float spread = Out(last);
                float fade = 1f-Ease(last);
                Glint(p,1.44f*(1f-last),fade*.76f,Ice);
                for (int i=0; i<6; i++)
                {
                    float a = i*Tau/6f;
                    Arc(p,.36f + radius*spread,a+last,1.23f,.23f*(1f-last),fade,Jade);
                    Arc(p,.26f + radius*spread*.86f,a+last+.2f,1.03f,.084f,fade,Ice);
                    var ray = Dir(a + Mathf.PI/6f + .18f*last);
                    var tip = p + ray*(.66f + radius*spread);
                    Sword(tip,ray,(.56f + .44f*spread)*fade,fade*.85f);
                }
                Spray(p,last,1,24);
            }
            Flush();
        }

        static void Cut(Vector3 p, int tick, int sign, float last, float surge)
        {
            if (tick < 0) return;
            Vector3 d = new Vector3(sign*.707107f,0,-.707107f), n = Side(d)*sign;
            float fade = 1f-Ease(last);
            if (tick<34)
            {
                // First draw the sword back, then accelerate through the target.
                float approach = Mathf.Clamp01((tick-8)/18f);
                float reach = 1.25f + .54f*Ease(tick/9f) - 1.79f*approach*approach*approach - 2.12f*Out((tick-26)/8f);
                float alpha = Ease(tick/7f)*(1f-Ease((tick-26)/8f));
                Vector3 tip = p - d*reach + n*(.075f*reach*reach);
                Vector3 dir = (d - n*(.15f*reach)).normalized;
                float len = 1.64f + .96f*approach;
                if (sign < 0) Sword(tip,dir,len,alpha);
                Glint(tip,.25f+approach*.28f,alpha,Ice);
                Sweep(tip-dir*len,tip-dir*(len*.5f),tip,.29f,.85f*alpha,Jade);
                for (int j=-1; j<=1; j+=2)
                {
                    Vector3 offset = Side(dir)*j;
                    Vector3 wing = tip - dir*(len*.38f) + offset*(.57f - .28f*approach);
                    Sword(wing,dir,1.03f,alpha*.68f);
                    Sweep(wing-dir*1.65f + offset*.42f,wing-dir*.68f,wing,.12f,alpha*.9f,Jade);
                }
            }
            if (tick<21) return;
            float run = Ease((tick-21)/10f);
            float flash = 1f-Ease((tick-26)/17f);
            float power = (.33f + .67f*Mathf.Max(flash,surge))*fade;
            // Quadratic curves share a crossing at p even while being revealed.
            Vector3 a = p-d*3.18f+n*.59f, b = p+d*3.18f+n*.59f;
            Vector3 c = p-n*.59f;
            Vector3 mid = Vector3.Lerp(a,c,run);
            Vector3 end = Vector3.Lerp(mid,Vector3.Lerp(c,b,run),run);
            float width = .10f + .23f*flash + .21f*surge;
            Sweep(a,mid,end,width,power,Jade,28);
            Sweep(a,mid+n*.34f,end,.079f,power,Ice,20);
            Sweep(a,mid-n*.6f,end,.16f,power*.62f,Jade,20);
            if (tick>=26 && tick<47)
            {
                float t = (tick-26)/21f;
                Glint(p,.81f*(1-t),1-t,Ice);
                Spray(p,t,sign,10);
            }
        }

        static void Spray(Vector3 p, float t, int sign, int count)
        {
            for (int i=0;i<count;i++)
            {
                float progress = Mathf.Clamp01(t*(1f+.36f*(i%4)/3f));
                float angle = i*2.39996f + sign*.57f;
                var d = Dir(angle);
                var side = Side(d)*sign;
                float jitter = Mathf.Sin(i*47f);
                float length = (count==24?3.3f:1.86f)*(.62f+.38f*jitter*jitter);
                float head = length*Out(progress), tail = length*Out(progress*progress);
                if (count==24) { head += .36f; tail += .36f; }
                var tip = p + d*head + side*(.34f*progress*progress);
                var root = p+d*tail + side*(.34f*progress*progress*progress);
                float power = Ease(progress*9f)*(1f-Ease(progress));
                int ink = (i%3==0) ? Jade : Ice;
                Sweep(root,(root+tip)*.5f-side*.14f,tip,.098f,power,ink,7);
                if (i%2==0) Glint(tip,.21f*(1-progress),power,ink,angle);
            }
        }
    }
}
