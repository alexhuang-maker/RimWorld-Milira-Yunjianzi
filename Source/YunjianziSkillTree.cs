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
        public const string ShenjiDualControl = "shenji.dualcontrol";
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
            N(WindOrder, "巽令", "指定敌人号令八秒。己方每段实际命中追加6点风伤，神机优先集火。敌人死亡时风信立即传至十二格内最近敌人。冷却二十四秒。", 4, 7, 0, TraceWound),
            N(ClearCover, "开云", "同伴向风信目标射击时，掩体拦截几率减半。仍需能够射到目标。", 4, 7, 1, WindSleeve),
            N(WindChorus, "八风同律", "令已征召或接战、射界可及的同伴合击一次。没有风信时可指定敌人，各自使用实际武器，随后恢复正常攻击节奏。冷却六十秒。", 5, 7, 1, WindOrder, ClearCover),
            N(Alchemy, "炼丹炉", "筑基自悟炉法，可在青灵之玉建造一座炼丹炉。按丹方投料，炉火自行温养成丹。", 2, 3, 0),
            N(WindBell, "候风铎", "于友军前方悬铎四秒，收铎按格挡数还击。截满九弹时自动反击，风墙向前展开二十六格，末端宽十一格，不能穿墙。风缚拘束近旁至多两名受伤敌人，满蓄反击时续缚。", 4, 3, 6, WindSign),
            N(Tread, "踏浪身", "交战时移速提高30%。每行两格留下六秒涟漪，站定时维持脚下最后一道水纹。", 1, 6, 0),
            N(Wave, "排浪", "以自身为中心起浪。五格内敌人受32点冲击，向外推四格。冷却十二秒。", 2, 6, 0, Tread),
            N(Boat, "同舟", "友方踏过水纹，五秒内移速提高25%，所受近战伤害降低25%。", 2, 6, 1, Tread),
            N(Recoil, "回澜护身", "受近战命中时卸去60%伤害，将三格内敌人推开三格。也可主动起浪，造成24点冲击，手动与受击共用八秒冷却。", 3, 6, 0, Wave),
            N(HighTide, "重澜", "排浪扩大至八格，造成64点冲击并推敌六格。撞上墙或山岩再受32点冲击。", 4, 6, 0, Recoil),
            N(EscortTide, "护舟潮", "同舟友方受到近战攻击时自动推开三格内敌人。每道小浪独立造成24点冲击。可主动选中同舟友方起浪。每人独立冷却十二秒，两秒内只免重复击退。", 4, 6, 1, Boat),
            N(Ocean, "沧海横流", "每六十秒，下次排浪时所有同舟友方各起一浪，覆盖六格、推敌五格。每道浪独立伤敌，重叠可连续造成伤害。", 5, 6, 1, HighTide, EscortTide),
            N(Jade, "沧浪佩", "排浪时为沿途友方回补48点护盾，无盾者获得六秒水衣。佩戴后可主动召出三只水元素，每只每1.5秒向8格内最近的可见敌人发射一枚水弹，造成6点基础伤害。可下令一同起浪，也会遇敌自动起浪，每只各造成12点冲击。水灵被击溃时爆发归潮，冲击六格内的敌人，造成32点伤害并推开四格。自然消散不触发。", 4, 3, 5, Tread),
            N(Prayer, "静心祝", "驻足祝祷，每秒恢复8点剑罡。移动或攻击即收势。", 1, 5, 0),
            N(Bless, "祝锋", "同图友方实际伤敌时追加4点圣光伤害。锋颂每层再加2点。", 2, 5, 1, Prayer),
            N(Praise, "护主赞", "友方击倒最近十秒伤过云间子的敌人，为她包扎流血最重的伤口。", 2, 5, 0, Prayer),
            N(Reward, "酬锋赞", "亲自击倒最近十秒伤过友方的敌人，为每名获救者疗伤或修复8点，并各加一层锋颂。锋颂持续20秒，可叠三层；满层后的下一次伤敌还礼，回补云间子18点剑罡。", 3, 5, 1, Bless),
            N(Guard, "圣卫侍机", "为同图每台己方神机各唤一名随行圣卫，拦截近敌并将贴身者推开一格。守护20秒，冷却40秒。", 4, 5, 1, Reward),
            N(Resonance, "余音", "祝祷至少三秒后收势，接下来六秒继续回罡，八格内友方获得可吸收24点伤害的临时护盾。", 4, 5, 0, Praise),
            N(Wish, "大愿如是", "二十秒内借得其他次等道途金丹及以下的技能。主动与被动均生效，冷却两分钟。", 5, 5, 0, Guard, Resonance),
            N(Necklace, "应愿璎珞", "金丹明圣法宝。易位救友，借众愿疗伤。友军每实际叠一层锋颂记一愿，十愿齐应，至多照击二十敌。可切换手动蓄愿，满十愿后择机施放。", 4, 3, 4, Prayer),
            N(EmberBody, "星火身", "交战中每两秒凝成一枚绕身火星。练气至化神上限依次为一至五枚，火星只在施展飞焰时出击。", 1, 4, 0),
            N(FireVolley, "飞焰", "指定敌人或地面，环身火星齐射；脱战时可临时引一星，命中后留下火苗并开始重新凝聚。燧焰火法含八成术法、两成热伤。", 2, 4, 0, EmberBody),
            N(HeatWard, "辟暑真身", "免疫环境高温造成的中暑及灼伤。", 2, 4, 1, EmberBody),
            N(FlameRenewal, "浴火还真", "来袭火焰转为疗伤与剑罡。交战中敌人死于火焰，原处留下持续燃烧的火苗。", 3, 4, 1, HeatWard),
            N(MeteorRain, "星落如雨", "主动召下三轮星火，在全图已显露的敌群间分批落下并留下火苗。无敌时可指定地面。冷却二十秒。", 4, 4, 0, FireVolley),
            N(ScarletMantle, "赤霞身", "交战中每行进一格蓄起一层赤霞，最多十层。下一次受到至少二十点的重击时，每层抵去五点伤害。", 4, 4, 1, FlameRenewal),
            N(FlameEcho, "分焰化身", "从地图上的火焰唤出持诛邪剑影的分身，最多五具。同时继承剑术修为，剑击附火，被击灭时爆发焰浪。", 5, 4, 0, MeteorRain, ScarletMantle),
            N(FireGourd, "栖霞葫芦", "金丹燧焰法宝。一次巡飞三处倾火，首处可手动指定，后续优先另择敌群。火泊自落点缓慢蔓延，留地二十四秒，每半秒灼伤其上的敌人。多片地火交叠时，灼烧可叠加。余火熄灭后回补剑罡。", 4, 3, 3, EmberBody),
            N(ArrayCore, "领域展开", "从练气起，以自身为中心展开随身霄雷领域，供雷遁与雷枪施法。消耗50点灵力，持续60秒。初次择定此途，占用一席道途名额。", 1, 1, 0),
            N(ArrayTeleport, "雷遁", "筑基后可借雷光瞬移至领域内的可站立位置。", 2, 1, 1, ArrayCore),

            N(SwordEnchantment, "雷炁洗锋", "剑击附带镇压，使生灵短暂失神、机械失灵。目标受到控制后会暂时适应。", 2, 1, 0, ArrayCore),
            N(SwordWard, "剑罡卫形", "增强护体剑罡，使其能承受更多冲击，脱离攻击后也恢复得更快。", 2, 0, 0, SummonZhuxie),

            N(SwordShadowsI, "双仪分光", "遇敌放出剑影，贯穿后在敌阵中游弋，伺机再击。可用「剑影齐指」指定目标，周围无敌时自动收剑。", 3, 0, 1, SummonZhuxie),
            N(BlinkChain, "神行逐寇", "缩地斩杀目标后，余势继续追向附近敌人，直至耗尽。", 3, 0, 2, BlinkStrike),
            N(SwordRainGolden, "九霄剑阵", "改进天剑雨，使其能积蓄更多跃击，并扩大连斩的范围。", 3, 0, 3, SwordRain),
            N(BlinkStrike, "缩地御剑", "闪身至敌后，持诛邪挥出蓄势斩击。可切换为征召时自动寻找出手机会。", 2, 0, 2, SummonZhuxie),
            N(SwordRain, "天剑垂象", "腾空跃向敌阵，落地后分出虚影穿梭连斩。穿梭与攻击范围随修为扩大。", 2, 0, 3, SummonZhuxie),
            N(CloudSwordArray, "云海剑匣", "紫府境花费1点灵气参悟，在米莉拉研究页完成2000进度后，可于仙器炼制台炼制。佩戴后获得以下效果：\n\n六剑归匣：额外增加6道常随剑影，自行寻敌攻伐。\n灵机周流：灵力自然恢复速度提高50%，移动速度增加0.5格/秒，近战与射击冷却系数各降低0.2。\n剑罡护主：剑罡上限提高50%，单次伤害最高按100点结算。剑罡受损越过三分之一刻度时，向5格内敌人爆发剑气，并将敌方单位击退至多4格。", 3, 3, 0),
            N(ArrayTeleportShock, "紫电惊雷", "雷遁落定时释放震雷，推开附近敌人并以电磁脉冲扰乱机械。化神时震雷随境界自动进阶。", 3, 1, 1, ArrayTeleport),

            N(SwordShadowsII, "四象巡天", "维系更多剑影，分路贯穿敌阵。回程遇敌时，剑影会立即转向。", 4, 0, 1, SwordShadowsI),
            N(LightningEnchantment, "神霄雷篆", "在诛邪刻入引雷纹，使剑击与缩地斩击能够引下天雷，冲击目标周围并扰乱机械。剑影引雷仍有各自的间隔。", 4, 1, 0, SwordEnchantment),
            N(SwordHealing, "噬血奉主", "诛邪击中敌人后，将剑息引回主人身上，帮助收拢伤口、减轻流血。", 4, 0, 0, SwordWard),
            N(DeathLock, "抱一守命", "遭受致命威胁时，诛邪暂时护住主人的生机。发动后需要很久才能恢复。", 4, 0, 4, SummonZhuxie),
            N(ArrayStorm, "万钧天狱", "凝成雷枪掷向目标，贯穿沿途并在落点爆发，伤及敌方单位和建筑、扰乱机械。雷枪落地后继续引雷，仅在主动掷枪后持续引雷，不提供常驻自动打击。", 4, 1, 2, ArrayCore),

            N(SwordShadowsIII, "太虚万剑", "以元神维系密集剑影，持续射向敌阵。", 5, 0, 1, SwordShadowsII),
            N(ChainLightningEnchantment, "万劫雷锋", "剑击额外释放连锁闪电，在附近敌人之间跳跃，并附带电磁脉冲。此效果与落雷分别生效。", 5, 1, 0, LightningEnchantment),
            N(ArmorIgnore, "照见真形", "使诛邪、缩地斩击与剑影越过装甲防护，直击目标。", 5, 0, 5, SummonZhuxie),
            N(ShadowAffixes, "诸天剑契", "使剑影承载所选道途中已经掌握的镇压与引雷效果。剑影的引雷节奏仍与本剑不同。", 5, 0, 0, SwordShadowsI),
            N(SwordRainSpirit, "太虚剑劫", "增强天剑雨虚影连斩的威力，并加快充能。", 5, 0, 3, SwordRainGolden),
            N(SanyuanMiyi, "三垣秘仪斗", "紫府境花费1点灵气参悟，在米莉拉研究页完成2000进度后，可于仙器炼制台炼制。佩戴后获得以下效果：\n\n神机同契：绑定神机伤害提高30%，护盾恢复速度提高50%。命中敌人反哺剑罡并充能；不同神机接连命中同敌时额外共鸣。\n三曜归墟：满100能量可指定方向连续扫射三道光束，默认也会自动寻敌释放，将路径敌人推向远端。归墟印持续8秒，神机命中时向6格内同印敌人传递25%伤害。\n百骸归元：神机脱战10秒后，每秒消耗主人2点灵力修复3点普通损伤。不会复活或恢复缺失部件。", 3, 3, 1),
            N(JiuxiaoXianxu, "九霄仙絮", "霄雷道途法宝：金丹境花费1点灵气参悟，在米莉拉研究页完成2000进度后，可于仙器炼制台炼制。次等道途法宝最多同时佩戴两种。佩戴后获得以下效果：\n\n九霄引雷：神霄雷电与雷枪爆发伤害翻倍，强化已掌握的雷法；佩戴本器不会解锁道途或自动落雷。\n仙絮护身：受到的伤害降低50%。每次引下天雷，恢复剑罡上限的0.5%，最低恢复10点。\n雷炁化生：落雷处凝成雷兽，存续30秒，同地图最多20只。雷兽消散时返还对应落雷实际灵力消耗的80%。", 4, 3, 2, ArrayCore),

            N(ShenjiSummon, "灵机启明", "掌握青羽核心的凝成方法，解锁基础神机培育与装备制造。现役神机与各类核心共用额度，总量未满时才能凝成新核心。", 1, 2, 4),
            N(ShenjiGatling, "连星机括", "解锁连星机括，以密集离子弹流压制聚集的敌人。", 2, 2, 0, ShenjiSummon),
            N(ShenjiRocketJump, "流火神行", "使神机能够远距离跃迁，自主作战时也可用来脱离近敌。", 2, 2, 2, ShenjiSummon),
            N(ShenjiShield, "玉光结盾", "为神机提供偏射护盾。受到攻击时消耗盾能，仍有盾能时可完整承受最后一击；电磁脉冲会使其直接破碎。", 2, 2, 3, ShenjiSummon),
            N(ShenjiDualControl, "神分四象", "提高可维系的神机与核心总额度，并扩大同时控制规模。额度未满时可继续凝成青羽核心。", 3, 2, 7, ShenjiSummon),
            N(ShenjiGauss, "日轮炼光", "解锁以日棱晶约束能量的贯日光铳，打击远处敌人。", 3, 2, 0, ShenjiGatling),
