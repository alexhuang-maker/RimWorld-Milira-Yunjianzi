using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed class WaterTrack : IExposable
    {
        internal const int ExpansionTicks = 60, HoldTicks = 90;
        public Pawn owner;
        public IntVec3 cell;
        internal int start;
        internal int style;
        internal int facing;
        // Zero belongs to the caster or their water spirit. A friend carries
        // a weaker wake attributed to the caster, even after leaving the aura.
        internal int escortId;
        internal bool qilinUsed;
        private int RealmPenalty => escortId==0 ? 0 : 2;
        internal int End => start + ExpansionTicks + HoldTicks;

        internal float RadiusAt(int now)
        {
            float t = Mathf.Clamp01((now - start) / (float)ExpansionTicks);
            int realm = owner is WaterSpirit {gateWard:true} ? 4 : owner.TryGetComp<CompYunjianziCultivation>()?.Realm ?? 1;
            // Only the travel of the front varies. All styles reach the same
            // radius on tick 60 and hold it for the next 90 ticks.
            float progress = style switch
            {
                1 => t * (2f - t),
                2 => t * t * (3f - 2f * t),
                _ => t * (1.6f - .6f * t)
            };
            return Mathf.Lerp(.4f, WaterMap.RippleRadius(realm - RealmPenalty), progress);
        }

        public void ExposeData()
        {
            Scribe_References.Look(ref owner,"owner");
            Scribe_Values.Look(ref cell,"cell");
            Scribe_Values.Look(ref start,"start",-1);
            Scribe_Values.Look(ref style,"style",0);
            Scribe_Values.Look(ref facing,"facing",-1);
            Scribe_Values.Look(ref escortId,"escortId");
            Scribe_Values.Look(ref qilinUsed,"qilinUsed");
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                // Keep existing wakes alive when their old sprite was retired.
                if (style == 3) style = 0;
                if (facing < 0) facing = (cell.x * 23 + cell.z * 41) % 180;
            }
            if (Scribe.mode == LoadSaveMode.LoadingVars && start == -1)
            {
                // Previous saves recorded the end of a six-second footprint.
                int until = 0;
                Scribe_Values.Look(ref until,"until");
                start = until - 360;
            }
        }
    }

    public sealed class WaterMap : MapComponent
    {
        // One wave per cast, independent of how many enemies it pushed.
        // Re-evaluate the area when the water returns, including line of sight.
        private sealed class Undertow : IExposable
        {
            public Pawn owner;
            public int due;
            public bool high;
            public int realm;
            public int Radius => high ? 8 : 5;
            public bool CarriesWind(int now) => now >= due - 180 && now < due;
            public void ExposeData()
            {
                Scribe_References.Look(ref owner,"owner");
                Scribe_Values.Look(ref due,"due");
                Scribe_Values.Look(ref high,"high");
                Scribe_Values.Look(ref realm,"realm");
            }
        }
        private List<Undertow> undertows = new List<Undertow>();
        internal void LeaveUndertow(Pawn caster,bool high,int realm=0)
        {
            undertows.Add(new Undertow { owner=caster, due=HolyLight.Now+270, high=high, realm=realm });
        }
        // The returning wave follows its caster. Wind uses the same pending
        // wave, range and sight test, without creating a second attack area.
        internal bool HasPendingUndertow(Pawn caster)
        {
            foreach (var wave in undertows)
                if (wave.owner == caster && wave.due > HolyLight.Now) return true;
            return false;
        }
        // Give the outgoing wave its full displacement before the wind starts pulling inward.
        internal int EarliestWindGather(Pawn caster)
        {
            int earliest=0;
            foreach(var wave in undertows)
                if(wave.owner==caster)earliest=Mathf.Max(earliest,wave.due-180);
            return earliest;
        }
        internal bool WithinWindTide(Pawn caster, IntVec3 at)
        {
            foreach (var wave in undertows)
                if (wave.owner == caster && wave.CarriesWind(HolyLight.Now) &&
                    caster.Position.InHorDistOf(at, wave.Radius) && GenSight.LineOfSight(caster.Position,at,map,true))
                    return true;
            return false;
        }
        private void TickUndertows(int now)
        {
            for (int i=undertows.Count-1;i>=0;i--)
            {
                var wave=undertows[i];
                if (now<wave.due) continue;
                undertows.RemoveAt(i);
                var caster=wave.owner;
                if (caster?.Spawned!=true || caster.Map!=map || caster.Dead || caster.Downed ||
                    caster.TryGetComp<CompYunjianziCultivation>()?.HasSkill(YunjianziSkills.Wave)!=true) continue;
                var center=caster.Position;
                int radius=wave.Radius;
                var victims=GenRadial.RadialDistinctThingsAround(center,map,radius,true).OfType<Pawn>()
                    .Where(p=>WindDefs.Enemy(p,caster) && GenSight.LineOfSight(center,p.Position,map,true)).ToArray();
                if (victims.Length==0) continue;
                CrestAt(center,radius,1);
                foreach (var victim in victims)
                    if (WindDefs.Enemy(victim,caster))
                        WaterSurge.Impact(victim,caster,WaterSurge.ReturnDamage(wave.realm,wave.high));
            }
        }
        internal const int LastTidePriority=3;
        internal const int BoatLayers = 3;

        // Both the caster's steps and the spirits' wakes use the owner's
        // current realm. Old tracks and saves need no stored radius.
        internal static float RippleRadius(int realm) => 3f + .75f * (Mathf.Clamp(realm, 1, 5) - 1);
        private struct Crest
        {
            internal IntVec3 cell;
            internal float radius, facing;
            internal int start, life, priority, style, surfForm;
        }
        private readonly List<Crest> crests = new List<Crest>();
        private List<WaterTrack> tracks = new List<WaterTrack>();
        private readonly List<(WaterTrack track, float radius)> active = new List<(WaterTrack, float)>();
        private HashSet<Pawn> recipients = new HashSet<Pawn>(), covered = new HashSet<Pawn>();
        private bool reconcileBoat;
        private static readonly string[] waterArt = { "Ripple", "RippleEcho", "RippleCrescent" };
        private static readonly Material[,] water = new Material[waterArt.Length,8];
        private static Mesh crescent;
        // Sample with replacement, independently of the game's random stream.
        private readonly System.Random rippleRandom = new System.Random();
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

        internal bool FreshEscort(Pawn owner,Pawn ally)
        {
            int now=HolyLight.Now;
            for(int i=tracks.Count-1;i>=0 && tracks[i].start==now;i--)
            {
                var t=tracks[i];
                if(t.owner==owner && t.escortId==ally.thingIDNumber && t.cell==ally.Position) return true;
            }
            return false;
        }

        internal void Mark(Pawn owner, IntVec3 cell, Pawn escort=null)
        {
            // A stationary caster calls Mark every six ticks. Let the original
            // wave finish before the next one starts at the same point.
            int now = HolyLight.Now;
            int escortId=escort?.thingIDNumber ?? 0;
            bool latest=true;
            for (int i=tracks.Count-1; i>=0; i--)
            {
                var track=tracks[i];
                if (track.owner != owner || track.escortId != escortId) continue;
                if (now >= track.End) break;
                if (track.cell == cell || (latest && escort?.pather?.Moving==true && track.cell.DistanceToSquared(cell)<4)) return;
                latest=false;
            }
            tracks.Add(new WaterTrack
            {
                owner = owner, cell = cell, start = now, escortId = escortId,
                style = rippleRandom.Next(waterArt.Length), facing = rippleRandom.Next(360)
            });
        }

        internal void CrestAt(IntVec3 cell, float radius, int priority)
        {
            int now = HolyLight.Now;
            float separation = priority == LastTidePriority ? 1f : priority == 0 ? 1.5f : radius * .85f;
            if (crests.Any(c => c.priority >= priority && now-c.start < 16 && c.cell.InHorDistOf(cell,separation))) return;
            bool ripple = priority == 0 && radius <= 1f;
            int style = priority == LastTidePriority ? 5 : ripple ? rippleRandom.Next(waterArt.Length) :
                priority==0 ? 6 : priority==1 ? 7 : 4;
            float facing = ripple ? rippleRandom.Next(360) : (cell.x*29+cell.z*17+now%360*7)%360;
            var at=cell.ToVector3Shifted();
            var fx=map.GetComponent<ElementFlecks>();
            if(priority==LastTidePriority)ThrowLastTide(cell,0);
            else if(fx.Admit(ParticleGroup.Water,at,12,5,12))
            {
                int beads=priority==0?2:4;
                for(int i=0;i<beads;i++)
                {
                    float angle=((ripple ? facing : cell.x*19+cell.z*31+now)+i*360f/beads)%360f,rad=angle*Mathf.Deg2Rad;
                    var outward=new Vector3(Mathf.Sin(rad),0,Mathf.Cos(rad));
                    fx.Throw(WaterDefs.YJZ_Fleck_WaterSpray,at+outward*.32f,priority==0?.35f:.50f,angle-12f,angle,1.3f+i*.14f,18f);
                }
            }
            int form=priority==LastTidePriority ? finalSurfForms.Next() : priority==2 ? 0 : priority==1 ? 2 : 1;
            crests.Add(new Crest { cell=cell, radius=radius, facing=facing, surfForm=form, start=now, life=priority==LastTidePriority?54:priority==0 ? 28 : 44, priority=priority, style=style });
        }

        public override void MapComponentTick()
        {
            int now = HolyLight.Now;
            if (undertows.Count>0) TickUndertows(now);
            if (crests.Count > 0) crests.RemoveAll(c => now-c.start >= c.life);
            foreach(var crest in crests)
            {
                int age=now-crest.start;
                if(crest.priority==LastTidePriority && age>0 && age<=40 && age%5==0)ThrowLastTide(crest.cell,age);
            }
            if (tracks.Count == 0 && recipients.Count == 0 && !reconcileBoat) return;
            active.Clear();
            for (int i = tracks.Count - 1; i >= 0; i--)
            {
                var track = tracks[i];
                if (track?.owner?.Map != map || now >= track.End)
                {
                    tracks.RemoveAt(i);
                    continue;
                }
                var cult=track.owner.TryGetComp<CompYunjianziCultivation>();
                if (!track.qilinUsed && CompYunjianziSkyWyvern.ForMaster(track.owner)?.RideWave(track,now)==true)
                    track.qilinUsed=true;
                if (track.owner is not WaterSpirit {gateWard:true} && cult?.HasSkill(YunjianziSkills.Boat)!=true) continue;
                active.Add((track, track.RadiusAt(now)));
            }
            if (active.Count == 0 && recipients.Count == 0 && !reconcileBoat) return;
            // Check pawn cells directly. No radial thing searches or delayed
            // refreshes: crossing the front or losing a wave changes this tick.
            foreach (var pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (reconcileBoat && pawn.health.hediffSet.HasHediff(WaterDefs.YJZ_WaterBoat))
                    recipients.Add(pawn);
                int layers = 0, remaining = 0;
                foreach (var (track, radius) in active)
                {
                    if (!pawn.Position.InHorDistOf(track.cell, radius) || !HolyLight.Ally(pawn, track.owner)) continue;
                    // Newest first. The last covering wave sets the expiry.
                    if (layers == 0) remaining = track.End - now;
                    if (++layers == BoatLayers) break;
                }
                if (layers == 0) continue;
                covered.Add(pawn);
                HolyLight.SetTimed(pawn, WaterDefs.YJZ_WaterBoat, layers, remaining);
            }
            reconcileBoat = false;
            foreach (var pawn in recipients)
                if (!covered.Contains(pawn) && pawn.health?.hediffSet.GetFirstHediffOfDef(WaterDefs.YJZ_WaterBoat) is Hediff h)
                    pawn.health.RemoveHediff(h);
            recipients.Clear();
            (recipients, covered) = (covered, recipients);
        }

        private static void Draw(IntVec3 cell, float diameter, float alpha, bool wave, int style, float phase,float facing=0f,int surfForm=0)
        {
            if(style>=4)
            {
                WaterSurf.Draw(cell,diameter,alpha,phase,facing,surfForm);
                return;
            }
            float turn = facing + phase * (style == 2 ? 26f : 6f);
            DrawSprite(cell, style, diameter, diameter, turn, alpha);
        }

        private static void DrawSprite(IntVec3 cell, int style, float width, float depth, float turn, float alpha, Mesh sprite = null)
        {
            int k=Mathf.Clamp(Mathf.RoundToInt(alpha*7),0,7);
            if(k==0) return;
            var mat=water[style,k] ?? (water[style,k]=MaterialPool.MatFrom(
                WaterDefs.Folder+waterArt[style],ShaderDatabase.TransparentPostLight,
                new Color(1f,1f,1f,k/7f)));
            var pos=cell.ToVector3Shifted();
            pos.y=AltitudeLayer.Filth.AltitudeFor()+.007f;
            Graphics.DrawMesh(sprite ?? MeshPool.plane10,Matrix4x4.TRS(pos,Quaternion.AngleAxis(turn, Vector3.up),
                new Vector3(width,1,depth)),mat,0);
        }

        // Reproject the shallow painted crescent without stretching its brush width.
        private static Mesh FitCrescent()
        {
            const int steps = 80;
            var vertices = new Vector3[(steps+1)*2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[steps*6];
            var center = new Vector2(79.5f, 80.6f);
            var axes = new Vector2(66f, 19.5f);
            for (int i=0; i<=steps; i++)
            {
                float angle = 2f * Mathf.PI * i / steps;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var sample = Vector2.Scale(axes, direction);
                int j = i*2;
                for (int side=0; side<2; side++)
                {
                    var pixel = center + sample * (side==0 ? .45f : 1.2f);
                    uv[j+side] = new Vector2(pixel.x/160f, 1f-pixel.y/160f);
                    var point = direction * (side==0 ? .755f : 1.12f);
                    vertices[j+side] = new Vector3(point.x, 0, -point.y);
                }
                if (i==steps) break;
                int k = i*6;
                triangles[k]=j; triangles[k+1]=j+1; triangles[k+2]=j+3;
                triangles[k+3]=j; triangles[k+4]=j+3; triangles[k+5]=j+2;
            }
            var mesh = new Mesh { name="YJZ_CrescentUV", vertices=vertices, uv=uv, triangles=triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void DrawFootstep(WaterTrack track, int now)
        {
            var cell = track.cell;
            float radius = track.RadiusAt(now);
            float phase = (now - track.start) / (float)WaterTrack.ExpansionTicks;
            float angle = track.facing;
            float fade = Mathf.Clamp((track.End - now) / 16f, .30f, 1f);
            float alpha = Mathf.Lerp(.82f, .48f, phase) * fade;

            // Scale the original brushwork by its visible half-axes in pixels,
            // not by the transparent padding on the square sprite.
            switch (track.style)
            {
                case 1: // Echo, with the inner stroke trailing the leading edge.
                    DrawSprite(cell, 1, radius * (160f/66f), radius * (160f/58f), angle - 12f*phase, alpha);
                    break;
                case 2: // The crest in the original side-on crescent is very flat.
                    DrawSprite(cell, 2, radius, radius, angle + 26f*phase, alpha*.93f, crescent ??= FitCrescent());
                    break;
                default:
                    DrawSprite(cell, 0, radius * (512f/204f), radius * (512f/204f), angle + 6f*phase, alpha);
                    break;
            }
        }

        public override void MapComponentUpdate()
        {
            if(map!=Find.CurrentMap || (crests.Count==0 && tracks.Count==0)) return;
            int now=HolyLight.Now;
            var view=Find.CameraDriver.CurrentViewRect.ExpandedBy(8);
            for(int i=tracks.Count-1;i>=0;i--)
            {
                var t=tracks[i];
                if(t?.owner?.Map != map || t.End<=now || !view.Contains(t.cell) || t.cell.Fogged(map)) continue;
                DrawFootstep(t, now);
            }
            int large=0,small=0;
            for(int priority=LastTidePriority;priority>=0;priority--)
                for(int i=crests.Count-1;i>=0;i--)
                {
                    var c=crests[i];
                    if(c.priority!=priority || !view.Contains(c.cell) || c.cell.Fogged(map)) continue;
                    if(priority==0 ? small>=5 : large>=4) break;
                    float t=Mathf.Clamp01((now-c.start)/(float)c.life);
                    float expansion = c.style == 1 ? t*(2f-t) : t;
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
            Scribe_Collections.Look(ref undertows,"yjzUndertows",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                tracks ??= new List<WaterTrack>();
                undertows ??= new List<Undertow>();
                reconcileBoat = true;
            }
        }
    }

}
