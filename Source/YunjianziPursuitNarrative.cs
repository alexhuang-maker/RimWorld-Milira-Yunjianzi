using System.Linq;
using RimWorld;
using Verse;

namespace Yunjianzi
{
    public sealed partial class GameComponent_YunjianziPursuit
    {
        private bool narrativeRefreshed;
        private bool spaceUnavailableNotified;

        internal static string QuestBody(int index)
        {
            if (Instance.Cleared(index))
                return index == 4 ? Instance.FinalLetter() : Names[index] + "已毁，魔神借此追踪云间子的邪引已断。";
            bool arrived = Instance.nodes.Any(n => n.index == index && n.arrivalSeen);
            return Text((arrived ? "Arrival" : "Node") + index) + "\n\n" + Text("Tactics" + index)
                + "\n\n" + Text(Instance.IsSurface(index) ? "SurfaceTask" : "SpaceTask")
                + "\n" + Text("TaskInstructions");
        }

        private static string DiscoveryTitle(int index) => "发现" + Names[index];
        private string DiscoveryBody(int index)
        {
            // The first site in each chapter depends on the saved itinerary.
            string chapter = index == Route[0] ? Text("Reveal") : index == Route[2] ? Text("Space") : null;
            return (chapter == null ? "" : chapter + "\n\n") + Text("Node" + index)
                + "\n\n【任务】" + QuestTitle(index) + "，斩断此地的邪引。"
                + "\n" + Text(IsSurface(index) ? "SurfaceTask" : "SpaceTask");
        }

        // The first discovery in each chapter doubles as the chapter letter.
        // Send it only after a site exists so both navigation buttons work.
        private void AnnounceDiscovery(YunjianziNodeState node, bool orbit)
        {
            if (orbit) spaceRevealed = true;
            else revealed = true;
            Find.LetterStack.ReceiveLetter(DiscoveryTitle(node.index), DiscoveryBody(node.index), LetterDefOf.NeutralEvent,
                new LookTargets(node.site), quest: node.quest);
        }

        private bool Witnessing(YunjianziNodeState node) =>
            node?.site != null && target?.Spawned == true && !target.Dead && !target.Downed
            && target.Faction == Faction.OfPlayer && target.Map?.Parent == node.site;

        private const string DistantTombVictory = "葬星碑庭已毁，碑上的字迹随阵法一同消散。";

        private void TryAnnounceArrival()
        {
            if (target?.Spawned != true || target.Dead || target.Downed || target.Faction != Faction.OfPlayer) return;
            var parent = target.Map?.Parent;
            if (parent is not (YunjianziSurfaceNodeSite or YunjianziSpaceNodeSite)) return;
            var node = State(parent);
            if (node == null || node.complete || node.arrivalSeen) return;

            node.arrivalSeen = true;
            if (node.quest != null) node.quest.description = QuestBody(node.index);
            string scene = Text("Arrival" + node.index);
            target.TryGetComp<CompYunjianziCultivation>()?.RememberMoment(scene);
            Find.LetterStack.ReceiveLetter("抵达·" + Names[node.index], ArrivalBody(node.index), LetterDefOf.NeutralEvent,
                new LookTargets(target), quest: node.quest);
        }

        private static string ArrivalBody(int index) => Text("Arrival" + index) + "\n\n" + Text("Tactics" + index);

        public string ProgressText(int index)
        {
            // Derive progress from saved completion states, never from damage or letters.
            var completed = nodes.Where(n => n.complete && n.index >= 0 && n.index < Names.Length)
                .Select(n => n.index).Distinct().ToList();
            bool surface = IsSurface(index);
            int count = completed.Count(i => IsSurface(i) == surface);
            return $"{(surface ? "地表" : "天外")} {count}/{(surface ? 2 : 3)}　·　已拔除 {completed.Count}/{Names.Length} 处节点";
        }

        private string FinalLetter()
        {
            return Text("Final") + "\n\n" + Text("EpilogueTitle") + "\n\n" + Text("Epilogue")
                + "\n\n【行程】五处节点尽毁，邪物追杀结束。";
        }

