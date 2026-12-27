using System;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        // -YJZSlotAudit uses a disposable copy of the equipped training save.
        static int oldHatId,oldDroneId,oldCaseId,oldOrbId;
        static bool ArtifactSlotAudit()
        {
            if(phase==0){Reload(5200,"PracticeBladeLoadout");return false;}
            Bind();
            var gear=pawn.apparel;
            var sword=Def("YJZ_Apparel_CloudSwordArray");
            var orb=Def("YJZ_Apparel_SanyuanMiyi");
            var hat=Def("Milira_SunHat");
            var drone=Def("Milira_CombatDrone_EMPLauncher");
            bool Worn(int id)=>gear.WornApparel.Any(a=>a.thingIDNumber==id);
            bool Safe(ThingDef d,int id)=>map.listerThings.ThingsOfDef(d).Any(a=>a.thingIDNumber==id)
                || pawn.inventory.innerContainer.Any(a=>a.thingIDNumber==id);
            if(phase==5201){
                Check(Worn(oldCaseId) && Worn(oldOrbId) && Safe(hat,oldHatId) && Safe(drone,oldDroneId),
                    "legacy stacked gear returned intact, both artifacts remain");
                Check(c.WornRobe!=null && gear.WornApparel.Count(a=>YunjianziDaoArtifacts.IsSecondary(a.def))==2,
                    "robe and two attuned artifacts survive legacy load");
                Save(5202,"PracticeSlotsClean");return false;
            }
            if(phase==5202){
                Check(Worn(oldCaseId) && Worn(oldOrbId) && Safe(hat,oldHatId) && Safe(drone,oldDroneId),
                    "second load does not disturb legal equipment");
                return true;
            }

            Apparel New(ThingDef d)=>(Apparel)ThingMaker.MakeThing(d,d.MadeFromStuff?GenStuff.DefaultStuffFor(d):null);
            bool Compatible(ThingDef a,ThingDef b)=>ApparelUtility.CanWearTogether(a,b,pawn.RaceProps.body)
                && ApparelUtility.CanWearTogether(b,a,pawn.RaceProps.body);
            bool Excludes(ThingDef a,ThingDef b)=>!ApparelUtility.CanWearTogether(a,b,pawn.RaceProps.body)
                && !ApparelUtility.CanWearTogether(b,a,pawn.RaceProps.body);
            var box=gear.WornApparel.Single(a=>a.def==sword);
            var stars=gear.WornApparel.FirstOrDefault(a=>a.def==orb)??New(orb);
            if(stars.Wearer!=pawn)gear.Wear(stars);
            var otherIds=gear.WornApparel.Where(a=>a!=box && a!=stars).Select(a=>a.thingIDNumber).ToArray();
            var all=DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>d.IsApparel).ToArray();
            var drones=all.Where(d=>d.defName.StartsWith("Milira_CombatDrone_") || d.defName=="Milira_Drone_Capacitor").ToArray();
            var hats=all.Where(d=>d.defName.StartsWith("Milira_") && d.apparel.layers.Contains(ApparelLayerDefOf.Overhead) &&
                d.apparel.bodyPartGroups.Any(g=>g.defName=="FullHead" || g.defName=="UpperHead")).ToArray();
            var secondary=all.Where(YunjianziDaoArtifacts.IsSecondary).ToArray();
            Check(Compatible(sword,orb) && c.WearingCloudSwordArray && c.Sanyuan!=null &&
                secondary.Length==5 && secondary.All(d=>Compatible(d,sword) && Compatible(d,orb)),"two primary artifacts coexist with all five path slots");
            Check(drones.Length>=12 && drones.All(d=>Excludes(sword,d) && Compatible(orb,d)),
                drones.Length+" Milira drones conflict only with sword case");
            Check(hats.Contains(hat) && hats.Contains(Def("Milira_ValkyrHelmet")) &&
                hats.All(d=>Excludes(orb,d) && Compatible(sword,d)),hats.Length+" hats and helmets conflict only with Sanyuan");
            Check(Compatible(sword,Def("Apparel_ShieldBelt")) && Compatible(orb,Def("Milira_Glasses")),
                "waist belts and eyewear retain separate slots");
            Check(string.IsNullOrEmpty(stars.WornGraphicPath) && string.IsNullOrEmpty(box.WornGraphicPath),
                "no automatic hat or backpack graphic");

            var sun=New(hat);var emp=New(drone);
            gear.Wear(sun);
            Check(sun.Wearer==pawn && stars.Spawned && c.Sanyuan==null && c.WearingCloudSwordArray,"hat replaces only Sanyuan");
            gear.Wear(emp);
            Check(emp.Wearer==pawn && box.Spawned && !c.WearingCloudSwordArray && sun.Wearer==pawn,"drone replaces only sword case");
            gear.Wear(stars);
            Check(sun.Spawned && emp.Wearer==pawn && c.Sanyuan!=null,"Sanyuan replaces only hat");
            gear.Wear(box);
            Check(emp.Spawned && c.WearingCloudSwordArray && c.Sanyuan!=null && otherIds.All(Worn),"case replaces only drone, original outfit intact");

            WardRealm(5);c.ClearDaoChoices();c.LearnFixture(YunjianziSkills.Tread,YunjianziSkills.WindSign);
            gear.Wear(New(Def("YJZ_Apparel_WaterJade")));gear.Wear(New(Def("YJZ_Apparel_WindBell")));
            Check(gear.WornApparel.Count(a=>YunjianziDaoArtifacts.IsSecondary(a.def))==2 &&
                c.WearingCloudSwordArray && c.Sanyuan!=null && otherIds.All(Worn),"water and wind equipped alongside both primary artifacts");

            // Pre-change saves could contain two items on the same slot. Bypass Wear only to build that fixture.
            void Stack(Apparel item){
                item.DeSpawn();
                if(!gear.GetDirectlyHeldThings().TryAdd(item,false))throw new Exception("legacy fixture");
            }
            Stack(sun);gear.Lock(sun);YunjianziDaoArtifacts.ResolveLegacySlots(pawn);
            Check(sun.Wearer==pawn && gear.IsLocked(sun) && stars.Spawned && c.WearingCloudSwordArray,
                "locked headgear takes precedence on legacy load");
            gear.Unlock(sun);gear.Wear(stars);
            Stack(sun);Stack(emp);
            oldHatId=sun.thingIDNumber;oldDroneId=emp.thingIDNumber;oldCaseId=box.thingIDNumber;oldOrbId=stars.thingIDNumber;
            Check(Worn(oldHatId) && Worn(oldDroneId) && Worn(oldCaseId) && Worn(oldOrbId),"stacked fixture ready");
            Save(5201,"PracticeSlotsLegacy");return false;
        }
    }
}
