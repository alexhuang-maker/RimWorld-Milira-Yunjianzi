using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        internal bool LinkItem(string id)
        {
            var worn=Pawn.apparel?.WornApparel;
            if(worn!=null)
                foreach(var a in worn)
                    if(a.def.defName==id)
                        return a.def.GetModExtension<YunjianziDaoArtifactExtension>()?.Attuned(this) ?? true;
            return false;
        }

        internal int LinkStyle => WornRobe?.Group ?? 0;

        internal void EchoPraise(Pawn ally)
        {
            if(ally.health.hediffSet.HasHediff(LinkDefs.YJZ_LinkVolley))return;
            HolyLight.SetTimed(ally,LinkDefs.YJZ_LinkVolley,1,60);
            int old=Stacks(ally), layers=Math.Min(3,old+1);
            HolyLight.SetTimed(ally,HolyDefs.YJZ_HolyPraise,layers,1200);
            ally.Map.GetComponent<HolyMap>().Shine(Radiance.Praise,ally.DrawPos,52,ally,seed:layers);
            if(old<3) Necklace?.Gain(this);
        }
    }

    public sealed partial class CompYunjianziSkyWyvern
    {
        int rushEnd, blades, poolEnd, flagEnd, lastShieldEvent;
        IntVec3 flagCell;
        bool pairedUsed, away, pouch, linkedBreath;
        IntVec3 poolCell=IntVec3.Invalid;
        List<int> covered=new(), auspice=new();
        List<Pawn> marks=new();

        internal static CompYunjianziSkyWyvern ForMaster(Pawn master)
        {
            if(master?.Map!=null && SpawnedByMap.TryGetValue(master.Map,out var group))
                foreach(var q in group)
                    if(q.IsBoundTo(master) && q.Master!=null)return q;
            return null;
        }

        CompYunjianziCultivation Master
        {
            get
            {
                var p=Owner;
                if(!Pawn.Spawned || Pawn.Dead || p?.Spawned!=true || p.Dead || p.Map!=Pawn.Map ||
                    p.Faction==null || Pawn.Faction!=p.Faction)return null;
                var c=p.TryGetComp<CompYunjianziCultivation>();
                return c?.IsYunjianzi==true ? c : null;
            }
        }

        void ExposeLinks()
        {
            if(Scribe.mode==LoadSaveMode.Saving)
            {
                marks.RemoveAll(p=>!LinkEffects.Enemy(p,Pawn));
            }
            Scribe_Values.Look(ref rushEnd,"yjzRushEnd");
            Scribe_Values.Look(ref blades,"yjzOrbitGuards");
            Scribe_Values.Look(ref poolEnd,"yjzStormPoolEnd");
            Scribe_Values.Look(ref poolCell,"yjzStormPoolCell",IntVec3.Invalid);
            Scribe_Values.Look(ref linkedBreath,"yjzLinkedBreath");
            Scribe_Values.Look(ref pairedUsed,"yjzPairedUsed");
            Scribe_Values.Look(ref lastShieldEvent,"yjzShieldEvent");
            Scribe_Values.Look(ref away,"yjzLinkAway");
            Scribe_Values.Look(ref pouch,"yjzLinkPouch");
            Scribe_Collections.Look(ref covered,"yjzCloudCovered",LookMode.Value);
            Scribe_Collections.Look(ref auspice,"yjzAuspice",LookMode.Value);
            Scribe_Collections.Look(ref marks,"yjzShadowMarks",LookMode.Reference);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                covered??=new(); auspice??=new(); marks??=new();
            }
        }

        void LeaveLinkMap()
        {
            rushEnd=poolEnd=blades=flagEnd=0;
            linkedBreath=false;
            covered.Clear(); marks.Clear(); auspice.Clear();
            ResetEncounterLinks();
        }

        void ResetEncounterLinks()
        {
            pairedUsed=false;
            lastShieldEvent=0;
        }

        void BeginLinkRush(int now)
        {
            rushEnd=now+QilinBattleRoarState.RushTicks;
            covered.Clear();
            if(Master is {} c) RushPath(c);
        }

        void TickLinks()
        {
            int now=HolyLight.Now;
            if(linkedBreath && !Exhaling)
            {
                linkedBreath=false;
                if(!Pawn.Downed && motion.BreathAge>=240 && Master is {} caster) FinishLinkedBreath(caster);
                marks.Clear();
            }
            if(poolEnd>0 && now>=poolEnd)poolEnd=0;
            if(rushEnd>0 && now>=rushEnd)
            {
                rushEnd=0;
                if(!Pawn.Downed && Master is {LinkStyle:1} captain) RaiseFlag(captain.Pawn);
                covered.Clear();
            }
            if(!Pawn.IsHashIntervalTick(5))return;
            var c=Master;
            if(c==null){auspice.Clear();return;}
            int style=c.LinkStyle;
            if(rushEnd>0 && !Pawn.Downed)RushPath(c);
            if(poolEnd>now)TickPool(c);
            if(Pawn.Map.IsPlayerHome)away=pouch=false;
            else if(!away){away=true;pouch=style==1;}
            if(style==3)UpdateAuspice();
            else auspice.Clear();
            if(blades>0 && !c.WearingCloudSwordArray)blades=0;
        }

        void RushPath(CompYunjianziCultivation c)
        {
            if(c.LinkStyle!=2)return;
            foreach(var p in Pawn.Map.mapPawns.AllPawnsSpawned)
            {
                if(p==Pawn || !HolyLight.Ally(p,Pawn))continue;
                int id=p.thingIDNumber;
                if(p.Position.InHorDistOf(Pawn.Position,2) && !covered.Contains(id) &&
                   LinkEffects.ShieldRatio(p) is >=0 and <=.3f)
                {
                    covered.Add(id);
                    LinkEffects.Grant(p,LinkDefs.YJZ_LinkHoof);
                }
            }
        }

        void RaiseFlag(Pawn leader)
        {
            var cell=Pawn.Position;
            flagCell=cell;
            flagEnd=HolyLight.Now+120;
            HolyLight.Show(Pawn.Map,Pawn.DrawPos,HolyDefs.YJZ_HolyBeam,2.5f);
            foreach(var mech in LinkEffects.Machines(leader).ToArray())
            {
                var goal=LinkEffects.Foes(leader,cell,8)
                    .FirstOrDefault(p=>GenSight.LineOfSight(mech.Position,p.Position,p.Map));
                if(goal!=null)LinkEffects.Cut(mech,goal,18,mech.DrawPos);
            }
        }

        void UpdateAuspice()
        {
            foreach(var p in Pawn.Map.mapPawns.AllPawnsSpawned)
            {
                if(p==Pawn || !HolyLight.Ally(p,Pawn))continue;
                int id=p.thingIDNumber;
                if(p.Position.InHorDistOf(Pawn.Position,9))
                {
                    if(!auspice.Contains(id))auspice.Add(id);
                }
                else if(auspice.Remove(id) && !p.health.hediffSet.HasHediff(LinkDefs.YJZ_LinkGuard))
                    LinkEffects.Grant(p,LinkDefs.YJZ_LinkSeal);
            }
        }

        void LinkedRoar()
        {
            var c=Master;
            if(c?.LinkItem("YJZ_Apparel_WindBell")!=true)return;
            var aimed=LinkEffects.Foes(Pawn,Pawn.Position,12).Where(p=>
                ((IAttackTarget)p).TargetCurrentlyAimingAt.Thing is Pawn t && HolyLight.Ally(t,Pawn)).Take(2).ToArray();
            foreach(var p in aimed)CompWindBell.Bind(p,180);
        }

        void LinkedIntercept(Thing launcher,Pawn target)
        {
            var c=Master;
            if(c==null || !LinkEffects.Enemy(launcher,Pawn))return;
            if(HolyLight.Ally(target,Pawn) && c.LinkItem("YJZ_Apparel_WishNecklace"))c.EchoPraise(target);
        }

        static bool Retreating(Pawn p) => p.CurJobDef==JobDefOf.Flee || p.CurJob?.exitMapOnArrival==true ||
            p.mindState?.mentalStateHandler?.CurStateDef==MentalStateDefOf.PanicFlee;
        static bool Burning(Pawn p) => p.IsBurning() || p.Position.GetThingList(p.Map).Any(t=>t is Fire);

        void LinkedClaw(Pawn first,bool retreating,IntVec3 fire)
        {
            var c=Master;
            if(c==null)return;
            if(c.HoldingZhuxie && LinkEffects.Enemy(first,Pawn))
            {
                var behind=first.DrawPos+(first.DrawPos-Pawn.DrawPos).normalized*2f;
                if(retreating)CompWindBell.Bind(first,120);
                LinkEffects.Cut(Owner,first,30,behind);
            }
            if(fire.IsValid && c.LinkItem("YJZ_Apparel_FireGourd"))
                foreach(var p in LinkEffects.Foes(Owner,fire,5).Where(p=>!Burning(p)).ToArray())
                    SuimingBolt.Launch(Owner,p,fire.ToVector3Shifted(),false,0,c.Realm);
        }

        internal bool RideWave(WaterTrack track,int now)
        {
            if(!Pawn.Position.InHorDistOf(track.cell,track.RadiusAt(now)) ||
                Master?.LinkItem("YJZ_Apparel_WaterJade")!=true)return false;
            var start=Pawn.Position;
            Vector3 dir=Pawn.Rotation.FacingCell.ToVector3();
            Pawn.Map.GetComponent<WaterMap>().CrestAt(start,5,0);
            foreach(var p in LinkEffects.Foes(Owner,start,5).ToArray())
                if(Vector3.Dot((p.Position-start).ToVector3(),dir)>0)WaterSurge.Push(p,start,3);
            return true;
        }

        void BeginLinkedBreath()
        {
            marks.Clear();
            linkedBreath=true;
        }

        internal void MarkShadow(Pawn enemy)
        {
            if(!linkedBreath || !Exhaling || !LinkEffects.Enemy(enemy,Pawn) || marks.Contains(enemy))return;
            marks.Add(enemy);
            YunjianziPurpleLightning.Glow(enemy.DrawPos,Pawn.Map,1.2f,realm:Stage);
        }

        void FinishLinkedBreath(CompYunjianziCultivation c)
        {
            if(c.HoldingZhuxie)
                foreach(var p in marks.ToArray())
                    if(LinkEffects.Enemy(p,Pawn))YunjianziLightningDamage.Apply(p.Position,Pawn.Map,Owner);
            if(c.WearingJiuxiaoXianxu && motion.BreathCell.InBounds(Pawn.Map))
            {
                poolCell=motion.BreathCell;
                poolEnd=HolyLight.Now+720;
            }
        }

        void TickPool(CompYunjianziCultivation c)
        {
            if(!c.WearingJiuxiaoXianxu){poolEnd=0;return;}
            if(Pawn.IsHashIntervalTick(30))
                YunjianziPurpleLightning.Glow(poolCell.ToVector3Shifted(),Pawn.Map,3,realm:Stage);
            var p=LinkEffects.Foes(Owner,poolCell,3).FirstOrDefault();
            if(p==null)return;
            poolEnd=0;
            YunjianziLightningDamage.Apply(p.Position,Pawn.Map,Owner);
            ThunderBeastUtility.TrySummon(Owner,poolCell,Pawn.Map,extra:true);
        }
    }
}
