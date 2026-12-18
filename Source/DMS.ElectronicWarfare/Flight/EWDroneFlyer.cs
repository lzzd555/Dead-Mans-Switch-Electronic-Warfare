using System.Collections.Generic;
using System.Linq;
using DMS.ElectronicWarfare.Comps;
using DMS.ElectronicWarfare.HediffComps;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace DMS.ElectronicWarfare.Flight;

/// <summary>
/// 无人机发射飞行动画（瞬态视觉实体）：
/// 在施放者位置生成 → 升空段（ease-in 垂直拔高）→ 巡航段（smoothstep 高速直线）
/// → 到达后生成真正的悬浮无人机并自毁。绘制借用目标无人机 def 的贴图。
/// 继承 ThingWithComps 与已验证可渲染的信标保持同一管线；飞行途中存档可无损恢复。
/// </summary>
public class EWDroneFlyer : ThingWithComps
{
    /// <summary>升空段时长（ticks，60 = 1 秒）。</summary>
    public const int RiseTicks = 60;

    /// <summary>巡航速度（ticks/格）。</summary>
    public const float TicksPerCell = 2f;

    /// <summary>降落段时长（ticks）——到达落点后从巡航高度俯冲至悬浮高度，视角在目标处也有完整动画。</summary>
    public const int LandTicks = 15;

    /// <summary>降落终点相对所在格海拔的悬浮偏移。</summary>
    public const float LandHoverOffset = 0.4f;

    /// <summary>巡航高度（排序层）：Skyfaller 层，高于一切内容物。</summary>
    private static float FlightAltitude => AltitudeLayer.Skyfaller.AltitudeFor();

    /// <summary>
    /// 视觉高度（原版 Skyfaller 同款手法）：y 轴在本渲染器只做层叠排序、不产生明显屏幕高度，
    /// "飞在高空"= 向屏幕上方（北）做地面平面偏移约 2.6 格。
    /// </summary>
    public const float ScreenRiseCells = 2.6f;

    // 轨迹诊断：升空段关键帧各记一次实际绘制坐标（排查"升空段不上升"问题），每会话一组。
    private static readonly HashSet<int> diagAges = new();

    private ThingDef droneDef;
    private Faction casterFaction;
    private IntVec3 targetCell;
    private Vector3 launchPos;
    private int ageTicks;
    private int cruiseTicks = 30;
    private bool isRelocating;
    private int carriedAgeTicks;
    private int maxLifespanTicks = 2700;
    private int carriedHitPoints = -1;
    private int carriedCooldownTicks;
    private Sustainer cruiseSound;

    /// <summary>
    /// 绘制用目标无人机贴图，但必须以 CutoutFlying 着色器重建：
    /// 默认 Cutout 是贴地四边形着色器，y 位移视觉上被忽略（只见平飞不见爬升的根因；
    /// 原版高空飞行贴图如 DropPodIncoming 均用 shaderType CutoutFlying）。
    /// </summary>
    private Graphic flyingGraphic;
    private static Shader flyingShader;

    private static Shader FlyingShader =>
        flyingShader ??= DefDatabase<ShaderTypeDef>.GetNamed("CutoutFlying").Shader;

    private Graphic DroneGraphic
    {
        get
        {
            if (flyingGraphic == null && droneDef?.graphicData != null)
            {
                var gd = droneDef.graphicData;
                flyingGraphic = GraphicDatabase.Get<Graphic_Single>(
                    gd.texPath, FlyingShader, gd.drawSize, Color.white, Color.white, null);
            }
            return flyingGraphic ?? base.Graphic;
        }
    }

    /// <summary>由释放动词在生成后写入目标与投递参数。</summary>
    public void Launch(ThingDef drone, Faction faction, IntVec3 target)
    {
        droneDef = drone;
        casterFaction = faction;
        targetCell = target;
        // 起点从所在格直算——不能读 DrawPos（它被覆写为"由 launchPos 计算"，自引用会得到零向量）。
        launchPos = new Vector3(
            Position.x + 0.5f,
            AltitudeLayer.Item.AltitudeFor(),
            Position.z + 0.5f);
        cruiseTicks = Mathf.Max(4, Mathf.CeilToInt(Position.DistanceTo(target) * TicksPerCell));
        EWSoundDefOf.DMS_EW_DroneTakeoff.PlayOneShot(SoundInfo.InMap(new TargetInfo(Position, Map)));
    }

    /// <summary>由已部署信标触发位置转移：飞行途中照常扣除剩余存续时间与冷却，落地后还原状态。</summary>
    public void LaunchRelocate(
        ThingDef drone,
        Faction faction,
        IntVec3 target,
        int currentAgeTicks,
        int maxLifespan,
        int currentHitPoints,
        int cooldownTicks)
    {
        isRelocating = true;
        carriedAgeTicks = Mathf.Max(0, currentAgeTicks);
        maxLifespanTicks = maxLifespan;
        carriedHitPoints = currentHitPoints;
        carriedCooldownTicks = Mathf.Max(0, cooldownTicks);
        Launch(drone, faction, target);
    }

