using System;
using System.Linq;
using Verse;

namespace Yunjianzi
{
    internal enum Omen { Hit, Shadow, Echo, Rain, Blink, Kill, Break, Thunder, Fire, Holy, Water, Wind, Machine, Volley, Practice, Cast, Hurt, Pill, Dodge }
    internal enum When { Alone, Crowd, LowWard, Third, Opening, Finish, Evil, Stunned, FullMana, LowMana, Far, Near, FullWard, Mark, Any, Wounded, Broken, Big, Heavy, Still, Moving }
    internal enum Gift { Daze, Cross, Rain, Blink, Scatter, Mend, Spark, Burst, Cage, Mana, Wave, Line, Fan, Ward, Pulse, Origin, Reverse, Gates, Meteor, Bell, Surf, Pin, Repair, Battery, Restart, Peer, Rally, GroupFix, WindLink, Worst, GroupBoot, BatteryAid, Pull, Soften, Guard, Hide, HealAlly, Triage, Mist, Bless, Shells, Store, Savor, Hold, Tea, Study, Clean, Seal, Kindle, ThunderStep, Refresh, Couple, Stride, Convert }

    // New entries have one identity, one event and one effect. Card art, rules
    // and descriptions all read the same record. Seconds here, ticks in saves.
    internal sealed class Insight
    {
        internal readonly Stitch id;
        internal readonly int school, grade, chance, seconds, amount;
        internal readonly string name, line, dao;
        internal readonly Omen at;
        internal readonly When condition;
        internal readonly Gift effect;
        private Insight(Stitch id,string name,int school,int grade,Omen at,When condition,Gift effect,
            int chance,int seconds,int amount,string line,string dao=null)
        {
            this.id=id; this.name=name; this.school=school; this.grade=grade; this.at=at;
            this.condition=condition; this.effect=effect; this.chance=chance; this.seconds=seconds;
            this.amount=amount; this.line=line; this.dao=dao;
        }

