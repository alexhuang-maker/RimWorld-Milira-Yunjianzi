using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal sealed partial class CloudQilinMotion
    {
        const int BreathTicks=240, FinalSurge=193, LastBolt=224, ReleaseJet=LastBolt;
        const int BurstLife=54;
        public bool Exhaling => breath>=0 && BreathAge<BreathTicks;
        bool StormVisible => breath>=0 && BreathAge<LastBolt+BurstLife;
        public int BreathAge => Now-breath;
        public IntVec3 BreathCell => stormEnd.ToIntVec3();
        public int StrikeCount => strokes.Count;
        public IntVec3 StrikeCell(int i) => strokes[i].ToIntVec3();
        public static int PulseTime(int i) => 14+21*i;
        public int StrikeTime(int i) => 14+(LastBolt-14)*i/Mathf.Max(1,StrikeCount-1);
        public static float JetWidth(float distance) => Mathf.Min(5.8f,.39f*distance+.6f);
        List<Vector3> strokes=new List<Vector3>(7);
        Vector3 stormEnd,spineOrigin,spineEnd;
        StormLines storm;

        public void RecordStrike(Vector3 at)
        {
            if(strokes.Count<7)strokes.Add(at);
        }

        public void TickBreath(Pawn pawn)
        {
            if(breath<0)return;
            int age=Now-breath;
            if(!StormVisible || pawn.Downed || pawn.GetPosture()!=PawnPosture.Standing)
            {
                breath=-1;
                return;
            }
            // Battle Roar reduces ranged cooldown to 2/3. The exhalation
            // itself always lasts four seconds. Extend just this verb's stance
            // once, without refreshing it or blocking later interruptions.
            // StanceTick still has to decrement the first tick after this CompTick.
            if(age==1 && pawn.stances?.curStance is Stance_Cooldown stance &&
                stance.verb is Verb_CastAbility cast && cast.ability?.def.defName=="YJZ_SkyWyvernBreath")
                stance.ticksLeft=Mathf.Max(stance.ticksLeft,BreathTicks);
            // Sound belongs to game time, never to rendered frames.
            if(age==LastBolt && pawn.Map==Find.CurrentMap)
                pawn.Map.GetComponent<MapComponent_YunjianziPurpleLightning>().ThunderAt(stormEnd);
        }

        // The comp saves the damage cursors separately. The hit cells and
        // emission times must survive reload independently of any camera.
        public void ExposeBreath()
        {
            Scribe_Values.Look(ref breath,"yjz_qilinExhaleStart",-1);
            if(breath<0)return;
            Scribe_Values.Look(ref stormEnd,"yjz_qilinExhaleEnd");
            Scribe_Values.Look(ref breathFace,"yjz_qilinExhaleFace");
            Scribe_Collections.Look(ref strokes,"yjz_qilinReturnStrokes",LookMode.Value);
            if(strokes==null)strokes=new List<Vector3>(7);
        }

        static float BreathPressure(int age)
        {
            float flow=.74f+.12f*Mathf.Sin(age*.127f)+.065f*Mathf.Sin(age*.241f);
            float crest=Mix(FinalSurge,LastBolt,age);
            return Mix(0,12,age)*(flow+.50f*crest)*(1-Mix(ReleaseJet,BreathTicks,age));
        }

        void DrawStorm(Vector3 jaw,int stage)
        {
            var lines=storm??=new StormLines();
            lines.Clear();
            if(Exhaling)
            {
                int age=Now-breath;
                float pressure=BreathPressure(age);
                float opening=1-Mathf.Pow(1-Mix(6,28,age),2);
                float fade=1-Mix(LastBolt-2,LastBolt+9,age);
                BossVfx.StormImpact(stormEnd,3.9f*opening,age,fade,pressure);
                DrawJet(lines,jaw,age,pressure,fade);
                DrawReturnStrokes(lines,age,stage);
            }
            if(StormVisible && BreathAge>=FinalSurge)
                DrawBurst(lines,BreathAge-LastBolt);
            if(Now-spine>=0 && Now-spine<12)
            {
                float fade=1-(Now-spine)/12f;
                lines.Begin();
                for(int i=0;i<=20;i++)
                {
                    float t=i*.05f;
                    var lift=Vector3.forward*(Mathf.Sin(t*Mathf.PI)*(1.43f+.102f*StormLines.Noise(i*31)));
                    lines.Point(Vector3.Lerp(spineOrigin,spineEnd,t)+lift,.083f*fade);
                }
            }
            lines.Draw();
        }

        void DrawJet(StormLines lines,Vector3 jaw,int age,float pressure,float fade)
        {
            Vector3 delta=stormEnd-jaw;
            delta.y=0;
            float len=delta.magnitude;
            float transit=Mathf.Clamp(len*1.07f,5f,14f);
            float surge=Mathf.Min((age+1)/transit,1f);
            float finish=Mix(FinalSurge,LastBolt,age);
            var head=jaw+delta*surge;
            BossVfx.GoldenKnot(head,(1.04f+.66f*pressure+.42f*finish)*fade);
            BossVfx.GoldenKnot(jaw,(.50f+.30f*pressure)*(1-Mix(ReleaseJet-3,ReleaseJet+4,age)));
            if(len<.15f || fade<.01f)return;

            var normal=new Vector3(-delta.z,0,delta.x)/len;
            float yaw=-Mathf.Atan2(delta.z,delta.x)*Mathf.Rad2Deg;
            float spread=JetWidth(len);
            float width=spread*surge*(.69f+.36f*pressure+.17f*finish);
            float flow=age*.155f;
            DrawClouds(jaw,delta,normal,yaw,age,transit,spread,fade);

            for(int arm=-1;arm<=1;arm++)
            {
                lines.Begin(normal);
                for(int i=0;i<=28;i++)
                {
                    float t=i/28f;
                    float noise=StormLines.FlowNoise(i*41+arm*19,age);
                    float fork=.081f*noise+.064f*Mathf.Sin(12*t-1.84f*flow+arm);
                    float path=arm*(.274f+.058f*Mathf.Sin(flow*.89f-t*6))+fork;
                    var p=Vector3.Lerp(jaw,head,t)+normal*(width*t*path);
                    float weight=arm==0?.103f:.056f;
                    // Quench each segment in turn, from the mouth outward.
                    float charge=1-Mix(ReleaseJet-5+5*t,ReleaseJet+4+7*t,age);
                    lines.Point(p,weight*(.84f+.34f*pressure+.25f*finish)*charge*(1.12f-.83f*t));
                }
            }
        }

        void DrawReturnStrokes(StormLines lines,int age,int stage)
        {
            // The last strike has its own centre blast and afterglow.
            for(int i=0;i<strokes.Count-1;i++)
            {
                // Spread the existing four or seven impacts over the cast.
                // The last stroke lands just as the cloud reaches full volume.
                int dt=age-StrikeTime(i), life=23;
                if(dt<0 || dt>=life)continue;
                float f=1-Mix(4,life,dt);
                int seed=19*i+dt/5;
                float h=i==0?9.8f:4.55f+.95f*(i%3);
                var foot=strokes[i];
                float weight=i==0?.164f:.126f;
                lines.Bolt(foot,h,seed,f*weight);
                BossVfx.GoldenKnot(foot,f*(i==0?1.12f:.78f));
                BossVfx.JadeSplinters(foot,dt/(float)life,stage);
            }
        }

        // Continuous strips share vertices at bends. This keeps the emitting
        // core from breaking into bright squares between short line segments.
        sealed class StormLines
        {
            readonly Mesh core=new Mesh{name="CloudQilin_Core"}, bloom=new Mesh{name="CloudQilin_Bloom"};
            readonly List<Vector3> inner=new List<Vector3>(720),outer=new List<Vector3>(720);
            readonly List<int> indices=new List<int>(2100);
            readonly List<Vector2> uv=new List<Vector2>(720);
            static readonly float altitude=AltitudeLayer.PawnState.AltitudeFor()+.005f;
            Vector3 last,transverse;
            float lastWidth;
            int first;
            bool pending;
            public static float FlowNoise(int seed,int age)
            {
                int frame=age/5;
                return Mathf.Lerp(Noise(seed+frame),Noise(seed+frame+1),Ease((age%5)*.2f));
            }
            public void Release()
            {
                Object.Destroy(core);
                Object.Destroy(bloom);
            }
            public static float Noise(int seed) => Mathf.Repeat(Mathf.Sin(seed*12.783f)*4191.59f,1f)*2f-1f;
            public void Clear(){inner.Clear();outer.Clear();indices.Clear();uv.Clear();}
            public void Begin(Vector3 axis=default){first=inner.Count;pending=false;transverse=axis;}
            void Pair(Vector3 p,Vector3 across)
            {
                inner.Add(p-across*.38f);inner.Add(p+across*.38f);
                outer.Add(p-across*2.6f);outer.Add(p+across*2.6f);
                uv.Add(Vector2.zero);uv.Add(Vector2.right);
            }
            public void Point(Vector3 p,float width)
            {
                p.y=altitude;
                if(pending)
                {
                    Vector3 d=p-last;
                    if(d.sqrMagnitude<.000001f)return;
                    // Keep the halo from folding back over a sharp zigzag.
                    var n=transverse.sqrMagnitude>0?transverse:new Vector3(-d.z,0,d.x).normalized;
                    if(inner.Count==first)Pair(last,n*lastWidth);
                    int k=inner.Count;
                    Pair(p,n*width);
                    indices.Add(k-2);indices.Add(k-1);indices.Add(k);
                    indices.Add(k);indices.Add(k-1);indices.Add(k+1);
                }
                last=p;lastWidth=width;pending=true;
            }
            public void Bolt(Vector3 foot,float h,int seed,float width)
            {
                float drift=Noise(seed)*h*.15f;
                int count=Mathf.CeilToInt(h*2.1f);
                Vector3 a=foot,b=foot;
                Begin(Vector3.left);
                for(int j=0;j<=count;j++)
                {
                    float t=j/(float)count;
                    float zig=Noise(j+seed*37)*Mathf.Min(t*6,1f)*.36f;
                    var p=foot+new Vector3(drift*t+zig,0,h*t);
                    if(j==3)a=p;
                    if(j==6)b=p;
                    Point(p,width*(1.08f-.98f*t));
                }
                for(int arm=0;arm<2;arm++)
                {
                    Begin();
                    for(int i=0;i<=5;i++)
                    {
                        float t=i*.2f;
                        float x=(arm==0?1:-1)*t*(1+Noise(seed+5)*.32f);
                        Point((arm==0?a:b)+new Vector3(x,0,-t*(1.24f+Noise(i+seed)*.3f)),width*.45f*(1-t));
                    }
                }
            }
            public void Draw()
            {
                if(indices.Count==0)return;
                core.Clear();core.SetVertices(inner);core.SetUVs(0,uv);core.SetTriangles(indices,0);
                bloom.Clear();bloom.SetVertices(outer);bloom.SetUVs(0,uv);bloom.SetTriangles(indices,0);
                BossVfx.StormLight(core,bloom);
            }
        }
    }

    public static partial class BossVfx
    {
        static readonly Material StormCore=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.MoteGlow,Color.white);
        internal static void StormLight(Mesh core,Mesh bloom)
        {
            MeshAt(bloom,Vector3.zero,Vector3.one,0,new Color(1f,.65f,.15f,.83f),SanyuanBeamVfx.Ribbon);
            MeshAt(core,Vector3.zero,Vector3.one,0,new Color(1f,.97f,.77f),StormCore);
        }
        internal static void GoldenKnot(Vector3 at,float r)
        {
            MeshAt(MeshPool.plane10,at.WithY(CloudHeight+.01f),Vector3.one*r*2.45f,0,CloudGold,JadeLight);
        }
        internal static void StormImpact(Vector3 p,float radius,int age,float fade,float pressure)
        {
            if(radius<.05f)return;
            p.y=CloudHeight;
            float turn=age*.82f;
            float intensity=(.32f+.22f*pressure)*fade;
            Stamp(JadeBoundary,p,radius,0,Fade(CloudGold,intensity));
            Stamp(CloudBand,p,radius*.95f,turn,Fade(MistJade,.76f*intensity));
            for(int i=0;i<6;i++)
            {
                float a=(i*60-turn)*Mathf.Deg2Rad;
                var point=p+Rad(a,radius);
                CloudPrint(point,2.2f,Mathf.Sin(a),.72f*intensity,i%2==0);
                GoldenKnot(point,.41f*intensity);
            }
        }
    }
}
