using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public static partial class BossVfx
    {
        static readonly Mesh thinRing=BandMesh(1,1,.012f), sigilRing=BandMesh(12,.66f,.032f);
        static readonly Mesh needle=TaperedArc(1.86f,.046f);
        static void TraceSword(Vector3 point,float angle,float size,float alpha)
        {
            var p=point.WithY(Over+.018f);
            var f=Quaternion.AngleAxis(angle,Vector3.up)*Vector3.forward*size;
            Line(p-f*.84f,p+f*.63f,.155f*size,Fade(SwordPalette.Edge,.32f*alpha));
            Line(p-f*.74f,p+f*.60f,.048f*size,Fade(SwordPalette.Core,.87f*alpha));
            float length = size * 1.62f;
            CloudSwordSpirit.Draw(Matrix4x4.TRS(p, Quaternion.AngleAxis(angle, Vector3.up),
                new Vector3(length, 1f, length)), 0, 1f, alpha);
            Stamp(Glint,p+f*.58f,.105f*size,angle,Fade(SwordPalette.Core,alpha));
        }
        internal static void DrawStars(Vector3 origin,int n,int now)
        {
            var p=origin.WithY(Over);
            Stamp(sigilRing,p,.99f,now*1.1f,Fade(SwordPalette.Edge,.48f));
            for(int i=0;i<n;i++){
                float a=now*.046f+Mathf.PI*2*i/3;
                TraceSword(p+Rad(a,1),-a*Mathf.Rad2Deg,.71f,.95f);
            }
        }
        internal static void DrawBrand(Vector3 origin,int now)
        {
            var p=origin.WithY(Over);
            float pulse=.67f+.05f*Mathf.Sin(now*.08f);
            Stamp(thinRing,p,pulse,0,SwordPalette.Edge);
            Stamp(sigilRing,p,pulse+.075f,-now*1.3f,Fade(SwordPalette.Core,.8f));
            Stamp(Blades,p,pulse+.18f,45+now*.42f,SwordPalette.Edge);
            Stamp(Glint,p+Vector3.forward*1.02f,.23f,0,SwordPalette.Core);
        }
        internal static void DrawFlight(BladeFlight s,int now)
        {
            float t=Mathf.Clamp01((now-s.start)/(float)(s.end-s.start));
            float u=Mathf.Clamp01((now-s.end)/12f);
            float alpha=1-u;
            var p=s.b.WithY(Over);
            Color hue = SwordPalette.Edge;
            if(s.Area)
            {
                float radius=2f*(.75f+.25f*t+.07f*u);
                Stamp(thinRing,p,radius,0,Fade(hue,.8f*alpha));
                Stamp(sigilRing,p,radius*.91f,now*1.5f,Fade(hue,.68f*alpha));
                Stamp(Blades,p,radius,45f+90*t,Fade(hue,.86f*alpha));
                if(s.skill==Stitch.Downpour)
                {
                    var high=p+Vector3.forward*(1-t*t)*3.2f;
                    TraceSword(high,180,1.45f,alpha);
                    Line(high,high+Vector3.forward*.97f,.044f,Fade(SwordPalette.Core,alpha));
                }
                else for(int j=0;j<4;j++){
                    float a=1.5708f*j+t*1.3f;
                    TraceSword(p+Rad(a,(1.8f-1.5f*t*t)),270-a*Mathf.Rad2Deg,.94f,alpha);
                }
            }
            else
            {
                var tip=s.Point(t).WithY(Over);
                var prev=tip;
                for(int i=1;i<=9;i++){
                    float life=1-i/10f;
                    var next=s.Point(t-i*.06f).WithY(Over);
                    Line(prev,next,.14f*life,Fade(hue,.56f*life*alpha));
                    Line(prev,next,.045f*life,Fade(SwordPalette.Core,.95f*life*alpha));
                    prev=next;
                }
                var d=s.Point(t+.05f)-s.Point(t-.05f);
                TraceSword(tip,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,1.22f,alpha);
            }
            if(t>=1){
                Stamp(needle,p,.72f+u*.93f,now*4+s.side*120,Fade(hue,alpha));
                Stamp(Glint,p,.65f*alpha,25+70*u,Fade(SwordPalette.Core,alpha));
            }
        }
    }
}
