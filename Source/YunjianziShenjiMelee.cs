using Verse;

namespace Yunjianzi
{
    public sealed class ShenjiMeleeArmorExtension : DefModExtension
    {
        public float shieldCapacityMultiplier = 1f;
    }

    public sealed partial class CompYunjianziShenji
    {
        public float MeleeArmorShieldMultiplier
        {
            get
            {
                float multiplier = 1f;
                if (Pawn?.apparel == null) return multiplier;
                foreach (var apparel in Pawn.apparel.WornApparel)
                {
                    var extension = apparel.def.GetModExtension<ShenjiMeleeArmorExtension>();
                    if (extension != null && YunjianziShenjiGearPolicy.Allows(apparel.def, Pawn))
                        multiplier = UnityEngine.Mathf.Max(multiplier, extension.shieldCapacityMultiplier);
                }
                return multiplier;
            }
        }
    }
}
