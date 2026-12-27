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
        float profile;
        internal const float Step = .64f;

        static Vector3 Rest(int i,bool side)
        {
            // Pair the closest front/side sockets without breaking tripods.
            if(side)i^=1;
            int row=i%3-1, sign=i<3?-1:1;
            if(side) return new Vector3(row*1.64f+sign*.19f,0,sign*.23f-1.58f+.19f*row*row);
            return new Vector3(sign*(2.12f-.36f*row*row),0,row*.68f-1.13f);
        }

        Vector3 Anchor(int i)=>Vector3.Lerp(Rest(i,false),Rest(i,true),profile);

        void Swing(Vector3 pos,Vector3 forward,float fraction)
        {
            float t=fraction*fraction*(3-2*fraction);
            float arch=Mathf.Sin(Mathf.PI*fraction);
            for(int i=group;i<6;i+=2)
            {
                // Aim at the centre of the upcoming support phase.
                var goal=pos+Anchor(i)+forward*((1.5f-fraction)*Step);
                toes[i]=Vector3.Lerp(origins[i],goal,t);
                toes[i].z+=.29f*arch*arch;
            }
        }

        internal void Draw(Pawn pawn,EntityPose pose)
        {
            int now=Find.TickManager.TicksGame;
            Vector3 body=pawn.DrawPos;
            Vector3 pos=pawn.Drawer.tweener.TweenedPos.WithY(0);
            bool side=pawn.Rotation.IsHorizontal;
            Vector3 move=pos-previous;
            float travel=move.magnitude;
            float dt=pose?.Delta??Mathf.Max(0,now-lastTick);
            bool reset=now-lastTick>14||now<lastTick||travel>1.1f;
            if(reset)
            {
                distance=0;
                profile=side?1:0;
                for(int i=0;i<6;i++)origins[i]=toes[i]=pos+Anchor(i);
            }
            else
            {
                float before=profile;
                profile=Mathf.Lerp(profile,side?1:0,1-Mathf.Exp(-.29f*dt));
                for(int i=0;i<6;i++)
                {
                    var turn=(Rest(i,true)-Rest(i,false))*(profile-before);
                    origins[i]+=turn;toes[i]+=turn;
                }
                if(pawn.pather.Moving && travel>.00001f)
                {
                    var forward=move/travel;
                    distance+=travel;
                    // Finish each landing even if several ticks elapsed. Never
                    // turn an airborne tip into the next planted pivot.
                    while(distance>=Step)
                    {
                        distance-=Step;
                        Swing(pos-forward*distance,forward,1);
                        group=1-group;
                        for(int i=0;i<6;i++)origins[i]=toes[i];
                    }
                    Swing(pos,forward,distance/Step);
                }
                else if(!pawn.pather.Moving)
                {
                    distance=0;
                    float settle=1-Mathf.Exp(-.31f*dt);
                    for(int i=0;i<6;i++)
                        origins[i]=toes[i]=Vector3.Lerp(toes[i],pos+Anchor(i),settle);
                }
            }
            previous=pos;lastTick=now;
            var socket=body.WithY(0)+(pose?.SocketOffset??Vector3.zero);
            for(int i=0;i<6;i++)
            {
                int sign=i<3?-1:1,row=i%3-1,sideRow=(i^1)%3-1;
                float outward=Mathf.Lerp(sign,sideRow,profile);
                Vector3 root=socket+Vector3.Lerp(new Vector3(sign*1.01f,0,row*.38f-.31f),
                                                 new Vector3(sideRow*.88f,0,-.4f),profile);
                // Project the raised elbow onto the map plane, flexing as the
                // stride shortens. Anchor the camera-facing distal tip on soil.
                var toe=toes[i];
                float extension=(toe-root).magnitude;
                var knee=Vector3.Lerp(root,toe,.62f);
                knee.z+=Mathf.Clamp(1.23f-.24f*extension,.45f,1.1f);
                knee.x+=outward*.29f;
                bool behind=profile>.5f?(i^1)>=3:row>0;
                float y=body.y+(behind?-.12f:.085f)-row*.008f;
                Joint(root,knee,y,.72f,Parts.Upper,outward<0);
                Joint(knee,toe,y+.003f,.51f,Parts.Claw,outward<0);
            }
        }

        [StaticConstructorOnStartup]
        static class Parts
        {
            public static readonly Material Upper=MaterialPool.MatFrom("Yunjianzi/Entities/Effects/LegUpper",ShaderDatabase.Cutout);
            public static readonly Material Claw=MaterialPool.MatFrom(
                BestiaryInk.Surface(ContentFinder<Texture2D>.Get("Yunjianzi/Entities/Effects/LegClaw"),
                    BestiaryInk.Part.Talon), ShaderDatabase.Cutout, Color.white);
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
