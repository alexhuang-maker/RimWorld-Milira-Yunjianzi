using System;
using System.Linq;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        // A small per-wearer history is independent of visibility and rendering limits.
        // Keep the last occurrence of each kind, never create a letter or a save entry.
        private int[] recentCues;
        internal void TraceWeave(Thing target,Stitch kind)
        {
            RememberCue((int)kind);
            MedicineTraces.Proc(target,kind);
        }
        private void TraceMedicine(Thing target,Stitch kind)
        {
            RememberCue((int)kind);
            MedicineTraces.Show(target,kind);
        }
        private void TraceSeal(Pawn target,int id)
        {
            RememberCue(RobePath.TraitCount+CompZhuxie.SealFor(id).Id);
            MedicineTraces.SealProc(target,id);
        }
        private void RememberCue(int key)
        {
            recentCues??=new int[RobePath.TraitCount+CompZhuxie.EffectCount];
            recentCues[key]=1+Find.TickManager.TicksGame;
        }
        internal string RecentCueTip
        {
            get
            {
                if (recentCues==null)return "";
                int now=1+Find.TickManager.TicksGame;
                var active=Enumerable.Range(0,recentCues.Length)
                    .Where(i=>recentCues[i]>0 && recentCues[i]<=now && now-recentCues[i]<600)
                    .OrderByDescending(i=>recentCues[i]).Take(6)
                    .Select(i=>i<RobePath.TraitCount ? CompCloudWardrobe.Titles[i] : CompZhuxie.SealFor(i-RobePath.TraitCount).Name)
                    .ToArray();
                return active.Length==0?"":"\n近十秒触发  ·  "+string.Join("、",active);
            }
        }
    }

    // Only confirmed procs enter this display budget. No cooldown, hit, projectile,
    // random draw or save data in the simulation depends on admission.
    public sealed partial class MedicineTraces
    {
        private const int MaxCombat=3;
        private readonly float[] nextCue=new float[RobePath.TraitCount+CompZhuxie.EffectCount];
        private float nextMinor, nextAccent, nextSpark, nextStrong;

        internal static void Proc(Thing target,Stitch kind) => Display(target,kind,-1);
        internal static void SealProc(Pawn owner,int seal) => Display(owner,default,seal);

        private static void Display(Thing target,Stitch kind,int seal)
        {
            if(target?.Spawned!=true || target.Map!=Find.CurrentMap || Find.CameraDriver==null) return;
            target.Map.GetComponent<MedicineTraces>()?.Admit(target,kind,seal);
        }

        private static int Priority(Stitch kind,int seal)
        {
            if (seal>=0) return seal switch { 24=>4, 3=>3, 5 or 15 or 16 or 17 or 18 or 22=>2, _=>1 };
            if(Insight.For((int)kind)?.dao!=null)return 2;
            return kind switch
            {
                Stitch.Rescue=>5,
                Stitch.Shatter or Stitch.Recoil=>3,
                Stitch.Cycle or Stitch.Hone or Stitch.Mend or Stitch.Reboot or Stitch.Workshop=>2,
                _=>1
            };
        }

        private void Admit(Thing target,Stitch kind,int seal)
        {
            int key=seal<0 ? (int)kind : RobePath.TraitCount+CompZhuxie.SealFor(seal).Id;
            if(clock<nextCue[key]) return;
            int rank=Priority(kind,seal);
            if ((rank==1 && clock<nextMinor) || (rank==2 && clock<nextAccent) ||
                (rank==3 && clock<nextStrong) || !Visible(target.Position)) return;
            int replace=-1, weakest=-1, count=0;

            for(int i=0;i<marks.Count;i++)
            {
                var other=marks[i];
                if (other.rank==0)
                {
                    if (other.target==target && rank<3) return;

                    continue;
                }
                count++;
                if (weakest<0 || other.rank<marks[weakest].rank) weakest=i;
                if(other.target==target || (other.position-target.DrawPos).sqrMagnitude<.8f)
                {
                    if (other.rank>=rank) return;
                    replace=i;
                }

            }
            if (replace<0 && count>=MaxCombat)
            {
                if (rank<=marks[weakest].rank) return;
                replace=weakest;
            }
            if(replace>=0) marks.RemoveAt(replace);
            if(marks.Count>=MaxTraces)return;
            nextCue[key]=clock+(rank==1?4.5f:rank==2?2.8f:1.5f);
            nextMinor=clock+.55f;
            if(rank>=2)nextAccent=clock+.5f;
            if(rank>=3)nextStrong=clock+.8f;
            marks.Add(new Trace{target=target,position=target.DrawPos,kind=kind,seal=seal,
                rank=rank,start=clock});
        }

        // Slash sparks are cosmetic. Even a suppressed landing resolves damage.
        internal bool ShowLanding(Vector3 point)
        {
            if (map!=Find.CurrentMap || Find.CameraDriver==null || clock<nextSpark || !Visible(point.ToIntVec3()))return false;
            nextSpark=clock+.14f;
            return true;
        }
    }

    internal static partial class MedicineInk
    {
        private static int CombatTone(Stitch s,int seal) =>
            seal>=0 ? 0 : RobePath.Blade((int)s) ? 2 : Tone(s);

        // Short brush gestures, with geometry shared by effects of the same family.
        internal static void PaintCombat(Stitch s,int seal,Vector3 position,float t,bool quiet)
        {
            at=position;at.y=height;tone=CombatTone(s,seal);
            var insight=seal<0 ? Insight.For((int)s) : null;
            s=insight?.Ink??s;
            fade=Mathf.SmoothStep(0,1,t/.13f)*Mathf.SmoothStep(0,1,(1-t)/.50f)*(quiet?.69f:1f);
            float u=t*(2-t),pulse=Mathf.Sin(t*Mathf.PI);
            if(insight?.dao!=null)
            {
                // Both halves of a path share a single ink mark and the
                // normal admission budget, even when they trigger together.
                switch(insight.dao)
                {
                    case "thunder":
                        Line(V(.26f,.68f),V(-.2f,.03f),.08f);
                        Line(V(-.2f,.03f),V(.22f,.12f),.05f);
                        Line(V(.22f,.12f),V(-.31f,-.58f*u),.10f);
                        break;
                    case "fire":
                        for(int j=-1;j<=1;j++){
                            var tip=V(j*.33f,.12f+.5f*u-.26f*Math.Abs(j));
                            Stroke(V(j*.12f,-.41f),V(.28f+j*.44f,.1f),tip,.09f);
                        }
                        break;
                    case "holy":
                        Spark(V(0,.18f*u),.16f+.08f*pulse);
                        for(int j=-1;j<=1;j+=2)Stroke(V(0,-.4f),V(j*.63f,-.3f),V(j*.48f,.32f*u),.078f);
                        break;
                    case "water":
                        for(int j=0;j<2;j++){
                            float h=.19f*j-.29f+.15f*u;
                            Stroke(V(-.62f,h),V(-.32f,h-.22f),V(.05f,h+.09f),.065f);
                            Stroke(V(.05f,h+.09f),V(.31f,h+.33f*pulse),V(.62f,h+.09f),.072f);
                        }
                        break;
                    case "wind":
                        for(int j=-1;j<=1;j+=2){
                            float angle=u*2+(j<0?Mathf.PI:0);
                            Stroke(Rad(angle)*.24f,Rad(angle+.9f)*.82f,Rad(angle+2f)*.56f,.075f);
                        }
                        break;
                }
                return;
            }
            if(seal>=0)
            {
                if(seal==24) // embers rise off a broken ward
                {
                    for(int j=-1;j<=1;j++){
                        var p=V(.42f*j,-.44f+.35f*u);
                        Stroke(p,p+V(.26f,.27f),p+V(-.05f,.54f+.17f*pulse),.096f);
                    }
                    return;
                }
                if(seal==5){
                    Line(V(-.44f,.4f),V(.46f,-.4f),.095f);
                    Line(V(-.33f,.49f),V(.57f,-.31f),.052f);return;
                }
                s=seal switch {3 or 16 or 17=>Stitch.Riposte, 10=>Stitch.Drink,
                    15=>Stitch.Mend, 18=>Stitch.LightningStep, _=>Stitch.Rain};
            }
            switch(s)
            {
                case Stitch.Rescue:
                    // The husk splits open on both sides.
                    for(int j=-1;j<=1;j+=2)
                    {
                        var tip=V(j*(.4f+.46f*u),.15f+.55f*u);
                        var root=V(.10f*j,-.42f);
                        Stroke(root,V(.95f*j,-.30f),tip,.13f);
                        Stroke(root,V(.19f*j,.22f),tip,.073f);
                        Stroke(root,V(.68f*j,-.41f),tip-V(0,.44f),.074f);
                    }
                    break;
                case Stitch.Recoil:
                case Stitch.Shatter:
                    for(int j=-1;j<=1;j+=2)
                    {
                        float x=j*(.29f+.35f*u);
                        Stroke(V(x,-.4f),V(x+.32f*j,0),V(x,.4f),.092f);
                        Line(V(x-.08f*j,0),V(x+.24f*j,0),.07f);
                    }
                    break;
                case Stitch.Cycle:
                    for(int i=0;i<3;i++)
                    {
                        float a=i*2.0944f+u*.7f;
                        var tip=Rad(a)*(.37f+.20f*pulse);
                        Stroke(Rad(a-1.1f)*.34f,Rad(a-.53f)*.78f,tip);
                        Spark(tip,.1f);
                    }
                    break;
                case Stitch.Reboot:
                case Stitch.Riposte:
                case Stitch.Mirror:
                case Stitch.Siphon:
                    for(int j=-1;j<=1;j+=2)
                    {
                        float x=(.52f-.12f*u)*j;
                        Stroke(V(x*.45f,-.40f),V(x*1.4f,-.18f),V(x,.15f+.28f*u),.086f);
                    }
                    break;
                case Stitch.Repair:
                case Stitch.Workshop:
                case Stitch.Mend:
                    for(int j=-1;j<=1;j+=2)
                        Stroke(V(.03f*j,-.4f),V(.55f*j,-.36f),V(.41f*j,.30f*u),.084f);
                    Spark(V(0,-.06f+.34f*u),.21f);
                    break;
                case Stitch.Salvo:
                    for(int i=0;i<4;i++){
                        var d=Rad(.7854f+i*1.5708f);
                        Line(d*(.83f-.23f*u),d*(.43f-.23f*u),.065f);
                    }
                    break;
                case Stitch.Hone:
                    var basePt=V(-.52f+.25f*u,-.5f+.2f*u);
                    var end=V(.18f+.53f*u,.21f+.55f*u);
                    Line(basePt,end,.096f);
                    Line(basePt-V(.11f,0),end-V(.16f,0),.046f);
                    Spark(end,.125f);
                    break;
                case Stitch.LightningStep:
                case Stitch.Rain:
                case Stitch.Resonance:
                    for(int j=0;j<2;j++)
                    {
                        var head=V(.34f+j*.15f,-.17f+.48f*u-j*.16f);
                        Line(head-V(.13f,.36f),head,.068f);
                    }
                    break;
                case Stitch.Dew:
                case Stitch.Drink:
                case Stitch.Return:
                case Stitch.Relay:
                case Stitch.Spirit:
                case Stitch.Rebate:
                    float side=s==Stitch.Dew || s==Stitch.Relay || s==Stitch.Spirit ? -1f : 1f;
                    var bead=V(side*(.66f-.32f*u),-.30f+.50f*u);
                    Stroke(V(.65f*side,-.36f),V(.78f*side,.03f),bead,.066f);
                    Spark(bead,.115f);
                    break;
            }
        }
    }
}
