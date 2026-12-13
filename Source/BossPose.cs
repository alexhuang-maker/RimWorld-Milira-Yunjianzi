using UnityEngine;
using Verse;
using static UnityEngine.Mathf;

namespace Yunjianzi
{
    // One deformable surface per visible boss. All skinning coordinates are in
    // fractions of the three-view atlas cell, with depth measured from the top.
    internal sealed class BossPose
    {
        const int N=32;
        const float Tau=2*PI;
        readonly Vector3[] points=new Vector3[(N+1)*(N+1)];
        internal readonly Mesh Surface;
        int last=-10000, facing=-1;
        Vector3 previous, drift;
        float stride, speed, clock, beat, load, flight, attack;
        bool side, back;
        float mirror;
        public BossPose()
        {
            Surface=new Mesh {name="YJZ Boss skin"};
            Surface.MarkDynamic();
            var uv=new Vector2[points.Length];
            var indices=new int[6*N*N];
            int k=0;
            for(int j=0;j<=N;j++)
            for(int i=0;i<=N;i++)
            {
                int a=j*(N+1)+i;
                uv[a]=new Vector2(i/(float)N,1-j/(float)N);
                if(i==N||j==N)continue;
                int b=a+N+1;
                indices[k++]=a;indices[k++]=a+1;indices[k++]=b;
                indices[k++]=b;indices[k++]=a+1;indices[k++]=b+1;
            }
            Surface.vertices=points;Surface.uv=uv;Surface.triangles=indices;
        }
        static float Ramp(float a,float b,float x)
        {
            float u=Clamp01((x-a)/(b-a));return u*u*(3-2*u);
        }
        static float Charge(int remaining,int duration)=>remaining<=0?0:Clamp01(1-remaining/(float)duration);

        internal void Update(CompYunjianziEntity entity,Rot4 view,Vector2 size)
        {
            var p=entity.Pawn;
            int now=Find.TickManager.TicksGame;
            if(last==now && facing==view.AsInt)return;
            int elapsed=now-last;
            Vector3 pos=p.DrawPos;pos.y=0;
            var delta=pos-previous;
            float travel=delta.magnitude;
            bool reset=elapsed>16||elapsed<0||travel>1.6f;
            bool walking=!reset && p.pather.Moving && travel>.0001f;
            if(reset){drift=Vector3.zero;speed=0;}
            if(walking)
            {
                drift=Vector3.Lerp(drift,delta/travel,Clamp01(elapsed*.48f));
                stride=(stride+travel/(entity.Role==5?1.48f:entity.Role==7?1.72f:2.25f))%1;
            }
            speed=MoveTowards(speed,walking?1:0,Max(0,elapsed)*.13f);
            last=now;previous=pos;facing=view.AsInt;
            side=view.IsHorizontal;back=view==Rot4.North;mirror=view==Rot4.East?-1:1;
            clock=now+(p.thingIDNumber%41)*3;
            float target=0,air=0,impact=0;
            switch(entity.Role)
            {
                case 5:target=Charge(entity.windupUntil-now,105);break;
                case 7:target=Charge(entity.windupUntil-now,150);break;
                case 8:
                    var truth=p.TryGetComp<CompTruth>();
                    target=Max(Charge(truth.scanUntil-now,120),Charge(truth.strikeUntil-now,90));
                    air=truth.Vulnerable?0:1;break;
                case 10:
                    var crow=p.TryGetComp<CompCrow>();
                    air=crow.Airborne?1:0;
                    target=crow.action==CrowAction.Rise||crow.action==CrowAction.Swallow?1:0;
                    impact=crow.action==CrowAction.Dive?1:0;break;
                case 11:
                    var cycle=p.TryGetComp<CompReincarnation>();
                    target=Charge(cycle.bindUntil-now,120);
                    impact=Charge(cycle.sweepUntil-now,90);break;
                case 12:
                    var end=p.TryGetComp<CompWorldEnd>();
                    air=end.Shielded?1:0;
                    target=Charge(end.waveUntil-now,180);break;
            }
            float dt=reset?1:Max(0,elapsed)*.09f;
            load=MoveTowards(load,target,dt);
            flight=reset?air:MoveTowards(flight,air,dt*.6f);
            attack=MoveTowards(attack,impact,dt*1.6f);
            beat=(beat+Min(10,Max(0,elapsed))*(.119f+.063f*speed+.071f*load))%Tau;
            for(int j=0;j<=N;j++)
            for(int i=0;i<=N;i++)
            {
                float x=(i/(float)N-.5f)*mirror,h=j/(float)N;
                Vector2 shift;
                switch(entity.Role)
                {
                    case 5:shift=Breaker(x,h);break;
                    case 7:shift=Tomb(x,h);break;
                    case 8:shift=Truth(x,h);break;
                    case 10:shift=Crow(x,h);break;
                    case 11:shift=Cycle(x,h);break;
                    default:shift=World(x,h);break;
                }
                points[j*(N+1)+i]=new Vector3((x+shift.x)*size.x*mirror,0,(.5f-h+shift.y)*size.y);
            }
            // A sharply reversing limb must not fold over adjacent texels.
            // Limit horizontal and vertical compression separately.
            float dx=size.x*.24f/N,dz=size.y*.22f/N;
            for(int j=0;j<=N;j++)
            for(int i=0;i<=N;i++)
            {
                int b=j*(N+1)+i;
                if(i>0)points[b].x=Max(points[b].x,points[b-1].x+dx);
                if(j>0)points[b].z=Min(points[b].z,points[b-N-1].z-dz);
            }
            // Cross-axis shear can still invert a triangle on the downstroke.
            // At fixed x, area varies linearly with the vertical animation.
            // Retain the greatest safe fraction without changing the silhouette's width.
            float retain=1;
            for(int j=0;j<N;j++)
            for(int i=0;i<N;i++)
            {
                int a=j*(N+1)+i,b=a+N+1;
                Vector3 top=points[a+1]-points[a],bottom=points[b+1]-points[b];
                Vector3 l=points[b]-points[a],r=points[b+1]-points[a+1];
                Limit(top,l,size.y/N,ref retain);
                Limit(bottom,r,size.y/N,ref retain);
            }
            if(retain<1)
                for(int k=0;k<points.Length;k++)
                    points[k].z=Lerp((.5f-k/(N+1)/(float)N)*size.y,points[k].z,retain);
            Surface.vertices=points;
            Surface.bounds=new Bounds(Vector3.zero,new Vector3(size.x*1.6f,.5f,size.y*1.6f));
        }

