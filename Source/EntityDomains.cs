using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public static partial class BossVfx
    {
        // Unit radii. The stable outside edge is the gameplay limit. Pulses,
        // cracks and capillaries all stay on its occupied side.
        static readonly Mesh boundary=BandMesh(1,1,.009f);
        static readonly Mesh sectors=BandMesh(3,.965f,.0048f);
        static readonly Mesh corners=TruthCorners();
        static readonly Mesh[] glyphs={Glyph(3),Glyph(4),Glyph(24)};
        static readonly Mesh bezel=Glyph(4,0);
        static readonly Mesh innerRim=BandMesh(3,.84f,.006f);
        static readonly Mesh tendrils=DomainVeins();
        static readonly Mesh membrane=DomainBorder();

        static Mesh Glyph(int sides,float inset=.59f)
        {
            var v=new List<Vector3>();
            for(int i=0;i<sides;i++)
            {
                float a=i*2*Mathf.PI/sides,b=(i+1)*2*Mathf.PI/sides;
                v.Add(Rad(a,1));v.Add(Rad(a,inset));v.Add(Rad(b,inset));v.Add(Rad(b,1));
            }
            return Facets(v,"TruthGlyph"+sides);
        }

        static Mesh TruthCorners()
        {
            var v=new List<Vector3>();
            for(int i=0;i<3;i++)
            {
                float a=i*2.0943951f;
                var dir=Rad(a,1);var side=Rad(a+Mathf.PI*.5f,1);
                // Folded chevrons join the interrupted inner arc.
                foreach(float hand in new[]{-1f,1f})
                {
                    var wing=side*hand;
                    var a1=dir*.994f+wing*.168f;
                    var a2=dir*.983f+wing*.055f;
                    var a3=dir*.949f+wing*.042f;
                    var a4=dir*.977f+wing*.113f;
                    if(hand>0){v.Add(a1);v.Add(a2);v.Add(a3);v.Add(a4);}
                    else{v.Add(a1);v.Add(a4);v.Add(a3);v.Add(a2);}
                }
            }
            return Facets(v,"TruthCorners");
        }

        internal static void TruthEdge(CompTruth c)
        {
            var p=c.Pawn.Drawer.tweener.TweenedPos.WithY(Ground+.012f);
            float r=c.Radius;
            bool selected=Find.Selector.IsSelected(c.Pawn);
            float pulse=.5f+.5f*Mathf.Sin((Now%240)*Mathf.PI/120);
            Stamp(boundary,p,r,0,Fade(Lacquer,selected?.94f:.69f));
            Stamp(sectors,p.WithY(p.y+.002f),r, -2.1f,Fade(Cinnabar,selected?1:.65f+.16f*pulse));
            Stamp(innerRim,p.WithY(p.y+.002f),r*.979f,-9.6f,Fade(Blood,.40f+.18f*pulse));
            Stamp(corners,p.WithY(p.y+.003f),r,0,Fade(new Color(.91f,.45f,.33f),.87f));
            // Each sliver corresponds to one crown piece. When broken its
            // socket goes dark, but the exclusion boundary stays intact.
            for(int i=0;i<3;i++)
            {
                var at=p.WithY(p.y+.005f)+Rad(i*2.0943951f,r*.967f);
                Stamp(bezel,at,r*.07f,0,Fade(Lacquer,.96f));
                Stamp(bezel,at.WithY(p.y+.007f),r*.053f,0,Fade(Ink,.86f));
                if(!c.Has(i))continue;
                bool alert=c.StoneLit(i);
                float size=r*(i==0?.041f:.034f);
                Stamp(glyphs[i],at.WithY(p.y+.009f),size,i==0?-90:0,
                    alert||selected?Ember:new Color(1f,.54f,.39f));
                if(alert)Stamp(Glint,at.WithY(p.y+.011f),.12f+.045f*pulse,15,Ember);
            }
        }

        // The second domain has a thin, continuous skin with thicker knots
        // at irregular intervals. Keep it fixed as the spores pass over it.
        static Mesh DomainBorder()
        {
            var v=new List<Vector3>();
            const int n=256;
            Vector3 Inside(float a)
            {
                float knot=Mathf.Pow(.5f+.5f*Mathf.Sin(17*a+.9f*Mathf.Sin(7*a)),4);
                return Rad(a,.994f-.009f*knot);
            }
            for(int i=0;i<n;i++)
            {
                float a=i*2*Mathf.PI/n,b=(i+1)*2*Mathf.PI/n;
                v.Add(Rad(a,1));v.Add(Inside(a));v.Add(Inside(b));v.Add(Rad(b,1));
            }
            return Facets(v,"WorldMembrane");
        }

        static Mesh DomainVeins()
        {
            var v=new List<Vector3>();
            for(int i=0;i<23;i++)
            {
                float a=(i+Uneven(i+7)*.42f)*2*Mathf.PI/23;
                for(int j=0;j<2;j++)
                {
                    float sign=j==0?-1:1;
                    float branch=.046f+.068f*Uneven(i*2+j+17);
                    float depth=.34f+.47f*Uneven(i*2+j+59);
                    Vector3 Point(float t,float w)
                    {
                        float along=sign*t*branch;
                        float inset=.004f+branch*(depth*t*t+.075f*t*Mathf.Sin(8*t+i));
                        return Rad(a+along,1-inset-w*(1-t));
                    }
                    for(int k=0;k<9;k++)
                    {
                        float s=(j==0?9-k:k)/9f,t=s+sign/9f;
                        v.Add(Point(s,0));v.Add(Point(s,.012f));v.Add(Point(t,.012f));v.Add(Point(t,0));
                    }
                }
            }
            return Facets(v,"WorldVeins");
        }

        internal static void WorldEdge(CompWorldEnd c)
        {
            var p=c.Pawn.Drawer.tweener.TweenedPos.WithY(Ground+.012f);
            float pulse=.5f+.5f*Mathf.Sin((Now%180)*Mathf.PI/90);
            bool selected=Find.Selector.IsSelected(c.Pawn);
            Stamp(membrane,p,CompWorldEnd.Radius,0,Fade(Lacquer,selected?.96f:.72f));
            Stamp(tendrils,p.WithY(p.y+.002f),CompWorldEnd.Radius,0,
                Fade(new Color(.87f,.42f,.40f),selected?.96f:.54f+.19f*pulse));
        }
    }
}
