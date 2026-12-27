using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Verse;
using RimWorld;

namespace Yunjianzi
{
    public sealed partial class CompYunjianziShenji
    {
        internal bool AuditLine(Pawn p)=>StarLine(p.Position.ToVector3Shifted());
        internal Pawn[] AuditEnemies(IntVec3 center,float radius,bool reference)
        {
            if(!reference)return Enemies(center,radius);
            return Pawn.Map.mapPawns.AllPawnsSpawned.Where(p=>HostileUnit(p)&&p.Position.InHorDistOf(center,radius))
                .OrderBy(p=>p.Position.DistanceToSquared(center)).ThenBy(p=>p.thingIDNumber).ToArray();
        }
    }

    // Run under -YJZPracticeAudit -YJZJiuxiaoAudit -YJZChipStress in an isolated save directory.
    internal static partial class PracticeRuntime
    {
        static int frameBudget,frameSkips,frameEdges,peakBudget,totalSkips,flashesMade,flashesMerged;
        static int stressStart,frameGates,gateFrame,gateLimit,gateContacts;
        static IntVec3 finalCenter;
        static int drawnRank,lockId,lockDeadline,crushDeadline;
        static float drawnWidth,drawnHeight,drawnOpacity;
        static Pawn gateArcher,gateProbe;
        static int probeHits,cloudCount,cloudStart,cloudPeak,cloudHits;
        static int cloudDrawTick,cloudTickBefore;
        static float cloudAge,cloudWidth,cloudHeight;
        static readonly Dictionary<int,(float width,float height,float z)> cloudPath=new();
        static void CheckCloudSpread(int impact,int step,float width,float height)
        {
            var start=cloudPath[impact-30];
            var middle=cloudPath[impact-18];
            var end=cloudPath[impact];
            bool continuous=true;
            for(int tick=impact-30+step;tick<=impact;tick+=step)
            {
                var a=cloudPath[tick-step];
                var b=cloudPath[tick];
                continuous&=b.width>a.width && b.height>a.height && b.z<a.z;
            }
            Check(continuous && start.width<3 && start.height<2.5f && end.width==width && end.height==height &&
                Mathf.Abs(middle.width-(1.9f+width)*.5f)<.01f && start.z-end.z>4.2f && start.z-end.z<4.6f,
                $"镇压 {impact} 边降边展开，起势、中途和落地宽度 {start.width:F2}、{middle.width:F2}、{end.width:F2} 格");
        }
        static Pawn cloudEdge;
        static bool CloudAt(JiuxiaoGate gate,int along,int across)
        {
            int bit=(along+7)*5+(across+2);
            return ((int)gate.cloudCells[bit/20] & (1<<(bit%20)))!=0;
        }
        static void AimAtGate(JiuxiaoGate gate)
        {
            gateArcher.stances.stunner.StopStun();
            var verb=gateArcher.equipment.PrimaryEq.PrimaryVerb;
            gateArcher.stances.SetStance(new Stance_Warmup(100,gate.Leader.Pawn,verb));
        }
        static bool tracking,hot,liveRound;
        static CompYunjianziShenji[] squad;
        static readonly List<(int owner,int tick,int target,int stun)> windHits=new();
        static readonly HashSet<int> shootersUnderTest=new();
        static void BeginFrame()=>cloudCount=frameGates=frameSkips=frameEdges=frameBudget=0;
        static void CountDraw(Material mat,Vector3 pos,float width,float height,float alpha,int kind,float age,Material ___descent,
            int ___budget,Material ___windEdge,Material ___pulse,Material ___wake,Material[] ___gateArt)
        {
            if(alpha<=.008f||width<=.01f||height<=.01f)return;
            if((kind==2||kind==3)&&mat!=___pulse&&mat!=___wake)return;
            if(___budget<=0){frameSkips++;return;}
            frameBudget++;
            if(mat==___windEdge)frameEdges++;
            if(mat==___descent)
            {
                cloudAge=age;cloudWidth=width;cloudHeight=height;
                if(age<=0)cloudPath[Now]=(width,height,pos.z);
                cloudDrawTick=Now;cloudCount++;
                cloudPeak=Math.Max(cloudPeak,cloudCount);
                if(age==0 && Now!=cloudTickBefore)
                {
                    cloudTickBefore=Now;cloudHits++;
                    Note($"CLOUD 落地 {Now} 尺寸 {width}×{height} 绘制 {cloudCount} 次");
                }
            }
            if(kind==0 && System.Array.IndexOf(___gateArt,mat)>=0)
            {
                frameGates++;
                drawnRank=System.Array.IndexOf(___gateArt,mat)+1;
                drawnWidth=width;drawnHeight=height;drawnOpacity=alpha;
            }
        }
        static void TrackChip(Pawn enemy,DamageInfo damage)
        {
            if(gateProbe!=null && enemy==gateProbe && damage.Def==DamageDefOf.Cut &&
                Mathf.Abs(damage.Amount-YunjianziStrength.Damage(4))<.01f)probeHits++;
            if(!tracking||damage.Def!=DamageDefOf.Cut||!shootersUnderTest.Contains(enemy.thingIDNumber))return;
            if(Mathf.Abs(damage.Amount-YunjianziStrength.Damage(6))>.01f)return;
            windHits.Add((damage.Instigator.thingIDNumber,Now-stressStart,enemy.thingIDNumber,enemy.stances.stunner.StunTicksLeft));
        }
        static void TrackFlash(FleckCreationData __0,bool __runOriginal)
        {
            if(!tracking || __0.def.defName!="PlainFlash")return;
            if(__runOriginal)flashesMade++;
            else flashesMerged++;
        }
        static void StressHooks()
        {
            var h=new Harmony("local.yjz.jiuxiao.telemetry");
            HarmonyMethod Hook(string n)=>new HarmonyMethod(typeof(PracticeRuntime),n);
            h.Patch(AccessTools.Method(typeof(JiuxiaoArt),"Begin"),postfix:Hook(nameof(BeginFrame)));
            h.Patch(AccessTools.Method(typeof(JiuxiaoArt),"Draw"),prefix:Hook(nameof(CountDraw)));
            h.Patch(AccessTools.Method(typeof(JiuxiaoImpact),"Apply"),prefix:Hook(nameof(TrackChip)));
            h.Patch(AccessTools.Method(typeof(FleckManager),"CreateFleck"),postfix:Hook(nameof(TrackFlash)));
        }
        static void StressFocus(int x,int z,int size=5)
        {
            Find.ScreenshotModeHandler.Active=true;
            Find.Selector.ClearSelection();
            Find.CameraDriver.SetRootPosAndSize(Cell(x,z).ToVector3Shifted(),size);
        }
        static void StressPic(string label)
        {
            Messages.Clear();
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder,label+".png"));
            Note($"SCREEN {label} budget={frameBudget} skipped={frameSkips} blades={frameEdges}");
        }
        static void StressQuery(CompYunjianziShenji u,IntVec3 point,float r)
        {
            Pawn[] Run(bool reference)=>u.AuditEnemies(point,r,reference);
            var expected=Run(true);
            Check(expected.SequenceEqual(Run(false)),$"半径 {r} 格，目标和顺序一致，数量 {expected.Length}");
            const int n=500;
            for(int i=0;i<2000;i++)Run(i%2==0);
            foreach(bool original in new[]{true,false})
            {
                var times=new List<double>();var allocations=new List<long>();
                for(int j=0;j<7;j++)
                {
                    long start=System.Diagnostics.Stopwatch.GetTimestamp();
                    long bytes=GC.GetAllocatedBytesForCurrentThread();
                    for(int i=0;i<n;i++)Run(original);
                    allocations.Add((GC.GetAllocatedBytesForCurrentThread()-bytes)/n);
                    times.Add(1E6*(System.Diagnostics.Stopwatch.GetTimestamp()-start)/System.Diagnostics.Stopwatch.Frequency/n);
                }
                times.Sort();allocations.Sort();
                Note($"BENCH r={r} old={original} median_us={times[3]:F3} bytes={allocations[3]}");
            }
        }
        static bool StressTest()
        {
            if(phase==0)
            {
                Setup();WardRealm(4);c.AddCultivation(c.Missing,false);
                Perk(YunjianziSkills.ShenjiSummon);Perk(YunjianziSkills.ShenjiShield);
                Perk(YunjianziSkills.ShenjiGatling);Perk(YunjianziSkills.ShenjiGauss);Perk(YunjianziSkills.ShenjiRicochetLaser);
                StressHooks();
                Move(pawn,Cell(-22,22));
                var near=General("Windstep",-16,-13);
                var range=General("Starseer",6,-14);
                var guard=General("CloudCommandChip",-22,-11);
                var friend=General("Starseer",-11,-13);
                near.contactUntil=Now+9999;
                guard.CommandTick(Now,map.GetComponent<JiuxiaoField>());
                var body=ChipFoe(-15,-13);
                var gunner=ChipFoe(-8,-12);
                shootersUnderTest.Add(gunner.thingIDNumber);tracking=true;
                BladeHit(near,body);
                for(int i=0;i<3;i++)Receive(near,gunner);
                BladeHit(near,body);
                At(Now+1);stressStart=Now;near.AuditRun();
                Check(windHits.Count==1&&windHits[0].stun==75&&near.AuditWind.flights.Count==2,
                    "首刃即时打断，另两枚已发射");
                Receive(friend,gunner);
                Check(near.AuditWind.blockAt==Now&&friend.ShieldEnergy==friend.ShieldMax&&
                    map.GetComponent<JiuxiaoField>().AuditFx(SkyFx.Cover)==1,"落旗点 4 格边缘护援与回流");
                At(Now+7);StressFocus(-13,-13);
                phase=6200;frame=0;return false;
            }
            if(phase==6200)
            {
                if(frame<48)return false;
                StressPic("stress-cover");phase=6201;frame=0;return false;
            }
            if(phase==6201)
            {
                if(frame<8)return false;
                GameDataSaveLoader.SaveGame("JiuxiaoMidFlight");
                Reload(6202,"JiuxiaoMidFlight");return false;
            }
            if(phase==6202)
            {
                Bind();
                var grid=map.GetComponent<JiuxiaoField>();
                var near=grid.units.Single(x=>x.AuditWind!=null);
                var guard=grid.units.Single(x=>x.CanCommand);
                Check(near.AuditWind.flights.Count==2&&near.AuditWind.flights.All(x=>x.target!=null),"读档保留在途风刃和目标");
                for(int t=8;t<=26;t++){At(stressStart+t);near.AuditRun();near.AuditRun();}
                Check(windHits.Select(x=>x.tick).SequenceEqual(new[]{0,12,24})&&windHits.All(x=>x.stun==75)
                    &&near.AuditWind.flights.Count==0,"同一射手在 0、12、24 刻各结算 1 次，读档和重复更新无重复命中");
                tracking=false;
                var stars=grid.units.Single(x=>x.Pawn.Position==Cell(6,-14));
                var row=new[]{ChipFoe(12,-14),ChipFoe(14,-14),ChipFoe(16,-14)};
                BladeHit(stars,row[0],3);stars.AuditRun();
                Check(row.All(p=>stars.AuditLine(p)&&stars.AuditStars.snared.Contains(p.thingIDNumber)&&p.stances.stunner.StunTicksLeft==36),"三人共线，主目标在端点，全部截停");
                var middle=General("Starseer",7,-5);
                var vertical=new[]{ChipFoe(14,-3),ChipFoe(14,-5),ChipFoe(14,-7)};
                BladeHit(middle,vertical[1],3);middle.AuditRun();
                Check(vertical.All(p=>middle.AuditLine(p)&&middle.AuditStars.snared.Contains(p.thingIDNumber))&&
                    middle.AuditStars.apex!=Vector3.zero,"三人共线，主目标居中，全部截停");
                guard.Pawn.stances.stunner.StunFor(80,row[0],false,false);
                stars.AuditShield(190);Receive(stars,row[0]);
                Check(!guard.CanCommand && !stars.AuditWard.lit && stars.ShieldEnergy==190 && stars.AuditWard.blocks==2,
                    "唯一辅助受控，已亮的灯抵消敌袭");
                Receive(stars,row[0]);Receive(stars,row[0]);Receive(stars,row[0]);
                Check(!stars.AuditWard.lit && stars.AuditWard.blocks==0 && stars.ShieldEnergy==140,
                    "护灯继续拦截两发，耗尽后不凭空续灯");
                At(Now+9);StressFocus(11,-13);phase=6203;frame=0;return false;
            }
            if(phase==6203)
            {
                if(frame<45)return false;
                StressPic("stress-row");phase=6204;frame=0;return false;
            }
            if(phase==6221)Bind();
            var field=map.GetComponent<JiuxiaoField>();
            if(phase==6204)
            {
                if(frame<8)return false;
                for(int i=0;i<60;i++)ChipFoe(i%15-7,19+i/15);
                var near=field.units.Single(x=>x.AuditWind!=null);
                Note("地图单位总数 "+map.mapPawns.AllPawnsSpawned.Count);
                StressQuery(near,near.AuditWind.portal.center,3.5f);
                StressQuery(near,Cell(12,-14),6f);
                StressQuery(near,Cell(12,-14),40f);
                At(Now+1000);
                field.TickGates(Now);
                StressFocus(10,6,8);
                gateFrame=0;phase=6220;frame=0;return false;
            }
            if(phase==6220)
            {
                if(frame<50)return false;
                int n=gateFrame++;
                if(n==0 || n==20 || n==40 || n==60)
                {
                    int index=n/20;
                    int z=new[]{5,9,1,10}[index];
                    var u=General("Windstep",10,z);
                    var enemy=ChipFoe(11,z);
                    BladeHit(u,enemy);
                    var g=u.AuditWind.portal;
                    var beforeSpeed=enemy.GetStatValue(StatDefOf.MoveSpeed);
                    Check(field.gates.Count==1 && g.rank==Math.Min(index+1,3) && g.members.Count==index+1 &&
                        g.Reach==Math.Min(3+2*index,7) && g.end==Now+360,
                        $"第 {index+1} 台加入后，仅 1 座天门，{g.rank} 阶，两侧各 {g.Reach} 格，剩余 6 秒");
                    if(index==2)finalCenter=g.center;
                    if(index==3)
                    {
                        Check(g.center==finalCenter && g.opened==Now-120 && g.grewAt==Now-40,
                            "第四次合门只刷新时长，门心及显形时间不变");
                        gateLimit=g.end;
                    }
                    At(Now+1);
                    u.AuditRun();
                    Check(g.pulled.Contains(enemy.thingIDNumber),"新入阵敌人受到实际牵引");
                    var weight=DefDatabase<HediffDef>.GetNamed("YJZ_Hediff_JiuxiaoGateWeight");
                    var applied=enemy.health.hediffSet.GetFirstHediffOfDef(weight);
                    Check(applied?.TryGetComp<HediffComp_Disappears>()?.ticksToDisappear==30 &&
                        Mathf.Abs(enemy.GetStatValue(StatDefOf.MoveSpeed)-beforeSpeed*.70f)<.03f,
                        $"第 {index+1} 台开门后实测敌人移动速度为原来的 70%，持续 30 刻");
                    if(index<2)gateArcher=enemy;
                    if(index==2)crushDeadline=g.nextCrush;
                    if(index==3)Check(g.nextCrush==crushDeadline && g.aimReady[lockId]==lockDeadline,
                        "续时不重置镇压或截射间隔");
                    At(Now+1);
                }
                else At(Now+2);
                var current=field.gates.Single();
                if(n==72)Check(cloudPeak==0,"低阶天门、合门升阶和截射均不触发金云");
                if(n==4 || n==24 || n==28 || n==87)AimAtGate(current);
                field.TickGates(Now);
                if(n==7 || n==31)
                {
                    Check(gateArcher.stances.curStance is Stance_Warmup,n==7?"一阶不打断后续瞄准":"两秒内同一敌人不重复截射");
                    gateArcher.stances.CancelBusyStanceHard();
                }
                if(n==26 || n==89)
                {
                    lockId=gateArcher.thingIDNumber;
                    Check(gateArcher.stances.curStance is not Stance_Warmup && current.aimReady.ContainsKey(lockId),
                        n==26?"二阶实际打断原版远程武器预热":"原截射间隔结束后再次生效");
                    lockDeadline=current.aimReady[lockId];
                }
                if(n==12 || n==32 || n==52 || n==72 || n==88)
                {
                    Check(frameGates==1 && drawnRank==current.rank && drawnOpacity>.90f,
                        $"单门绘制 帧 {n} 阶数 {drawnRank} 尺寸 {drawnWidth:F2}×{drawnHeight:F2} 不透明度 {drawnOpacity:F2}");
                }
                Messages.Clear();
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"gate-"+n.ToString("D3")+".png"));
                if(n<89)return false;
                var group=field.gates.Single();
                gateContacts=group.pulled.Count;
                Check(gateContacts==4 && group.pulled.Distinct().Count()==4,"多次合门不重复牵引或回盾");
                GameDataSaveLoader.SaveGame("JiuxiaoSharedGate");
                Reload(6221,"JiuxiaoSharedGate");return false;
            }
            if(phase==6221)
            {
                var grid=field;
                var g=grid.gates.Single();
                Check(g.rank==3 && g.center==finalCenter && g.end==gateLimit && g.pulled.Count==gateContacts &&
                    g.members.Count==4 && g.members.All(x=>x.AuditWind.portal==g),"读档后四台共用同一座满阶天门，保留时限和触门记录");
                Check(g.aimReady[lockId]==lockDeadline && g.nextCrush==crushDeadline,
                    "读档保留每名敌人的截射间隔和三阶镇压时刻");
                gateArcher=null;
                var caster=g.members[0];
                caster.Pawn.Destroy();
                Check(g.members.Count==3 && grid.gates.Single()==g,"最初开门者离场，其他三台维持天门");
                foreach(var member in g.members)member.AuditShield(500);
                var edge=ChipFoe(13,-3);
                var outside=ChipFoe(13,-4);
                At(Now+1);
                gateProbe=edge;probeHits=0;
                int before=grid.NewThrusts(g,Now),previous=grid.AuditFx(SkyFx.Thrust);
                foreach(var member in g.members)Receive(member,edge);
                grid.TickGates(Now);
                int strikes=grid.NewThrusts(g,Now)-before;
                grid.TickGates(Now);
                Note($"合击计数：先前未消散 {previous} 道，当前门本刻新增 {strikes} 道，边缘目标命中 {probeHits} 次");
                Check(strikes==2 && grid.NewThrusts(g,Now)-before==2 && probeHits==1,
                    "三台同时抵挡只新增一对双矛，重复更新后同一敌人只结算一次");
                gateProbe=null;
                Check(g.pulled.Contains(edge.thingIDNumber) && !g.pulled.Contains(outside.thingIDNumber) &&
                    edge.stances.stunner.Stunned,"三阶边界覆盖侧向第 7 格、纵深第 2 格，排除第 8 格");
                Check(g.pulled.Count==gateContacts+1,"加入一个新敌人只增加一条牵引记录");
                Check(g.members.All(x=>Mathf.Abs(x.ShieldEnergy-500-x.ShieldMax*.07f)<.1f),"全员分别获得 3% 云罡与 4% 牵引回盾");
                Move(edge,Cell(13,-3));
                edge.stances.stunner.StopStun();
                At(crushDeadline-1);grid.TickGates(Now);
                Check(edge.Position==Cell(13,-3) && !edge.stances.stunner.Stunned,"三阶首次镇压未提前触发");
                At(crushDeadline);grid.TickGates(Now);grid.TickGates(Now);
                Check(edge.Position==Cell(11,-1) && edge.stances.stunner.StunTicksLeft==36 &&
                    g.nextCrush==Now+120 && g.members.All(x=>Mathf.Abs(x.ShieldEnergy-500-x.ShieldMax*.07f)<.1f),
                    "三阶再次牵引 2 格、眩晕 36 刻，不重复回盾");
                var remote=General("Windstep",-11,7);
                BladeHit(remote,ChipFoe(-10,7));
                Check(grid.gates.Count==2 && remote.AuditWind.portal!=g,"远处战线另开一座天门");
                var wall=GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.WoodLog),Cell(-7,7),map);
                var behind=General("Windstep",-3,7);
                BladeHit(behind,ChipFoe(-4,7));
                Check(grid.gates.Count==3 && behind.AuditWind.portal!=remote.AuditWind.portal,"隔墙且不足十格的两处战斗不合门");
                wall.Destroy();
                At(gateLimit);
                grid.TickGates(Now);
                Check(grid.gates.Count==2 && g.members.All(x=>x.AuditWind.gateEnd==0) &&
                    remote.AuditWind.gateEnd>Now,"共用门按刷新时限关闭，不影响其他战线");
                var slow=DefDatabase<HediffDef>.GetNamed("YJZ_Hediff_JiuxiaoGateWeight");
                Check(edge.health.hediffSet.HasHediff(slow) && !outside.health.hediffSet.HasHediff(slow),
                    "重压仅作用于门内敌人");
                for(int i=0;i<31;i++)Find.TickManager.DoSingleTick();
                Check(!edge.health.hediffSet.HasHediff(slow),"关门后实际推进 31 刻，重压解除");
                cloudHits=cloudPeak=0;
                phase=6205;frame=0;return false;
            }
            if(phase==6205||phase==6209||phase==6210)
            {
                if(frame<8)return false;
                At(Now+1000);
                foreach(var u in field.units.ToArray())
                    if(u.Pawn.kindDef==YJZDefOf.YJZ_Shenji_Tianjiang)u.Pawn.Destroy();
                foreach(var p in map.mapPawns.AllPawnsSpawned.Where(p=>p.Faction==Faction.OfMechanoids &&
                    p.Position.InHorDistOf(map.Center,30)).ToArray())p.Destroy();
                hot=phase!=6205;
                liveRound=phase==6210;
                StartSquad();
                phase=6206;frame=0;return false;
            }
            if(phase==6206)
            {
                if(frame<50)return false;
                phase=6207;
            }
            if(phase==6207)
            {
                int t=Now-stressStart;
                peakBudget=Math.Max(peakBudget,frameBudget);
                totalSkips+=frameSkips;
                if(t==7)
                {
                    Check(frameGates==1 && field.gates.Count==1 && field.gates[0].rank==(hot?3:2),
                        $"{squad.Length} 台同时释放，实际只有 1 座 {field.gates[0].rank} 阶天门");
                    Check(frameEdges==squad.Length,$"{squad.Length} 台同时释放，实际绘制 {frameEdges} 枚风刃");
                    StressPic((liveRound?"live-":"stress-")+squad.Length);
                }
                if(t==0||t==7||t==12||t==24||t==36)
                    Note($"FRAME size={squad.Length} tick={t} blades={frameEdges} hits={windHits.Count} budget={frameBudget} skipped={frameSkips}");
                if(hot&&t<38)
                    ScreenCapture.CaptureScreenshot(Path.Combine(Folder,(liveRound?"live-clip-":"all-")+t.ToString("D3")+".png"));
                if(t<42)
                {
                    if(liveRound)Find.TickManager.DoSingleTick();
                    else
                    {
                        At(Now+1);
                        foreach(var u in squad)u.AuditRun();
                    }
                    return false;
                }
                tracking=false;
                Note($"SUMMARY size={squad.Length} live={liveRound} peak={peakBudget} drops={totalSkips} hits={windHits.Count} flashes={flashesMade} merged={flashesMerged}");
                Check(peakBudget>0 && totalSkips==0,"同步爆发连续 43 个游戏刻无绘制超限");
                Check(field.AuditFx(SkyFx.Rebuild)==0 && field.AuditFx(SkyFx.Split)==0 &&
                    field.AuditFx(SkyFx.WindEdge)==0,"同屏重建、分射、风刃全部消散");
                foreach(var u in squad.Where(x=>x.AuditWind!=null))
                {
                    var hits=windHits.Where(h=>h.owner==u.Pawn.thingIDNumber).ToArray();
                    Check(hits.Select(h=>h.tick).SequenceEqual(new[]{0,12,24}) && hits.Select(h=>h.target).Distinct().Count()==3 &&
                        hits.All(h=>h.stun>=75),u.Pawn.LabelShort+" 按顺序命中三名原射手，无重复结算");
                }
                Check(windHits.Count==squad.Length && flashesMade>0 && flashesMerged>0,"保留实际命中和首发粒子，合并重复闪光");
                StressPic((liveRound?"live-":"stress-")+squad.Length+"-rest");
                phase=6208;frame=0;return false;
            }
            if(phase==6208)
            {
                if(frame<9)return false;
                if(liveRound)
                {
                    var gate=field.gates.Single();
                    Check(cloudPeak==0,"同步释放后 43 刻内未提前触发金云");
                    cloudStart=gate.nextCrush;
                    Find.CameraDriver.SetRootPosAndSize(gate.center.ToVector3Shifted()+Vector3.forward*1.4f,10);
                    phase=6230;frame=0;return false;
                }
                var casters=squad.Where(u=>u.CanCommand).ToArray();
                var recipients=squad.Where(u=>u.AuditStars!=null).Take(hot?4:2).ToArray();
                var gun=map.mapPawns.AllPawnsSpawned.First(x=>shootersUnderTest.Contains(x.thingIDNumber));
                foreach(var u in recipients){u.AuditShield(190);Receive(u,gun);}
                Check(recipients.All(u=>!u.AuditWard.lit),"低盾目标同时耗灯");
                for(int n=1;n<=2;n++)
                {
                    At(stressStart+240*n);
                    foreach(var a in casters)a.CommandTick(Now,field);
                    int count=recipients.Count(u=>u.AuditWard.lit);
                    Check(count==n*casters.Length,$"{casters.Length} 台辅助，第 {4*n} 秒补回 {count} 盏灯");
                }
                phase=hot?6210:6209;frame=0;return false;
            }
            if(phase==6230)
            {
                if(frame<32)return false;
                int dt=Now-cloudStart;
                if(dt>=-40 && dt<=160 && dt%2==0)
                    ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"cloudLive-"+((dt+40)/2).ToString("D3")+".png"));
                if(dt<=160)
                {
                    totalSkips+=frameSkips;
                    peakBudget=Math.Max(peakBudget,frameBudget);
                    Find.TickManager.DoSingleTick();
                    return false;
                }
                var gate=field.gates.Single();
                CheckCloudSpread(cloudStart,1,5,15);
                CheckCloudSpread(cloudStart+120,1,5,15);
                Check(gate.lastCrush==cloudStart+120 && cloudHits==2 && cloudPeak==1 && cloudCount==0 &&
                    cloudWidth==5 && cloudHeight==15 && totalSkips==0 && gate.members.Count==4,
                    $"12 台实战纵阵连续两次镇压，间隔 120 刻，每次仅 1 层 5×15 金云，峰值 {peakBudget}/200，无跳绘且按时消散");
                At(Now+1000);
                foreach(var u in field.units.ToArray())
                    if(u.Pawn.kindDef==YJZDefOf.YJZ_Shenji_Tianjiang)u.Pawn.Destroy();
                foreach(var p in map.mapPawns.AllPawnsSpawned.Where(p=>p.Faction==Faction.OfMechanoids &&
                    p.Position.InHorDistOf(map.Center,30)).ToArray())p.Destroy();
                field.TickGates(Now);
                Pawn Scyther(int x,int z)
                {
                    var p=PawnGenerator.GeneratePawn(PawnKindDef.Named("Mech_Scyther"),Faction.OfMechanoids);
                    GenSpawn.Spawn(p,Cell(x,z),map);
                    return p;
                }
                foreach(int x in new[]{-4,0,2})BladeHit(General("Windstep",x,-14),Scyther(x,-13));
                cloudEdge=Scyther(7,-11);
                Scyther(-7,-14);Scyther(4,-15);
                var next=field.gates.Single();
                cloudStart=next.nextCrush;
                Check(next.center==Cell(0,-13) && next.axis.x==1,"三台踏云御阵构成横阵");
                for(int i=0;i<76;i++){At(Now+1);field.TickGates(Now);}
                Move(cloudEdge,Cell(7,-11));cloudEdge.stances.stunner.StopStun();
                StressFocus(0,-12,6);
                phase=6231;frame=0;return false;
            }
            if(phase==6231)
            {
                if(frame<45)return false;
                var gate=field.gates.Single();
                int dt=Now-cloudStart;
                if(dt>=-40 && dt<=160)
                    ScreenCapture.CaptureScreenshot(Path.Combine(Folder,"cloudWide-"+((dt+40)/2).ToString("D3")+".png"));
                if(dt==0)
                    Check(gate.lastCrush==Now && gate.cloudAt==Now && cloudEdge.Position==Cell(5,-13) &&
                        cloudEdge.stances.stunner.StunTicksLeft==36 &&
                        Enumerable.Range(0,75).All(k=>CloudAt(gate,k/5-7,k%5-2)),
                        "横阵 75 格全部覆盖，边缘目标在落地当刻被牵引 2 格并眩晕 36 刻");
                if(dt==108)
                {
                    Check(gate.cloudAt==cloudStart+120 && CloudAt(gate,7,0),"第二轮金云下落时右端仍畅通");
                    for(int dz=-2;dz<=2;dz++)GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.WoodLog),Cell(4,-13+dz),map);
                    Move(cloudEdge,Cell(7,-11));cloudEdge.stances.stunner.StopStun();
                }
                if(dt==120)
                    Check(gate.lastCrush==Now && !CloudAt(gate,7,2) && !CloudAt(gate,4,0) &&
                        CloudAt(gate,3,0) && CloudAt(gate,-7,-2) && cloudEdge.Position==Cell(7,-11) && !cloudEdge.stances.stunner.Stunned,
                        "下落中增设墙体，落地时更新遮挡，墙面与墙后没有金云，敌人不受镇压");
                if(dt<=160){At(Now+2);field.TickGates(Now);return false;}
                CheckCloudSpread(cloudStart,2,15,5);
                CheckCloudSpread(cloudStart+120,2,15,5);
                Check(cloudPeak==1 && cloudHits==4 && cloudWidth==15 && cloudHeight==5 &&
                    cloudCount==0 && cloudDrawTick<cloudStart+150 && cloudAge>0,
                    "横阵两次镇压各出现一层 15×5 金云，均在半秒内消散");
                At(gate.end-12);field.TickGates(Now);
                phase=6232;frame=0;return false;
            }
            if(phase==6232)
            {
                if(frame<6)return false;
                Check(cloudCount==0 && cloudHits==4,"关门与下次镇压同刻，不预演不存在的镇压");
                Find.ScreenshotModeHandler.Active=false;
                return true;
            }
            throw new Exception("Unknown stress phase "+phase);
        }
        static void StartSquad()
        {
            int z0=hot?-4:12;
            int groups=hot?2:1;
            var list=new List<CompYunjianziShenji>();
            for(int i=0;i<groups;i++)
            {
                int z=z0+6*i;
                list.Add(General("CloudCommandChip",-8,z));
                for(int j=0;j<2;j++)list.Add(General("Windstep",0,z-2+3*j));
                for(int j=0;j<3;j++)list.Add(General("Starseer",-5,z-2+2*j));
            }
            squad=list.ToArray();
            var field=map.GetComponent<JiuxiaoField>();
            foreach(var u in squad){u.contactUntil=Now+1000;u.AuditShield(u.ShieldMax);}
            foreach(var u in squad.Where(x=>x.CanCommand))u.CommandTick(Now,field);
            windHits.Clear();shootersUnderTest.Clear();
            flashesMade=flashesMerged=peakBudget=totalSkips=0;
            tracking=true;
            for(int i=0;i<groups;i++)
            {
                int z=z0+6*i;
                var shooters=new[]{ChipFoe(5,z-2),ChipFoe(7,z-1),ChipFoe(6,z+2)};
                foreach(var p in shooters)shootersUnderTest.Add(p.thingIDNumber);
                for(int j=0;j<2;j++)
                {
                    var u=squad[6*i+1+j];var target=ChipFoe(1,z-2+3*j);
                    BladeHit(u,target);
                    foreach(var p in shooters)Receive(u,p);
                    BladeHit(u,target);
                }
                for(int j=0;j<3;j++)BladeHit(squad[6*i+3+j],shooters[j],3);
            }
            stressStart=Now+1;
            if(liveRound)Find.TickManager.DoSingleTick();
            else
            {
                At(stressStart);
                foreach(var u in squad)u.AuditRun();
            }
            // Keep the pilots outside push range so the ordinary target order
            // remains testable. Trigger both rebuilds on the same simulation tick.
            foreach(var commander in squad.Where(u=>u.CanCommand))
            {
                var emp=new DamageInfo(DamageDefOf.EMP,25f,0,-1,map.mapPawns.AllPawnsSpawned.First(x=>shootersUnderTest.Contains(x.thingIDNumber)));
                commander.PostPreApplyDamage(ref emp,out _);
            }
            Check(field.AuditFx(SkyFx.Rebuild)==groups && squad.Where(u=>u.CanCommand).All(u=>u.ShieldEnergy==u.ShieldMax),
                $"与风刃和镜光同刻触发 {groups} 次屏障重建，护盾全满");
            Note($"TEAM wind={squad.Count(u=>u.AuditWind!=null)} stars={squad.Count(u=>u.AuditStars!=null)} support={squad.Count(u=>u.CanCommand)} lit={squad.Count(u=>u.AuditWard?.lit==true)} windEdges={field.AuditFx(SkyFx.WindEdge)} splits={field.AuditFx(SkyFx.Split)}");
            Check(squad.Count(x=>x.AuditWind!=null)==2*groups && squad.Count(x=>x.AuditStars!=null)==3*groups &&
                squad.Count(x=>x.CanCommand)==groups && squad.All(x=>x.AuditWard.lit) &&
                field.AuditFx(SkyFx.WindEdge)==squad.Length && field.AuditFx(SkyFx.Split)==squad.Length,
                $"{squad.Length} 台齐放，{2*groups} 近战、{3*groups} 远程、{groups} 辅助，全员点灯，镜光与风刃各 {squad.Length} 道");
            StressFocus(0,hot?-1:z0,hot?8:6);
        }
    }
}