        static void Limit(Vector3 across,Vector3 down,float height,ref float retain)
        {
            float area=across.z*down.x-across.x*down.z;
            float rest=across.x*height;
            if(area<rest*.08f)retain=Min(retain,.92f*rest/(rest-area));
        }

        Vector2 Follow(float lag)=>new Vector2(-drift.x*mirror,-drift.z)*(lag*speed);

        // A stance lasts half a cycle. In that half, subtract the actual
        // distance travelled. Lift the returning hand clear of the soil.
        Vector2 Breaker(float x,float h)
        {
            float phase=stride*Tau;
            float leg=Ramp(-.115f,.12f,x);
            float contact=Ramp(.46f,.805f,h);
            float half=(stride+.5f)%1;
            float drive=Lerp(.25f-stride+Ramp(.5f,1,stride),.25f-half+Ramp(.5f,1,half),leg);
            float lift=Lerp(Max(0,-Sin(phase)),Max(0,Sin(phase)),leg);
            float rock=Sin(phase)*speed;
            float paw=side?1-leg:1;
            float crouch=.011f*Sin(clock*.078f)-.076f*load;
            float chest=1-contact;
            float foot=speed*contact;
            return new Vector2(
                foot*(drive*.296f*drift.x*mirror-.027f*lift*paw)+
                chest*(side?-.03f*speed-.02f*rock:.043f*rock)+.024f*load*paw,
                foot*(drive*.296f*drift.z+lift*(.065f+.036f*paw))+
                chest*(crouch-.027f*Cos(phase*2)*speed+rock*x*.11f)
                +load*contact*paw*.073f);
        }

        Vector2 Tomb(float x,float h)
        {
            float a=Abs(x),s=Sign(x);
            float t=stride,phase=t*Tau;
            float left=Ramp(-.131f,.131f,x);
            float arm=side?Ramp(.07f,-.11f,x):Ramp(.08f,.225f,a);
            float reach=Ramp(.44f,.80f,h);
            float foot=Ramp(.58f,.84f,h);
            float t2=(t+.5f)%1;
            float u=Lerp(.25f-t+Ramp(.5f,1,t),.25f-t2+Ramp(.5f,1,t2),left);
            float lift=Lerp(Max(0,-Sin(phase)),Max(0,Sin(phase)),left);
            float step=speed*(side?1:arm);
            float rock=Sin(phase)*speed;
            float body=(.009f*Sin(clock*.069f)-.051f*load-.019f*speed*Cos(phase*2))*(1-foot);
            float sway=(side?-.018f:.032f)*rock*(1-reach);
            float chain=side?Ramp(-.19f,-.11f,x)*Ramp(.03f,-.05f,x):Ramp(.30f,.36f,a);
            return new Vector2(sway+reach*step*(u*.269f*drift.x*mirror+s*.022f*lift)
                    +chain*foot*(.012f*Sin(clock*.092f)+speed*.034f*Sin(phase-.85f)),
                body+reach*step*(lift*.071f+u*.269f*drift.z)
                    +rock*x*.075f*(1-foot)+arm*load*.048f*reach);
        }

