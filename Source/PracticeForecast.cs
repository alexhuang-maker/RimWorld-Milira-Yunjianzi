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
            (Realm==4 ? 6f * YunjianziStrength.Practice : CultivationGainPerHour)*factor*(song+.04f*ThreadPower(Stitch.Practice));
        internal float BoostRate(float normal) => normal*.5f + RealmEnergyCap*.006f;
        internal static float RetreatWork(int realm) => GenDate.TicksPerDay*Mathf.Pow(2f,realm-1);
        internal float RetreatHours(CompYunjianziMeditationSeat seat) => RetreatWork(Realm)/GenDate.TicksPerHour/seat.RetreatSpeed;
        internal int PrayerLeft => CloudFaith.Instance?.PrayerFor(Pawn) ?? 0;
        internal float PracticeHours(float gap,float factor,int empowered)
        {
            if(gap<=.001f)return 0;
            float rate=PracticeRate(factor);
            float pill=empowered/(float)GenDate.TicksPerHour;
            float insight=Realm==4 ? insightTicks/(float)GenDate.TicksPerHour : 0;
            float prayer=PrayerLeft/(float)GenDate.TicksPerHour;
            float time=0;
            // All three reservoirs run concurrently. Recalculate when the next one runs out.
            while (gap>0 && (pill>time || insight>time || prayer>time))
            {
                float end=float.PositiveInfinity, speed=rate;
                if(pill>time) { end=pill; speed+=BoostRate(rate); }
                if(insight>time) { end=Math.Min(end,insight); speed+=InsightPerHour; }
                if(prayer>time) { end=Math.Min(end,prayer); speed+=CloudFaith.PrayerRate; }
                float hours=Math.Min(end-time,gap/speed);
                if (hours<end-time) return time+hours;
                gap=Math.Max(0,gap-hours*speed);
                time=end;
            }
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

        internal (string label, string tip) MissingPracticeSpot(bool closing)
        {
            bool jadeOnly = closing && Realm >= 3;
            bool Built(ThingDef def) => YunjianziOptionalBuildingDefs.ThingsOfDef(Pawn.Map, def)
                .Any(t => t.Spawned && t.Faction == Pawn.Faction);
            bool jade = Built(YunjianziOptionalBuildingDefs.WhiteJadePlatform);
            bool cushion = !jadeOnly && Built(YunjianziOptionalBuildingDefs.MeditationCushion);
            string need = jadeOnly ? $"突破至{RealmName(Realm + 1)}须在白玉修行台上闭关。"
                : (closing ? "闭关" : "打坐") + "需要云纹蒲团或白玉修行台。";
            if (!jade && !cushion)
                return (jadeOnly ? "需白玉修行台" : "需蒲团或修行台", need +
                    (jadeOnly ? "请在当前地图建造白玉修行台。" : "请在当前地图建造其中一种。"));
            string name = jade && cushion ? "蒲团和修行台" : jade ? "白玉修行台" : "云纹蒲团";
            return (name + "不可用", need + "请检查" + name + "是否被占用、已禁用或无法到达。");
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
                    ? $"\n可同时操控 {ShenjiLimit} 台神机。"
                    : "\n筑基可参悟「神分两仪」，同时操控两台神机。";
            if(Realm==4 && Missing>.001f)
                s+=insightTicks>0 ? $"\n战后静悟还剩 {insightTicks/2500f:0.##} 小时，每小时额外增长 {InsightPerHour:0} 点。"
                    : nextInsight>Find.TickManager.TicksGame ? $"\n战后静悟还需 {(nextInsight-Find.TickManager.TicksGame)/2500f:0.##} 小时可再触发。"
                    : "\n亲自或由绑定神机斩杀邪物后，可获 6 小时战后静悟，每日最多一次。";
            if(PrayerLeft>0)s+=$"\n众愿明心还剩 {PrayerLeft/2500f:0.##} 小时，满灵静坐或抚筝每小时另得 {CloudFaith.PrayerRate} 点修为。";
            if(Energy<EnergyMax-.001f && Missing>.001f)s+="\n先回满灵力，以下估时不含回灵。";
            if(Missing>.001f)
            {
                if(seat==null) s+="\n"+MissingPracticeSpot(false).tip;
                else s+=$"\n{seat.parent.LabelShortCap} ×{seat.TotalRecoveryFactor:0.##}　按静坐还需约 {PracticeHours(Missing,seat.TotalRecoveryFactor,zuowangTicks):0.##} 小时。";
            }
            if(Realm<5)
            {
                var close=BestSeat(true);
                if(close!=null)
                {
                    float hours=RetreatHours(close);
                    bool guarded=Pawn.jobs?.curDriver is JobDriver_YunjianziBreakthrough { Guarded:true };
                    if(guarded) hours*=CloudFaith.GuardWork;
                    s+=$"\n{close.parent.LabelShortCap}闭关全程约 {hours:0.##} 小时。";
                    int cost=CloudFaith.Instance?.GuardCost(Pawn) ?? 0;
                    if(guarded) s+="万家护法中，强行出关保留九成修为。";
                    else if(cost>0 && Pawn.CurJobDef!=YJZDefOf.YJZ_Breakthrough)
                        s+="\n"+CloudFaith.Instance.Quote(Pawn)+$"。护法约需 {hours*CloudFaith.GuardWork:0.##} 小时。";
                }
                else if(Realm>=3 || Missing<=.001f || seat!=null) s+="\n"+MissingPracticeSpot(true).tip;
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
                float extra=(InsightPerHour*(Realm==4 ? insightTicks : 0)+CloudFaith.PrayerRate*PrayerLeft)/GenDate.TicksPerHour;
                return $"六小时满灵静坐可得 {Math.Min(Missing,6*(normal+BoostRate(normal))+extra):0.##} 修为，约省 {PracticeHours(Missing,seat.TotalRecoveryFactor,0)-PracticeHours(Missing,seat.TotalRecoveryFactor,6*GenDate.TicksPerHour):0.##} 小时。";
            }
            return product.description;
        }

        internal void AskRetreat(Building building,CompYunjianziMeditationSeat seat)
        {
            int expected=Realm;
            var story=GameComponent_YunjianziPursuit.Instance;
            bool home=story?.Home(Pawn)==true && story.enabled && !story.finished;
            float hours=RetreatHours(seat);
            var faith=CloudFaith.Instance;
            int cost=faith?.GuardCost(Pawn) ?? 0;
            int basic=faith?.Price(Pawn,false)??0;
            if(basic>0 && !faith.Active) { Messages.Message(faith.Quote(Pawn),Pawn,MessageTypeDefOf.RejectInput,false);return; }
            bool canRest=home && story.CanRest && expected==4;
            void Order(bool rest,bool guard)
            {
                if(!CanBreakthrough || Realm!=expected || !Pawn.Spawned || !building.Spawned ||
                    building.Map!=Pawn.Map || building.Faction!=Pawn.Faction || !Pawn.CanReserveAndReach(building,PathEndMode.OnCell,Danger.Deadly))return;
                if (faith!=null && (faith.Price(Pawn,false)!=basic || !faith.CanPay(Pawn,guard))) return;
                var job=JobMaker.MakeJob(YJZDefOf.YJZ_Breakthrough,building.Position,building);
                // This job has no item count. Persist opt-in only on this order, never on the pawn.
                job.count=JobDriver_YunjianziBreakthrough.OrderCode(expected,rest,guard);
                Pawn.jobs.TryTakeOrderedJob(job,JobTag.Misc);
            }
            if (cost==0 && !canRest) { Confirm(false,false); return; }
            var options=new List<FloatMenuOption>();
            void Option(bool rest,bool guard)
            {
                string label=canRest ? (rest ? "启用休整  ·  " : "保留休整  ·  ") : "";
                label+=guard ? $"万家护法  /  {basic+cost} 香火  ·  {hours*CloudFaith.GuardWork:0.##} 小时" : $"照常闭关  ·  {basic} 香火  ·  {hours:0.##} 小时";
                bool available=faith==null || faith.CanPay(Pawn,guard);
                if (!available) label+="  "+faith.Shortfall(basic+(guard?cost:0));
                options.Add(new FloatMenuOption(label,available ? ()=>Confirm(rest,guard) : null));
            }
            Option(false,false);
            if (cost>0) Option(false,true);
            if (canRest) { Option(true,false); if (cost>0) Option(true,true); }
            Find.WindowStack.Add(new FloatMenu(options));
            void Confirm(bool rest,bool guard)
            {
                float duration=guard ? hours*CloudFaith.GuardWork : hours;
                float keep=guard ? CloudFaith.GuardRetention : .5f;
                string desc=$"闭关至{RealmName(expected+1)}约需 {duration:0.##} 小时。\n"+RetreatDefense(building,seat,home);
                if (basic>0) desc+="\n"+faith.Quote(Pawn)+$"\n将焚香 {basic+(guard?cost:0)} 点，入定后不退。预计闭关 {duration:0.##} 小时，强行出关保留 {keep:P0} 修为。";
                desc+=$"\n入定后可强行出关迎敌。本次突破会失败，境界保留，修为保留 {keep:P0}，余 {EnergyMax*keep:0.##}。";
                if (rest) desc+="\n入定时启用一次 96 小时休整，仅阻止新的驻地追兵。";
                if (home) desc+="\n"+story.RetreatForecast(duration,rest);
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(desc,()=>Order(rest,guard),
                    title:guard?"万家护法":rest?"启用休整并闭关":"闭关突破"));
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
