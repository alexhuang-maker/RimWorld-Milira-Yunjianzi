using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Yunjianzi
{
    public sealed class Building_YunjianziStartingShenjiArk : Building, IOpenable
    {
        internal const string LockedHint = "舱盖纹丝不动。雾蒙蒙的舷窗里，映着走廊尽头的一盏灯。";
        internal const string LockedMenuLabel = "暂时无法开启";
        private Pawn inheritor;
        private bool opened;
        // Missing in legacy saves means the original single ark keeps its gift.
        private bool containsCompanion=true;
        internal bool HasCompanionReward => containsCompanion;
        public void BindTo(Pawn pawn,bool hasCompanion=true) { inheritor=pawn; containsCompanion=hasCompanion; }
        public bool Opened => opened;
        public bool Unlocked => (inheritor ?? (Spawned ? Map.mapPawns.FreeColonistsSpawned
            .FirstOrDefault(YunjianziSoleColonistUtility.IsYunjianzi) : null))
            ?.TryGetComp<CompYunjianziCultivation>()?.HasOpenedBoundScroll == true;
        public bool CanOpen => !opened && Spawned && Unlocked;
        public int OpenTicks => 180;
        public override Graphic Graphic => opened ? GraphicDatabase.Get<Graphic_Single>(
            "Milira/Building/Buildings_Misc/MilianCapsule_Empty",ShaderDatabase.Cutout,new Vector2(3,3),Color.white) : base.Graphic;
        public void Open()
        {
            if(!CanOpen)return;
            if(!containsCompanion)
            {
                opened=true;
                DirtyMapMesh(Map);
                // Five empty berths, in the order the player actually opens them.
                int empty = Map.listerThings.ThingsOfDef(def).OfType<Building_YunjianziStartingShenjiArk>()
                    .Count(a => a.opened && !a.containsCompanion && a.inheritor == inheritor);
                string trace = empty switch
                {
                    1 => "空舱。枕边这道凹痕，刚好能搁下一支笔。",
                    2 => "空舱。舱盖上刻了几颗星，我认得两颗。",
                    3 => "空舱。衬里还留着一根羽毛的印子。",
                    4 => "空舱。这道划痕在里面。有人自己出去过。",
                    _ => "空舱。有人在这里画了六座方舟。最小的那座还画歪了。"
                };
                Messages.Message(trace,this,MessageTypeDefOf.NeutralEvent);
                return;
            }
            Pawn owner=inheritor;
            if(owner==null || !owner.Spawned || owner.Map!=Map)
                owner=Map.mapPawns.FreeColonistsSpawned.FirstOrDefault(YunjianziSoleColonistUtility.IsYunjianzi);
            var part=Find.Scenario.AllParts.OfType<ScenPart_YunjianziStartingShenji>().FirstOrDefault();
            if(part?.GrantAt(owner,Position)!=true)return;
            opened=true;
            DirtyMapMesh(Map);
            owner?.TryGetComp<CompYunjianziCultivation>()?.RememberMoment("青羽机侍一醒来，就把笔递到了我左手里。我惯用右手。");
            Messages.Message("青羽机侍醒了。它递来一支笔，看我换到右手，又低头看了看自己的手。",this,MessageTypeDefOf.PositiveEvent);
        }
        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn) => GetMultiSelectFloatMenuOptions(new[]{selPawn});
        public override IEnumerable<FloatMenuOption> GetMultiSelectFloatMenuOptions(IEnumerable<Pawn> selPawns)
        {
            foreach(var option in base.GetMultiSelectFloatMenuOptions(selPawns))yield return option;
            if(opened || !Spawned)yield break;
            if(!Unlocked){yield return new FloatMenuOption(LockedMenuLabel,()=>
                Messages.Message(LockedHint,this,MessageTypeDefOf.RejectInput,false));yield break;}
            Pawn opener=selPawns.FirstOrDefault(p=>p.Faction==Faction.OfPlayer && p.RaceProps.Humanlike &&
                p.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation) && p.CanReserveAndReach(this,PathEndMode.Touch,Danger.Deadly));
            yield return new FloatMenuOption(opener==null?"无法开启碎片方舟":"开启碎片方舟",opener==null?null:
                ()=>{
                    var job=JobMaker.MakeJob(JobDefOf.Open,this);
                    job.ignoreDesignations=true;
                    opener.jobs.TryTakeOrderedJob(job,JobTag.Misc);
                });
        }
        public override void Notify_ThingSelected()
        {
            base.Notify_ThingSelected();
            if(Spawned && !opened && !Unlocked)
                Messages.Message(LockedHint,this,MessageTypeDefOf.RejectInput,false);
        }
        public override string GetInspectString() => opened?
            (containsCompanion?"方舟已开启，青羽机侍已苏醒。":"方舟已开启，内部空无一物。"):
            !Unlocked?LockedHint:
            "舱盖松动了。选中云间子，右键开启碎片方舟。";
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref inheritor,"yjz_arkInheritor");
            Scribe_Values.Look(ref opened,"yjz_arkOpened");
            Scribe_Values.Look(ref containsCompanion,"yjz_arkContainsCompanion",true);
        }
    }
}