        Vector2 Crow(float x,float h)
        {
            float a=Abs(x),s=side?1:Sign(x);
            float span=side?x:a;
            // The rigid crown and eclipsed sun sit inside the shoulders.
            // Rotate primaries about the shoulder, then lag the feather tips.
            float shoulder=side?-.018f:.108f;
            float wing=Ramp(shoulder,shoulder+.205f,span);
            float reach=Max(0,span-shoulder);
            float feather=Ramp(.30f,.74f,h)*Ramp(.09f,.34f,span);
            float tuck=.072f*(1-flight)+.095f*attack;
            float stroke=beat-.65f*span-.95f*feather;
            float theta=(.39f+.125f*speed)*flight*(1-.88f*attack)*Sin(stroke)+.16f*load;
            float sn=Sin(theta),cs=Cos(theta);
            float tail=Ramp(.56f,.89f,h)*Ramp(.235f,.12f,a);
            float chest=-.028f*Sin(beat)*flight;
            float hinge=Clamp(.39f-h,-.095f,.14f);
            return Follow(.067f*tail)+new Vector2(
                s*wing*(reach*(cs-1)-hinge*sn*.8f-tuck+.045f*load)
                +tail*.033f*Sin(beat-.9f-3*h),
                chest+wing*(reach*sn+hinge*(cs-1)-tuck)
                +feather*.045f*Cos(beat-3*h)*flight+tail*.034f*Cos(beat-2*h));
        }

        internal Vector3 CrownOffset => new Vector3(.014f*Sin(clock*.088f*.52f)*mirror,0,
            .035f*Sin(clock*.088f)+.027f*Cos(clock*.088f)+.035f*load)*4.5f;

        Vector2 Truth(float x,float h)
        {
            float a=Abs(x),s=side?1:Sign(x);
            float blade=side?Ramp(-.025f,.126f,x):Ramp(.058f,.19f,a);
            blade*=Ramp(.30f,.54f,h);
            float wrist=Ramp(.40f,.86f,h);
            float tail=wrist*(1-blade);
            float pulse=clock*.088f;
            float open=.034f*Sin(pulse)+.039f*speed+.072f*load-.017f*(1-flight);
            float head=Ramp(.34f,.15f,h);
            return Follow(wrist*.047f)+new Vector2(
                blade*s*(.26f+wrist*.8f)*open+tail*.027f*Sin(pulse-6*h)
                +head*.014f*Sin(pulse*.52f),
                .035f*Sin(pulse)+head*(.027f*Cos(pulse)+.035f*load)
                +blade*(.032f*Cos(pulse+s*.95f)+.079f*load)-.033f*tail*Sin(pulse-4*h));
        }

        Vector2 Cycle(float x,float h)
        {
            float a=Abs(x),s=Sign(x);
            float edge=Ramp(.13f,.39f,a);
            float sole=Ramp(.67f,.91f,h);
            float tentacle=Ramp(.10f,.36f,side?-x:x)*Ramp(.75f,.51f,h);
            float ripple=Tau*stride+7*x;
            float breath=clock*.072f;
            float drive=Sin(ripple)*speed;
            float sweep=Sin(breath*1.55f-6*x-3*h);
            return new Vector2(
                sole*(.027f*drive+.012f*Sin(breath-9*x)-.046f*speed*Cos(ripple)*drift.x*mirror)+s*edge*.02f*Cos(breath)
                +tentacle*s*(.05f*load+.031f*sweep)+attack*.081f*(1-sole),
                sole*(.046f*Max(0,drive)+.012f*Cos(breath-8*x)-.046f*speed*Cos(ripple)*drift.z)
                +(1-sole)*(.021f*Sin(breath-3*h)-.029f*speed*Cos(Tau*stride))
                +tentacle*(.074f*sweep+.081f*attack+.06f*load)
                +edge*.024f*Sin(breath+7*x)-load*.043f*(1-sole));
        }

        Vector2 World(float x,float h)
        {
            float a=Abs(x);
            float skirt=Ramp(.35f,.95f,h);
            float pulse=clock*.067f;
            float jet=Sin(pulse);
            float curl=Sin(pulse*1.25f-6*h+10*x);
            float ground=1-flight;
            float foot=Sin(stride*Tau+9*x);
            float bell=1-Ramp(.25f,.63f,h);
            return Follow(skirt*.115f*flight)+new Vector2(
                x*bell*(.084f*jet+.092f*load)
                +skirt*(.041f*curl+.021f*Sin(pulse-8*h)+ground*speed*.022f*foot),
                flight*.038f*Sin(pulse-.95f)+bell*(.025f*Cos(pulse)-load*.067f)
                +skirt*(.033f*Sin(pulse-5*h+11*x)+.037f*jet*flight
                    +ground*(.061f*speed*Max(0,foot)+.046f))
                +a*load*.048f);
        }
    }
}
