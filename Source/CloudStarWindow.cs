using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using static Yunjianzi.BookInk;

namespace Yunjianzi
{
    [StaticConstructorOnStartup]
    internal sealed partial class CloudStarWindow : Window
    {
        static readonly Color Night=new(.025f,.107f,.126f);
        static readonly Color Green=new(.058f,.215f,.218f);
        static readonly Color Mist=new(.65f,.9f,.85f);
        static readonly Color Gold=new(1f,.84f,.52f);
        static readonly Dictionary<Palace,Texture2D> art=new();
        static readonly Texture2D heavens=ContentFinder<Texture2D>.Get("Yunjianzi/UI/Stars/Heavens");
        internal static readonly Texture2D Crest=ContentFinder<Texture2D>.Get("Yunjianzi/UI/Faith/Crest");
        static Texture2D Glyph(Palace id)
        {
            if(!art.TryGetValue(id,out var t))art[id]=t=ContentFinder<Texture2D>.Get("Yunjianzi/UI/Stars/"+id);
            return t;
        }
        enum Pane { Stars, Catalog, Kindred, Accounts }
        readonly Thing altar;
        readonly CloudFaith f;
        Pane page;
        int selected,drag=-1,swap=-1;
        Vector2 start,origin,scroll,outer;
        bool moved;
        Vector2[] original;
        bool Editing=>original!=null;
        StarSeat Seat=>f.sky[selected];
        protected override float Margin=>0;
        public override Vector2 InitialSize=>new(Mathf.Min(1148,UI.screenWidth-14),Mathf.Min(692,UI.screenHeight-14));

        internal CloudStarWindow(Thing shrine)
        {
            altar=shrine;
            f=CloudFaith.Instance;
            f.OpenSky();
            doWindowBackground=false;
            absorbInputAroundWindow=true;
            forcePause=true;
            selected=Math.Max(0,f.sky.FindIndex(p=>p.id==Palace.Heart));
        }
        void Go(Pane p){page=p;scroll=Vector2.zero;}
        static void Word(Rect r,string s,Color color,bool middle=false,bool large=false,bool wrap=false)
        {
            var old=GUI.color;
            var face=Text.Font;
            var align=Text.Anchor;
            Text.Anchor=middle?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            Text.Font=large?GameFont.Medium:GameFont.Small;
            GUI.color=color;
            Widgets.Label(r,wrap?s:s.Truncate(r.width));
            GUI.color=old;Text.Font=face;Text.Anchor=align;
        }
        static bool Chip(Rect r,string name,bool active=false,string block=null,string hint=null)
        {
            var on=block==null;
            bool hover=Mouse.IsOver(r);
            Widgets.DrawBoxSolidWithOutline(r,active?new Color(.24f,.215f,.14f):hover&&on?Green:Night,
                active?Gold:Fade(Mist,hover&&on?.84f:.31f));
            Word(r,name,on?active?Gold:Mist:Fade(Mist,.53f),true);
            if(block!=null||hint!=null)TooltipHandler.TipRegion(r,block??hint);
            return on&&Widgets.ButtonInvisible(r);
        }
        static Rect Square(Vector2 at,float size)=>new(at.x-size/2,at.y-size/2,size,size);
        public override void DoWindowContents(Rect r)
        {
            if(!CloudFaith.Shrine(altar)||altar.Map!=Find.CurrentMap||!f.Active){Close();return;}
            if(r.width>=974&&r.height>=574){Draw(r);return;}
            var inner=new Rect(0,0,Mathf.Max(r.width-18,974),Mathf.Max(r.height-18,574));
            BeginList(r,ref outer,inner);
            try {Draw(inner);}finally{Widgets.EndScrollView();}
        }
        void Register(bool away=false)
        {
            Close();
            var book=Find.WindowStack.WindowOfType<CloudFaithWindow>();
            if(book==null)Find.WindowStack.Add(book=new CloudFaithWindow(altar));
            book.away=away;
        }
        void Quests()
        {
            Close();
            Find.WindowStack.WindowOfType<CloudFaithWindow>()?.Close();
            Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Quests);
            var target=f.rescue is {Historical:false}?f.rescue:f.request;
            if(target!=null)((MainTabWindow_Quests)MainButtonDefOf.Quests.TabWindow).Select(target);
        }
        void Draw(Rect r)
        {
            float w=r.width,h=r.height;
            Widgets.DrawBoxSolidWithOutline(r,Night,Fade(Gold,.84f),2);
            Widgets.DrawTextureFitted(new Rect(18,10,48,48),Crest,1f);
            Word(new Rect(78,8,154,50),f.ideo.name=="云中道"?"云中道统":f.ideo.name,Cream,false,true);
            void Tab(int i,string label,bool on,Action act)
            {
                var a=new Rect(237+101*i,12,97,43);
                if(Mouse.IsOver(a))Widgets.DrawBoxSolid(a,Green);
                Word(a,label,on?Gold:Mist,true);
                if(on)Rule(new Rect(a.x,a.yMax,a.width,2),Gold);
                if(Widgets.ButtonInvisible(a)){Undo();act();}
            }
            Tab(0,"内景星图",page is Pane.Stars or Pane.Catalog,()=>Go(Pane.Stars));
            Tab(1,"信众名册",page==Pane.Kindred,()=>Go(Pane.Kindred));
            Tab(2,"香火祈愿",false,()=>Find.WindowStack.Add(new CloudFaithWindow.Prayers(altar)));
            Tab(3,"收支簿",page==Pane.Accounts,()=>Go(Pane.Accounts));
            Tab(4,"任务",false,Quests);
            Word(new Rect(w-225,10,158,44),$"香火  {f.faith}    日供 +{f.Daily}",Gold,true);
            if(Chip(new Rect(w-55,16,36,34),"×")){Close();return;}
            var left=new Rect(15,68,w-365,h-159);
            var right=new Rect(w-340,67,326,h-81);
            Widgets.DrawBoxSolidWithOutline(left.ExpandedBy(2),Night,Fade(Gold,.6f));
            GUI.DrawTexture(left,heavens,ScaleMode.ScaleAndCrop);
            Sky(left);
            Footer(new Rect(14,h-89,left.width+2,74));
            Strip(right);
            var area=right.ContractedBy(22);
            if(Editing)Arrange(area);
            else if(page==Pane.Catalog)Catalog(area);
            else if(page==Pane.Accounts)Ledger(area);
            else if(page==Pane.Kindred)Followers(area);
            else Details(area);
        }