#if NET10_0_OR_GREATER
            N(ShenjiAccessories, "诸器同参", "开放米莉拉通用配件，并解锁九霄天将专属高级芯片。在米莉安配件工作台制作，在配件页的头部槽三选一。踏云御阵可近战凝罡，观星定轨可标记敌群，灵术演算可部署灵兵、破盾重障。", 4, 2, 5, ShenjiSummon),
#else
            N(ShenjiAccessories, "诸器同参", "使神机能够使用米莉拉通用配件，并解锁九霄天将使用的灵术演算芯片。", 4, 2, 5, ShenjiSummon),
#endif
            N(ShenjiRecallRepair, "败形归炉", "神机即将被彻底击溃时，将其召回云间子附近并重整机体。发动后需要较长时间恢复。", 4, 2, 6, ShenjiSummon),
            N(ShenjiDarkShield, "太阴天幕", "强化偏射护盾，提升承载能力、降低受击消耗，并使其能够抵御电磁脉冲。", 4, 2, 3, ShenjiShield),
            N(ShenjiLegendaryFirepower, "天工曜世", "解锁九霄神光仪，使神机能够持续输出高阶辉光火力。", 4, 2, 0, ShenjiGauss),
            N(ShenjiRicochetLaser, "流光千折", "使辉光命中后折向附近敌人。每次折射都会减弱。", 4, 2, 1, ShenjiGauss),
            N(ShenjiQuadControl, "念镇九宫", "进一步扩大控制规模与神机、核心的共同额度。额度未满时可继续凝成青羽核心。", 5, 2, 7, ShenjiDualControl),
            N(ShenjiWyvern, "旧契重明", "读懂前代手记中留下的旧约，呼唤曾与他同行的云麒麟。平日协助搬运，战时主动迎敌、保护友军。形态随云间子的境界变化，突破后再次呼唤即可显现新形态。", 3, 2, 8, ShenjiSummon),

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

        private List<string> selectedDaoPaths = new List<string>();
        internal int DaoPathCapacity { get { return YunjianziSkills.DaoPathLimit(Realm); } }
        internal string DaoPathStatus
        {
            get { return "道途 " + (selectedDaoPaths == null ? 0 : selectedDaoPaths.Count) + "/" + DaoPathCapacity +
                " · 金丹前独修一途，丹成可兼修第二途"; }
        }
        private void SelectNodePath(YunjianziSkillNode node)
        {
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
                    node.Id != YunjianziSkills.Alchemy && !IsArtifactSkill(node.Id) && node.Realm == realm;
            });
        }

        private static bool IsArtifactSkill(string id)
        {
            return id == YunjianziSkills.WindBell || id == YunjianziSkills.Jade || id == YunjianziSkills.Necklace || id == YunjianziSkills.FireGourd || id == YunjianziSkills.SanyuanMiyi || id == YunjianziSkills.CloudSwordArray || id == YunjianziSkills.JiuxiaoXianxu;
        }

        internal int SkillCost(YunjianziSkillNode node)
        {
            if (node?.Id == YunjianziSkills.Alchemy) return 0;
            if (node != null && IsArtifactSkill(node.Id)) return 1;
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
            if (!HasOpenedBoundScroll) return "需要先研读前代手记。";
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
            string omen = chosen == 0
                ? (Realm < 4 ? "金丹未结，心灯只照一途。须待丹成之日，方可再问别道。"
                    : "金丹已成，心灯可照两途。今日择定本修，尚可另择一途兼修。")
                : $"你已循「{YunjianziSkills.DaoName(selectedDaoPaths[0])}」入道。如今丹成，可再续一脉。此后两途相伴，再无第三席。";
            string question = chosen == 0 ? $"可愿踏上「{name}」这条道途？" : $"可愿以「{name}」为第二条道途？";
            var dialog = Dialog_MessageBox.CreateConfirmation(omen + "\n\n" + question, Learn,
                title: chosen == 0 ? "初择道途" : "金丹问道");
            dialog.buttonAText = chosen == 0 ? "踏上此途" : "兼修此途";
            dialog.buttonBText = "容我再思";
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
            Messages.Message("云间子已悟得「" + node.Label + "」。", Pawn, MessageTypeDefOf.PositiveEvent, false);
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
            Messages.Message("DEV：已直接研读前代手记。", Pawn, MessageTypeDefOf.PositiveEvent, false);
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
            if (node.Id == YunjianziSkills.SwordWard) Shield = shield;
            Messages.Message("DEV：已移除「" + node.Label + "」。", Pawn, MessageTypeDefOf.NeutralEvent, false);
        }

        private void DebugResetSkills()
        {
            if (!DebugSkillMode) return;
            if (learnedSkills == null) learnedSkills = new List<string>();
            else learnedSkills.Clear();
            selectedDaoPaths = new List<string>();
            autoBlink = false;
            Shield = shield;
            CloseThunderDomain();
            Messages.Message("DEV：技能树已重置，仅保留先天诛邪剑契。", Pawn, MessageTypeDefOf.NeutralEvent, false);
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
            Scribe_Collections.Look(ref selectedDaoPaths, "yjz_selectedDaoPaths", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                selectedDaoPaths = (selectedDaoPaths ?? new List<string>())
                    .Where(path => path == YunjianziSkills.ThunderPath || path == "fire" || path == "holy" || path == "water" || path == "wind").Distinct().ToList();
                learnedSkills = YunjianziSkills.NormalizeLearnedSkills(learnedSkills);
                foreach (string id in learnedSkills) SelectNodePath(YunjianziSkills.Get(id));
                YunjianziArtifactResearch.UnlockLearned(learnedSkills);
            }
        }

    }

    [StaticConstructorOnStartup]
    public sealed class Window_YunjianziCultivationTree : Window
    {
        private static readonly Color Panel = new Color(.025f, .075f, .09f, .99f);
        private static readonly Color JadeDark = new Color(.055f, .16f, .17f, .98f);
        private static readonly Color JadeLine = new Color(.50f, .78f, .76f, .82f);
        private static readonly Color Ivory = new Color(.88f, .91f, .82f, 1f);
        private static readonly Color Learned = new Color(.12f, .49f, .50f, .98f);
        private static readonly Color Available = new Color(.57f, .45f, .20f, .98f);
        private static readonly Color Locked = new Color(.12f, .18f, .19f, .98f);
        private static readonly Color LineLearned = new Color(.30f, .90f, .94f, .92f);
        private static readonly Color LineLocked = new Color(.34f, .39f, .40f, .70f);
        private static readonly Color Gold = new Color(.93f, .76f, .35f, 1f);
        private static readonly Color Mist = new Color(.64f, .82f, .82f, 1f);
        private readonly CompYunjianziCultivation comp;
        private readonly Dictionary<string, Rect> nodeRects = new Dictionary<string, Rect>();
        private int selectedBranch;

        private static readonly string[] BranchTitles = { "主线 · 御剑诀", "道途 · " + YunjianziSkills.DaoName("thunder"), "主线 · 神机诀", "杂线 · 其他", "道途 · " + YunjianziSkills.DaoName("fire"), "道途 · " + YunjianziSkills.DaoName("holy"), "道途 · " + YunjianziSkills.DaoName("water"), "道途 · " + YunjianziSkills.DaoName("wind") };
        private static readonly Texture2D[] BranchIcons =
        {
            YunjianziAbilityTextures.SummonZhuxie,
            YunjianziAbilityTextures.ImmortalArray,
            YunjianziAbilityTextures.SummonShenji,
            YunjianziAbilityTextures.CultivationTree,
            ElementSkillArt.For(YunjianziSkills.FireVolley), ElementSkillArt.For(YunjianziSkills.Prayer), ElementSkillArt.For(YunjianziSkills.Wave), ElementSkillArt.For(YunjianziSkills.WindOrder)
        };
        private static readonly string[] BranchIntroductions =
        {
            "白刃至今，御剑之术由杀伐之道而生。山门以灵御剑，诛邪无数，又以剑正道之谬。以剑载敌、遁行为小乘；凭心御剑，方是大道。",
            "霄雷道途 · 剑＋法术 · 七节点。强化诛邪，移形震雷，主动掷枪。练气展开随身领域，化神震雷进阶。",
            "器者载道，机者通神。神机诀取米莉拉灵械之学，合阵枢、灵纹与修行之法，以心御机，以机行道。灵念所至，百工与兵锋皆如臂使指。",
            "筑基自悟炉法，可建炼丹炉一座。主线法宝：云海剑匣、三垣秘仪斗，紫府可参悟。道途法宝：九霄仙絮，选修霄雷后金丹可参悟。各费1点灵气并研究2000进度；道途法宝最多同时佩戴两种，主线法宝不占此额度。栖霞葫芦选修燧焰诀后金丹开放。应愿璎珞与沧浪佩分别在金丹选修明圣、潋滟后开放。候风铎需金丹引巽。",
            "燧焰道途 · 法术＋身。星火环身，焰落生火，火尽还罡。各境依次一、二、一、二、一节点。",
            "明圣道途 · 加持自身与友方。静心祝祷，交锋相救，愿满则应。", "潋滟道途 · 身与群体增益。踏浪留纹，同舟护友，沧海横流。", "引巽道途 · 剑与群体增益。循隙追伤，风信集火，悬铎拒敌。"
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
            new[] { "主火力", "折射", "机动", "护盾", "预留", "同参", "归炉", "御机", "瑞兽真形" },
            new[] { "丹炉／剑匣", "秘仪", "仙絮", "葫芦", "璎珞", "玉佩", "风铎" },
            new[] { "火法", "炼身" }, new[] { "祝祷", "礼赞" }, new[] { "踏浪", "同舟" }, new[] { "剑引", "同风" }
        };

        public Window_YunjianziCultivationTree(CompYunjianziCultivation cultivation)
        {
            comp = cultivation;
            doCloseX = true;
            closeOnClickedOutside = false;
            absorbInputAroundWindow = true;
            forcePause = true;
        }

        public override Vector2 InitialSize { get { return new Vector2(1480f, 820f); } }

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.DrawBoxSolid(inRect, Panel);
            DrawDaoScrollBackdrop(inRect);
            GUI.color = JadeLine;
            Widgets.DrawBox(inRect.ContractedBy(2f), 2);
            GUI.color = Color.white;

            Rect header = new Rect(10f, 9f, inRect.width - 20f, 50f);
            Widgets.DrawBoxSolid(header, new Color(.035f, .145f, .16f, .99f));
            Widgets.DrawBoxSolid(new Rect(header.x, header.y, 6f, header.height), Gold);
            GUI.color = new Color(.63f, .86f, .82f, .42f);
            Widgets.DrawLineHorizontal(header.x + 4f, header.yMax - 1f, header.width - 8f);
            GUI.color = Color.white;
            Widgets.DrawTextureFitted(new Rect(25f, 16f, 34f, 34f), YunjianziAbilityTextures.CultivationTree, 1f);
            Text.Font = GameFont.Medium;
            GUI.color = Ivory;
            Widgets.Label(new Rect(70f, 11f, 360f, 28f), "前代云间子手记 · 修为参悟");
            Text.Font = GameFont.Tiny;
            GUI.color = Mist;
            Widgets.Label(new Rect(72f, 36f, 350f, 16f), "御剑与神机为主线 · 元素道途参修 · 丹炉与仙器");
            Text.Font = GameFont.Small;
            GUI.color = Color.white;
            DrawHeaderRealms(new Rect(438f, 14f, 260f, 34f));
            Rect energyBack = new Rect(720f, 20f, 330f, 22f);
            Widgets.DrawBoxSolid(energyBack, new Color(.015f, .035f, .045f, 1f));
            GUI.color = new Color(.56f, .82f, .77f, .72f);
            Widgets.DrawBox(energyBack, 1);
            GUI.color = Color.white;
            float energyPct = comp.Energy / Mathf.Max(1f, comp.EnergyMax);
            Widgets.DrawBoxSolid(new Rect(energyBack.x + 2f, energyBack.y + 2f, (energyBack.width - 4f) * energyPct, energyBack.height - 4f),
                new Color(.24f, .72f, .72f, 1f));
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = Ivory;
            Widgets.Label(energyBack, string.Format("灵力  {0:0.#} / {1:0.#}", comp.Energy, comp.EnergyMax));
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            if (Prefs.DevMode && DebugSettings.godMode)
            {
                GUI.color = new Color(1f, .72f, .30f);
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(1070f, 22f, 330f, 20f), "GOD MODE：左键解锁 · 右键遗忘");
                GUI.color = Color.white;
            }

            DrawTechniqueTabs(new Rect(18f, 66f, inRect.width - 36f, 38f));
            DrawTechniquePanel(new Rect(18f, 112f, inRect.width - 36f, 620f), selectedBranch);

            Rect future = new Rect(18f, 741f, inRect.width - 36f, 30f);
            Widgets.DrawBoxSolid(future, new Color(.035f, .105f, .115f, .92f));
            DrawLegendChip(new Rect(future.x + 410f, future.y + 6f, 116f, 18f), Learned, "◆ 已掌握");
            DrawLegendChip(new Rect(future.x + 536f, future.y + 6f, 116f, 18f), Available, "◇ 可参悟");
            DrawLegendChip(new Rect(future.x + 662f, future.y + 6f, 116f, 18f), Locked, "· 尚封存");
            GUI.color = Mist;
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(future.x + 22f, future.y + 7f, 360f, 18f), "主线自由参悟 · 道途限额选修 · 杂线独立研习");
            GUI.color = Color.white;
        }

        private static void DrawDaoScrollBackdrop(Rect rect)
        {
            GUI.color = new Color(.18f, .48f, .48f, .10f);
            for (float x = rect.x + 34f; x < rect.xMax; x += 72f)
                Widgets.DrawLineVertical(x, rect.y + 4f, rect.height - 8f);
            for (float y = rect.y + 32f; y < rect.yMax; y += 72f)
                Widgets.DrawLineHorizontal(rect.x + 4f, y, rect.width - 8f);
            GUI.color = new Color(.92f, .74f, .32f, .16f);
            Widgets.DrawLine(new Vector2(rect.x + 18f, rect.y + 18f), new Vector2(rect.x + 84f, rect.y + 18f), GUI.color, 2f);
            Widgets.DrawLine(new Vector2(rect.xMax - 84f, rect.yMax - 18f), new Vector2(rect.xMax - 18f, rect.yMax - 18f), GUI.color, 2f);
            GUI.color = Color.white;
        }

        private void DrawHeaderRealms(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, new Color(.018f, .07f, .078f, .9f));
            float step = rect.width / 5f;
            for (int i = 1; i <= 5; i++)
            {
                float size = i == comp.Realm ? 28f : 21f;
                Rect emblem = new Rect(rect.x + step * (i - .5f) - size * .5f,
                    rect.center.y - size * .5f, size, size);
                GUI.color = i == comp.Realm ? Color.white :
                    i < comp.Realm ? new Color(.66f, .92f, .88f, .78f) : new Color(.35f, .45f, .46f, .35f);
                GUI.DrawTexture(emblem, GizmoYunjianziCultivation.RealmTexture(i), ScaleMode.ScaleToFit, true);
                if (i == comp.Realm)
                {
                    GUI.color = Gold;
                    Widgets.DrawBox(emblem.ExpandedBy(2f), 1);
                }
            }
            GUI.color = Color.white;
            TooltipHandler.TipRegion(rect, "当前境界：" + comp.RealmLabel + "\n练气 · 筑基 · 紫府 · 金丹 · 化神");
        }

        private static void DrawLegendChip(Rect rect, Color color, string label)
        {
            Widgets.DrawBoxSolid(rect, new Color(color.r, color.g, color.b, .78f));
            GUI.color = Ivory;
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
                Widgets.DrawBoxSolid(tab, selected ? new Color(.10f, .36f, .37f, .98f) : new Color(.055f, .135f, .15f, .98f));
                GUI.color = selected ? JadeLine : new Color(.28f, .43f, .44f, .8f);
                Widgets.DrawBox(tab, selected ? 2 : 1);
                Rect icon = new Rect(tab.x + 18f, tab.y + 6f, 26f, 26f);
                GUI.color = selected ? Color.white : new Color(.62f, .72f, .72f, .72f);
                GUI.DrawTexture(icon, BranchIcons[branch], ScaleMode.ScaleToFit, true);
                GUI.color = selected ? Ivory : new Color(.65f, .73f, .73f);
                string selection=(branch==1 || branch>=4) ? (comp.HasLearned(BranchRootIds[branch]) ? "（已选）" : "（未选）") : "";
                string title=BranchTitles[branch];
                bool compact=Text.CalcSize(title+selection).x>tab.width-50f;
                Widgets.Label(new Rect(tab.x+43f,tab.y,tab.width-46f,tab.height),compact ? title.Substring(title.IndexOf('·')+1).Trim() : title+selection);
                TooltipHandler.TipRegion(tab,title+selection);
                if (selected)
                {
                    GUI.color = Gold;
                    Widgets.DrawBoxSolid(new Rect(tab.x + 2f, tab.yMax - 3f, tab.width - 4f, 3f), Gold);
                }
                GUI.color = Color.white;
                if (Widgets.ButtonInvisible(tab)) selectedBranch = branch;
            }
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private void DrawTechniquePanel(Rect panel, int branch)
        {
            Widgets.DrawBoxSolid(panel, new Color(.025f, .085f, .10f, .98f));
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
            DrawBranchNodes(branch);
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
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

            float rowStart = panel.y + 174f;
            for (int realm = 1; realm <= 5; realm++)
            {
                float y = rowStart + (realm - 1) * 88f;
                Color band = realm % 2 == 0
                    ? new Color(.045f, .125f, .135f, .72f)
                    : new Color(.035f, .095f, .108f, .72f);
                Rect realmBand = new Rect(panel.x + 8f, y - 8f, panel.width - 16f, 68f);
                if (realm == comp.Realm) band = new Color(.07f, .19f, .19f, .90f);
                Widgets.DrawBoxSolid(realmBand, band);
                Widgets.DrawBoxSolid(new Rect(realmBand.x, realmBand.y, realm == comp.Realm ? 5f : 2f, realmBand.height),
                    realm == comp.Realm ? Gold : new Color(.24f, .48f, .48f, .55f));
                GUI.color = realm <= comp.Realm ? Ivory : new Color(.42f, .46f, .47f);
                Rect realmIcon = new Rect(panel.x + 17f, y + 3f, 25f, 25f);
                GUI.DrawTexture(realmIcon, GizmoYunjianziCultivation.RealmTexture(realm), ScaleMode.ScaleToFit, true);
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(new Rect(panel.x + 8f, y + 29f, 68f, 24f), CompYunjianziCultivation.RealmName(realm));
                GUI.color = Color.white;
                Widgets.DrawLineHorizontal(contentX, y + 59f, contentWidth);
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
            float rowStart = panel.y + 174f;
            List<YunjianziSkillNode> nodes = YunjianziSkills.All
                .Where(n => n.Branch == branch && n.Id != rootId).ToList();
            for (int i = 0; i < nodes.Count; i++)
            {
                YunjianziSkillNode node = nodes[i];
                int lane = Mathf.Clamp(node.Lane, 0, lanes.Length - 1);
                float centerX = contentX + laneStep * (lane + .5f);
                float y = rowStart + (node.Realm - 1) * 88f;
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
                Widgets.DrawLine(sideStart, sideEnd, color, 2f);
                return;
            }
            if (fromRoot)
            {
                float busY = parent.yMax + 16f;
                Widgets.DrawLine(start, new Vector2(start.x, busY), color, 2f);
                Widgets.DrawLine(new Vector2(start.x, busY), new Vector2(end.x, busY), color, 2f);
                Widgets.DrawLine(new Vector2(end.x, busY), end, color, 2f);
            }
            else if (Mathf.Abs(start.x - end.x) < 1f)
            {
                Widgets.DrawLine(start, end, color, 2f);
            }
            else
            {
                // Only genuine cross-specialisation prerequisites use a
                // diagonal; the wide single-technique page keeps these rare.
                Widgets.DrawLine(start, end, color, 2f);
            }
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
                Color nodeColor = learned ? Learned : available ? Available : Locked;
                Widgets.DrawBoxSolid(rect.ExpandedBy(2f), new Color(0f, 0f, 0f, .38f));
                Widgets.DrawBoxSolid(rect, nodeColor);
                Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, rect.width, 5f), learned ? LineLearned : available ? Gold : LineLocked);
                GUI.color = learned ? new Color(.64f, .92f, .88f) : available ? new Color(.89f, .78f, .46f) : new Color(.28f, .35f, .35f);
                Widgets.DrawBox(rect, learned || available ? 2 : 1);
                if (Mouse.IsOver(rect))
                {
                    GUI.color = learned ? LineLearned : Gold;
                    Widgets.DrawBox(rect.ExpandedBy(3f), 1);
                }
                GUI.color = Color.white;
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = learned || available ? Color.white : new Color(.62f, .65f, .66f);
                var skillArt = ElementSkillArt.For(node.Id);
                float inset = 5f;
                if (skillArt != null)
                {
                    GUI.DrawTexture(new Rect(rect.x+5f, rect.y+11f, 31f, 31f), skillArt, ScaleMode.ScaleToFit, true);
                    inset = 39f;
                }
                Widgets.Label(new Rect(rect.x + inset, rect.y + 8f, rect.width - inset - 5f, 25f), node.Label);
                int cost = comp.SkillCost(node);
                GUI.color = learned ? new Color(.70f, 1f, .94f) : available ? new Color(1f, .90f, .56f) : new Color(.50f, .56f, .57f);
                string state = learned ? "◆ 已悟" : available ? "◇ " + cost + " 灵" : "· 封存";
                Widgets.Label(new Rect(rect.x + inset, rect.y + 33f, rect.width - inset - 5f, 16f), state);
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                string tip = node.Label + "（" + CompYunjianziCultivation.RealmName(node.Realm) + "）\n" + node.Description +
                    "\n\n本境界已学习：" + comp.LearnedSkillCountAtRealm(node.Realm) + "项\n参悟消耗：" + cost + "当前灵力" +
                    "\n费用序列：第1～6项为0%、10%、20%、40%、70%、100%；第7项起每项固定为该境界标准灵力上限的200%。";
                int castCost = comp.ElementCost(node.Id);
                if (castCost > 0) tip += "\n施放消耗（按当前修为与蓄势）：" + castCost + "点灵力。";
                if (node.Id == YunjianziSkills.FireVolley || node.Id == YunjianziSkills.Wave) tip += "\n可右键战斗指令切换自动施放。";
                if (node.Id == YunjianziSkills.Alchemy) tip = node.Description;
                else if (node.Branch == 3) tip = node.Label + "（" + CompYunjianziCultivation.RealmName(node.Realm) + "）\n" + node.Description + "\n\n参悟消耗：1点灵气；研究进度：2000。";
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
