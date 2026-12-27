using UnityEngine;
using static UnityEngine.Mathf;

namespace Yunjianzi
{
    // Coordinates in the authored atlas: x increases right, h increases down.
    // Both side views use a left-facing skeleton. The renderer mirrors it once.
    internal sealed partial class EntityPose
    {
        float liftLeft,liftRight,plantLeft,plantRight,rock,settle,breath;

        void PrepareStep(float width)
        {
            float phase=stride*Tau;
            float opposite=(stride+.5f)%1;
            float wave=Sin(phase);
            liftLeft=wave<0?wave*wave:0;
            liftRight=wave>0?wave*wave:0;
            plantLeft=(.25f-stride+Ramp(.5f,1,stride))*pace/width;
            plantRight=(.25f-opposite+Ramp(.5f,1,opposite))*pace/width;
            rock=wave*speed;
            settle=Cos(phase*2-.35f)*speed;
            breath=Sin(clock*.078f);
        }

        Vector2 Feet(float blend,float height)
        {
            float drive=Lerp(plantLeft,plantRight,blend);
            float lift=Lerp(liftLeft,liftRight,blend)*height;
            return new Vector2(drive*drift.x*mirror,drive*drift.z+lift)*speed;
        }

        // The blade hangs outside the stone skirt. Draw it back first, then
        // follow the shoulder through the cut as the other foot takes weight.
        Vector2 Blade(float x,float h)
        {
            float edge=back?x:-x;
            float arm=Ramp(.055f,.24f,edge)*Ramp(.31f,.62f,h);
            float sole=Ramp(.58f,.88f,h)*(1-arm);
            float pull=.055f*load-.083f*strike;
            var hips=new Vector2((side?-.017f:.026f)*rock+.011f*breath,
                                .009f*breath-.016f*settle-.052f*load);
            var wrist=new Vector2((back?-1:1)*(pull-.035f*rock),
                                  .056f*load-.046f*strike+.013f*Sin(clock*.078f-1));
            return Vector2.Lerp(hips,Feet(Ramp(-.091f,.094f,x),.061f),sole)+arm*wrist;
        }

        // Keep the shield as a slab. Only the legs behind its edges step.
        Vector2 Shield(float x,float h)
        {
            float exposed=side?Ramp(-.18f,.1f,x):back?1:Ramp(.14f,.255f,Abs(x));
            float leg=exposed*Ramp(.48f,.84f,h);
            float brace=attack*Ramp(.91f,.22f,h);
            var slab=new Vector2(.014f*rock+(side?.046f*brace:0),
                                .006f*breath-.013f*settle-.044f*brace);
            return Vector2.Lerp(slab,Feet(Ramp(-.14f,.14f,x),.054f),leg);
        }

        // The hooks alternately catch the ground, then pinch on impact.
        Vector2 Hunter(float x,float h)
        {
            float arc=side?Ramp(.10f,-.18f,x):Ramp(.045f,.23f,Abs(x));
            float claw=arc*Ramp(.32f,.72f,h);
            float leg=Ramp(-.13f,.13f,x);
            var strideOffset=Feet(leg,.077f);
            float close=.075f*strike+.008f*breath;
            var hooks=new Vector2(side?-close:-(x/.32f)*close,
                                  -.047f*strike+.016f*rock*x);
            var chest=new Vector2(.024f*rock,.012f*breath-.026f*settle+.029f*strike);
            return Vector2.Lerp(chest,strideOffset,Ramp(.37f,.73f,h))+claw*hooks;
        }

        // The aiming eye steadies while the hand and tail continue drifting.
        Vector2 Sniper(float x,float h)
        {
            float hang=Ramp(.31f,.85f,h);
            float hand=Ramp(.055f,.22f,Abs(x))*Ramp(.29f,.57f,h);
            float tail=hang*(1-hand);
            float pulse=clock*.068f;
            float bob=.029f*Sin(pulse)*(1-.88f*load);
            return Follow(.085f*hang)+new Vector2(
                tail*.035f*Sin(pulse-5*h)+hand*Sign(x)*(.018f*breath+.032f*load),
                bob+tail*.021f*Cos(pulse-4*h)+hand*(.025f*Sin(pulse+Sign(x))+.033f*load));
        }

        // Weight travels from one root to the next. The two plates around the
        // heart open during the actual healing link, leaving its base planted.
        Vector2 Mender(float x,float h)
        {
            float foot=Ramp(.62f,.87f,h);
            float guard=Ramp(.06f,.24f,Abs(x))*Ramp(.58f,.26f,h);
            float pulse=Sin(clock*.095f);
            var stem=new Vector2(.018f*rock,.01f*pulse-.013f*settle+.032f*load);
            var root=Feet(Ramp(-.13f,.13f,x),.048f);
            root.x+=.013f*Sin(stride*Tau-9*x)*speed;
            return Vector2.Lerp(stem,root,foot)
                +guard*new Vector2(Sign(x)*(.013f*pulse+.048f*load),.014f*load);
        }

        Vector2 Mortar(float x,float h)
        {
            float aperture=Ramp(.50f,.18f,h);
            float breathe=.008f*breath;
            return new Vector2(.013f*rock+x*aperture*(.079f*load-.053f*strike),
                breathe-.011f*settle-.028f*load+aperture*(.044f*load-.039f*strike));
        }

        // A short contraction lifts the bell, then a travelling bend reaches
        // the tips. A collapsed mother uses a separate, grounded atlas.
        Vector2 Jellyfish(float x,float h)
        {
            if(flight==0)return Vector2.zero;
            float pulse=clock*.067f;
            float tendril=Ramp(.33f,.85f,h);
            float jet=Sin(pulse+.22f*Cos(pulse));
            float wave=pulse-5*h+6*x;
            return flight*(Follow(.093f*tendril)+new Vector2(
                -.065f*x*jet*(1-tendril)+tendril*(.032f*Sin(wave)+.012f*Cos(2*wave)),
                .035f*Sin(pulse-.88f)+.011f*jet+tendril*.024f*Cos(wave)));
        }
    }
}