        void Footer(Rect r)
        {
            var c=f.founder.TryGetComp<CompYunjianziCultivation>();
            float pct=c.Energy/Mathf.Max(1,c.EnergyMax),bar=r.width-275;
            Widgets.DrawBoxSolidWithOutline(r,Green,Fade(Gold,.46f));
            Widgets.DrawTextureFitted(new Rect(r.x+16,r.y+10,54,54),Crest,1);
            Word(new Rect(r.x+81,r.y+9,bar-131,33),f.founder.LabelShort+"    ·    "+(f.Realm==3?"紫府":f.Realm==4?"金丹":"化神"),Cream);
            Word(new Rect(r.x+bar-32,r.y+9,110,33),$"灵力 {pct:P0}",Mist,true);
            var track=new Rect(r.x+81,r.y+50,bar-12,6);
            Widgets.DrawBoxSolid(track,Night);
            track.width*=Mathf.Clamp01(pct);
            Widgets.DrawBoxSolid(track,new Color(.38f,.91f,.81f));
            string price=f.stored>0?$"储备 {f.stored}":"香火 10";
            if(Chip(new Rect(r.xMax-187,r.y+12,173,50),$"百川归元 · {price}",true,
                f.CanRestore?null:c.Energy>=c.EnergyMax?"灵力已满":"香火不足",$"回复上限的 {f.RestorePercent}%。先用储备。"))
                f.WarnBefore(f.RestorePrice,f.Restore);
        }

