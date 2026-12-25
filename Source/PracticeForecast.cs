using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziMeditationSeat
    {
        // Keep saved work units intact so ongoing retreats retain their progress.
        // Apply the doubled base rate to the full facility bonus as well.
        internal float RetreatSpeed => 2f * (1f + Props.breakthroughPower + LinkedBannerCount * .25f + AdvancedBreakthroughBonus);
    }

    public sealed partial class CompYunjianziCultivation
    {
        // Only actual post-battle practice consumes the reserve. No stacking
        // by number of enemies, banners or the percentage part of a sitting pill.
        internal int insightTicks, nextInsight;
        internal int raidRewardUntil;
        internal float raidRewardTaken;
        internal float RaidLimit => Realm switch {2=>64f,3=>160f,4=>240f,5=>640f,_=>0f};
        internal float RaidRemaining => Math.Max(0,RaidLimit-(Find.TickManager.TicksGame>=raidRewardUntil ? 0 : raidRewardTaken));
        internal float ResidenceReward(float value)
        {
            if(Missing<=.001f || value<=0)return 0;
            int now=Find.TickManager.TicksGame;
            if (now>=raidRewardUntil)
            {
                raidRewardUntil=now+GenDate.TicksPerDay;
                raidRewardTaken=0;
            }
            float gain=Math.Min(Missing,Math.Min(value,RaidRemaining));
            raidRewardTaken+=gain;
            return gain;
        }
        internal const float InsightPerHour=24f;
        internal void EarnInsight()
        {
            int now=Find.TickManager.TicksGame;
            if (Realm!=4 || Missing<=.001f || insightTicks>0 || now<nextInsight) return;
            insightTicks=6*GenDate.TicksPerHour;
            nextInsight=now+GenDate.TicksPerDay;
            Messages.Message($"战后静悟 · 满灵后静修或抚筝，累计六小时，每小时额外增长 {InsightPerHour:0} 点修为。",
                Pawn,MessageTypeDefOf.PositiveEvent,false);
        }
        internal float Missing => Mathf.Max(0,RealmEnergyCap-EnergyMax);
        internal float PillGain => Mathf.Min(RealmEnergyCap*.10f,Mathf.Max(80f,RealmEnergyCap*.02f));
        internal float PracticeRate(float factor,float song=1f) =>
            (Realm==4 ? 6f : CultivationGainPerHour)*factor*(song+.04f*ThreadPower(Stitch.Practice));
        internal float BoostRate(float normal) => normal*.5f + RealmEnergyCap*.006f;
        internal static float RetreatWork(int realm) => GenDate.TicksPerDay*Mathf.Pow(2f,realm-1);
        internal float RetreatHours(CompYunjianziMeditationSeat seat) => RetreatWork(Realm)/GenDate.TicksPerHour/seat.RetreatSpeed;
        internal float PracticeHours(float gap,float factor,int empowered)
        {
            if(gap<=.001f)return 0;
            float rate=PracticeRate(factor);
            float pill=empowered/(float)GenDate.TicksPerHour;
            float insight=Realm==4 ? insightTicks/(float)GenDate.TicksPerHour : 0;
            float time=0;
            float Spend(float duration,float speed)
            {
                float hours=Math.Min(duration,gap/speed);
                gap=Math.Max(0,gap-hours*speed);
                return hours;
            }
            time+=Spend(Math.Min(pill,insight),rate+BoostRate(rate)+InsightPerHour);
            time+=Spend(Math.Abs(pill-insight),rate+(pill>insight?BoostRate(rate):InsightPerHour));
            return time+gap/rate;
        }

        internal CompYunjianziMeditationSeat BestSeat(bool closing=false)
        {
            if(Pawn?.Spawned!=true) return null;
            if(Pawn.CurJobDef==YJZDefOf.YJZ_Breakthrough || (!closing && Pawn.CurJobDef==YJZDefOf.YJZ_Meditate))
                return Pawn.CurJob.GetTarget(TargetIndex.B).Thing?.TryGetComp<CompYunjianziMeditationSeat>();
            return YunjianziCultivationSchedule.BestReachableSeat(Pawn,closing && Realm>=3)
                ?.TryGetComp<CompYunjianziMeditationSeat>();
        }

        internal string NextLesson
        {
            get
            {
                var story=GameComponent_YunjianziPursuit.Instance;
                bool pursuit=story?.target==Pawn && story.enabled;
                return Realm switch
                {
                    1=>"练气择一途、备蒲团　·　筑基自悟炉法",
                    2=>"筑基可御双机　·　紫府可炼主线法宝、召麒麟",
                    3=>"紫府备白玉台　·　金丹可兼修第二途",
                    4 when pursuit && !story.SurfaceDone=>"金丹可寻地表节点　·　化神后可进天外",
                    4=>"金丹兼修、静悟　·　化神可扩至九机",
                    5 when pursuit && !story.finished=>"化神已成　·　五处节点尽毁，追杀方止",
                    5=>"化神已成　·　可继续淬剑养袍、修至圆满",
                    _=>"研读《问道录》，承接传承"
                };
            }
        }

        internal string PracticeTip()
        {
            if(!HasOpenedBoundScroll) return "研读《问道录》后可修行。";
            if(Realm>=5 && Missing<=.001f)return "化神圆满。修行可积凝神，无需再闭关。";
            var seat=BestSeat();
            string s=Missing>.001f ? $"离{RealmLabel}圆满还差 {Missing:0.##} 修为。" : "修为已满，可以闭关。";
            if ((Realm==2 || Realm==3) && Pawn.Spawned && HasSkill(YunjianziSkills.ShenjiSummon) &&
                Pawn.Map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer).Count(p=>!p.Downed &&
                    p.TryGetComp<CompYunjianziShenji>()?.IsBoundTo(Pawn)==true)==1)
                s+=HasSkill(YunjianziSkills.ShenjiPairControl)
                    ? $"\n可同时操控 {ShenjiLimit} 台神机。现役神机与核心共用名额。"
                    : "\n筑基可参悟「神分两仪」，同时操控两台神机。";
            if(Realm==4 && Missing>.001f)
                s+=insightTicks>0 ? $"\n战后静悟还剩 {insightTicks/2500f:0.##} 小时，每小时额外增长 {InsightPerHour:0} 点。"
                    : nextInsight>Find.TickManager.TicksGame ? $"\n战后静悟还需 {(nextInsight-Find.TickManager.TicksGame)/2500f:0.##} 小时可再触发。"
                    : "\n亲自或由绑定神机斩杀邪物后，可获 6 小时战后静悟，每日最多一次。";
            if(Energy<EnergyMax-.001f && Missing>.001f)s+="先回满灵力，以下估时不含回灵。";
            if(Missing>.001f)
            {
                if(seat==null) s+="\n缺可用座具，请放置云纹蒲团或白玉修行台。";
                else s+=$"\n{seat.parent.LabelShortCap} ×{seat.TotalRecoveryFactor:0.##}　按静坐还需约 {PracticeHours(Missing,seat.TotalRecoveryFactor,zuowangTicks):0.##} 小时。";
            }
            if(Realm<5)
            {
                var close=BestSeat(true);
                if(close!=null)s+=$"\n{close.parent.LabelShortCap}闭关全程约 {RetreatHours(close):0.##} 小时。";
                else if(Realm>=3)s+="\n缺可用白玉修行台。检查占用、禁用与通路。";
                else s+="\n闭关需要可用的蒲团或白玉修行台。";
            }
            else s+="\n化神无需继续破境，修满 32000 并非远征条件。";
            var story=GameComponent_YunjianziPursuit.Instance;
            if (story?.target==Pawn && story.enabled)
            {
                s+="\n"+story.PressureText();
                if(!story.finished && Realm>=2)
                    s+=$"\n驻地追兵可得修为还余 {RaidRemaining:0.#} / {RaidLimit:0}"+
                        (raidRewardUntil>Find.TickManager.TicksGame ? $"，{(raidRewardUntil-Find.TickManager.TicksGame)/2500f:0.#} 小时后重置。" : "，首次获得后计时 24 小时。")+
                        "节点战另计。";
            }
            return s;
        }

        internal int Stock(string id)
        {
            var def=DefDatabase<ThingDef>.GetNamedSilentFail(id);
            return def==null || Pawn.Map==null ? 0 : Pawn.Map.listerThings.ThingsOfDef(def)
                .Where(t=>RobeOffering.Usable(Pawn,t)).Sum(t=>t.stackCount);
        }
        internal string ArmorChoice()
        {
            var recipe=DefDatabase<RecipeDef>.GetNamedSilentFail("YJZ_Refine_VineScale");
            if (recipe==null) return PillChoice(3);
            var missing=new List<string>();
            int pills=0;
            foreach (var ingredient in recipe.ingredients.Where(x=>x.IsFixedIngredient))
            {
                var def=ingredient.FixedIngredient;
                int need=ingredient.CountRequiredOfFor(def,recipe,null);
                if (def.defName==AlchemyPillEffect.Lingqi) {pills=need;continue;}
                int have=Stock(def.defName);
                if(have<need) missing.Add(def.label+" ×"+(need-have));
            }
            return PillChoice(pills)+(missing.Count==0?"":"\n储存区还缺 "+string.Join("、",missing)+"。");
        }
        internal string PillChoice(int used=0)
        {
            int stock=Stock(AlchemyPillEffect.Lingqi), left=Math.Max(0,stock-used);
            string detail=$"可用灵气丹 {stock} 枚";
            if(used>stock) return detail+$"。尚缺 {used-stock} 枚，当前库存不足。";
            if(used>0) detail+=$"。投入 {used} 枚后余 {left} 枚";
            var seat=BestSeat();
            float gap=Math.Max(0,Missing-left*PillGain);
            detail+=$"。余丹最多补 {Missing-gap:0.##} 修为。";
            if(seat!=null && Missing>.001f)
                detail+=$"\n按{seat.parent.LabelShortCap}满灵静坐，服用余丹后还需 {PracticeHours(gap,seat.TotalRecoveryFactor,zuowangTicks):0.##} 小时。";
            return detail;
        }

        internal string DoseTip(ThingDef product)
        {
            if(product==null)return "";
            var seat=BestSeat();
            if(product.defName==AlchemyPillEffect.Lingqi)
            {
                float gain=Math.Min(PillGain,Missing);
                string time=seat==null?"":$"，约省 {PracticeHours(Missing,seat.TotalRecoveryFactor,zuowangTicks)-PracticeHours(Missing-gain,seat.TotalRecoveryFactor,zuowangTicks):0.##} 小时静坐";
                return $"本枚可补 {gain:0.##} 修为{time}。\n"+PillChoice();
            }
            if(product.defName==AlchemyPillEffect.Zuowang && seat!=null)
            {
                if(zuowangTicks>0)return "已有坐忘药力，耗尽后才能再服。";
                float normal=PracticeRate(seat.TotalRecoveryFactor);
                return $"六小时满灵静坐可得 {Math.Min(Missing,6*(normal+BoostRate(normal))+InsightPerHour*insightTicks/GenDate.TicksPerHour):0.##} 修为，约省 {PracticeHours(Missing,seat.TotalRecoveryFactor,0)-PracticeHours(Missing,seat.TotalRecoveryFactor,6*GenDate.TicksPerHour):0.##} 小时。";
            }
            return product.description;
        }

        internal void AskRetreat(Building building,CompYunjianziMeditationSeat seat)
        {
            int expected=Realm;
            var story=GameComponent_YunjianziPursuit.Instance;
            bool home=story?.Home(Pawn)==true && story.enabled && !story.finished;
            float hours=RetreatHours(seat);
            string desc=$"闭关至{RealmName(expected+1)}约需 {hours:0.##} 小时。";
            desc+="\n"+RetreatDefense(building,seat,home);
            desc+=$"\n入定后可选中云间子强行出关迎敌。本次突破会失败，修为减半至 {EnergyMax*.5f:0.##}，境界保留。";
            void Order(bool rest)
            {
                if(!CanBreakthrough || Realm!=expected || !Pawn.Spawned || !building.Spawned ||
                    building.Map!=Pawn.Map || building.Faction!=Pawn.Faction || !Pawn.CanReserveAndReach(building,PathEndMode.OnCell,Danger.Deadly))return;
                var job=JobMaker.MakeJob(YJZDefOf.YJZ_Breakthrough,building.Position,building);
                // This job has no item count. Persist opt-in only on this order, never on the pawn.
                if(rest) job.count=1;
                Pawn.jobs.TryTakeOrderedJob(job,JobTag.Misc);
            }
            if(home && story.CanRest && Realm==4)
            {
                desc+="\n可在入定时启用一次 96 小时休整，仅阻止新的驻地追兵。";
                Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>{
                    new FloatMenuOption("启用休整并闭关",()=>Confirm(true)),
                    new FloatMenuOption("保留休整，照常闭关",()=>Confirm(false))}));
            }
            else Confirm(false);
            void Confirm(bool rest)
            {
                string forecast=home ? "\n"+story.RetreatForecast(hours,rest) : "";
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(desc+forecast,()=>Order(rest),
                    title:rest?"启用休整并闭关":"闭关突破"));
            }
        }
    }

    [HarmonyPatch(typeof(Bill),nameof(Bill.DoInterface))]
    internal static class CultivationBillTip
    {
        internal static void Postfix(Bill __instance,Rect __result)
        {
            if(__instance.billStack?.billGiver is not Building table || !table.Spawned || !Mouse.IsOver(__result))return;
            var recipe=__instance.recipe;
            if (recipe==null) return;
            bool advanced=recipe.defName.StartsWith("YJZ_Make_",StringComparison.Ordinal) &&
                recipe.ingredients.Any(i=>i.IsFixedIngredient && MaterialLinks.Linked(i.FixedIngredient));
            if (!advanced && table is not Building_AlchemyFurnace && recipe.defName!="YJZ_Refine_VineScale")return;
            var product=recipe.ProducedThingDef;

            var c=table.Map.GetComponent<HolyMap>().casters.FirstOrDefault(x=>x.Pawn?.Spawned==true &&
                x.Pawn.Map==table.Map && !x.Pawn.Dead && x.Pawn.Faction==Faction.OfPlayer && x.HasOpenedBoundScroll);
            if(c==null)return;
            if(table is Building_AlchemyFurnace f)
            {
                int ticks=f.ActiveBill==__instance && f.ActiveBill.State==FormingState.Forming
                    ? f.TimeLeft : f.EstimatedTicks(__instance.recipe.formingTicks);
                TooltipHandler.TipRegion(__result,$"净炉时约 {ticks/(float)GenDate.TicksPerHour:0.##} 小时，不含排队和备料。\n"+c.DoseTip(product));
            }
            else TooltipHandler.TipRegion(__result,advanced ? MaterialLinks.Tip(c,__instance) : c.ArmorChoice());
        }
    }
}
