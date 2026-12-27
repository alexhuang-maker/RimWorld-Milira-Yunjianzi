using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziCultivation
    {
        internal int exchangeReady, wardReady, chargeReady;
        private bool Fighting => Pawn.Drafted || Pawn.mindState?.enemyTarget!=null ||
            GenTicks.TicksGame-lastDamageTick<1200;
        private float PassiveFactor => RobeEnergyRecoveryFactor * CloudSwordArrayRecoveryFactor *
            (ShieldMax>0 && Shield>=ShieldMax ? 1+.04f*ThreadPower(Stitch.Tide) : 1);
        internal float PassivePerSecond
        {
            get
            {
                float factor=PassiveFactor;
                if(!Fighting) return .0012f*YunjianziStrength.Recovery*factor;
                // Double the combined affix bonus once. Equipment keeps its normal rate,
                // and even a dedicated recovery build still recovers faster at rest.
                float equipment=RobeBaseRecovery*CloudSwordArrayRecoveryFactor;
                return .00048f*YunjianziStrength.Recovery*(factor+(factor-equipment));
            }
        }
        internal string SpiritTip => $"{(Fighting?"戒备":"日常")}回灵每小时 +{PassivePerSecond*GenDate.TicksPerHour/60f:0.#%}。戒备时，泉涌、枯荣和潮生合计提供的自然回灵加成翻倍。打坐与抚筝可更快回满。";
        private bool CanDirect => Pawn.Spawned && Pawn.Faction==Faction.OfPlayer && !Pawn.Dead && !Pawn.Downed &&
            !Pawn.InMentalState && Pawn.Awake() && HasOpenedBoundScroll && Pawn.CurJobDef!=YJZDefOf.YJZ_Breakthrough && EnergyMax>0;
        private float SpiritPrice(int percent) => Mathf.Ceil(EnergyMax*percent/100f);
        private static HediffDef Effect(string id)=>DefDatabase<HediffDef>.GetNamed(id);
        private static string WaitFor(int ready)=>ready>GenTicks.TicksGame?"还需"+(ready-GenTicks.TicksGame).ToStringTicksToPeriod():null;
        private CompJadeSpring NearestPool => SpringLink.At(Pawn).pool;
        private float TransferSize(CompJadeSpring pool,bool deposit)
        {
            if(pool==null || pool!=NearestPool)return 0;
            float limit=deposit ? Mathf.Min(Energy,pool.FillLimit-pool.reserve) : Mathf.Min(EnergyMax-Energy,pool.reserve);
            return Mathf.Min(EnergyMax*.25f,limit);
        }
        internal bool TransferSpirit(CompJadeSpring pool,bool deposit)
        {
            if(!CanDirect || GenTicks.TicksGame<exchangeReady || pool==null || !pool.Online)return false;
            float amount=TransferSize(pool,deposit);
            if(amount<.01f)return false;
            if(!deposit)amount=-amount;
            Energy-=amount;
            pool.reserve=Mathf.Clamp(pool.reserve+amount,0,CompJadeSpring.ReserveMax);
            exchangeReady=GenTicks.TicksGame+GenDate.TicksPerHour;
            return true;
        }
        internal bool SpiritWork()
        {
            var effect=Effect("YJZ_SpiritWork");
            if(!CanDirect || Pawn.health.hediffSet.HasHediff(effect) || !TrySpend(SpiritPrice(25)))return false;
            Pawn.health.AddHediff(effect);
            return true;
        }
        internal bool SpiritWard()
        {
            if(!CanDirect || GenTicks.TicksGame<wardReady || Shield>=ShieldMax-.01f || !TrySpend(SpiritPrice(20)))return false;
            Shield+=ShieldMax*.4f;
            wardReady=GenTicks.TicksGame+2*GenDate.TicksPerHour;
            return true;
        }
        private bool LinkedMachine(Pawn target)=>target?.Spawned==true && target.Map==Pawn.Map && !target.Dead &&
            target.Faction==Faction.OfPlayer && target.needs?.energy!=null &&
            target.TryGetComp<CompYunjianziShenji>()?.IsBoundTo(Pawn)==true &&
            Pawn.Position.InHorDistOf(target.Position,18) && GenSight.LineOfSight(Pawn.Position,target.Position,Pawn.Map,true);

        internal bool FeedMachine(Pawn target,bool boost)
        {
            if(!CanDirect || !LinkedMachine(target))return false;
            var battery=target.needs.energy;
            if(boost)
            {
                var effect=Effect("YJZ_ShenjiDrive");
                if(target.Downed || battery.CurLevel<25 || target.health.hediffSet.HasHediff(effect) || !TrySpend(SpiritPrice(15)))return false;
                battery.CurLevel-=20;
                target.health.AddHediff(effect);
            }
            else
            {
                if(GenTicks.TicksGame<chargeReady || battery.CurLevel>=battery.MaxLevel-.01f ||
                    battery.currentCharger!=null || !TrySpend(SpiritPrice(20)))return false;
                battery.CurLevel+=25;
                chargeReady=GenTicks.TicksGame+4*GenDate.TicksPerHour;
            }
            return true;
        }
        private void AimMachine(bool boost)
        {
            Find.Targeter.BeginTargeting(new TargetingParameters{
                canTargetPawns=true,canTargetMechs=true,canTargetBuildings=false,canTargetItems=false,
                validator=t=>LinkedMachine(t.Thing as Pawn)
            },t=>{
                if(!FeedMachine(t.Pawn,boost))
                    Messages.Message(boost?"须有至少 25 点电量，且尚未超频。":"请检查距离、电量、外接充电与冷却。",Pawn,MessageTypeDefOf.RejectInput,false);
            },Pawn);
        }
        private Command_Action SpiritControl()
        {
            var cmd=new Command_Action{
                defaultLabel="灵力调度",
                defaultDesc=SpiritTip+"\n用当前灵力赶工、补剑罡或支援 18 格内可见的绑定神机。超频持续 4 小时，启动至少需 25 点电量。补剑罡冷却 2 小时，接引冷却 4 小时。\n在聚元池 8 格内存取，每次最多转移灵力上限的 25%，间隔 1 小时。以上均不消耗修为。",
                icon=YunjianziAbilityTextures.SpiritTransfer,
                action=OpenSpiritControl
            };
            if(!CanDirect)cmd.Disable("需要清醒且能行动的云间子，闭关时不可调度。");
            return cmd;
        }
        private void OpenSpiritControl()
        {
            if(!CanDirect)return;
            var choices=new List<FloatMenuOption>();
            void Add(string label,int ratio,string blocked,Action doIt)
            {
                float cost=SpiritPrice(ratio);
                if(Energy+.001f<cost)blocked=$"缺 {Mathf.CeilToInt(cost-Energy)} 灵";
                choices.Add(new FloatMenuOption(label+$"  ·  {cost:0} 灵"+(blocked==null?"":"  ｜  "+blocked),blocked==null?doIt:null));
            }
            Add("赶工 · 工作 +35%，4 小时",25,Pawn.health.hediffSet.HasHediff(Effect("YJZ_SpiritWork"))?"生效中":null,()=>SpiritWork());
            Add("回护 · 补 40% 剑罡",20,Shield>=ShieldMax-.01f?"剑罡已满":WaitFor(wardReady),()=>SpiritWard());
            Add("接引 · 18 格内神机电量 +25",20,WaitFor(chargeReady),()=>AimMachine(false));
            Add("超频 · 工作 +50%，移速 +20%，耗电 20",15,null,()=>AimMachine(true));
            var pool=NearestPool;
            foreach(bool deposit in new[]{true,false})
            {
                float amount=TransferSize(pool,deposit);
                string reason=pool==null?"须靠近运转中的聚元池":WaitFor(exchangeReady);
                if(reason==null && amount<.01f)reason=deposit?"池满或无余灵":"灵满或池空";
                var label=(deposit?"存入":"取回")+$" {amount:0.##} 灵"+(pool==null?"":$"  ·  池余 {pool.reserve:0.#}")+(reason==null?"":"  ｜  "+reason);
                choices.Add(new FloatMenuOption(label,reason==null?()=>TransferSpirit(pool,deposit):null));
            }
            Find.WindowStack.Add(new FloatMenu(choices));
        }
    }
}
