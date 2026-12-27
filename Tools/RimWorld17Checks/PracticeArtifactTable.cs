using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static bool CheckArtifactTable()
        {
            var recipes=ArtifactCrafting.Recipes;
            if(phase==0)
            {
                Setup();
                WardRealm(4); c.AddCultivation(c.Missing,false);
                var table=Place<Building_WorkTable>("YJZ_Building_TalismanTable",-9,7);
                var forge=Place<Building_WorkTable>("YJZ_Building_TrueJadeForge",-14,7);
                Note("BENCH "+table.def.AllRecipes.Count+" / "+forge.def.AllRecipes.Count);
                Check(recipes.Count==7 && table.def.AllRecipes.Count(r=>recipes.ContainsKey(r.defName))==7 &&
                    !forge.def.AllRecipes.Any(r=>recipes.ContainsKey(r.defName)),"all seven recipes on talisman table only");
                Check(!DefDatabase<ThingDef>.AllDefs.Any(d=>d.defName.StartsWith("YJZ_QilinJewel")) &&
                    !DefDatabase<RecipeDef>.AllDefs.Any(d=>d.defName.StartsWith("YJZ_Make_QilinJewel")) &&
                    !CompCloudWardrobe.Titles.Intersect(new[]{"逐云佩","照雪珠","双鸣环","归巢玉"}).Any(),"four jewels absent from items, recipes and inscriptions");
                Check(!DefDatabase<ResearchProjectDef>.AllDefs.Any(d=>recipes.ContainsKey(d.defName.Replace("YJZ_Research_","YJZ_Make_")) &&
                    d.defName.StartsWith("YJZ_Research_")),"seven old project definitions removed");
                foreach(var pair in recipes)
                {
                    var recipe=DefDatabase<RecipeDef>.GetNamed(pair.Key);
                    var dao=recipe.ProducedThingDef.GetModExtension<YunjianziDaoArtifactExtension>();
                    if(dao!=null)
                    {
                        ChooseWards(dao.daoPath);
                        var learned=(List<string>)AccessTools.Field(c.GetType(),"learnedSkills").GetValue(c);
                        string skill=YunjianziSkills.Get(dao.Art).Prerequisites[0];
                        if(!learned.Contains(skill))learned.Add(skill);
                    }
                    Check(!recipe.AvailableNow && recipe.researchPrerequisite==null &&
                        recipe.researchPrerequisites.NullOrEmpty(),recipe.label+" locked until learned");
                    Perk(pair.Value);
                    Check(recipe.AvailableNow && recipe.AvailableOnNow(table),recipe.label+" available immediately");
                    var bill=recipe.MakeNewBill();
                    table.BillStack.AddBill(bill);
                    Check(bill.PawnAllowedToStartAnew(pawn),recipe.label+" bill accepted");
                    if(dao!=null)
                    {
                        ChooseWards();
                        Check(!recipe.AvailableOnNow(table) && !bill.PawnAllowedToStartAnew(pawn),recipe.label+" path check retained");
                    }
                }
                GameDataSaveLoader.SaveGame("ArtifactChecks");
                var name=Path.Combine(Folder,"Saves","ArtifactChecks.rws");
                var doc=new XmlDocument();
                doc.Load(name);
                var game=doc.DocumentElement["game"];
                var progress=game["researchManager"]["progress"];
                string prior="YJZ_Research_CloudSwordArray";
                progress["keys"].InnerXml+="<li>"+prior+"</li>";
                progress["values"].InnerXml+="<li>1337</li>";
                game["researchManager"].InnerXml+="<currentProj>"+prior+"</currentProj>";
                var legacy=game.SelectSingleNode(".//li[recipe='YJZ_Make_CloudSwordArray']");
                legacy["recipe"].InnerText="YJZ_Make_QilinJewelTrail";
                var known=game.SelectSingleNode("components/li/yjz_artifactRecipes");
                known.ParentNode.RemoveChild(known);
                game.SelectSingleNode("components/li[@Class='Yunjianzi.YunjianziArtifactKnowledge']").InnerXml=
                    "<yjz_artifactResearch><li>"+prior+"</li></yjz_artifactResearch>";
                doc.Save(name);
                Reload(4810,"ArtifactChecks");return false;
            }
            if(phase==4810)
            {
                Bind();
                var table=(Building_WorkTable)map.listerThings.ThingsOfDef(Def("YJZ_Building_TalismanTable")).Single();
                Check(table.BillStack.Count==6 && table.BillStack.Bills.All(b=>recipes.ContainsKey(b.recipe.defName)),
                    "legacy jewel order removed, remaining six orders intact");
                Check(Find.ResearchManager.GetProject()==null && recipes.Keys.All(key=>DefDatabase<RecipeDef>.GetNamed(key).AvailableNow),
                    "legacy research removed, learned recipes retained");
                GameDataSaveLoader.SaveGame("AfterArtifactChecks");
                var clean=File.ReadAllText(Path.Combine(Folder,"Saves","AfterArtifactChecks.rws"));
                Check(!clean.Contains("YJZ_Research_") && !clean.Contains("YJZ_Make_QilinJewel"),"resave free of retired projects and bills");
                if(File.Exists(Path.Combine(Folder,"Saves","PreviousArtifactTest.rws")))
                {
                    Reload(4811,"PreviousArtifactTest");return false;
                }
                return true;
            }
            Bind();
            Check(c.WornRobe!=null && c.WearingCloudSwordArray && pawn.apparel.WornApparel.All(a=>!a.def.defName.StartsWith("YJZ_QilinJewel")),
                "real earlier save: other equipment retained");
            GameDataSaveLoader.SaveGame("AfterOldJewels");
            var resaved=File.ReadAllText(Path.Combine(Folder,"Saves","AfterOldJewels.rws"));
            Check(!resaved.Contains("YJZ_Research_") && !resaved.Contains("YJZ_QilinJewel") &&
                !resaved.Contains("YJZ_LinkNest") && !resaved.Contains("YJZ_LinkCloudPath"),"real earlier save: obsolete items, effects and projects cleared");
            return true;
        }
    }
}
