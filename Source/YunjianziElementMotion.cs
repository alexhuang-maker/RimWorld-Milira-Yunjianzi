using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    internal enum SpellShape { Torch, Crown, Scythe, Silk, Vortex, Gale, Bloom, Wing, Prism, Coals, Comet, Pressure, Furnace, Pearls, Spring, SwordWard, Orrery, Fulgur, Spill, SpillShort, SpillBend, SpillNarrow }

    [StaticConstructorOnStartup]
    internal static class ElementMotionArt
    {
        private static readonly Mesh[] frames=new Mesh[32];
        private static readonly Mesh[] mirroredFrames=new Mesh[32];
        private static readonly Material[] materials=new Material[System.Enum.GetValues(typeof(SpellShape)).Length];
        private static readonly Mesh[,] strips=new Mesh[32,BellPressure.Lanes];
        static ElementMotionArt()
        {
            foreach(SpellShape shape in System.Enum.GetValues(typeof(SpellShape)))
                materials[(int)shape]=MaterialPool.MatFrom("Yunjianzi/ElementMotion/"+shape,ShaderDatabase.TransparentPostLight,
                    shape==SpellShape.Orrery ? new Color(.13f,1f,1f,.52f) : Color.white);
            for(int i=0;i<frames.Length;i++)
            {
                var mesh=MeshMakerPlanes.NewPlaneMesh(1f);
                mesh.name="Yunjianzi spell frame "+i;
                var uv=mesh.uv;
                for(int v=0;v<uv.Length;v++)
                    uv[v]=new Vector2(((i%8)+uv[v].x)/8f,(3-i/8+uv[v].y)/4f);
                mesh.uv=uv; frames[i]=mesh;
            }
        }
        internal static void Draw(SpellShape shape,int frame,Matrix4x4 transform,bool mirror=false)
        {
            var mesh=frames[frame];
            if(mirror)
            {
                mesh=mirroredFrames[frame];
                if(mesh==null)
                {
                    mesh=MeshMakerPlanes.NewPlaneMesh(1f);var uv=mesh.uv;
                    for(int i=0;i<uv.Length;i++)uv[i]=new Vector2((frame%8+1-uv[i].x)/8f,(3-frame/8+uv[i].y)/4f);
                    mesh.uv=uv;mirroredFrames[frame]=mesh;
                }
            }
            Graphics.DrawMesh(mesh,transform,materials[(int)shape],0);
        }
        internal static void Draw(SpellShape shape,Mesh mesh,Matrix4x4 transform)
            =>Graphics.DrawMesh(mesh,transform,materials[(int)shape],0);
        internal static void DrawStrip(int frame,int lane,Matrix4x4 transform)
        {
            var mesh=strips[frame,lane];
            if(mesh==null)
            {
                mesh=MeshMakerPlanes.NewPlaneMesh(1f);var uv=mesh.uv;
                for(int i=0;i<uv.Length;i++)uv[i]=new Vector2((frame%8+uv[i].x)/8f,
                    (3-frame/8+(lane+uv[i].y)/BellPressure.Lanes)/4f);
                mesh.uv=uv;strips[frame,lane]=mesh;
            }
            Graphics.DrawMesh(mesh,transform,materials[(int)SpellShape.Pressure],0);
        }
        internal static void DrawLoop(SpellShape shape,Vector3 at,int tick,float size,float yaw)
        {
            at.y=(shape==SpellShape.Coals?AltitudeLayer.Filth:AltitudeLayer.MoteOverhead).AltitudeFor()+.009f;
            Draw(shape,tick&31,Matrix4x4.TRS(at,Quaternion.AngleAxis(yaw,Vector3.up),new Vector3(size,1,size)));
        }
    }

    // Transient presentation only. The atlas follows simulation time and freezes when paused.
    public sealed class ElementMotion : MapComponent
    {
        private struct Shot { internal SpellShape shape; internal IntVec3 cell; internal Matrix4x4 matrix; internal int start,life; }
        private readonly List<Shot> shots=new List<Shot>(48);
        public ElementMotion(Map map):base(map){}
        private bool Visible(IntVec3 cell) => map==Find.CurrentMap && cell.InBounds(map) && !cell.Fogged(map)
            && Find.CameraDriver.CurrentViewRect.ExpandedBy(4).Contains(cell);
        internal void Play(SpellShape shape,Vector3 at,float width,float depth,int ticks,float yaw=0f)
        {
            IntVec3 cell=at.ToIntVec3();
            if(!Visible(cell))return;
            int now=HolyLight.Now;
            for(int i=shots.Count-1;i>=0;i--)
                if(shots[i].cell==cell && shots[i].shape==shape && now-shots[i].start<8)return;
            if(shots.Count>=48)return;
            at.y=(shape==SpellShape.Bloom || shape==SpellShape.Wing || shape==SpellShape.Spill || shape==SpellShape.Orrery?AltitudeLayer.Filth:AltitudeLayer.MoteOverhead).AltitudeFor()+.012f;
            shots.Add(new Shot{shape=shape,cell=cell,matrix=Matrix4x4.TRS(at,Quaternion.AngleAxis(yaw,Vector3.up),
                new Vector3(width,1,depth)),start=now,life=ticks});
        }
        internal void Gust(Vector3 from,Vector3 to,bool fan,int charge=0)
        {
            from.y=to.y=0;
            var delta=to-from;float length=delta.magnitude;
            if(length<.3f || !Visible(to.ToIntVec3()) || !Visible(from.ToIntVec3()))return;
            float yaw=Mathf.Atan2(-delta.z,delta.x)*Mathf.Rad2Deg;
            Play(fan?SpellShape.Gale:SpellShape.Silk,(from+to)*.5f,length*1.1f,
                fan?1.7f+charge*.27f:Mathf.Clamp(length*.42f,1.25f,3.6f),fan?38:33,yaw);
        }
        public override void MapComponentTick()
        {
            int now=HolyLight.Now;
            for(int i=shots.Count-1;i>=0;i--)
                if(now-shots[i].start>=shots[i].life || now<shots[i].start)shots.RemoveAt(i);
        }
        public override void MapComponentUpdate()
        {
            if(shots.Count==0 || map!=Find.CurrentMap)return;
            int now=HolyLight.Now;
            var view=Find.CameraDriver.CurrentViewRect.ExpandedBy(5);
            foreach(var s in shots)
            {
                int age=now-s.start;
                if(age>=0 && age<s.life && view.Contains(s.cell) && !s.cell.Fogged(map))
                    ElementMotionArt.Draw(s.shape,age*32/s.life,s.matrix);
            }
        }
    }
}
