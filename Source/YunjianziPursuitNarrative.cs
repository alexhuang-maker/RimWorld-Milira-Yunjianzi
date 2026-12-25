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
            bool arrived = Instance.nodes.Any(n => n.index == index && n.arrivalSeen);
            return Text((arrived ? "Arrival" : "Node") + index) + "\n\n" + Text("Tactics" + index)
                + "\n\n" + Text(Instance.IsSurface(index) ? "SurfaceTask" : "SpaceTask")
                + "\n" + Text("TaskInstructions");
        }

        // The first discovery in each chapter doubles as the chapter letter.
        // Send it only after a site exists so both navigation buttons work.
        private void AnnounceDiscovery(YunjianziNodeState node, bool orbit)
        {
            string key = "Node" + node.index;
            if (!orbit && !revealed) { revealed = true; key = "Reveal"; }
            if (orbit && !spaceRevealed) { spaceRevealed = true; key = "Space"; }
            Find.LetterStack.ReceiveLetter(QuestTitle(node.index), Text(key), LetterDefOf.NeutralEvent,
                new LookTargets(node.site), quest: node.quest);
        }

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
            Find.LetterStack.ReceiveLetter("抵达·" + Names[node.index], scene, LetterDefOf.NeutralEvent,
                new LookTargets(target), quest: node.quest);
        }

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
                if (letter.def != LetterDefOf.NeutralEvent || letter.lookTargets == null) continue;
                var look = letter.lookTargets.PrimaryTarget;
                string label = letter.Label.ToString();
                if (target != null && look.Thing == target)
                {
                    if (letter.quest != null)
                    {
                        var visit = nodes.FirstOrDefault(n => n.quest == letter.quest && n.arrivalSeen);
                        if (visit != null && visit.index >= 0 && visit.index < Names.Length && label == "抵达·" + Names[visit.index])
                            letter.Text = Text("Arrival" + visit.index);
                    }
                    else if (label == "找到你了" && letter.Text.ToString().StartsWith("那阵敲击又来了"))
                    {
                        letter.Label = Text("RevealTitle");
                        letter.Text = Text("Reveal");
                    }
                    else if (finished && label == "归期自定" && letter.Text.ToString().Contains("魔神还在界外"))
                    {
                        letter.Label = Text("FinalTitle");
                        letter.Text = FinalLetter() + "\n\n" + ProgressText(4);
                    }
                    continue;
                }

                if (look.WorldObject is not (YunjianziSurfaceNodeSite or YunjianziSpaceNodeSite)) continue;
                var node = nodes.FirstOrDefault(n => n.site == look.WorldObject);
                if (node?.quest == null || node.index < 0 || node.index >= Names.Length ||
                    (letter.quest != null && letter.quest != node.quest)) continue;
                string body = letter.Text.ToString().Replace("\r\n", "\n");
                if (label == QuestTitle(node.index))
                {
                    // Chapter letters share the site label and link but have their own text.
                    if (body.StartsWith("地上两座邪阵已破")) letter.Text = Text("Space");
                    else if (body != Text("Reveal").Replace("\r\n", "\n") && body != Text("Space").Replace("\r\n", "\n"))
                        letter.Text = Text("Node" + node.index);
                    letter.quest = node.quest;
                }
                else if (node.complete && node.index != 4 && label == Names[node.index] + "已毁")
                {
                    // Keep the route and progress as recorded at the time of the victory.
                    int guide = body.IndexOf("【行程】", System.StringComparison.Ordinal);
                    if (guide > 0) letter.Text = Text("Cleared" + node.index) + "\n\n" + body.Substring(guide);
                }
            }
        }
    }
}
