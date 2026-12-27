using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class Window_YunjianziCultivationTree
    {
        private enum Filter { All, Available, Learned }
        private static readonly string[] Filters = { "全部", "可参悟", "已悟" };
        private readonly QuickSearchWidget search = new QuickSearchWidget();
        private readonly List<YunjianziSkillNode> matches = new List<YunjianziSkillNode>();
        private readonly List<string>[] availableSkills = BranchTitles.Select(_ => new List<string>()).ToArray();
        private (int realm, float energy, int learned, string first, string second)? lastState;
        private Vector2 indexScroll;
        private Filter filter;
        private YunjianziSkillNode located;
        private bool showIndex, focusSearch, scrollToNode;

        private static void BookLabel(Rect rect, string text, Color color, bool center=false)
        {
            var anchor = Text.Anchor;
            Text.Anchor = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            GUI.color = color;
            Widgets.Label(rect, text);
            GUI.color = Color.white;
            Text.Anchor = anchor;
        }

        private static bool BookButton(Rect rect, string text, bool enabled=true) =>
            BookInk.ActionButton(rect,text,BookInk.Umber,enabled);

        // Searching or following a prerequisite must never buy a skill or select a path.
        private bool CanLocate(YunjianziSkillNode node)
        {
            string path = BranchPaths[node.Branch];
            return path == null || comp.GatePath(0) == path || comp.GatePath(1) == path ||
                comp.GatePath(comp.DaoPathCapacity - 1) == null;
        }

        private string LockedPathHint() => comp.Realm < 4
            ? "道途已满，金丹境可兼修第二道，也可服道源丹重选。"
            : "道途已满，可服道源丹重选。";

        internal bool Locate(YunjianziSkillNode node)
        {
            if (!CanLocate(node)) return false;
            selectedBranch = node.Branch;
            located = node;
            scrollToNode = true;
            CloseIndex();
            return true;
        }

        // A lesson can change the cost of every other skill at that realm,
        // even a free lesson. Recount on a change, not on every IMGUI pass.
        private void UpdateAvailableSkills()
        {
            var state=(comp.Realm,comp.Energy,comp.LearnedCount,comp.GatePath(0),comp.GatePath(1));
            if (lastState == state) return;
            lastState = state;
            foreach (var list in availableSkills) list.Clear();
            foreach (var node in YunjianziSkills.All)
                if (comp.SkillLockReason(node) == null) availableSkills[node.Branch].Add(node.Label);
        }

        private void OpenIndex()
        {
            showIndex = focusSearch = true;
            RefreshIndex();
        }

        private void CloseIndex()
        {
            if (showIndex) search.Unfocus();
            showIndex = focusSearch = false;
        }

        public override void OnCancelKeyPressed()
        {
            if (!showIndex) { base.OnCancelKeyPressed(); return; }
            CloseIndex();
            Event.current.Use();
        }

        public override void OnAcceptKeyPressed()
        {
            if (!showIndex) { base.OnAcceptKeyPressed(); return; }
            // Return can also commit a Chinese IME candidate. Never learn or close the book here.
            Event.current.Use();
        }

        private void RefreshIndex()
        {
            indexScroll = Vector2.zero;
            ArrangeTabs();
            matches.Clear();
            foreach (var node in YunjianziSkills.All.OrderBy(n => n.Realm).ThenBy(n => Array.IndexOf(tabOrder,n.Branch)))
            {
                if (filter == Filter.Available && comp.SkillLockReason(node) != null) continue;
                if (filter == Filter.Learned && !comp.HasLearned(node.Id)) continue;
                var f = search.filter;
                if (f.Matches(node.Label) || f.Matches(BranchTitles[node.Branch]) ||
                    f.Matches(CompYunjianziCultivation.RealmName(node.Realm)) || f.Matches(node.Description))
                    matches.Add(node);
            }
            search.noResultsMatched = matches.Count == 0;
        }

        private void DrawIndex(Rect r)
        {
            BookInk.Page(r);
            BookInk.Glyph(new Rect(24,13,40,40),15);
            Text.Font = GameFont.Medium;
            BookLabel(new Rect(74,11,156,44),"功法索引",BookInk.Ink);
            Text.Font = GameFont.Small;
            BookLabel(new Rect(202,12,r.width-360,42),"可搜名称、效果、境界或分支。点击条目定位，回到图中再参悟。",BookInk.Walnut);
            if (BookButton(new Rect(r.width-145,16,119,34),"返回功法图")) { CloseIndex(); return; }

            var bar = new Rect(20,68,r.width-40,48);
            Widgets.DrawBoxSolid(bar,BookInk.Wash);
            var field = new Rect(bar.x+10,bar.y+10,Mathf.Min(330,bar.width*.34f),28);
            BookInk.Tablet(field.ExpandedBy(2),BookInk.Walnut,BookInk.Umber);
            var bg=GUI.backgroundColor;
            try { GUI.backgroundColor = BookInk.FieldTint; search.OnGUI(field, RefreshIndex); }
            finally { GUI.backgroundColor = bg; }
            if (focusSearch) { search.Focus(); focusSearch=false; }
            if (!search.filter.Active && !search.CurrentlyFocused())
                BookLabel(new Rect(field.x+36,field.y,field.width-42,28),"名称、效果、境界或分支",BookInk.Card);
            for (int i=0; i<Filters.Length; i++)
            {
                var tab = new Rect(field.xMax+24+i*94,bar.y+4,90,40);
                bool active = (int)filter == i;
                BookInk.SelectLine(tab,BookInk.Cinnabar,active,Mouse.IsOver(tab));
                BookLabel(tab,Filters[i],active ? BookInk.Cinnabar : BookInk.Ink,true);
                if (Widgets.ButtonInvisible(tab)) { filter=(Filter)i; RefreshIndex(); }
            }
            BookLabel(new Rect(bar.xMax-108,bar.y,100,48),$"共 {matches.Count} 项",BookInk.Walnut,true);
            var area = new Rect(20,124,r.width-40,r.height-146);
            Widgets.DrawBoxSolid(area,BookInk.Fade(BookInk.Cream,.64f));
            if (matches.Count == 0)
            {
                string empty = search.filter.Active ? "没有匹配的功法，试试换个词或切换到「全部」。" :
                    "暂无可参悟的功法。切换到「全部」查看所需境界、灵力和前置功法。";
                BookLabel(area,empty,BookInk.Walnut,true);
                return;
            }

            const int height=54;
            var content = new Rect(0,0,area.width-18,Mathf.Max(area.height,matches.Count*height));
            BookInk.BeginList(area,ref indexScroll,content);
            try
            {
                for (int i=0; i<matches.Count; i++)
                {
                    float y = i*height;
                    if (y+height < indexScroll.y || y > indexScroll.y+area.height) continue;
                    if (DrawIndexRow(new Rect(0,y,content.width,height),matches[i])) break;
                }
            }
            finally { Widgets.EndScrollView(); }
        }

        private bool DrawIndexRow(Rect row, YunjianziSkillNode node)
        {
            bool canJump = CanLocate(node), hover = Mouse.IsOver(row);
            bool learned = comp.HasLearned(node.Id);
            string reason = comp.DescribeSkillLock(node,out var blocker,out _);
            int cost = learned ? 0 : comp.SkillCost(node);
            string status = !canJump ? "道途已满" : learned ? "已悟" : reason != null ? blocker :
                cost == 0 ? "免费参悟" : $"可悟 · {cost} 灵力";
            var tone = learned ? BookInk.Jade : reason == null ? BookInk.Cinnabar : BookInk.Walnut;
            if (hover) Widgets.DrawBoxSolid(row,BookInk.Fade(tone,.10f));
            BookInk.Rule(new Rect(10,row.yMax-1,row.width-20,1),BookInk.Fade(BookInk.Walnut,.19f));
            BookInk.IconSeal(new Rect(13,row.y+9,36,36), SkillGlyph(node), tone, 1f, CraftProduct(node)?.uiIcon);
            BookLabel(new Rect(61,row.y,127,54),node.Label,BookInk.Ink);
            BookLabel(new Rect(190,row.y,60,54),CompYunjianziCultivation.RealmName(node.Realm),BookInk.Walnut);
            BookLabel(new Rect(250,row.y,138,54),BranchTitles[node.Branch],BookInk.Walnut);
            float width = row.width - 614;
            BookLabel(new Rect(390,row.y,width,54), Summary(node,width-6), BookInk.Walnut);
            BookLabel(new Rect(row.xMax-215,row.y,138,54),status,tone,true);
            BookLabel(new Rect(row.xMax-75,row.y,70,54),canJump ? "定位" : "已锁",canJump ? BookInk.Jade : BookInk.FadedInk,true);
            if (hover)
            {
                string hint = !canJump ? LockedPathHint() : !learned ? reason : null;
                TooltipHandler.TipRegion(row,(hint == null ? "" : hint+"\n\n")+NodeTip(node,learned,cost));
            }
            return canJump && Widgets.ButtonInvisible(row) && Locate(node);
        }

        private string Summary(YunjianziSkillNode node, float width)
        {
            string text=node.Description;
            // A match can be several paragraphs into an artifact description.
            int hit=search.filter.Active ? text.IndexOf(search.filter.Text.Trim(),StringComparison.InvariantCultureIgnoreCase) : -1;
            int start=hit>0 ? Math.Max(text.LastIndexOf('\n',hit)+1,hit-5) : 0;
            int end=text.IndexOf('\n',start);
            string line=end<0 ? text.Substring(start) : text.Substring(start,end-start);
            if(start>0 && text[start-1]!='\n') line="…"+line;
            return line.Truncate(width);
        }
    }
}
