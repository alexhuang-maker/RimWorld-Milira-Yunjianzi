using System;
namespace Yunjianzi
{
    public static class TruthRules
    {
        public const float RadiusMultiplier = 2f;
        public static bool Outside(float dx, float dz, float radius) => dx*dx+dz*dz > radius*radius;
        // Only incoming segments are blocked; a fast projectile may cross the entire dome in one tick.
        public static bool Crosses(float ax,float az,float bx,float bz,float radius)
        {
            if(!Outside(ax,az,radius))return false;
            float dx=bx-ax,dz=bz-az,l=dx*dx+dz*dz;
            if(l<=0)return false;
            float t=Math.Max(0,Math.Min(1,-(ax*dx+az*dz)/l));
            return !Outside(ax+t*dx,az+t*dz,radius);
        }
        public static float Absorb(ref float shield,float damage,float multiplier)
        {
            float used=Math.Min(shield,damage*multiplier);
            shield=Math.Max(0,shield-used);
            return Math.Max(0,damage-used/multiplier);
        }
    }
}