    public override Vector3 DrawPos
    {
        get
        {
            Vector3 target = targetCell.ToVector3Shifted();
            float airborne;   // 离地系数 0→1：驱动屏幕上移与排序层高，三段共用。
            Vector3 flatPos;

            if (ageTicks < RiseTicks)
            {
                // 升空段：原地 ease-in 起飞。
                float t = ageTicks / (float)RiseTicks;
                airborne = t * t;
                flatPos = launchPos;
            }
            else
            {
                // 巡航段：smoothstep 高速直线掠向目标格。
                float t2 = Mathf.Clamp01((ageTicks - RiseTicks) / (float)cruiseTicks);
                if (t2 < 1f)
                {
                    float s = t2 * t2 * (3f - 2f * t2);
                    airborne = 1f;
                    flatPos = new Vector3(
                        Mathf.Lerp(launchPos.x, target.x, s),
                        0f,
                        Mathf.Lerp(launchPos.z, target.z, s));
                }
                else
                {
                    // 降落段：ease-out 俯冲至落点悬浮高度，随后生成真无人机。
                    float t3 = Mathf.Clamp01((ageTicks - RiseTicks - cruiseTicks) / (float)LandTicks);
                    airborne = (1f - t3) * (1f - t3);
                    flatPos = target;
                }
            }

            float y = Mathf.Lerp(launchPos.y + LandHoverOffset, FlightAltitude, airborne);
            return new Vector3(flatPos.x, y, flatPos.z + ScreenRiseCells * airborne);
        }
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        // 1.7 绘制入口：DynamicDrawPhaseAt -> DrawAt(drawLoc=DrawPos)。借用目标无人机贴图直绘。
        if (ageTicks is 0 or 20 or 40 or 59 or 65 && diagAges.Add(ageTicks))
        {
            ElectronicWarfareMod.Log(
                $"flyer trace: age={ageTicks}, pos={drawLoc.ToString("F2")}, drone={droneDef?.defName}");
        }
        DroneGraphic.DrawWorker(drawLoc, Rot4.North, def, this, 0f);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Defs.Look(ref droneDef, "droneDef");
        Scribe_References.Look(ref casterFaction, "casterFaction");
        Scribe_Values.Look(ref targetCell, "targetCell");
        Scribe_Values.Look(ref launchPos, "launchPos");
        Scribe_Values.Look(ref ageTicks, "ageTicks", 0);
        Scribe_Values.Look(ref cruiseTicks, "cruiseTicks", 30);
        Scribe_Values.Look(ref isRelocating, "isRelocating", false);
        Scribe_Values.Look(ref carriedAgeTicks, "carriedAgeTicks", 0);
        Scribe_Values.Look(ref maxLifespanTicks, "maxLifespanTicks", 2700);
        Scribe_Values.Look(ref carriedHitPoints, "carriedHitPoints", -1);
        Scribe_Values.Look(ref carriedCooldownTicks, "carriedCooldownTicks", 0);
    }

    protected override void Tick()
    {
        base.Tick();
        ageTicks++;
        if (isRelocating)
        {
            carriedAgeTicks++;
            if (carriedCooldownTicks > 0)
            {
                carriedCooldownTicks--;
            }
            if (maxLifespanTicks > 0 && carriedAgeTicks >= maxLifespanTicks)
            {
                EndCruiseSound();
                Destroy(DestroyMode.Vanish);
                return;
            }
        }
        int descentStart = RiseTicks + cruiseTicks;
        if (ageTicks >= RiseTicks && ageTicks < descentStart)
        {
            if (cruiseSound == null || cruiseSound.Ended)
            {
                // A Thing-backed sound follows DrawPos, not the spawn cell.
                cruiseSound = EWSoundDefOf.DMS_EW_DroneCruise.TrySpawnSustainer(
                    SoundInfo.InMap(this, MaintenanceType.PerTick));
            }
            cruiseSound?.Maintain();
        }
        else if (ageTicks == descentStart)
        {
            EndCruiseSound();
            EWSoundDefOf.DMS_EW_DroneDescent.PlayOneShot(SoundInfo.InMap(new TargetInfo(targetCell, Map)));
        }
        if (ageTicks >= descentStart + LandTicks)
        {
            Arrive();
        }
    }

    public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
    {
        EndCruiseSound();
        base.DeSpawn(mode);
    }

    private void EndCruiseSound()
    {
        if (cruiseSound != null && !cruiseSound.Ended)
        {
            cruiseSound.End();
        }
        cruiseSound = null;
    }