        internal static readonly Insight[] All = {
            new Insight(Stitch.SkyHook,"摘星",4,2,Omen.Hit,When.Alone,Gift.Daze,25,5,18,"五格内仅一敌，近斩令其眩晕"),
            new Insight(Stitch.SplitPeak,"划江",4,3,Omen.Hit,When.Crowd,Gift.Cross,40,6,28,"近斩敌群，于落点横纵穿刺"),
            new Insight(Stitch.Thorn,"逆鳞",4,2,Omen.Hit,When.LowWard,Gift.Rain,33,4,120,"剑罡不足三成时近斩，天剑雨回转"),
            new Insight(Stitch.TraceMoon,"步月",4,2,Omen.Hit,When.Third,Gift.Blink,100,2,75,"近斩第三剑，闪身斩回转"),
            new Insight(Stitch.FanOut,"惊鸿",4,3,Omen.Hit,When.Opening,Gift.Scatter,50,5,22,"近斩九成血以上目标，分剑攻旁敌"),
            new Insight(Stitch.LifeLine,"断水",4,3,Omen.Hit,When.Finish,Gift.Mend,25,8,4,"近斩四成血以下目标，疗愈自身"),
            new Insight(Stitch.ColdStar,"照胆",4,2,Omen.Hit,When.Evil,Gift.Spark,40,4,32,"近斩邪物，剑光从背后折返"),
            new Insight(Stitch.StoneCut,"解牛",4,3,Omen.Hit,When.Stunned,Gift.Burst,100,5,26,"近斩眩晕之敌，在其脚下引爆剑阵"),
            new Insight(Stitch.SkyWell,"天井",4,3,Omen.Hit,When.FullMana,Gift.Cage,20,7,18,"灵力八成以上时近斩，三剑围杀"),
            new Insight(Stitch.NightWatch,"守夜",4,2,Omen.Hit,When.LowMana,Gift.Mana,50,5,8,"灵力不足三成时近斩，汲灵"),
            new Insight(Stitch.DrawLotus,"剑莲",4,3,Omen.Hit,When.Third,Gift.Wave,33,6,26,"近斩第三剑，剑气自脚下爆开"),
            new Insight(Stitch.WhiteFlash,"白驹",4,2,Omen.Shadow,When.Far,Gift.Blink,20,4,60,"常随剑影命中八格外敌人，闪身斩回转"),
            new Insight(Stitch.ThinIce,"履冰",4,2,Omen.Shadow,When.Near,Gift.Daze,20,6,16,"常随剑影命中贴身之敌，震慑目标"),
            new Insight(Stitch.DawnDew,"晨霜",4,3,Omen.Shadow,When.Opening,Gift.Line,25,5,26,"常随剑影命中九成血以上敌人，直贯剑路"),
            new Insight(Stitch.BlackFeather,"玄翎",4,3,Omen.Shadow,When.Evil,Gift.Fan,20,6,18,"常随剑影命中邪物，从目标向外分剑"),
            new Insight(Stitch.CatchLight,"捕光",4,2,Omen.Shadow,When.FullWard,Gift.Rain,25,3,60,"剑罡八成以上，剑影命中使天剑雨回转"),
            new Insight(Stitch.BindSnow,"凝雪",4,3,Omen.Shadow,When.Mark,Gift.Burst,50,5,22,"常随剑影再中刻雪目标，引爆剑阵"),
            new Insight(Stitch.FineRain,"听雨",4,2,Omen.Echo,When.Any,Gift.Blink,20,5,90,"追击剑影造成伤害，闪身斩回转"),
            new Insight(Stitch.CloudRest,"息锋",4,3,Omen.Echo,When.LowWard,Gift.Ward,25,6,5,"剑罡不足三成，追击造成伤害时回盾"),
            new Insight(Stitch.HalfMoon,"弦月",4,2,Omen.Echo,When.Wounded,Gift.Mend,20,8,2,"负伤时追击造成伤害，疗愈自身"),
            new Insight(Stitch.PeakFall,"叩关",4,3,Omen.Rain,When.Crowd,Gift.Scatter,25,4,24,"天剑雨击中敌群，分剑追袭"),
            new Insight(Stitch.ThunderPool,"鸣涧",4,3,Omen.Rain,When.Any,Gift.Pulse,20,6,20,"天剑雨命中，震慑落点周围敌人"),
            new Insight(Stitch.WetBlade,"沾衣",4,2,Omen.Rain,When.LowMana,Gift.Mana,25,4,6,"灵力不足三成时天剑雨命中，汲灵"),
            new Insight(Stitch.Doorway,"留灯",4,3,Omen.Blink,When.Any,Gift.Origin,100,6,32,"闪身斩在出发处留下剑阵"),
            new Insight(Stitch.WindWheel,"回风",4,3,Omen.Blink,When.Any,Gift.Reverse,50,4,30,"闪身斩后，逆行一剑穿回原地"),
            new Insight(Stitch.Petrel,"飞燕",4,2,Omen.Blink,When.Any,Gift.Ward,33,5,4,"闪身斩落地回盾"),
            new Insight(Stitch.QuietEnd,"止戈",4,2,Omen.Kill,When.Any,Gift.Blink,50,3,120,"亲手斩敌，闪身斩回转"),
            new Insight(Stitch.Burial,"剑冢",4,3,Omen.Kill,When.Crowd,Gift.Fan,100,5,30,"亲手斩敌时附近仍有敌群，遗剑四散"),
            new Insight(Stitch.Exorcise,"辟祟",4,3,Omen.Kill,When.Evil,Gift.Rain,100,5,240,"亲手斩杀邪物，天剑雨回转"),
            new Insight(Stitch.WarmWine,"温酒",4,2,Omen.Kill,When.Wounded,Gift.Mend,50,7,5,"负伤时亲手斩敌，疗愈自身"),
            new Insight(Stitch.SwordTomb,"焚鞘",4,3,Omen.Break,When.Any,Gift.Cross,100,15,44,"剑罡破碎时，以自身为心纵横穿刺"),
            new Insight(Stitch.CloudGate,"天门开",4,3,Omen.Thunder,When.Any,Gift.Gates,100,15,45,"展开雷域，四道剑气贯穿阵心","thunder"),
            new Insight(Stitch.AshFall,"烬星",4,3,Omen.Fire,When.Any,Gift.Meteor,100,6,28,"飞焰每发一星，落剑一柄","fire"),
            new Insight(Stitch.PrayerBell,"闻钟",4,3,Omen.Holy,When.Any,Gift.Bell,100,12,32,"余音响起，逐一追击近敌并震慑","holy"),
            new Insight(Stitch.TideBlades,"分海",4,3,Omen.Water,When.Any,Gift.Surf,100,6,38,"排浪或沧海推敌后，飞剑沿浪追斩","water"),
            new Insight(Stitch.StormEye,"风眼",4,3,Omen.Wind,When.Any,Gift.Pin,100,8,32,"巽令锁敌，三剑依次穿过风标","wind"),
            new Insight(Stitch.Patch,"补天",1,2,Omen.Machine,When.Any,Gift.Repair,25,8,5,"神机造成伤害，修复自身损伤"),
            new Insight(Stitch.BorrowSun,"借日",1,2,Omen.Machine,When.FullMana,Gift.Battery,40,5,8,"主人灵力八成以上，神机命中自充"),
            new Insight(Stitch.AidLord,"奉主",1,3,Omen.Machine,When.LowWard,Gift.Ward,33,5,4,"主人剑罡不足三成，神机命中为主人回盾"),
            new Insight(Stitch.Rewire,"换骨",1,3,Omen.Machine,When.Broken,Gift.Restart,50,5,180,"破盾的神机命中，缩短自身重启"),
            new Insight(Stitch.CommonLife,"连枝",1,3,Omen.Machine,When.Any,Gift.Peer,25,6,12,"神机命中，为附近另一台残盾神机充能"),
            new Insight(Stitch.Fuel,"添薪",1,3,Omen.Machine,When.LowMana,Gift.Mana,33,6,12,"主人灵力不足三成，神机命中为主人回灵"),
            new Insight(Stitch.StandFast,"镇守",1,3,Omen.Machine,When.Near,Gift.Rally,20,8,5,"贴身护主的神机命中，周围机群回盾"),
            new Insight(Stitch.Bolt,"机括",1,3,Omen.Volley,When.Any,Gift.Daze,33,6,24,"两台神机交替命中同一敌人，震慑目标"),
            new Insight(Stitch.Bridge,"搭桥",1,3,Omen.Volley,When.Any,Gift.Couple,50,5,8,"两机交替命中同一敌人，双方各回盾"),
            new Insight(Stitch.Overhaul,"解甲",1,3,Omen.Break,When.Any,Gift.GroupFix,100,20,8,"主人破盾时，修复近处神机"),
            new Insight(Stitch.SpringWind,"东风",1,3,Omen.Wind,When.Any,Gift.WindLink,100,12,25,"颁下巽令，全场绑定神机充盾或加速重启","wind"),
            new Insight(Stitch.Inlay,"镶金",1,3,Omen.Practice,When.Any,Gift.Worst,100,0,9,"每打坐一小时，修复附近受损最重的神机"),
            new Insight(Stitch.Wake,"唤灵",1,3,Omen.Cast,When.Big,Gift.GroupBoot,33,10,150,"单次施术耗灵至少二十，催动附近神机重启"),
            new Insight(Stitch.RedSilk,"朱丝",1,3,Omen.Hurt,When.Heavy,Gift.BatteryAid,33,8,15,"遭敌重击，为附近缺盾最多的神机充能"),
            new Insight(Stitch.ReturnHome,"归巢",1,3,Omen.Pill,When.Any,Gift.Pull,100,20,240,"服丹时，附近破盾神机提前重启"),
            new Insight(Stitch.Moss,"青苔",2,2,Omen.Hurt,When.Still,Gift.Soften,20,4,30,"站定受敌攻击，化去本次部分伤害"),
            new Insight(Stitch.SnowCoat,"雪衣",2,2,Omen.Hurt,When.Far,Gift.Mana,25,5,5,"遭八格外敌人攻击，自身回灵"),
            new Insight(Stitch.LotusStep,"凌波",2,3,Omen.Hurt,When.Moving,Gift.Stride,33,5,120,"移动中遇袭，移速提升30%，持续"),
            new Insight(Stitch.CutCord,"绝弦",2,3,Omen.Hurt,When.Near,Gift.Daze,25,7,24,"贴身敌人来袭，震慑攻击者"),
            new Insight(Stitch.Diamond,"金刚",2,3,Omen.Hurt,When.Heavy,Gift.Soften,33,7,45,"遭敌重击，化去本次部分伤害"),
            new Insight(Stitch.Cicada,"金蝉",2,3,Omen.Hurt,When.LowWard,Gift.Pulse,25,10,20,"剑罡不足三成时遇袭，震慑贴身敌人"),
            new Insight(Stitch.Crane,"鹤归",2,3,Omen.Hurt,When.Wounded,Gift.Mend,20,10,3,"带伤遇袭，疗愈自身"),
            new Insight(Stitch.EmptySky,"空明",2,3,Omen.Hurt,When.FullMana,Gift.Guard,100,10,50,"灵力八成以上遇袭，耗十灵抵挡本击"),
            new Insight(Stitch.Hide,"蛰藏",2,3,Omen.Break,When.Any,Gift.Hide,100,20,35,"破盾后六秒内，再遇敌袭抵挡一次"),
            new Insight(Stitch.WhiteJade,"白璧",2,3,Omen.Break,When.Any,Gift.HealAlly,100,15,10,"破盾时，救治附近伤势最重的友军"),
            new Insight(Stitch.Dawn,"破晓",2,3,Omen.Break,When.Any,Gift.Mana,100,12,12,"剑罡碎裂时汲灵"),
            new Insight(Stitch.Lifeline,"生门",2,3,Omen.Pill,When.Wounded,Gift.Triage,100,20,8,"带伤服丹，优先治疗自身流血伤口"),
            new Insight(Stitch.QuietSnow,"霜降",2,3,Omen.Cast,When.LowWard,Gift.Mist,33,10,30,"低盾施术，六秒内下次敌袭减伤"),
            new Insight(Stitch.GoldenChoir,"众生灯",2,3,Omen.Holy,When.Any,Gift.Bless,100,12,8,"祝祷触发余音时，同时治疗附近友军","holy"),
            new Insight(Stitch.TideShell,"抱海",2,3,Omen.Water,When.Any,Gift.Shells,100,6,4,"排浪或沧海每冲击一敌，回复自身剑罡","water"),
            new Insight(Stitch.Ginseng,"丹泉",3,2,Omen.Pill,When.LowMana,Gift.Mana,100,15,15,"灵力不足三成时服丹，回复灵力"),
            new Insight(Stitch.StillLake,"止水",3,2,Omen.Practice,When.Any,Gift.Store,100,0,1,"每打坐一小时蓄一息，下次施术回灵"),
            new Insight(Stitch.DoubleLotus,"并蒂",3,3,Omen.Cast,When.Big,Gift.Ward,25,6,5,"单次施术耗灵至少二十，回盾"),
            new Insight(Stitch.Qilin,"麒麟",3,3,Omen.Cast,When.Any,Gift.HealAlly,20,10,5,"施术时，治疗附近伤势最重的友军"),
            new Insight(Stitch.EmptyCup,"空杯",3,3,Omen.Cast,When.LowMana,Gift.Savor,100,12,6,"灵力降至三成以下，施术后下一次施术返灵"),
            new Insight(Stitch.Clock,"斗转",3,3,Omen.Cast,When.FullWard,Gift.Convert,25,5,25,"八成盾以上施术，下次受击转灵"),
            new Insight(Stitch.Grace,"承露",3,3,Omen.Practice,When.Any,Gift.Hold,100,0,15,"每打坐一小时蓄一滴，遇袭时消耗减伤"),
            new Insight(Stitch.NewLeaf,"新叶",3,3,Omen.Pill,When.Any,Gift.Tea,100,20,3,"服丹后，三次施术各回盾3%"),
            new Insight(Stitch.EmptyScroll,"无字",3,3,Omen.Pill,When.Any,Gift.Study,33,60,1250,"服丹时，获得半小时打坐的凝神进度"),
            new Insight(Stitch.SixStars,"六曜",3,3,Omen.Cast,When.Third,Gift.Clean,100,8,180,"每第三次施术，冷却最久的道术回转"),
            new Insight(Stitch.MirrorLake,"静潭",3,3,Omen.Cast,When.Still,Gift.Triage,20,10,4,"站定施术，优先治疗自身流血伤口"),
            new Insight(Stitch.HoldBreath,"屏息",3,3,Omen.Practice,When.Any,Gift.Seal,100,0,1,"每打坐一小时蓄势，可令一次道术加速"),
            new Insight(Stitch.Charcoal,"余烬",3,3,Omen.Fire,When.Any,Gift.Kindle,100,8,2,"飞焰齐射后，立即重聚两颗火星","fire"),
            new Insight(Stitch.ThunderDrum,"雷鼓",3,3,Omen.Thunder,When.Any,Gift.ThunderStep,100,15,360,"雷域延长十秒，雷遁回转","thunder"),
            new Insight(Stitch.PassingLamp,"传灯",3,3,Omen.Cast,When.Any,Gift.Refresh,20,12,120,"施术延长战斗药力"),
            new Insight(Stitch.ParryReturn,"回锋",4,2,Omen.Dodge,When.Any,Gift.Spark,100,3,30,"闪避近战攻击或子弹时，额外反斩攻击者，造成伤害。"),
            new Insight(Stitch.ParrySplit,"分月",4,3,Omen.Dodge,When.Any,Gift.Fan,100,6,22,"闪避近战攻击或子弹时，额外斩击攻击者周围5格内至多 3 名其他敌人，各造成伤害。"),
            new Insight(Stitch.ParryEscort,"应弦",1,2,Omen.Dodge,When.Any,Gift.Couple,100,4,18,"闪避近战攻击或子弹时，12 格内最近的绑定神机对攻击者追加1次攻击，造成伤害。"),
            new Insight(Stitch.ParryCover,"借伞",1,3,Omen.Dodge,When.Any,Gift.Shells,100,8,1,"闪避近战攻击或子弹时，为 9 格内护盾比例最低的其他友军拦截1枚敌弹。持续 6 秒。"),
            new Insight(Stitch.ParryTrap,"绊影",2,2,Omen.Dodge,When.Any,Gift.Pin,100,6,120,"闪避近战攻击或子弹时，额外风缚攻击者 2 秒。对建筑无效。"),
            new Insight(Stitch.ParryVeil,"蜕蝉",2,3,Omen.Dodge,When.Any,Gift.Mist,100,12,180,"闪避近战攻击或子弹时，获得残影。3 秒内额外抵挡1次伤害。"),
            new Insight(Stitch.ParryBreeze,"乘岚",3,2,Omen.Dodge,When.Any,Gift.Stride,100,8,180,"闪避近战攻击或子弹时，自身及6格内友军移动速度额外提高 100%，持续 3 秒。"),
            new Insight(Stitch.ParryCircle,"散花",3,3,Omen.Dodge,When.Any,Gift.Wave,100,9,3,"闪避近战攻击或子弹时，额外释放震波，将 4 格内的敌人向外击退 3 格。"),
        };
        internal const int First=(int)Stitch.SkyHook;
        internal static Insight For(int id)=>id>=First && id<First+All.Length ? All[id-First] : null;
        internal static string Label(int id,string normal) => For(id)?.dao is string path
            ? "极品 · "+YunjianziSkills.DaoName(path) : normal;

