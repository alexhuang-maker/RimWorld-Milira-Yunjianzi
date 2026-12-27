using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using static Yunjianzi.CompCloudWardrobe;

namespace Yunjianzi
{
    internal sealed partial class RobeWindow
    {
        static readonly Color[] hues={BookInk.Umber,BookInk.Cinnabar,BookInk.Jade,new Color(.43f,.24f,.30f),BookInk.Walnut};
        static readonly string[] schools={"均衡","神机","护体","回灵","剑法"};
        private static Color Accent(int id,Color fallback)=>Insight.For(id)?.dao switch {
            "fire"=>BookInk.Cinnabar, "thunder"=>new Color(.42f,.22f,.36f),
            "water"=>new Color(.14f,.30f,.34f), "wind"=>BookInk.Jade,
            "holy"=>BookInk.Umber, _=>fallback
        };
        static Color Dim(Color c,float alpha){c.a=alpha;return c;}
        private static readonly (string upper,string lower)[] verses={
            ("裁云三万里","披作一身春"),
            ("一线牵北斗","千机应指鸣"),
            ("万刃临身处","青衫不染尘"),
            ("袖中藏日月","吐纳起潮声"),
            ("一剑开天门","星河落人间")
        };

        static void Inscription(Rect area,int school)
        {
            var verse=verses[school];
            Color tint=school==4?rust:hues[school];
            var center=area.center;
            float y=center.y-40;
            BookInk.Light(new Rect(center.x-94,center.y-64,188,128),Dim(tint,.065f));
            BookInk.Rule(new Rect(center.x-64,y,55,1),Dim(tint,.38f));
            BookInk.Rule(new Rect(center.x+9,y,55,1),Dim(tint,.38f));
            CloudBookFrame.Gem(new Vector2(center.x,y),4,tint);
            Label(new Rect(area.x,y+10,area.width,34),string.Join(" ",verse.upper.ToCharArray()),BookInk.Ink,true,GameFont.Medium);
            Label(new Rect(area.x,y+47,area.width,34),string.Join(" ",verse.lower.ToCharArray()),tint,true,GameFont.Medium);
        }

        // Keep the full effect visible even in the narrowest book layout.
        private static void DrawTraits(Rect area,ref Vector2 scroll,RobePath path,IReadOnlyList<int> ids,int limit,bool catalogue,int school)
        {
            if(ids.Count==0){Inscription(area,school);return;}
            float width=area.width-18, textWidth=width-86, height=0;
            var rows=new (int power,string text,float height)[ids.Count];
            var font=Text.Font;
            Text.Font=GameFont.Small;
            for(int i=0;i<ids.Count;i++)
            {
                int id=ids[i],power=catalogue?Insight.Grade(id):path.Power((Stitch)id,limit);
                string text=power<=0 ? "境界不足" : InlineDodge(id) ? Detail(path,id,power) :
                    EffectLines(Explain(id,power),textWidth);
                float rowHeight=Math.Max(46f,Mathf.Ceil(Text.CalcHeight(text,textWidth))+12);
                rows[i]=(power,text,rowHeight);
                height+=rowHeight;
            }
            Text.Font=font;
            BookInk.BeginList(area,ref scroll,new Rect(0,0,width,height));
            float y=0;
            for(int i=0;i<ids.Count;i++)
            {
                int id=ids[i];
                var entry=rows[i];
                var row=new Rect(0,y,width,entry.height);
                y=row.yMax;
                if(y<scroll.y || row.y>scroll.y+area.height)continue;
                BookInk.Rule(new Rect(0,y-1,width,1),Dim(mist,.15f));
                BookInk.Glyph(new Rect(1,row.center.y-11,22,22),BookInk.TraitIcon(id,false));
                Label(new Rect(27,row.y,55,row.height),Titles[id],Accent(id,school==4?jade:hues[RobePath.School(id)]),false,GameFont.Tiny);
                Label(new Rect(84,row.y,textWidth,row.height),entry.text,mist);
                if(entry.power>0 && !InlineDodge(id))TooltipHandler.TipRegion(row,Detail(path,id,entry.power));
            }
            Widgets.EndScrollView();
        }

        static bool InlineDodge(int id)=>Insight.For(id)?.at==Omen.Dodge;

