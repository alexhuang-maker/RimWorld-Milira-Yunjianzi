using UnityEngine;
using Verse;
using static UnityEngine.Mathf;

namespace Yunjianzi
{
    // Reusable surface per visible entity. All skinning coordinates are in
    // fractions of the three-view atlas cell, with depth measured from the top.
    internal sealed partial class EntityPose
    {
        readonly int N;
        readonly float pace;
        const float Tau=2*PI;
        readonly Vector3[] points;
        internal readonly Mesh Surface;
        int last=-10000, facing=-1;
        Vector3 previous, drift;
        float stride, speed, clock, beat, load, flight, attack;
        bool side, back;
        float mirror;
        Vector2 kick,sweep;
        float strike;
        public EntityPose(int role)
        {
            N=role<5?14:role==6?18:role==9?20:32;
            pace=Pace(role);
            points=new Vector3[(N+1)*(N+1)];
            Surface=new Mesh {name="YJZ entity skin"};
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

        // Animate between game ticks without running ahead of simulation time.
        // A repeated draw in one frame (e.g. selection) consumes no extra time.
        float remainder;
        int frame = -1;
        internal float Delta { get; private set; }
        float Advance(int elapsed, bool reset)
        {
            if(reset || Find.TickManager.Paused)
            {
                remainder=0;
                return reset ? 0 : elapsed;
            }
            float available=elapsed+remainder;
            float dt=Clamp(Time.deltaTime*60*Find.TickManager.TickRateMultiplier,
                           Max(0,available-1),available);
            remainder=available-dt;
            return dt;
        }

        // Each pace is measured in cells. Only walking advances foot contacts;
        // a weapon kick or vanilla melee jitter must not count as a step.
        static float Pace(int role)
        {
            switch(role)
            {
                case 0:return 1.14f;
                case 1:return .96f;
                case 2:return 1.43f;
                case 4:return .91f;
                case 5:return 1.48f;
                case 6:return SiphonGait.Step*2;
                case 7:return 1.72f;
                default:return 2.25f;
            }
        }
        static float Ease(float rate,float dt)=>1-Exp(-rate*dt);
        static float Strike(float t)=>Ramp(0,.21f,t)*Ramp(1,.21f,t);

        internal void Update(CompYunjianziEntity entity,Rot4 view,Vector2 size)
        {
            var p=entity.Pawn;
            int now=Find.TickManager.TicksGame;
            if(facing==view.AsInt && last==now && (frame==Time.frameCount || Find.TickManager.Paused))return;
            int elapsed=now-last;
            var pos=p.Drawer.tweener.TweenedPos.WithY(0);
            var delta=pos-previous;
            float travel=delta.magnitude;
            bool reset=elapsed>16 || elapsed<0 || travel>1.6f || facing<0;
            if(facing<0)stride=(p.thingIDNumber%17)/17f;
            bool walking=!reset && p.pather.Moving;
            float dt=Delta=Advance(elapsed,reset);
            if(reset){drift=Vector3.zero;speed=0;}
            if(walking && travel>.00001f)
            {
                drift=Vector3.Lerp(drift,delta/travel,Ease(.48f,dt));
                stride=(stride+travel/pace)%1;
            }
            speed=Lerp(speed,walking?1:0,Ease(walking?.38f:.29f,dt));
            last=now;previous=pos;facing=view.AsInt;frame=Time.frameCount;
            side=view.IsHorizontal;back=view==Rot4.North;mirror=view==Rot4.East?-1:1;
            // Bounded phases also keep sub-tick precision late in a save.
            float seed=(p.thingIDNumber%131)*.047f;
            clock=(float)(((double)now-remainder+seed*15)%(20000*System.Math.PI));
            float target=0,air=0,impact=0;
            switch(entity.Role)
            {
                case 0:target=Charge(entity.windupUntil-now,48);break;
                case 1:impact=entity.braceUntil>now?1:0;break;
                case 3:
                    if(p.stances?.curStance is Stance_Warmup aim)
                        target=Charge(aim.ticksLeft,120);
                    break;
                case 4:target=entity.linked?.Spawned==true && entity.linkUntil>now?1:0;break;
                case 5:target=Charge(entity.windupUntil-now,105);break;
                case 6:target=Charge(entity.windupUntil-now,180);break;
                case 7:target=Charge(entity.windupUntil-now,150);break;
                case 8:
                    var truth=p.TryGetComp<CompTruth>();
                    target=Max(Charge(truth.scanUntil-now,120),Charge(truth.strikeUntil-now,90));
                    air=truth.Vulnerable?0:1;break;
                case 9:air=p.TryGetComp<CompJellyfish>().Airborne?1:0;break;
                case 10:
                    var crow=p.TryGetComp<CompCrow>();
                    air=crow.Airborne?1:0;
                    target=crow.action==CrowAction.Rise||crow.action==CrowAction.Swallow?1:0;
                    impact=crow.action==CrowAction.Dive?1:0;break;
                case 11:
                    var cycle=p.TryGetComp<CompReincarnation>();
                    target=Charge(cycle.bindUntil-now,120);
                    impact=Charge(cycle.sweepUntil-now,90);
                    if(impact>0)sweep=new Vector2(cycle.sweepDirection.x*mirror,cycle.sweepDirection.z);
                    break;
                case 12:
                    var end=p.TryGetComp<CompWorldEnd>();
                    air=end.Shielded?1:0;
                    target=Charge(end.waveUntil-now,180);break;
            }
            load=reset?target:Lerp(load,target,Ease(target>load?.24f:.18f,dt));
            flight=reset||entity.Role==9?air:Lerp(flight,air,Ease(.122f,dt));
            attack=reset?impact:Lerp(attack,impact,Ease(entity.Role==1?.35f:.19f,dt));
            float t=(now-entity.motionStart-remainder)/Max(1,entity.motionEnd-entity.motionStart);
            strike=entity.meleeSwing?1-Ramp(.055f,.72f,t):Strike(t);
            float impulse=entity.meleeSwing?.097f:entity.Role==6?-.22f:entity.Role==3?-.16f:.19f;
            var dir=entity.motionDirection;
            kick=new Vector2(dir.x*mirror/size.x,dir.z/size.y)*(strike*impulse);
            if(reset)beat=seed;
            beat=(beat+dt*(.106f+.059f*speed+.062f*load))%Tau;
            PrepareStep(size.x);
            for(int j=0;j<=N;j++)
            for(int i=0;i<=N;i++)
            {
                float x=(i/(float)N-.5f)*mirror,h=j/(float)N;
                Vector2 shift;
                switch(entity.Role)
                {
                    case 0:shift=Blade(x,h);break;
                    case 1:shift=Shield(x,h);break;
                    case 2:shift=Hunter(x,h);break;
                    case 3:shift=Sniper(x,h);break;
                    case 4:shift=Mender(x,h);break;
                    case 5:shift=Breaker(x,h);break;
                    case 6:shift=Mortar(x,h);break;
                    case 7:shift=Tomb(x,h);break;
                    case 8:shift=Truth(x,h);break;
                    case 9:shift=Jellyfish(x,h);break;
                    case 10:shift=Crow(x,h);break;
                    case 11:shift=Cycle(x,h);break;
                    default:shift=World(x,h);break;
                }
                // Recoil at the shoulders. Planted feet keep their contacts.
                float weight=entity.Role==3||entity.Role==8||entity.Role>=9?1:Ramp(.94f,.45f,h);
                shift+=kick*weight;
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
            // Sample after the inversion guard so attachments and skin agree.
            if(entity.Role==8)CrownOffset=OffsetAt(5,16,size);
            if(entity.Role==6)SocketOffset=OffsetAt(10,9,size);
            if(entity.Role==3||entity.Role==6)
            {
                var at=EntityVisuals.EmitterPoint(entity.Role,view);
                var row=RoundToInt((.5f-at.y)*N);
                var column=RoundToInt((.5f+at.x)*N);
                EmitterOffset=OffsetAt(row,column,size);
            }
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
            float leg=Ramp(-.115f,.12f,x);
            float contact=Ramp(.46f,.805f,h);
            float lift=Lerp(liftLeft,liftRight,leg);
            float paw=side?1-leg:1;
            float crouch=.011f*breath-.076f*load;
            float chest=1-contact;
            return Feet(leg,.051f+.024f*paw)*contact+new Vector2(
                -speed*contact*.016f*lift*paw+
                chest*(side?-.018f*speed-.015f*rock:.034f*rock)+.024f*load*paw,
                chest*(crouch-.021f*settle+rock*x*.11f)
                +load*contact*paw*.073f);
        }

        Vector2 Tomb(float x,float h)
        {
            float a=Abs(x);
            float left=Ramp(-.131f,.131f,x);
            float arm=side?Ramp(.07f,-.11f,x):Ramp(.08f,.225f,a);
            float reach=Ramp(.44f,.80f,h);
            float foot=Ramp(.58f,.84f,h);
            float lift=Lerp(liftLeft,liftRight,left);
            float step=reach*(side?1:arm);
            float body=(.009f*Sin(clock*.069f)-.051f*load-.016f*settle)*(1-foot);
            float sway=(side?-.018f:.032f)*rock*(1-reach);
            float chain=side?Ramp(-.19f,-.11f,x)*Ramp(.03f,-.05f,x):Ramp(.30f,.36f,a);
            return Feet(left,.054f)*step+new Vector2(sway+step*speed*(left*2-1)*.014f*lift
                    +chain*foot*(.009f*Sin(clock*.092f)+speed*.029f*Sin(stride*Tau-1.75f*h)),
                body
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
            float stroke=beat+.18f*Cos(beat)-.74f*span-.82f*feather;
            float theta=(.31f+.109f*speed)*flight*(1-.88f*attack)*Sin(stroke)+.16f*load;
            float sn=Sin(theta),cs=Cos(theta);
            float tail=Ramp(.56f,.89f,h)*Ramp(.235f,.12f,a);
            float chest=-.024f*Sin(beat-.45f)*flight-.036f*(1-flight);
            float hinge=Clamp(.39f-h,-.095f,.14f);
            return Follow(.067f*tail)+new Vector2(
                s*wing*(reach*(cs-1)-hinge*sn*.8f-tuck+.045f*load)
                +tail*.023f*Sin(beat-.9f-3*h)*flight,
                chest+wing*(reach*sn+hinge*(cs-1)-tuck)
                +feather*.032f*Cos(beat-3*h)*flight+tail*.025f*Cos(beat-2*h)*flight);
        }

        internal float CrownBeat=>clock*.025f;
        internal Vector3 CrownOffset {get;private set;}
        internal Vector3 SocketOffset {get;private set;}
        internal Vector3 EmitterOffset {get;private set;}
        internal bool Facing(Rot4 direction)=>facing==direction.AsInt;
        Vector3 OffsetAt(int row,int column,Vector2 size)
            => points[row*(N+1)+column] - new Vector3((column/(float)N-.5f)*size.x,0,(.5f-row/(float)N)*size.y);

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
                +head*.014f*Sin(clock*.046f),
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
            var press=sweep*(attack*.056f*(1-sole));
            float wave=Sin(clock*.1116f-6*x-3*h);
            return press+new Vector2(
                sole*(.019f*drive+.008f*Sin(breath-9*x)-.045f*speed*Cos(ripple)*drift.x*mirror)+s*edge*.015f*Cos(breath)
                +tentacle*s*(.05f*load+.031f*wave),
                sole*(.043f*Max(0,drive)+.012f*Cos(breath-8*x)-.046f*speed*Cos(ripple)*drift.z)
                +(1-sole)*(.021f*Sin(breath-3*h)-.019f*speed*Cos(Tau*stride))
                +tentacle*(.056f*wave+.081f*attack+.06f*load)
                +edge*.024f*Sin(breath+7*x)-load*.043f*(1-sole));
        }

        Vector2 World(float x,float h)
        {
            float a=Abs(x);
            float skirt=Ramp(.35f,.95f,h);
            float pulse=clock*.067f;
            float jet=Sin(pulse);
            float curl=Sin(clock*.084f-6*h+10*x);
            float ground=1-flight;
            float foot=Sin(stride*Tau+9*x);
            float bell=1-Ramp(.25f,.63f,h);
            return Follow(skirt*.093f*flight)+new Vector2(
                x*bell*(.059f*jet+.092f*load)
                +skirt*(.033f*curl+.018f*Sin(pulse-8*h)+ground*speed*(.018f*foot-.042f*Cos(stride*Tau+9*x)*drift.x*mirror)),
                flight*.038f*Sin(pulse-.95f)+bell*(.025f*Cos(pulse)-load*.067f)
                +skirt*(.033f*Sin(pulse-5*h+11*x)+.029f*jet*flight
                    +ground*(.049f*speed*Max(0,foot)+.046f-.042f*speed*Cos(stride*Tau+9*x)*drift.z))
                +a*load*.048f);
        }
    }
}
