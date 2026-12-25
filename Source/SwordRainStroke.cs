using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // One shared pose for the gathering blades, the held edge and its release.
    // Progress is the saved flight clock, independent of render frame rate.
    internal static class SwordRainStroke
    {
        internal const int ReleaseTicks = 9;
        internal const float Gathered = .43f;
        internal const float Swing = .76f;
        internal const float Grip = .372f; // grip below the star on the winged sword
        internal static float Ease(float a,float b,float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

        internal static float Fold(float t,int index,int count)
        {
            float rank = (index / 2) / (float)Mathf.Max(1,(count-1)/2);
            return Ease(.13f + .10f*rank, Gathered - .10f*(1-rank), t);
        }

        static float Side(Vector3 direction) => Mathf.Abs(direction.x) > .02f
            ? Mathf.Sign(direction.x) : direction.z > 0 ? -1f : 1f;

        static float Chop(float t)
        {
            float u = Mathf.InverseLerp(Swing,1f,t);
            return u*u*(2f-u);
        }

        internal static Vector3 Hand(Vector3 root,Vector3 direction,float t)
        {
            float lift = Ease(.14f,.46f,t);
            float cut = Chop(t);
            float reach = Mathf.Sin(cut*Mathf.PI);
            return root + new Vector3(Side(direction)*(.19f + .07f*lift + .11f*reach + .045f*cut),
                0, -.12f + .10f*lift - .14f*cut + .06f*reach);
        }

        internal static float Angle(Vector3 direction,float t)
        {
            // Draw back over the shoulder, then accelerate through the forward arc.
            // A slight cant keeps north/south cuts readable from the overhead camera.
            float raised = -83f + 48f*Ease(.20f,.56f,t) - 23f*Ease(.56f,Swing,t);
            float low = 111f - 21f*direction.z;
            return Side(direction)*Mathf.Lerp(raised,low,Chop(t));
        }

        internal static float Length(int count,float t) =>
            (4.65f + .5f*Mathf.Sqrt(Mathf.Max(0,count))) * Ease(.21f,.46f,t);
    }

    public static partial class BossVfx
    {
        // One mesh per visible stroke. DrawMesh queues the mesh until the
        // camera renders, so simultaneous jumps cannot reuse a writable one.
        const int StrokeSegments = 80;
        static readonly System.Collections.Generic.List<Mesh> strokeMeshes = new System.Collections.Generic.List<Mesh>();
        static readonly Vector3[] strokePoints = new Vector3[(StrokeSegments+1)*2];
        static int strokeFrame = -1, usedStrokes;
        static readonly Material cleaveLight = BladeLight(true);
        static readonly Material bladeHalo = BladeLight(false);
        static readonly Material bladeSpark = MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.MoteGlow,Color.white);

        static Material BladeLight(bool arc)
        {
            const int w = 128, h = 96;
            var texture = new Texture2D(w,h,TextureFormat.RGBA32,false)
            {
                name = arc ? "YJZ_HeavenlyCleave" : "YJZ_SwordSpiritHalo",
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[w*h];
            static float Soft(float d) => Mathf.Exp(-d*d);
            for (int j=0;j<h;j++)
            for (int i=0;i<w;i++)
            {
                float u=i/(w-1f), v=j/(h-1f);
                float ridge = v-.805f;
                float edge = Soft(ridge*43f);
                Color c = Color.Lerp(new Color(.015f,.72f,1f),SwordPalette.Core,edge);
                if (arc)
                {
                    float side = Soft((v-.58f-.12f*u)*88f) + .72f*Soft((v-.41f+.13f*u)*73f);
                    float light = .82f*edge + .62f*Soft(ridge*10f) + .29f*Soft(ridge*3.7f) + .66f*side;
                    float falloff = 1f-SwordRainStroke.Ease(.85f,1f,v);
                    c.a = Mathf.Clamp01(light*Mathf.Pow(Mathf.Max(0f,Mathf.Sin(u*Mathf.PI)),.46f)*(.24f+1.23f*u))*falloff;
                }
                else
                {
                    c = SwordPalette.Edge;
                    c.a = Soft((u-.5f)*6f)*Mathf.Sin(v*Mathf.PI);
                }
                pixels[j*w+i] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            return MaterialPool.MatFrom(texture,ShaderDatabase.MoteGlow,Color.white);
        }

        static Mesh StrokeMesh(bool left)
        {
            if(strokeFrame!=Time.frameCount) { strokeFrame=Time.frameCount; usedStrokes=0; }
            int index=2*usedStrokes++ + (left ? 1 : 0);
            while(strokeMeshes.Count<=index)
            {
                bool reverse=strokeMeshes.Count%2!=0;
                var uv=new Vector2[strokePoints.Length];
                var triangles=new int[6*StrokeSegments];
                for(int i=0;i<=StrokeSegments;i++)
                {
                    int v=i*2;
                    uv[v]=new Vector2(i/(float)StrokeSegments,0);
                    uv[v+1]=new Vector2(i/(float)StrokeSegments,1);
                    if(i==StrokeSegments)break;
                    int k=i*6;
                    triangles[k]=v;triangles[k+1]=reverse?v+2:v+1;triangles[k+2]=reverse?v+1:v+2;
                    triangles[k+3]=v+2;triangles[k+4]=reverse?v+3:v+1;triangles[k+5]=reverse?v+1:v+3;
                }
                var mesh=new Mesh { name="YJZ_GreatSwordPath" };
                mesh.MarkDynamic();
                mesh.vertices=strokePoints; mesh.uv=uv; mesh.triangles=triangles;
                strokeMeshes.Add(mesh);
            }
            return strokeMeshes[index];
        }

        static void DrawCleave(Vector3 root,Vector3 direction,Vector3 travel,float t,float reach,float alpha)
        {
            float start=Mathf.Max(SwordRainStroke.Swing,t-.143f);
            float end=Mathf.Min(t,1f);
            if(end<=start)return;
            float current=SwordRainMotion.Progress(end);
            float height=YJZDefOf.YJZ_PawnFlyer_SwordRain.pawnFlyer.heightFactor;
            float power=alpha*Mathf.Clamp01((end-start)*12);
            // Recover the actual tip path, including the flyer's vertical drop.
            // A circle around the current hand would sink with the falling pawn.
            for(int i=0;i<=StrokeSegments;i++)
            {
                float u=i/(float)StrokeSegments;
                float time=Mathf.Lerp(start,end,u);
                float past=SwordRainMotion.Progress(time);
                var at=root + travel*(past-current) +
                    Vector3.forward*(height*(SwordRainMotion.Height(past)-SwordRainMotion.Height(current)));
                var grip=SwordRainStroke.Hand(at,direction,time).WithY(Over+.015f);
                var axis=Quaternion.AngleAxis(SwordRainStroke.Angle(direction,time),Vector3.up)*Vector3.forward;
                float width=(.026f + .53f*Mathf.Sin(u*2.98f))*reach*power;
                var point=grip + axis*reach;
                strokePoints[2*i]=point-axis*(.805f*width);
                strokePoints[2*i+1]=point+axis*(.195f*width);
                if(i%17==8)
                {
                    float glint=power*(.07f+.045f*Mathf.Sin(i+40f*t));
                    MeshAt(Glint,point,Vector3.one*glint,i*33,Fade(SwordPalette.Core,power*u),bladeSpark);
                }
            }
            var mesh=StrokeMesh(SwordRainStroke.Angle(direction,1f)<0);
            mesh.vertices=strokePoints;
            mesh.RecalculateBounds();
            MeshAt(mesh,Vector3.zero,Vector3.one,0,Fade(Color.white,power),cleaveLight);
        }

        // A short seam opens under the blade. Shards jump out of it and
        // settle back on the ground. This is visual only, with no terrain edits.
        internal static void DrawBladeContact(Vector3 root, Vector3 travel, int count, int age)
        {
            const int lifetime = 18;
            if (age >= lifetime) return;
            var direction = travel.sqrMagnitude>.001f ? travel.normalized : Vector3.forward;
            float yaw = SwordRainStroke.Angle(direction,1f);
            var rotation = Quaternion.AngleAxis(yaw,Vector3.up);
            var axis = rotation*Vector3.forward;
            var side = rotation*Vector3.right;
            var grip = SwordRainStroke.Hand(root,direction,1f).WithY(Ground+.014f);
            float reach = SwordRainStroke.Length(count,1f)*.855f;
            float fade = 1f-SwordRainStroke.Ease(2,lifetime,age);
            var spot = grip + axis*(reach*.56f);
            MeshAt(MeshPool.plane10,spot,new Vector3(.85f*fade,1,reach),yaw,
                Fade(SwordPalette.Edge,.82f*fade),bladeHalo);
            var tip = grip+axis*reach;
            MeshAt(Glint,tip.WithY(Over+.016f),new Vector3(.84f,1,1.25f)*fade,
                yaw+18,Fade(SwordPalette.Core,fade),bladeSpark);
            for(int i=0;i<12;i++)
            {
                float t = Mathf.Clamp01(age/(float)(12+i%7));
                float sign = (i&1)==0 ? 1f : -1f;
                float rise = 4f*t*(1f-t);
                var at = grip + axis*(reach*(.17f+.071f*i) + t*t*.36f);
                var p = at + side*(sign*t*(.31f+.24f*(i%4)));
                p.z += rise*(.32f+.18f*(i%5));
                float s = fade*(1f-t);
                MeshAt(Glint,p.WithY(Over+.018f),new Vector3(.075f,1,.33f)*s,
                    yaw+sign*(55f+110f*t),Fade(i%3==0 ? SwordPalette.Core : SwordPalette.Edge,s),bladeSpark);
            }
        }

        internal static void DrawGreatSword(Vector3 root,Vector3 travel,int count,float t)
        {
            travel.y=0f;
            Vector3 direction=travel.sqrMagnitude>.001f ? travel.normalized : Vector3.forward;
            float length = SwordRainStroke.Length(count,t);
            float alpha = 1f - SwordRainStroke.Ease(1.015f,1.091f,t);
            if (alpha<=0 || t<.14f) return;
            float yaw = SwordRainStroke.Angle(direction,t);
            bool behind = yaw*SwordRainStroke.Angle(direction,1f)<0 && Mathf.Abs(yaw)>12f;
            var hand = SwordRainStroke.Hand(root,direction,t).WithY(behind ? root.y-.085f : Over+.019f);
            var rotation = Quaternion.AngleAxis(yaw,Vector3.up);
            var along = rotation*Vector3.forward;
            var tip = hand + along*(length*.855f);
            float spark = SwordRainStroke.Ease(.14f,.29f,t)*(1-SwordRainStroke.Ease(.43f,.53f,t));
            if (spark>0)
                Stamp(Glint,hand,.46f*spark,t*360f,Fade(SwordPalette.Core,spark));
            if (length < .02f) return;
            if (t>SwordRainStroke.Swing)
                DrawCleave(root,direction,travel,t,length*.855f,alpha);
            MeshAt(MeshPool.plane10,hand+along*length*.465f,new Vector3(.38f*length,1,length),
                yaw,Fade(SwordPalette.Edge,.61f*alpha),bladeHalo);
            var center = hand + along*(length*SwordRainStroke.Grip);
            CloudSwordSpirit.Draw(Matrix4x4.TRS(center.WithY(hand.y+.006f),rotation,
                new Vector3(length,1f,length)),0,1f,alpha);
            MeshAt(Glint,tip.WithY(hand.y+.01f),Vector3.one*(.18f+.22f*spark),yaw,
                Fade(SwordPalette.Core,alpha),bladeSpark);
            MeshAt(Glint,(hand+along*(length*.078f)).WithY(hand.y+.01f),Vector3.one*(.21f+.22f*spark),
                45f+90f*t,Fade(SwordPalette.Core,alpha),bladeSpark);
        }
    }
}