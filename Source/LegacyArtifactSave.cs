using System.Collections.Generic;
using System.Linq;
using System.Xml;
using HarmonyLib;
using Verse;

namespace Yunjianzi
{
    // Retired Def names must be removed before Scribe resolves research, equipment
    // and bills. Only the in-memory copy of a pre-migration save is touched.
    [HarmonyPatch(typeof(BackCompatibility), nameof(BackCompatibility.PreLoadSavegame))]
    internal static class LegacyArtifactSave
    {
        static readonly Dictionary<string,string> Skills = ArtifactCrafting.Recipes.ToDictionary(
            pair=>pair.Key.Replace("YJZ_Make_","YJZ_Research_"), pair=>pair.Value);
        static readonly HashSet<string> Jewels = new()
        {
            "YJZ_QilinJewelTrail","YJZ_QilinJewelSnow","YJZ_QilinJewelEcho","YJZ_QilinJewelNest"
        };

        static void Postfix()
        {
            if(Scribe.mode!=LoadSaveMode.LoadingVars)return;
            var game=Scribe.loader.curXmlParent;
            if(game!=null)RetiredSoldiers.Clean(game);
            var component=game?["components"]?.SelectSingleNode("li[@Class='Yunjianzi.YunjianziArtifactKnowledge']");
            if(component?["yjz_artifactRecipes"]!=null || game==null)return;
            var old=component?["yjz_artifactResearch"];
            if(old==null && game["researchManager"]?["progress"]?["keys"]?.ChildNodes
                .Cast<XmlNode>().Any(n=>Skills.ContainsKey(n.InnerText))!=true)return;
            if(old!=null)
            {
                var recipes=old.OwnerDocument.CreateElement("yjz_artifactRecipes");
                foreach(XmlNode entry in old.ChildNodes)
                {
                    string id=entry.InnerText;
                    if(!Skills.TryGetValue(id,out string skill) && id!=YunjianziSkills.Alchemy)continue;
                    var li=recipes.OwnerDocument.CreateElement("li");
                    li.InnerText=skill??id;
                    recipes.AppendChild(li);
                }
                component.ReplaceChild(recipes,old);
            }

            var research=game["researchManager"];
            if(research?["currentProj"] is XmlNode active && Skills.ContainsKey(active.InnerText))
                research.RemoveChild(active);
            foreach(string field in new[]{"progress","techprints","knowledge"})
            {
                // Verse serializes a dictionary as parallel lists. Always remove the matching value too.
                var keys=research?[field]?["keys"];
                var values=research?[field]?["values"];
                if(keys==null || values==null || keys.ChildNodes.Count!=values.ChildNodes.Count)continue;
                for(int i=keys.ChildNodes.Count-1;i>=0;i--)
                    if(Skills.ContainsKey(keys.ChildNodes[i].InnerText))
                    {
                        keys.RemoveChild(keys.ChildNodes[i]);
                        values.RemoveChild(values.ChildNodes[i]);
                    }
            }

            var obsolete=new List<XmlNode>();
            foreach(XmlNode entry in game.SelectNodes(".//def | .//recipe | .//app | .//allowedDefs/li | .//disallowedDefs/li"))
            {
                string id=entry.InnerText;
                if(entry.Name=="recipe" && id.StartsWith("YJZ_Make_QilinJewel") &&
                    Jewels.Contains(id.Replace("YJZ_Make_","YJZ_")) && entry.ParentNode.Name=="li")
                    obsolete.Add(entry.ParentNode);
                else if(entry.Name=="def" && (Jewels.Contains(id) || id is "YJZ_LinkCloudPath" or "YJZ_LinkNest") &&
                        entry.ParentNode.Name is "li" or "thing")
                    obsolete.Add(entry.ParentNode);
                else if(entry.Name!="def" && Jewels.Contains(id))obsolete.Add(entry);
            }
            foreach(var node in obsolete)node.ParentNode?.RemoveChild(node);
        }
    }
}
