using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Pursuit = Yunjianzi.GameComponent_YunjianziPursuit;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static bool StoryLetterAudit()
        {
            ChoiceLetter Notice(string title) => Find.LetterStack.LettersListForReading.OfType<ChoiceLetter>()
                .SingleOrDefault(l => l.Label.ToString()==title);
            const string oath="持此剑行走天下，应当行侠仗义，扫除奸邪。";
            if(phase==0)
            {
                Setup();
                var letter=Notice("承名完成");
                Check(letter!=null && letter.Text.ToString().Contains(oath),"mentor's charge in actual inheritance letter");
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
                            if(!notice.title.Contains(name)||!notice.body.Contains(name)||!notice.body.Contains(boss?"第二波":"第一波"))
                                throw new System.Exception("Unclear wave "+notice);
                        }
                        node.complete=true;
                        Check(Pursuit.QuestBody(id).Contains(name) && !Pursuit.QuestBody(id).Contains("攻击节点引出"),name+" completed");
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
            Check(Notice("承名完成")?.Text.ToString().Contains(oath)==true,"pending inheritance upgraded");
            Check(Notice("魔神正追查驻地")?.Text.ToString().EndsWith("距驻地暴露还剩 17 小时。")==true,
                "saved warning countdown retained");
            Check(Notice("驻地仍被魔神锁定")!=null && Notice("追兵又来了")==null,"reminder is not an attack");
            var active=story.nodes.Single();
            var updated=Notice("发现葬星碑庭");
            Check(updated!=null && updated.quest==active.quest && updated.Text.ToString().Contains("葬星碑庭")
                && updated.lookTargets.PrimaryTarget.WorldObject==active.site && !active.complete,"quest survives migration with progress");
            return true;
        }
    }
}
