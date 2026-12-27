using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    [StaticConstructorOnStartup]
    public sealed class GizmoYunjianziCultivation : Gizmo
    {
        public CompYunjianziCultivation comp;

        private enum Page { None, Skills, Equipment, Pills }
        private Page clicked;

        public GizmoYunjianziCultivation() { Order = -100f; }
        public override float GetWidth(float maxWidth) => Mathf.Min(370f,maxWidth);

        // The three controls share one grid cell with independent hit targets.
        internal static Rect EntryRect(Rect panel,bool equipment)
        {
            float cell = Mathf.Min(54f,Mathf.Floor((panel.width-18f)*.155f));
            return new Rect(panel.x+6+(equipment?cell+4:0),panel.y+6,equipment?Mathf.Floor(cell*1.5f):cell,panel.height-12);
        }
        internal static Rect PillRect(Rect panel)
        {
            var equipment=EntryRect(panel,true);
            return new Rect(equipment.xMax+4,equipment.y,EntryRect(panel,false).width-4,equipment.height);
        }
        private bool CanOpen(Page page)
        {
            var pawn=comp?.Pawn;
            if(pawn==null || pawn.Dead || comp.Realm<=0 || !comp.IsYunjianzi)return false;
            if(page==Page.Pills)return PillCase.CanOpen(pawn);
            return page==Page.Skills ? comp.HasOpenedBoundScroll :
                page==Page.Equipment && pawn.Spawned && pawn.Faction==Faction.OfPlayer;
        }
        public override void ProcessInput(Event ev)
        {
            Page target=clicked;
            clicked=Page.None;
            if(!CanOpen(target))return;
            if(Find.WindowStack.Windows.Any(w=>w is RobeWindow or Window_YunjianziCultivationTree or PillCaseWindow))return;
            if(target==Page.Skills)Find.WindowStack.Add(new Window_YunjianziCultivationTree(comp));
            else if(target==Page.Pills)Find.WindowStack.Add(new PillCaseWindow(comp));
            else Find.WindowStack.Add(RobeWindow.OpenBook(comp));
        }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft,float maxWidth,GizmoRenderParms parms)
        {
            var outer=new Rect(topLeft.x,topLeft.y,GetWidth(maxWidth),Gizmo.Height);
            var originalColor=GUI.color;
            var originalFont=Text.Font;
            var originalAnchor=Text.Anchor;
            bool originalWrap=Text.WordWrap;
            clicked=Page.None;
            try
            {
                GUI.color=Color.white;
                Text.Anchor=TextAnchor.MiddleCenter;
                Text.Font=GameFont.Tiny;
                Text.WordWrap=false;
                BookInk.Strip(outer);
                var skills=EntryRect(outer,false);
                var equipment=EntryRect(outer,true);
                var pills=PillRect(outer);
                var robe=comp.WornRobe;
                bool owned=CanOpen(Page.Equipment);
                var choices=owned?new BookChoices(comp,robe):default;
                DrawEntry(skills,Page.Skills,YunjianziSkills.BookTitle,BookInk.Jade,choices);
                DrawEntry(equipment,Page.Equipment,RobeWindow.BookTitle,BookInk.Cinnabar,choices);
                DrawEntry(pills,Page.Pills,"丹匣",BookInk.Jade,choices);
                TooltipHandler.TipRegion(pills,CanOpen(Page.Pills) ?
                    "随身丹匣\n服用丹药，调整平时随身携带的数量。" : "开卷后可在地图上使用随身丹匣。");
                if(Mouse.IsOver(skills))
                    TooltipHandler.TipRegion(skills,comp.HasOpenedBoundScroll ?
                        YunjianziSkills.BookTitle+"\n翻阅各脉功法，消耗灵力参悟剑诀与道术。" :
                        YunjianziSkills.BookTitle+"尚未开启\n请先研读前代留下的《问道录》。");
                if(Mouse.IsOver(equipment))
                    TooltipHandler.TipRegion(equipment,owned ?
                        RobeWindow.BookTitle+"\n"+choices.RobeTip(robe)+"\n"+choices.SwordTip+
                        (choices.Robe==0 && choices.Sword>0 ? "\n点击直接查看待选剑法或剑印。" : "") :
                        RobeWindow.BookTitle+"\n仅供己方在场的云间子使用。");
                DrawStatus(new Rect(pills.xMax+8f,outer.y+5f,outer.xMax-pills.xMax-17f,outer.height-10f));
            }
            finally
            {
                GUI.color=originalColor;
                Text.Font=originalFont;
                Text.Anchor=originalAnchor;
                Text.WordWrap=originalWrap;
            }
            if(clicked!=Page.None)return new GizmoResult(GizmoState.Interacted,Event.current);
            return new GizmoResult(Mouse.IsOver(outer)?GizmoState.Mouseover:GizmoState.Clear);
        }
        private void DrawEntry(Rect box,Page page,string title,Color tint,BookChoices choices)
        {
            bool enabled=CanOpen(page),hover=enabled&&Mouse.IsOver(box);
            if(!enabled)tint=BookInk.FadedInk;
            GUI.color=Color.white;
            BookInk.SelectLine(box,tint,false,hover);
            BookInk.Rule(new Rect(box.x,box.y+40,box.width,1),BookInk.Fade(tint,.39f));
            var icon=page switch {
                Page.Skills=>YunjianziUtilityTextures.WayBook,
                Page.Pills=>YunjianziUtilityTextures.PillCase,
                _=>YunjianziUtilityTextures.TreasureMirror
            };
            float size=Mathf.Min(38f,box.width-2f);
            Widgets.DrawTextureFitted(new Rect(Snap(box.center.x-size/2),Snap(box.y+1),size,size),icon,1f,enabled?1f:.44f);
            if(page==Page.Equipment){
                float side=Mathf.Min(19f,(box.width-size)*.5f-1f);
                CountBadge(new Rect(box.x+1,box.y+12,side,side),BookInk.Jade,choices.Robe);
                CountBadge(new Rect(box.xMax-side-1,box.y+12,side,side),BookInk.Cinnabar,choices.Sword);
            }
            var label=new Rect(box.x+1,box.yMax-21,box.width-2,20);
            GUI.color=hover?BookInk.Ink:tint;
            Text.Font=GameFont.Small;
            Widgets.Label(label,title);
            Text.Font=GameFont.Tiny;
            GUI.color=Color.white;
            Widgets.DrawBoxSolid(new Rect(box.xMax+1,box.y+5,1,box.height-10),BookInk.Fade(tint,.2f));
            if(enabled&&Widgets.ButtonInvisible(box))clicked=page;
        }
        private static void CountBadge(Rect tag,Color tint,int count)
        {
            if(count<=0 || tag.width<=0)return;
            BookInk.Disc(tag,tint);
            GUI.color=BookInk.Cream;
            Widgets.Label(tag,count.ToString());
            GUI.color=Color.white;
        }

        private static float Snap(float pos)=>Mathf.Round(pos*Prefs.UIScale)/Prefs.UIScale;

        private void DrawStatus(Rect area)
        {
            // A steady cream ground keeps numerals legible at every fill level.
            Text.Font=GameFont.Small;
            Widgets.DrawBoxSolid(area,BookInk.Cream);
            float step=area.height/3f;
            Rect Row(int i)=>Rect.MinMaxRect(Snap(area.x),Snap(area.y+i*step),Snap(area.xMax),Snap(area.y+(i+1)*step));
            var header=Row(0);
            float energy=comp.Energy,maximum=comp.EnergyMax,cap=comp.RealmEnergyCap;
            DrawBar(header,maximum,cap,BookInk.Cinnabar,comp.RealmLabel+" · 修为");
            if(Mouse.IsOver(header))
                TooltipHandler.TipRegion(header,comp.RealmTip(inBook:false));
            float shield=comp.Shield,shieldMax=comp.ShieldMax;
            var energyRect=Row(1);
            var shieldRect=Row(2);
            DrawBar(energyRect,energy,maximum,energy<=maximum*.2f?BookInk.Cinnabar:BookInk.Jade,"灵力");
            if(Mouse.IsOver(energyRect))
                TooltipHandler.TipRegion(energyRect,$"灵力 {energy:0.##} / {maximum:0.##}    修为 {maximum:0.##} / {cap:0.##}\n满灵静修、灵气丹与有效击杀均可增长修为。\n"+comp.SpiritTip+"\n"+comp.PracticeTip()+comp.ZuowangTip+comp.MedicineTip+comp.RecentCueTip);
            if(shieldMax>0)
            {
                DrawBar(shieldRect,shield,shieldMax,BookInk.Umber,"剑罡");
                if(Mouse.IsOver(shieldRect))
                    TooltipHandler.TipRegion(shieldRect,$"剑罡 {shield:0.##} / {shieldMax:0.##}\n剑罡随境界自然壮大，可替云间子承受来袭之力。装备云海剑匣时，上限提高50%，单次受伤不超过100点。剑罡每损失最大值的三分之一，还会爆发剑气伤敌并将其推开。参悟「剑罡卫形」可再使上限提高50%，并将重聚速度提升至三倍。\n\n子弹闪避率 {YJZBulletDodge.Chance(comp.Pawn):P0}（取近战闪避率）\n清醒且未倒地、未眩晕时，敌方直射子弹先判定闪避。成功时不消耗护盾或拦截次数，并触发闪避词条。爆炸及高抛弹药除外。");
            }
        }

        private static void DrawBar(Rect rect,float value,float max,Color tint,string title)
        {
            float trackY=Snap(rect.yMax-2f);
            var track=Rect.MinMaxRect(rect.x,trackY,rect.xMax,rect.yMax);
            Widgets.DrawBoxSolid(track,BookInk.AgedPaper);
            track.width=Snap(track.width*Mathf.Clamp01(value/Mathf.Max(1,max)));
            if(track.width>0)Widgets.DrawBoxSolid(track,tint);
            string numbers=CompactNumber(value)+" / "+CompactNumber(max);
            float room=rect.width-8f-Text.CalcSize(numbers).x;
            if(Text.CalcSize(title).x>room && title.Length>2)title=title.Substring(0,2);
            if(Text.CalcSize(title).x>room)numbers=CompactNumber(value)+"/"+CompactNumber(max);
            var text=new Rect(rect.x+2,Snap((rect.y+trackY-Text.LineHeight)*.5f),rect.width-4,Text.LineHeight);
            Text.Anchor=TextAnchor.MiddleLeft;
            GUI.color=tint;
            Widgets.Label(text,title);
            Text.Anchor=TextAnchor.MiddleRight;
            GUI.color=BookInk.Ink;
            Widgets.Label(text,numbers);
            GUI.color=Color.white;
        }

        private static string CompactNumber(float value)
        {
            float absolute=Mathf.Abs(value);
            if(absolute>=1000000f)return (value/1000000f).ToString("0.##")+"m";
            if(absolute>=1000f)return (value/1000f).ToString("0.##")+"k";
            return value.ToString(absolute>=100f?"0":"0.#");
        }
    }
}
