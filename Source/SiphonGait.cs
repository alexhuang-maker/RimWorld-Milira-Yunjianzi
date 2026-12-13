using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Motion is cosmetic, computed from interpolated map displacement. A planted
    // foot stays at a world position until its tripod starts the next swing.
    internal sealed class SiphonGait
    {
        readonly Vector3[] toes = new Vector3[6];
        readonly Vector3[] origins = new Vector3[6];
        Vector3 previous;
        int lastTick = -1000, group;
        float distance;
        Rot4 facing = Rot4.Invalid;
        const float Step = .64f;

        static Vector3 Rest(int i,bool side)
        {
            int row=i%3-1, sign=i<3?-1:1;
            if(side) return new Vector3(row*1.64f+sign*.19f,0,sign*.23f-1.58f+.19f*row*row);
            return new Vector3(sign*(2.12f-.36f*row*row),0,row*.68f-1.13f);
        }

        internal void Draw(Pawn pawn)
        {
            int now=Find.TickManager.TicksGame;
            Vector3 pos=pawn.DrawPos;
            pos.y=0;
            bool side=pawn.Rotation.IsHorizontal;
            Vector3 move=pos-previous;
            float travel=move.magnitude;
            bool reset=now-lastTick>14 || travel>1.1f || facing.IsHorizontal!=side;
            if(reset)
            {
                distance=0;
                for(int i=0;i<6;i++)origins[i]=toes[i]=pos+Rest(i,side);
            }
            else if(travel>.0002f && pawn.pather.Moving)
            {
                distance+=travel;
                if(distance>=Step)
                {
                    distance-=Step;
                    group=1-group;
                    for(int i=0;i<6;i++)origins[i]=toes[i];
                }
                float t=Mathf.Clamp01(distance/Step);
                var lead=move.normalized*(Step*.5f);
                for(int i=group;i<6;i+=2)
                {
                    toes[i]=Vector3.Lerp(origins[i],pos+Rest(i,side)+lead,t*t*(3-2*t));
                    toes[i].z+=.32f*Mathf.Sin(Mathf.PI*t);
                }
            }
            else if(!pawn.pather.Moving && now!=lastTick)
            {
                distance=0;
                for(int i=0;i<6;i++)
                    origins[i]=toes[i]=Vector3.MoveTowards(toes[i],pos+Rest(i,side),(now-lastTick)*.095f);
            }
            previous=pos;lastTick=now;facing=pawn.Rotation;
            for(int i=0;i<6;i++)
            {
                int sign=i<3?-1:1, row=i%3-1;
                float outward=side?row:sign;
                Vector3 root=pos+(side?new Vector3(row*.88f,0,-.4f):new Vector3(sign*1.01f,0,row*.38f-.31f));
                // Project the raised elbow onto the map plane, flexing as the
                // stride shortens. Anchor the camera-facing distal tip on soil.
                var toe=toes[i];
                float extension=(toe-root).magnitude;
                var knee=Vector3.Lerp(root,toe,.62f);
                knee.z+=Mathf.Clamp(1.23f-.24f*extension,.45f,1.1f);
                knee.x+=outward*.29f;
                bool behind=side?sign>0:row>0;
                float y=pawn.DrawPos.y+(behind?-.12f:.085f)-row*.008f;
                Joint(root,knee,y,.72f,Parts.Upper,outward<0);
                Joint(knee,toe,y+.003f,.51f,Parts.Claw,outward<0);
            }
        }

        [StaticConstructorOnStartup]
        static class Parts
        {
            public static readonly Material Upper=MaterialPool.MatFrom("Yunjianzi/Entities/Effects/LegUpper",ShaderDatabase.Cutout);
            public static readonly Material Claw=MaterialPool.MatFrom("Yunjianzi/Entities/Effects/LegClaw",ShaderDatabase.Cutout);
        }
        static void Joint(Vector3 a,Vector3 b,float y,float width,Material material,bool flip)
        {
            Vector3 d=a-b;
            var p=(a+b)*.5f;
            p.y=y;
            float angle=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
            Vector2 size=new Vector2(width,d.magnitude+.25f);
            // Constant quad, transform only. Do not cache new mesh sizes per pose.
            var mesh=flip?MeshPool.GridPlaneFlip(Vector2.one):MeshPool.plane10;
            Graphics.DrawMesh(mesh,Matrix4x4.TRS(p,Quaternion.AngleAxis(angle,Vector3.up),new Vector3(size.x,1,size.y)),material,0);
        }
    }
}
