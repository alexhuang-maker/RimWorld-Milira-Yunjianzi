using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    // Shared by the gourd and the spell endings. Rendering never kindles a
    // new fire or applies damage. Age is measured entirely in simulation ticks.
    internal static class FirePlume
    {
        internal const int Ticks=40;

        internal static void Gather(Vector3 point,float progress)
        {
            float reach=1f-progress;
            for(int side=-1;side<=1;side+=2)
            {
                var at=point+new Vector3(side*.72f*reach,0,.11f+.38f*reach*reach);
                SuimingFX.Draw("LiveEmber",at,.32f*progress,side*reach*62f);
            }
            SuimingFX.Draw("Heat",point,.95f*progress,0f);
        }

        internal static void Draw(Vector3 root,Vector3 center,int age,float scale=1f)
        {
            // A low rolling front bridges the gaps between the taller jets.
            // Keep it at the cell even as the hot tip fans out from the pool.
            if(age<0 || age>=Ticks)return;
            var cell=root.ToIntVec3();
            int seed=(cell.x*37+cell.z*71+cell.x*cell.z)&int.MaxValue;
            bool flip=(seed&2)!=0;
            root.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.014f;
            float rise=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(age/(6f+seed%8)));
            float fall=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((age-13f)/26f));
            int footFrame=2+age*29/(32+seed%7);
            if(footFrame<31)
            {
                float spread=scale*(1.86f+.28f*rise)*(1f-.8f*fall);
                var basePos=root+Vector3.forward*(spread*.09f);
                ElementMotionArt.Draw(SpellShape.Crown,footFrame,
                    Matrix4x4.TRS(basePos,Quaternion.identity,new Vector3(spread,1,spread*.83f)),flip);
            }
            float height=scale*(1.55f+rise*(2.9f+seed%9*.26f))*(1f-.72f*fall);
            float width=scale*(2.85f+seed%5*.19f)*(1f-.40f*fall);
            float outward=Mathf.Clamp(root.x-center.x,-2f,2f)*6f;
            var tilt=Quaternion.AngleAxis((outward+seed%17-8)*rise,Vector3.up);
            var tip=root+tilt*Vector3.forward*(height*.27f);
            tip.y+=.003f;
            int frame=Mathf.Min(31,2+age*30/(Ticks-seed%7));
            ElementMotionArt.Draw(SpellShape.Torch,frame,Matrix4x4.TRS(tip,tilt,new Vector3(width,1,height)),!flip);
        }
    }

    internal enum FireFinish { Coal, Meteor, Recall, Shatter }

    public sealed partial class SuimingEffects
    {
        private struct FinishShot
        {
            internal FireFinish kind;
            internal Vector3 point;
            internal IntVec3 cell;
            internal int start,life;
        }
        private readonly List<FinishShot> finishes = new List<FinishShot>();

        // The projection owns a unique render texture. Keep it through the last
        // submitted frame, then dissolve the body and wing cels into the jet.
        private readonly List<(Material image,Vector3 at,Rot4 facing,int beat,int start,int frame,bool fade)>
            departures=new List<(Material,Vector3,Rot4,int,int,int,bool)>();
        internal void RetireProjection(Material image,Vector3 at,Rot4 facing,int beat,bool fade)
            => departures.Add((image,at,facing,beat,HolyLight.Now,Time.frameCount,fade));

        internal static void DisposeProjection(Material image)
        {
            Object.Destroy(image.mainTexture);
            Object.Destroy(image);
        }

        public override void MapRemoved()
        {
            foreach(var d in departures)DisposeProjection(d.image);
            departures.Clear();
            finishes.Clear();
        }

        private void DrawDepartures()
        {
            for(int i=departures.Count-1;i>=0;i--)
            {
                var d=departures[i];
                int age=HolyLight.Now-d.start;
                if(!d.fade || age<0 || age>=10)
                {
                    if(d.frame==Time.frameCount)continue;
                    DisposeProjection(d.image);
                    departures.RemoveAt(i);
                }
                else if(map==Find.CurrentMap && !d.at.ToIntVec3().Fogged(map))
                {
                    float fade=Mathf.SmoothStep(0f,1f,age/10f);
                    SuimingEcho.DrawImage(d.image,d.at+Vector3.forward*(.22f*fade),d.facing,
                        d.beat<0 ? -1 : (d.beat+age)%36,1f-fade);
                }
            }
        }

        internal void Finish(Vector3 point,FireFinish kind)
        {
            var cell=point.ToIntVec3();
            if(map!=Find.CurrentMap || !cell.InBounds(map) || cell.Fogged(map) ||
                !Find.CameraDriver.CurrentViewRect.ExpandedBy(5).Contains(cell))return;
            int now=HolyLight.Now;
            for(int i=finishes.Count-1;i>=0;i--)
                if(finishes[i].cell==cell && finishes[i].kind==kind && now-finishes[i].start<6)return;
            int life=kind switch
            {
                FireFinish.Coal=>28, FireFinish.Meteor=>38, FireFinish.Recall=>32, _=>48
            };
            if(finishes.Count>=48)finishes.RemoveAt(0);
            finishes.Add(new FinishShot{kind=kind,point=point,cell=cell,start=now,life=life});
            if(!map.GetComponent<ElementFlecks>().Admit(ParticleGroup.FireImpact,point,4,8,8))return;
            int sparks=kind==FireFinish.Shatter?8:kind==FireFinish.Meteor?5:3;
            for(int i=0;i<sparks;i++)
            {
                float spread=kind==FireFinish.Shatter?160f:95f;
                float angle=spread*(i/(sparks-1f)-.5f);
                float speed=(kind==FireFinish.Shatter?5.6f:3f)+.68f*(i%3);
                SuimingFX.ThrowEmber(map,point,angle,speed,.30f+.065f*(i%4));
            }
        }

        private void TickFinishes(int now)
        {
            for(int i=finishes.Count-1;i>=0;i--)
                if(now<finishes[i].start || now-finishes[i].start>=finishes[i].life)
                    finishes.RemoveAt(i);
        }

        private void DrawFinishes(int now,CellRect view)
        {
            foreach(var shot in finishes)
            {
                int age=now-shot.start;
                if(age<0 || age>=shot.life || !view.Contains(shot.cell) || shot.cell.Fogged(map))continue;
                var point=shot.point;
                if(shot.kind==FireFinish.Shatter)
                {
                    // The center catches the disappearing twin on the hit tick.
                    // The crest then breaks outwards inside the existing 3.9-cell wave.
                    FirePlume.Draw(point,point,age,1.32f);
                    for(int i=0;i<8;i++)
                    {
                        int elapsed=age-3-i%3*2;
                        if(elapsed<0 || elapsed>=FirePlume.Ticks)continue;
                        float angle=(i*45f+shot.cell.x*23f+shot.cell.z*11f)*Mathf.Deg2Rad;
                        float distance=(1.27f+.19f*(i%3))*Mathf.SmoothStep(.28f,1f,elapsed/12f);
                        var tip=point+new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle)*.76f)*distance;
                        var cell=tip.ToIntVec3();
                        if(cell.InBounds(map) && !cell.Fogged(map))
                            FirePlume.Draw(tip,point,elapsed,.84f+.09f*(i%3));
                    }
                    continue;
                }

                // Preserve the bed of coals through ignition so the tip never floats.
                if(age<9)
                    ElementMotionArt.DrawLoop(SpellShape.Coals,point,now,1.26f*(1f-age/9f),0);
                float scale=shot.kind==FireFinish.Coal?.56f:shot.kind==FireFinish.Recall?.83f:.95f;
                FirePlume.Draw(point,point,age*FirePlume.Ticks/shot.life,scale);
                if(shot.kind==FireFinish.Meteor)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        int elapsed=age-(side<0?3:6);
                        if(elapsed<0)continue;
                        float reach=.81f*Mathf.SmoothStep(.25f,1f,elapsed/7f);
                        var at=point+new Vector3(side*reach,0,-.13f);
                        FirePlume.Draw(at,point,elapsed*FirePlume.Ticks/30,.50f);
                    }
                }
            }
        }
    }
}
