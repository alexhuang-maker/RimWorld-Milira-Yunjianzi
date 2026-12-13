using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed class BellPressure : MapComponent
    {
        internal const int Lanes=7;
        private const int Duration=44;
        private sealed class Front
        {
            internal Vector3 origin,forward,side;
            internal Quaternion facing;
            internal int tick;
            internal readonly int[] reach=new int[Lanes];
        }
        private readonly List<Front> fronts=new List<Front>(4);
        public BellPressure(Map map):base(map){}
        internal void Release(Vector3 origin,Vector3 forward)
        {
            if(map!=Find.CurrentMap || !origin.ToIntVec3().InBounds(map) || map.fogGrid.IsFogged(origin.ToIntVec3()))return;
            forward.y=0;if(forward.sqrMagnitude<.001f)return;forward.Normalize();
            var front=new Front{origin=origin,forward=forward,side=new Vector3(-forward.z,0,forward.x),
                facing=Quaternion.AngleAxis(Mathf.Atan2(-forward.z,forward.x)*Mathf.Rad2Deg,Vector3.up),tick=HolyLight.Now};
            for(int lane=0;lane<Lanes;lane++)
            {
                float offset=(2f*lane+1)/Lanes-1f;
                for(int d=1;d<=CompWindBell.FullReach;d++)
                {
                    var c=(origin+forward*d+front.side*(offset*CompWindBell.HalfWidth(9,d))).ToIntVec3();
                    if(!c.InBounds(map) || !GenSight.LineOfSight(origin.ToIntVec3(),c,map,true) || !c.CanBeSeenOverFast(map))break;
                    front.reach[lane]=d;
                }
            }
            if(fronts.Count>=8)fronts.RemoveAt(0);
            fronts.Add(front);
        }
        public override void MapComponentTick()
        {
            for(int i=fronts.Count-1;i>=0;i--)
                if(HolyLight.Now-fronts[i].tick>=Duration || HolyLight.Now<fronts[i].tick)fronts.RemoveAt(i);
        }
        public override void MapComponentUpdate()
        {
            if(map!=Find.CurrentMap || fronts.Count==0)return;
            var view=Find.CameraDriver.CurrentViewRect.ExpandedBy(4);
            foreach(var f in fronts)
            {
                int age=HolyLight.Now-f.tick;
                if(age<0 || age>=Duration)continue;
                float t=age/(float)(Duration-1);
                float head=CompWindBell.FullReach*(1f-Mathf.Pow(1f-t,1.55f));
                float half=CompWindBell.HalfWidth(9,head),thickness=Mathf.Min(head+.1f,4.2f+2.6f*t);
                for(int lane=0;lane<Lanes;lane++)
                {
                    if(head>f.reach[lane]+.01f)continue;
                    var pos=f.origin+f.forward*(head-thickness*.5f)+f.side*((2f*lane+1-Lanes)*half/Lanes);
                    var cell=pos.ToIntVec3();
                    if(!cell.InBounds(map) || !view.Contains(cell) || cell.Fogged(map))continue;
                    pos.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.015f;
                    ElementMotionArt.DrawStrip(Mathf.Clamp((int)(32*t),0,31),lane,
                        Matrix4x4.TRS(pos,f.facing,new Vector3(thickness,1,2*half/Lanes)));
                }
            }
        }
    }
}
