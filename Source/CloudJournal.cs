#if NET10_0_OR_GREATER
using RimWorld;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    internal static class CloudJournal
    {
        // Only describe the object actually being read, sown or harvested.
        // Both the thought tooltip and RimTalk use these same observations.
        internal static string FieldNote(Job job, int realm)
        {
            if (job?.def == null) return null;
            if (job.def == JobDefOf.Reading)
            {
                if (job.targetA.Thing?.def?.defName == "Milira_ImperiumArchive")
                {
                    if (realm >= 5) return "群星都熄了，这几行字还能留下来。";
                    return "帝国的档案要是有错字，勘误该寄给谁？";
                }
                if (realm >= 4) return "合上书，试试能不能背出下一段。";
                return "拿根换下来的翎毛当书签吧。";
            }
            if (job.def == JobDefOf.Research)
            {
                if (realm >= 5) return "这一步我想得快，得慢些写。";
                if (realm == 4) return "两种解法，先试试我拿不准的。";
                return "失败的几次也记下来，省得再错。";
            }
            bool sow = job.def == JobDefOf.Sow;
            if (!sow && job.def != JobDefOf.Harvest && job.def != JobDefOf.HarvestDesignated) return null;
            string plant = (sow ? job.plantDefToSow : job.targetA.Thing?.def)?.defName;
            if (realm >= 3 && plant == "YJZ_Plant_CloudRice")
                return sow
                    ? "都辟谷了，我还是爱闻稻香。"
                    : "好香。留些米，改天开炉。";
            return plant switch
            {
                "Milira_SunLightFlower" => sow
                    ? "日光花在这儿能长得跟卡利多一样好吗？"
                    : "这日光花的味道，跟家乡一样。",
                "YJZ_Plant_MoonOrchid" => sow
                    ? "等望舒兰开花，我要画一张。"
                    : "摘完花，手上还留着香味。",
                "YJZ_Plant_CloudRice" => sow
                    ? "先画下种子的样子，发芽了再接着画。"
                    : "这穗稻子真沉。留着当标本吧。",
                _ => null
            };
        }

        internal static string ExchangeNote(Pawn pawn) =>
            ExchangeNoteFor(pawn?.needs?.mood?.thoughts?.memories?.Memories);

        internal static string ExchangeNoteFor(System.Collections.Generic.List<Thought_Memory> memories)
        {
            if (memories == null) return null;
            foreach (var thought in memories)
                if (thought?.def?.defName == "Milira_KnowledgeExchange" && thought.age < 2500)
                    return "刚才聊出了个新思路，赶紧记下来。";
            return null;
        }

        // Rescue and tending both use TargetA. Self-tending has its own voice.
        internal static string CareNote(Job job, Pawn actor, int realm)
        {
            if (job?.def == null || (job.def != JobDefOf.Rescue && job.def != JobDefOf.TendPatient)
                || job.targetA.Thing is not Pawn patient || patient.Dead) return null;
            if (patient == actor)
                return job.def != JobDefOf.TendPatient ? null : realm >= 4
                    ? "不太疼，伤口也得好好处理。"
                    : "放慢呼吸，手就稳了。";
            if (job.def == JobDefOf.Rescue)
                return realm switch
                {
                    5 => "我得走稳点，别颠着伤处。",
                    4 => "路我认得。先把伤者送回去。",
                    3 => "我不累，还能再快点。",
                    2 => "幸好我现在跑得快。",
                    _ => "稳住。先把人带回去。"
                };
            return realm >= 3
                ? "手上再轻一点，别弄疼了。"
                : "动作轻点，慢慢来。";
        }

        internal static string MeditationNote(int realm) => realm switch
        {
            2 => "一呼一吸，灵气正好走完一周天。",
            3 => "这一坐，连时辰都忘了。",
            4 => "金丹自己转着，我正好默练剑招。",
            5 => "神识已绕山一周，我刚吐完一口气。",
            _ => "灵气又跑到小指头去了。"
        };

        internal static string SwordNote(int realm) => realm switch
        {
            2 => "脚下站稳了，剑尖也不晃了。",
            3 => "静下心，听风辨位。",
            4 => "剑都递出去了，我还来得及收住。",
            5 => "心念一动，诛邪就应了。",
            _ => "握住剑，心里就踏实了。"
        };

        internal static string PracticeNote(Job job, int realm, bool forMood = false)
        {
            if (job?.def == null || realm < 1) return null;
            if (job.def == YJZDefOf.YJZ_Breakthrough)
                return realm switch
                {
                    2 => "心神沉下来，紫府渐渐清晰了。",
                    3 => "丹田里那团灵气，快凝成丹了。",
                    4 => "放开神识试试。别急，慢慢来。",
                    _ => "肩放松。照着书上再走一遍气。"
                };
            if (job.def == YJZDefOf.YJZ_Meditate) return MeditationNote(realm);
            if (job.def == CloudTailorDefOf.YJZ_TailorCloudRobe)
                return "腰后放宽一点，展翅就不会夹到羽毛了。";
            if (job.def == JobDefOf.Play_MusicalInstrument &&
                job.targetA.Thing?.def == YJZGuzhengDefOf.YJZ_Building_Guzheng)
                return realm switch
                {
                    5 when forMood => "指下余音未歇，我的神识已追着琴声翻过了几重山。",
                    5 => "弦都停了，耳边还有余音。",
                    4 => "指下弹着这句，心里已听见下一句。",
                    3 => "再弹一遍吧。反正我也不困。",
                    _ => "这段我喜欢，再弹一遍。"
                };
            return null;
        }

        // No new memories, ticking or game RNG. A different activity can change the line
        // without changing which thought the pawn has or how long it lasts.
        internal static string Impression(Pawn pawn, bool forMood = false)
        {
            if (pawn?.Spawned != true || pawn.Dead || pawn.Downed) return null;
            var c = pawn.TryGetComp<CompYunjianziCultivation>();
            if (c?.HasOpenedBoundScroll != true) return null;
            int realm = c.Realm;
            var job = pawn.CurJob;
            string note = CareNote(job, pawn, realm) ?? FieldNote(job, realm) ?? PracticeNote(job, realm, forMood);
            if (note != null) return note;
            if (pawn.Drafted) return c.HoldingZhuxie ? SwordNote(realm) : null;
            var swords = c.WorkArray;
            if (swords?.WorkingThought is string work) return work;

            if (ExchangeNote(pawn) is string exchange) return exchange;
            var story = GameComponent_YunjianziPursuit.Instance;
            if (story?.target != pawn || !story.enabled) return null;
            if (story.companion is Pawn friend && friend.Spawned && !friend.Dead && !friend.Downed &&
                friend.Faction == Faction.OfPlayer && friend.Map == pawn.Map &&
                friend.Position.InHorDistOf(pawn.Position, 3f))
            {
                if (realm >= 5) return "我刚想记一笔，机侍就看过来了。";
                return "机侍在旁边，我能安心一会儿。";
            }
            if (story.finished && story.IsPursuitResidence(pawn.Map))
                return forMood ? "想在门前种棵果树。明年这时候，兴许就能看见它开花了。\n\n……真好。我已经在想明年的事了。"
                    : "这下能安心种棵果树了。";
            return null;
        }
    }

    public sealed partial class CompCloudSwordArray
    {
        internal string WorkingThought
        {
            get
            {
                int now = Find.TickManager.TicksGame;
                if (pair.Assigned && pair.Landed(now) && now - pair.last <= 12)
                {
                    switch (pair.task)
                    {
                        case SwordTask.Mine: return "挖慢点，留心石头里的化石。";
                        case SwordTask.Build:
                        case SwordTask.Repair: return "飞剑扶着这头，我来固定那头。";
                        case SwordTask.Reap: return "飞剑把碍事的叶子都拨开了。";
                        case SwordTask.Craft: return "飞剑帮我压住两头，手就腾出来了。";
                        case SwordTask.Snow: return "一剑就能清出一大片，痛快。";
                        case SwordTask.Clean: return "御剑扫地，倒也挺顺手。";
                        case SwordTask.Dismantle: return "用飞剑拆起来真快。";
                    }
                }
                foreach (var blade in cleaners)
                    if (blade.Assigned && blade.Landed(now))
                        return "飞剑扫到我脚边了。得抬抬脚。";
                return null;
            }
        }
    }
}
#endif
