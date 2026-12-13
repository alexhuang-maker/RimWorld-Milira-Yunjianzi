using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal sealed partial class CloudQilinMotion
    {
        // Reconstruct the live particles from emission times. A paused game
        // freezes them; panning back in or loading a save needs no warm-up.
        static void DrawClouds(Vector3 jaw, Vector3 delta, Vector3 normal, float yaw,
            int age, float transit, float spread, float opacity)
        {
            if (opacity <= .005f) return;
            float scale = Mathf.Min(1, delta.magnitude / 4f);
            // Elongated vapour packets fill the gaps between the rolling
            // crests. Their trailing ends leave the mouth and catch up.
            for (int i=age/5; i>=0 && age-5*i<34; i--)
            {
                int born=i*5;
                if(born>=ReleaseJet)continue;
                float t=(age-born)/(transit+16);
                if(t>=1)continue;
                float slant=StormLines.Noise(i*93+8);
                float front=Mathf.Min(1.12f,t*1.65f+.08f);
                float tail=.85f*t*t;
                float drift=slant*spread*.14f*front;
                var a=jaw+delta*tail+normal*(drift*tail);
                var b=jaw+delta*front+normal*drift;
                float density=Mix(0,.25f,t)*(1-Mix(.67f,1,t))*.74f;
                BossVfx.CloudStream(a,b,spread*front*(.72f+.16f*slant),density*opacity,i%2==0);
            }
            for (int lane = 0; lane < 4; lane++)
            {
                bool outer = lane == 1 || lane == 2;
                bool streak = lane == 3;
                int gap = outer ? 5 : 3;
                int newest = (age - lane * 2) / gap;
                for (int i = Mathf.Max(0, newest - 14); i <= newest; i++)
                {
                    int born = i * gap + lane * 2;
                    if (born >= ReleaseJet || born > age) continue;
                    int seed = 53 * i + lane * 131;
                    float drift = StormLines.Noise(seed + 7);
                    float sign = outer ? (lane == 1 ? 1 : -1) : (i % 2 == 0 ? 1 : -1);
                    float life = (transit + (outer ? 24 : streak ? 7 : 16)) * (1 + .12f * drift);
                    float t = (age - born) / life;
                    if (t >= 1) continue;

                    // Fast inner streaks overtake slower banks on either edge.
                    // At the leading edge the banks curl back and shed spray.
                    float curl = Mix(.56f, 1, t);
                    float distance = 1.38f*t - .29f*t*t - (outer ? .17f : .026f)*curl;
                    float offset = outer ? .28f + .09f*drift + .11f*curl : .075f + .088f*drift;
                    float side = sign * spread * t * (offset + .055f*Mathf.Sin(i*2.1f + t*6));
                    var p = jaw + delta*distance + normal*side;
                    float size = scale * (.65f + t*spread*(outer ? .79f : .88f));
                    size *= 1 + .15f * StormLines.Noise(seed + 41);
                    float alpha = opacity * Mix(0,.135f,t) * (1-Mix(.61f,1,t));
                    float roll = sign * (7 + 13*drift + 23*t + 64*curl);
                    int sprite = streak ? 2 : (i + lane) % 3;
                    if (outer && sprite == 2) sprite = 0;
                    BossVfx.CloudCell(p,sprite,size,yaw-(streak?roll*.23f:roll),sign,
                        alpha * (streak ? .47f : outer ? .83f : .70f));
                    if (outer && t > .38f)
                    {
                        float spark = alpha * Mix(.38f,.62f,t);
                        var tip = p + normal*(size*.31f*sign);
                        BossVfx.CloudSpark(tip, spark, seed+170*t);
                    }
                }
            }
        }

        void DrawBurst(StormLines lines, int age)
        {
            Vector3 center = stormEnd;
            if (age < 0)
            {
                // Draw the outer clouds in towards the charge before it breaks.
                float t = Mix(FinalSurge-LastBolt,0,age);
                for (int i=0; i<9; i++)
                {
                    float angle=i*Tau/9 + t*.7f;
                    Vector3 ray=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    float r=(4.1f+.48f*StormLines.Noise(i))*(1-.92f*t);
                    var p=center+ray*r;
                    BossVfx.CloudCell(p,2,1.8f,180-angle*Mathf.Rad2Deg,1,.75f*Mathf.Sin(t*Mathf.PI));
                    BossVfx.CloudSpark(p,t,angle*Mathf.Rad2Deg);
                }
                BossVfx.GoldenKnot(center,t*t*2.25f);
                return;
            }

            float u=age/(float)BurstLife;
            float reach=1-Mathf.Pow(1-u,4);
            float fade=1-Mix(12,BurstLife,age);
            float flash=1-Mix(10,37,age);
            if(age<25)
            {
                lines.Bolt(center,14,71+age/5,.34f*flash);
                // Two staggered branches converge on the real strike cell.
                for(int j=-1;j<=1;j+=2)
                {
                    if(age<(j<0?2:4))continue;
                    lines.Begin(Vector3.left);
                    for(int i=0;i<=15;i++)
                    {
                        float t=i/15f;
                        float arc=Mathf.Sqrt(t)*3.6f+StormLines.FlowNoise(i*71+j,age)*.48f*Mix(0,.28f,t);
                        lines.Point(center+new Vector3(j*arc,0,8f*t),flash*.14f*(1-.81f*t));
                    }
                }
            }

            // The impact expands independently of the muzzle. The wake
            // remains over the cell after the animal turns or moves away.
            BossVfx.CloudBreak(center,age,reach,flash);
            for(int i=0;i<13;i++)
            {
                float a=Tau*i/13 + .22f*StormLines.Noise(i+7);
                var ray=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                float r=(3.7f+1.05f*StormLines.Noise(i+1))*reach;
                float size=(1.28f+.50f*StormLines.Noise(i+32))*(.44f+reach);
                float roll=i%2==0?1:-1;
                var p=center+ray*r+Vector3.forward*(.83f*u*u);
                float alpha=fade*(1-Mix(16+12*StormLines.Noise(i*3),BurstLife,age));
                BossVfx.CloudCell(p,i%3,size,-a*Mathf.Rad2Deg-roll*(15+u*80),roll,alpha*.88f);
            }
            for(int i=0;i<26;i++)
            {
                float t=(age-i%5)/(25f+i%13);
                if(t<=0 || t>=1)continue;
                float a=Tau*i/26+.13f*StormLines.Noise(i+12);
                Vector3 ray=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                float r=(4.6f+.99f*StormLines.Noise(i+16))*t*(2-t);
                var p=center+ray*r-Vector3.forward*t*t*.7f;
                float light=1-t;
                lines.Begin();
                lines.Point(p-ray*(.67f*light),.002f);
                lines.Point(p,.057f*light);
                BossVfx.CloudSpark(p,light,270*t+i*43);
            }
        }
    }

    public static partial class BossVfx
    {
        static readonly Material[] TideCells={
            MaterialPool.MatFrom("Yunjianzi/Qilin/Breaker",ShaderDatabase.TransparentPostLight),
            MaterialPool.MatFrom("Yunjianzi/Qilin/Billow",ShaderDatabase.TransparentPostLight),
            MaterialPool.MatFrom("Yunjianzi/Qilin/Spindrift",ShaderDatabase.TransparentPostLight)
        };
        static readonly Material Skyburst=MaterialPool.MatFrom("Yunjianzi/Qilin/Skyburst",ShaderDatabase.TransparentPostLight);
        static readonly Material Stream=MaterialPool.MatFrom("Yunjianzi/Qilin/Tempest",ShaderDatabase.TransparentPostLight);
        internal static void CloudStream(Vector3 a,Vector3 b,float width,float opacity,bool reverse)
        {
            var direction=b-a;
            direction.y=0;
            float angle=-Mathf.Atan2(direction.z,direction.x)*Mathf.Rad2Deg;
            MeshAt(reverse?MeshPool.plane10Flip:MeshPool.plane10,((a+b)*.5f).WithY(CloudHeight-.032f),
                new Vector3(direction.magnitude,1,width),reverse?angle+180:angle,Fade(Color.white,opacity),Stream);
        }
        internal static void CloudCell(Vector3 p,int cell,float size,float yaw,float sign,float opacity)
        {
            var plane=sign<0?MeshPool.plane10:MeshPool.plane10Flip;
            var extent=new Vector3(size,1,size*(cell==2?.667f:1));
            MeshAt(plane,p.WithY(CloudHeight-.024f),extent,sign<0?yaw:yaw+180,
                Fade(Color.white,opacity),TideCells[cell]);
        }
        internal static void CloudSpark(Vector3 p,float light,float angle)
        {
            Stamp(Glint,p.WithY(CloudHeight+.02f),.102f*light,angle,Fade(CloudGold,light));
            GoldenKnot(p,.23f*light);
        }
        internal static void CloudBreak(Vector3 p,int age,float reach,float flash)
        {
            if(flash<=0)return;
            float size=2.4f+8.6f*reach;
            MeshAt(MeshPool.plane10,p.WithY(CloudHeight-.009f),new Vector3(size,1,size),
                -12+age*.83f,Fade(Color.white,flash),Skyburst);
            GoldenKnot(p,flash*(2.75f+1.2f*reach));
        }
    }
}
