using UnityEngine;
using Verse;

namespace Yunjianzi
{
    [StaticConstructorOnStartup]
    internal static class WaterSurf
    {
        private const int Frames=32;
        private static readonly string[] forms={"Break","Fold","Spiral"};
        private static readonly Texture2D[,] art=new Texture2D[3,Frames];
        private static readonly Material[,,] materials=new Material[3,Frames,8];
        static WaterSurf()
        {
            for(int form=0;form<forms.Length;form++)
                for(int i=0;i<Frames;i++)
                    art[form,i]=ContentFinder<Texture2D>.Get(WaterDefs.Folder+"Surf/"+forms[form]+i.ToString("00"));
        }

        internal static void Draw(IntVec3 cell,float diameter,float alpha,float phase,float facing,int form)
        {
            int level=Mathf.Clamp(Mathf.RoundToInt(alpha*7),0,7);
            if(level==0)return;
            int frame=Mathf.Clamp((int)(phase*Frames),0,Frames-1);
            var material=materials[form,frame,level]??(materials[form,frame,level]=MaterialPool.MatFrom(
                art[form,frame],ShaderDatabase.TransparentPostLight,new Color(1,1,1,level/7f)));
            var p=cell.ToVector3Shifted();
            p.y=AltitudeLayer.Filth.AltitudeFor()+.008f;
            Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(p,Quaternion.AngleAxis(facing,Vector3.up),
                new Vector3(diameter,1,diameter)),material,0);
        }
    }
}
