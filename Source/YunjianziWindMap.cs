using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class WindMap : MapComponent
    {
        private readonly VisualStyleCycle touchStyles = new VisualStyleCycle(3, 0xA391C47Fu);
        private readonly List<Pawn> wards=new List<Pawn>();
        private static Material bell, curl, silk;
        private ElementFlecks particles=>map.GetComponent<ElementFlecks>();
        public WindMap(Map map):base(map){}
        private static float Bearing(Vector3 v)=>Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
        internal void Touch(Vector3 at,Vector3 direction)
        {
            if(!particles.Admit(ParticleGroup.Wind,at,7,6,8))return;
            float bearing=Bearing(direction);
            int style = touchStyles.Next();
            if (style == 1)
                particles.Throw(WindDefs.YJZ_Fleck_WindReed,at,1.08f,bearing-70,bearing,1.32f,-14f);
            else if (style == 2)
                particles.Throw(WindDefs.YJZ_Fleck_WindEddy,at,1.00f,bearing-30,bearing,.42f,88f);
            else
                particles.Throw(WindDefs.YJZ_Fleck_WindBlade,at,.92f,bearing-65,bearing,.62f,28);
        }
        internal void Carry(Vector3 from,Vector3 to)
        {
            var direction=(to-from).normalized;
            Whirl(Flow.Pass,from,to,32);
            Touch(from,direction);Touch(to,direction);
        }
        internal void ShowWard(Pawn p)
        {
            if(!wards.Contains(p))wards.Add(p);
            Whirl(Flow.Parry,p.DrawPos,p.DrawPos,36);
            particles.Throw(WindDefs.YJZ_Fleck_WindBlade,p.DrawPos,1.25f,30,60,.95f,55);
        }
        internal void Catch(Vector3 point,Vector3 side)
        {
            if(!particles.Admit(ParticleGroup.Wind,point,4,6,8))return;
            float angle=Bearing(side);
            map.GetComponent<ElementMotion>().Play(SpellShape.Vortex,point,2f,1.55f,32,angle);
            particles.Throw(WindDefs.YJZ_Fleck_WindSeed,point,.47f,angle,angle,2.3f,100);
            particles.Throw(WindDefs.YJZ_Fleck_WindBlade,point,.68f,angle-70,angle+16,1.4f,-48);
        }
        internal void Rebound(Vector3 point,Vector3 direction,int charge)
        {
            float angle=Bearing(direction);
            map.GetComponent<ElementMotion>().Gust(point,point+direction*(2.1f+.35f*charge),true,charge);
            if(charge>=9)map.GetComponent<BellPressure>().Release(point,direction);
            int count=charge<3?1:charge<6?2:3;
            for(int i=0;i<count;i++)
            {
                float spread=(i-(count-1)*.5f)*19;
                particles.Throw(WindDefs.YJZ_Fleck_WindBlade,point,.95f+.14f*charge,angle-90+spread,angle+spread,3.2f+i*.85f,spread*1.6f);
            }
            if(charge>=6)
            {
                var offset=new Vector3(-direction.z,0,direction.x)*.36f;
                particles.Throw(WindDefs.YJZ_Fleck_WindSeed,point+offset,.52f,angle+30,angle+37,2.6f,95);
                particles.Throw(WindDefs.YJZ_Fleck_WindSeed,point-offset,.42f,angle-30,angle-34,2.1f,-75);
            }
        }
        public override void MapComponentTick()
        {
            int now=HolyLight.Now;
            if(map!=Find.CurrentMap || now%7!=0)return;
            foreach(var c in map.GetComponent<HolyMap>().casters)
            {
                var b=c.WindActive ? c.Bell : null;
                if(b?.Open!=true)continue;
                var side=new Vector3(-b.facing.z,0,b.facing.x);
                int beat=now/7,sign=beat%2==0?1:-1;
                float distance=.45f+(beat%5)*.43f;
                particles.Throw(WindDefs.YJZ_Fleck_WindSeed,b.Center+side*(sign*distance),.3f+b.Charge*.022f,
                    Bearing(side*sign),Bearing(side*sign),.65f+b.Charge*.11f,sign*72);
            }
        }
        private static void Sprite(Vector3 at,Material mat,float size,float angle)
        {
            at.y=AltitudeLayer.MoteOverhead.AltitudeFor();
            Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(at,Quaternion.AngleAxis(angle,Vector3.up),new Vector3(size,1,size)),mat,0);
        }
        private static Material Art(string name)=>MaterialPool.MatFrom("Yunjianzi/Yinxun/"+name,name=="Bell"?ShaderDatabase.Transparent:ShaderDatabase.TransparentPostLight);
        public override void MapComponentUpdate()
        {
            if(map!=Find.CurrentMap)return;
            int now=HolyLight.Now;
            var view=Find.CameraDriver.CurrentViewRect.ExpandedBy(2);
            bool Visible(Pawn p)=>p?.Spawned==true && p.Map==map && view.Contains(p.Position) && !p.Position.Fogged(map);
            DrawGusts(now,view);
            for(int i=wards.Count-1;i>=0;i--)
            {
                var p=wards[i];
                if(!p.Spawned || p.Map!=map || !p.health.hediffSet.HasHediff(WindDefs.YJZ_WindWard)){wards.RemoveAt(i);continue;}
                if(Visible(p))WindArt.Guard(p.DrawPos,now);
            }
            foreach(var c in map.GetComponent<HolyMap>().casters)
            {
                c.DrawMovingWind(map,now,view);
                if(!c.WindActive)continue;
                var target=c.WindTarget;
                if(Visible(target))
                {
                    bool ordered=c.UnderOrder(target);
                    WindArt.Mark(target.DrawPos,now,ordered);
                    if(ordered && Visible(c.Pawn))WindArt.Tailwind(c.Pawn.DrawPos,now);
                }
                var b=c.Bell;
                if(b==null)continue;
                foreach(var p in b.Bound)
                    if(Visible(p)&&WindDefs.Enemy(p,c.Pawn))
                        Sprite(p.DrawPos+new Vector3(0,0,-.19f),curl??=Art("WindCurl"),1.11f,18f*Mathf.Sin(now*.06f));
                if(!b.Open || !Visible(b.ward))continue;
                float sway=Mathf.Sin(now*(.12f+b.Charge*.012f));
                var head=b.Center+new Vector3(0,0,.42f+.035f*sway);
                var side=new Vector3(-b.facing.z,0,b.facing.x);
                float rise=.06f*sway;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var lip=b.Center+side*(sign*2.12f)+b.facing*rise;
                    Sprite(lip,silk??=Art("WindBlade"),.72f+b.Charge*.023f,Bearing(b.facing)+sign*(18f+5f*sway));
                }
                if(b.Charge>=7)
                {
                    // A brief inward roll before the ninth interception opens the front.
                    float beat=(now%26)/25f;
                    for(int sign=-1;sign<=1;sign+=2)
                        Sprite(b.Center+side*(sign*Mathf.Lerp(1.55f,.38f,beat)),curl??=Art("WindCurl"),
                            .63f+.26f*Mathf.Sin(Mathf.PI*beat),sign*(65f*beat+Bearing(b.facing)));
                }
                Sprite(head,bell??=Art("Bell"),.77f+.018f*b.Charge,(6f+b.Charge*.8f)*sway);
            }
        }
    }
}
