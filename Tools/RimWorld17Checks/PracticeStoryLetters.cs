using System.IO;
using System.Linq;
using System.Xml.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Pursuit = Yunjianzi.GameComponent_YunjianziPursuit;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        // Compare the loaded language to the approved text, including keys which
        // appear only on a particular route. A missing key must not pass via fallback.
        static void CheckPursuitLanguage()
        {
            var active=LanguageDatabase.activeLanguage;
            var root=LoadedModManager.RunningModsListForReading.Single(m =>
                m.PackageId=="alex.miliraprivateexpansion.yunjianzi").RootDir;
            var file=Path.Combine(root,"1.7","Languages","ChineseSimplified (简体中文)","Keyed","YunjianziPursuit.xml");
            var entries=XDocument.Load(file).Root.Elements().ToArray();
            const string prefix="YJZ_Story_";
            Note("LANGUAGE "+active.folderName);
            Check(entries.Length==57 && entries.Select(e=>e.Name.LocalName).Distinct().Count()==57,"57 distinct pursuit keys");
            foreach(var element in entries)
            {
                var key=element.Name.LocalName;
                Check(key.StartsWith(prefix,System.StringComparison.Ordinal) &&
                    active.TryGetTextFromKey(key,out var value) && value.ToString().Replace("\r\n","\n")==element.Value &&
                    Pursuit.Text(key.Substring(prefix.Length)).Replace("\r\n","\n")==element.Value,
                    "loaded "+key);
            }
        }

        static bool StoryLetterAudit()
        {
            ChoiceLetter Notice(string title) => Find.LetterStack.LettersListForReading.OfType<ChoiceLetter>()
                .SingleOrDefault(l => l.Label.ToString()==title);
            const string oath="凡来犯者，斩于阵前；凡未绝者，追至源头。";
            string inheritanceTitle="YJZ_InheritanceTitle".Translate();
            string inheritanceBody="YJZ_InheritanceBody".Translate();
            bool Inheritance(ChoiceLetter letter) => letter!=null && letter.Text.ToString()==inheritanceBody &&
                (LanguageDatabase.activeLanguage==LanguageDatabase.defaultLanguage ?
                    inheritanceTitle=="A Name Bestowed" && inheritanceBody.Contains("Zhuxie") :
                    inheritanceTitle=="承名完成" && inheritanceBody.Contains(oath));
            if(phase==0)
            {
                Setup();
                CheckPursuitLanguage();
                var letter=Notice(inheritanceTitle);
                Check(Inheritance(letter),"actual inheritance letter in active language");
                Check(Pursuit.Text("Final").Contains(oath),"charge recalled in last battle");
                var discovery=AccessTools.Method(typeof(Pursuit),"DiscoveryBody");
                foreach(bool modern in new[]{true,false})
                {
                    story.earlyExpedition=modern;
                    foreach(int id in modern?new[]{1,2,0,3,4}:new[]{0,1,2,3,4})
                    {
                        string name=Pursuit.Names[id],travel=story.IsSurface(id)?"地表遗址":"轨道遗址";
                        string text=(string)discovery.Invoke(story,new object[]{id});
                        Check(text.Contains(name) && text.Contains(travel) && text.Contains("摧毁"+name)
                            && Pursuit.QuestBody(id).Contains(Pursuit.Text("Node"+id)),(modern?"new ":"legacy ")+name+" discovery "+travel);
                        var node=new YunjianziNodeState{index=id,arrivalSeen=true};
                        story.nodes.Add(node);
                        string arrival=Pursuit.QuestBody(id);
                        Check(arrival.Contains(Pursuit.Text("Arrival"+id)) && arrival.Contains(name) &&
                            arrival.Contains(Pursuit.Text("Tactics"+id)) && !arrival.Contains("YJZ_Story_"),name+" arrival");
                        foreach(bool boss in new[]{false,true})
                        foreach(bool present in new[]{false,true})
                        {
                            var notice=Pursuit.DefenseNotice(id,boss,present);
                            // The signed guardian passages use the guardian's name.
                            bool scene=boss && present ? notice.body.StartsWith(Pursuit.Text("Guardian"+id)) : notice.body.Contains(name);
                            Check(notice.title.Contains(name) && scene && notice.body.Contains(boss?"第二波":"第一波"),
                                $"{name} guardian={boss} present={present}");
                        }
                        node.complete=true;
                        string cleared=Pursuit.QuestBody(id);
                        Check(cleared.Contains(name) && !cleared.Contains(Pursuit.Text("TaskInstructions")),name+" completed");
                        if(id==4)Check(cleared.Contains(oath) && cleared.Contains(Pursuit.Text("Epilogue")),"completed quest includes epilogue");
                    }
                    story.nodes.Clear();
                }
                story.earlyExpedition=true;
                WardRealm(4);
                At(60250);story.GameComponentTick();
                var site=story.nodes.Single();
                var found=Notice("发现葬星碑庭");
                Check(found!=null && found.quest==site.quest && found.lookTargets.PrimaryTarget.WorldObject==site.site &&
                    site.quest.name.ToString()=="摧毁葬星碑庭","discovery and objective link to the same site");
                found.Label="云中仙途·葬星碑庭";found.Text="金丹初成，我试着放出神识。";
                letter.Label="名字中间，添了三个字";letter.Text="旧版承名正文";
                story.Letter("一缕邪气","【追踪】旧版预警\n\n距驻地暴露还剩 17 小时。");
                story.Letter("追兵又来了","【追踪】旧版提醒");
                Save(1,"StoryLetters");
                return false;
            }
            Bind();
            Check(Inheritance(Notice(inheritanceTitle)),"pending inheritance upgraded");
            Check(Notice("魔神正追查驻地")?.Text.ToString()==Pursuit.Text("EarlyWarning")+"\n\n距驻地暴露还剩 17 小时。",
                "saved warning countdown retained");
            Check(Notice("驻地仍被魔神锁定")!=null && Notice("追兵又来了")==null,"reminder is not an attack");
            var active=story.nodes.Single();
            var updated=Notice("发现葬星碑庭");
            Check(updated!=null && updated.quest==active.quest && updated.Text.ToString().Contains(Pursuit.Text("Node1"))
                && active.quest.description.ToString()==Pursuit.QuestBody(1)
                && updated.lookTargets.PrimaryTarget.WorldObject==active.site && !active.complete,"quest survives migration with progress");
            return true;
        }
    }
}
