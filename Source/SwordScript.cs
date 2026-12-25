using System;
using System.Linq;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Yunjianzi
{
    public sealed partial class CompZhuxie
    {
        internal int shadowHits, brandUntil, starCount, starUntil, swallowSunReady;
        internal Pawn mark;
        private List<int> ready=new List<int>();
        internal bool Trigger(Stitch skill,int lockTicks)
        {
            int i=(int)skill-70;
            while(ready.Count<=i)ready.Add(0);
            int now=Find.TickManager.TicksGame;
            if(now<ready[i])return false;
            ready[i]=now+lockTicks;return true;
        }
        private void ExposeEcho()
        {
            if(Scribe.mode==LoadSaveMode.Saving && (mark==null||mark.Destroyed||mark.Dead||!mark.Spawned||brandUntil<=Find.TickManager.TicksGame))mark=null;
            Scribe_References.Look(ref mark,"zxMark");
            Scribe_Values.Look(ref shadowHits,"zxPasses");
            Scribe_Values.Look(ref brandUntil,"zxDeadline");
            Scribe_Values.Look(ref starCount,"zxStars");
            Scribe_Values.Look(ref starUntil,"zxStarEnd");
            Scribe_Values.Look(ref swallowSunReady,"zxSwallowSunReady");
            Scribe_Collections.Look(ref ready,"zxTimings",LookMode.Value);
            ready??=new List<int>();
        }
    }

    internal static class SwordScript
    {
        internal static readonly string[] Notes={
            "近战第三次造成伤害时，从两侧交叉追斩。与七星归鞘合用时，满星多发一剑。",
            "由受击点向后贯穿四格，最多命中三个其他敌人。间隔一秒。",
            "普攻每次积一星，四秒未命中则清空。第三星触发后依次追击，优先分散目标。",
            "常随剑影标记最后命中的敌人。四秒内由诛邪近战引爆，波及两格内至多四敌。",
            "每三次常随剑影造成伤害，沿飞回剑主的路径穿敌，至多三人。间隔两秒。",
            "常随剑影命中后弹向五格内另一敌人。间隔一秒。配合刻雪，弹射命中可转移剑痕。",
            "天剑雨每半秒可落一剑，延迟打击落点两格内至多四敌。与留形合用，闪身终点也落剑。",
            "闪身后留下剑道，沿途最多命中三人。连斩共用一秒间隔。",
            "亲手斩敌时留下剑阵，延迟打击两格内至多四敌。间隔两秒，追击不会再产生遗锋。",
            "剑罡耗尽时锁定六格内最多三个敌人。每十秒一次。",
            "常驻效果。唤一剑，剑心五十重时唤两剑。与原有剑影共用出击和返航规则。",
            "追击实际造成伤害后才生效。与双飞、刻雪等追击剑法搭配。"
        };
        internal static int Rate(Stitch id,float p)
        {
            int start=id switch{
                Stitch.Stars=>8,Stitch.Twin=>12,Stitch.Brand=>32,Stitch.Counter=>36,
                Stitch.Downpour=>13,Stitch.Rift=>24,Stitch.LastGift=>25,_=>18};
            return Mathf.RoundToInt(start*(1+Math.Min(2f,.045f*p)));
        }
    }

    // Each sword stores one fixed destination. The simulation owns impacts.
    // Rendering only samples travel, so hidden maps and skipped frames hit identically.
    public sealed class BladeFlight:IExposable
    {
        internal Pawn owner;
        internal Vector3 a,b;
        internal int start,end,side,skip=-1;
        internal float damage;
        internal Stitch skill;
        internal bool done;
        internal bool Line=>skill==Stitch.Pierce||skill==Stitch.RecallEdge||skill==Stitch.Rift;
        internal bool Area=>skill==Stitch.Brand||skill==Stitch.Downpour||skill==Stitch.LastGift;
        public void ExposeData()
        {
            Scribe_References.Look(ref owner,"caster");
            Scribe_Values.Look(ref a,"from");Scribe_Values.Look(ref b,"to");
            Scribe_Values.Look(ref skill,"art");Scribe_Values.Look(ref start,"start");
            Scribe_Values.Look(ref end,"end");Scribe_Values.Look(ref side,"side");
            Scribe_Values.Look(ref skip,"skip",-1);Scribe_Values.Look(ref damage,"force");
            Scribe_Values.Look(ref done,"resolved");
        }
        internal Vector3 Point(float t)
        {
            var d=b-a;d.y=0;
            float k=Mathf.Clamp01(t);
            var normal=new Vector3(-d.z,0,d.x).normalized;
            return Vector3.Lerp(a,b,k*k*(2-k))+normal*side*Mathf.Sin(k*Mathf.PI)*Mathf.Min(d.magnitude*.36f,2f);
        }
    }

    public sealed class MapComponent_BladeFlight : MapComponent
    {
        internal List<BladeFlight> flights=new List<BladeFlight>();
        internal const int MaxFlights=80;
        public MapComponent_BladeFlight(Map map):base(map){}
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref flights,"yjz_zxFlight",LookMode.Deep);
            flights??=new List<BladeFlight>();
        }
        internal void Add(BladeFlight f)
        {
            if(flights.Count>=MaxFlights){
                int index=flights.FindIndex(s=>s.done);
                if(index<0)return;
                flights.RemoveAt(index);
            }
            flights.Add(f);
        }
        public override void MapComponentTick()
        {
            int now=Find.TickManager.TicksGame;
            for(int i=flights.Count-1;i>=0;i--){
                var f=flights[i];
                if(f.owner==null||f.owner.Dead||f.owner.Map!=map||!f.owner.Spawned){flights.RemoveAt(i);continue;}
                if(now>=f.end && !f.done){f.done=true;Resolve(f);}
                if(now>=f.end+13)flights.RemoveAt(i);
            }
        }
        private void Resolve(BladeFlight f)
        {
            var caster=f.owner;
            var c=caster.TryGetComp<CompYunjianziCultivation>();
            if(c==null)return;
            var start=f.a.ToIntVec3();var end=f.b.ToIntVec3();
            if(!start.InBounds(map)||!end.InBounds(map))return;
            if(!f.Line && !GenSight.LineOfSight(start,end,map,true))return;
            var origin=f.Line?start:end;
            float width=f.Area?2f:f.Line?.85f:1.06f;
            int left=f.Area?4:f.Line?3:1;
            // Snapshot targets before damage can remove a pawn from mapPawns.
            var victims=map.mapPawns.AllPawnsSpawned.Where(p=>p.thingIDNumber!=f.skip &&
                CompYunjianziCultivation.ValidSwordEnemy(caster,p) &&
                (f.Line ? SwordRainEchoMotion.DistanceSquared(p.Position.ToVector3Shifted().x,p.Position.ToVector3Shifted().z,f.a.x,f.a.z,f.b.x,f.b.z)
                : (p.Position.ToVector3Shifted()-f.b).sqrMagnitude)<=width*width &&
                GenSight.LineOfSight(origin,p.Position,map,true))
                .OrderBy(p=>p.Position.DistanceToSquared(origin)).ThenBy(p=>p.thingIDNumber).Take(left).ToArray();
            foreach(var pawn in victims)
            {
                if(!CompYunjianziCultivation.ValidSwordEnemy(caster,pawn))continue;
                var spot=pawn.DrawPos;
                DamageWorker.DamageResult result;
                try{
                    CompYunjianziCultivation.followDepth++;
                    result=pawn.TakeDamage(new DamageInfo(DamageDefOf.Cut,f.damage,c.SwordArmorPenetration,(f.b-f.a).AngleFlat(),caster));
                }finally{CompYunjianziCultivation.followDepth--;}
                if(result.totalDamageDealt<=0)continue;
                if(map.GetComponent<MedicineTraces>().ShowLanding(spot))
                    MapComponent_CloudCuts.Play(map,spot-Vector3.forward*.65f,spot,.56f);
                c.FollowLanded(f.skill,pawn);
            }
        }
        // A complete cross-cut / star / pierce combo can be seen together.
        // Resolve always visits the full list. Only the render pass is bounded.
        internal const int VisibleLimit=7;
        internal int DrawFlights(int now)
        {
            int count=0;
            var view=Find.CameraDriver.CurrentViewRect.ExpandedBy(2);
            foreach(var f in flights)
            {
                if(now<f.start || now>f.end+12 || f.owner==null || f.owner.Map!=map)continue;
                var dest=f.b.ToIntVec3();
                if(!dest.InBounds(map) || dest.Fogged(map))continue;
                if(!view.Contains(dest) && !view.Contains(f.Point((now-f.start)/(float)Math.Max(1,f.end-f.start)).ToIntVec3()))continue;
                BossVfx.DrawFlight(f,now);
                if(++count>=VisibleLimit)break;
            }
            return count;
        }
        public override void MapComponentUpdate()
        {
            if(Find.CurrentMap==map && flights.Count>0)DrawFlights(Find.TickManager.TicksGame);
        }
    }

    public sealed partial class CompYunjianziCultivation
    {
        [ThreadStatic] internal static int followDepth;
        internal static bool ValidSwordEnemy(Pawn caster,Pawn p)=>p!=null&&p!=caster&&!p.Dead&&!p.Downed&&p.Spawned&&
            caster!=null&&caster.Spawned&&p.Map==caster.Map&&p.HostileTo(caster);
        private IEnumerable<Pawn> NearbySwordTargets(IntVec3 center,float radius,Pawn skip=null)
        {
            var map=Pawn.Map;
            return map.mapPawns.AllPawnsSpawned.Where(p=>p!=skip && ValidSwordEnemy(Pawn,p) &&
                p.Position.InHorDistOf(center,radius)&&GenSight.LineOfSight(center,p.Position,map,true))
                .OrderBy(p=>p.Position.DistanceToSquared(center)).ThenBy(p=>p.thingIDNumber);
        }
        private void FlySword(Stitch skill,Vector3 source,Vector3 aim,int ticks,int side=0,int delay=0,int skip=-1,int percent=0)
        {
            var map=Pawn.Map;if(map==null)return;
            source.y=aim.y=0;
            Vector3 Clip(Vector3 v)=>new Vector3(Mathf.Clamp(v.x,.5f,map.Size.x-.5f),0,Mathf.Clamp(v.z,.5f,map.Size.z-.5f));
            int start=Find.TickManager.TicksGame+delay;
            // Use a realm base for secondary damage. It never inherits a second
            // critical multiplier or feeds the sword's primary on-hit hooks.
            float basis=BaseSwordDamage;
            map.GetComponent<MapComponent_BladeFlight>().Add(new BladeFlight{
                owner=Pawn,skill=skill,start=start,end=start+ticks,side=side,skip=skip,
                a=Clip(source),b=Clip(aim),damage=basis*(percent>0 ? percent : SwordScript.Rate(skill,ThreadPower(skill)))*.01f});
        }
        internal void OnSwordTouch(Pawn target)
        {
            var z=Blade;
            if(z==null||!Pawn.Spawned||target==null||target.MapHeld!=Pawn.Map||!target.HostileTo(Pawn))return;
            int now=Find.TickManager.TicksGame;
            var a=Pawn.Position.ToVector3Shifted();var b=target.PositionHeld.ToVector3Shifted();
            var d=(b-a).normalized;if(d.sqrMagnitude<.1f)d=Vector3.forward;
            var side=new Vector3(-d.z,0,d.x);
            if(followDepth==0)InvokeTraits(Omen.Hit,target,b);
            if(z.path.chain==2){
                if(Seal(5) && !HasSkill(YunjianziSkills.ArmorIgnore))
                    TraceSeal(target,5);
                if(ThreadPower(Stitch.Twin)>0){
                    FlySword(Stitch.Twin,b-2.3f*d+2.1f*side,b,14,1);
                    FlySword(Stitch.Twin,b-2.3f*d-2.1f*side,b,14,-1);
                }
                if(ThreadPower(Stitch.Third)>0 || Seal(7))
                    MapComponent_CloudCuts.Play(Pawn.Map,a-side,b+side,1.1f);
            }
            if(ThreadPower(Stitch.Pierce)>0 && z.Trigger(Stitch.Pierce,60))
                FlySword(Stitch.Pierce,b,b+d*4f,12,0,0,target.thingIDNumber);
            if(ThreadPower(Stitch.Stars)>0){
                if(now>=z.starUntil)z.starCount=0;
                z.starUntil=now+240;z.starCount++;
                if(z.starCount>=3){
                    z.starCount=0;
                    int count=ThreadPower(Stitch.Twin)>0?4:3;
                    var victims=NearbySwordTargets(target.PositionHeld,5).Take(count).ToArray();
                    if(victims.Length>0)for(int i=0;i<count;i++){
                        float offset=(i-(count-1)*.5f);
                        FlySword(Stitch.Stars,a-1.3f*d+side*offset*1.4f,victims[i%victims.Length].Position.ToVector3Shifted(),17,offset<0?-1:1,3*i);
                    }
                }
            }
            if(z.mark==target&&z.brandUntil>now && ThreadPower(Stitch.Brand)>0){
                z.mark=null;z.brandUntil=0;
                FlySword(Stitch.Brand,b,b,10);
            }
        }
        internal void ShadowFollow(Thing target)
        {
            if(target is not Pawn p||!ValidSwordEnemy(Pawn,p))return;
            var z=Blade;if(z==null)return;
            int now=Find.TickManager.TicksGame;
            var b=p.Position.ToVector3Shifted();
            InvokeTraits(Omen.Shadow,p,b);
            if(ThreadPower(Stitch.Brand)>0){z.mark=p;z.brandUntil=now+240;}
            if(ThreadPower(Stitch.RecallEdge)>0 && ++z.shadowHits>=3 && z.Trigger(Stitch.RecallEdge,120)){
                z.shadowHits=0;
                FlySword(Stitch.RecallEdge,b,Pawn.Position.ToVector3Shifted(),18);
            }
            if(ThreadPower(Stitch.Ricochet)>0){
                var next=NearbySwordTargets(p.Position,5,p).FirstOrDefault();
                if(next!=null && z.Trigger(Stitch.Ricochet,60))FlySword(Stitch.Ricochet,b,next.Position.ToVector3Shifted(),13,1);
            }
        }
        internal void FollowLanded(Stitch skill,Pawn victim)
        {
            var z=Blade;if(z==null)return;
            InvokeTraits(Omen.Echo,victim);
            if(skill==Stitch.Ricochet && ThreadPower(Stitch.Brand)>0 && ValidSwordEnemy(Pawn,victim))
            {z.mark=victim;z.brandUntil=Find.TickManager.TicksGame+240;}
            if(ThreadPower(Stitch.Spirit)>0 && z.Trigger(Stitch.Spirit,60))
            {
                float before=Energy;
                Energy+=1f+.5f*ThreadPower(Stitch.Spirit);
                if(Energy>before)TraceWeave(Pawn,Stitch.Spirit);
            }
        }
        internal void RainFollow(Vector3 point,bool natural=true)
        {
            if(natural)InvokeTraits(Omen.Rain,point:point);
            if(Pawn.Spawned && ThreadPower(Stitch.Downpour)>0 && Blade.Trigger(Stitch.Downpour,30))
                FlySword(Stitch.Downpour,point,point,18);
        }
        private void RiftFollow(Vector3 from,Vector3 to)
        {
            InvokeTraits(Omen.Blink,point:to,from:from);
            if(ThreadPower(Stitch.Rift)<=0 || !Blade.Trigger(Stitch.Rift,60))return;
            FlySword(Stitch.Rift,from,to,14);
            RainFollow(to,false);
        }
        private void CounterFlight(int now)
        {
            if(!Pawn.Spawned || ThreadPower(Stitch.Counter)<=0 || !Blade.Trigger(Stitch.Counter,600))return;
            int i=0;
            foreach(var target in NearbySwordTargets(Pawn.Position,6).Take(3))
                FlySword(Stitch.Counter,Pawn.Position.ToVector3Shifted(),target.Position.ToVector3Shifted(),16,++i%2==0?-1:1);
        }
        internal void OnSwordKill(Map map,IntVec3 cell,bool evil)
        {
            if(!Pawn.Spawned || Pawn.Map!=map||!cell.InBounds(map))return;
            if(followDepth==0)InvokeTraits(Omen.Kill,point:cell.ToVector3Shifted(),evil:evil);
            if(Seal(10) && Energy<EnergyMax && HolyLight.Now>=Blade.swallowSunReady)
            {
                Blade.swallowSunReady=HolyLight.Now+1200;
                Energy+=EnergyMax*.12f;
                TraceSeal(Pawn,10);
            }
            if(Seal(15) && Injuries(Pawn).Any())
            {
                HolyLight.Restore(Pawn,18f,sparks:false);
                TraceSeal(Pawn,15);
            }
            if(Seal(17) && RestoreFromRobe(ShieldMax*.20f))TraceSeal(Pawn,17);
            if(evil && Seal(22) && AdvanceRain(480))TraceSeal(Pawn,22);
            if(followDepth==0 && ThreadPower(Stitch.LastGift)>0 && Blade.Trigger(Stitch.LastGift,120))
                FlySword(Stitch.LastGift,cell.ToVector3Shifted(),cell.ToVector3Shifted(),23);
        }
        internal void DrawSwordScript()
        {
            var z=swordBook;
            if(z==null||!Pawn.Spawned||Pawn.Map!=Find.CurrentMap)return;
            int now=Find.TickManager.TicksGame;
            if(z.starCount>0 && now<z.starUntil)BossVfx.DrawStars(Pawn.DrawPos,z.starCount,now);
            if(now<z.brandUntil && ValidSwordEnemy(Pawn,z.mark) && !z.mark.Position.Fogged(Pawn.Map))
                BossVfx.DrawBrand(z.mark.DrawPos,now);
        }
    }
}
