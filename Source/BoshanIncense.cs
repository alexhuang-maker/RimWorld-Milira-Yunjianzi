using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Render-only. No ticker, fuel, light source, gas, RNG or saved state.
    public sealed class CompBoshanIncense : ThingComp
    {
        public override void PostDraw()
        {
            if (!parent.Spawned || parent.Map != Find.CurrentMap || parent.Position.Fogged(parent.Map)) return;
            var origin = parent.DrawPos;
            origin.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            // Highest peak, measured from the common floor anchor of the four sprites.
            origin.z += .518f;
            if (parent.Rotation == Rot4.West) origin.x -= .016f;
            if (parent.Rotation == Rot4.South) origin.x += .013f;
            BoshanMist.Draw(origin, GenTicks.TicksGame, parent.thingIDNumber);
        }
    }

    [StaticConstructorOnStartup]
    internal static class BoshanMist
    {
        // Shared immutable phases. Two wisps, one draw call per visible burner.
        const int Frames = 96, Segments = 22;
        const float Tau = 2f * Mathf.PI;
        static readonly Mesh[] shapes = new Mesh[Frames];
        static readonly Material smoke = MakeMaterial();

        static Material MakeMaterial()
        {
            const int n = 48;
            var tex = new Texture2D(n,n,TextureFormat.RGBA32,false) {
                name="YJZ Boshan mist",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp };
            var pixels = new Color[n*n];
            for (int i=0;i<pixels.Length;i++)
            {
                float x = (i%n - 23.5f)/23.5f;
                float a = (i/n)/47f * (.32f*Mathf.Exp(-10*x*x) + .16f*Mathf.Exp(-4*x*x));
                pixels[i] = new Color(.94f,.92f,.84f,a);
            }
            tex.SetPixels(pixels);
            tex.Apply(false,true);
            return MaterialPool.MatFrom(tex,ShaderDatabase.Transparent,Color.white);
        }

        static Mesh Curl(int frame)
        {
            var vertices = new Vector3[4*(Segments+1)];
            var uv = new Vector2[vertices.Length];
            var faces = new int[12*Segments];
            int v=0,f=0;
            for (int j=0;j<2;j++)
            {
                float phase = Tau*frame/Frames + j*2.15f;
                for (int i=0;i<=Segments;i++)
                {
                    float t = (float)i/Segments;
                    float bend = Mathf.Sin(9.7f*t - phase);
                    float x = t*(.13f*bend + .061f*Mathf.Sin(phase*2f-4f*t));
                    float y = t*(j==0?.62f:.51f);
                    float width = .029f+.098f*t;
                    float density = Mathf.Sin(Mathf.PI*Mathf.Pow(t,.63f)) * (j==0?1f:.56f);
                    vertices[v] = new Vector3(x-width,0,y);
                    vertices[v+1] = new Vector3(x+width,0,y);
                    uv[v] = new Vector2(0,density);
                    uv[v+1] = new Vector2(1,density);
                    if (i>0)
                    {
                        faces[f++]=v-2; faces[f++]=v; faces[f++]=v-1;
                        faces[f++]=v-1; faces[f++]=v; faces[f++]=v+1;
                    }
                    v+=2;
                }
            }
            return new Mesh { name="YJZ Boshan wisp", vertices=vertices, uv=uv, triangles=faces };
        }

        internal static void Draw(Vector3 origin,int tick,int id)
        {
            int frame = (int)(((uint)tick/3u + (uint)id*37u)%Frames);
            Graphics.DrawMesh(shapes[frame] ??= Curl(frame),
                Matrix4x4.TRS(origin,Quaternion.identity,Vector3.one),smoke,0);
        }
    }
}