        internal static int Grade(int id) => For(id)?.grade ?? (Stitch)id switch {
            Stitch.First or Stitch.Third or Stitch.RainStore or Stitch.Resonance or Stitch.Stars or Stitch.Brand or
            Stitch.Downpour or Stitch.Rift or Stitch.LastGift or Stitch.Counter or Stitch.Forge or
            Stitch.Rescue or Stitch.Recoil or Stitch.Mend or Stitch.Shatter or Stitch.Truce or Stitch.Pure or
            Stitch.Dew or Stitch.Cycle or Stitch.Mirror or Stitch.Song or Stitch.Salvo or Stitch.Reboot or
            Stitch.Repair or Stitch.Siphon or Stitch.Relay or Stitch.Formation or Stitch.Link or
            Stitch.GoldThread or Stitch.Rekindle or Stitch.Torch or Stitch.ShareScent or Stitch.ThunderSeed or
            Stitch.Salve or Stitch.Aftertaste or Stitch.Lingering or Stitch.Blend => 3,
            Stitch.Execution or Stitch.Clarity or Stitch.Drink or Stitch.Risk or Stitch.Hone or Stitch.LightningStep or
            Stitch.Twin or Stitch.Pierce or Stitch.RecallEdge or Stitch.Ricochet or Stitch.Spirit or
            Stitch.Last or Stitch.Still or Stitch.Return or Stitch.Ash or Stitch.Mountain or Stitch.Overflow or
            Stitch.Low or Stitch.Shell or Stitch.Element or Stitch.Tide or Stitch.Hunt or Stitch.Cull or Stitch.Ambush or
            Stitch.Escort or Stitch.Workshop or Stitch.Scout or Stitch.Beam => 2,
            _=>1
        };
        internal static int Bit(string path)=>path switch{
            "thunder"=>1, "fire"=>2, "holy"=>4, "water"=>8, "wind"=>16, _=>0
        };
        internal int bit=>Bit(dao);
        internal static string Required(string path)=>path switch {
            "thunder"=>YunjianziSkills.ArrayCore, "fire"=>YunjianziSkills.FireVolley,
            "holy"=>YunjianziSkills.Resonance, "water"=>YunjianziSkills.Wave,
            "wind"=>YunjianziSkills.WindOrder, _=>null
        };
        internal Stitch Glyph => effect switch {
            Gift.Gates or Gift.ThunderStep or Gift.Pulse=>Stitch.ThunderSeed,
            Gift.Kindle or Gift.Meteor=>Stitch.Torch,
            Gift.Bless or Gift.Bell=>Stitch.ShareScent,
            Gift.WindLink or Gift.Pin=>Stitch.LightningStep,
            Gift.Surf or Gift.Shells=>Stitch.Tide,
            Gift.Line or Gift.Cross or Gift.Spark=>Stitch.Pierce,
            Gift.Cage or Gift.Fan or Gift.Scatter=>Stitch.Stars,
            Gift.Burst or Gift.Wave or Gift.Origin=>Stitch.Downpour,
            Gift.Reverse=>Stitch.Rift,
            Gift.Daze=>Stitch.Shatter, Gift.Tea=>Stitch.Blend,
            Gift.Couple or Gift.Battery or Gift.Peer or Gift.GroupBoot or Gift.Restart or Gift.Rally=>Stitch.Reboot,
            Gift.Clean or Gift.Seal or Gift.Refresh=>Stitch.Tempo,
            _=>Ink
        };
        internal Stitch Ink => effect switch {
            Gift.Rain or Gift.ThunderStep or Gift.Clean or Gift.Seal=>Stitch.Rain,
            Gift.Stride or Gift.Blink or Gift.Daze or Gift.Pulse=>Stitch.LightningStep,
            Gift.Soften or Gift.Guard or Gift.Hide or Gift.Hold or Gift.Mist=>Stitch.Recoil,
            Gift.Mend or Gift.Triage or Gift.HealAlly or Gift.Bless or Gift.GroupFix or Gift.Worst or Gift.Repair=>Stitch.Mend,
            Gift.Ward or Gift.Tea or Gift.Shells=>Stitch.Riposte,
            _=>school==4 ? Stitch.Hone : school==1 ? Stitch.Siphon : Stitch.Drink
        };