        void Sky(Rect box)
        {
            float top=box.y+12;
            Word(new Rect(box.x+19,top,212,34),$"{(f.Realm==3?"紫府":f.Realm==4?"金丹":"化神")}境      星宫  {f.Placed} / {f.Capacity}",Gold);
            if(!Editing)
            {
                if(Chip(new Rect(box.xMax-209,top,92,33),"星宫图录",page==Pane.Catalog))Go(Pane.Catalog);
                if(Chip(new Rect(box.xMax-108,top,94,33),"调整星位",true))
                {
                    original=f.sky.Select(p=>new Vector2(p.x,p.y)).ToArray();
                    swap=-1;
                }
            }
            var plane=new Rect(box.x+79,box.y+91,box.width-158,box.height-169);
            float d=Mathf.Clamp(plane.height/4.7f,44,78);
            Vector2 At(int i)=>new(plane.x+f.sky[i].x*plane.width,plane.y+f.sky[i].y*plane.height);
            Rim(Square(plane.center,plane.height+83),Fade(Gold,.22f));
            Rim(Square(plane.center,plane.height*.66f),Fade(Mist,.23f));
            Rim(new Rect(plane.x-76,plane.center.y-plane.height*.36f,plane.width+152,plane.height*.72f),Fade(Gold,.18f));
            for(int i=1;i<f.Capacity;i++)
            {
                Widgets.DrawLine(At(0),At(i),Fade(Gold,.36f),1f);
                if(i>1)Widgets.DrawLine(At(i-1),At(i),Fade(Mist,.32f),1f);
            }
            Widgets.DrawLine(At(f.Capacity-1),At(1),Fade(Mist,.32f),1f);
            for(int i=0;i<f.Capacity;i++)
            {
                var p=f.sky[i];var at=At(i);
                var hit=new Rect(at.x-51,at.y-d*.5f-2,102,d+30);
                bool hot=Mouse.IsOver(hit),on=Editing?i==swap:i==selected;
                if(hot||on)
                {
                    Light(Square(at,d*2.4f),Fade(on?Gold:Mist,.35f));
                    Rim(Square(at,d+10),on?Gold:Mist);
                }
                if(p.id==Palace.Empty)
                {
                    Disc(Square(at,d-6),Fade(Night,.7f));
                    Rim(Square(at,d-5),Fade(Mist,.52f));
                    Word(Square(at,d),"+",on?Gold:Mist,true,true);
                }
                else GUI.DrawTexture(Square(at,d),Glyph(p.id));
                var label=new Rect(at.x-52,at.y+d/2+4,104,25);
                Widgets.DrawBoxSolid(label,Fade(Night,.84f));
                Word(label,p.id==Palace.Empty?"空星位":$"{p.Rule.Name}  ·  {p.level}",on?Gold:Cream,true);
                if(hot)TooltipHandler.TipRegion(hit,p.id==Palace.Empty?"点亮星宫":p.Rule.Describe(p.level));
                if(hot&&Event.current.type==EventType.MouseDown&&Event.current.button==0)
                {
                    drag=i;start=Event.current.mousePosition;origin=at;moved=false;Event.current.Use();
                }
            }
            if(drag<0)return;
            var e=Event.current;
            if(e.type==EventType.MouseDrag)
            {
                moved|=Vector2.Distance(start,e.mousePosition)>4f;
                var to=origin+e.mousePosition-start;
                if(moved)
                {
                    f.sky[drag].x=Mathf.Clamp01((to.x-plane.x)/plane.width);
                    f.sky[drag].y=Mathf.Clamp01((to.y-plane.y)/plane.height);
                }
                e.Use();
            }
            if(e.rawType!=EventType.MouseUp)return;
            int ndx=drag;drag=-1;
            if(moved)
            {
                for(int j=0;j<f.Capacity;j++)
                    if(j!=ndx&&Mathf.Abs(At(j).x-At(ndx).x)<106&&Mathf.Abs(At(j).y-At(ndx).y)<d+28)
                    {
                        (f.sky[ndx].x,f.sky[ndx].y)=(f.sky[j].x,f.sky[j].y);
                        f.sky[j].x=(origin.x-plane.x)/plane.width;
                        f.sky[j].y=(origin.y-plane.y)/plane.height;
                        break;
                    }
                swap=-1;
            }
            else if(Editing)
            {
                if(swap<0)swap=ndx;
                else
                {
                    var a=f.sky[ndx];var b=f.sky[swap];
                    (a.x,b.x)=(b.x,a.x);(a.y,b.y)=(b.y,a.y);swap=-1;
                }
            }
            else
            {
                selected=f.Level(Palace.Heart)==0?0:ndx;
                Go(Seat.id==Palace.Empty&&f.Level(Palace.Heart)>0?Pane.Catalog:Pane.Stars);
            }
            if(e.type!=EventType.Used)e.Use();
        }

        void Undo()
        {
            if(!Editing)return;
            for(int i=0;i<original.Length;i++)(f.sky[i].x,f.sky[i].y)=(original[i].x,original[i].y);
            original=null;
        }
        public override void PreClose(){Undo();base.PreClose();}
    }
}
