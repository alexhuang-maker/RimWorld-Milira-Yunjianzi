#if NET10_0_OR_GREATER
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompCloudSwordArray
    {
        // Two hands, a spare builder, two cleaners. The poses are visual only.
        private readonly SwordWorkArt.Flight[] workBlades = new SwordWorkArt.Flight[5];

        private void DrawWork(Pawn p)
        {
            int now = Find.TickManager.TicksGame;
            if (checkedMap != p.Map.uniqueID || !clear || now-checkedAt > 12 || p.InMentalState || !p.Awake()) return;
            bool focus = pair.Assigned && now-pair.last <= 12 && p.CurJob?.targetA == pair.target;
            DrawBlade(p, focus ? pair : null, 0, now);
            DrawBlade(p, focus ? pair : null, 1, now);
            DrawBlade(p, focus && pair.task == helper.task ? helper : null, 2, now);
            for (int i=0; i<cleaners.Length; i++) DrawBlade(p, cleaners[i], i+3, now);
        }

        private void DrawBlade(Pawn p, Sortie s, int slot, int now)
        {
            ref var blade = ref workBlades[slot];
            if (s?.Assigned == true && (!s.target.HasThing || s.target.Thing.Spawned && s.target.Thing.Map == p.Map))
            {
                Vector3 at = s.target.HasThing ? s.target.Thing.DrawPos : s.target.Cell.ToVector3Shifted();
                var cell = at.ToIntVec3();
                if (cell.InBounds(p.Map) && !cell.Fogged(p.Map))
                {
                    blade.Work(p.DrawPos, at+s.workOffset, s.task, slot, now, s.started, s.flight);
                    return;
                }
            }
            blade.Recall(p.DrawPos, slot, now);
        }
    }

    [StaticConstructorOnStartup]
    internal static class SwordWorkArt
    {
        static readonly Color Jade = new Color(.17f,.95f,.77f), Gold = new Color(1,.63f,.18f),
            Pearl = new Color(.83f,1,.98f), Frost = new Color(.35f,.81f,1), Leaf = new Color(.59f,1,.39f);
        static readonly MaterialPropertyBlock Ink = new MaterialPropertyBlock();
        static readonly Material Light = Brush();
        // A continuous narrow core with a soft edge. A second pass travels along it.
        static readonly Material Thread = BeamMaterial();

        // Vanilla Graphic_Cluster.Print paints the first patch off the cell centre.
        // Match that patch once per assignment. It stays put as the filth thins.
        internal static Vector3 SurfaceOffset(Thing target)
        {
            if (target is not Filth || target.def.graphicData?.graphicClass != typeof(Graphic_Cluster))
                return Vector3.zero;
            Rand.PushState(target.Position.GetHashCode());
            try
            {
                _ = Rand.Int; // MatSingle chooses the texture before placement.
                return new Vector3(Rand.Range(-.45f,.45f),0,Rand.Range(-.45f,.45f));
            }
            finally { Rand.PopState(); }
        }

        static Material BeamMaterial()
        {
            var tex = new Texture2D(64,32,TextureFormat.RGBA32,false) {
                name="YJZ_WorkThread",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var px = new Color[64*32];
            for (int i=0;i<px.Length;i++)
            {
                float x=(i%64-31.5f)/32, z=(i/64-15.5f)/16;
                float a=(.28f*Mathf.Exp(-6*x*x)+.78f*Mathf.Exp(-148*x*x))*Mathf.Clamp01((1-z*z)*6);
                px[i]=new Color(1,1,1,Mathf.Clamp01(a));
            }
            tex.SetPixels(px);
            tex.Apply(false,true);
            return MaterialPool.MatFrom(tex,ShaderDatabase.MoteGlow,Color.white);
        }

        static Material Brush()
        {
            var tex=new Texture2D(64,64,TextureFormat.RGBA32,false){
                name="YJZ_CloudSwordWorkInk",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var px=new Color[64*64];
            for(int i=0;i<px.Length;i++){
                float x=(i%64-31.5f)/32,y=(i/64-31.5f)/32;
                float r=x*x+y*y;
                float a=Mathf.Exp(-4*r)*.48f+Mathf.Exp(-36*r)*.8f;
                px[i]=new Color(1,1,1,Mathf.Clamp01(a));
            }
            tex.SetPixels(px);tex.Apply(false,true);
            return MaterialPool.MatFrom(tex,ShaderDatabase.MoteGlow,Color.white);
        }

        static Vector3 Ray(float a)=>new Vector3(Mathf.Sin(a*Mathf.Deg2Rad),0,Mathf.Cos(a*Mathf.Deg2Rad));
        static void Mark(Mesh m,Vector3 pos,float yaw,float x,float z,Color c,float a,Material material=null)
        {
            if(a<=.01f)return;
            Ink.SetColor("_Color",new Color(c.r,c.g,c.b,Mathf.Clamp01(a)));
            Graphics.DrawMesh(m,Matrix4x4.TRS(pos,Quaternion.AngleAxis(yaw,Vector3.up),
                new Vector3(x,1,z)),material ?? Light,0,null,0,Ink);
        }
        static void Glint(Vector3 p,float r,Color c,float a)
        {
            Mark(MeshPool.plane10,p,0,r*2,r*2,c,a*.62f);
            Mark(MeshPool.plane10,p,0,r*.23f,r*1.36f,Pearl,a);
            Mark(MeshPool.plane10,p,90,r*.19f,r*1.14f,Pearl,a);
        }
        static void Stroke(Vector3 a,Vector3 b,float width,Color color,float opacity)
        {
            Vector3 vec=b-a;
            Mark(MeshPool.plane10,(a+b)*.5f,Mathf.Atan2(vec.x,vec.z)*Mathf.Rad2Deg,width,vec.magnitude*1.75f,color,opacity);
        }
        static float Bearing(Vector3 v) => Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
        static void Beam(Vector3 tip, Vector3 end, Color tint, float time, float strength)
        {
            Vector3 ray = end-tip;
            float yaw = Bearing(ray);
            Mark(MeshPool.plane10, (tip+end)*.5f, yaw, .19f, ray.magnitude, tint, strength*.85f, Thread);
            float u = Mathf.Repeat(time/26f,1f);
            float fade = Mathf.Sin(u*Mathf.PI);
            Mark(MeshPool.plane10, tip+ray*u, yaw, .095f, .54f*fade, Pearl, strength*fade);
            Mark(MeshPool.plane10, tip+ray*u, yaw, .26f, .27f, tint, .44f*strength*fade);
            Glint(tip,.15f,tint,strength*.7f);
        }

        // Drift is sampled in game ticks, so pause and game speed affect the whole pose.
        internal struct Flight
        {
            int launch, seen, returning, duration;
            bool visible;
            Vector3 origin, axis, pos;
            float yaw, startYaw, scale, startScale;

            static Vector3 Curve(Vector3 a, Vector3 b, float hand, float u)
            {
                Vector3 span = b-a;
                Vector3 bend = new Vector3(-span.z,0,span.x)*(.20f*hand);
                return a + span*u + bend*(4*u*(1-u));
            }

            void Travel(Vector3 dest, int slot, float u, float finalYaw, float finalScale)
            {
                float t = Mathf.SmoothStep(0,1,u);
                float side = slot%2==0 ? 1 : -1;
                var back = Curve(origin,dest,side,Mathf.Max(0,t-.16f));
                pos = Curve(origin,dest,side,t);
                var ahead = Curve(origin,dest,side,Mathf.Min(1,t+.05f));
                float bank = Mathf.LerpAngle(startYaw,Bearing(ahead-back),Mathf.Clamp01(u*4));
                yaw = Mathf.LerpAngle(bank,finalYaw,Mathf.SmoothStep(0,1,Mathf.Clamp01((u-.28f)/.72f)));
                scale = Mathf.Lerp(startScale,finalScale,t);
                if (t>.01f && t<.99f) Stroke(back,pos,.11f,SwordPalette.Edge,.65f*Mathf.Sin(t*Mathf.PI));
            }

            void Show(int slot, float speed)
            {
                if (scale<.03f) return;
                CloudSwordSpirit.Draw(Matrix4x4.TRS(pos,Quaternion.AngleAxis(yaw,Vector3.up),
                    new Vector3(scale,1,scale)),slot,speed);
            }

            internal void Work(Vector3 from, Vector3 at, SwordTask task, int slot, int now, int started, int flight)
            {
                from.y=at.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.002f*slot;
                float side = slot%2==0 ? -1 : 1;
                if (!visible || launch!=started || returning!=0)
                {
                    // Fix the approach axis at launch. A walking owner must not drag
                    // a cleaning blade around a stationary patch of dirt.
                    axis = at-from;
                    if (axis.sqrMagnitude<.01f) axis=Vector3.forward;
                    bool redirect = visible && now>=seen && now-seen<10;
                    origin = redirect ? pos : from+Ray(Bearing(axis)+side*100)*.38f;
                    startScale = redirect ? scale : .08f;
                    startYaw = redirect ? yaw : Bearing(axis)+side*65;
                    launch=started;
                    returning=0;
                    visible=true;
                }
                seen=now;
                int elapsed=now-started-flight;
                float time=Mathf.Max(0,elapsed);
                bool sweep=task is SwordTask.Clean or SwordTask.Snow or SwordTask.Reap;
                bool hard=task is SwordTask.Mine or SwordTask.Dismantle;
                Color tint=task==SwordTask.Reap ? Leaf : sweep ? Frost : hard ? Gold : Jade;
                float phase=time*.042f+slot*2.31f;
                float range=task==SwordTask.Craft ? 1.83f : sweep ? 2.13f : 1.96f;
                // Only the pair shares a target. Approach separate cleaning patches
                // from the same flank so the two beams don't point at one another.
                float flank=slot<2 ? side*(54f+13*Mathf.Sin(phase*.63f))
                    : slot==2 ? -92f+8*Mathf.Sin(phase)
                    : 63f+6*Mathf.Sin(phase*.63f);
                float angle=Bearing(axis)+flank;
                var station=at+Ray(angle)*(range+.17f*Mathf.Sin(phase));
                station.z+=.09f*Mathf.Sin(phase*1.37f);
                // A small swath across the actual work surface, never a full spin.
                float scan=Mathf.Sin(time*(sweep ? .089f : .063f)+slot*.48f);
                var end=at+new Vector3((sweep ? .17f : .11f)*scan,0,
                    (sweep ? -.055f : .09f)+side*.05f+.054f*Mathf.Sin(phase*1.76f));
                var aim=end-station;
                float facing=Bearing(aim);
                float length=slot<2 ? 1.10f : .92f;
                if (elapsed<0)
                {
                    float u=Mathf.Clamp01((float)(now-started)/flight);
                    Travel(station,slot,u,facing,length);
                    Show(slot,1-u*u);
                    return;
                }
                pos=station;
                yaw=facing;
                scale=length;
                Show(slot,0);
                float strength=Mathf.Clamp01((elapsed+1)*.25f)*(.88f+.12f*Mathf.Sin(time*.34f+slot));
                Beam(pos+Ray(yaw)*(.47f*scale),end,SwordPalette.Edge,time+slot*8,strength);
                Contact(end,tint,strength,time,slot,hard,sweep);
            }

            internal void Recall(Vector3 owner, int slot, int now)
            {
                if (!visible) return;
                if (now<seen || now-seen>12) {visible=false;return;}
                seen=now;
                owner.y=pos.y;
                if (returning==0)
                {
                    returning=now;
                    origin=pos;
                    startYaw=yaw;
                    startScale=scale;
                    duration=14+Mathf.CeilToInt((owner-pos).magnitude*1.6f);
                }
                float u=(float)(now-returning)/duration;
                if (u>=1) {visible=false;return;}
                Travel(owner,slot,u,Bearing(owner-origin),0);
                Show(slot,Mathf.Sin(u*Mathf.PI));
            }
        }

        static void Contact(Vector3 end, Color tint, float strength, float time, int slot, bool hard, bool sweep)
        {
            Glint(end,hard ? .34f : .26f,tint,strength);
            int count=hard ? 4 : 2;
            for (int i=0;i<count;i++)
            {
                float cycle=time/(hard ? 14 : 23)+i*.47f+slot*.61f;
                float t=Mathf.Repeat(cycle,1);
                float angle=slot*127+i*91+Mathf.Floor(cycle)*57;
                var dir=Ray(angle);
                var p=end+dir*((hard ? .46f : .26f)*t);
                p.z+=hard ? .82f*t*(1-t) : .22f*t;
                float fade=strength*(1-t);
                if (hard) Stroke(p,p+dir*.13f,.065f,i%2==0 ? Gold : Pearl,fade);
                else Mark(MeshPool.plane10,p,angle+t*90,.066f,sweep ? .18f : .11f,tint,fade);
            }
        }
    }
}
#endif