        internal string DodgeLines => id switch {
            Stitch.ParryReturn=>"闪避时，反斩攻击者，\n造成伤害。",
            Stitch.ParrySplit=>"闪避时，斩击攻击者周围\n5格内至多3名其他敌人，\n各造成伤害。",
            Stitch.ParryEscort=>"闪避时，12格内最近的\n绑定神机对攻击者\n追加1次攻击。",
            Stitch.ParryCover=>"闪避时，为9格内护盾比例\n最低的队友提供保护，\n6秒内拦截1枚敌弹。",
            Stitch.ParryTrap=>"闪避时，风缚攻击者2秒。\n对建筑无效。",
            Stitch.ParryVeil=>"闪避时，获得残影，\n3秒内抵挡1次伤害。",
            Stitch.ParryBreeze=>"闪避时，自身及6格内\n友军移速翻倍，持续3秒。",
            Stitch.ParryCircle=>"闪避时，将4格内的敌人\n向外击退3格。",
            _=>line
        };

        internal string Description
        {
            get
            {
                if(at==Omen.Dodge)return DodgeLines.Replace("\n","");
                string value=effect switch{
                    Gift.Stride or Gift.Blink or Gift.Rain or Gift.Restart or Gift.GroupBoot or Gift.Pull or Gift.Clean or Gift.ThunderStep or Gift.Refresh => $" {amount/60f:0.##}秒",
                    Gift.Daze or Gift.Pulse => $" {amount/60f:0.##}秒",
                    Gift.Couple or Gift.Convert or Gift.Battery or Gift.Peer or Gift.Ward or Gift.Rally or Gift.BatteryAid or Gift.Soften or Gift.Hide or Gift.Mist or Gift.Guard => $" {amount}%",
                    Gift.Gates or Gift.Meteor or Gift.Bell or Gift.Surf or Gift.Pin or Gift.Origin or Gift.Wave or
                    Gift.Cage or Gift.Scatter or Gift.Burst or Gift.Reverse or Gift.Line or Gift.Cross or Gift.Fan or Gift.Spark => $"·每剑{amount}%",
                    Gift.Tea or Gift.Study or Gift.Kindle=>"",
                    Gift.Store=>" 2点",Gift.Hold=>$" {amount}%",Gift.Seal=>" 1秒",
                    Gift.Shells=>$" {amount}%（至多三敌）", Gift.WindLink=>" 25%或6秒",
                    _=>$" {amount}点"
                };
                return (chance<100 ? $"{chance}%起 · " : "")+line+value;
            }
        }
        internal string Tip(RobePath path)
        {
            string t="";
            if(dao!=null)t+="\n"+YunjianziSkills.DaoName(dao)+" · 需实修「"+YunjianziSkills.Get(Required(dao)).Label+"」。洗去道途后退回本次参悟。";
            if(seconds>0)t+=$"\n间隔 {seconds} 秒。";
            var pulse=path.Pulse(id);
            if(pulse!=null && Find.TickManager!=null)
            {
                int now=HolyLight.Now;
                if(pulse.ready>now)t+=$"  还需 {(pulse.ready-now)/60f:0.#} 秒。";
                if(pulse.charges>0 && (pulse.until<=0 || pulse.until>now))t+=$"\n已蓄 {pulse.charges} 次。";
            }
            if(chance<100)t+=$"\n未触发时下次增加 {chance} 个百分点，触发后复原。当前 {path.Odds(this)}%。";
            if(at==Omen.Dodge)return t;
            if(at==Omen.Machine)t+="\n仅绑定神机实际造成伤害时判定，每机每秒至多一次，触发间隔全队共享。";
            if(at==Omen.Volley)t+="\n两秒内由不同的绑定神机造成伤害。";
            if(at==Omen.Practice)t+="\n按有效打坐时长计算。";
            if(condition==When.Heavy)t+="\n重击指减伤前至少 40 点伤害。";
            if(condition==When.Crowd || condition==When.Alone)t+="\n以命中点为中心，五格内至少两敌算敌群。";
            if(condition==When.Near)t+="\n贴身范围为两格。";
            if(condition==When.LowWard)t+="\n低盾指剑罡不足三成。";
            if(effect is Gift.Repair or Gift.GroupFix or Gift.Worst or Gift.Peer or Gift.Rally or Gift.BatteryAid or Gift.GroupBoot or Gift.Pull)
                t+="\n神机须与主人同图，群体效果最多三台，附近范围为主人十二格内。";
            if(effect is Gift.Rain or Gift.Blink or Gift.Clean or Gift.Seal or Gift.ThunderStep)t+="\n仅缩短现有冷却，不能储存额外次数。";
            if(effect is Gift.Ward or Gift.Tea or Gift.Shells)t+="\n持续受击期间，回盾合计最多抵回所受伤害的六成。";
            t+=effect switch{
                Gift.Convert=>"\n六秒内一次，按减伤后的伤害回灵，最多 12 点，不抵消伤害。",
                Gift.Couple=>"\n两台神机分别回盾，破盾重启期间无效。",
                Gift.Tea=>"\n每次回复 3% 剑罡，再服时刷新次数。",
                Gift.Refresh=>"\n每次服丹最多延长一次，不重置已用药效。",
                Gift.Savor or Gift.Store=>"\n与其他返灵合计最多返还八成耗灵。",
                Gift.Hold or Gift.Store or Gift.Seal=>"\n最多积攒三次，每次用一份。",
                Gift.Clean=>"",
                Gift.Guard=>"\n须至少有十点灵力，每击额外减伤合计不超过六成。",
                Gift.Soften or Gift.Hide or Gift.Mist=>"\n每击额外减伤合计不超过六成。",
                Gift.HealAlly or Gift.Bless=>"\n八格内友方人形，群疗最多三人，不含自己。",
                Gift.Scatter or Gift.Fan=>"\n五格内至多三个其他敌人。",
                Gift.Pulse=>"\n两格内至多三个敌人。",
                Gift.Bell=>"\n八格内至多四敌，各眩晕半秒。",
                Gift.Surf=>"\n至多三名被浪击中的敌人，每人一次。",
                Gift.Cross or Gift.Gates=>"\n每道剑气最多穿透三敌，受墙壁阻挡。",
                Gift.Origin or Gift.Burst or Gift.Wave or Gift.Meteor=>"\n每剑波及两格内至多四敌。",
                _=>""
            };
            if(effect is Gift.Clean or Gift.Seal)t+="\n作用于星落如雨、排浪、沧海横流、巽令和雷遁中剩余冷却最长的一招。";
            if(school==4 && Description.Contains("每剑"))t+="\n按本境基础剑伤结算，追击不触发近斩连段。";
            return t;
        }
    }
}
