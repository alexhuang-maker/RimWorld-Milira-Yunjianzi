using System;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Small, reusable IMGUI brushes. The geometry stays independent of UI scale.
    [StaticConstructorOnStartup]
    internal static class BookInk
    {
        internal static readonly Color Paper=new Color(.938f,.91f,.82f);
        internal static readonly Color Mist=new Color(.65f,.74f,.75f);
        internal static readonly Color Brass=new Color(.90f,.745f,.47f);
        internal static readonly Color Green=new Color(.51f,.863f,.786f);
        internal static readonly Color Dark=new Color(.026f,.065f,.092f);
        private static readonly Texture2D horizontal=Brush(128,1,(x,y)=>Mathf.Pow(Mathf.Sin(x*Mathf.PI),.72f));
        private static readonly Texture2D vertical=Brush(1,64,(x,y)=>y);
        private static readonly Texture2D haze=Brush(96,96,(x,y)=>Mathf.Pow(Mathf.Clamp01(1-4*((x-.5f)*(x-.5f)+(y-.5f)*(y-.5f))),2));
        private static readonly Texture2D disk=Brush(128,128,(x,y)=>Mathf.Clamp01((.5f-Mathf.Sqrt((x-.5f)*(x-.5f)+(y-.5f)*(y-.5f)))*128));
        private static readonly Texture2D ring=Brush(128,128,(x,y)=>Mathf.Clamp01(2-Mathf.Abs(.48f-Mathf.Sqrt((x-.5f)*(x-.5f)+(y-.5f)*(y-.5f)))*128));
        private static readonly Texture2D orbit=Brush(480,480,(x,y)=>Mathf.Clamp01(1.52f-Mathf.Abs(.48f-Mathf.Sqrt((x-.5f)*(x-.5f)+(y-.5f)*(y-.5f)))*480));
        private static readonly Texture2D plate=Brush(352,144,(x,y)=>Mathf.Clamp01(352*Mathf.Min(x,1-x)+144*Mathf.Min(y,1-y)-14));
        internal static readonly Texture2D Mirror=ContentFinder<Texture2D>.Get("Yunjianzi/UI/LingbaoMirror");
        internal static readonly Texture2D Sword=ContentFinder<Texture2D>.Get("Yunjianzi/UI/ZhuxieEmblem");
        private static readonly Texture2D seal=ContentFinder<Texture2D>.Get("Yunjianzi/UI/ReliefAtlas");
        internal static Color Fade(Color color,float alpha){color.a=alpha;return color;}
        private static Texture2D Brush(int width,int height,Func<float,float,float> sample)
        {
            var tex=new Texture2D(width,height,TextureFormat.RGBA32,false);
            tex.wrapMode=TextureWrapMode.Clamp;
            tex.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[width*height];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
                pixels[y*width+x]=new Color(1,1,1,sample((x+.5f)/width,(y+.5f)/height));
            tex.SetPixels32(pixels);tex.Apply(false,true);return tex;
        }
        private static void Stamp(Rect r,Texture2D tex,Color tint)
        {
            if(Event.current.type!=EventType.Repaint||r.width<=0||r.height<=0)return;
            Color old=GUI.color;GUI.color=tint;
            GUI.DrawTexture(r,tex,ScaleMode.StretchToFill,true);GUI.color=old;
        }
        internal static void Rule(Rect r,Color tint)=>Stamp(r,horizontal,tint);
        internal static void Light(Rect r,Color tint)=>Stamp(r,haze,tint);
        internal static void Shade(Rect r,Color tint,bool bottom=false)
        {
            if(Event.current.type!=EventType.Repaint)return;
            Color old=GUI.color;GUI.color=tint;
            GUI.DrawTextureWithTexCoords(r,vertical,bottom?new Rect(0,1,1,-1):new Rect(0,0,1,1));
            GUI.color=old;
        }
        internal static void Disc(Rect r,Color tint)=>Stamp(r,disk,tint);
        internal static void Rim(Rect r,Color tint)=>Stamp(r,r.width>100f?orbit:ring,tint);
        // The original 2172 x 724 artwork has unequal spacing. Keep the complete
        // left and right tips and use each jewel's own centre as its pivot.
        private static readonly Texture2D realms=ContentFinder<Texture2D>.Get("Yunjianzi/UI/Realms/RealmStrip");
        private static readonly Rect[] realmRegions={
            Region(206.5f,344,228,228), Region(597,343,334,340), Region(1042.5f,339,416,440),
            Region(1486.5f,341,414,440), Region(1921,343,454,498)
        };
        private static Rect Region(float x,float y,float w,float h) =>
            new Rect((x-w/2)/2172f,1-(y+h/2)/724f,w/2172f,h/724f);

        // UI.ApplyUIScale can use a fractional scale. Snap the pivot and its
        // radii in screen pixels so both layers cover the same centre pixel.
        private static float Snap(float value) => Mathf.Round(value*Prefs.UIScale)/Prefs.UIScale;
        private static Rect Centered(Vector2 center,float width,float height)
        {
            float rx=Snap(width*.5f),ry=Snap(height*.5f);
            return new Rect(Snap(center.x)-rx,Snap(center.y)-ry,rx*2,ry*2);
        }

        internal static void RealmIcon(int realm,int current,Vector2 center,float size,Color gold)
        {
            if(Event.current.type!=EventType.Repaint)return;
            Color old=GUI.color;
            bool active=realm==current;
            if(active)
            {
                Light(Centered(center,size*2.15f,size*1.55f),Fade(gold,.82f));
                Light(Centered(center,size*2.4f,size*.34f),Fade(gold,.52f));
            }
            else if(realm<current)
                Light(Centered(center,size*1.8f,size*1.35f),Fade(Green,.34f));

            Rect uv=realmRegions[realm-1];
            float width=size*(uv.width*2172f)/(uv.height*724f);
            GUI.color=active?Color.white:realm<current
                ? new Color(.80f,1f,.96f,.93f) : new Color(.46f,.55f,.58f,.42f);
            GUI.DrawTextureWithTexCoords(Centered(center,width,size),realms,uv);
            GUI.color=old;
        }

        internal static void RealmRow(Rect row,int realm,Color gold,bool compact)
        {
            if(Event.current.type!=EventType.Repaint)return;
            float step=row.width/realmRegions.Length;
            float y=Snap(row.center.y);
            float first=Snap(row.x+step*.5f);
            Rule(new Rect(row.x,y-.5f,row.width,1),Fade(Mist,.21f));
            if(realm>1)
            {
                float last=Snap(row.x+step*(realm-.5f));
                Light(new Rect(first,y-2,last-first,4),Fade(Green,.18f));
                Widgets.DrawBoxSolid(new Rect(first,y-.5f,last-first,1),Fade(Green,.78f));
            }
            for(int i=1;i<=realmRegions.Length;i++)
            {
                var center=new Vector2(row.x+(i-.5f)*step,y);
                float size=i==realm ? (compact?17f:30f) : (compact?12f:20f);
                RealmIcon(i,realm,center,Mathf.Min(size,step*.72f),gold);
            }
        }

        internal static void Tablet(Rect r,Color fill,Color edge)
        {
            Stamp(new Rect(r.x+1,r.y+3,r.width,r.height),plate,new Color(0,0,0,.54f));
            Stamp(r,plate,edge);
            Stamp(r.ContractedBy(1),plate,fill);
            Rule(new Rect(r.x+5,r.y+1,r.width-10,1),Fade(edge,.42f));
        }
        internal static void SelectLine(Rect r,Color color,bool active,bool hover)
        {
            if(!active&&!hover)return;
            float y=r.yMax-2;
            Rule(new Rect(r.x+1,r.y,r.width-2,r.height),Fade(color,active?.13f:.068f));
            Rule(new Rect(r.x+1,y,r.width-2,1.5f),Fade(color,active?.92f:.47f));
            if(active)
            {
                Light(new Rect(r.center.x-36,y-9,72,18),Fade(color,.25f));
                CloudBookFrame.Gem(new Vector2(r.center.x,y),3.6f,color);
            }
        }
        internal static void Glyph(Rect r,int index,float alpha=1f)
        {
            if(Event.current.type!=EventType.Repaint)return;
            if(index==0){
                Widgets.DrawTextureFitted(r,Sword,1f,alpha);
                return;
            }
            var prev=GUI.color;
            var uv=new Rect((index%4)*.25f+.003f,(3-index/4)*.25f+.003f,.244f,.244f);
            GUI.color=new Color(0,0,0,.58f*alpha);
            GUI.DrawTextureWithTexCoords(new Rect(r.x+1,r.y+2,r.width,r.height),seal,uv);
            GUI.color=new Color(1,1,1,alpha);
            GUI.DrawTextureWithTexCoords(r,seal,uv);
            GUI.color=prev;
        }
        internal static void IconSeal(Rect box,int index,Color accent,float strength,Texture2D item=null)
        {
            Light(box.ExpandedBy(6f),Fade(accent,.21f*strength));
            Disc(box,Fade(Dark,.86f));
            Rim(box,Fade(accent,.72f*strength));
            if(item!=null)Widgets.DrawTextureFitted(box.ContractedBy(1),item,1f,strength);
            else Glyph(box.ContractedBy(1),index,strength);
        }
        internal static int SchoolGlyph(int group)=>group switch{1=>3,2=>1,3=>13,4=>0,_=>14};
        // Assign by effect, so repeated picks can be recognized in other cuts.
        private static readonly byte[] Traits={
            0,7,0,12,6,1, 1,10,6,9,5,4, 13,7,15,6,14,12,
            0,10,10,6,13,0,15,14,2,
            1,10,6,7,0,4,5,9,3,
            12,13,7,13,5,12,6,3,15,
            3,0,2,0,10,12,3,1,13,11,12,0,
            1,1,9,11,5,13,13,3,2,11,10,9,6,
            0,14,14,12,6,13,2,7,0,1,9,13,
            11,3,4,9,2,1,13,5,14
        };
        private static readonly byte[] BossTraits={0,10,1,1,0,12,12,0,7,14,4,7,9,4,6,5,1,13,0,14,0,2,6,2,4};
        internal static int TraitIcon(int id,bool boss)=>boss?BossTraits[id]:Traits[(int)(Insight.For(id)?.Glyph??(Stitch)id)];
    }
}
