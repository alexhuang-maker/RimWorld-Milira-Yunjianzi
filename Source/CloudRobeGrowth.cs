using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Save IDs are permanent. Each entry is four times its ID plus quality (1..3).
    internal enum Stitch
    {
        Edge, Haste, Execution, Clarity, Rain, Riposte,
        Wall, Guard, Return, Rescue, Still, Last,
        Spring, Tempo, Practice, Rebate, Overflow, Mirror,
        Shadows, Siege, First, Third, Drink, Risk, Hone, RainStore, LightningStep,
        Knit, Mountain, Close, Far, Recoil, Ash, Truce, Mend, Shatter,
        Focus, Dew, Low, Pure, Cycle, Shell, Resonance, Element, Song,
        Gun, Lance, Hunt, Cull, Breach, Ambush, Salvo, Capacity, Dynamo, Reboot, Deflect, Parry,
        Hull, Escort, Jump, Recall, Repair, Siphon, Relay, Link, Beam, Workshop, Formation, Scout, Tide,
        Twin, Pierce, Stars, Brand, RecallEdge, Ricochet, Downpour, Rift, LastGift, Counter, Forge, Spirit,
        GoldThread, Rekindle, Torch, ShareScent, ThunderSeed, Salve, Aftertaste, Lingering, Blend,
        SkyHook, SplitPeak, Thorn, TraceMoon, FanOut, LifeLine, ColdStar,
        StoneCut, SkyWell, NightWatch, DrawLotus, WhiteFlash, ThinIce, DawnDew,
        BlackFeather, CatchLight, BindSnow, FineRain, CloudRest, HalfMoon, PeakFall,
        ThunderPool, WetBlade, Doorway, WindWheel, Petrel, QuietEnd, Burial,
        Exorcise, WarmWine, SwordTomb, CloudGate, AshFall, PrayerBell, TideBlades,
        StormEye, Patch, BorrowSun, AidLord, Rewire, CommonLife, Fuel,
        StandFast, Bolt, Bridge, Overhaul, SpringWind, Inlay, Wake,
        RedSilk, ReturnHome, Moss, SnowCoat, LotusStep, CutCord, Diamond,
        Cicada, Crane, EmptySky, Hide, WhiteJade, Dawn, Lifeline,
        QuietSnow, GoldenChoir, TideShell, Ginseng, StillLake, DoubleLotus, Qilin,
        EmptyCup, Clock, Grace, NewLeaf, EmptyScroll, SixStars, MirrorLake,
        HoldBreath, Charcoal, ThunderDrum, PassingLamp,
        ParryReturn, ParrySplit, ParryEscort, ParryCover, ParryTrap, ParryVeil, ParryBreeze, ParryCircle
    }

    public sealed partial class RobePath : IExposable
    {
        internal int xp, rerolls, finePicks;
        // Existing hands keep salt zero, even when their old group moves to another cut.
        internal int rollSalt;
        // A paid redraw stays with its original slot until confirmed.
        internal int washRoll, washSlot = -1, washOld;
        internal List<int> washCards;
        internal bool Washing => washSlot >= 0 && washSlot < picks.Count && picks[washSlot] == washOld &&
                                 washCards?.Count == 3;
        internal int chain, casts, hone, dew, healing;
        internal static bool Blade(int id) => id>=Insight.First ? Insight.For(id)?.school==4 : id>=0 && (id<6 || id>=18 && id<27 || id==(int)Stitch.Resonance || id>=70 && id<=(int)Stitch.Spirit);
        internal static int School(int id) => id>=Insight.First ? Insight.For(id).school : id>=(int)Stitch.GoldThread ? 1+(id-(int)Stitch.GoldThread)/3 :
            Blade(id)?4:id==69?3:id>=45?1:id<18?id/6+1:(id-18)/9+1;
        internal const int TraitCount = (int)Stitch.ParryCircle+1;
        internal static readonly int[][] Pools = Enumerable.Range(0,5).Select(g=>
            Enumerable.Range(0,TraitCount).Where(i=>g==0 ? !Blade(i) : School(i)==g).ToArray()).ToArray();
        internal List<int> picks = new List<int>();
        internal int Level => InsightGrowth.Robe.LevelAt(xp);
        internal static int Cost(int level) => InsightGrowth.Robe.Cost(level);
        internal static int Scale(int level) => 1 << (level / 10);
        // Legacy passives scale with the current cultivation level.
        internal static float Strength(int layers) => Mathf.Sqrt(Math.Max(0,layers));
        internal static int ExtraCharges(float power) => power>=9f ? 3 : power>=4f ? 2 : power>0 ? 1 : 0;
        internal static int Rewind(float power,int ticks,int max) => Math.Min(max,Mathf.RoundToInt(power*ticks));
        internal static float Refund(float rating) => Mathf.Min(.80f, rating/(100f+rating));
        public void ExposeData()
        {
            ExposeMedicine();
            ExposePulses();
            Scribe_Collections.Look(ref returns,"freeChoices",LookMode.Value);
            returns??=new List<int>();
            Scribe_Values.Look(ref xp, "essence");
            if (InsightGrowth.LoadingLegacy()) xp = InsightGrowth.Robe.Migrate(xp, out _, out _);
            Scribe_Values.Look(ref rollSalt, "cutSalt");
            Scribe_Values.Look(ref finePicks,"brocadePicks");
            Scribe_Values.Look(ref chain,"hitChain");
            Scribe_Values.Look(ref casts,"castChain");
            Scribe_Values.Look(ref hone,"swordPractice");
            Scribe_Values.Look(ref dew,"dewPractice");
            Scribe_Values.Look(ref healing,"healingPractice");
            Scribe_Values.Look(ref rerolls, "rerolls");
            Scribe_Collections.Look(ref picks, "stitches", LookMode.Value);
            picks ??= new List<int>();
            Scribe_Values.Look(ref washRoll,"washRoll");
            Scribe_Values.Look(ref washSlot,"washSlot",-1);
            if (washSlot >= 0)
            {
                Scribe_Values.Look(ref washOld,"washOriginal");
                Scribe_Collections.Look(ref washCards,"washCards",LookMode.Value);
            }
        }

        internal int Power(Stitch id, int limit)
        {
            int sum = 0, n = Math.Min(limit, picks.Count);
            for (int i=0; i<n; i++)
                if (picks[i]/4 == (int)id) sum += picks[i]%4;
            return sum * Scale(Math.Min(limit,Level));
        }

    }

    public sealed partial class CompCloudWardrobe
    {
        internal static readonly string[] Schools = { "均衡", "常服", "轻甲", "礼装", "剑法" };
        internal static readonly string[] Sources = { "万物", "金石", "草木", "珍宝" };
        internal static readonly string[] Titles = new[] {
            "开锋","掠影","斩残","澄心剑","骤雨","剑气回环",
            "叠甲","金身","化劲","蝉蜕","坐忘","背水",
            "泉涌","流光","悟道","回澜","盈月","镜花",
            "群锋","摧城","开山","三叠浪","饮露","孤锋","藏剑","悬雨","逐电",
            "织罡","不动山","卸力","避矢","震袖","浴火","息兵","续脉","碎玉",
            "凝心","玉露","枯荣","灵溢","三花","明镜","回响","五行","琴心",
            "破军","陷阵","镇邪","收割","破垒","先声","交叉火力","扩容","引流","重启","折光","格刃",
            "铁骨","护主","云跃","归炉","自愈","汲能","输灵","并联","星轨","精修","列阵","孤军","潮生",
            "燕双飞","贯月","七星归鞘","刻雪","逆流","跳珠","落星","留形","遗锋","碎镜","伴生剑","饮泉",
            "金缕","借火","传炬","分香","伏雷","化瘀","回甘","余馥","合香"
        }.Concat(Insight.All.Select(x=>x.name)).ToArray();
        internal static int ForgeCount(float p)=>p>=7?2:p>0?1:0;
        internal static int EchoRate(int id,float p)=>SwordScript.Rate((Stitch)id,p);
        internal static string Explain(int id, int layers)
        {
            float p=RobePath.Strength(layers);
            if (id>=Insight.First) return Insight.For(id).Description;
            if (id>=(int)Stitch.GoldThread) return Remedy.Describe((Stitch)id,p);
            string RefundRate(float n) => (100f*RobePath.Refund(n)).ToString("0.#")+"%";
            string Rate(float n) => (100f*n/(100+n)).ToString("0.#")+"%";
            switch ((Stitch)id)
            {
                case Stitch.Edge: return $"剑法与天剑雨伤害 +{p*3:0.#}%";
                case Stitch.Haste: return $"诛邪出剑间隔缩短 {Rate(2*p)}";
                case Stitch.Execution: return $"敌人健康低于一半时，诛邪增伤 {p*8:0.#}%";
                case Stitch.Clarity: return $"灵力八成以上，剑法增伤 {p*4:0.#}%";
                case Stitch.Rain: return $"诛邪命中，天剑雨回转 {RobePath.Rewind(p,12,600)/60f:0.#} 秒";
                case Stitch.Riposte: return $"诛邪命中，回复 {Math.Min(20,p*.5f):0.#}% 护盾";
                case Stitch.Wall: return $"护盾容量 +{p*5:0.#}%";
                case Stitch.Guard: return $"受伤减免 {Rate(p*2)}";
                case Stitch.Return: return $"受击时，伤害的 {Rate(p*4)} 转为灵力";
                case Stitch.Rescue: return $"破盾时抵消余伤，回盾 {Math.Min(80,10+p*3):0.#}%（每日一次）";
                case Stitch.Still: return $"修行每小时额外回盾 {p*10:0.#}%";
                case Stitch.Last: return $"护盾不足三成时，减伤 {Rate(p*5)}";
                case Stitch.Spring: return $"自然与打坐回灵 +{p*5:0.#}%，戒备时自然回灵加成翻倍";
                case Stitch.Tempo: return $"招式冷却缩短 {Rate(3*p)}";
                case Stitch.Practice: return $"满灵修行时，修为增长 +{p*4:0.#}%";
                case Stitch.Rebate: return $"施术后返还所耗灵力的 {RefundRate(p*3)}";
                case Stitch.Overflow: return $"灵力过半时，招式回转速度 +{p*5:0.#}%";
                case Stitch.Mirror: return $"实际耗灵的 {Rate(p*6)} 转为护盾";
                case Stitch.Shadows: return $"常随剑影伤害 +{p*6:0.#}%";
                case Stitch.Siege: return $"诛邪斩建筑时增伤 {p*12:0.#}%";
                case Stitch.First: return $"敌人健康九成以上，诛邪增伤 {p*9:0.#}%";
                case Stitch.Third: return $"诛邪每第三次命中增伤 {p*15:0.#}%";
                case Stitch.Drink: return $"诛邪命中，回复 {p*2:0.#} 点灵力";
                case Stitch.Risk: return $"护盾耗尽，出剑速度 +{p*6:0.#}%";
                case Stitch.Hone: return $"每过一小时自蓄一剑，最多六剑，诛邪增伤 {p*18:0.#}%";
                case Stitch.RainStore: return $"天剑雨可额外储存 {RobePath.ExtraCharges(p)} 次";
                case Stitch.LightningStep: return $"剑影命中，闪身斩回转 {RobePath.Rewind(p,6,180)/60f:0.#} 秒";
                case Stitch.Knit: return $"脱战回盾速度 +{p*8:0.#}%";
                case Stitch.Mountain: return $"静止时额外减伤 {Rate(p*3)}";
                case Stitch.Close: return $"来自两格内的伤害降低 {Rate(p*5)}";
                case Stitch.Far: return $"距离至少八格时，来袭伤害降低 {Rate(p*5)}";
                case Stitch.Recoil: return $"近敌击中护盾，震晕对方 {RobePath.Rewind(p,12,120)/60f:0.#} 秒";
                case Stitch.Ash: return $"灼烧伤害减免 {Rate(p*10)}";
                case Stitch.Truce: return $"受击后回盾等待缩短 {Rate(p*7)}";
                case Stitch.Mend: return $"每修行一小时，疗愈 {p*2:0.#} 点普通伤势";
                case Stitch.Shatter: return $"破盾震退近敌，剑罡爆发增伤 {p*12:0.#}%";
                case Stitch.Focus: return $"修行积攒凝神速度 +{p*8:0.#}%";
                case Stitch.Dew: return $"修行每小时存一滴露，施术耗一滴返灵 {RefundRate(p*12)}";
                case Stitch.Low: return $"灵力低于三成，回灵速度 +{p*12:0.#}%，戒备时自然回灵加成翻倍";
                case Stitch.Pure: return $"满灵时每秒回盾 {p*.1f:0.##}%，受击后五秒内减半";
                case Stitch.Cycle: return $"每第三次施术，返还所耗灵力的 {RefundRate(p*15)}";
                case Stitch.Shell: return $"护盾过半时，招式回转速度 +{p*4:0.#}%";
                case Stitch.Resonance: return $"施放其他招式，天剑雨回转 {RobePath.Rewind(p,18,600)/60f:0.#} 秒";
                case Stitch.Element: return $"风火水圣道途回转速度 +{p*5:0.#}%";
                case Stitch.Song: return $"抚琴时修行效率 +{p*12:0.#}%";
                case Stitch.Gun: return $"神机远程伤害 +{3*p:0.#}%";
                case Stitch.Lance: return $"神机近战伤害 +{4*p:0.#}%";
                case Stitch.Hunt: return $"神机对邪物增伤 {5*p:0.#}%";
                case Stitch.Cull: return $"敌方健康不足四成，神机增伤 {6*p:0.#}%";
                case Stitch.Breach: return $"神机对建筑增伤 {8*p:0.#}%";
                case Stitch.Ambush: return $"神机对九成健康以上敌人增伤 {5*p:0.#}%";
                case Stitch.Salvo: return $"两秒内不同神机集火，后击增伤 {5*p:0.#}%";
                case Stitch.Capacity: return $"神机护盾上限 +{3*p:0.#}%";
                case Stitch.Dynamo: return $"神机护盾恢复速度 +{4*p:0.#}%";
                case Stitch.Reboot: return $"神机破盾停机时间缩短 {Rate(4*p)}";
                case Stitch.Deflect: return $"神机偏射远程攻击时，耗盾降低 {Rate(3*p)}";
                case Stitch.Parry: return $"神机偏射近战攻击时，耗盾降低 {Rate(4*p)}";
                case Stitch.Hull: return $"神机无盾时减伤 {Rate(2*p)}";
                case Stitch.Escort: return $"距主人八格内，神机机体减伤 {Rate(3*p)}";
                case Stitch.Jump: return $"神机自动跃迁冷却缩短 {Rate(4*p)}";
                case Stitch.Recall: return $"败形归炉冷却缩短 {Rate(2*p)}";
                case Stitch.Repair: return $"神机脱战十秒后，每十秒自修 {p*.35f:0.##} 点";
                case Stitch.Siphon: return $"神机伤敌，该机回盾 {p*2:0.#} 点，每台每秒一次";
                case Stitch.Relay: return $"神机伤敌，云间子回灵 {p*.5f:0.#} 点，每台每秒一次";
                case Stitch.Link: return $"三垣秘仪斗充能速度 +{3*p:0.#}%";
                case Stitch.Beam: return $"三垣扫射伤害 +{4*p:0.#}%";
                case Stitch.Workshop: return $"三垣每次维修额外恢复 {p*.5f:0.#} 点";
                case Stitch.Formation: return $"同主神机相距六格内，机体减伤 {Rate(3*p)}";
                case Stitch.Scout: return $"远离主人十五格以上，神机增伤 {4*p:0.#}%";
                case Stitch.Tide: return $"满盾时自然回灵 +{p*4:0.#}%，戒备时加成翻倍";
                case Stitch.Twin:return $"诛邪每第三剑引双影，各造成 {EchoRate(id,p)}% 剑伤";
                case Stitch.Pierce:return $"普攻穿向目标身后四格，造成 {EchoRate(id,p)}% 剑伤";
                case Stitch.Stars:return $"诛邪集满三星，三道星剑各造成 {EchoRate(id,p)}% 剑伤";
                case Stitch.Brand:return $"剑影留痕四秒，诛邪击破造成 {EchoRate(id,p)}% 范围剑伤";
                case Stitch.RecallEdge:return $"每三次剑影命中折返穿敌，造成 {EchoRate(id,p)}% 剑伤";
                case Stitch.Ricochet:return $"剑影弹向五格内另一敌人，造成 {EchoRate(id,p)}% 剑伤";
                case Stitch.Downpour:return $"天剑雨命中追加落剑，造成 {EchoRate(id,p)}% 范围剑伤";
                case Stitch.Rift:return $"闪身后沿移位路线再斩，造成 {EchoRate(id,p)}% 剑伤";
                case Stitch.LastGift:return $"亲手斩敌留剑，爆开造成 {EchoRate(id,p)}% 范围剑伤";
                case Stitch.Counter:return $"破盾时飞剑反击近敌，造成 {EchoRate(id,p)}% 剑伤";
                case Stitch.Forge:return $"常随剑影 +{ForgeCount(p)}，无须先学分光";
                case Stitch.Spirit:return $"追击剑影造成伤害时回灵 {1+.5f*p:0.#}，每秒一次";
                default: return "";
            }
        }

        internal static string Detail(RobePath path,int id,int power)
        {
            if(id>=Insight.First)
            {
                var x=Insight.For(id);
                return (x.at==Omen.Dodge?x.line.Replace("子弹时，","子弹时，\n"):Explain(id,power))+x.Tip(path);
            }
            string status="";
            switch((Stitch)id)
            {
                case Stitch.Siphon: status="\n须悟得「玉光结盾」。每台神机独立计时，破盾恢复期间无效。";break;
                case Stitch.Relay: status="\n仅绑定神机造成实际伤害时触发，每台独立计时。";break;
                case Stitch.Hone: status=$"\n藏剑 {path.hone/GenDate.TicksPerHour} / 6，命中生灵时消耗一剑。满修后仍可自然蓄剑。";break;
                case Stitch.Dew: status=$"\n玉露 {path.dew/2500} / 6，施术时消耗一滴。";break;
                case Stitch.Third: status=$"\n当前连击 {path.chain} / 3。";break;
                case Stitch.Cycle: status=$"\n当前施术 {path.casts} / 3。";break;
                case Stitch.Recoil: status="\n攻击者须在两格内，冷却 5 秒。";break;
                case Stitch.Shatter: status="\n碎玉每十秒可触发一次，与云海剑匣分段爆发联动。";break;
                case Stitch.Tempo: case Stitch.Overflow: case Stitch.Shell: case Stitch.Element:
                    status="\n招式冷却最多缩短 75%。五行只影响风火水圣。换形、保命和法宝独立计时。";break;
            }
            switch ((Stitch)id)
            {
                case Stitch.Rebate: case Stitch.Mirror: case Stitch.Dew: case Stitch.Cycle:
                    status+="\n返灵合并计算，最多返还八成。镜花按扣除返灵后的消耗结算。";break;
                case Stitch.Rain: case Stitch.Resonance:
                    status+="\n天剑雨不能自充能。每次充能至少经过原冷却的四分之一，且不少于 2.5 秒。";break;
                case Stitch.LightningStep: status+="\n闪身斩至少间隔半秒，击杀连斩仍按原规则处理。";break;
                case Stitch.Guard: case Stitch.Last: case Stitch.Mountain: case Stitch.Ash: case Stitch.Close: case Stitch.Far:
                    status+="\n所示为单独生效的减伤。多条同时生效时，先合并防御强度再计算减伤。";break;
                case Stitch.Song: case Stitch.Practice: status+="\n琴心和悟道的修为加成相加。";break;
            }
            if((Stitch)id is Stitch.Still or Stitch.Pure or Stitch.Mirror or Stitch.Riposte)
                status+="\n持续受击期间，可重复触发的衣纹回盾合计最多抵回减伤后伤害的 60%。连续五秒未受击解除。蝉蜕独立结算。";
            if(id>=(int)Stitch.GoldThread)status+="\n"+Remedy.Note(path,(Stitch)id);
            else if(id>=70)status+="\n"+SwordScript.Notes[id-70];
            if(id>=70 && id<=79)status+="\n追击按本境基础剑伤计算，不再触发普攻连段。";
            return Explain(id,power)+status;
        }

        private void ExposeLocks()
        {
            Scribe_Values.Look(ref recoilReady,"robeRecoil");
            Scribe_Values.Look(ref shatterReady,"robeShatter");
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                recoilReady=Math.Max(0,recoilReady);
                shatterReady=Math.Max(0,shatterReady);
            }
        }

        internal const int ShiftTicks = 600000;
        internal const int FocusCost = 6*2500;
        internal int ready, focus, rescueReady, seed, recoilReady, shatterReady;
        private List<RobePath> paths = new List<RobePath>();
        internal static int GroupOf(int style) => (style+2)/3;
        internal int Group => GroupOf(cut);
        internal RobePath PathAt(int i)
        {
            if (i<0 || i>=Names.Length) throw new ArgumentOutOfRangeException(nameof(i));
            while (paths.Count <= i) paths.Add(new RobePath { daoMask=Math.Max(0,knownMask), rollSalt=unchecked(paths.Count*486187739) });
            return paths[i];
        }
        internal RobePath Active => PathAt(cut);
        internal string Countdown => Remaining<2500 ? "不足一小时" : Remaining<60000 ? $"{Remaining/2500f:0.0} 小时" : $"{Remaining/60000f:0.00} 天";
        internal int Remaining => Math.Max(0,ready-Find.TickManager.TicksGame);
        internal bool Imprinted => seed != 0 || focus > 0 || washes > 0 || ready > 0 || paths.Any(p=>p.xp>0);
        private int HandSeed => seed==0 ? parent.thingIDNumber : seed;
        internal int[] CardsFor(int style) => PathAt(style).Hand(GroupOf(style),HandSeed,limit:Limit);
        internal int[] Cards => CardsFor(cut);
        internal int[] NextCards => Active.Hand(Group,HandSeed,limit:Limit,rollOffset:1);
        internal bool UsesBlend => Active.Returned==0 && Active.finePicks<=0 && Active.BlendCount(Limit)>0 &&
            !Active.Hand(Group,HandSeed,applyBlend:false).SequenceEqual(Cards);
        internal Pawn Owner => (parent as Apparel)?.Wearer;
        internal bool CanUse(Pawn p) => p != null && Owner == p && p.Spawned && !p.Dead && !p.Downed && !p.InMentalState && IsTailor(p);
        internal int Limit => (Owner?.TryGetComp<CompYunjianziCultivation>()?.Realm ?? 0)*10;

        internal bool Pick(int card)
        {
            if (!CanUse(Owner) || Active.Washing || Active.picks.Count >= Math.Min(Limit, Active.Level) || !Cards.Contains(card)) return false;
            bool blend=UsesBlend;
            if(!Active.Acquire(card))return false;
            if (blend) Active.tasted=PillFlavor.None;
            return true;
        }
        internal bool Refresh()
        {
            if (!CanUse(Owner) || Active.Washing || focus < FocusCost || Active.picks.Count >= Math.Min(Limit,Active.Level)) return false;
            focus -= FocusCost;
            Active.rerolls++;
            return true;
        }
        internal bool Shift(Pawn p,int style)
        {
            if (!CanUse(p) || style == cut || style < 0 || style >= Names.Length || Remaining > 0) return false;
            cut = style;
            ready = Find.TickManager.TicksGame + ShiftTicks;
            p.apparel.Notify_ApparelChanged();
            PortraitsCache.SetDirty(p);
            var c = p.TryGetComp<CompYunjianziCultivation>();
            c.Shield = Mathf.Min(c.Shield,c.ShieldMax);
            return true;
        }
        internal void Transfer(CompCloudWardrobe other)
        {
            other.boundId=boundId;other.boundReset=boundReset;other.knownMask=-1;
            other.paths=paths; other.ready=ready; other.focus=focus; other.washes=washes; other.cut=cut;
            other.rescueReady=rescueReady; other.seed=seed;
            other.recoilReady=recoilReady; other.shatterReady=shatterReady;
        }
        private void ExposeLoom()
        {
            ExposeLocks();
            Scribe_Values.Look(ref boundId,"insightWearer");
            Scribe_Values.Look(ref boundReset,"insightRevision");
            Scribe_Values.Look(ref ready,"yjzChangeReady");
            Scribe_Values.Look(ref focus,"yjzRobeFocus");
            Scribe_Values.Look(ref washes,"yjzRobeWashes");
            Scribe_Values.Look(ref seed,"yjzRobeSeed");
            Scribe_Values.Look(ref rescueReady,"yjzRescueReady");
            bool byCut=true;
            Scribe_Values.Look(ref byCut,"yjzPathsByCut",false);
            Scribe_Collections.Look(ref paths,"yjzRobePaths",LookMode.Deep);
            paths ??= new List<RobePath>();
            if (Scribe.mode==LoadSaveMode.LoadingVars && !byCut)
            {
                // Move, never clone, each paid group. Keep the worn cut and its pending choices.
                var old=paths;
                paths=new List<RobePath>(Names.Length);
                PathAt(Names.Length-1);
                for (int g=0; g<Math.Min(4,old.Count); g++)
                {
                    int target=g==0 ? 0 : g==Group ? cut : 3*g-2;
                    if (old[g]!=null) paths[target]=old[g];
                }
            }
            // Legacy sword rolls are refunded in place. No material-derived XP can reach the blade.
            if (Scribe.mode==LoadSaveMode.PostLoadInit)
                foreach(var path in paths) path.picks.RemoveAll(card=>RobePath.Blade(card/4));
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        internal bool CanUseCloudRobe => HasOpenedBoundScroll && IsYunjianzi;

        internal CompCloudWardrobe WornRobe
        {
            get
            {
                if (!CanUseCloudRobe) return null;
                var worn=Pawn?.apparel?.WornApparel;
                if (worn!=null)
                    for(int i=0;i<worn.Count;i++)
                        if(worn[i].def==YJZDefOf.YJZ_Apparel_YunjianRobe)
                        {
                            var robe=worn[i].TryGetComp<CompCloudWardrobe>();
                            robe?.Attune(this);
                            return robe;
                        }
                return null;
            }
        }
        private CompZhuxie swordBook;
        internal CompZhuxie Blade
        {
            get
            {
                if(!IsYunjianzi)return null;
                var held=Pawn.equipment?.Primary;
                if(held!=null && held.def==YJZDefOf.YJZ_Weapon_Zhuxie)
                {
                    var legacy=held.TryGetComp<CompLegacySword>();
                    if(Scribe.mode==LoadSaveMode.Inactive && legacy?.book!=null && (swordBook==null || swordBook.kills==0 && swordBook.merit==0 && swordBook.path.picks.Count==0 && swordBook.slots.All(id=>id==-1)))
                    {
                        swordBook=legacy.book;
                        swordBook.seed=held.thingIDNumber;
                        legacy.book=null;
                    }
                }
                swordBook??=new CompZhuxie{seed=held?.def==YJZDefOf.YJZ_Weapon_Zhuxie?held.thingIDNumber:Pawn.thingIDNumber};
                swordBook.owner=this;
                if(Scribe.mode==LoadSaveMode.Inactive)swordBook.path.Bind(OwnedPaths,4);
                return swordBook;
            }
        }

        internal float ThreadPower(Stitch s)
        {
            var path=RobePath.Blade((int)s)?Blade?.path:WornRobe?.Active;
            return path==null?0:RobePath.Strength(path.Power(s,Realm*10));
        }
        internal float BladeFactor => 1f + SealForce + .03f*ThreadPower(Stitch.Edge) +
            (Energy >= EnergyMax*.8f && EnergyMax>0 ? .04f*ThreadPower(Stitch.Clarity) : 0f);
        internal string RobeSeconds(int ticks) => (RobeCooldown(ticks)/60f).ToString("0.#")+"秒";
        internal string ElementSeconds(int ticks) => (ElementDelay(ticks)/60f).ToString("0.#")+"秒";
        internal int ElementDelay(int ticks) => RobeCooldown(ticks,true);
        internal int RobeCooldown(int ticks,bool element=false)
        {
            float haste = .03f*ThreadPower(Stitch.Tempo);
            if (element) haste+=.05f*ThreadPower(Stitch.Element);
            if (Shield>ShieldMax*.5f) haste+=.04f*ThreadPower(Stitch.Shell);
            if (Energy > EnergyMax*.5f) haste += .05f*ThreadPower(Stitch.Overflow);
            return Mathf.Max(1,Mathf.RoundToInt(ticks/(1f+Mathf.Min(3f,haste))));
        }
        // Attacks may be capped at 100 by the sword case. Limit repeatable robe
        // recovery against sustained fire using damage after all reductions.
        private float robeRecoveryBudget;
        private bool RestoreFromRobe(float amount)
        {
            float gain=Math.Min(amount,Math.Max(0f,ShieldMax-Shield));
            if(Find.TickManager.TicksGame<pureSuppressedUntil)
            {
                gain=Math.Min(gain,Math.Max(0f,robeRecoveryBudget));
                robeRecoveryBudget-=gain;
            }
            if(gain<=0) return false;
            Shield+=gain;
            return true;
        }

        // Keep the existing save field in game ticks. Normal time is the only
        // source of charges, including at the cultivation cap and during retreat.
        private const int HoneInterval=50;
        internal void RechargeHone()
        {
            const int cap=6*GenDate.TicksPerHour;
            var path=Blade?.path;
            if(path!=null && path.hone<cap && ThreadPower(Stitch.Hone)>0)
                path.hone=Math.Min(cap,path.hone+HoneInterval);
        }

        internal bool NeedsRobePractice
        {
            get
            {
                var robe=WornRobe;
                if(Realm<=0)return false;
                return robe!=null && (robe.focus<CompCloudWardrobe.FocusCost*3 ||
                    ThreadPower(Stitch.Dew)>0 && robe.Active.dew<15000);
            }
        }

        private void RobePractice(int ticks, float factor)
        {
            int time=Mathf.RoundToInt(ticks*factor);
            var r=WornRobe;
            if (r==null) return;
            var path=r.Active;
            path.quiet+=time;
            while(path.quiet>=2500){path.quiet-=2500;InvokeTraits(Omen.Practice);}
            r.focus=Math.Min(3*CompCloudWardrobe.FocusCost,r.focus+Mathf.RoundToInt(time*(1+.08f*ThreadPower(Stitch.Focus))));
            if(ThreadPower(Stitch.Dew)>0) path.dew=Math.Min(15000,path.dew+time);
            float mend=ThreadPower(Stitch.Mend);
            if(mend>0)
            {
                path.healing+=time;
                if(path.healing>=2500)
                {
                    if(Injuries(Pawn).Any())
                    {
                        HolyLight.Restore(Pawn,2f*mend*(path.healing/2500),sparks:false);
                        TraceWeave(Pawn,Stitch.Mend);
                    }
                    path.healing%=2500;
                }
            }
            float power=ThreadPower(Stitch.Still);
            if (power>0) RestoreFromRobe(ShieldMax*power*.1f*ticks/2500f);
        }
        private bool AdvanceRain(float ticks)
        {
            if (ticks>0 && swordRainNextChargeTick>0)
            {
                int now=Find.TickManager.TicksGame;
                if(swordRainNextChargeTick<=now){UpdateSwordRainCharges();return false;}
                int old=swordRainNextChargeTick;
                if(rainEarliest<=0) rainEarliest=Math.Min(swordRainNextChargeTick, now+150);
                swordRainNextChargeTick=Math.Max(Math.Max(now,rainEarliest),swordRainNextChargeTick-Math.Min(600,Mathf.RoundToInt(ticks)));
                bool reduced=swordRainNextChargeTick<old;
                UpdateSwordRainCharges();
                return reduced;
            }
            return false;
        }
        internal float RobeHitFactor(Thing target)
        {
            var path=Blade?.path;
            if(path==null) return 1f;
            if(target.def.category==ThingCategory.Building) return 1f+.12f*ThreadPower(Stitch.Siege)+(Seal(0)?2.5f:0);
            if(!(target is Pawn victim)) return 1f;
            float hp=victim.health.summaryHealth.SummaryHealthPercent;
            float bonus=hp<.5f ? .08f*ThreadPower(Stitch.Execution) : hp>=.9f ? .09f*ThreadPower(Stitch.First) : 0;
            if(path.chain==2) bonus+=.15f*ThreadPower(Stitch.Third)+(Seal(7)?2.1f:0);
            if(Seal(3) && Shield<.3f*ShieldMax)bonus+=.8f;
            if(hp<.5f && Seal(4))bonus+=1.2f;
            if(hp>=.9f && Seal(13))bonus+=1.2f;
            if(Seal(20)&&CompZhuxie.Evil(victim))bonus+=1.1f;
            if(Seal(21)&&YunjianziEntityRules.IsBoss(victim.TryGetComp<CompYunjianziEntity>()?.Role??-1))bonus+=1.6f;
            if(path.hone>=GenDate.TicksPerHour) bonus+=.18f*ThreadPower(Stitch.Hone);
            return 1f+bonus;
        }
        private void RobeStrike()
        {
            var path=Blade?.path;
            if(path==null) return;
            bool unshielded=Shield<=0f;
            if(path.chain==2){
                if(Seal(16) && RestoreFromRobe(ShieldMax*.12f))TraceSeal(Pawn,16);
                if(Seal(18))
                {
                    int old=blinkReadyTick;
                    AdvanceBlink(120);
                    if(blinkReadyTick<old)TraceSeal(Pawn,18);
                }
            }
            if(Seal(3) && unshielded && RestoreFromRobe(ShieldMax*.25f))TraceSeal(Pawn,3);
            if(Seal(14) && AdvanceRain(180))TraceSeal(Pawn,14);
            path.chain=(path.chain+1)%3;
            if(path.hone>=GenDate.TicksPerHour && ThreadPower(Stitch.Hone)>0)
            {
                path.hone-=GenDate.TicksPerHour;
                TraceWeave(Pawn,Stitch.Hone);
            }
            float drink=ThreadPower(Stitch.Drink);
            if(drink>0 && Energy<EnergyMax)
            {
                Energy+=drink*2;
                TraceWeave(Pawn,Stitch.Drink);
            }
            if(AdvanceRain(12*ThreadPower(Stitch.Rain)))TraceWeave(Pawn,Stitch.Rain);
            float heal=ThreadPower(Stitch.Riposte);
            if (heal>0 && RestoreFromRobe(ShieldMax*Math.Min(.20f,.005f*heal)))TraceWeave(Pawn,Stitch.Riposte);
        }
        private void RobeDefense(ref DamageInfo info)
        {
            if ((WornRobe==null && swordBook==null) || !info.Def.harmsHealth || info.Amount<=0) return;
            float resistance=.02f*ThreadPower(Stitch.Guard);
            if (Shield < .30f*ShieldMax) resistance+=.05f*ThreadPower(Stitch.Last);
            if(Pawn.pather?.Moving!=true) resistance+=.03f*ThreadPower(Stitch.Mountain);
            if(info.Def==DamageDefOf.Burn || info.Def==DamageDefOf.Flame) resistance+=.1f*ThreadPower(Stitch.Ash);
            var source=info.Instigator;
            if(Pawn.Spawned && source!=null && source.Spawned && source!=Pawn && source.Map==Pawn.Map)
            {
                int dist=source.Position.DistanceToSquared(Pawn.Position);
                if(dist>=64) resistance+=.05f*ThreadPower(Stitch.Far);
                if(dist<=4)
                {
                    resistance+=.05f*ThreadPower(Stitch.Close);
                    float recoil=ThreadPower(Stitch.Recoil);
                    int now=Find.TickManager.TicksGame;
                    if(recoil>0 && Shield>0 && source is Pawn enemy && enemy.HostileTo(Pawn) && now>=WornRobe.recoilReady)
                    {
                        WornRobe.recoilReady=now+300;
                        var stun=enemy.stances?.stunner;
                        if(stun!=null)
                        {
                            stun.StunFor(RobePath.Rewind(recoil,12,120),Pawn,addBattleLog:false);
                            TraceWeave(enemy,Stitch.Recoil);
                        }
                    }
                }
            }
            float amount=info.Amount/(1f+resistance);
            if(source is Pawn aggressor && source.Spawned && source.Map==Pawn.Map && source.HostileTo(Pawn))
                amount*=InvokeTraits(Omen.Hurt,aggressor,value:info.Amount);
            if(Seal(1)&&Pawn.pather?.Moving!=true)amount*=.65f;
            var medicine=WornRobe?.Active;
            if (medicine!=null && medicine.Armed(Stitch.Salve) && source!=null && source!=Pawn && source.HostileTo(Pawn))
            {
                float power=ThreadPower(Stitch.Salve);
                if (power>0 && medicine.Trigger(Stitch.Salve))
                {
                    float blocked=amount*Remedy.Cushion(power)/100f;
                    amount-=blocked;
                    Energy+=blocked;
                    TraceMedicine(Pawn,Stitch.Salve);
                }
            }
            if(source is Pawn foe && foe.HostileTo(Pawn) && amount>0 && medicine?.Spend(Stitch.Clock,Realm*10)==true)
            {
                Energy+=Math.Min(12f,amount*Insight.For((int)Stitch.Clock).amount*.01f);
                TraceWeave(Pawn,Stitch.Clock);
            }
            info.SetAmount(amount);
            int tick=Find.TickManager.TicksGame;
            if(tick>=pureSuppressedUntil) robeRecoveryBudget=0;
            pureSuppressedUntil=tick+300;
            robeRecoveryBudget=Math.Min(ShieldMax,robeRecoveryBudget+.6f*amount);
            float ret=ThreadPower(Stitch.Return)*4;
            if (ret>0 && Energy<EnergyMax)
            {
                Energy+=amount*ret/(100f+ret);
                TraceWeave(Pawn,Stitch.Return);
            }
        }
        private bool RescueShield(int now)
        {
            var robe=WornRobe;
            InvokeTraits(Omen.Break);
            BreakThunderSeed(robe);
            if(Seal(24))
            {
                bool ignite=Blade.emberUntil<=now;
                Blade.emberUntil=now+720;
                if(ignite)TraceSeal(Pawn,24);
            }
            CounterFlight(now);
            if(Pawn.Spawned && ThreadPower(Stitch.Shatter)>0 && now>=robe.shatterReady)
            {
                robe.shatterReady=now+600;
                TraceWeave(Pawn,Stitch.Shatter);
                BurstSwordWard();
            }
            float rescue=ThreadPower(Stitch.Rescue);
            if (rescue==0 || now<robe.rescueReady) return false;
            robe.rescueReady=now+60000;
            Shield=ShieldMax*Math.Min(.8f,.1f+.03f*rescue);
            TraceWeave(Pawn,Stitch.Rescue);
            return true;
        }
        private bool CastWithRobe(float amount,bool message=true) => PaySpellCost(amount,message,true);
        private bool PaySpellCost(float amount,bool message,bool allowRainEcho)
        {
            if (!TrySpend(amount,message)) return false;
            float cost=ThreadPower(Stitch.Rebate)*3,mirror=ThreadPower(Stitch.Mirror)*6,aftertaste=0f;
            float rebate=cost,cycle=0f,dew=0f;
            var path=WornRobe?.Active;
            if(path!=null)
            {
                if (amount>0 && path.Armed(Stitch.Aftertaste))
                {
                    float power=ThreadPower(Stitch.Aftertaste);
                    if (power>0 && path.Trigger(Stitch.Aftertaste)) aftertaste=Remedy.Sweet(power);
                }
                if(ThreadPower(Stitch.Cycle)>0)
                {
                    path.casts=(path.casts+1)%3;
                    if(path.casts==0){cycle=15*ThreadPower(Stitch.Cycle);cost+=cycle;}
                }
                if(path.dew>=2500 && ThreadPower(Stitch.Dew)>0)
                {
                    path.dew-=2500;
                    dew=12*ThreadPower(Stitch.Dew);
                    cost+=dew;
                }
            }
            if(allowRainEcho && AdvanceRain(18*ThreadPower(Stitch.Resonance)))
                TraceWeave(Pawn,Stitch.Resonance);
            float refund=amount*RobePath.Refund(cost+aftertaste);
            if (refund>0) Energy+=refund;
            if(amount>0)InvokeTraits(Omen.Cast,value:amount,room:Math.Max(0,amount*.8f-refund));
            if (aftertaste>0 && refund>amount*RobePath.Refund(cost))
                TraceMedicine(Pawn,Stitch.Aftertaste);
            if (refund>0)
            {
                float total=cost+aftertaste;
                if (cycle>0 && refund>amount*RobePath.Refund(total-cycle)) TraceWeave(Pawn,Stitch.Cycle);
                if (dew>0 && refund>amount*RobePath.Refund(total-dew)) TraceWeave(Pawn,Stitch.Dew);
                if (rebate>0 && refund>amount*RobePath.Refund(total-rebate)) TraceWeave(Pawn,Stitch.Rebate);
            }
            if (mirror>0 && RestoreFromRobe((amount-refund)*mirror/(100f+mirror)))
                TraceWeave(Pawn,Stitch.Mirror);
            return true;
        }
    }
}
