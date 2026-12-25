using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal static class YunjianziSkills
    {
        internal const string BookTitle = "问道录";
        public const string SummonZhuxie = "sword.summon";
        public const string Prayer = "holy.prayer", Bless = "holy.bless", Praise = "holy.praise",
            Reward = "holy.reward", Guard = "holy.guard", Resonance = "holy.resonance", Wish = "holy.wish";
        public const string WindSign = "wind.sign", EastWind = "wind.east", TraceWound = "wind.trace",
            WindSleeve = "wind.sleeve", WindOrder = "wind.order", ClearCover = "wind.cover", WindChorus = "wind.chorus",
            WindBell = "artifact.wind.bell";
        public const string Tread = "water.tread", Wave = "water.wave", Boat = "water.boat",
            Recoil = "water.recoil", HighTide = "water.high", EscortTide = "water.escort", Ocean = "water.ocean", Jade = "artifact.water.jade";
        public const string Necklace = "artifact.holy.necklace";
        public const string EmberBody = "suiming.ember";
        public const string FireVolley = "suiming.volley";
        public const string HeatWard = "suiming.heat";
        public const string FlameRenewal = "suiming.renewal";
        public const string MeteorRain = "suiming.rain";
        public const string ScarletMantle = "suiming.mantle";
        public const string FlameEcho = "suiming.echo";
        public const string FireGourd = "artifact.suiming.gourd";
        public const string ArrayCore = "array.core";
        public const string ArrayRecovery = "array.recovery";
        public const string ArrayTeleport = "array.teleport";
        public const string SwordEnchantment = "sword.enchantment";
        public const string SwordWard = "sword.ward";
        public const string ArrayLightning = "array.lightning";
        public const string ArrayEdgeSlow = "array.edge.slow";
        public const string SwordShadowsI = "sword.shadows.1";
        public const string BlinkStrike = "sword.blink";
        public const string SwordRain = "sword.rain";
        public const string CloudSwordArray = "sword.cloudarray";
        public const string SwordRainGolden = "sword.rain.golden";
        public const string SwordRainSpirit = "sword.rain.spirit";
        public const string LightningEnchantment = "sword.lightning";
        public const string ChainLightningEnchantment = "sword.lightning.chain";
        public const string MovingArray = "array.moving";
        public const string ArrayTeleportShock = "array.teleport.shock";
        public const string SwordShadowsII = "sword.shadows.2";
        public const string BlinkChain = "sword.blink.chain";
        public const string SwordHealing = "sword.healing";
        public const string DeathLock = "sword.deathlock";
        public const string AllyArrayShield = "array.allyshield";
        public const string ArrayBarrier = "array.barrier";
        public const string ArrayEdgeStun = "array.edge.stun";
        public const string SwordShadowsIII = "sword.shadows.3";
        public const string ArmorIgnore = "sword.armorignore";
        public const string ShadowAffixes = "sword.shadowaffixes";
        public const string ArrayReflect = "array.reflect";
        public const string ArrayStorm = "array.storm";
        public const string ArrayTeleportMastery = "array.teleport.mastery";
        public const string SanyuanMiyi = "artifact.sanyuan.miyi";
        public const string JiuxiaoXianxu = "array.jiuxiao.xianxu";
        public const string ShenjiSummon = "shenji.summon";
        public const string ShenjiGatling = "shenji.gatling";
        public const string ShenjiRocketJump = "shenji.rocketjump";
        public const string ShenjiShield = "shenji.shield";
        public const string ShenjiPairControl = "shenji.paircontrol";
        public const string ShenjiDualControl = "shenji.dualcontrol";
        public const string ShenjiAdvancement = "shenji.advancement";
        public const string ShenjiGauss = "shenji.gauss";
        public const string ShenjiAccessories = "shenji.accessories";
        public const string ShenjiRecallRepair = "shenji.recallrepair";
        public const string ShenjiDarkShield = "shenji.darkshield";
        public const string ShenjiLegendaryFirepower = "shenji.legendary";
        public const string ShenjiRicochetLaser = "shenji.ricochetlaser";
        public const string ShenjiQuadControl = "shenji.quadcontrol";
        public const string ShenjiWyvern = "shenji.wyvern";

        public static readonly List<YunjianziSkillNode> All = new List<YunjianziSkillNode>
        {
            N(SummonZhuxie, "诛邪剑契", "以灵力呼唤已经认主的诛邪，使仙剑回到手中。", 1, 0, 2),
            N(WindSign, "引风式", "诛邪出剑加快。转攻新敌时，剑影乘风疾行，剑击留下四秒风信。", 1, 7, 0),
            N(EastWind, "借东风", "朝风信目标接近的友军移速提高25%，首次向它出手的准备时间缩短30%。", 2, 7, 1, WindSign),
            N(TraceWound, "循隙", "诛邪与剑影循风信追伤。优先沿原伤处刺入其下仍完好的内部器官；无对应器官时追击原伤部位。", 2, 7, 0, WindSign),
            N(WindSleeve, "风入袂", "剑光横截同伴受到的一次近战命中，再留一层可吸收20点伤害的风盾，持续三秒。全队共用四秒回援间隔。", 3, 7, 1, EastWind),
            N(WindOrder, "巽令", "指定敌人号令八秒。己方每段实际命中追加6点风伤，神机优先集火。敌人死亡时风信传至十二格内最近敌人。冷却二十四秒。右键可开续令，只对原来手选的目标续令。", 4, 7, 0, TraceWound),
            N(ClearCover, "开云", "同伴向风信目标射击时，掩体拦截几率减半。仍需能够射到目标。", 4, 7, 1, WindSleeve),
            N(WindChorus, "八风同律", "令已征召或接战、射界可及的同伴合击一次。没有风信时可指定敌人，各自使用实际武器，随后恢复正常攻击节奏。冷却六十秒。", 5, 7, 1, WindOrder, ClearCover),
            N(HeavenSpring, "天工机簧", "真玉钢为弦，日凌晶为枢。机簧可纳入常服，也可装入三垣秘仪斗、候风铎、九霄神光仪或镇岳天矛。\n\n真玉钢 ×6　高级零部件 ×1　日凌晶 ×4　辉钢 ×8\n常服或均衡吸收可得4800点淬炼值，保底一次绝品三选一。", 3, 3, 2),
            N(VineScale, "长生藤甲片", "药汁入布，藤脉自生。甲片可淬炼道袍，也可制成九霄天铠或九霄镇岳铠的内衬。\n\n魔菇布 ×40　草药 ×12　日光果实 ×24　灵气丹 ×3\n轻甲或均衡吸收可得4800点淬炼值，保底一次绝品三选一。", 3, 3, 3),
            N(CloudBrocade, "云间织锦", "以金线织入云雷纹，将一缕清气留在经纬之间。织锦可炼制九霄仙絮、应愿璎珞，也可供灵宝鉴吸收。\n\n羽仿布 ×60　翡翠 ×12　黄金 ×20　道源丹 ×1\n礼装或均衡吸收可得4800点淬炼值，保底一次绝品三选一。", 3, 3, 4),
            N(Alchemy, "炼丹炉", "筑基自悟炉法，可在青灵之玉建造一座炼丹炉。按丹方投料，炉火自行温养成丹。丹炉默认自动收取敌尸，缺火时优先搬运。可在「添火」页调整筛选。燃火时炼制速度翻倍。\n\n归元丹 · 回灵　　续脉丹 · 疗伤\n灵气丹 · 增修　　凝神丹 · 重抽与洗纹\n坐忘丹 · 入定　　道源丹 · 重选道途\n\n身披道袍服丹，药性留为丹引。可在「灵宝鉴」参悟或洗纹时引出不同衣纹。", 2, 3, 0),
            N(WindBell, "候风铎", "于友军前方悬铎四秒，收铎按格挡数还击。截满九弹时自动反击，风墙向前展开二十六格，末端宽十一格，不能穿墙。风缚拘束近旁至多两名受伤敌人，满蓄反击时续缚。", 4, 3, 6, WindSign),
            N(Tread, "踏浪身", "交战时移速提高30%。每行两格从脚下泛起一道涟漪，1秒扩至最大，保持1.5秒后消散。站定时，上一道消散后再泛起下一道。最大半径从练气时的3格起，每提升一个境界增加0.75格，化神时达6格。水灵的涟漪也随境界扩大。", 1, 6, 0),
            N(Wave, "排浪", "以自身为中心起浪。五格内敌人受32点冲击，向外推四格。冷却十二秒。", 2, 6, 0, Tread),
            N(Boat, "同舟", "涟漪扩至友方脚下时，提高其移速并降低所受近战伤害。一、二、三重水纹分别加成25%、35%、45%，最多三重。每离开一道水纹或水纹消散时，立即按剩余覆盖层数结算。", 2, 6, 1, Tread),
            N(Recoil, "回澜护身", "受到近战攻击时自动卸去本次伤害的60%，对三格内敌人造成24点冲击并推开三格。独立冷却八秒。", 3, 6, 0, Wave),
            N(HighTide, "重澜", "排浪扩大至八格，造成64点冲击并推敌六格。撞上墙或山岩再受32点冲击。", 4, 6, 0, Recoil),
            N(EscortTide, "护舟潮", "交战时，周围二十四格内清醒的友方也会自动泛起涟漪，按云间子低两个境界计算，最低练气。范围内的同舟友方受到近战攻击时自动起浪，对三格内敌人造成24点冲击并推开三格。每人独立冷却十二秒。", 4, 6, 1, Boat),
            N(Ocean, "沧海横流", "能命中敌人时自动发动。自身施展重澜，所有同舟友方各起一浪，覆盖六格、推敌五格。重叠的浪分别伤敌。一次消耗灵力上限的10%，至少12点。独立冷却六十秒，不占用排浪冷却。", 5, 6, 1, HighTide, EscortTide),
            N(Jade, "沧浪佩", "排浪时为沿途友方回补48点护盾，无盾者获得六秒水衣。佩戴后可主动召出三只水元素，每只每1.5秒向8格内最近的可见敌人发射一枚水弹，造成6点基础伤害。可下令一同起浪，也会遇敌自动起浪，每只各造成12点冲击。水灵被击溃时爆发归潮，冲击六格内的敌人，造成32点伤害并推开四格。自然消散不触发。", 4, 3, 5, Tread),
            N(Prayer, "静心祝", "驻足祝祷，每秒恢复8点剑罡。移动或攻击即收势。", 1, 5, 0),
            N(Bless, "祝锋", "同图友方实际伤敌时追加4点圣光伤害。锋颂每层再加2点。", 2, 5, 1, Prayer),
            N(Praise, "护主赞", "友方击倒最近十秒伤过云间子的敌人，为她包扎流血最重的伤口。", 2, 5, 0, Prayer),
            N(Reward, "酬锋赞", "亲自击倒最近十秒伤过友方的敌人，为每名获救者疗伤或修复8点，并各加一层锋颂。锋颂持续20秒，可叠三层；满层后的下一次伤敌还礼，回补云间子18点剑罡。", 3, 5, 1, Bless),
            N(Guard, "圣卫侍机", "为同图每台己方神机各唤一名随行圣卫，拦截近敌并将贴身者推开一格。守护20秒，冷却40秒。右键可开续召，手动召出后若神机仍受威胁，冷却结束时再次守护。脱战六秒即止。", 4, 5, 1, Reward),
            N(Resonance, "余音", "祝祷至少三秒后收势，接下来六秒继续回罡，八格内友方获得可吸收24点伤害的临时护盾。右键「静心祝」可选满三秒收势。", 4, 5, 0, Praise),
            N(Wish, "大愿如是", "二十秒内借得其他次等道途金丹及以下的技能。主动与被动均生效，冷却两分钟。", 5, 5, 0, Guard, Resonance),
            N(Necklace, "应愿璎珞", "金丹明圣法宝。易位救友，借众愿疗伤。友军每实际叠一层锋颂记一愿，十愿齐应，至多照击二十敌。可切换手动蓄愿，满十愿后择机施放。", 4, 3, 4, Prayer),
            N(EmberBody, "星火身", "交战中每两秒凝成一枚绕身火星。练气至化神上限依次为一至五枚，火星只在施展飞焰时出击。", 1, 4, 0),
            N(FireVolley, "飞焰", "指定敌人或地面，环身火星齐射；脱战时可临时引一星，命中后留下火苗并开始重新凝聚。燧焰火法含八成术法、两成热伤。", 2, 4, 0, EmberBody),
            N(HeatWard, "辟暑真身", "免疫环境高温造成的中暑及灼伤。", 2, 4, 1, EmberBody),
            N(FlameRenewal, "浴火还真", "来袭火焰转为疗伤与剑罡。交战中敌人死于火焰，原处留下持续燃烧的火苗。", 3, 4, 1, HeatWard),
            N(MeteorRain, "星落如雨", "主动召下三轮星火，在全图已显露的敌群间分批落下并留下火苗。无敌时可指定地面。冷却二十秒。", 4, 4, 0, FireVolley),
            N(ScarletMantle, "赤霞身", "交战中每行进一格蓄起一层赤霞，最多十层。下一次受到至少二十点的重击时，每层抵去五点伤害。", 4, 4, 1, FlameRenewal),
            N(FlameEcho, "分焰化身", "从地图上的火焰唤出持诛邪剑影的分身，最多五具。同时继承剑术修为，剑击附火，被击灭时爆发焰浪。右键可开落星化身，手动施展星落如雨后从本轮余焰接续一次。", 5, 4, 0, MeteorRain, ScarletMantle),
            N(FireGourd, "栖霞葫芦", "金丹燧焰法宝。一次巡飞三处倾火，首处可手动指定，后续优先另择敌群。每片火泊沿流向铺满3×5格，留地二十四秒，每半秒灼伤其上的敌人。到期时，火泊覆盖的每格都会喷出地火，每个敌人受一次24点基础伤害。多片火泊的伤害可叠加。火焰消散，回补剑罡。", 4, 3, 3, EmberBody),
            N(ArrayCore, "领域展开", "从练气起，以自身为中心展开随身霄雷领域，供雷遁与雷枪施法。消耗50点灵力，持续60秒。也可直接为雷遁或万钧天狱选点，确认后一起开阵。初次择定此途，占用一席道途名额。", 1, 1, 0),
            N(ArrayTeleport, "雷遁", "筑基后可借雷光瞬移至领域内的可站立位置。若未展开领域，另耗50点灵力开阵。", 2, 1, 1, ArrayCore),

            N(SwordEnchantment, "雷炁洗锋", "剑击附带镇压，使生灵短暂失神、机械失灵。目标受到控制后会暂时适应。", 2, 1, 0, ArrayCore),
            N(SwordWard, "剑罡卫形", "增强护体剑罡，使其能承受更多冲击，脱离攻击后也恢复得更快。", 2, 0, 0, SummonZhuxie),

            N(SwordShadowsI, "双仪分光", "遇敌自动放出剑影，分头贯穿敌阵，游弋再击。周围无敌时自动收剑。", 3, 0, 1, SummonZhuxie),
            N(BlinkChain, "神行逐寇", "缩地斩杀目标后，继续追向附近敌人。每次追击照常扣费，保留至少一成灵力和一次已悟雷遁所需的灵力。", 3, 0, 2, BlinkStrike),
            N(SwordRainGolden, "九霄剑阵", "改进天剑雨，使其能积蓄更多跃击，并扩大连斩的范围。", 3, 0, 3, SwordRain),
            N(BlinkStrike, "缩地御剑", "闪至敌后，持诛邪蓄势一斩。若身后受阻，便从侧旁切入。征召时可自动施展，落地后依照兵器原有节奏接续近战。", 2, 0, 2, SummonZhuxie),
            N(SwordRain, "天剑垂象", "万剑归一，凌空劈阵。剑影尽归掌中，随一剑劈落而散，虚影继而穿阵八斩。剑雨范围随修为扩大。", 2, 0, 3, SummonZhuxie),
            N(CloudSwordArray, "云海剑匣", "紫府境花费1点灵力参悟，在米莉拉研究页完成2000进度后，可于仙器炼制台炼制。佩戴后获得以下效果：\n\n六剑归匣：额外增加6道常随剑影，自行寻敌攻伐。\n灵机周流：灵力自然恢复速度提高50%，移动速度增加0.5格/秒，近战与射击冷却系数各降低0.2。\n剑罡护主：剑罡上限提高50%，单次伤害最高按100点结算。剑罡受损越过三分之一刻度时，向5格内敌人爆发剑气，并将敌方单位击退至多4格。\n御剑助工：未征召且周围无敌时，双剑协助云间子建造、拆除、维修、采割、采矿、制作、清洁及清雪除沙，到位后出力加倍。余剑清扫十格内家园，随建随筑、随扫随清。佩戴即生效，不耗灵力。征召或遇敌时暂停，安全后自动恢复。", 3, 3, 0),
            N(ArrayTeleportShock, "紫电惊雷", "雷遁落定时释放震雷，推开附近敌人并以电磁脉冲扰乱机械。化神时震雷随境界自动进阶。", 3, 1, 1, ArrayTeleport),

            N(SwordShadowsII, "四象巡天", "维系更多剑影，分路贯穿敌阵。回程遇敌时，剑影会立即转向。金丹时常随剑影基础伤害为诛邪的62%。", 4, 0, 1, SwordShadowsI),
            N(LightningEnchantment, "神霄雷篆", "在诛邪刻入引雷纹，使剑击与缩地斩击能够引下天雷，冲击目标周围并扰乱机械。剑影引雷仍有各自的间隔。", 4, 1, 0, SwordEnchantment),
            N(SwordHealing, "噬血奉主", "诛邪击中敌人后，将剑息引回主人身上，帮助收拢伤口、减轻流血。", 4, 0, 0, SwordWard),
            N(DeathLock, "抱一守命", "遭受致命威胁时，诛邪暂时护住主人的生机。发动后需要很久才能恢复。", 4, 0, 4, SummonZhuxie),
            N(ArrayStorm, "万钧天狱", "手动指定落点，蓄力两秒后掷出雷枪，贯穿沿途并在落点爆发，伤及敌方单位和建筑、扰乱机械。雷枪落地后继续引雷二十秒，冷却十秒。若未展开领域，另耗50点灵力随枪开阵。", 4, 1, 2, ArrayCore),

            N(SwordShadowsIII, "太虚万剑", "以元神维系密集剑影，持续射向敌阵。化神时常随剑影基础伤害为诛邪的55%。", 5, 0, 1, SwordShadowsII),
            N(ChainLightningEnchantment, "万劫雷锋", "剑击额外释放连锁闪电，在附近敌人之间跳跃，并附带电磁脉冲。此效果与落雷分别生效。", 5, 1, 0, LightningEnchantment),
            N(ArmorIgnore, "照见真形", "使诛邪、缩地斩击与剑影越过装甲防护，直击目标。", 5, 0, 5, SummonZhuxie),
            N(ShadowAffixes, "诸天剑契", "使剑影承载所选道途中已经掌握的镇压与引雷效果。剑影的引雷节奏仍与本剑不同。", 5, 0, 0, SwordShadowsI),
            N(SwordRainSpirit, "太虚剑劫", "增强天剑雨虚影连斩的威力，并加快充能。", 5, 0, 3, SwordRainGolden),
            N(SanyuanMiyi, "三垣秘仪斗", "紫府境花费1点灵力参悟，在米莉拉研究页完成2000进度后，可于仙器炼制台炼制。佩戴后获得以下效果：\n\n三垣集结：一机一阵，玉星引路。阵起0.2秒后，将本图可调度的绑定神机传到身旁。消耗4%灵力，冷却30秒。落地后以2.5倍移速冲阵3秒，随后5秒移速提高20%。落地8秒内首次瞄准或近战收招时间缩短75%。\n百工同调：佩戴时，18格内的我方机械族全局工作速度提高15%。包括神机，无需征召，不耗灵力，不叠加。\n同契护道：神机击伤敌人，主人所受敌方伤害降低20%，持续3秒。后续命中仅刷新时间。\n神机同契：绑定神机伤害提高30%，护盾恢复速度提高50%。命中敌人反哺剑罡并充能；不同神机接连命中同敌时额外共鸣。\n三曜归墟：满100能量可指定方向连续扫射三道光束，默认也会自动寻敌释放，将路径敌人推向远端。归墟印持续8秒，神机命中时向6格内同印敌人传递25%伤害。\n百骸归元：神机脱战10秒后，每秒消耗主人2点灵力修复3点普通损伤。不会复活或恢复缺失部件。", 3, 3, 1),
            N(JiuxiaoXianxu, "九霄仙絮", "霄雷道途法宝：金丹境花费1点灵力参悟，在米莉拉研究页完成2000进度后，可于仙器炼制台炼制。次等道途法宝最多同时佩戴两种。佩戴后获得以下效果：\n\n九霄引雷：神霄雷电与雷枪爆发伤害翻倍，强化已掌握的雷法；佩戴本器不会解锁道途或自动落雷。\n仙絮护身：受到的伤害降低50%。每次引下天雷，恢复剑罡上限的0.5%，最低恢复10点。\n雷炁化生：落雷处凝成雷兽，存续30秒，同地图最多20只。雷兽消散时返还对应落雷实际灵力消耗的80%。", 4, 3, 2, ArrayCore),

            N(ShenjiSummon, "灵机启明", "掌握青羽核心的凝成方法，解锁青羽机侍培育与基础装备制造。紫府境可参悟「神机进阶」，升炼更高阶核心。神机平时常速行进。手动与自动作战时，发现28格内可见的敌人便以2.5倍移速冲阵3秒，随后移速提高20%。随行或参战时也能响应主人视野内的敌情。连续5秒未见敌人恢复常速，换目标不会反复冲阵。现役神机与各类核心共用额度，总量未满时才能凝成新核心。", 1, 2, 4),
            N(ShenjiGatling, "连星机括", "解锁连星机括。每轮三发离子弹，落地炸开，适合压制聚在一起的敌人。", 2, 2, 0, ShenjiSummon),
            N(ShenjiRocketJump, "流火神行", "使神机能够远距离跃迁，自主作战时也可用来脱离近敌。", 2, 2, 2, ShenjiSummon),
            N(ShenjiShield, "玉光结盾", "为神机提供偏射护盾。受到攻击时消耗盾能，仍有盾能时可完整承受最后一击；电磁脉冲会使其直接破碎。", 2, 2, 3, ShenjiSummon),
            N(ShenjiPairControl, "神分两仪", "同时操控两台神机。现役神机与各类核心共用两个名额。", 2, 2, 7, ShenjiSummon),
            N(ShenjiDualControl, "神分四象", "同时操控四台神机。现役神机与各类核心共用四个名额。", 3, 2, 7, ShenjiPairControl),
            N(ShenjiAdvancement, "神机进阶", "一枚青羽，重炼灵路，便可承载玄翎。待金丹照彻九宫，再开天将之机。\n\n紫府 · 玄翎灵卫\n在合玉炉将青羽核心升炼为玄翎核心，于米莉安培育器培育玄翎灵卫。\n\n金丹 · 九霄天将\n自动解锁玄翎核心升炼为九霄核心，并可培育九霄天将，无需再次参悟。\n\n升炼消耗前一阶核心。已出阵的神机保留原机体，武器、装甲和操控数量沿各自分支解锁。", 3, 2, 4, ShenjiSummon),
            N(ShenjiGauss, "日轮炼光", "解锁贯日光铳，用日凌晶将光束聚到远处的目标上。", 3, 2, 0, ShenjiGatling),
#if NET10_0_OR_GREATER
            N(ShenjiAccessories, "诸器同参", "开放米莉安通用配件，并解锁九霄天将专属高级芯片。在米莉安配件工作台制作，在配件页的头部槽三选一。踏云御阵可近战凝罡，观星定轨可标记敌群，灵术演算可部署灵兵、破盾重障。", 4, 2, 5, ShenjiSummon),
#else
            N(ShenjiAccessories, "诸器同参", "使神机能够使用米莉安通用配件，并解锁九霄天将使用的灵术演算芯片。", 4, 2, 5, ShenjiSummon),
#endif
            N(ShenjiRecallRepair, "败形归炉", "神机即将被彻底击溃时，将其召回云间子附近并重整机体。发动后需要较长时间恢复。", 4, 2, 6, ShenjiSummon),
            N(ShenjiDarkShield, "太阴天幕", "强化偏射护盾，提升承载能力、降低受击消耗，并使其能够抵御电磁脉冲。", 4, 2, 3, ShenjiShield),
            N(ShenjiLegendaryFirepower, "天工曜世", "解锁九霄神光仪，使神机能够持续输出高阶辉光火力。", 4, 2, 0, ShenjiGauss),
            N(ShenjiRicochetLaser, "流光千折", "使辉光命中后折向附近敌人。每次折射都会减弱。", 4, 2, 1, ShenjiGauss),
            N(ShenjiQuadControl, "念镇九宫", "同时操控九台神机。现役神机与各类核心共用九个名额。", 5, 2, 7, ShenjiDualControl),
            N(ShenjiWyvern, "旧契重明", "循着手记里的旧约，唤来曾陪前代远行的云麒麟。平日协助搬运，战时主动迎敌、保护友军。形态随云间子的境界变化，突破后再次呼唤即可显现新形态。", 3, 2, 8, ShenjiSummon),

        };

        private static YunjianziSkillNode N(string id, string label, string description, int realm, int branch, int lane, params string[] prerequisites)
        {
            return new YunjianziSkillNode(id, label, description, realm, branch, lane, prerequisites);
        }

        public static YunjianziSkillNode Get(string id)
        {
            return All.FirstOrDefault(node => node.Id == id);
        }

        public const string Alchemy = "misc.alchemy";
        // The product defName is also the per-cultivator skill ID. These crafts
        // never enter the colony-wide artifact research unlock list.
        internal const string HeavenSpring = "YJZ_Item_HeavenSpring";
        internal const string VineScale = "YJZ_Item_VineScale";
        internal const string CloudBrocade = "YJZ_Item_CloudBrocade";
        internal static bool IsRobeMaterial(string id) => id is HeavenSpring or VineScale or CloudBrocade;
        public const string ThunderPath = "thunder";
        public static int DaoPathLimit(int realm) { return realm >= 4 ? 2 : 1; }
        public static string DaoPathFor(YunjianziSkillNode node)
        {
            return node != null && node.Branch == 1 ? ThunderPath : node != null && node.Branch == 4 ? "fire" : node?.Branch == 5 ? "holy" : node?.Branch == 6 ? "water" : node?.Branch == 7 ? "wind" : null;
        }
        internal static string DaoName(string path) => path switch
        {
            ThunderPath => "霄雷诀", "fire" => "燧焰诀", "holy" => "明圣诀",
            "water" => "潋滟诀", "wind" => "引巽诀", _ => throw new ArgumentOutOfRangeException(nameof(path))
        };

        public static bool CanSelectDaoPath(IEnumerable<string> selected, string path, int realm)
        {
            var paths = (selected ?? Enumerable.Empty<string>()).Distinct().ToList();
            return path != null && (paths.Contains(path) || paths.Count < DaoPathLimit(realm));
        }

        public static List<string> NormalizeLearnedSkills(IEnumerable<string> learned)
        {
            // Retired utility nodes collapse into the casting foundation.
            // Retained skill IDs continue to work in existing saves.
            string[] retired = { ArrayRecovery, ArrayLightning, ArrayEdgeSlow, MovingArray,
                AllyArrayShield, ArrayBarrier, ArrayEdgeStun, ArrayReflect, ArrayTeleportMastery };
            var result = (learned ?? Enumerable.Empty<string>())
                .Select(id => retired.Contains(id) ? ArrayCore : id)
                .Where(id => Get(id) != null).Distinct().ToList();
            if (result.Any(id => Get(id).Branch == 1) && !result.Contains(ArrayCore))
                result.Insert(0, ArrayCore);
            // Saves predating the foundation-tier node already paid for the higher tiers.
            if ((result.Contains(ShenjiDualControl) || result.Contains(ShenjiQuadControl)) && !result.Contains(ShenjiPairControl))
                result.Add(ShenjiPairControl);
            return result;
        }
    }

    internal sealed class YunjianziSkillNode
    {
        public readonly string Id;
        public readonly string Label;
        public readonly string Description;
        public readonly int Realm;
        public readonly int Branch;
        public readonly int Lane;
        public readonly string[] Prerequisites;

        public YunjianziSkillNode(string id, string label, string description, int realm, int branch, int lane, string[] prerequisites)
        {
            Id = id;
            Label = label;
            Description = description;
            Realm = realm;
            Branch = branch;
            Lane = lane;
            Prerequisites = prerequisites ?? new string[0];
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        private List<string> learnedSkills = new List<string>();
        private bool separateShenjiAdvancement = true;

        private List<string> selectedDaoPaths = new List<string>();
        internal int DaoPathCapacity { get { return YunjianziSkills.DaoPathLimit(Realm); } }
        internal string DaoPathStatus
        {
            get { return "道途 " + (selectedDaoPaths == null ? 0 : selectedDaoPaths.Count) + "/" + DaoPathCapacity +
                " · 金丹前独修一途，丹成可兼修第二途"; }
        }
        private void SelectNodePath(YunjianziSkillNode node)
        {
            knownPaths=-1;
            string path = YunjianziSkills.DaoPathFor(node);
            if (selectedDaoPaths == null) selectedDaoPaths = new List<string>();
            if (path != null && !selectedDaoPaths.Contains(path)) selectedDaoPaths.Add(path);
        }

        public bool HasSkill(string id)
        {
            if (AwaitingInheritance) return false;
            // Former upgrade nodes now scale with the retained ability's realm.
            if (WishGrants(id)) return true;
            if (id == YunjianziSkills.ArrayTeleportMastery)
                return Realm >= 5 && HasLearned(YunjianziSkills.ArrayTeleportShock);
            if (id != YunjianziSkills.SummonZhuxie && YunjianziSkills.Get(id) == null) return false;
            return id == YunjianziSkills.SummonZhuxie ||
                (id != null && !id.StartsWith("yangfu.", StringComparison.Ordinal) &&
                learnedSkills != null && learnedSkills.Contains(id));
        }

        public int LearnedSkillCountAtRealm(int realm)
        {
            if (learnedSkills == null) return 0;
            return learnedSkills.Count(id =>
            {
                YunjianziSkillNode node = YunjianziSkills.Get(id);
                return node != null && node.Id != YunjianziSkills.SummonZhuxie &&
                    node.Branch != 3 && node.Realm == realm;
            });
        }

        internal int SkillCost(YunjianziSkillNode node)
        {
            if (node?.Id == YunjianziSkills.Alchemy) return 0;
            if (node?.Branch == 3) return 1;
            int bought = LearnedSkillCountAtRealm(node.Realm);
            // Each realm has its own purchase counter: first pick is free, then
            // 10%, 20%, 30%... of that realm's energy cap, capped at 200%.
            float fraction = Mathf.Min(bought * .10f, 2f);
            return Mathf.RoundToInt(EnergyCapForRealm(node.Realm) * fraction);
        }

        internal string SkillLockReason(YunjianziSkillNode node)
        {
            if (node == null) return "无效技能。";
            if (HasLearned(node.Id)) return "已掌握。";
            if (!HasOpenedBoundScroll) return "需要先研读《问道录》。";
            if (Realm < node.Realm) return "需要达到" + RealmName(node.Realm) + "境。";
            string path = YunjianziSkills.DaoPathFor(node);
            if (path != null && !YunjianziSkills.CanSelectDaoPath(selectedDaoPaths, path, Realm))
                return Realm < 4 ? "道途名额已满，金丹境可兼修第二条道途。" : "最多只能参修两条道途。";
            for (int i = 0; i < node.Prerequisites.Length; i++)
            {
                if (!HasLearned(node.Prerequisites[i]))
                {
                    YunjianziSkillNode prerequisite = YunjianziSkills.Get(node.Prerequisites[i]);
                    return "前置未解锁：" + (prerequisite == null ? "诛邪剑契" : prerequisite.Label) + "。";
                }
            }
            int cost = SkillCost(node);
            if (Energy + .001f < cost) return "当前灵力不足，需要" + cost + "点。";
            return null;
        }

        internal void RequestSkill(YunjianziSkillNode node, bool debug)
        {
            void Learn()
            {
                if (debug) DebugForceLearnSkill(node);
                else TryLearnSkill(node);
            }

            string path = YunjianziSkills.DaoPathFor(node);
            int chosen = selectedDaoPaths?.Count ?? 0;
            if (path == null || selectedDaoPaths?.Contains(path) == true || chosen >= DaoPathCapacity ||
                (!debug && SkillLockReason(node) != null))
            {
                Learn();
                return;
            }

            string name = YunjianziSkills.DaoName(path);
            string glimpse = path switch
            {
                YunjianziSkills.ThunderPath => "我把雷阵图翻过来，阵眼上画着一双脚印。原来阵眼就是我。",
                "fire" => "我翻快了几页，书角的小火星竟连成了一圈。",
                "holy" => "图里明明是神机在挥剑。沿着剑光往回看，源头却在施术者的掌心。",
                "water" => "我照着图走了一步，脚下的涟漪一直荡到岸边。",
                "wind" => "把两张剑谱叠起来看，我才看清剑锋怎么借风转弯。",
                _ => ""
            };
            string omen = chosen == 0
                ? (Realm < 4 ? "金丹前只能选一条道途。结丹后可兼修第二条。"
                    : "已结金丹。选定这一途后，还能再选一途。")
                : $"已修「{YunjianziSkills.DaoName(selectedDaoPaths[0])}」。再选一途，两席就满了。";
            string question = chosen == 0 ? $"从「{name}」开始学吗？" : $"兼修「{name}」吗？";
            if (glimpse.Length > 0) omen = glimpse + "\n\n【择道】" + omen;
            var dialog = Dialog_MessageBox.CreateConfirmation(omen + "\n\n" + question, Learn,
                title: chosen == 0 ? "初择道途" : "金丹问道");
            dialog.buttonAText = chosen == 0 ? "踏上此途" : "兼修此途";
            dialog.buttonBText = "再翻几页";
            Find.WindowStack.Add(dialog);
        }

        internal void TryLearnSkill(YunjianziSkillNode node)
        {
            string reason = SkillLockReason(node);
            if (reason != null)
            {
                if (reason != "已掌握。") Messages.Message(reason, Pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            int cost = SkillCost(node);
            if (cost > 0 && !TrySpend(cost)) return;
            if (learnedSkills == null) learnedSkills = new List<string>();
            learnedSkills.Add(node.Id);
            SelectNodePath(node);
            YunjianziArtifactResearch.UnlockLearned(learnedSkills);
            if (node.Id == YunjianziSkills.SwordWard) Shield = ShieldMax;
            if (node.Id == YunjianziSkills.ShenjiShield || node.Id == YunjianziSkills.ShenjiDarkShield)
                RefreshBoundShenjiShields();
            string note = node.Id switch
            {
                YunjianziSkills.ArrayCore => "我走到哪儿，阵眼就跟到哪儿。",
                YunjianziSkills.EmberBody => "难怪书角有一块焦痕。",
                YunjianziSkills.Prayer => "我一静下心，剑罡就慢慢聚起来了。",
                YunjianziSkills.Tread => "收起翅膀，水面也托得住我。",
                YunjianziSkills.WindSign => "剑收回来了，风还沿着剑路走。",
                YunjianziSkills.Boat => "原来我的水纹也能托住别人。",
                YunjianziSkills.ShenjiWyvern => "旧约旁画着一只小麒麟。她喜欢让人挠角根。",
                YunjianziSkills.BlinkStrike => "照这一步走，竟能直接绕到对手身后。",
                YunjianziSkills.ShenjiAdvancement => Realm >= 4 ? "玄翎与九霄的灵路都已通明，可往合玉炉升炼核心。" : "玄翎灵路已通。待结金丹，九霄自开。",
                YunjianziSkills.ShenjiSummon => "我认得这枚米莉安的职阶许可。多出来的几笔，是前代添的。",
                YunjianziSkills.WindSleeve => "借这阵风，我的剑就能替人挡一刀。",
                YunjianziSkills.CloudSwordArray => "剑匣的图我看懂了。前代竟还画了怎么用飞剑扫地。",
                _ => ""
            };
            RememberMoment("我刚悟了「" + node.Label + "」。");
            Messages.Message($"悟得「{node.Label}」。{note}", Pawn, MessageTypeDefOf.PositiveEvent, false);
        }

        internal bool HasLearned(string id) => id == YunjianziSkills.SummonZhuxie || learnedSkills?.Contains(id) == true;

        private bool DebugSkillMode { get { return Prefs.DevMode && DebugSettings.godMode; } }

        private void DebugOpenBoundScroll()
        {
            if (!DebugSkillMode) return;
            boundScrollConsumed = true;
            AcceptInheritance();
            boundScrollCreated = true;
            cultivatedEnergyMax = Mathf.Max(cultivatedEnergyMax, 10f);
            Energy = EnergyMax;
            Messages.Message("DEV：已直接研读《问道录》。", Pawn, MessageTypeDefOf.PositiveEvent, false);
        }

        private void DebugAdvanceRealm()
        {
            if (!DebugSkillMode || Realm >= 5 || RealmHediff == null) return;
            RealmHediff.Severity = Mathf.Clamp(Realm + 1, 1, 5);
            DebugFillCultivation();
            Messages.Message("DEV：境界已提升至" + RealmLabel + "。", Pawn, MessageTypeDefOf.PositiveEvent, false);
        }

        private void DebugFillCultivation()
        {
            if (!DebugSkillMode) return;
            if (!HasOpenedBoundScroll) DebugOpenBoundScroll();
            cultivatedEnergyMax = RealmEnergyCap;
            Energy = EnergyMax;
            Shield = ShieldMax;
            Messages.Message("DEV：灵力、修为上限与剑罡已补满。", Pawn, MessageTypeDefOf.PositiveEvent, false);
        }

        private void DebugUnlockThroughCurrentRealm()
        {
            if (!DebugSkillMode) return;
            if (!HasOpenedBoundScroll) DebugOpenBoundScroll();
            if (learnedSkills == null) learnedSkills = new List<string>();
            foreach (YunjianziSkillNode node in YunjianziSkills.All.Where(n => n.Id != YunjianziSkills.SummonZhuxie && n.Realm <= Realm))
            {
                if (!learnedSkills.Contains(node.Id)) learnedSkills.Add(node.Id);
                SelectNodePath(node);
            }
            YunjianziArtifactResearch.UnlockLearned(learnedSkills);
            Shield = ShieldMax;
            Messages.Message("DEV：已解锁" + RealmLabel + "及之前的全部技能。", Pawn, MessageTypeDefOf.PositiveEvent, false);
        }

        internal void DebugForceLearnSkill(YunjianziSkillNode node)
        {
            if (!DebugSkillMode || node == null || node.Id == YunjianziSkills.SummonZhuxie || HasSkill(node.Id)) return;
            if (learnedSkills == null) learnedSkills = new List<string>();
            learnedSkills.Add(node.Id);
            SelectNodePath(node);
            YunjianziArtifactResearch.UnlockLearned(learnedSkills);
            if (node.Id == YunjianziSkills.SwordWard) Shield = ShieldMax;
            if (node.Id == YunjianziSkills.ShenjiShield || node.Id == YunjianziSkills.ShenjiDarkShield)
                RefreshBoundShenjiShields();
            Messages.Message("DEV：强制解锁「" + node.Label + "」。", Pawn, MessageTypeDefOf.PositiveEvent, false);
        }

        internal void DebugForgetSkill(YunjianziSkillNode node)
        {
            if (!DebugSkillMode || node == null || node.Id == YunjianziSkills.SummonZhuxie || learnedSkills == null) return;
            if (!learnedSkills.Remove(node.Id)) return;
            string path = YunjianziSkills.DaoPathFor(node);
            if (path != null && !learnedSkills.Any(id => YunjianziSkills.DaoPathFor(YunjianziSkills.Get(id)) == path))
                selectedDaoPaths.Remove(path);
            SyncInsights();
            if (node.Id == YunjianziSkills.SwordWard) Shield = shield;
            Messages.Message("DEV：已移除「" + node.Label + "」。", Pawn, MessageTypeDefOf.NeutralEvent, false);
        }

        private void DebugResetSkills()
        {
            if (!DebugSkillMode) return;
            if (learnedSkills == null) learnedSkills = new List<string>();
            else learnedSkills.Clear();
            selectedDaoPaths = new List<string>();
            SyncInsights(true);
            autoBlink = false;
            Shield = shield;
            ClearFollowUps();
            CloseThunderDomain();
            Messages.Message("DEV：问道录已重置，仅保留先天诛邪剑契。", Pawn, MessageTypeDefOf.NeutralEvent, false);
        }

        internal static float EnergyCapForRealm(int realm)
        {
            // Keep skill costs tied to the same authoritative caps used by
            // cultivation and breakthrough progression.
            return EnergyCaps[Mathf.Clamp(realm, 0, EnergyCaps.Length - 1)];
        }

        internal static string RealmName(int realm)
        {
            return new[] { "未入道", "练气", "筑基", "紫府", "金丹", "化神" }[Mathf.Clamp(realm, 0, 5)];
        }

        private void ExposeSkillTreeData()
        {
            Scribe_Collections.Look(ref learnedSkills, "yjz_learnedSkills", LookMode.Value);
            Scribe_Values.Look(ref daoReset,"insightReset");
            Scribe_Values.Look(ref separateShenjiAdvancement, "yjz_separateShenjiAdvancement");
            Scribe_Collections.Look(ref selectedDaoPaths, "yjz_selectedDaoPaths", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                selectedDaoPaths = (selectedDaoPaths ?? new List<string>())
                    .Where(path => path == YunjianziSkills.ThunderPath || path == "fire" || path == "holy" || path == "water" || path == "wind").Distinct().ToList();
                learnedSkills = YunjianziSkills.NormalizeLearnedSkills(learnedSkills);
                // Older saves bought core upgrades through the firepower branch.
                // Mark this conversion even for pawns who had not reached it yet.
                if (!separateShenjiAdvancement)
                {
                    if ((HasLearned(YunjianziSkills.ShenjiGauss) || HasLearned(YunjianziSkills.ShenjiLegendaryFirepower)) &&
                        !HasLearned(YunjianziSkills.ShenjiAdvancement))
                        learnedSkills.Add(YunjianziSkills.ShenjiAdvancement);
                    separateShenjiAdvancement = true;
                }
                foreach (string id in learnedSkills) SelectNodePath(YunjianziSkills.Get(id));
                YunjianziArtifactResearch.UnlockLearned(learnedSkills);
            }
        }

    }

    [StaticConstructorOnStartup]
    public sealed class Window_YunjianziCultivationTree : Window
    {
        private static readonly string Heading = string.Join(" ", YunjianziSkills.BookTitle.ToCharArray());
        private static readonly Color Panel = new Color(.025f, .075f, .09f, .99f);
        private static readonly Color JadeDark = new Color(.055f, .16f, .17f, .98f);
        private static readonly Color JadeLine = new Color(.50f, .78f, .76f, .82f);
        private static readonly Color Ivory = new Color(.88f, .91f, .82f, 1f);
        private static readonly Color LineLearned = new Color(.53f,.84f,.79f,.96f);
        private static readonly Color LineLocked = new Color(.63f,.71f,.71f,.66f);
        private static readonly Color Gold = new Color(.93f, .76f, .35f, 1f);
        private static readonly Color Mist = new Color(.64f, .82f, .82f, 1f);
        private readonly CompYunjianziCultivation comp;
        private readonly Dictionary<string, Rect> nodeRects = new Dictionary<string, Rect>();
        private int selectedBranch;

        private static readonly string[] BranchTitles = { "主线 · 御剑诀", "道途 · " + YunjianziSkills.DaoName("thunder"), "主线 · 神机诀", "杂艺 · 丹器", "道途 · " + YunjianziSkills.DaoName("fire"), "道途 · " + YunjianziSkills.DaoName("holy"), "道途 · " + YunjianziSkills.DaoName("water"), "道途 · " + YunjianziSkills.DaoName("wind") };
        private static readonly string[] BranchIntroductions =
        {
            "我在剑谱的空白处补了对翅膀。照着一试，转身果然顺了。",
            "霄雷诀 · 以剑引雷，循雷移形。练气可展开随身领域，化神时震雷进阶。",
            "青羽机侍起于练气。紫府参悟「神机进阶」，可培育玄翎灵卫，金丹再启九霄天将。核心在合玉炉升炼，机体在米莉安培育器中成形。",
            "筑基悟炉法。紫府可分别参悟机簧、藤甲片与织锦，各耗1点灵力，悟后即可亲制。\n剑匣与秘仪斗为主线法宝。金丹可依道途参悟法宝，至多佩戴两件道途法宝。每件法宝另需完成2000进度的研究。",
            "燧焰诀 · 把星火攒在身边，一齐放出去。余焰烧尽时，剑罡回到身上。",
            "明圣诀 · 静心祝祷能养回剑罡。击倒伤过友方的敌人，还能为友方疗伤。", "潋滟诀 · 踏浪而行。涟漪能护住沿途的友方，也能推开近敌。", "引巽诀 · 以剑留下风信，指引友方合击同一目标。"
        };
        private static readonly string[] BranchRootIds =
        {
            YunjianziSkills.SummonZhuxie,
            YunjianziSkills.ArrayCore,
            YunjianziSkills.ShenjiSummon,
            string.Empty, YunjianziSkills.EmberBody, YunjianziSkills.Prayer, YunjianziSkills.Tread, YunjianziSkills.WindSign
        };
        private static readonly string[][] BranchLaneLabels =
        {
            new[] { "剑契", "分光", "神行", "剑劫", "守命", "真形" },
            new[] { "雷炁附剑", "移形震雷", "雷枪施法" },
            new[] { "主火力", "折射", "机动", "护盾", "机体进阶", "同参", "归炉", "御机", "瑞兽真形" },
            new[] { "丹炉／剑匣", "秘仪", "机簧／仙絮", "藤甲／葫芦", "织锦／璎珞", "玉佩", "风铎" },
            new[] { "火法", "炼身" }, new[] { "祝祷", "礼赞" }, new[] { "踏浪", "同舟" }, new[] { "剑引", "同风" }
        };

        public Window_YunjianziCultivationTree(CompYunjianziCultivation cultivation)
        {
            comp = cultivation;
            doCloseX = false;
            doWindowBackground = false;
            closeOnClickedOutside = false;
            absorbInputAroundWindow = true;
            forcePause = true;
        }

        public override Vector2 InitialSize => new Vector2(Mathf.Min(1480f,UI.screenWidth-24f),Mathf.Min(820f,UI.screenHeight-24f));
        private Vector2 treeScroll;

        public override void DoWindowContents(Rect inRect)
        {
            // Keep the nine-lane branch legible even at high UI scales.
            bool scroll=inRect.width<1110f || inRect.height<660f;
            if(!scroll){DrawBook(inRect);return;}
            Rect canvas=new Rect(0,0,Mathf.Max(1110f,inRect.width-18f),Mathf.Max(660f,inRect.height-18f));
            Widgets.BeginScrollView(inRect,ref treeScroll,canvas);
            try{DrawBook(canvas);}
            finally{Widgets.EndScrollView();}
        }

        private void DrawBook(Rect inRect)
        {
            Widgets.DrawBoxSolid(inRect, Panel);
            CloudBookFrame.Landscape(inRect,.28f);
            CloudBookFrame.Frame(inRect.ContractedBy(1),BookInk.Brass,19,.42f);
            var header=new Rect(9,6,inRect.width-18,55);
            Widgets.DrawBoxSolid(header,BookInk.Fade(BookInk.Dark,.80f));
            BookInk.Rule(new Rect(10,61,inRect.width-20,1),BookInk.Fade(BookInk.Brass,.62f));
            BookInk.Glyph(new Rect(27,11,43,43),15);
            Text.Anchor=TextAnchor.MiddleLeft;
            Text.Font=GameFont.Medium;
            GUI.color=BookInk.Paper;
            Widgets.Label(new Rect(83,8,200,46),Heading);
            Text.Font=GameFont.Small;
            GUI.color=Color.white;
            DrawHeaderRealms(new Rect(416,15,251,33));
            Rect gauge=new Rect(719f,17f,Mathf.Min(306f,inRect.width-760f),22f);
            Text.Anchor=TextAnchor.MiddleCenter;
            GUI.color=BookInk.Paper;
            Widgets.Label(gauge,$"灵力    {comp.Energy:0.#}  /  {comp.EnergyMax:0.#}");
            if(Mouse.IsOver(gauge)) TooltipHandler.TipRegion(gauge,comp.PracticeTip()+comp.ZuowangTip);
            var nextStep=new Rect(267,17,145,25);
            string goal=!comp.HasOpenedBoundScroll ? "研读问道录" : comp.CanBreakthrough ?
                "可闭关突破" : comp.Missing<=.001f ? "化神圆满" : $"距圆满 {comp.Missing:0.#}";
            Widgets.Label(nextStep,goal);
            if(Mouse.IsOver(nextStep)) TooltipHandler.TipRegion(nextStep,comp.PracticeTip());
            Text.Anchor=TextAnchor.UpperLeft;
            GUI.color=Color.white;
            CloudBookFrame.Progress(new Rect(gauge.x,gauge.yMax+4,gauge.width,3),comp.Energy/Mathf.Max(1,comp.EnergyMax),BookInk.Green);
            if (Prefs.DevMode && DebugSettings.godMode)
            {
                GUI.color = new Color(1f, .72f, .30f);
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(1062f, 22f, inRect.width-1080f, 20f), inRect.width>=1290f?"GOD MODE　左键解锁 · 右键遗忘":"DEV");
                GUI.color = Color.white;
            }

            DrawTechniqueTabs(new Rect(18f, 66f, inRect.width - 36f, 38f));
            Rect future = new Rect(18f, inRect.height-43f, inRect.width-36f,30f);
            DrawTechniquePanel(new Rect(18f,112f,inRect.width-36f,future.y-121f),selectedBranch);
            Widgets.DrawBoxSolid(future, new Color(.035f, .105f, .115f, .92f));
            DrawLegendChip(new Rect(future.x + 410f, future.y + 6f, 116f, 18f), BookInk.Green, "◆ 已掌握");
            DrawLegendChip(new Rect(future.x + 536f, future.y + 6f, 116f, 18f), BookInk.Brass, "◇ 可参悟");
            DrawLegendChip(new Rect(future.x + 662f, future.y + 6f, 116f, 18f), BookInk.Mist, "· 未解锁");
            GUI.color = Mist;
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(future.x + 22f, future.y + 7f, 360f, 18f), comp.NextLesson.Truncate(350f));
            GUI.color = Color.white;
            var close = new Rect(future.xMax-104f,future.y,104f,future.height);
            Widgets.DrawBoxSolid(close,Mouse.IsOver(close) ? JadeDark : Panel);
            GUI.color = JadeLine;
            Widgets.DrawBox(close);
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = Ivory;
            Widgets.Label(close,"关闭");
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            if(Widgets.ButtonInvisible(close))Close();
        }

        private void DrawHeaderRealms(Rect rect)
        {
            BookInk.RealmRow(rect,comp.Realm,BookInk.Brass,compact:false);
            TooltipHandler.TipRegion(rect, comp.RealmTip(inBook:true));
        }

        private static void DrawLegendChip(Rect rect, Color color, string label)
        {
            GUI.color = color;
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.Font = GameFont.Tiny;
            Widgets.Label(rect, label);
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
        }

        private void DrawTechniqueTabs(Rect tabsRect)
        {
            float gap = 8f;
            float width = (tabsRect.width - gap * (BranchTitles.Length - 1)) / BranchTitles.Length;
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.Font = GameFont.Small;
            int[] branchOrder = { 0, 2, 1, 4, 5, 6, 7, 3 };
            for (int tabIndex = 0; tabIndex < branchOrder.Length; tabIndex++)
            {
                int branch = branchOrder[tabIndex];
                Rect tab = new Rect(tabsRect.x + tabIndex * (width + gap), tabsRect.y, width, tabsRect.height);
                bool selected = branch == selectedBranch;
                bool hover=Mouse.IsOver(tab);
                BookInk.SelectLine(tab,BookInk.Brass,selected,hover);
                var icon=new Rect(tab.center.x-48f,tab.y+5f,28f,28f);
                BookInk.Glyph(icon,BranchGlyph(branch),selected||hover?1f:.77f);
                GUI.color=selected?BookInk.Brass:hover?BookInk.Paper:BookInk.Mist;
                string title=BranchTitles[branch];
                string name=branch==3?"丹器":title.Substring(title.IndexOf('·')+1).Trim();
                Widgets.Label(new Rect(tab.center.x-16,tab.y,66,tab.height),name);
                GUI.color=Color.white;
                bool path=branch==1||branch>=4;
                bool studied=path&&comp.HasLearned(BranchRootIds[branch]);
                if(studied)CloudBookFrame.Gem(new Vector2(tab.center.x+51,tab.center.y),3,BookInk.Green);
                TooltipHandler.TipRegion(tab,title+(path?(studied?"（已选）":"（未选）"):""));
                if (Widgets.ButtonInvisible(tab)) selectedBranch = branch;
            }
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private void DrawTechniquePanel(Rect panel, int branch)
        {
            var backdrop = new Color(.015f, .062f, .08f, .98f);
            Widgets.DrawBoxSolid(panel, backdrop);
            // Leave the cloud gate just below the horizontal line from the root.
            float top = branch == 0 ? 114f : 52f;
            var landscape = new Rect(panel.x+1,panel.y+top,panel.width-2,panel.height-top-1);
            CloudBookFrame.Scene(landscape,branch,branch == 0 ? .68f : .51f,skillTree:true);
            if (branch == 0)
                BookInk.Shade(new Rect(landscape.x,landscape.y,landscape.width,44f),backdrop);
            Widgets.DrawBoxSolid(new Rect(panel.x+1,panel.y+53,panel.width-2,27),new Color(.014f,.046f,.061f,.73f));
            CloudBookFrame.Frame(panel,Gold,13,.25f);
            GUI.color = new Color(.36f, .62f, .62f, .72f);
            Widgets.DrawBox(panel, 1);
            GUI.color = Color.white;
            Rect intro = new Rect(panel.x + 14f, panel.y + 8f, panel.width - 28f, 43f);
            Widgets.DrawBoxSolid(intro, new Color(.055f, .15f, .16f, .88f));
            Widgets.DrawBoxSolid(new Rect(intro.x, intro.y, 4f, intro.height), Gold);
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = new Color(.66f, .83f, .84f);
            Widgets.Label(new Rect(intro.x + 18f, intro.y + 2f, intro.width - 36f, intro.height - 4f), BranchIntroductions[branch] + ((branch == 1 || branch >= 4) ? "\n" + comp.DaoPathStatus : ""));
            GUI.color = Color.white;

            CacheNodeRects(panel, branch);
            DrawRealmBands(panel, branch);
            DrawPrerequisiteLines(branch);
            if (branch == 2) DrawShenjiTier(panel);
            DrawBranchNodes(branch);
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
        }

        // Both band art and interactive nodes use the same row geometry.
        private static float RowTop(Rect panel,int realm)
        {
            float start=Mathf.Clamp(panel.height-400f,154f,174f);
            float spacing=Mathf.Min(88f,(panel.height-start-68f)/4f);
            return panel.y+start+(realm-1)*spacing;
        }

        private void DrawRealmBands(Rect panel, int branch)
        {
            string[] lanes = BranchLaneLabels[branch];
            float contentX = panel.x + 86f;
            float contentWidth = panel.width - 108f;
            float laneStep = contentWidth / lanes.Length;

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = new Color(.54f, .76f, .78f);
            for (int lane = 0; lane < lanes.Length; lane++)
                Widgets.Label(new Rect(contentX + lane * laneStep, panel.y + 56f, laneStep, 22f), lanes[lane]);
            GUI.color = Color.white;

            for (int realm = 1; realm <= 5; realm++)
            {
                float y = RowTop(panel,realm);
                Color band = realm % 2 == 0
                    ? new Color(.024f,.088f,.099f,.26f)
                    : new Color(.018f,.069f,.084f,.13f);
                Rect realmBand = new Rect(panel.x + 8f, y - 8f, panel.width - 16f, 68f);
                if (realm == comp.Realm) band = new Color(.04f, .23f, .20f, .38f);
                Widgets.DrawBoxSolid(realmBand, band);
                Widgets.DrawBoxSolid(new Rect(realmBand.x,realmBand.y,65f,realmBand.height),new Color(.012f,.043f,.054f,.80f));
                Widgets.DrawBoxSolid(new Rect(realmBand.x, realmBand.y, realm == comp.Realm ? 5f : 2f, realmBand.height),
                    realm == comp.Realm ? Gold : new Color(.24f, .48f, .48f, .55f));
                var label = new Rect(realmBand.x,y+29f,65f,24f);
                BookInk.RealmIcon(realm,comp.Realm,new Vector2(label.center.x,y+15.5f),realm==comp.Realm?27f:23f,Gold);
                GUI.color = realm == comp.Realm ? Gold : realm < comp.Realm ? Ivory : new Color(.42f, .46f, .47f);
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(label, CompYunjianziCultivation.RealmName(realm));
                GUI.color = new Color(.35f,.65f,.64f,.25f);
                Widgets.DrawLineHorizontal(contentX, y + 59f, contentWidth);
                GUI.color = Color.white;
            }
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private void CacheNodeRects(Rect panel, int branch)
        {
            nodeRects.Clear();
            string rootId = BranchRootIds[branch];
            nodeRects[rootId] = new Rect(panel.center.x - 86f, panel.y + 88f, 172f, 52f);

            string[] lanes = BranchLaneLabels[branch];
            float contentX = panel.x + 86f;
            float contentWidth = panel.width - 108f;
            float laneStep = contentWidth / lanes.Length;
            float nodeWidth = Mathf.Min(148f, laneStep - 14f);
            List<YunjianziSkillNode> nodes = YunjianziSkills.All
                .Where(n => n.Branch == branch && n.Id != rootId).ToList();
            for (int i = 0; i < nodes.Count; i++)
            {
                YunjianziSkillNode node = nodes[i];
                int lane = Mathf.Clamp(node.Lane, 0, lanes.Length - 1);
                float centerX = contentX + laneStep * (lane + .5f);
                float y = RowTop(panel,node.Realm);
                nodeRects[node.Id] = new Rect(centerX - nodeWidth * .5f, y, nodeWidth, 52f);
            }
        }

        private void DrawPrerequisiteLines(int branch)
        {
            string rootId = BranchRootIds[branch];
            foreach (YunjianziSkillNode node in YunjianziSkills.All.Where(n => n.Branch == branch))
            {
                Rect child;
                if (!nodeRects.TryGetValue(node.Id, out child)) continue;
                for (int i = 0; i < node.Prerequisites.Length; i++)
                {
                    Rect parent;
                    if (!nodeRects.TryGetValue(node.Prerequisites[i], out parent)) continue;
                    bool lit = comp.HasSkill(node.Prerequisites[i]) && (comp.HasLearned(node.Id) || comp.SkillLockReason(node) == null);
                    DrawConnector(parent, child, lit ? LineLearned : LineLocked, node.Prerequisites[i] == rootId);
                }
            }
        }

        private static void BranchLine(Vector2 a, Vector2 b, Color color,float width)
        {
            Widgets.DrawLine(a,b,new Color(.005f,.024f,.034f,.56f),width+1.25f);
            Widgets.DrawLine(a,b,color,width*.78f);
        }

        private static void DrawConnector(Rect parent, Rect child, Color color, bool fromRoot)
        {
            Vector2 start = new Vector2(parent.center.x, parent.yMax);
            Vector2 end = new Vector2(child.center.x, child.y);
            if (Mathf.Abs(parent.center.y - child.center.y) < 1f)
            {
                Vector2 sideStart = parent.center.x < child.center.x
                    ? new Vector2(parent.xMax, parent.center.y)
                    : new Vector2(parent.x, parent.center.y);
                Vector2 sideEnd = parent.center.x < child.center.x
                    ? new Vector2(child.x, child.center.y)
                    : new Vector2(child.xMax, child.center.y);
                BranchLine(sideStart, sideEnd, color, 2f);
                return;
            }
            if (fromRoot)
            {
                float busY = parent.yMax + 9f;
                BranchLine(start, new Vector2(start.x, busY), color, 2f);
                BranchLine(new Vector2(start.x, busY), new Vector2(end.x, busY), color, 2f);
                BranchLine(new Vector2(end.x, busY), end, color, 2f);
            }
            else if (Mathf.Abs(start.x - end.x) < 1f)
            {
                BranchLine(start, end, color, 2f);
            }
            else
            {
                // Only genuine cross-specialisation prerequisites use a
                // diagonal; the wide single-technique page keeps these rare.
                BranchLine(start, end, color, 2f);
            }
        }

        private static int BranchGlyph(int i)=>i switch{0=>0,1=>2,2=>3,3=>11,4=>4,5=>5,6=>6,_=>7};

        // Reuse the inventory icon, including the mod's uiIconPath overrides.
        internal static ThingDef CraftProduct(YunjianziSkillNode node)
        {
            if (node.Branch != 3) return null;
            string defName = node.Id switch
            {
                YunjianziSkills.CloudSwordArray => "YJZ_Apparel_CloudSwordArray",
                YunjianziSkills.SanyuanMiyi => "YJZ_Apparel_SanyuanMiyi",
                YunjianziSkills.JiuxiaoXianxu => "YJZ_Apparel_JiuxiaoXianxu",
                YunjianziSkills.FireGourd => "YJZ_Apparel_FireGourd",
                YunjianziSkills.Necklace => "YJZ_Apparel_WishNecklace",
                YunjianziSkills.Jade => "YJZ_Apparel_WaterJade",
                YunjianziSkills.WindBell => "YJZ_Apparel_WindBell",
                YunjianziSkills.Alchemy => "YJZ_AlchemyFurnace",
                _ => YunjianziSkills.IsRobeMaterial(node.Id) ? node.Id : null
            };
            return defName == null ? null : DefDatabase<ThingDef>.GetNamedSilentFail(defName);
        }

        private static int SkillGlyph(YunjianziSkillNode n) => n.Id switch
        {
            YunjianziSkills.SwordWard or YunjianziSkills.WindSleeve or YunjianziSkills.Boat or
                YunjianziSkills.Guard or YunjianziSkills.HeatWard or YunjianziSkills.ShenjiShield or
                YunjianziSkills.AllyArrayShield or YunjianziSkills.ShenjiDarkShield => 1,
            YunjianziSkills.BlinkStrike or YunjianziSkills.ArrayTeleport or YunjianziSkills.EastWind or
                YunjianziSkills.ShenjiRocketJump or YunjianziSkills.Tread => 7,
            YunjianziSkills.SwordRain or YunjianziSkills.SwordRainGolden or YunjianziSkills.SwordRainSpirit or
                YunjianziSkills.MeteorRain or YunjianziSkills.Wish or YunjianziSkills.ShenjiQuadControl => 14,
            YunjianziSkills.SwordHealing or YunjianziSkills.FlameRenewal or YunjianziSkills.Jade or
                YunjianziSkills.EscortTide or YunjianziSkills.Reward => 13,
            YunjianziSkills.FireGourd or YunjianziSkills.ShenjiRecallRepair => 8,
            YunjianziSkills.SwordShadowsII or YunjianziSkills.ShenjiWyvern or YunjianziSkills.ShenjiSummon or
                YunjianziSkills.WindChorus or YunjianziSkills.ScarletMantle => 9,
            YunjianziSkills.ArmorIgnore or YunjianziSkills.ClearCover or YunjianziSkills.TraceWound or
                YunjianziSkills.ShenjiPairControl or YunjianziSkills.ShenjiDualControl or YunjianziSkills.DeathLock or YunjianziSkills.Resonance => 12,
            YunjianziSkills.ShenjiGauss or YunjianziSkills.LightningEnchantment or
                YunjianziSkills.ChainLightningEnchantment or YunjianziSkills.ShenjiRicochetLaser => 2,
            YunjianziSkills.Bless or YunjianziSkills.CloudSwordArray or YunjianziSkills.WindOrder => 0,
            YunjianziSkills.Recoil or YunjianziSkills.HighTide => 6,
            YunjianziSkills.ShenjiLegendaryFirepower or YunjianziSkills.FlameEcho => 4,
            YunjianziSkills.Necklace or YunjianziSkills.JiuxiaoXianxu => 5,
            YunjianziSkills.ShenjiAccessories or YunjianziSkills.ShadowAffixes => 15,
            _=>BranchGlyph(n.Branch)
        };

        // The second tier follows the same skill. It has no cost or click target.
        private void DrawShenjiTier(Rect panel)
        {
            Rect parent = nodeRects[YunjianziSkills.ShenjiAdvancement];
            Rect rect = new Rect(parent.x, RowTop(panel, 4), parent.width, parent.height);
            bool studied = comp.HasSkill(YunjianziSkills.ShenjiAdvancement);
            bool active = studied && comp.Realm >= 4;
            DrawConnector(parent, rect, active ? LineLearned : LineLocked, false);
            string state = active ? "九霄核心已启" : studied ? "金丹自动解锁" : "需神机进阶";
            DrawSkillTile(rect, "九霄天将", state, DefDatabase<ThingDef>.GetNamedSilentFail("YJZ_ShenjiCore_Tianjiang")?.uiIcon,
                12, active, false);
            TooltipHandler.TipRegion(rect, "神机进阶 · 九霄天将（金丹）\n已参悟「神机进阶」者，金丹境自动获此法，不再消耗灵力或参悟次数。\n\n合玉炉 · 玄翎核心升炼为九霄核心\n米莉安培育器 · 九霄核心培育九霄天将");
        }

        private void DrawNode(Rect rect,YunjianziSkillNode n,bool learned,bool available,int cost)
        {
            string state=learned?"已悟":available?(cost==0?"可参悟":cost+" 灵力"):"未解锁";
            if(learned && n.Id is YunjianziSkills.Recoil or YunjianziSkills.EscortTide or YunjianziSkills.Ocean)
                state=comp.WaterAutoState(n.Id);
            var item = CraftProduct(n)?.uiIcon;
            if (n.Id == YunjianziSkills.ShenjiAdvancement)
            {
                item = DefDatabase<ThingDef>.GetNamedSilentFail("YJZ_ShenjiCore_Lingwei")?.uiIcon;
                if (learned) state = "玄翎灵卫";
                else if (!available) state = "玄翎未启";
            }
            DrawSkillTile(rect,n.Label,state,item,SkillGlyph(n),learned,available);
        }

        private static void DrawSkillTile(Rect rect, string label, string state, Texture2D item, int glyph, bool learned, bool available)
        {
            bool hover=Mouse.IsOver(rect);
            Color tone=learned?BookInk.Green:available?BookInk.Brass:BookInk.Mist;
            if(available&&!learned)
            {
                float alpha=.095f+.024f*Mathf.Sin(Time.realtimeSinceStartup*2.25f);
                BookInk.Light(rect.ExpandedBy(14),BookInk.Fade(tone,alpha));
            }
            var body=learned?new Color(.042f,.178f,.185f):available?new Color(.166f,.139f,.106f):new Color(.045f,.079f,.105f);
            if(hover)body=Color.Lerp(body,tone,.12f);
            BookInk.Tablet(rect,body,BookInk.Fade(tone,hover?1f:learned||available?.78f:.35f));
            Text.Font=GameFont.Tiny;
            int position=rect.width>=138?41:32;
            if(Mathf.Max(Text.CalcSize(label).x,Text.CalcSize(state).x)>rect.width-position-13)position=0;
            if(position>0)
            {
                var icon=new Rect(rect.x+6,rect.center.y-position*.5f,position,position);
                float strength = learned || available || hover ? 1f : item != null ? .82f : .58f;
                BookInk.IconSeal(icon,glyph,tone,strength,item);
            }
            float x=rect.x+position+7f,w=rect.width-position-13f;
            Text.Anchor=TextAnchor.MiddleCenter;
            Text.Font=GameFont.Small;
            if(Text.CalcSize(label).x>w)Text.Font=GameFont.Tiny;
            GUI.color=learned||available||hover?BookInk.Paper:new Color(.72f,.76f,.77f);
            Widgets.Label(new Rect(x,rect.y+4,w,23),label);
            Text.Font=GameFont.Tiny;GUI.color=tone;
            Widgets.Label(new Rect(x,rect.y+27,w,20),state);
            Text.Anchor=TextAnchor.UpperLeft;GUI.color=Color.white;
        }

        private void DrawBranchNodes(int branch)
        {
            foreach (YunjianziSkillNode node in YunjianziSkills.All.Where(n => n.Branch == branch))
            {
                Rect rect = nodeRects[node.Id];
                bool learned = comp.HasLearned(node.Id);
                string reason = comp.SkillLockReason(node);
                bool debug = Prefs.DevMode && DebugSettings.godMode;
                bool available = reason == null || (debug && node.Id != YunjianziSkills.SummonZhuxie);
                int cost=learned ? 0 : comp.SkillCost(node);
                DrawNode(rect,node,learned,available,cost);
                string tip = node.Label + "（" + CompYunjianziCultivation.RealmName(node.Realm) + "）\n" + node.Description +
                    "\n\n本境界已学习：" + comp.LearnedSkillCountAtRealm(node.Realm) + "项\n" + (learned ? "已悟得此法。" : "本次参悟消耗 " + cost + " 点当前灵力。") +
                    "\n同境首项免费，之后每项加收该境标准上限的 10%，最多 200%。丹器与诛邪剑契另计。";
                if (node.Id == YunjianziSkills.Tread || node.Id == YunjianziSkills.Boat)
                    tip += $"\n当前涟漪最大半径为{WaterMap.RippleRadius(comp.Realm):0.##}格。";
                if (node.Id == YunjianziSkills.EscortTide && comp.Realm>=node.Realm)
                    tip += $"\n友方按{CompYunjianziCultivation.RealmName(comp.Realm-2)}境起涟漪，最大半径{WaterMap.RippleRadius(comp.Realm-2):0.##}格。";
                int castCost = comp.ElementCost(node.Id);
                if (castCost > 0) tip += "\n施放消耗（按当前修为与蓄势）：" + castCost + "点灵力。";
                if (node.Id == YunjianziSkills.FireVolley || node.Id == YunjianziSkills.Wave) tip += "\n可右键战斗指令切换自动施放。";
                if (node.Id == YunjianziSkills.Alchemy) tip = node.Description;
                else if (node.Id == YunjianziSkills.SummonZhuxie) tip = node.Description+"\n承传后自悟，不占本境参悟次数。";
                else if (YunjianziSkills.IsRobeMaterial(node.Id))
                    tip = node.Label + "（紫府）\n" + node.Description + "\n\n参悟消耗1点灵力。仅限本人在仙器炼制台亲制，无需另行研究。";
                else if (node.Branch == 3) tip = node.Label + "（" + CompYunjianziCultivation.RealmName(node.Realm) + "）\n" + node.Description + "\n\n参悟消耗 1 点当前灵力，研究进度 2000。";
                if (node.Id==YunjianziSkills.VineScale && Mouse.IsOver(rect) && comp.Pawn.Spawned)
                    tip+="\n"+comp.ArmorChoice();
                if (!learned && reason != null) tip += debug ? "\n\nGOD MODE：可忽略限制免费解锁。" : "\n\n尚不可学习：" + reason;
                if (debug && learned && node.Id != YunjianziSkills.SummonZhuxie) tip += "\n\nGOD MODE：右键移除此节点。";
                TooltipHandler.TipRegion(rect, tip);
                Event current = Event.current;
                if (debug && learned && node.Id != YunjianziSkills.SummonZhuxie && current != null && current.type == EventType.MouseDown && current.button == 1 && rect.Contains(current.mousePosition))
                {
                    comp.DebugForgetSkill(node);
                    current.Use();
                }
                else if (!learned && Widgets.ButtonInvisible(rect))
                {
                    comp.RequestSkill(node, debug);
                }
            }
            Text.Font = GameFont.Small;
        }
    }
}
