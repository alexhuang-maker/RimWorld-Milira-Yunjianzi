using System.IO;
using System.Linq;
using System.Xml.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static bool SwordAutoAudit()
        {
            const string save="PracticeSwordAuto";
            var def=YJZDefOf.YJZ_Apparel_CloudSwordArray;
            if(phase==64)
            {
                WardRealm(4);c.AddCultivation(c.Missing,false);
                Perk(YunjianziSkills.BlinkStrike);
                Perk(YunjianziSkills.SwordShadowsI);
                Move(pawn,Cell(0,16));
                pawn.drafter.Drafted=false;
                pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(def),true);
                Check(c.WearingCloudSwordArray && c.WorkArray!=null && c.ShadowCount>=8,"equipped array and sword technique");
                GameDataSaveLoader.SaveGame(save);
                // Simulate a pre-change item whose owner turned off assistance.
                string file=Path.Combine(Folder,"Saves",save+".rws");
                var xml=XDocument.Load(file,LoadOptions.PreserveWhitespace);
                var item=xml.Descendants("def").Single(e=>e.Value==def.defName && e.Parent.Element("id")!=null).Parent;
                Check(item.Element("yjzSwordWork")==null,"new items have no stored off switch");
                item.Add(new XElement("yjzSwordWork","False"));
                xml.Save(file,SaveOptions.DisableFormatting);
                Reload(65,save);return false;
            }

            if(frame==13)
            {
                Find.Selector.ClearSelection();Find.Selector.Select(pawn);
                Find.CameraDriver.SetRootPosAndSize(pawn.DrawPos,7f);Messages.Clear();
            }
            if(frame==27)ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"sword-auto.png"));
            if(frame<34)return false;
            var labels=pawn.GetGizmos().OfType<Command>().Select(g=>g.defaultLabel??"").ToArray();
            Check(!labels.Any(t=>t.Contains("御剑助工") || t.Contains("剑影齐指")) &&
                labels.Any(t=>t.Contains("缩地御剑")) && labels.Any(t=>t.Contains("唤剑")),"retired buttons absent and other sword commands intact");
            var at=Cell(2,16);
            map.terrainGrid.SetTerrain(at,DefDatabase<TerrainDef>.GetNamed("Concrete"));
            map.areaManager.Home[at]=true;
            var dirt=(Filth)GenSpawn.Spawn(ThingMaker.MakeThing(Def("Filth_Dirt")),at,map);
            At(Now+660);
            for(int i=0;i<120 && !dirt.Destroyed;i++){At(Now+6);c.WorkArray.WorkTick(c);}
            Check(dirt.Destroyed,"old disabled array resumes work without player input");
            var one=WardAttacker(8,16);
            var two=WardAttacker(-8,16);
            At(Now+12);while(!pawn.IsHashIntervalTick(12))At(Now+1);
            c.CompTick();
            var blades=map.listerThings.ThingsOfDef(YJZDefOf.YJZ_Projectile_SwordShadow).OfType<ThingYunjianziSwordShadow>().ToList();
            Check(blades.Count==c.ShadowCount,"automatic deployment with no manual focus");
            var target=HarmonyLib.AccessTools.Field(typeof(ThingYunjianziSwordShadow),"target");
            Check(blades.Any(s=>target.GetValue(s)==one) && blades.Any(s=>target.GetValue(s)==two),"automatic split between two enemies");
            one.Destroy();two.Destroy();
            for(int n=0;n<180 && blades.Any(s=>s.Spawned);n++)Find.TickManager.DoSingleTick();
            Check(blades.All(s=>!s.Spawned),"blades return after combat");
            return true;
        }
    }
}
