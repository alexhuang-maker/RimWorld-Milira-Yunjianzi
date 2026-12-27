using System;
using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    internal static partial class PracticeRuntime
    {
        static void SkillBarAudit()
        {
            Setup();
            WardRealm(5);
            c.AddCultivation(c.Missing,false);
            foreach(var id in new[]{YunjianziSkills.SummonZhuxie,YunjianziSkills.BlinkStrike,YunjianziSkills.SwordRain,
                YunjianziSkills.ShenjiSummon,YunjianziSkills.ShenjiPairControl,YunjianziSkills.ShenjiWyvern}) Perk(id);
            c.Energy=c.EnergyMax;
            Find.Selector.ClearSelection();
            Find.Selector.Select(pawn);
            Apparel Equip(string name)
            {
                var a=(Apparel)ThingMaker.MakeThing(Def("YJZ_Apparel_"+name));
                pawn.apparel.Wear(a,false);
                return a;
            }
            Equip("SanyuanMiyi");
            var relics=new[]{"JiuxiaoXianxu","FireGourd","WishNecklace","WaterJade","WindBell"};
            var skills=new[]{
                new[]{"霄雷诀·领域展开","霄雷诀·雷遁","霄雷诀·万钧天狱"},
                new[]{"燧焰诀·飞焰","葫芦倾火","燧焰诀·星落如雨","分焰化身"},
                new[]{"静心祝","圣卫侍机","大愿如是","十愿齐应","易位应愿","借众愿"},
                new[]{"排浪","召唤水灵"},
                new[]{"巽令","八风同律","引风","一铎横秋"}
            };
            var common=new[]{"灵力调度","御剑诀·唤剑","缩地御剑","天剑雨","凝成青羽神机核心","瑞麟践约"};
            var toggles=new[]{"燧焰诀·飞焰","分焰化身","圣卫侍机","十愿齐应","排浪","巽令","三曜归墟"};
            // Batch by draft state. Repeatedly drafting one pawn in a single tick trips the vanilla job limit.
            foreach(bool drafted in new[]{false,true})
            {
                pawn.drafter.Drafted=drafted;
                for(int a=0;a<relics.Length;a++)
                for(int b=a+1;b<relics.Length;b++) CheckPair(a,b,drafted);
            }

            void CheckPair(int a,int b,bool drafted)
            {
                c.AuditDaoBuild((1<<a)|(1<<b),5);
                var items=new[]{Equip(relics[a]),Equip(relics[b])};
                var expected=common.Concat(skills[a]).Concat(skills[b]).ToArray();
                string pair=relics[a]+" + "+relics[b];
                if(pawn.Drafted!=drafted) throw new Exception(pair+" unexpected draft state");
                var own=c.CompGetGizmosExtra().ToList();
                var labels=own.OfType<Command>().Select(x=>x.defaultLabel).Where(x=>x!="驻地休整" && !x.StartsWith("DEV")).ToList();
                Note(pair+" drafted="+drafted+" "+string.Join(" / ",labels));
                Check(labels.Count==expected.Length && !expected.Except(labels).Any() &&
                    own.All(g=>g is Command || g is GizmoYunjianziCultivation),pair+" only interactive skills and cultivation panel");
                var bar=pawn.GetGizmos().OfType<Command>().ToList();
                Check(expected.Concat(new[]{"三曜归墟","三垣集结"}).All(n=>bar.Count(g=>g.defaultLabel==n)==1) &&
                    bar.All(g=>g.defaultLabel!="水灵起浪" && g.defaultLabel!="归潮" && g.defaultLabel!="水灵爆发"),
                    pair+" manual skills and relics visible exactly once");
                Check(toggles.Intersect(expected.Append("三曜归墟")).All(n=>bar.OfType<Command_ElementCycle>()
                    .Any(g=>g.defaultLabel==n && g.Toggle!=null && g.action!=null)),pair+" both inputs retained");
                if(drafted && a==0)
                {
                    void Aim(string label)
                    {
                        var cmd=pawn.GetGizmos().OfType<Command_Action>().Single(g=>g.defaultLabel==label);
                        cmd.action();
                        Check(!cmd.Disabled && Find.Targeter.IsTargeting,label+" starts manual targeting");
                        Find.Targeter.StopTargeting();
                    }
                    if(b==1){Aim("霄雷诀·雷遁");Aim("葫芦倾火");}
                    if(b==2)
                    {
                        Aim("易位应愿");Aim("借众愿");CheckWishBar();
                        c.Pray();
                        Check(c.Praying && pawn.GetGizmos().OfType<Command_Toggle>().Any(g=>g.defaultLabel=="静心祝 · 收势"),
                            "prayer keeps manual stop");
                        Aim("圣光护卫");
                        c.Pray();
                    }
                    if(b==3)
                    {
                        Command_ElementCycle Wave()=>pawn.GetGizmos().OfType<Command_ElementCycle>().Single(g=>g.defaultLabel=="排浪");
                        Wave().Toggle();
                        Check(Wave().TopRightLabel==null && !Wave().Disabled,"disable automatic wave");
                        Wave().action();
                        Check(Wave().Disabled && !Find.Targeter.IsTargeting,"manual wave casts in place and enters cooldown");
                        Wave().Toggle();
                        Check(Wave().TopRightLabel=="自动","re-enable automatic wave on cooldown");
                        CheckWaterBar();
                    }
                    if(b==4){Aim("一铎横秋");Aim("巽令");}
                }
                foreach(var item in items){pawn.apparel.Remove(item);item.Destroy();}
            }
        }

        static void CheckWishBar()
        {
            var item=c.Necklace;
            Command_ElementCycle Answer()=>pawn.GetGizmos().OfType<Command_ElementCycle>().Single(g=>g.defaultLabel=="十愿齐应");
            Check(item.Commands(c).Count()==3 && Answer().Disabled && Answer().TopRightLabel=="自动 0/10","no standalone wish meter");
            Answer().Toggle();
            for(int i=0;i<7;i++)item.Gain(c);
            Check(Answer().Disabled && Answer().TopRightLabel=="7/10" && Answer().defaultDesc.Contains("手动施放"),"toggle while charging and retain progress");
            for(int i=0;i<4;i++)item.Gain(c);
            Check(!Answer().Disabled && Answer().TopRightLabel=="10/10","manual mode holds a full charge");
            Answer().action();
            Check(item.Wishes==0 && Answer().Disabled,"manual cast consumes all ten wishes");
            Answer().Toggle();
            for(int i=0;i<10;i++)item.Gain(c);
            Check(item.Wishes==0 && Answer().TopRightLabel=="自动 0/10","auto cast on tenth wish");
        }
    }
}
