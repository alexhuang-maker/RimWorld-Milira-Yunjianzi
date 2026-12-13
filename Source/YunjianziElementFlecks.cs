using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Only decorative emissions enter these budgets. Each map and element has its own history.
    internal enum ParticleGroup { Wind, Ember, FireImpact, Holy, Water, WaterSpirit, LastTide }
    public sealed class ElementFlecks : MapComponent
    {
        internal readonly VisualStyleCycle HolyStyles = new VisualStyleCycle(3, 0x26A43E91u);
        private struct Emission { public IntVec3 cell; public int tick; }
        private readonly List<Emission>[] recent = {
            new List<Emission>(), new List<Emission>(), new List<Emission>(), new List<Emission>(), new List<Emission>(),
            new List<Emission>(), new List<Emission>() };
        public ElementFlecks(Map map) : base(map) { }
        internal bool Admit(ParticleGroup group, Vector3 pos, int sameCellTicks, int maxPerWindow, int window)
        {
            IntVec3 cell=pos.ToIntVec3();
            if(map!=Find.CurrentMap || !cell.InBounds(map) || cell.Fogged(map) ||
                !Find.CameraDriver.CurrentViewRect.ExpandedBy(3).Contains(cell)) return false;
            var history=recent[(int)group];
            int now=Find.TickManager.TicksGame, count=0;
            for(int i=history.Count-1;i>=0;i--)
            {
                int age=now-history[i].tick;
                if(age<0 || age>=Mathf.Max(sameCellTicks,window)){history.RemoveAt(i);continue;}
                if(age<sameCellTicks && history[i].cell==cell)return false;
                if(age<window)count++;
            }
            if(count>=maxPerWindow)return false;
            history.Add(new Emission{cell=cell,tick=now});
            return true;
        }
        internal void Throw(FleckDef def,Vector3 position,float size,float rotation,float bearing,float speed,float spin)
        {
            var cell=position.ToIntVec3();
            if(map!=Find.CurrentMap || !cell.InBounds(map) || cell.Fogged(map) ||
                !Find.CameraDriver.CurrentViewRect.ExpandedBy(3).Contains(cell))return;
            var data=FleckMaker.GetDataStatic(position,map,def,size);
            data.rotation=rotation;data.velocityAngle=bearing;data.velocitySpeed=speed;data.rotationRate=spin;
            data.airTimeLeft=.55f;
            map.flecks.CreateFleck(data);
        }
    }
}
