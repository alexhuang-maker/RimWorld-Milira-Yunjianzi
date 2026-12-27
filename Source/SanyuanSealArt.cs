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
        private static readonly Material Breaker = Bake("Breaker", Wake,ShaderDatabase.MoteGlow);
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

        // The core comes down first. Split rails frame the machine after the impact.
        private static float Veil(float x,float y)
        {
            float h=(y+1)*.5f;
            float u=Mathf.Abs(x);
            float shaft=.36f*Glow(u/.53f)+.78f*Glow(u/.115f);
            float rails=.82f*Glow((u-.50f-.10f*h)/.039f)+.38f*Glow((u-.72f)/.014f);
            // Leave the lower centre clear at head height, retaining a white-hot foot.
            float centre=.24f+.76f*Mathf.SmoothStep(0,1,(h-.32f)*4f);
            return Mathf.Clamp01(h*33f)*(1-h*h)*(centre*shaft+rails+Glow((h-.046f)/.047f)*Glow(u/.6f));
        }

        private static float Wake(float x,float y)
        {
            float r=R(x,y);
            float a=Mathf.Atan2(x,y);
            float wave=Glow((r-.74f)/.035f)+.44f*Glow((r-.66f)/.114f);
            float crest=Glow((r-.85f)/.014f)*Mathf.Clamp01(2f-9f*Fold(a,9));
            float streak=Glow(Fold(a,18)/.026f)*Glow((r-.76f)/.132f);
            return wave+crest+streak;
        }

        private static void Layer(Material material,Matrix4x4 frame,float angle,Color color,float opacity)
        {
            if (opacity<.006f) return;
            color.a=opacity;
            tint.SetColor("_Color",color);
            Graphics.DrawMesh(MeshPool.plane10,frame*Matrix4x4.Rotate(Quaternion.AngleAxis(angle,Vector3.up)),
                material,0,null,0,tint);
        }

        private static Vector3 Foot(IntVec3 cell)
        {
            var pos=cell.ToVector3Shifted();
            pos.y=AltitudeLayer.Pawn.AltitudeFor()-.045f;
            pos.z-=.34f;
            return pos;
        }

        private static void DialAt(Vector3 p,float size,float angle,float power,float flash)
        {
            var frame=Matrix4x4.TRS(p,Quaternion.identity,new Vector3(size,1,.71f*size));
            Layer(Shadow,frame,0,new Color(.005f,.10f,.145f),power*.83f);
            Layer(Rim,frame,angle,Color.Lerp(Jade,Silver,flash),power);
            Layer(Heart,frame,-angle*1.23f,Silver,power);
            for (int j=0;j<3;j++)
            {
                float a=(angle+120*j)*Mathf.Deg2Rad;
                var socket=frame.MultiplyPoint3x4(new Vector3(.385f*Mathf.Sin(a),0,.385f*Mathf.Cos(a)));
                SanyuanBeamVfx.Starlight(socket,.29f+.28f*flash,angle,power);
            }
        }

        private static void Shaft(Vector3 foot,float height,float width,float strength)
        {
            if (strength<.01f) return;
            foot.y=AltitudeLayer.Pawn.AltitudeFor()+.18f;
            var matrix=Matrix4x4.TRS(foot+Vector3.forward*(height*.5f),Quaternion.identity,
                new Vector3(width,1,height));
            Layer(Light,matrix,0,Jade,strength);
        }

        internal static void Preview(IntVec3 cell)
        {
            DialAt(Foot(cell),1.52f,0,.78f,0);
        }

        internal static void Open(IntVec3 cell,int ticks)
        {
            float t=Mathf.Clamp01(ticks/(float)SanyuanGate.OpenTicks);
            float charge=Mathf.SmoothStep(0,1,t);
            var p=Foot(cell);
            DialAt(p,1.52f+.54f*charge,64f*charge,.87f+.13f*charge,charge*.58f);
            Shaft(p,4.45f,.85f+.65f*charge,charge*.86f);
            p.y=AltitudeLayer.MoteOverhead.AltitudeFor();
            SanyuanBeamVfx.Starlight(p+Vector3.forward*(.11f+3.56f*(1-charge)),.94f,0,charge);
        }

        internal static void Land(IntVec3 cell,float seconds,int count)
        {
            if (seconds>=1.8f) return;
            var p=Foot(cell);
            float flash=Glow(seconds/.105f);
            float energy=Mathf.SmoothStep(1,0,(seconds-.55f)/1.25f);
            float size=count>5 ? 1.77f : 2.02f;
            float angle=64f+seconds*41f+28f*(1-flash);
            DialAt(p,size+.34f*flash,angle,energy,flash);
            if (seconds>=.58f) return;

            // Keep the shock front at the touchdown cell, even during a boosted charge.
            p.y=AltitudeLayer.Pawn.AltitudeFor()+.18f;
            float beat=Mathf.Clamp01(seconds/.43f);
            float radius=.92f+(count>5 ? 2.05f : 3.12f)*(1-(1-beat)*(1-beat));
            var wave=Matrix4x4.TRS(p,Quaternion.identity,new Vector3(radius,1,.62f*radius));
            Layer(Breaker,wave,0,Color.Lerp(Jade,Silver,flash),1-beat*beat);
            float shaft=Mathf.SmoothStep(1,0,seconds/.31f);
            Shaft(p,1.1f+shaft*3.5f,1.59f+.51f*(1-shaft),shaft*(.48f+.37f*flash));
            SanyuanBeamVfx.Starlight(p+Vector3.forward*.14f,1.64f,0,flash);

            for (int j=0;j<7;j++)
            {
                float u=seconds/(.35f+.036f*j);
                if (u>=1) continue;
                float a=(j*137f+cell.x*37+cell.z*13)*Mathf.Deg2Rad;
                float r=.43f+u*(j%2==0 ? .84f : .52f);
                float lift=4f*u*(1-u)*(.24f+.16f*(j%3));
                var spark=p+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r*.58f+lift);
                SanyuanBeamVfx.Starlight(spark,.23f+.12f*(j%2),j*53+u*110f,1-u*u);
            }
        }

        internal static void Mark(Vector3 position,float seconds)
        {
            float opacity=Mathf.SmoothStep(0,1,seconds/.12f)*Mathf.SmoothStep(1,0,
                (seconds-(SanyuanGate.MarkSeconds-.52f))/.52f);
            if (opacity<.01f) return;
            // Use the same six-point jade glint as the three sockets on the instrument.
            float pulse=.5f+.5f*Mathf.Sin(seconds*4.2f);
            float size=Mathf.Clamp(11f/Mathf.Max(1f,UI.CurUICellSize()),.39f,.78f);
            position.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.02f;
            position.z+=.78f+size*.44f+.18f*Glow(seconds/.24f)+.053f*Mathf.Sin(seconds*4.2f);
            SanyuanBeamVfx.Starlight(position,size*(1f+.10f*pulse),seconds*23f,opacity);
        }
    }
}
