using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal sealed partial class CloudQilinMotion
    {
        // Hand-traced edges of the near limbs in the three 1024x512 profiles.
        // The seam follows the ink, from y=384 to 488 in eight-pixel rows.
        // Clipping out the painted far hooves keeps them from moving twice.
        sealed class Profile
        {
            public readonly int[] hip, chest, back, front;
            public readonly int bellyRow, shoulderRow;
            public Profile(int bellyRow,int shoulderRow,int[] hip,int[] back,int[] chest,int[] front)
            {
                this.bellyRow=bellyRow; this.shoulderRow=shoulderRow;
                this.hip=hip; this.back=back; this.chest=chest; this.front=front;
            }
        }
        static readonly Profile[] Profiles={
            new Profile(6,1,
                new[]{400,400,383,378,378,370,367,367,369,375,380,382,382,382},
                new[]{499,498,495,490,482,470,462,463,462,457,449,449,449,449},
                new[]{565,563,553,549,545,544,542,542,547,556,561,573,573,573},
                new[]{639,637,628,626,625,628,632,636,638,638,635,638,638,638}),
            new Profile(9,3,
                new[]{398,398,397,395,383,377,373,373,376,379,386,392,392,392},
                new[]{506,505,504,501,498,493,487,475,471,468,460,453,453,453},
                new[]{555,553,550,548,541,547,542,539,543,548,560,576,576,576},
                new[]{669,665,663,662,652,648,640,641,641,639,636,636,636,636}),
            new Profile(1,2,
                new[]{376,374,375,376,357,352,354,352,352,353,361,373,373,373},
                new[]{484,481,476,470,462,450,439,439,441,441,437,424,424,424},
                new[]{591,590,574,567,563,560,563,562,561,563,571,589,589,589},
                new[]{661,664,664,651,645,643,644,649,653,654,650,642,642,642})
        };
        static float LegEdge(int stage,int column,int row)
        {
            var p=Profiles[Mathf.Clamp(stage-3,0,2)];
            int r=Mathf.Clamp(row,0,13);
            float left=p.back[r], right=p.front[r];
            float belly=row<=p.bellyRow?left:Mathf.Max(506,left);
            float outside=row<=p.shoulderRow?right:696;
            if(column<=21)return left*column/(21*1024f);
            if(column<=28)return Mathf.Lerp(belly,right,(column-22)/6f)/1024f;
            return Mathf.Lerp(outside,1024,(column-29)/21f)/1024f;
        }

        Mesh farLegs;
        Vector3[] legPoints;
        Vector2[] legUV;
        MaterialPropertyBlock shadow;
        float lastMirror;
        const int Bands=14, Columns=7;
        void PrepareLegs(Profile p,float mirror)
        {
            if(farLegs==null)
            {
                shadow=new MaterialPropertyBlock();
                shadow.SetColor(ShaderPropertyIDs.Color,new Color(.70f,.70f,.66f));
                legPoints=new Vector3[Bands*Columns*2];
                legUV=new Vector2[legPoints.Length];
                var tris=new int[(Bands-1)*(Columns-1)*12];
                int k=0;
                for(int leg=0;leg<2;leg++)
                for(int row=0;row<Bands-1;row++)
                for(int col=0;col<Columns-1;col++)
                {
                    int a=(leg*Bands+row)*Columns+col,b=a+Columns;
                    tris[k++]=a;tris[k++]=a+1;tris[k++]=b;
                    tris[k++]=b;tris[k++]=a+1;tris[k++]=b+1;
                }
                farLegs=new Mesh{name="YJZ_QilinFarLimbs",vertices=legPoints,triangles=tris};
                lastMirror=0;
            }
            if(lastMirror==mirror)return;
            lastMirror=mirror;
            for(int leg=0;leg<2;leg++)
            for(int row=0;row<Bands;row++)
            for(int col=0;col<Columns;col++)
            {
                float t=(mirror<0?Columns-1-col:col)/(Columns-1f);
                float x=leg==0?Mathf.Lerp(p.hip[row],p.back[row],t):Mathf.Lerp(p.chest[row],p.front[row],t);
                legUV[(leg*Bands+row)*Columns+col]=new Vector2(x/1024f,1-(384+8*row)/512f);
            }
            farLegs.uv=legUV;
        }

        void DrawFarLegs(int stage,Material mat,Vector3 pos,float scale,float mirror,float gait,float lean,float bob,float rake)
        {
            PrepareLegs(Profiles[Mathf.Clamp(stage-3,0,2)],mirror);
            int index=0;
            for(int leg=0;leg<2;leg++)
            {
                var foot=Foot(stride+(leg==0?.75f:.5f),Span(scale),gait);
                float advance=foot.x+(leg==0?.069f:.054f)+rake*(leg==0?.012f:.037f);
                for(int row=0;row<Bands;row++)
                {
                    float anchor=Mix(-1,8,row);
                    float lift=Mathf.Lerp(bob,foot.y+.018f,anchor);
                    float reach=Mathf.Lerp(lean,advance,anchor);
                    for(int col=0;col<Columns;col++)
                    {
                        var point=legUV[index];
                        legPoints[index++]=new Vector3(((point.x-.5f)*2+reach)*mirror,0,point.y-.5f+lift);
                    }
                }
            }
            farLegs.vertices=legPoints;
            farLegs.RecalculateBounds();
            pos.y-=.012f;
            Graphics.DrawMesh(farLegs,Matrix4x4.TRS(pos,Quaternion.identity,new Vector3(scale,1,scale)),mat,0,null,0,shadow);
        }
    }
}
