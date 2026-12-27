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
        internal const string LockedHint = "碎片方舟尚未解封。请先让西娅研读白玉碑前的《问道录》，承名后即可开舱。";
        internal const string LockedMenuLabel = "承名后方可开启碎片方舟";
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
                    1 => "碎片方舟内空无一人。枕边一处笔槽，墨痕早已干透。",
                    2 => "碎片方舟内空无一人。舱盖上的星图依旧指向孤云遗冢。",
                    3 => "碎片方舟内空无一人。岁月磨尽了舱上的铭文，衬里还留着一道羽痕。",
                    4 => "碎片方舟内空无一人。舱盖内侧留有一道划痕，昔日有人从这里破舱而出。",
                    _ => "第五座空舱已开启。舱壁上刻着六座方舟，只有一座刻有青羽印记。"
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
            owner?.TryGetComp<CompYunjianziCultivation>()?.RememberMoment("昔日随师尊远行的青羽机侍已从方舟中苏醒，今后将与我同行。");
            Messages.Message("青羽机侍已苏醒。它认出了云间一脉的剑意，俯身行礼，与我结契。",this,MessageTypeDefOf.PositiveEvent);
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
