using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Project three distant curtains into the visible sky. Only the current
    // map draws, so the mesh and its buffers can be reused across maps.
    [StaticConstructorOnStartup]
    internal static class SpringAuroraSky
    {
        const int Bands=3, Steps=160, Stride=(Steps+1)*2;
        const float Tau=Mathf.PI*2f;
        static readonly Vector3[] points=new Vector3[Bands*Stride];
        static readonly Vector2[] uv=new Vector2[points.Length];
        static readonly MaterialPropertyBlock tint=new MaterialPropertyBlock();
        static readonly Material light=MakeLight();
        static readonly Mesh curtain=MakeMesh();

        static Mesh MakeMesh()
        {
            var mesh=new Mesh { name="YJZ Aurora sky" };
            mesh.MarkDynamic();
            var triangles=new int[6*Steps*Bands];
            int n=0;
            for(int b=0;b<Bands;b++)
            for(int j=0;j<Steps;j++)
            {
                int i=b*Stride+2*j;
                triangles[n++]=i; triangles[n++]=i+1; triangles[n++]=i+2;
                triangles[n++]=i+2; triangles[n++]=i+1; triangles[n++]=i+3;
            }
            mesh.vertices=points;
            mesh.triangles=triangles;
            mesh.bounds=new Bounds(Vector3.zero,new Vector3(2,1,2));
            return mesh;
        }

        // A seamless sheet of vertical rays. The narrow lower lip fades out
        // into taller, more diffuse shafts. No game RNG is used for rendering.
        static Material MakeLight()
        {
            const int width=1024,height=192;
            var texture=new Texture2D(width,height,TextureFormat.RGBA32,true) {
                name="YJZ_AuroraSky", wrapMode=TextureWrapMode.Repeat, filterMode=FilterMode.Trilinear
            };
            var pixels=new Color32[width*height];
            var jade=new Color(.12f,1f,.69f);
            var blue=new Color(.20f,.68f,1f);
            var lilac=new Color(.71f,.42f,1f);
            for(int x=0;x<width;x++)
            {
                float u=Tau*x/width;
                float hue=.5f+.5f*Mathf.Sin(u+.62f*Mathf.Sin(3*u));
                Color baseColor=Color.Lerp(Color.Lerp(jade,blue,hue),lilac,Mathf.SmoothStep(0,1,(hue-.58f)/.42f));
                // Sample on a circle so the irregular filaments join at the texture seam.
                float a=Mathf.Cos(u),b=Mathf.Sin(u);
                float rays=.42f+.42f*Mathf.PerlinNoise(13*a,13*b)+.26f*Mathf.PerlinNoise(43*a,43*b);
                float density=.66f+.26f*Mathf.Cos(3*u+.96f*Mathf.Sin(4*u))+.08f*Mathf.Sin(11*u);
                for(int y=0;y<height;y++)
                {
                    float v=y/(height-1f)-.21f;
                    float lip=Mathf.Exp(-v*v*1200f);
                    float veil=Mathf.Exp(-v*v*(v<0?120f:7.5f/(rays*rays)));
                    var color=Color.Lerp(baseColor,lilac,Mathf.Clamp01(v*1.4f));
                    color=Color.Lerp(color,Color.white,.24f*lip);
                    color.a=density*(.38f*lip+.71f*rays*veil);
                    pixels[y*width+x]=color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return MaterialPool.MatFrom(texture,ShaderDatabase.TransparentPostLight,Color.white);
        }

        internal static float Strength(float sunlight) =>
            Mathf.SmoothStep(.82f,.21f,Mathf.InverseLerp(.05f,.94f,sunlight));

        internal static void Draw(Camera camera,int age,int remaining,float sunlight,Color sky)
        {
            float fade=Mathf.Clamp01(age/180f)*Mathf.Clamp01(remaining/200f);
            if(fade<=0)return;
            Vector3 eye=camera.transform.position;
            float height=2f*camera.orthographicSize, width=height*camera.aspect;
            // Slow parallax, independent of the summoning pool and zoom level.
            float drift=age/480f;
            for(int b=0;b<Bands;b++)
            {
                float phase=b*2.27f+eye.z*(.007f+b*.0015f);
                float flow=drift*(1f-.16f*b);
                float baseline=.26f-b*.287f+.038f*Mathf.Sin(phase+.37f*flow);
                float span=b==1?-.49f:b==0?.58f:.69f;
                float slide=.033f*drift+.31f*b+.045f*Mathf.Sin(phase+.4f*flow);
                for(int j=0;j<=Steps;j++)
                {
                    int i=b*Stride+2*j;
                    float x=1.24f*(j/(float)Steps-.5f);
                    float u=x*camera.aspect*(.93f+.0017f*height)+eye.x*(.0035f+b*.0008f);
                    float swell=u*(4.2f+b*.43f)+phase+flow;
                    float curl=8.8f*u-1.32f*phase-.72f*flow;
                    float fold=Mathf.Sin(curl+1.3f*Mathf.Sin(swell));
                    float z=baseline+.087f*Mathf.Sin(swell)+.034f*fold+.009f*Mathf.Sin(2.1f*curl+flow)
                        +x*(b==1?-.105f:.095f);
                    float depth=.48f-.068f*b+.104f*Mathf.Cos(swell-1.2f)+.065f*fold;
                    float lean=.052f*Mathf.Sin(.7f*swell+.22f*flow)-.03f;
                    float tex=u*span+slide+.024f*fold;
                    points[i]=new Vector3(x-.21f*lean,0,z-.21f*depth);
                    points[i+1]=new Vector3(x+.79f*lean,0,z+.79f*depth);
                    uv[i]=new Vector2(tex,0);
                    uv[i+1]=new Vector2(tex,1);
                }
            }
            curtain.vertices=points;
            curtain.uv=uv;
            var color=Color.Lerp(Color.white,sky,.11f);
            color.a=fade*Strength(sunlight);
            tint.SetColor(ShaderPropertyIDs.Color,color);
            eye.y=Mathf.Min(AltitudeLayer.MoteOverhead.AltitudeFor()+.015f,eye.y-camera.nearClipPlane-.15f);
            Graphics.DrawMesh(curtain,Matrix4x4.TRS(eye,Quaternion.identity,new Vector3(width,1,height)),light,0,null,0,tint);
        }
    }
}