        static void Halo(Rect b,Color color)
        {
            if(Event.current.type!=EventType.Repaint)return;
            float size=Math.Min(b.width,b.height)*.94f;
            Rect ring=new Rect(b.center.x-size/2,b.center.y-size/2,size,size);
            BookInk.Light(ring,Dim(color,.20f));
            BookInk.Rim(ring,Dim(rust,.75f));
            BookInk.Rim(ring.ContractedBy(5),Dim(color,.32f));
            float phase=Time.realtimeSinceStartup*.11f;
            for(int i=0;i<4;i++)
            {
                float a=phase+i*Mathf.PI/2;
                var p=b.center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*size*.48f;
                BookInk.Light(new Rect(p.x-11,p.y-11,22,22),Dim(rust,.5f));
                CloudBookFrame.Gem(p,i%2==0?3.5f:2,rust);
            }
        }
        static void Portrait(Rect r,Texture2D texture,Color accent)
        {
            // A single continuous landscape behind the item; the edges fade into the panel.
            CloudBookFrame.Landscape(r,.36f);
            BookInk.Shade(new Rect(r.x,r.y,r.width,r.height*.24f),Dim(panel,.84f));
            BookInk.Shade(new Rect(r.x,r.yMax-r.height*.31f,r.width,r.height*.31f),Dim(panel,.96f),true);
            Halo(r,accent);
            var keep=GUI.color;
            GUI.color=new Color(0,0,0,.55f);
            Widgets.DrawTextureFitted(new Rect(r.x+2,r.y+4,r.width,r.height),texture,.90f);
            GUI.color=keep;Widgets.DrawTextureFitted(r,texture,.90f);
        }
        static bool SealTile(Rect rect,int i,int id,bool chosen)
        {
            bool hover=Mouse.IsOver(rect);
            Color accent=id==-2?rust:jade;
            BookInk.Shade(rect,Dim(accent,chosen?.16f:hover?.11f:.034f),true);
            BookInk.SelectLine(rect,accent,chosen,hover);
            BookInk.Light(new Rect(rect.center.x-36,rect.y-6,72,59),Dim(accent,chosen?.30f:.14f));
            string path="Yunjianzi/Entities/"+YunjianziEntities.Ids[CompZhuxie.Roles[i]];
            var keep=GUI.color;GUI.color=Color.white;
            // Each boss atlas contains front, side and back views.
            var atlas=ContentFinder<Texture2D>.Get(path);
            float width=Math.Min(rect.width-4,38f*atlas.width/(3f*atlas.height));
            GUI.DrawTextureWithTexCoords(new Rect(rect.center.x-width/2,rect.y+2,width,38),atlas,new Rect(0,0,1f/3f,1f));
            GUI.color=keep;
            Label(new Rect(rect.x,rect.y+40,rect.width,21),CompZhuxie.Lords[i],BookInk.Ink,true);
            Label(new Rect(rect.x,rect.y+61,rect.width,21),id==-2?"◆ 待选":CompZhuxie.SealFor(id).Name,accent,true);
            TooltipHandler.TipRegion(rect,id<0?"查看剑印，三式择一":CompZhuxie.SealFor(id).Description);
            return Widgets.ButtonInvisible(rect);
        }
        private static readonly string[] BreakBefore={"增伤","减伤","冷却","回转","提高","降低","缩短","恢复","回复","增加","额外","消耗","疗伤","修复","转为","造成","延长","充能"};
        // Prefer a clause boundary over detaching a number from its effect.
        internal static string EffectLines(string text,float width)
        {
            if(text.Contains("\n") || Text.CalcSize(text).x<=width)return text;
            for(int i=text.IndexOf('，');i>=0;i=text.IndexOf('，',i+1))
            {
                if(Text.CalcSize(text.Substring(0,i)).x<=width && Text.CalcSize(text.Substring(i+1)).x<=width)
                    return text.Substring(0,i)+"\n"+text.Substring(i+1);
            }
            foreach(var word in BreakBefore)
            {
                int i=text.IndexOf(word,StringComparison.Ordinal);
                if(i>=4 && Text.CalcSize(text.Substring(0,i)).x<=width && Text.CalcSize(text.Substring(i)).x<=width)
                    return text.Insert(i,"\n");
            }
            return text;
        }

        static void Choice(Rect tile,string title,string tag,string detail,Color accent,bool enabled,int glyph,int id=-1)
        {
            bool hover=enabled && Mouse.IsOver(tile);
            var fill=hover ? BookInk.Honey : enabled ? BookInk.Cream : BookInk.Card;
            BookInk.Tablet(tile,fill,Dim(accent,hover?.94f:enabled?.47f:.23f));
            BookInk.Shade(tile.ContractedBy(5),Dim(accent,hover?.12f:.046f));
            if(hover)BookInk.Rule(new Rect(tile.x+12,tile.yMax-2,tile.width-24,2),accent);
            var icon=new Rect(tile.x+12,tile.y+9,41,41);
            BookInk.Light(icon.ExpandedBy(10),Dim(accent,hover?.30f:.15f));
            BookInk.Glyph(icon,glyph,enabled?1f:.72f);
            float left=tile.x+63;
            // When tiny text is disabled the grade uses Small (22px).
            if(InlineDodge(id))
            {
                detail=Insight.For(id).DodgeLines;
                Label(new Rect(left,tile.y+1,55,30),title,BookInk.Ink,false,GameFont.Medium);
                Label(new Rect(tile.xMax-76,tile.y+4,72,25),$"间隔 {Insight.For(id).seconds} 秒",mist,true,GameFont.Tiny);
            }
            else Label(new Rect(left,tile.y+1,tile.width-67,30),title,BookInk.Ink,false,GameFont.Medium);
            Label(new Rect(left,tile.y+31,tile.width-66,23),tag,accent,false,GameFont.Tiny);
            BookInk.Rule(new Rect(tile.x+8,tile.y+54,tile.width-16,1),Dim(accent,.31f));
            Rect body=new Rect(tile.x+11,tile.y+56,tile.width-22,tile.height-61);
            var old=Text.Font;
            Text.Font=GameFont.Small;
            detail=EffectLines(detail,body.width);
            var face=Text.CalcHeight(detail,body.width)>body.height?GameFont.Tiny:GameFont.Small;
            Text.Font=old;
            Label(body,detail,hover?BookInk.Ink:BookInk.Walnut,true,face);
        }
    }
}