        // Only upgrade known pending notices. Preserve the original warning's
        // countdown rather than calculating a new deadline when loading a save.
        private static void RefreshTrackingLetter(ChoiceLetter letter, string label)
        {
            string key = label switch
            {
                "一缕邪气" => "EarlyWarning", "陌生的气息" => "LateWarning",
                "冰冷的视线" => "EarlyLock", "驻地已暴露" => "LateLock",
                "它还认得路" => "EarlyReminder", "追兵又来了" => "LateReminder",
                "总算清静了" => "EarlyMove", "暂避追踪" => "LateMove",
                _ => null
            };
            if (key == null) return;
            string body = letter.Text.ToString();
            if (!body.Contains("【追踪】")) return;
            int time = body.IndexOf("距驻地暴露还剩", System.StringComparison.Ordinal);
            letter.Label = Text(key + "Title");
            letter.Text = Text(key) + (time >= 0 ? "\n\n" + body.Substring(time) : "");
        }

        public override void LoadedGame()
        {
            base.LoadedGame();
            RefreshNarrative();
        }

        internal void RefreshNarrative()
        {
            if (narrativeRefreshed) return;
            narrativeRefreshed = true;
            // Existing quests store their original prose in the save; refresh presentation only.
            foreach (var node in nodes.Where(n => n.quest != null && n.index >= 0 && n.index < Names.Length))
            {
                node.quest.name = QuestTitle(node.index);
                node.quest.description = QuestBody(node.index);
            }

            // Refresh only pending story letters. Never replay events or edit archive-only entries.
            if (!enabled || Find.LetterStack == null) return;
            foreach (var letter in Find.LetterStack.LettersListForReading.OfType<ChoiceLetter>())
            {
                if (letter.lookTargets == null) continue;
                var look = letter.lookTargets.PrimaryTarget;
                string label = letter.Label.ToString();
                if (letter.def == LetterDefOf.PositiveEvent && look.Thing == target && target != null &&
                    (label == "承名完成" || label == "名字中间，添了三个字" || label == "A Name Bestowed" || label == "A name between two names"))
                {
                    letter.Label = "YJZ_InheritanceTitle".Translate();
                    letter.Text = "YJZ_InheritanceBody".Translate();
                    continue;
                }
                if (letter.def != LetterDefOf.NeutralEvent) continue;
                if (target != null && look.Thing == target)
                {
                    if (letter.quest != null)
                    {
                        var visit = nodes.FirstOrDefault(n => n.quest == letter.quest && n.arrivalSeen);
                        if (visit != null && visit.index >= 0 && visit.index < Names.Length && label == "抵达·" + Names[visit.index])
                            letter.Text = ArrivalBody(visit.index);
                    }
                    else if (label == "找到你了" && letter.Text.ToString().StartsWith("那阵敲击又来了"))
                    {
                        letter.Label = Text("RevealTitle");
                        letter.Text = Text("Reveal");
                    }
                    else if (finished && (label == "一剑问天" ||
                        (label == "归期自定" && letter.Text.ToString().Contains("魔神还在界外"))))
                    {
                        letter.Label = Text("FinalTitle");
                        letter.Text = FinalLetter() + "\n\n" + ProgressText(4);
                    }
                    else RefreshTrackingLetter(letter, label);
                    continue;
                }

                if (look.WorldObject is not (YunjianziSurfaceNodeSite or YunjianziSpaceNodeSite)) continue;
                var node = nodes.FirstOrDefault(n => n.site == look.WorldObject);
                if (node?.quest == null || node.index < 0 || node.index >= Names.Length ||
                    (letter.quest != null && letter.quest != node.quest)) continue;
                string body = letter.Text.ToString().Replace("\r\n", "\n");
                if (label == "云中仙途·" + Names[node.index] || label == DiscoveryTitle(node.index))
                {
                    letter.Label = DiscoveryTitle(node.index);
                    letter.Text = DiscoveryBody(node.index);
                    letter.quest = node.quest;
                }
                else if (label == "节点半毁·守护者将临" || label == "节点惊动·第一波袭击")
                {
                    var notice = DefenseNotice(node.index, label == "节点半毁·守护者将临", !body.StartsWith("裂缝里多了一道影子"));
                    letter.Label = notice.title;
                    letter.Text = notice.body;
                }
                else if (node.complete && node.index != 4 && label == Names[node.index] + "已毁")
                {
                    // Keep the route and progress as recorded at the time of the victory.
                    int guide = body.IndexOf("【行程】", System.StringComparison.Ordinal);
                    if (guide > 0 && !body.StartsWith(DistantTombVictory))
                        letter.Text = Text("Cleared" + node.index) + "\n\n" + body.Substring(guide);
                }
            }
        }
    }
}
