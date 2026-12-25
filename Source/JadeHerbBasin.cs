using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Keep RimWorld's planting, work priorities, temperature, daylight cycle,
    // power loss damage and harvest logic. Only these three crops know the basin.
    [StaticConstructorOnStartup]
    public sealed class Plant_JadeHerb : Plant
    {
        private static readonly Material WaterShadow = MaterialPool.MatFrom("Things/Skyfaller/SkyfallerShadowCircle",
            ShaderDatabase.Transparent, new Color(.05f,.32f,.3f,.55f));
        private static readonly Material Ripples = MaterialPool.MatFrom("Yunjianzi/Lianyan/RippleEcho", ShaderDatabase.Transparent);
        private Building_JadeHerbBasin Basin => Spawned ? Position.GetEdifice(Map) as Building_JadeHerbBasin : null;
        public override float GrowthRate => base.GrowthRate * (Basin?.Rate ?? 1f);
        public override void Print(SectionLayer layer)
        {
            if (Basin == null)
            {
                base.Print(layer);
                return;
            }
            // Keep the roots on the water as the leaf canopy grows upwards.
            float size = Mathf.Lerp(.32f, .64f, Growth);
            var center = this.TrueCenter();
            // Both the water and the crop use LowPlant. Reserve depth above the
            // basin's sloped quad for the shadow and waterline before the stem.
            center.y += .022f;
            center.z -= .05f;
            float width = size * .84f;
            Printer_Plane.PrintPlane(layer, center.WithYOffset(-.010f), new Vector2(width, width*.35f), WaterShadow, topVerticesAltitudeBias:0f);
            Printer_Plane.PrintPlane(layer, center.WithYOffset(-.006f), new Vector2(width*1.25f, width*.56f), Ripples, topVerticesAltitudeBias:0f);
            center.z += .45f * size;
            var colors = new Color32[4];
            PlantUtility.SetWindExposureColors(colors, this);
            void PrintLayer(Graphic graphic, Vector3 pos)
            {
                Verse.Graphic.TryGetTextureAtlasReplacementInfo(graphic.MatSingleFor(this), def.category.ToAtlasGroup(),
                    false, false, out var material, out var uvs, out _);
                Printer_Plane.PrintPlane(layer, pos, new Vector2(size, size), material, 0f, false, uvs, colors, .1f, this.HashOffset() % 1024);
            }
            PrintLayer(Graphic, center);
            if (Position.GetSnowDepth(Map) > .8f && SnowOverlayGraphic != null)
                PrintLayer(SnowOverlayGraphic, center.WithYOffset(.0003658537f));
        }
        public override string GrowthRateCalcDesc
        {
            get
            {
                var basin = Basin;
                return basin == null ? base.GrowthRateCalcDesc :
                    (base.GrowthRateCalcDesc + "\n青玉灵药槽  × " + basin.Rate.ToString("0.##")).TrimStart();
            }
        }
    }

    public sealed class Building_JadeHerbBasin : Building_PlantGrower
    {
        internal int Banners
        {
            get
            {
                int count = 0;
                foreach (var t in Map.listerThings.ThingsOfDef(YunjianziOptionalBuildingDefs.Banner))
                    if (t.Faction == Faction.OfPlayer && t.Position.InHorDistOf(Position, CompJadeSpring.PoolRadius)
                        && GenSight.LineOfSight(Position, t.Position, Map, true) && ++count == 4) break;
                return count;
            }
        }
        internal float Rate => !Spawned || !CanAcceptSowNow() ? 0 :
            1f + .1f * Map.GetComponent<JadeCourtyards>().Realm + .05f * Banners + SpringLink.At(this).Growth;

        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            if (!Spawned) return text;
            if (!CanAcceptSowNow()) return text + "\n灵药槽断电，作物正在枯萎";
            var link = SpringLink.At(this);
            return text + $"\n灵养加速  +{(Rate - 1f).ToStringPercent()}  ·  {link.Name}" +
                $"\n境界 +{Map.GetComponent<JadeCourtyards>().Realm * 10}%   旗帜 +{Banners * 5}%   池仪 +{link.Growth.ToStringPercent()}";
        }
    }
}
