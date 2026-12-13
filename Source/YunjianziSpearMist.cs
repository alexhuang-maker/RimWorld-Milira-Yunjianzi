using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    [DefOf]
    public static class SpearMistDefs
    {
        public static FleckDef YJZ_SpearJadeMist,YJZ_SpearDawnMist,YJZ_SpearGlint;
        static SpearMistDefs()=>DefOfHelper.EnsureInitializedInCtor(typeof(SpearMistDefs));
    }

    internal static class SpearMist
    {
        internal static bool Visible(Map map,Vector3 p) {
            if(map==null || map!=Find.CurrentMap)return false;
            var c=p.ToIntVec3();
            return c.InBounds(map)&&!c.Fogged(map)&&Find.CameraDriver.CurrentViewRect.ExpandedBy(5).Contains(c);
        }
        static float R(float lo,float hi)=>Rand.Range(lo,hi);
        static Vector3 Unit(float a)=>Quaternion.AngleAxis(a,Vector3.up)*Vector3.forward;
        static void Cast(Map map,Vector3 p,float axis,float drift,float speed,float len,float breadth,bool high,bool glint,float strength)
        {
            var def=glint?SpearMistDefs.YJZ_SpearGlint:high?SpearMistDefs.YJZ_SpearDawnMist:SpearMistDefs.YJZ_SpearJadeMist;
            var f=FleckMaker.GetDataStatic(p,map,def,1);
            f.exactScale=new Vector3(len,1,breadth);
            f.rotation=axis-90;f.rotationRate=glint?0:R(-32,32);f.velocityAngle=drift;f.velocitySpeed=speed;
            f.solidTimeOverride=glint?R(.015f,.07f):R(.04f,.15f);f.airTimeLeft=.55f;
            f.instanceColor=glint?(high?new Color(1,.88f,.74f,strength):new Color(.75f,1,.93f,strength)):new Color(1,1,1,strength);
            map.flecks.CreateFleck(f);
        }
        internal static void Release(Map map,Vector3 p,float a,bool high,int seed){
            if(!Visible(map,p))return;
            Rand.PushState(seed^6719);
            try{
                for(int j=0;j<(high?10:6);j++){
                    float back=a+180+R(-28,28);
                    Cast(map,p+Unit(back)*R(.08f,.38f),back,back,j%2==0?R(5,9):R(2,4),R(.36f,.85f),R(.06f,.17f),high,j%3==0,.8f);
                }
            }finally{Rand.PopState();}
        }
        internal static void Flight(Map map,Vector3 p,Vector3 d,bool high,int age,int id){
            Rand.PushState(unchecked(id*397+age*53));
            try{
                float a=d.AngleFlat(),s=high?1.24f:1f;
                var side=Unit(a+90);
                float slip=.115f*Mathf.Sin(id%19+age*.23f);
                var at=p-d*(R(.40f,1.0f)*s)+side*(slip+R(-.09f,.09f));
                Cast(map,at,a+R(-13,13),a+180+R(-48,48),R(.35f,2.1f),s*R(.70f,1.50f),s*R(.15f,.34f),high,false,R(.36f,.72f));
                if(Rand.Value<(high?.55f:.30f))
                    Cast(map,at+side*R(-.24f,.24f),a+R(-16,16),a+180+R(-40,40),R(1,4),R(.16f,.42f),R(.04f,.10f),high,true,.68f);
            }finally{Rand.PopState();}
        }
        internal static void Impact(Map map,Vector3 p,float a,bool high,float radius,int wave){
            Rand.PushState(unchecked(Find.TickManager.TicksGame*131+p.ToIntVec3().GetHashCode()+wave));
            try{
                int n=wave==0?(high?16:12):wave==1?(high?12:9):10;
                if(wave==0)Cast(map,p,a,a,0,high?1.0f:.68f,high?.44f:.34f,high,true,1);
                for(int j=0;j<n;j++){
                    float off=wave==0?Mathf.Lerp(-28,28,(j+Rand.Value)/n):
                        (j%3-1)*21+R(-6,6);
                    float yaw=a+off;
                    float r=radius*(wave==0?R(.01f,.12f):wave==1?R(.32f,.57f):R(.65f,.84f));
                    float speed=(radius-r)*R(1.95f,2.95f);
                    float len=(wave==0?R(.64f,1.35f):R(.45f,1.04f))*(high?1.16f:1);
                    bool spark=j%4==0;
                    Cast(map,p+Unit(yaw)*r,yaw+R(-12,12),yaw,speed,len,
                        len*(spark?R(.09f,.16f):R(.19f,.36f)),high,spark,R(.68f,.98f));
                }
            }finally{Rand.PopState();}
        }
    }
}
