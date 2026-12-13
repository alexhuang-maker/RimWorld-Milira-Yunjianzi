using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public enum BossVfxKind { FeatherImpact, WellBeat, CrowAbsorb, CrowExhale, CrowNova, CrowPhase, CrowWake, TruthHit, TruthBreak, TruthRebuild, TruthMend, TruthCopy, TruthInterrupt, TruthStrike, TruthBoundary }

    // Transient visuals are map-owned and bounded. Persistent channels derive from saved combat timers.
    public class MapComponent_YunjianziBossVfx:MapComponent
    {
        public struct Burst
        {public BossVfxKind kind;public Vector3 from,to;public float size;public int born,duration,shape;public Pawn owner;public Rot4 facing;}
        readonly List<Burst> bursts=new List<Burst>();
        public int ActiveCount=>bursts.Count;
        public const int Limit=128;
        public MapComponent_YunjianziBossVfx(Map map):base(map){}
        public void Add(BossVfxKind kind,Vector3 from,Vector3 to,float size,int duration,int shape,Pawn owner)
        {
            int now=Find.TickManager.TicksGame;
            // Automatic weapons must not allocate a new field-hit effect for every pellet.
            if(kind==BossVfxKind.TruthBoundary||kind==BossVfxKind.TruthHit)
                for(int i=bursts.Count-1;i>=Math.Max(0,bursts.Count-8);i--)
                    if(bursts[i].kind==kind&&bursts[i].owner==owner&&now-bursts[i].born<4&&(bursts[i].from-from).sqrMagnitude<2)return;
            if(bursts.Count>=Limit)bursts.RemoveAt(0);
            bursts.Add(new Burst{kind=kind,from=from,to=to,size=size,born=now,duration=duration,shape=shape,owner=owner,facing=owner?.Rotation??Rot4.South});
        }
        public override void MapComponentTick()=>bursts.RemoveAll(b=>Find.TickManager.TicksGame-b.born>=b.duration);
        public override void MapComponentUpdate()
        {
            if(Find.CurrentMap!=map)return;
            MapComponentTick();
            foreach(var b in bursts)
            {
                var cell=b.from.ToIntVec3();
                if(!cell.InBounds(map)||cell.Fogged(map))continue;
                BossVfx.DrawBurst(b,Mathf.Clamp01((Find.TickManager.TicksGame-b.born)/(float)b.duration));
            }
        }
    }

    [StaticConstructorOnStartup]
    public static partial class BossVfx
    {
        static readonly Color Ink=new Color(.035f,.025f,.045f),Blood=new Color(.58f,.13f,.23f);
        static readonly Material Solid=SolidColorMaterials.SimpleSolidColorMaterial(Color.white);
        static readonly MaterialPropertyBlock Tint=new MaterialPropertyBlock();
        static int Now=>Find.TickManager.TicksGame;
        static float Ground=>AltitudeLayer.MoteLow.AltitudeFor();
        static float Over=>AltitudeLayer.MoteOverhead.AltitudeFor();
        static Color Fade(Color c,float a){c.a=Mathf.Clamp01(a);return c;}
        static Vector3 Rad(float a,float r)=>new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*r;
        static void MeshAt(Mesh mesh,Vector3 p,Vector3 scale,float degrees,Color color,Material material=null)
        {
            if(color.a<=.005f)return;
            Tint.SetColor(ShaderPropertyIDs.Color,color);
            Graphics.DrawMesh(mesh,Matrix4x4.TRS(p,Quaternion.AngleAxis(degrees,Vector3.up),scale),material??Solid,0,null,0,Tint);
        }
        static void Line(Vector3 a,Vector3 b,float width,Color color)
        {
            var d=b-a;d.y=0;if(d.sqrMagnitude<.00001f)return;
            MeshAt(MeshPool.plane10,(a+b)*.5f,new Vector3(width,1,d.magnitude),Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,color);
        }
        public static void Emit(Map map,BossVfxKind kind,Vector3 from,Vector3 to,float size=1,int duration=45,int shape=0,Pawn owner=null)
            =>map?.GetComponent<MapComponent_YunjianziBossVfx>().Add(kind,from,to,size,duration,shape,owner);
        public static Vector3 Mouth(CompCrow c)
        {
            Vector3 dir=c.aim.IsValid?(c.aim.ToVector3Shifted()-c.Pawn.Position.ToVector3Shifted()).normalized:Vector3.forward;
            return (c.Pawn.DrawPos+dir*1.3f+new Vector3(0,0,.5f)).WithY(Over);
        }
        public static Vector3 Stone(CompTruth c,int shape)
        {
            var p=TruthVisuals.CrownStone(c.Pawn,shape);p.y=Over;return p;
        }
        public static void DrawCrow(CompCrow c)=>DrawCrowRough(c);
        public static void DrawTruth(CompTruth c)=>DrawTruthRough(c);
        public static void DrawBurst(MapComponent_YunjianziBossVfx.Burst e,float t)=>DrawBurstRough(e,t);
        public static void BoundaryHit(CompTruth c,Vector3 outside,Vector3 inside)
        {
            if(c?.BarrierActive!=true)return;
            // First intersection places the impact ON the unbreakable exclusion boundary.
            var a=outside-c.Center;var d=inside-outside;a.y=d.y=0;float aa=d.sqrMagnitude;if(aa<.001f)return;
            float dot=Vector3.Dot(a,d),disc=dot*dot-aa*(a.sqrMagnitude-c.Radius*c.Radius);
            if(disc<0)return;float t=(-dot-Mathf.Sqrt(disc))/aa;
            if(t<0||t>1)return;var at=Vector3.Lerp(outside,inside,t);
            Emit(c.Pawn.Map,BossVfxKind.TruthBoundary,at,c.Center,1.1f,32,0,c.Pawn);
        }
    }
}
