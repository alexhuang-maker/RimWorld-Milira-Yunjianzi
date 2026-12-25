using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // A seal is one decision, even though three offers are presented.
    // Count the equipped cut, never the currently previewed cut.
    internal readonly struct BookChoices
    {
        internal readonly int Threads, Techniques, Seals;
        internal readonly bool CanWeave, CanStudy, HasSeals;
        internal int Robe => CanWeave ? Threads : 0;
        internal int Sword => CanStudy ? Techniques + Seals : 0;
        internal static int Left(RobePath path,int limit) =>
            path==null ? 0 : Mathf.Max(0,Mathf.Min(limit,path.Level)-path.picks.Count);

        internal BookChoices(CompYunjianziCultivation c,CompCloudWardrobe robe)
        {
            var sword=c.Blade;
            int limit=c.Realm*10;
            Threads=Left(robe?.Active,limit)+(robe?.Active.Washing==true?1:0);
            Techniques=Left(sword?.path,limit);
            int n=0;
            HasSeals=false;
            if(sword!=null)foreach(int slot in sword.slots){if(slot!=-1)HasSeals=true;if(slot==-2)n++;}
            Seals=n;
            CanWeave=robe?.CanUse(c.Pawn)==true;
            CanStudy=sword?.CanLearn==true;
        }
        internal string RobeTip(CompCloudWardrobe robe) => robe==null ? "道袍  ·  尚未穿戴" :
            $"{CompCloudWardrobe.Names[robe.Cut]}  ·  待选衣纹 {Threads} 条"+(robe.Active.Washing?"  ·  洗纹待定":"");
        internal string SwordTip => $"诛邪  ·  待选剑法 {Techniques} 条"+(HasSeals?$"  ·  剑印 {Seals} 枚":"")+
            (CanStudy?"":"  ·  未持剑");
    }

    [StaticConstructorOnStartup]
    internal static class CloudBookFrame
    {
        private static readonly Texture2D Peaks=ContentFinder<Texture2D>.Get("Yunjianzi/UI/CloudPeaks");
        private static readonly Texture2D Arts=ContentFinder<Texture2D>.Get("Yunjianzi/UI/CloudArts");
        private static readonly Texture2D Paths=ContentFinder<Texture2D>.Get("Yunjianzi/UI/DaoPaths");
        private static readonly Texture2D SwordPainting=ContentFinder<Texture2D>.Get("Yunjianzi/UI/ZhuxiePainting");

        // Only a painted scene is used for this page. The game weapon sprite
        // remains exclusive to the item and combat renderers.
        internal static void Scene(Rect rect,int branch,float alpha,bool skillTree=false)
        {
            if(Event.current.type!=EventType.Repaint)return;
            var prev=GUI.color;
            GUI.color=new Color(1,1,1,alpha);
            if(branch==0)
            {
                // In the tree, frame the gate between the last two prerequisite lines.
                // The equipment portrait keeps the full panorama. Neither view stretches it.
                float scale=rect.width/(rect.height*SwordAspect);
                float w=Mathf.Min(skillTree?.916f:1f,scale),h=Mathf.Min(1f,w/scale);
                float x=skillTree ? Mathf.Clamp(.766f-.836f*w,0,1f-w) : (1f-w)*.5f;
                GUI.DrawTextureWithTexCoords(rect,SwordPainting,new Rect(x,1f-h,w,h));
            }
            else
            {
                // Read one branch from the atlas with a small gutter to prevent edge bleed.
                float x=(branch%2)*.5f,y=(branch%4<2?.5f:0);
                GUI.DrawTextureWithTexCoords(rect,branch<4?Arts:Paths,new Rect(x+.004f,y+.006f,.492f,.488f));
            }
            GUI.color=prev;
        }
        internal static float SwordAspect => SwordPainting.width/(float)SwordPainting.height;
        internal static readonly Color Ink=new Color(.017f,.057f,.071f);
        internal static readonly Color Jade=new Color(.55f,.94f,.83f);
        internal static readonly Color Gold=new Color(1f,.82f,.48f);
        internal static Color Fade(Color color,float alpha){color.a=alpha;return color;}
        internal static void Landscape(Rect r,float alpha)
        {
            if(Event.current.type!=EventType.Repaint)return;
            var saved=GUI.color;
            GUI.color=new Color(1,1,1,alpha);
            GUI.DrawTexture(r,Peaks,ScaleMode.StretchToFill,true);
            GUI.color=saved;
        }
        internal static void Gem(Vector2 at,float radius,Color tint)
        {
            if(Event.current.type!=EventType.Repaint)return;
            Vector2 up=Vector2.up*radius,across=Vector2.right*radius;
            Widgets.DrawLine(at-up,at+across,tint,1);
            Widgets.DrawLine(at+across,at+up,tint,1);
            Widgets.DrawLine(at+up,at-across,tint,1);
            Widgets.DrawLine(at-across,at-up,tint,1);
            Widgets.DrawBoxSolid(new Rect(at.x-1,at.y-1,2,2),tint);
        }
        internal static void Frame(Rect r,Color color,float length=10,float opacity=.4f)
        {
            if(Event.current.type!=EventType.Repaint)return;
            var saved=GUI.color;
            GUI.color=Fade(color,opacity);
            Widgets.DrawBox(r);
            GUI.color=Color.white;
            for(int i=0;i<4;i++)
            {
                bool right=i%2==1,bottom=i>=2;
                float x=right?r.xMax-1:r.x,y=bottom?r.yMax-1:r.y;
                Widgets.DrawBoxSolid(new Rect(right?x-length+1:x,y,length,1),color);
                Widgets.DrawBoxSolid(new Rect(x,bottom?y-length+1:y,1,length),color);
                if(length>=10f)Widgets.DrawBoxSolid(new Rect(right?x-4:x+3,bottom?y-4:y+3,2,2),color);
            }
            GUI.color=saved;
        }
        internal static void Progress(Rect r,float progress,Color color)
        {
            Widgets.DrawBoxSolid(r,Fade(color,.12f));
            float width=Mathf.Clamp01(progress)*r.width;
            if(width<=0)return;
            Widgets.DrawBoxSolid(new Rect(r.x,r.y,width,r.height),Fade(color,.50f));
            BookInk.Light(new Rect(r.x+width-18,r.center.y-8,36,16),Fade(color,.37f));
            Widgets.DrawBoxSolid(new Rect(r.x,r.y,width,1),color);
            Gem(new Vector2(r.x+width,r.center.y),4,Gold);
        }
    }
}
