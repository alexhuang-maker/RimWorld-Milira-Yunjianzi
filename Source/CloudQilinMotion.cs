using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // One small, reusable skin per visible animal. Local coordinates are in
    // standing heights, with the origin between the two load-bearing hooves.
    internal sealed partial class CloudQilinMotion
    {
        const int Cols = 50, Rows = 48;
        const float Tau = Mathf.PI * 2f;
        Mesh skin;
        Vector3[] vertices;
        Vector2[] uv;
        readonly Material[] art = new Material[4];
        int lastView = -1, sampled = -1000, lastDirection = -1;
        Vector3 lastPos;
        float stride, travel, trailing, turnImpulse;
        static int Now => Find.TickManager.TicksGame;
        static float Ease(float t) => Mathf.SmoothStep(0f,1f,t);
        static float Mix(float a,float b,float t) => Ease((t-a)/(b-a));
        static float Envelope(int age,int life) => age<0 || age>=life ? 0f : Mathf.Sin(Mathf.PI*age/life);
        // Wrap each oscillation on its own full cycle, even in a long-running save.
        static float Phase(int tick,int period) => (tick%period)*(Tau/period);

        void Prepare(bool west,bool profile,int stage)
        {
            if (skin==null)
            {
                vertices=new Vector3[(Cols+1)*(Rows+1)];
                uv=new Vector2[vertices.Length];
                int[] triangles=new int[(Cols-2)*Rows*6];
                int k=0;
                for(int y=0;y<Rows;y++)
                for(int x=0;x<Cols;x++)
                {
                    if(x==21 || x==28)continue; // seams between the legs and belly
                    int a=y*(Cols+1)+x,b=a+Cols+1;
                    triangles[k++]=a; triangles[k++]=b; triangles[k++]=a+1;
                    triangles[k++]=a+1; triangles[k++]=b; triangles[k++]=b+1;
                }
                skin=new Mesh {name="YJZ_QilinRig", vertices=vertices, triangles=triangles};
            }
            int mode=profile?(west?2:1):(west?3:0);
            if(lastView==mode)return;
            lastView=mode;
            for(int y=0;y<=Rows;y++)
            for(int x=0;x<=Cols;x++)
            {
                float v=y<=16?y/64f:.25f+(y-16)*(.75f/32);
                int i=west?Cols-x:x;
                float u=profile?LegEdge(stage,i,16-y):(i-(i>21?1:0)-(i>28?1:0))/48f;
                uv[y*(Cols+1)+x]=new Vector2(u,v);
            }
            skin.uv=uv;
        }

        public void Release()
        {
            if(skin!=null)Object.Destroy(skin);
            if(farLegs!=null)Object.Destroy(farLegs);
            farLegs=null;
            storm?.Release(); storm=null;
            breath=-1;
            skin=null; lastView=-1; sampled=-1000; travel=trailing=turnImpulse=0; stepCount=0;
        }

        // One stance interval moves backwards exactly as far as the root
        // moves forward. Recovery lifts the free hoof on a separate arc.
        static Vector2 Foot(float phase,float span,float weight)
        {
            float t=Mathf.Repeat(phase,1f);
            if(t<.5f)return new Vector2((.25f-t)*span*weight,0);
            float swing=2*t-1;
            float lift=Mathf.Sin(Mathf.PI*swing);
            return new Vector2((Ease(swing)-.5f)*span*.5f*weight,.066f*lift*lift*weight);
        }

        void Track(Pawn p,Vector3 pos,Rot4 facing,float scale,bool still)
        {
            int elapsed=Now-sampled;
            if(elapsed<=0 && sampled>=0)return;
            var diff=pos-lastPos;
            diff.y=0;
            float advance=diff.magnitude/scale;
            bool continuous=elapsed<=12 && elapsed>0 && advance<.58f && lastDirection==facing.AsInt;
            if(still || elapsed>12 || advance>.58f) trailing=turnImpulse=0;
            else
            {
                turnImpulse=Mathf.MoveTowards(turnImpulse,0f,.031f*elapsed);
                if(lastDirection!=facing.AsInt)
                    turnImpulse=(facing.AsInt-lastDirection+4)%4==3?-1:1;
                trailing=Mathf.MoveTowards(trailing,travel,.042f*elapsed);
            }
            lastDirection=facing.AsInt; lastPos=pos; sampled=Now;
            if(!continuous || still) {travel=0;return;}
            bool moving=p.pather?.Moving==true && advance>.0003f;
            travel=Mathf.MoveTowards(travel,moving?1:0,.19f*elapsed);
            if(!moving)return;
            float old=stride;
            stride+=advance/Span(scale);
            for(int foot=0;foot<4;foot++)
            {
                float offset=foot*.25f;
                if((int)(old+offset)!=(int)(stride+offset))
                    TouchDown(pos,facing,scale,(foot&1)!=0,foot>=2);
            }
            stride=Mathf.Repeat(stride,1f);
        }

        static float Span(float scale) => Mathf.Lerp(.398f,.365f,(scale-1.8f)/2f);

        public void Draw(Pawn p,CompProperties_YunjianziSkyWyvern config)
        {
            var pos=p.DrawPos;
            float scale=config.drawSize;
            int now=Now;
            bool inert=p.Downed || p.Dead || !p.Spawned;
            bool rest=!inert && p.GetPosture()!=PawnPosture.Standing;
            var facing=p.Rotation;
            float gather=0;
            if(!rest && !inert)
            {
                if(p.stances?.curStance is Stance_Warmup warm && warm.verb is Verb_CastAbility cast &&
                    cast.ability?.def.defName=="YJZ_SkyWyvernBreath" && warm.focusTarg.IsValid)
                {
                    gather=Ease(1-warm.ticksLeft/72f);
                    facing=Face(pos,warm.focusTarg.CenterVector3,facing);
                }
                else if(Exhaling)facing=breathFace;
                else if(now-claw<14)facing=clawFace;
            }
            Track(p,pos,facing,scale,inert || rest);
            bool side=facing.IsHorizontal;
            bool west=facing==Rot4.West;
            bool rear=facing==Rot4.North;
            int view=rest?3:side?1:rear?0:2;
            var mat=art[view];
            if(mat==null)
            {
                string suffix=rest?"Rest":side?"_east":rear?"_north":"_south";
                string path=config.groundTexPath+suffix;
                art[view]=mat=config.stage==5
                    ? MaterialPool.MatFrom(BestiaryInk.Surface(ContentFinder<Texture2D>.Get(path),
                        BestiaryInk.Part.Mane),ShaderDatabase.Cutout, Color.white)
                    : MaterialPool.MatFrom(path,ShaderDatabase.Cutout);
            }
            bool profile=side && !rest && !inert;
            Prepare(west,profile,config.stage);
            float mirror=west?-1f:1f;
            float time=(now%3600 + p.thingIDNumber%101)*Tau/120f;
            float air=inert?0:Mathf.Sin(time);
            float gait=travel;
            float cycle=stride*Tau;
            float bob=gait*(.012f-.012f*Mathf.Cos(2*cycle));
            var fore=Foot(stride,Span(scale),gait);
            var hind=Foot(stride+(side?.25f:.5f),Span(scale),gait);
            bool channel=Exhaling && !inert && !rest;
            float rake=inert||rest||channel?0:Envelope(now-claw,17);
            float cry=inert||rest||channel?0:Envelope(now-roar,37);
            int age=channel?now-breath:0;
            float pressure=channel?BreathPressure(age):0;
            float recoil=channel?Envelope(age,29)+.63f*Envelope(age-FinalSurge,29):0;
            float squat=gather*.045f;
            float rock=.018f*gait*Mathf.Sin(cycle-.75f);
            float lift=air*.009f+cry*.067f+recoil*.027f-squat+pressure*.013f;
            float lean=.034f*rake-.022f*recoil+.012f*gather-.016f*pressure;
            if(profile)
            {
                // Weight transfers to the far foreleg as the near hoof strikes.
                float reach=channel?0:Envelope(now-claw-1,16);
                fore.x+=.102f*reach;
                if(!channel)
                {
                    fore.y+=.060f*Envelope(now-claw,11);
                    hind.x+=.026f*Envelope(now-claw-4,14);
                }
            }
            float wind=.22f*gather+.54f*cry+.48f*rake+.71f*recoil+.57f*pressure;
            float turn=turnImpulse*Mathf.Sin(Mathf.PI*Mathf.Abs(turnImpulse));
            // Slow swells create lulls. Each coat responds at its own pace,
            // independent of the breathing and hoof cycles.
            int id=p.thingIDNumber;
            float seed=Phase((id%101)*37,101);
            float swell=Mathf.Sin(Phase(now,487)+seed);
            float eddy=Mathf.Sin(Phase(now,313)-seed);
            float draft=Ease(trailing);
            float flow=.18f+.82f*Ease(.50f+.30f*swell+.20f*eddy)+.28f*draft;
            float manePhase=Phase(now,207+id%23)+seed+.54f*eddy;
            float beardPhase=Phase(now,173+id%19)+seed-.48f*swell;
            float tailPhase=Phase(now,262+id%29)-seed+.65f*swell;
            float gust=.52f*wind+.44f*draft;
            float pitch=rock+cry*.092f-rake*.092f+gather*.06f+pressure*(.042f+.024f*Mathf.Sin(age*.12f));
            float cos=Mathf.Cos(pitch),sin=Mathf.Sin(pitch);
            float width=rest||side?2:1.5f;
            int index=0;
            for(int y=0;y<=Rows;y++)
            {
                float z=uv[index].y-.5f;
                float feet=Mix(-.146f,-.378f,z);
                float high=Mix(-.14f,.14f,z);
                for(int col=0;col<=Cols;col++)
                {
                    float x=(uv[index].x-.5f)*width;
                    float dx=0,dz=0;
                    if(rest)
                    {
                        // Resting paws and jaw stay planted as the ribcage and tail move.
                        dz=air*.014f*Mix(-.19f,.11f,z)*Mix(.28f,-.10f,x);
                        float curl=Mix(-.12f,-.34f,x)*Mix(-.45f,-.27f,z);
                        dz+=curl*.009f*flow*Mathf.Sin(tailPhase+4*x);
                        dx+=curl*.007f*flow*Mathf.Sin(tailPhase+4*x-.9f);
                    }
                    else if(!inert)
                    {
                        // The raised plume overlaps the rump but is independent
                        // of the hind hock. Rear-view central plumes cover both legs.
                        float tail=side?Mix(-.25f,-.43f,x):
                            rear?Mix(.19f,.084f,Mathf.Abs(x))*Mix(.03f,-.19f,z):
                            Mix(.18f,.35f,x)*Mix(.18f,.02f,z);
                        // A wave travels around the outside of the curled plume.
                        // Its top lags behind the base, even once the hooves stop.
                        if(tail>0)
                        {
                            float lag=side?(-x*1.16f+z*1.32f+.15f):rear?-.12f-2.4f*z:x+1.65f*z+.46f;
                            float plume=tailPhase-1.85f*lag;
                            float wave=.025f*flow*Mathf.Sin(plume)+.014f*draft
                                +.053f*Envelope(now-claw-(int)(lag*6),21)
                                +(channel?.048f*pressure*Mathf.Sin(age*.135f-lag*2)+.051f*Envelope(age-(int)(lag*8),30):0);
                            float flick=.019f*flow*Mathf.Sin(plume-1.2f)+.084f*turn;
                            dx+=tail*(side?flick-.05f*gust:wave+flick*.45f);
                            dz+=tail*(side?wave+.25f*rock:flick*.62f);
                        }
                        float anchor=feet*(1-tail);
                        if(side)anchor*=Mix(.018f,.128f,Mathf.Abs(x));
                        float neck=high*(1-tail);
                        float weight=1-anchor;
                        dz+=bob*weight+neck*lift;
                        if(side)
                        {
                            float front=Mix(-.1f,.1f,x);
                            dx+=anchor*Mathf.Lerp(hind.x,fore.x,front)+lean*weight;
                            dz+=anchor*Mathf.Lerp(hind.y,fore.y,front);
                            // Turn the head rigidly around the base of the neck.
                            dx+=neck*((x-.17f)*(cos-1)-(z+.055f)*sin);
                            dz+=neck*((x-.17f)*sin+(z+.055f)*(cos-1));
                            // Feathered nape below the antlers, clear of the eye and jaw.
                            float mane=Mix(.24f,-.014f,x)*Mix(-.27f,-.12f,x)
                                *Mix(-.08f,.06f,z)*Mix(.315f,.226f,z);
                            float hair=manePhase+5*x-6*z;
                            dx+=mane*(.013f*flow*Mathf.Sin(hair)-.079f*gust-.022f*turn);
                            dz+=mane*((.016f*flow+.015f*wind)*Mathf.Sin(hair+.85f)+.037f*wind+.018f*turn);
                            float beard=Mix(.14f,.245f,x)*Mix(.36f,.26f,x)*Mix(-.076f,.012f,z)*Mix(.112f,.025f,z);
                            dz+=beard*(.007f*flow+.015f*wind)*Mathf.Sin(beardPhase+7*z);
                        }
                        else
                        {
                            float right=Mix(-.055f,.055f,x);
                            float step=Mathf.Lerp(hind.x,fore.x,right);
                            float rise=Mathf.Lerp(hind.y,fore.y,right);
                            dx+=rock*weight;
                            dz+=anchor*(rise*.62f+step*(rear?.55f:-.55f))+lean*(rear?.62f:-.62f)*weight;
                            float lockWeight=Mix(.055f,.16f,Mathf.Abs(x))*Mix(.38f,.22f,Mathf.Abs(x))
                                *Mix(.31f,.185f,z)*Mix(-.118f,.02f,z);
                            float ripple=manePhase+7*z+x*(3+1.7f*eddy);
                            dx+=lockWeight*(Mathf.Sign(x)*(.049f*gust+.012f*flow*Mathf.Sin(ripple))+.045f*turn);
                            dz+=lockWeight*(.014f*flow+.012f*wind)*Mathf.Sin(ripple+.84f);
                        }
                    }
                    vertices[index++]=new Vector3((x+dx)*mirror,0,z+dz);
                }
            }
            skin.vertices=vertices;
            skin.RecalculateBounds();
            float angle=inert?p.Drawer.renderer.BodyAngle(PawnRenderFlags.None):0f;
            var transform=Matrix4x4.TRS(pos,Quaternion.AngleAxis(angle,Vector3.up),new Vector3(scale,1,scale));
            if(profile)DrawFarLegs(config.stage,mat,pos,scale,mirror,gait,lean,bob,rake);
            Graphics.DrawMesh(skin,transform,mat,0);
            if(!inert && !rest)
            {
                // Evaluate the muzzle in the same pose as the head. The old
                // fixed origin left a visible gap on the recoil frames.
                Vector3 muzzle=Snout(facing,config.stage);
                if(side)
                {
                    float x=muzzle.x*mirror-.17f, z=muzzle.z+.055f;
                    float neck=Mix(-.14f,.14f,muzzle.z);
                    muzzle.x+=mirror*(lean+neck*(x*(cos-1)-z*sin));
                    muzzle.z+=bob+neck*(lift+x*sin+z*(cos-1));
                }
                else
                {
                    muzzle.x+=rock;
                    muzzle.z+=bob+Mix(-.14f,.14f,muzzle.z)*lift+lean*(rear?.62f:-.62f);
                }
                DrawWeather(pos,pos+muzzle*scale,facing,scale,config.stage,gather);
            }
        }
    }
}
