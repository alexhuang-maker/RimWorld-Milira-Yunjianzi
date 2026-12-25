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

        private static readonly Color Jade = new Color(.57f,.93f,.85f);
        private static readonly Color Gold = new Color(1f,.83f,.52f);
        private static readonly Color Muted = new Color(.51f,.61f,.61f);
        private static readonly Color Blue = new Color(.56f,.77f,1f);
        private static readonly Color Ink = new Color(.021f,.066f,.078f);
        private enum Page { None, Skills, Equipment }
        private Page clicked;

        public GizmoYunjianziCultivation() { Order = -100f; }
        public override float GetWidth(float maxWidth) => Mathf.Min(316f,maxWidth);

        // The two controls share the same grid cell, but have independent hit targets.
        internal static Rect EntryRect(Rect panel,bool equipment)
        {
            float cell = Mathf.Min(54f,(panel.width-18f)*.18f);
            return new Rect(panel.x+6+(equipment?cell+4:0),panel.y+6,equipment?cell*1.60f:cell,panel.height-12);
        }
        private bool CanOpen(Page page)
        {
            var pawn=comp?.Pawn;
            if(pawn==null || pawn.Dead || comp.Realm<=0 || !comp.IsYunjianzi)return false;
            return page==Page.Skills ? comp.HasOpenedBoundScroll :
                page==Page.Equipment && pawn.Spawned && pawn.Faction==Faction.OfPlayer;
        }
        public override void ProcessInput(Event ev)
        {
            Page target=clicked;
            clicked=Page.None;
            if(!CanOpen(target))return;
            if(Find.WindowStack.Windows.Any(w=>w is RobeWindow || w is Window_YunjianziCultivationTree))return;
            if(target==Page.Skills)Find.WindowStack.Add(new Window_YunjianziCultivationTree(comp));
            else Find.WindowStack.Add(new RobeWindow(comp,comp.WornRobe));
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
                Widgets.DrawBoxSolid(outer,Ink);
                CloudBookFrame.Landscape(outer,.39f);
                BookInk.Shade(outer,BookInk.Fade(BookInk.Dark,.93f),true);
                CloudBookFrame.Frame(outer,BookInk.Brass,11,.48f);
                var skills=EntryRect(outer,false);
                var equipment=EntryRect(outer,true);
                var robe=comp.WornRobe;
                bool owned=CanOpen(Page.Equipment);
                var choices=owned?new BookChoices(comp,robe):default;
                DrawEntry(skills,Page.Skills,YunjianziSkills.BookTitle,Jade,choices);
                DrawEntry(equipment,Page.Equipment,RobeWindow.BookTitle,Gold,choices);
                if(Mouse.IsOver(skills))
                    TooltipHandler.TipRegion(skills,comp.HasOpenedBoundScroll ?
                        YunjianziSkills.BookTitle+"\n翻阅各脉功法，消耗灵力参悟剑诀与道术。" :
                        YunjianziSkills.BookTitle+"尚未开启\n请先研读前代留下的《问道录》。");
                if(Mouse.IsOver(equipment))
                {
                    string tip=owned ? RobeWindow.BookTitle+"    ·    左为道袍，右为诛邪\n"+
                        $"当前可选    道袍 {choices.Robe}    诛邪 {choices.Sword}\n\n"+
                        choices.RobeTip(robe)+"\n\n"+choices.SwordTip
                        : RobeWindow.BookTitle+"仅供己方在场的云间子使用。";
                    TooltipHandler.TipRegion(equipment,tip);
                }
                DrawStatus(new Rect(equipment.xMax+8f,outer.y+6f,outer.xMax-equipment.xMax-19f,63f));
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
            if(!enabled)tint=Muted;
            GUI.color=Color.white;
            BookInk.SelectLine(box,tint,false,hover);
            BookInk.Rule(new Rect(box.x,box.y+40,box.width,1),BookInk.Fade(tint,.39f));
            if(page==Page.Skills){
                BookInk.Glyph(new Rect(box.center.x-17,box.y+3,34,34),15,enabled?1f:.44f);
            }else{
                float size=Mathf.Clamp(box.width-42f,24f,41f);
                var mirror=new Rect(box.center.x-size/2,box.y+20-size/2,size,size);
                Widgets.DrawTextureFitted(mirror,BookInk.Mirror,1f,enabled?1f:.48f);
                float side=Mathf.Min(19f,(box.width-size)*.5f-1f);
                CountBadge(new Rect(box.x+1,box.y+12,side,side),Jade,choices.Robe);
                CountBadge(new Rect(box.xMax-side-1,box.y+12,side,side),Gold,choices.Sword);
            }
            var label=new Rect(box.x+1,box.yMax-21,box.width-2,20);
            BookInk.Light(label,BookInk.Fade(Ink,.6f));
            GUI.color=hover?Color.white:tint;
            Text.Font=GameFont.Small;
            Widgets.Label(label,title);
            Text.Font=GameFont.Tiny;
            GUI.color=Color.white;
            Widgets.DrawBoxSolid(new Rect(box.xMax+1,box.y+5,1,box.height-10),BookInk.Fade(tint,.2f));
            if(enabled&&Widgets.ButtonInvisible(box))clicked=page;
        }
        private static void CountBadge(Rect tag,Color tint,int count)
        {
            BookInk.Disc(tag,Ink);
            BookInk.Rim(tag,BookInk.Fade(tint,count>0?.9f:.32f));
            GUI.color=count>0?tint:Muted;
            Widgets.Label(tag,count.ToString());
            GUI.color=Color.white;
        }

        private void DrawStatus(Rect area)
        {
            Rect header=new Rect(area.x,area.y,area.width,19f);
            BookInk.RealmRow(header,comp.Realm,Gold,compact:true);
            GUI.color=Color.white;
            Text.Anchor=TextAnchor.MiddleCenter;
            if(Mouse.IsOver(header))
                TooltipHandler.TipRegion(header,comp.RealmTip(inBook:false));
            float energy=comp.Energy,maximum=comp.EnergyMax,cap=comp.RealmEnergyCap;
            float shield=comp.Shield,shieldMax=comp.ShieldMax;
            var energyRect=new Rect(area.x,area.y+22f,area.width,17f);
            var shieldRect=new Rect(area.x,area.y+43f,area.width,17f);
            string info="灵 "+CompactNumber(energy)+"/"+CompactNumber(maximum);
            string practice="修 "+CompactNumber(maximum)+"/"+CompactNumber(cap);
            DrawBar(energyRect,energy/Mathf.Max(maximum,1f),energy<=maximum*.2f?Gold:Jade,info,practice);
            if(Mouse.IsOver(energyRect))
                TooltipHandler.TipRegion(energyRect,$"灵力 {energy:0.##} / {maximum:0.##}    修为 {maximum:0.##} / {cap:0.##}\n满灵静修、灵气丹与有效击杀均可增长修为。\n"+comp.SpiritTip+"\n"+comp.PracticeTip()+comp.ZuowangTip+comp.MedicineTip+comp.RecentCueTip);
            if(shieldMax>0)
            {
                DrawBar(shieldRect,shield/shieldMax,Blue,"剑罡  "+CompactNumber(shield)+" / "+CompactNumber(shieldMax),"");
                if(Mouse.IsOver(shieldRect))
                    TooltipHandler.TipRegion(shieldRect,$"剑罡 {shield:0.##} / {shieldMax:0.##}\n剑罡随境界自然壮大，可替云间子承受来袭之力。装备云海剑匣时，上限提高50%，单次受伤不超过100点。剑罡每损失最大值的三分之一，还会爆发剑气伤敌并将其推开。参悟「剑罡卫形」可再使上限提高50%，并将重聚速度提升至三倍。");
            }
        }

        private static void DrawBar(Rect rect,float fill,Color tint,string label,string extra)
        {
            Widgets.DrawBoxSolid(rect,BookInk.Fade(Ink,.76f));
            float width=rect.width*Mathf.Clamp01(fill);
            if(width>0)
            {
                Widgets.DrawBoxSolid(new Rect(rect.x,rect.y,width,rect.height),new Color(tint.r,tint.g,tint.b,.19f));
                Widgets.DrawBoxSolid(new Rect(rect.x,rect.yMax-2f,width,2f),tint);
            }
            if(extra.Length>0 && Text.CalcSize(label+"   "+extra).x<=rect.width)label+="   "+extra;
            Widgets.Label(new Rect(rect.x,rect.y-1f,rect.width,rect.height),label);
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
