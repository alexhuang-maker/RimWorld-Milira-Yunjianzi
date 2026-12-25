using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    // A row is a quote for a specific set of stored items. A shared def is insufficient
    // for equipment: even two shirts of one grade can have different cloth and wear.
    internal sealed class RobeLot
    {
        internal readonly ThingDef Def;
        internal readonly int Count;
        internal readonly bool Gear;
        internal readonly string Label;
        internal readonly int School;
        internal readonly Thing[] Items;
        internal readonly QualityCategory? Quality;
        internal readonly float Price;
        private readonly (ThingDef def,ThingDef stuff,QualityCategory? grade,int hp,float price,string label) key;

        private static (ThingDef def,ThingDef stuff,QualityCategory? grade,int hp,float price,string label) Key(Thing t)
        {
            if (!RobeOffering.Equipment(t.def)) return (t.def,null,null,0,0,null);
            QualityCategory? grade=t.TryGetQuality(out var quality) ? quality : (QualityCategory?)null;
            return (t.def,t.Stuff,grade,t.HitPoints,t.MarketValue,t.LabelNoCount);
        }

        internal RobeLot(ThingDef def, IEnumerable<Thing> items=null)
        {
            Def=def;
            Gear=RobeOffering.Equipment(def);
            School=RobeOffering.School(def);
            Items=items?.ToArray() ?? Array.Empty<Thing>();
            Count=Items.Sum(t=>t.stackCount);
            if (Gear && Count>0)
            {
                key=Key(Items[0]);
                Quality=key.grade;
                Price=key.price;
            }
            Label=key.label ?? def.label ?? def.defName;
        }

        internal static List<RobeLot> Inventory(Pawn pawn) => RobeOffering.Stored(pawn)
            .GroupBy(Key).Select(g=>new RobeLot(g.Key.def,g)).ToList();
        internal bool Matches(Thing t) => Key(t).Equals(key);
        internal int Rate => RobeOffering.ReturnPercent(Quality ?? QualityCategory.Normal);
        internal string Grade => Quality?.GetLabel() ?? "无品质";
        internal int Unit(int group,int limit) => Gear && Count>0
            ? RobeOffering.GearValue(Price,Rate) : RobeOffering.Value(Def,group,limit);
    }

    internal static class RobeOffering
    {
        internal static bool Pill(ThingDef d) => d.defName is AlchemyPillEffect.Lingqi or AlchemyPillEffect.Daoyuan
            or AlchemyPillEffect.Guiyuan or AlchemyPillEffect.Xumai or AlchemyPillEffect.Ningshen or AlchemyPillEffect.Zuowang;
        internal static bool GardenHarvest(ThingDef d) => d.defName is "YJZ_CloudGrain" or "YJZ_MoonBloom" or "YJZ_Lingzhi";
        private static bool Under(ThingDef d, params string[] categories)
        {
            if (d.thingCategories==null) return false;
            foreach(var category in d.thingCategories)
                for(var c=category; c!=null; c=c.parent)
                    if(categories.Contains(c.defName)) return true;
            return false;
        }

        // A beer bottle or a wood log has melee tools but is still a consumable or material.
        internal static bool Equipment(ThingDef d) => d.IsApparel || (d.IsWeapon &&
            d.equipmentType==EquipmentType.Primary && !d.IsStuff && d.ingestible==null);
        // Equipment has no affinity. Current market value already includes stuff, wear and quality.
        internal static int ReturnPercent(QualityCategory quality) => quality switch
        {
            QualityCategory.Awful => 10,
            QualityCategory.Poor => 15,
            QualityCategory.Normal => 25,
            QualityCategory.Good => 40,
            QualityCategory.Excellent => 55,
            QualityCategory.Masterwork => 75,
            QualityCategory.Legendary => 100,
            _ => 25
        };
        internal static int GearValue(float price,int percent) =>
            Mathf.RoundToInt(Mathf.Clamp(price*4f*percent/100f,1f,250000f));

        // Zero denotes equipment, accepted at the same rate by every style.
        internal static int School(ThingDef d)
        {
            if (Equipment(d)) return 0;
            if (Pill(d)) return 3;
            if (GardenHarvest(d)) return 2;
            switch (d.defName)
            {
                case "YJZ_Item_HeavenSpring": return 1;
                case "YJZ_Item_VineScale": return 2;
                case "Gold": case "Silver": case "Jade": case "Shard":
                case "Milira_ShroudCrystal": case "Milira_Feather_gold":
                case "Milira_EdificationFeather": case "Milira_ResonatorCore":
                case "Milira_FurnaceCoreModel": case "Milira_StarshipBattery":
                case "Milira_SolarCrystal":
                case "YJZ_Item_CloudBrocade": case "Luciferium": case "Neutroamine": return 3;
                case "Milira_SplendidSteel": case "Milira_SunPlateSteel":
                case "ReinforcedBarrel": case "YJZ_TrueJadeSteel": case "ComponentIndustrial": case "ComponentSpacer": case "Steel": case "Plasteel": return 1;
                case "Drug_Psilocap": case "Wort": case "Ambrosia": case "Milira_SunLightFruit":
                case "WoodLog": case "Cloth": case "DevilstrandCloth": case "MedicineHerbal": return 2;
            }
            if (d.defName.StartsWith("Milian_NamePlate_",StringComparison.Ordinal)) return 3;
            if (d.defName.EndsWith("Seed",StringComparison.Ordinal) || Under(d,"PlantFoodRaw","Foods","Textiles","Leathers","Wools","PlantMatter")) return 2;
            if (d.IsDrug || d.IsMedicine || Under(d,"BodyParts","Techprints","Skilltrainers","Drugs","Medicine")) return 3;
            if (d.defName.StartsWith("MilianFitting_",StringComparison.Ordinal) || d.stuffProps?.categories?.Any(s=>s.defName=="Metallic" || s.defName=="Stony")==true ||
                Under(d,"StoneBlocks","Chunks","ResourcesRaw","Manufactured")) return 1;
            if (d.ingestible!=null || d.stuffProps!=null) return 2;
            return 3;
        }
        internal static bool Permitted(ThingDef d)
        {
            if(d.defName=="YJZ_Item_FoldedCloudRobe" || d.defName=="HumanOvum" || d.defName=="HumanEmbryo" || d.defName=="Skull") return false;
            if(d.category!=ThingCategory.Item || !d.destroyable || !d.EverHaulable || d.IsCorpse ||
                d.IsBlueprint || d.IsFrame || typeof(MinifiedThing).IsAssignableFrom(d.thingClass) ||
                Under(d,"EggsFertilized","Corpses","Buildings","Books","BodyParts")) return false;
            if (Equipment(d))
            {
                if (d.destroyOnDrop || d.tradeability==Tradeability.None ||
                    YunjianziShenjiApparelPolicy.IsIntrinsicApparel(d) ||
                    d.defName is "YJZ_Weapon_Zhuxie" or "YJZ_Apparel_YunjianRobe" or
                        "YJZ_Apparel_CloudSwordArray" or "YJZ_Apparel_SanyuanMiyi" or "YJZ_Apparel_JiuxiaoXianxu" or
                        "YJZ_Apparel_WaterJade" or "YJZ_Apparel_WindBell" or "YJZ_Apparel_WishNecklace" or "YJZ_Apparel_FireGourd")
                    return false;
                return d.BaseMarketValue>0;
            }
            if ((d.IsWeapon && !d.IsStuff && d.ingestible==null) || Under(d,"Weapons","Apparel")) return false;
            if(Pill(d) || Refined(d) || GardenHarvest(d) || d.defName=="Milira_FurnaceCoreModel") return true;
            return d.stackLimit>1 && d.tradeability!=Tradeability.None && d.BaseMarketValue>0;
        }
        internal static bool Usable(Pawn p,Thing t)
        {
            if(!t.Spawned || t.Map!=p.Map || t.stackCount<1 || !t.IsInAnyStorage() || !Permitted(t.def) ||
                !t.questTags.NullOrEmpty() || t.IsForbidden(p) || t.Position.Fogged(p.Map) ||
                t.Map.reservationManager.IsReserved(t) || t.IsBurning() ||
                t.TryGetComp<CompLegacyBrocade>()?.Pending==true || t.GetRotStage()!=RotStage.Fresh) return false;
            if (Equipment(t.def) && (t.StyleSourcePrecept is Precept_Relic || CompBiocodable.IsBiocoded(t) ||
                t is Apparel { Wearer:not null } || !(t.MarketValue>0))) return false;
            return p.CanReserveAndReach(t,PathEndMode.ClosestTouch,Danger.Some);
        }
        internal static bool Refined(ThingDef d) => YunjianziSkills.IsRobeMaterial(d.defName);
        internal static int Guarantee(ThingDef d,int group,int limit,RobePath path,int count)
        {
            if(limit<30 || !Refined(d) || (group!=0 && group!=School(d)))return 0;
            return Math.Min(count,Math.Max(0,limit-path.picks.Count-path.finePicks-path.Returned));
        }
        internal static int Value(ThingDef d,int group,int limit=50)
        {
            // An absent catalogue item has only a reference price for normal quality.
            if (Equipment(d)) return GearValue(d.BaseMarketValue,ReturnPercent(QualityCategory.Normal));
            float price = Refined(d) ? (limit>=30 ? 1200f : 500f) : d.BaseMarketValue;
            float affinity=group==0 || School(d)==group ? 1f : .25f;
            return Mathf.Clamp(Mathf.RoundToInt(price*4*affinity),1,250000);
        }
        internal static List<Thing> Stored(Pawn p) =>
            p.Map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver)
                .Where(t=>Usable(p,t)).OrderBy(t=>t.Position.DistanceToSquared(p.Position)).ToList();

        internal static int Capacity(CompCloudWardrobe robe,ThingDef d) =>
            Equipment(d) ? 0 : Capacity(robe.Active,robe.Limit,Value(d,robe.Group,robe.Limit));
        internal static int Capacity(RobePath path,int limit,int unit) =>
            Math.Max(0,(RobePath.Cost(limit)-path.xp+unit-1)/unit);

        internal static bool Consume(Pawn pawn,CompCloudWardrobe robe,int cut,ThingDef def,int count,RobeLot quote=null)
        {
            if (!robe.CanUse(pawn) || robe.Cut!=cut || count<1 || !Permitted(def)) return false;
            bool gear=Equipment(def);
            if (gear && (quote==null || quote.Def!=def || count>quote.Count)) return false;
            int unit=gear ? quote.Unit(robe.Group,robe.Limit) : Value(def,robe.Group,robe.Limit);
            if (count>Capacity(robe.Active,robe.Limit,unit)) return false;

            // Check the complete selection before destroying anything. Never fill a missing
            // piece from another row or a replacement that arrived after confirmation.
            List<Thing> stacks;
            if (gear)
            {
                stacks=new List<Thing>();
                int needed=count;
                foreach (Thing item in quote.Items)
                {
                    if (!Usable(pawn,item) || !quote.Matches(item)) return false;
                    stacks.Add(item);
                    needed-=item.stackCount;
                    if (needed<=0) break;
                }
            }
            else stacks=pawn.Map.listerThings.ThingsOfDef(def).Where(t=>Usable(pawn,t))
                .OrderBy(t=>t.Position.DistanceToSquared(pawn.Position)).ToList();
            if(stacks.Sum(t=>t.stackCount)<count) return false;
            int left=count;
            foreach(var t in stacks)
            {
                int n=Math.Min(left,t.stackCount);
                t.SplitOff(n).Destroy(DestroyMode.Vanish);
                left-=n;
                if(left==0) break;
            }
            if(robe.seed==0) robe.seed=robe.parent.thingIDNumber;
            robe.Active.finePicks+=Guarantee(def,robe.Group,robe.Limit,robe.Active,count);
            robe.Active.xp=Math.Min(RobePath.Cost(robe.Limit),robe.Active.xp+unit*count);
            return true;
        }
    }
}
