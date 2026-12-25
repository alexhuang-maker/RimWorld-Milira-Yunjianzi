using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // The three sockets mirror the jade bearings of the worn instrument.
    // Bake the engravings once; each seal reuses the same meshes and materials.
    [StaticConstructorOnStartup]
    internal static class SanyuanSealArt
    {
        private static readonly MaterialPropertyBlock tint = new MaterialPropertyBlock();
        private static readonly Material Shadow = Bake("Ink", Ink,ShaderDatabase.TransparentPostLight);
        private static readonly Material Rim = Bake("Dial", Dial,ShaderDatabase.MoteGlow);
        private static readonly Material Heart = Bake("Heart", Triad,ShaderDatabase.MoteGlow);
        private static readonly Material Light = Bake("Light", Veil,ShaderDatabase.MoteGlow);
        private static readonly Color Jade = new Color(.07f,1f,.88f);
        private static readonly Color Silver = new Color(.76f,1f,1f);

        private static Material Bake(string name,System.Func<float,float,float> sample,Shader shader)
        {
            const int n=192;
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,true) {
                name="YJZ_SanyuanSeal"+name, wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Trilinear
            };
            var pixels=new Color32[n*n];
            for (int y=0;y<n;y++)
            for (int x=0;x<n;x++)
                pixels[y*n+x]=new Color(1,1,1,Mathf.Clamp01(sample((2*x+1f)/n-1f,(2*y+1f)/n-1f)));
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return MaterialPool.MatFrom(tex,shader,Color.white);
        }

        private static float Glow(float x) => Mathf.Exp(-x*x);
        private static float R(float x,float y) => Mathf.Sqrt(x*x+y*y);
        private static float Band(float d) => Glow(d/.014f)+.27f*Glow(d/.053f);
        private static float Fold(float a,int count) =>
            Mathf.Abs(Mathf.Repeat(a+Mathf.PI/count,2*Mathf.PI/count)-Mathf.PI/count);

        private static float Ink(float x,float y) => Mathf.Clamp01((.98f-R(x,y))*6f);
        private static float Dial(float x,float y)
        {
            float r=R(x,y);
            float a=Mathf.Atan2(x,y);
            float sector=Fold(a,3);
            float rim=Band(r-.795f)+.63f*Band(r-.617f);
            float diamond=Mathf.Abs(r-.764f)+1.45f*sector;
            float points=Band(diamond-.156f)+Glow(diamond/.076f);
            // Broken concentric arcs, short scale marks and three inset jewels.
            float ticks=Glow(Fold(a,36)/.019f)*Glow((r-.705f)/.057f);
            float outer=Fold(a,12)>.055f ? .74f*Band(r-.88f) : 0;
            return sector < .14f ? points+.32f*rim : rim+ticks+outer;
        }

        private static float Triad(float x,float y)
        {
            float r=R(x,y);
            float a=Fold(Mathf.Atan2(x,y),3);
            float u=r*Mathf.Sin(a),v=r*Mathf.Cos(a);
            float point=R(u,v-.48f);
            float gem=Band(point-.084f)+Glow(point/.042f);
            float arc=R(.73f-u,.426f-v)-.715f;
            float leaf=R(.28f-u,.32f-v)-.291f;
            float stars=Glow(r/.105f)+.9f*Glow((u+.15f*Mathf.Abs(v))/.039f);
            return (r>.60f ? 0 : gem + stars + (point>.09f && r<.47f ?
                .9f*Band(arc)+.7f*Band(leaf)+.48f*Band(r-.36f) : 0));
        }

        private static float Veil(float x,float y)
        {
            float h=(y+1)*.5f;
            float u=Mathf.Abs(x);
            float soft=.47f*Glow(u/.56f)+.72f*Glow(u/.11f);
            float threads=Glow((u-.55f-.12f*h)/.027f)+.35f*Glow((u-.76f)/.053f);
            return Mathf.Clamp01(h*15f)*(1-h)*(soft+threads+.76f*Glow((h-.12f)/.09f)*Glow(u/.68f));
        }

        private static void Layer(Material material,Matrix4x4 frame,float angle,Color color,float opacity)
        {
            if (opacity<.006f) return;
            color.a=opacity;
            tint.SetColor("_Color",color);
            Graphics.DrawMesh(MeshPool.plane10,frame*Matrix4x4.Rotate(Quaternion.AngleAxis(angle,Vector3.up)),
                material,0,null,0,tint);
        }

        internal static void Draw(IntVec3 cell,int age)
        {
            if (age<0 || age>=SanyuanGate.Life) return;
            int t=age-SanyuanGate.OpenTicks;
            float open=Mathf.SmoothStep(0,1,age/8f);
            float fade=Mathf.SmoothStep(1,0,(t-8f)/36f);
            float flash=Glow(t/4.5f);
            float angle=age*2.4f+((cell.x*13+cell.z*7)%13-6)*3f;
            float diameter=(.32f+1.00f*open+.12f*flash)*(.83f+.17f*fade);
            var pos=cell.ToVector3Shifted();
            pos.y=AltitudeLayer.Pawn.AltitudeFor()-.045f;
            pos.z-=.38f;
            var frame=Matrix4x4.TRS(pos,Quaternion.identity,new Vector3(diameter,1,.72f*diameter));
            float power=fade*(.35f+.65f*open);
            Layer(Shadow,frame,0,new Color(.005f,.115f,.16f),.77f*power);
            Layer(Rim,frame,angle,Color.Lerp(Jade,Silver,flash),power);
            Layer(Heart,frame,-angle*1.23f,Silver,power*Mathf.Clamp01((age-2)/5f));
            for (int j=0;j<3;j++)
            {
                float a=(angle+120*j)*Mathf.Deg2Rad;
                var socket=frame.MultiplyPoint3x4(new Vector3(.385f*Mathf.Sin(a),0,.385f*Mathf.Cos(a)));
                SanyuanBeamVfx.Starlight(socket,.18f+.14f*flash,angle,.9f*power);
            }

            // A short shaft of light rises from the seal, then clears the face and weapon.
            pos.y=AltitudeLayer.Pawn.AltitudeFor()+.18f;
            float rise=Mathf.SmoothStep(0,1,(t+6f)/7f);
            float veil=rise*Mathf.SmoothStep(1,0,t/13f);
            if (veil>.006f)
            {
                float height=1.77f*rise;
                var column=Matrix4x4.TRS(pos+Vector3.forward*(height*.40f),Quaternion.identity,
                    new Vector3(1.29f,1,height));
                Layer(Light,column,0,Color.Lerp(Jade,Silver,flash*.6f),veil*.66f);
                SanyuanBeamVfx.Starlight(pos+Vector3.forward*.23f,.86f,0,flash*.83f);
            }
            for (int j=0;j<5;j++)
            {
                float u=(t+1-j*1.5f)/(21f+2*j);
                if (u<=0 || u>=1) continue;
                float a=(j*137f+angle*.41f)*Mathf.Deg2Rad;
                var spark=pos+new Vector3(Mathf.Cos(a)*.42f,0,Mathf.Sin(a)*.19f+u*(.89f+.12f*j));
                SanyuanBeamVfx.Starlight(spark,.13f+.07f*(j%2),j*53+age*2,Mathf.Sin(u*Mathf.PI));
            }
        }
    }
}