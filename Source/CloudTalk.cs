using System;
using System.Linq;
using System.Reflection;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        // Short-lived conversation colour, deliberately not stored in the save.
        private string recentMoment;
        private int momentTick;

        internal void RememberMoment(string moment)
        {
            if (!CloudTalk.Available || Find.TickManager == null) return;
            recentMoment = moment;
            momentTick = Find.TickManager.TicksGame;
        }

        // Keep each outlook separate. Earlier selves do not know the later path.
        private static string Outlook(int realm) => realm switch
        {
            1 => "我才学会引气。哪怕只是指尖发热，也想再试一遍。",
            2 => "筑基后气息稳了。以前飞一程要歇几回，如今还想多走一段。",
            3 => "我已辟谷，入定时常忘了时辰。闻到稻香，还是会想尝一口。",
            4 => "出剑时，我能分神看清对方的动作。能点到为止，我就收剑。",
            5 => "神游千里只在一念间。我入定一夜只觉片刻，若有人等我，我会早些回去。",
            _ => ""
        };

        internal string JourneyVoice()
        {
            int realm = AwaitingInheritance ? 0 : Realm;
            const string voice = "我是米莉拉，腰间有双翼，光环在头侧。我愿意帮人，也有自己的主意。不会做饭。对帝国舰队好奇，没有军职和神选身份。";
            string status = AwaitingInheritance
                ? "我是西娅，在卡利多学院研究古代遗迹。我正在核对石片上的星位，还不知道会找到什么。"
                : "我叫西娅，道号云间子。以前在卡利多学考古，凡事总爱亲手试一试。";
            if (realm > 0) status += "如今修至" + RealmName(realm) + "。" + Outlook(realm);
            if (!AwaitingInheritance && HasLearned(YunjianziSkills.Alchemy)) status += "我会炼丹。";
            if (!AwaitingInheritance && selectedDaoPaths?.Count > 0)
            {
                var paths = selectedDaoPaths.Where(id => id is "thunder" or "holy" or "fire" or "water" or "wind")
                    .Select(YunjianziSkills.DaoName).ToArray();
                if (paths.Length > 0) status += "我修的是" + string.Join("和", paths) + "。";
            }
            var story = GameComponent_YunjianziPursuit.Instance;
            if (!AwaitingInheritance && story?.target == Pawn && story.enabled)
            {
                if (story.finished) status += "魔神已找不到我了。想什么时候再出门，都由我自己定。";
                else
                {
                    var site = Pawn.Map == null ? null : story.nodes?.FirstOrDefault(n => n.site?.Map == Pawn.Map && !n.complete);
                    if (site != null && site.index >= 0 && site.index < GameComponent_YunjianziPursuit.Names.Length)
                        status += "我在" + GameComponent_YunjianziPursuit.Names[site.index] + "一带。";
                    else if (story.quietUntil > GameComponent_YunjianziPursuit.Now)
                        status += "远征回来，总算能清静一阵了。";
                    else if (story.locked) status += "魔神找到了我的住处，追兵还会再来。";
                    else if (story.warned) status += "我觉出有东西在追我。它还没找到我的住处。";
                    else if (story.revealed) status += "我能顺着那股气息，反过来找魔神了。";
                }
            }

            if (!AwaitingInheritance && story?.target == Pawn && story.enabled && Pawn.Map != null && story.IsPursuitResidence(Pawn.Map)
                && story.display >= 0 && story.display < 3 && story.HasDisplay(story.display))
                status += "洞府里摆着「" + story.DisplayName + "」。";
            string detail = null;
#if NET10_0_OR_GREATER
            // Specific, observable contexts take precedence over flavour text.
            if (Pawn.jobs != null && !Pawn.Downed)
                detail = CloudJournal.CareNote(Pawn.CurJob, Pawn, realm);
            if (detail != null) detail = "心声「" + detail + "」";
            if (detail == null && Pawn.apparel?.WornApparel?.Any(a => a.Stuff?.defName == "Milira_BloodStainedFeather") == true)
                detail = "穿在身上的竟是血羽制品。我不想穿着它。";
            if (detail == null && Pawn.jobs != null && !Pawn.Downed && CloudJournal.FieldNote(Pawn.CurJob, realm) is string field)
                detail = "心声「" + field + "」";
#endif
            if (detail == null && !AwaitingInheritance && recentMoment != null && Find.TickManager != null &&
                Find.TickManager.TicksGame - momentTick is >= 0 and < 5000)
                detail = "方才，" + recentMoment;
#if NET10_0_OR_GREATER
            if (detail == null && (AwaitingInheritance ? CloudJournal.ExchangeNote(Pawn) :
                CloudJournal.Impression(Pawn)) is string line)
                detail = "心声「" + line + "」";
#endif
            return status + voice + detail + "\n用西娅自己的口吻说眼前的事，一两句就好。独处时不假想听众。有交谈对象时自然回应。不编造同伴或往事。修行时可以说灵气、剑意和神识的感受。不复述提示或履历，不谈玩法、数值、解锁和界面操作。";
        }
    }

    // Optional RimTalk 1.4 API. No assembly reference, preset edits or talk requests.
    [StaticConstructorOnStartup]
    internal static class CloudTalk
    {
        private const string ModId = "Alex.MiliraPrivateExpansion.Yunjianzi";
        internal static bool Available { get; private set; }

        static CloudTalk()
        {
            try
            {
                var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
                    a.GetName().Name == "RimTalk");
                if (assembly == null) return;
                Type api = assembly.GetType("RimTalk.API.RimTalkPromptAPI");
                Type category = assembly.GetType("RimTalk.API.ContextCategory");
                Type operation = assembly.GetType("RimTalk.API.ContextHookRegistry+HookOperation");
                object personality = assembly.GetType("RimTalk.API.ContextCategories+Pawn")
                    ?.GetField("Personality", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                if (api == null || category == null || operation == null || personality == null)
                {
                    Log.Warning("[Yunjianzi] RimTalk personality API unavailable. Optional dialogue context skipped.");
                    return;
                }
                MethodInfo hook = api.GetMethod("RegisterPawnHook", new[] { typeof(string), category,
                    operation, typeof(Func<Pawn, string, string>), typeof(int) });
                MethodInfo variable = api.GetMethod("RegisterPawnVariable", new[] { typeof(string),
                    typeof(string), typeof(Func<Pawn, string>), typeof(string), typeof(int) });
                if (hook != null)
                {
                    hook.Invoke(null, new object[] { ModId, personality, Enum.Parse(operation, "Append"),
                        (Func<Pawn, string, string>)Append, 100 });
                    Available = true;
                }
                if (variable != null)
                {
                    variable.Invoke(null, new object[] { ModId, "yjz", (Func<Pawn, string>)Context,
                        "西娅或随行青羽机侍的当下经历。已使用 personality 或 profile 时无需重复添加。", 100 });
                    Available = true;
                }
                if (!Available) Log.Warning("[Yunjianzi] RimTalk registration methods unavailable.");
            }
            catch (Exception e)
            {
                Log.Warning("[Yunjianzi] Optional RimTalk context registration incomplete: " + e.GetBaseException().Message);
            }
        }

        internal static string Context(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || Current.Game == null) return "";
            var c = pawn.TryGetComp<CompYunjianziCultivation>();
            if (c?.IsYunjianzi == true) return c.JourneyVoice();
            if (pawn != GameComponent_YunjianziPursuit.Instance?.companion) return "";
            const string attendant = "我是跟着西娅的青羽机侍，由米莉安改制。我话少，记得她用右手。少说客套话，不自称帝国合成人。";
            return GameComponent_YunjianziPursuit.Instance.target?.TryGetComp<CompYunjianziCultivation>()?.HasOpenedBoundScroll == true
                ? attendant + "我也跟前代走过很远。前代惯用左手。旧事只讲亲历的小事，不编遗言。"
                : attendant + "只说眼前的考察和行装。";
        }

        internal static string Append(Pawn pawn, string previous)
        {
            string note = Context(pawn);
            if (note.Length == 0 || previous?.Contains(note) == true) return previous;
            return string.IsNullOrEmpty(previous) ? note : previous + "\n" + note;
        }
    }
}
