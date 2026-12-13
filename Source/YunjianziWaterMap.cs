using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed class WaterTrack : IExposable
    {
        public Pawn owner;
        public IntVec3 cell;
        public int until;
        public void ExposeData()
        {
            Scribe_References.Look(ref owner,"owner");
            Scribe_Values.Look(ref cell,"cell");
            Scribe_Values.Look(ref until,"until");
        }
    }

    public sealed class WaterMap : MapComponent
    {
        internal const int LastTidePriority=3;
        private struct Crest
        {
            internal IntVec3 cell;
            internal float radius, facing;
            internal int start, life, priority, style, surfForm;
        }
        private readonly List<Crest> crests = new List<Crest>();
        private List<WaterTrack> tracks = new List<WaterTrack>();
        private static readonly string[] waterArt = { "Ripple", "RippleEcho", "RippleCrescent", "RippleRain" };
        private static readonly Material[,] water = new Material[waterArt.Length,8];
        private readonly VisualStyleCycle rippleStyles = new VisualStyleCycle(4, 0x47DC92AFu);
        private readonly VisualStyleCycle finalSurfForms = new VisualStyleCycle(3, 0xE249C173u);
        public WaterMap(Map map) : base(map) { }

        private static Vector3 Bearing(float degrees)
        {
            float rad=degrees*Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(rad),0,Mathf.Cos(rad));
        }
        internal void SpiritCurrent(WaterSpirit spirit)
        {
            var fx=map.GetComponent<ElementFlecks>();
            var at=spirit.DrawPos;
            if(!fx.Admit(ParticleGroup.WaterSpirit,at,5,4,11))return;
            float phase=(HolyLight.Now%360)*3.3f+spirit.thingIDNumber%360;
            for(int i=0;i<2;i++)
            {
                float a=phase+i*180;
                var rim=Bearing(a);
                var p=at+new Vector3(rim.x*.62f,0,.12f+rim.z*.32f);
                fx.Throw(WaterDefs.YJZ_Fleck_TidePearl,p,.40f+i*.14f,a,a+78,1.05f+i*.25f,32f);
            }
            if(spirit.pather.Moving)
            {
                float aft=spirit.Rotation.AsAngle+180f;
                fx.Throw(WaterDefs.YJZ_Fleck_TideFoam,at+Bearing(aft)*.50f,1.12f,aft,aft,.65f,-16f);
            }
        }

        private void ThrowLastTide(IntVec3 cell,int age)
        {
            var at=cell.ToVector3Shifted();
            var fx=map.GetComponent<ElementFlecks>();
            if(!fx.Admit(ParticleGroup.LastTide,at,4,3,5))return;
            int count=age==0?6:3;
            float t=age/54f;
            float radius=age==0?.55f:6f*(1f-(1f-t)*(1f-t));
            for(int i=0;i<count;i++)
            {
                // Spray detaches in fans: the faster drops lead and the flecks
                // on either side curl back into the slower wash.
                int fan=i/3+age/5, bead=i%3;
                float seed=(cell.x*29+cell.z*17)%360;
                float angle=seed+fan*107f+bead*(9f+fan*2f)+Mathf.Sin((fan+1)*2.4f+age*.045f)*18f;
                var p=at+Bearing(angle)*(radius*(.86f+.065f*Mathf.Sin(fan*1.7f+t*4f))+.06f*bead);
                bool early=age<=10;
                bool pearl=age==0 ? i%2==0 : age==5 || age==25 ? i==0 : age<=20 && i<2;
                var def=pearl ? WaterDefs.YJZ_Fleck_TidePearl : early ? WaterDefs.YJZ_Fleck_WaterSpray : WaterDefs.YJZ_Fleck_TideFoam;
                fx.Throw(def,p,(early?.87f:age<=25?1.03f:.90f)*(.78f+.17f*bead),angle,angle+(bead-1)*(age>=30?54f:16f),
                    Mathf.Lerp(5.5f,1f,age/40f)*(.8f+.23f*bead),(i%2==0?1:-1)*31f);
            }
        }

        internal void WallSplash(IntVec3 source,Pawn target)
        {
            var direction=(target.Position-source).ToVector3();
            if(direction.sqrMagnitude<.01f)direction=target.Rotation.FacingCell.ToVector3();
            var contact=target.Position.ToVector3Shifted()+direction.normalized*.44f;
            var fx=map.GetComponent<ElementFlecks>();
            if(!fx.Admit(ParticleGroup.Water,contact,6,8,12))return;
            float back=Mathf.Atan2(-direction.x,-direction.z)*Mathf.Rad2Deg;
            for(int i=-1;i<=1;i++)
                fx.Throw(WaterDefs.YJZ_Fleck_WaterSpray,contact,i==0?.57f:.41f,back+i*48f,back+i*48f,i==0?2.8f:2.1f,i*24f);
        }

        internal void Mark(Pawn owner, IntVec3 cell)
        {
            var track = tracks.Find(t => t.owner == owner && t.cell == cell);
            if (track == null)
                tracks.Add(track = new WaterTrack { owner=owner, cell=cell });
            track.until = HolyLight.Now + 360;
        }

        internal void CrestAt(IntVec3 cell, float radius, int priority)
        {
            int now = HolyLight.Now;
            float separation = priority == LastTidePriority ? 1f : priority == 0 ? 1.5f : radius * .85f;
            if (crests.Any(c => c.priority >= priority && now-c.start < 16 && c.cell.InHorDistOf(cell,separation))) return;
            int style = priority == LastTidePriority ? 5 : priority == 0 && radius<=1f ? rippleStyles.Next() :
                priority==0 ? 6 : priority==1 ? 7 : 4;
            var at=cell.ToVector3Shifted();
            var fx=map.GetComponent<ElementFlecks>();
            if(priority==LastTidePriority)ThrowLastTide(cell,0);
            else if(fx.Admit(ParticleGroup.Water,at,12,5,12))
            {
                int beads=priority==0?2:4;
                for(int i=0;i<beads;i++)
                {
                    float angle=(cell.x*19+cell.z*31+now+i*(priority==0 && style==3 ? 62f : 360f/beads))%360f,rad=angle*Mathf.Deg2Rad;
                    var outward=new Vector3(Mathf.Sin(rad),0,Mathf.Cos(rad));
                    fx.Throw(WaterDefs.YJZ_Fleck_WaterSpray,at+outward*.32f,priority==0?.35f:.50f,angle-12f,angle,1.3f+i*.14f,18f);
                }
            }
            int form=priority==LastTidePriority ? finalSurfForms.Next() : priority==2 ? 0 : priority==1 ? 2 : 1;
            crests.Add(new Crest { cell=cell, radius=radius, facing=(cell.x*29+cell.z*17+now%360*7)%360, surfForm=form, start=now, life=priority==LastTidePriority?54:priority==0 ? 28 : 44, priority=priority, style=style });
        }

        public override void MapComponentTick()
        {
            int now = HolyLight.Now;
            if (crests.Count > 0) crests.RemoveAll(c => now-c.start >= c.life);
            foreach(var crest in crests)
            {
                int age=now-crest.start;
                if(crest.priority==LastTidePriority && age>0 && age<=40 && age%5==0)ThrowLastTide(crest.cell,age);
            }
            if (tracks.Count == 0 || now % 12 != 0) return;
            tracks.RemoveAll(t => t.until <= now || t.owner?.Map != map);
            foreach (var track in tracks)
            {
                var cult=track.owner.TryGetComp<CompYunjianziCultivation>();
                if (cult?.HasSkill(YunjianziSkills.Boat)!=true) continue;
                foreach (var pawn in GenRadial.RadialDistinctThingsAround(track.cell,map,1.05f,true).OfType<Pawn>())
                    if (HolyLight.Ally(pawn,track.owner)) HolyLight.SetTimed(pawn,WaterDefs.YJZ_WaterBoat,1,300);
            }
        }

        private static void Draw(IntVec3 cell, float diameter, float alpha, bool wave, int style, float phase,float facing=0f,int surfForm=0)
        {
            if(style>=4)
            {
                WaterSurf.Draw(cell,diameter,alpha,phase,facing,surfForm);
                return;
            }
            int k=Mathf.Clamp(Mathf.RoundToInt(alpha*7),0,7);
            if(k==0) return;
            int index = style;
            var mat=water[index,k] ?? (water[index,k]=MaterialPool.MatFrom(
                WaterDefs.Folder+waterArt[index],ShaderDatabase.TransparentPostLight,
                new Color(1f,1f,1f,k/7f)));
            var pos=cell.ToVector3Shifted();
            pos.y=AltitudeLayer.Filth.AltitudeFor()+.007f;
            float turn = ((cell.x * 23 + cell.z * 41) % 180) + phase * (style == 2 ? 26f : 6f);
            Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(pos,Quaternion.AngleAxis(turn, Vector3.up),
                new Vector3(diameter,1,diameter)),mat,0);
        }

        public override void MapComponentUpdate()
        {
            if(map!=Find.CurrentMap || (crests.Count==0 && tracks.Count==0)) return;
            int now=HolyLight.Now;
            var view=Find.CameraDriver.CurrentViewRect.ExpandedBy(8);
            int shown=0;
            for(int i=tracks.Count-1;i>=0 && shown<16;i--)
            {
                var t=tracks[i];
                if(t.until<=now || !view.Contains(t.cell) || t.cell.Fogged(map)) continue;
                float phase=(now+t.cell.x*17+t.cell.z*11)%84/84f;
                Draw(t.cell,.78f+.12f*phase,Mathf.Min(1f,(t.until-now)/75f)*(.70f+.13f*Mathf.Sin(phase*6.28f)),false,(t.cell.x*13+t.cell.z*7)&3,phase);
                shown++;
            }
            int large=0,small=0;
            for(int priority=LastTidePriority;priority>=0;priority--)
                for(int i=crests.Count-1;i>=0;i--)
                {
                    var c=crests[i];
                    if(c.priority!=priority || !view.Contains(c.cell) || c.cell.Fogged(map)) continue;
                    if(priority==0 ? small>=5 : large>=4) break;
                    float t=Mathf.Clamp01((now-c.start)/(float)c.life);
                    float expansion = c.style == 1 ? t*(2f-t) : c.style == 3 ? t*t : t;
                    // Keep the summon ripple compact. A combat surge reaches its
                    // actual radius before fading, with a quieter opacity than the main wave.
                    float size=priority==0 && c.radius<=1f ? .55f+.72f*expansion :
                        Mathf.Lerp(.6f,c.radius*2,priority==0 ? Mathf.Min(1f,expansion*1.3f) : 1-(1-t)*(1-t));
                    float opacity=priority==1 ? .64f : priority==0 && c.radius>1f ? .58f : .90f;
                    Draw(c.cell,size,Mathf.Min(1f,(1-t)*3.5f)*opacity,priority!=0,c.style,t,c.facing,c.surfForm);
                    if(priority==0) small++; else large++;
                }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref tracks,"lianyanWaterTracks",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit) tracks ??= new List<WaterTrack>();
        }
    }
}