    private void Arrive()
    {
        var map = Map;
        var droneThingDef = droneDef;
        var faction = casterFaction;
        var landing = targetCell;
        var origin = Position;
        Destroy(DestroyMode.Vanish);

        if (map == null || droneThingDef == null || !landing.InBounds(map))
        {
            return;
        }
        if (isRelocating && maxLifespanTicks > 0 && carriedAgeTicks >= maxLifespanTicks)
        {
            return;
        }

        // 方案 A：落点（含迷雾下的实心山体/深水等）若不可通过，不揭开迷雾，改为就近降落到附近最近的合法格。
        if (!CompEWDroneBeacon.IsPassableCell(map, landing))
        {
            if (!CompEWDroneBeacon.TryFindNearestValidLandingCell(map, landing, origin, out var fallbackCell))
            {
                if (faction == Faction.OfPlayer)
                {
                    Messages.Message(
                        "DMS.EW.DroneLandingBlocked".Translate(),
                        new TargetInfo(landing, map),
                        MessageTypeDefOf.RejectInput,
                        historical: false);
                }
                ElectronicWarfareMod.Log($"drone landing blocked (impassable) at {landing}; no valid fallback cell found");
                return;
            }

            landing = fallbackCell;
            if (faction == Faction.OfPlayer)
            {
                Messages.Message(
                    "DMS.EW.DroneLandingDiverted".Translate(),
                    new TargetInfo(landing, map),
                    MessageTypeDefOf.CautionInput,
                    historical: false);
            }
            ElectronicWarfareMod.Log($"drone landing blocked (impassable) at {targetCell}; diverted to nearest valid cell {landing}");
        }
        else
        {
            RevealFogIfNeeded(map, landing, faction);
        }

        var beaconProps = droneThingDef.GetCompProperties<CompProperties_EWDroneBeacon>();
        if (beaconProps != null && beaconProps.detonateOnArrival)
        {
            DetonateElectroFearPulse(map, landing, faction, beaconProps);
            return;
        }

        SpawnBeaconAt(map, droneThingDef, faction, landing);
        ElectronicWarfareMod.Log($"drone arrived at {landing}");
    }

    private void SpawnBeaconAt(Map map, ThingDef droneThingDef, Faction faction, IntVec3 cell)
    {
        var drone = ThingMaker.MakeThing(droneThingDef) as ThingWithComps;
        if (drone == null)
        {
            return;
        }
        var beacon = drone.GetComp<CompEWDroneBeacon>();
        beacon?.SetCasterFaction(faction);
        if (isRelocating)
        {
            beacon?.RestoreRelocatedState(carriedAgeTicks, carriedCooldownTicks);
            if (carriedHitPoints > 0)
            {
                drone.HitPoints = Mathf.Clamp(carriedHitPoints, 1, drone.MaxHitPoints);
            }
        }
        GenSpawn.Spawn(drone, cell, map);
    }

    private static void RevealFogIfNeeded(Map map, IntVec3 cell, Faction faction)
    {
        if (faction != Faction.OfPlayer || map.fogGrid == null || !cell.Fogged(map))
        {
            return;
        }

        var edifice = cell.GetEdifice(map);
        if (edifice != null && edifice.def.MakeFog)
        {
            // Walkable fog-making edifice (e.g. a fogged door): FloodUnfog would stop on cell 0.
            map.fogGrid.FloodUnfogAdjacent(cell, sendLetters: false);
        }
        else
        {
            FloodFillerFog.FloodUnfog(cell, map);
        }
    }

    private static void DetonateElectroFearPulse(
        Map map,
        IntVec3 center,
        Faction casterFaction,
        CompProperties_EWDroneBeacon beaconProps)
    {
        var pulseDamage = beaconProps.pulseDamageDef
            ?? DefDatabase<DamageDef>.GetNamedSilentFail("DMS_EW_ElectroFearPulse")
            ?? DamageDefOf.EMP;

        GenExplosion.DoExplosion(
            center: center,
            map: map,
            radius: beaconProps.radius,
            damType: pulseDamage,
            instigator: null,
            damAmount: 0,
            doVisualEffects: true,
            doSoundEffects: true);

        int affected = 0;
        if (beaconProps.effectDef != null)
        {
            var pawns = map.mapPawns.AllPawnsSpawned.ToList();
            foreach (var pawn in pawns)
            {
                if (!pawn.Spawned || pawn.Dead || pawn.Downed || pawn.health == null)
                {
                    continue;
                }
                if (!pawn.Position.InHorDistOf(center, beaconProps.radius))
                {
                    continue;
                }
                if (!CompEWDroneBeacon.IsEligibleForBeacon(pawn, casterFaction, EWBeaconTargetMode.EvolvesWithIFF))
                {
                    continue;
                }

                var hediff = pawn.health.hediffSet.GetFirstHediffOfDef(beaconProps.effectDef)
                    ?? pawn.health.AddHediff(beaconProps.effectDef);
                if (hediff == null)
                {
                    continue;
                }

                var disappears = hediff.TryGetComp<HediffComp_Disappears>();
                if (disappears != null && beaconProps.fearDurationTicks > 0)
                {
                    disappears.ticksToDisappear = beaconProps.fearDurationTicks;
                }
                hediff.TryGetComp<HediffComp_EWElectroFear>()?.TriggerFear(pawn);
                affected++;
            }
        }

        ElectronicWarfareMod.Log($"electro-fear pulse at {center}: radius={beaconProps.radius}, affected={affected}");
    }

    public override string ToString()
    {
        return $"{def?.defName}->{targetCell} @{ageTicks}/{RiseTicks + cruiseTicks}";
    }
}
