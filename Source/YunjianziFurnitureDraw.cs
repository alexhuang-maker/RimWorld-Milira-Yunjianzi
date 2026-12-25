using RimWorld;
using UnityEngine;
using Verse;
using static Yunjianzi.SpringView.Art;

namespace Yunjianzi
{
    // The artwork is anchored at the bottom of a three-cell site. Pass the
    // same point to the body, the orb and both streams, while the gate is spawned.
    public sealed class Building_CelestialDaoGate : Building
    {
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            drawLoc.z += 1f;
            base.DrawAt(drawLoc, flip);
        }
    }

    public sealed partial class CompJadeSpring : ThingComp
    {
        public override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if (!parent.Spawned) return;
            var power = parent.TryGetComp<CompPowerTrader>();
            bool on = power != null && power.PowerOn && power.PowerOutput > .01f;
            bool gate = IsGate;
            var data = gate ? YunjianziOptionalBuildingDefs.CelestialDaoGate.graphicData : parent.def.graphicData;
            var spring = new SpringView(drawLoc + data.drawOffset, gate ? 768 : 512, data.drawSize.x,
                GenTicks.TicksGame + (parent.thingIDNumber & 1023) * 37, on);
            if (gate) spring.Gate();
            else spring.Pool();
        }
    }

    // The particle paths use the original sheet's pixel coordinates. Everything
    // is evaluated from game time, so pause, off-screen culling and saves are
    // independent of frame rate and never require a list of living particles.
    internal readonly partial struct SpringView
    {
        private const string Folder = "Yunjianzi/Buildings/Flow/";
        private const float Tau = Mathf.PI * 2;
        [StaticConstructorOnStartup]
        internal static class Art
        {
            internal static readonly Material WaterPearl = MaterialPool.MatFrom(Folder + "Pearl", ShaderDatabase.Cutout);
            internal static readonly Material StarPearl = MaterialPool.MatFrom(Folder + "CelestialPearl", ShaderDatabase.Cutout);
            internal static readonly Material CurrentSheet = StreamBrush();
            internal static readonly Mesh[] Scroll = StreamFrames();
            internal static readonly Material Soft = Brush(0);
            internal static readonly Material Bead = Brush(1);
            internal static readonly Material Ripple = Brush(2);
            internal static readonly Material StarGlint = Brush(3);
            internal static readonly Material Edge = MaterialPool.MatFrom(BaseContent.WhiteTex, ShaderDatabase.TransparentPostLight, Color.white);
            internal static readonly Mesh SemiOrbit = OrbitMesh();
            internal static readonly MaterialPropertyBlock Ink = new MaterialPropertyBlock();
            internal static readonly Color Foam = new Color(.88f,1f,1f);
            internal static readonly Color Aqua = new Color(.24f,1f,.95f);
            internal static readonly Color Gold = new Color(1f,.86f,.43f);
            internal static readonly Color Shade = new Color(.02f,.19f,.23f);
        }

        private readonly Vector3 center;
        private readonly float unit, half;
        private readonly int tick;
        private readonly bool active;

        internal SpringView(Vector3 center, int sheet, float size, int tick, bool active)
        {
            this.center = center;
            unit = size / sheet;
            half = sheet * .5f;
            this.tick = tick;
            this.active = active;
        }

        // A repeating hand-shaped sheet of turquoise and foam travels down
        // the fall. Two copies in the texture keep UVs inside [0,1] even on
        // backends that clamp the sampler. Only a small UV mesh changes.
        private static Material StreamBrush()
        {
            const int width = 64, height = 192;
            var tex = new Texture2D(width, height*2, TextureFormat.RGBA32, true)
                { name = "YJZ_SpringCurrent", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width*height*2];
            var deep = new Color(.015f,.55f,.66f);
            var clear = new Color(.04f,.92f,.91f);
            for (int i=0; i<width*height; i++)
            {
                float x = (i%width+.5f)/width;
                float t = (i/width+.5f)*Tau/height;
                float warp = x + .035f*Mathf.Sin(t*2+12*x)+.021f*Mathf.Sin(t*3-9*x);
                float swell = Mathf.Sin(t*2+warp*13) + .5f*Mathf.Sin(t*5-warp*21);
                float gleam = Mathf.Pow(.5f+.5f*Mathf.Cos(23*warp+Mathf.Sin(t)),7);
                float crest = Mathf.Pow(.5f+.5f*Mathf.Cos(t*3+3.6f*Mathf.Sin(warp*9+t)),10);
                var c = Color.Lerp(deep,clear,.48f+.41f*swell);
                c = Color.Lerp(c,new Color(.9f,1f,1f),gleam*.8f+crest*.58f);
                c.a = Mathf.SmoothStep(0,1,Mathf.Min(x,1-x)*9);
                pixels[i] = pixels[i+width*height] = c;
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return MaterialPool.MatFrom(tex,ShaderDatabase.TransparentPostLight,Color.white);
        }

        private static Mesh[] StreamFrames()
        {
            var frames = new Mesh[48];
            var corners = MeshPool.plane10.vertices;
            var uv = MeshPool.plane10.uv;
            var indices = MeshPool.plane10.triangles;
            var next = new Vector2[uv.Length];
            for (int frame=0; frame<frames.Length; frame++)
            {
                for (int i=0; i<uv.Length; i++)
                    next[i] = new Vector2(uv[i].x, (uv[i].y + frame/(float)frames.Length)*.5f);
                frames[frame] = new Mesh { name="YJZ_Stream"+frame, vertices=corners, uv=next, triangles=indices };
                frames[frame].RecalculateBounds();
            }
            return frames;
        }

        private static Material Brush(int kind)
        {
            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true)
                { name = "YJZ_SpringBrush" + kind, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[n*n];
            for (int i=0; i<pixels.Length; i++)
            {
                float x = Mathf.Abs((i % n + .5f) * 2 / n - 1);
                float y = Mathf.Abs((i / n + .5f) * 2 / n - 1);
                float r = Mathf.Sqrt(x*x + y*y);
                float a;
                if (kind == 0) a = Mathf.Pow(Mathf.Max(0, 1 - r*r), 3);
                else if (kind == 1) a = Mathf.Clamp01((.95f-r)*5);
                else if (kind == 2) a = Mathf.Clamp01(1 - Mathf.Abs(r-.85f)*14) * (.4f+.6f*y);
                else a = Mathf.Clamp01((1-Mathf.Sqrt(x)-Mathf.Sqrt(y))*4);
                pixels[i] = new Color(1,1,1,a);
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return MaterialPool.MatFrom(tex, ShaderDatabase.TransparentPostLight, Color.white);
        }

        // One half of a fine elliptical band. Draw the far half below the
        // pearl and the near half over it so each satellite can pass behind it.
        private static Mesh OrbitMesh()
        {
            const int n = 48;
            var pos = new Vector3[(n+1)*2];
            var uv = new Vector2[pos.Length];
            var tris = new int[n*6];
            for (int i=0; i<=n; i++)
            {
                float a = i * Mathf.PI / n;
                var p = new Vector3(118 * Mathf.Cos(a), 0, 30 * Mathf.Sin(a));
                var normal = new Vector3(30 * Mathf.Cos(a), 0, 118 * Mathf.Sin(a)).normalized;
                pos[2*i] = p - normal;
                pos[2*i+1] = p + normal;
                if (i == n) continue;
                int k = 6*i, j = 2*i;
                tris[k]=j; tris[k+1]=j+2; tris[k+2]=j+1;
                tris[k+3]=j+1; tris[k+4]=j+2; tris[k+5]=j+3;
            }
            var mesh = new Mesh { name = "YJZ_StarOrbit", vertices=pos, uv=uv, triangles=tris };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Paint(Material mat, float x, float y, float w, float h, Color color,
            float alpha=1f, float level=1, float angle=0, Mesh mesh=null)
        {
            if (alpha <= .003f) return;
            Vector3 at = center + new Vector3((x-half)*unit, .004f*level, (half-y)*unit);
            color.a = Mathf.Clamp01(alpha);
            Ink.SetColor(ShaderPropertyIDs.Color, color);
            var matrix = Matrix4x4.TRS(at, Quaternion.AngleAxis(angle, Vector3.up), new Vector3(w*unit, 1, h*unit));
            Graphics.DrawMesh(mesh ?? MeshPool.plane10, matrix, mat, 0, null, 0, Ink);
        }

        private float Phase(int period, float offset=0) => Mathf.Repeat((tick % period) / (float)period + offset, 1f);

        private void Cascade(float x, float top, float end, float width, float offset)
        {
            // Accelerating filaments break up before reaching the foam line.
            float distance = end-top;
            int frame = (int)(Phase(42,offset)*Scroll.Length);
            Paint(CurrentSheet, x, (top+end)*.5f, width, distance, Color.white, .89f, 1, 0, Scroll[frame]);
            for (int i=0; i<6; i++)
            {
                float t = Phase(32+i%3*6, i*.383f+offset);
                float centerX = x + width * (((i*3)%8-3.5f)*.108f + Mathf.Sin(Tau*t+i)*.026f);
                float y = top + distance * (.42f*t+.58f*t*t);
                float envelope = Mathf.Sin(t*Mathf.PI);
                Paint(Bead,centerX,y, width*(i%3==1 ? .17f : .107f), distance*(.16f+.26f*t)*envelope,
                    i%3==1?Aqua:Foam, .88f*envelope, 2);
            }
            Paint(Soft,x,end,width*2,width*1.14f,Foam,.47f+.2f*Mathf.Sin(Phase(29,offset)*Tau),2);
            for (int i=0; i<2; i++)
            {
                float t=Phase(57,offset+.5f*i);
                float d=width*(1.22f+1.82f*t);
                Paint(Ripple,x,end+t*7,d,d*.47f,Foam,(1-t)*.94f,3);
            }
            for (int i=0; i<6; i++)
            {
                float t=Phase(24+i*2,i*.372f+offset);
                float dx=(i%2==0 ? 1:-1)*width*(.16f+.84f*t);
                float dy=width*((.37f+i*.055f)*4*t*(1-t)-t*.15f);
                Paint(Bead,x+dx,end-dy,5,7,Foam,Mathf.Sin(Mathf.PI*t),3);
            }
        }

        private void Hover(float x,float foot,float y,float size,Material mat,float lift)
        {
            Paint(Soft,x,foot,size*(1.1f+.28f*lift),size*.51f,Shade,.72f-.35f*lift);
            if(active)
            {
                Paint(Soft,x,foot,size*.83f,size*.42f,Aqua,.43f+.18f*lift,2);
                float t=Phase(119);
                Paint(Ripple,x,foot,size*(.23f+.55f*t),size*(.15f+.36f*t),Foam,Mathf.Sin(Mathf.PI*t)*.75f,3);
                for (int i=0;i<5;i++)
                {
                    float f=Phase(90+7*i,i*.23f);
                    float cx=x+Mathf.Sin(Tau*f+i*2.1f)*size*(.21f+.37f*f);
                    Paint(Bead,cx,foot-f*(foot-y),4,6,Foam,.9f*Mathf.Sin(Mathf.PI*f),3);
                }
            }
            Paint(mat,x,y,size,size,Color.white,1,6);
        }

        private void Eddy(float x, float y, float width, float phase)
        {
            for (int i=0;i<3;i++)
            {
                float t = Phase(97, phase+i/3f);
                float s = Mathf.Sin(t*Mathf.PI);
                Paint(Bead,x+width*.32f*Mathf.Sin(7*t+phase*Tau),y+66*t,width*.9f*s,3,
                    Foam,s*.78f,2,15*Mathf.Sin(t*Tau));
            }
        }

        internal void Pool()
        {
            if (active)
            {
                Cascade(289,143,215,34,0);
                Eddy(158,282,20,0);
                Eddy(355,312,19,.58f);
            }
            float up = active ? .5f-.5f*Mathf.Cos(Tau*Phase(244)) : 0;
            float y = active ? 271-35*up : 296;
            Hover(259,311,y,98,WaterPearl,up);
            if (active)
                Paint(StarGlint,242,y-30,16,23,Foam,Mathf.Pow(Mathf.Sin(Phase(154)*Mathf.PI),10),7);
        }

        internal void Gate()
        {
            const float x=377;
            float up = active ? .5f-.5f*Mathf.Cos(Tau*Phase(318)) : 0;
            float y = active ? 358-51*up : 416;
            if (active)
            {
                Cascade(166,393,509,22,.1f);
                Cascade(585,393,509,22,.71f);
                Eddy(189,512,31,.18f);
                Eddy(563,512,31,.63f);
                float tilt=13*Mathf.Sin(Phase(541)*Tau);
                Paint(Edge,x,y,1,1,Gold,.74f,4,tilt,SemiOrbit);
                Paint(Edge,x,y,1,1,Gold,.96f,7,tilt+180,SemiOrbit);
                float rad=tilt*Mathf.Deg2Rad;
                for (int i=0;i<3;i++)
                {
                    float a=Phase(246,i/3f)*Tau;
                    float u=118*Mathf.Cos(a), v=30*Mathf.Sin(a);
                    float sx=x+u*Mathf.Cos(rad)+v*Mathf.Sin(rad);
                    float sy=y+u*Mathf.Sin(rad)-v*Mathf.Cos(rad);
                    float layer=v>0?5:8;
                    Paint(Soft,sx,sy,32,32,Gold,.68f,layer);
                    Paint(StarGlint,sx,sy,16,23,Foam,1,layer+.2f);
                }
                float shine=Mathf.Pow(Mathf.Sin(Phase(160)*Mathf.PI),6);
                Paint(Soft,x,y-14,55,55,Gold,.48f*shine,8);
                Paint(StarGlint,x,y-14,47,52,Foam,shine,9);
            }
            Hover(x,486,y,159,StarPearl,up);
        }
    }
}
