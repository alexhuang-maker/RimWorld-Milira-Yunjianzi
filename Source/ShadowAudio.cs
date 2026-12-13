using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.Sound;

namespace Yunjianzi
{
    // The lightning explosion applies on a later tick, outside the synchronous
    // strike scope. Match its own DamageDef as well as direct sword strikes.
    [HarmonyPatch(typeof(DamageWorker_AddInjury),"PlayWoundedVoiceSound")]
    internal static class ShadowAudio
    {
        [ThreadStatic] internal static int strikeDepth;
        sealed class Gate
        {
            public int nextCry, nextRain;
        }
        static readonly ConditionalWeakTable<Map,Gate> gates = new ConditionalWeakTable<Map,Gate>();
        static Gate For(Map map)=>gates.GetValue(map, _=>new Gate());
        static bool Prefix(DamageInfo dinfo,Pawn pawn)
        {
            if(strikeDepth==0 && dinfo.Def!=YJZDefOf.YJZ_ShenxiaoLightning)return true;
            if(pawn.Dead || dinfo.InstantPermanentInjury || !pawn.SpawnedOrAnyParentSpawned ||
                !dinfo.Def.ExternalViolenceFor(pawn) || pawn.MapHeld==null)return true;
            // A completely silent race should not consume an audible slot.
            if(pawn.genes==null && !pawn.IsMutant &&
                !pawn.RaceProps.lifeStageAges.Exists(age=>age.soundWounded!=null))return true;
            var gate=For(pawn.MapHeld);
            int now=Find.TickManager.TicksGame;
            if(now<gate.nextCry)return false;
            gate.nextCry=now+11;
            LifeStageUtility.PlayNearestLifestageSound(pawn,age=>age.soundWounded,
                gene=>gene.soundWounded,mutant=>mutant.soundWounded,.72f);
            return false;
        }

        internal static void RainImpact(IntVec3 cell,Map map)
        {
            if(map==null)return;
            var gate=For(map);
            int now=Find.TickManager.TicksGame;
            if(now<gate.nextRain)return;
            gate.nextRain=now+8;
            SoundInfo info=SoundInfo.InMap(new TargetInfo(cell,map));
            info.volumeFactor=.72f;
            SoundDefOf.BulletImpact_Ground.PlayOneShot(info);
        }
    }
}
