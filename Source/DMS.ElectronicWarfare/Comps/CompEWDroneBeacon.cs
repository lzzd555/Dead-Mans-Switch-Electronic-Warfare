using System.Collections.Generic;
using System.Linq;
using DMS.ElectronicWarfare.Flight;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>
/// 无人机光环的敌我资格模式（由 def 的 isBuff / isDecoy 推导，见 CompEWDroneBeacon.TargetMode）：
/// 增益（火控）天生只认友方应答机；诱饵（2026-12-08 用户定稿）天生只认敌方；
/// 其余减益（频谱阻塞 / 伺服锁死 / 电子惊惧脉冲）随「协同式识别」研究演进——先无差别，后仅敌方。
/// 无论何种模式，有机目标一律由「脑机科技」把守。
/// </summary>
public enum EWBeaconTargetMode
{
    /// <summary>天生只认施放者阵营的友军（增益数据链以友方应答机为钥，如火控协同）。</summary>
    FriendliesOnly,

    /// <summary>天生只认敌对目标，不依赖协同式识别（如诱饵嘲讽）。</summary>
    HostilesOnly,

    /// <summary>随协同式识别演进：研究前无差别，研究后仅敌方（频谱阻塞 / 伺服锁死 / 惊惧脉冲）。</summary>
    EvolvesWithIFF,
}

/// <summary>
/// 悬浮无人机信标配置：光环半径、存续时间、转移距离/冷却、作用 Hediff 与增益/减益倾向；
/// 亦支持到达即引爆的脉冲型无人机（电子惊惧）与吸引周围火力的诱饵型无人机。
/// </summary>
public class CompProperties_EWDroneBeacon : CompProperties
{
    public float radius = 12f;
    public int lifespanTicks = 2700;
    public int scanIntervalTicks = 60;
    public float relocateRange = 25f;
    public int relocateCooldownTicks = 600;
    public HediffDef effectDef;
    public bool isBuff;
    public bool detonateOnArrival;
    public DamageDef pulseDamageDef;
    public int fearDurationTicks = 600;
    public bool isDecoy;
    public bool allowRangedDamage;

    public CompProperties_EWDroneBeacon()
    {
        compClass = typeof(CompEWDroneBeacon);
    }
}

/// <summary>
/// 存续倒计时进度条材质与转移指令图标（在主线程创建，避免后台加载线程触发 Unity 线程断言）。
/// </summary>
[StaticConstructorOnStartup]
public static class EWBeaconBarMaterials
{
    public static readonly Material FilledBuff = SolidColorMaterials.SimpleSolidColorMaterial(new Color(0.35f, 0.9f, 0.45f, 0.8f));
    public static readonly Material FilledDebuff = SolidColorMaterials.SimpleSolidColorMaterial(new Color(0.95f, 0.35f, 0.3f, 0.8f));
    public static readonly Material Unfilled = SolidColorMaterials.SimpleSolidColorMaterial(new Color(0.1f, 0.1f, 0.1f, 0.65f));
    public static readonly Texture2D RelocateIcon = ContentFinder<Texture2D>.Get("UI/Ability/Deploy_EWDrone");
}

/// <summary>
/// 悬浮无人机信标：存续期满自动报废；周期性扫描光环范围内的单位并施加/撤除光环 Hediff。
/// 作用对象按资格模式三分（见 EWBeaconTargetMode）：
///   增益（FriendliesOnly）——只认友方单位随身携带的协同应答机：仅作用于施放者阵营的友军，
///              绝不增益敌人，也不随 IFF 变为无差别；
///   诱饵（HostilesOnly，2026-12-08 用户定稿）——出厂即只牵引敌对单位，敌我判定不依赖
///              协同式识别（腰带随该科技解锁，叙事上即「已搭载识别系统」）；
///   其余减益（EvolvesWithIFF）——初始无差别作用于范围内所有单位（机械体），
///              DMS_EW_CooperativeIFF 后仅限敌对目标；
///   机械体门槛对所有模式一视同仁——DMS_EW_BioSignal 完成前都只作用于机械体，
///   完成后扩展至有机单位（增益至有机友军、减益与诱饵至有机敌军）。
/// 同类光环不叠加（同 Def 的 Hediff 仅持有一份），异类光环可并存（不同 Def）。
/// 同类光环不叠加（同 Def 的 Hediff 仅持有一份），异类光环可并存（不同 Def）。
/// </summary>
public class CompEWDroneBeacon : ThingComp
{
    // 当前存活的信标登记表（跨地图），供 Hediff 侧判断"是否仍在任一同类信标覆盖内"。
    private static readonly Dictionary<ThingDef, List<CompEWDroneBeacon>> ActiveByDef = new();

    // 当前存活的诱饵无人机登记表，供 AttackTargetFinder 补丁快速检索。
    public static readonly List<EWDecoyBeacon> ActiveDecoys = new();

    public CompProperties_EWDroneBeacon Props => (CompProperties_EWDroneBeacon)props;

    private Faction casterFaction;
    private int ageTicks;
    private int relocateCooldownRemaining;

    /// <summary>由释放动词写入投放者阵营（Thing.Faction 1.7 只读，故存于本 comp）。</summary>
    public void SetCasterFaction(Faction faction) => casterFaction = faction;

    /// <summary>由转移飞行器在降落生成前还原已消耗存续时间与剩余转移冷却。</summary>
    public void RestoreRelocatedState(int restoredAgeTicks, int restoredCooldownTicks)
    {
        ageTicks = Mathf.Max(0, restoredAgeTicks);
        relocateCooldownRemaining = Mathf.Max(0, restoredCooldownTicks);
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_References.Look(ref casterFaction, "casterFaction");
        Scribe_Values.Look(ref ageTicks, "ageTicks");
        Scribe_Values.Look(ref relocateCooldownRemaining, "relocateCooldownRemaining", 0);
    }

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        Register();
        ScanAndApply(logSummary: !respawningAfterLoad);
    }

    public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
    {
        base.PostDeSpawn(map, mode);
        Unregister();
    }

    public override void PostDestroy(DestroyMode mode, Map previousMap)
    {
        base.PostDestroy(mode, previousMap);
        Unregister();
    }

    public override void PostDrawExtraSelectionOverlays()
    {
        GenDraw.DrawRadiusRing(parent.Position, Props.radius);
    }

    public override void PostDraw()
    {
        base.PostDraw();

        // Y 提高绘制层级，负 Z 将进度条移到机身下方。
        var request = default(GenDraw.FillableBarRequest);
        request.center = parent.DrawPos + new Vector3(0f, 0.95f, -0.3f);
        request.size = new Vector2(0.85f, 0.12f);
        request.fillPercent = 1f - (float)ageTicks / Props.lifespanTicks;
        request.filledMat = Props.isBuff ? EWBeaconBarMaterials.FilledBuff : EWBeaconBarMaterials.FilledDebuff;
        request.unfilledMat = EWBeaconBarMaterials.Unfilled;
        GenDraw.DrawFillableBar(request);
    }

    public override string CompInspectStringExtra()
    {
        // 选中信标时在检查面板显示精确剩余秒数（60 ticks = 1 秒，向上取整避免开局显示 44）。
        int secondsLeft = Mathf.CeilToInt((Props.lifespanTicks - ageTicks) / 60f);
        return "DMS.EW.BeaconTimeLeft".Translate(secondsLeft, Props.lifespanTicks / 60);
    }

    public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
    {
        if (Props.allowRangedDamage)
        {
            absorbed = false;
            return;
        }
        // Melee metadata also covers a gun's melee strike without allowing its bullets.
        var melee = dinfo.Category == DamageInfo.SourceCategory.ThingOrUnknown &&
            (dinfo.Tool != null || dinfo.WeaponBodyPartGroup != null || dinfo.WeaponLinkedHediff != null ||
             (!dinfo.Def.isRanged && dinfo.Instigator is Pawn && dinfo.Weapon?.IsMeleeWeapon == true));
        absorbed = !dinfo.Def.isExplosive && !melee;
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        if (!parent.Spawned || casterFaction != Faction.OfPlayer)
        {
            yield break;
        }

        var command = new Command_Action
        {
            defaultLabel = "DMS.EW.RelocateDroneLabel".Translate(),
            defaultDesc = "DMS.EW.RelocateDroneDesc".Translate(
                Props.relocateRange.ToString("0.#"),
                Props.relocateCooldownTicks / 60
            ),
            icon = EWBeaconBarMaterials.RelocateIcon,
            action = BeginRelocateTargeting,
        };

        if (relocateCooldownRemaining > 0)
        {
            int cdSeconds = Mathf.CeilToInt(relocateCooldownRemaining / 60f);
            command.Disable("DMS.EW.RelocateOnCooldown".Translate(cdSeconds));
        }

        yield return command;
    }

    private void BeginRelocateTargeting()
    {
        if (!parent.Spawned || parent.Destroyed || relocateCooldownRemaining > 0)
        {
            return;
        }

        Find.Targeter.BeginTargeting(
            targetParams: TargetingParameters.ForCell(),
            action: target => RelocateTo(target.Cell),
            highlightAction: target =>
            {
                if (!parent.Spawned || parent.Map == null)
                {
                    return;
                }
                GenDraw.DrawRadiusRing(parent.Position, Props.relocateRange);
                if (IsValidRelocateCell(target.Cell))
                {
                    GenDraw.DrawRadiusRing(target.Cell, Props.radius);
                }
            },
            targetValidator: target =>
            {
                if (!target.IsValid)
                {
                    return false;
                }
                if (IsValidRelocateCell(target.Cell))
                {
                    return true;
                }
                if (parent.Spawned
                    && parent.Map != null
                    && target.Cell.InBounds(parent.Map)
                    && target.Cell != parent.Position
                    && target.Cell.InHorDistOf(parent.Position, Props.relocateRange)
                    && !IsValidTargetingCell(parent.Map, target.Cell))
                {
                    Messages.Message(
                        "DMS.EW.DroneCellImpassable".Translate(),
                        new TargetInfo(target.Cell, parent.Map),
                        MessageTypeDefOf.RejectInput,
                        historical: false);
                }
                return false;
            },
            caster: null,
            actionWhenFinished: null,
            mouseAttachment: EWBeaconBarMaterials.RelocateIcon,
            onGuiAction: target =>
            {
                if (parent.Spawned
                    && parent.Map != null
                    && target.IsValid
                    && target.Cell.InBounds(parent.Map)
                    && target.Cell != parent.Position
                    && target.Cell.InHorDistOf(parent.Position, Props.relocateRange)
                    && !IsValidTargetingCell(parent.Map, target.Cell))
                {
                    Widgets.MouseAttachedLabel("DMS.EW.DroneCellImpassable".Translate());
                }
            }
        );
    }

    /// <summary>某格是否为可部署无人机的可通过地形（排除不可通过地形与墙体/山岩等阻挡物，保留栅栏/掩体）。</summary>
    public static bool IsPassableCell(Map map, IntVec3 cell)
    {
        return map != null
            && cell.IsValid
            && cell.InBounds(map)
            && cell.WalkableByNormal(map);
    }

    /// <summary>
    /// 方案 A 瞄准校验：迷雾格允许选为目标（避免光标扫雷泄漏山体/房间布局），
    /// 已揭开区域内则直接拦截不可通过地形。真实可通过性在落地时复核。
    /// </summary>
    public static bool IsValidTargetingCell(Map map, IntVec3 cell)
    {
        if (map == null || !cell.IsValid || !cell.InBounds(map))
        {
            return false;
        }
        // Option A: allow targeting fogged cells so cursor hover cannot act as free radar;
        // actual passability is enforced in EWDroneFlyer.Arrive().
        if (cell.Fogged(map))
        {
            return true;
        }
        return IsPassableCell(map, cell);
    }

    /// <summary>
    /// 在落点不可通过时，按欧氏距离由近到远搜索附近最近且已揭开迷雾的可通过格；
    /// 跳过迷雾格，确保落点在实心山体时不会跳进山内密室或揭开迷雾。
    /// </summary>
    public static bool TryFindNearestValidLandingCell(Map map, IntVec3 target, IntVec3 origin, out IntVec3 result)
    {
        result = IntVec3.Invalid;
        if (map == null || !target.IsValid || !target.InBounds(map))
        {
            return false;
        }

        float desiredRadius = origin.IsValid && origin.InBounds(map)
            ? target.DistanceTo(origin) + 2f
            : 15f;
        float searchRadius = Mathf.Clamp(desiredRadius, 15f, GenRadial.MaxRadialPatternRadius - 1f);

        foreach (var candidate in GenRadial.RadialCellsAround(target, searchRadius, useCenter: false))
        {
            if (!candidate.InBounds(map) || candidate.Fogged(map))
            {
                continue;
            }
            if (IsPassableCell(map, candidate))
            {
                result = candidate;
                return true;
            }
        }

        if (origin.IsValid && origin.InBounds(map) && !origin.Fogged(map) && IsPassableCell(map, origin))
        {
            result = origin;
            return true;
        }

        return false;
    }

    private bool IsValidRelocateCell(IntVec3 cell)
    {
        return parent.Spawned
            && parent.Map != null
            && cell.IsValid
            && cell.InBounds(parent.Map)
            && cell != parent.Position
            && cell.InHorDistOf(parent.Position, Props.relocateRange)
            && IsValidTargetingCell(parent.Map, cell);
    }

    private void RelocateTo(IntVec3 cell)
    {
        if (relocateCooldownRemaining > 0 || !IsValidRelocateCell(cell))
        {
            return;
        }

        var map = parent.Map;
        var origin = parent.Position;
        var droneDef = parent.def;
        var faction = casterFaction;
        int currentAge = ageTicks;
        int maxLifespan = Props.lifespanTicks;
        int currentHp = parent.HitPoints;
        int cooldown = Props.relocateCooldownTicks;

        var flyer = ThingMaker.MakeThing(ThingDef.Named("DMS_EW_DroneInFlight")) as EWDroneFlyer;
        if (flyer == null)
        {
            return;
        }

        parent.Destroy(DestroyMode.Vanish);
        GenSpawn.Spawn(flyer, origin, map);
        flyer.LaunchRelocate(droneDef, faction, cell, currentAge, maxLifespan, currentHp, cooldown);
        ElectronicWarfareMod.Log($"relocating {droneDef.defName}: {origin} -> {cell} (age={currentAge}/{maxLifespan})");
    }

    public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
    {
        // The standard drafted attack menu skips neutral items.
        if (!selPawn.Drafted)
        {
            yield break;
        }

        var attack = FloatMenuUtility.GetMeleeAttackAction(selPawn, parent, out _);
        if (attack != null)
        {
            yield return new FloatMenuOption("MeleeAttack".Translate(parent.Label, parent), attack);
        }
    }

    private void Register()
    {
        if (!ActiveByDef.TryGetValue(parent.def, out var list))
        {
            list = new List<CompEWDroneBeacon>();
            ActiveByDef[parent.def] = list;
        }
        if (!list.Contains(this))
        {
            list.Add(this);
        }
        if (Props.isDecoy && parent is EWDecoyBeacon decoy && !ActiveDecoys.Contains(decoy))
        {
            ActiveDecoys.Add(decoy);
        }
    }

    private void Unregister()
    {
        if (ActiveByDef.TryGetValue(parent.def, out var list))
        {
            list.Remove(this);
        }
        if (parent is EWDecoyBeacon decoy)
        {
            ActiveDecoys.Remove(decoy);
        }
    }

    /// <summary>某单位当前是否被任意存活的同类信标覆盖（用于光环 Hediff 的自清理）。</summary>
    public static bool IsCoveredBy(ThingDef beaconDef, Pawn pawn)
    {
        return ActiveByDef.TryGetValue(beaconDef, out var list)
            && list.Any(c => c.parent.Map == pawn.Map
                          && c.parent.Map != null
                          && c.parent.Position.InHorDistOf(pawn.Position, c.Props.radius));
    }

    private static bool ResearchDone(string defName)
    {
        return (DefDatabase<ResearchProjectDef>.GetNamedSilentFail(defName)?.IsFinished).GetValueOrDefault();
    }

    public override void CompTick()
    {
        base.CompTick();

        ageTicks++;
        if (relocateCooldownRemaining > 0)
        {
            relocateCooldownRemaining--;
        }
        if (ageTicks >= Props.lifespanTicks)
        {
            parent.Destroy(DestroyMode.Vanish);
            return;
        }

        if (parent.IsHashIntervalTick(Props.scanIntervalTicks))
        {
            ScanAndApply();
        }
    }

    private void ScanAndApply(bool logSummary = false)
    {
        var map = parent.Map;
        if (map == null)
        {
            return;
        }

        if (Props.isDecoy)
        {
            TauntNearbyPawns(map, logSummary);
            return;
        }

        if (Props.effectDef == null)
        {
            return;
        }

        int inRange = 0;
        int eligible = 0;
        int applied = 0;
        foreach (var pawn in map.mapPawns.AllPawnsSpawned)
        {
            if (pawn.health == null || !pawn.Position.InHorDistOf(parent.Position, Props.radius))
            {
                continue;
            }
            inRange++;

            var hediff = pawn.health.hediffSet.GetFirstHediffOfDef(Props.effectDef);
            if (IsEligible(pawn))
            {
                eligible++;
                if (hediff == null)
                {
                    pawn.health.AddHediff(Props.effectDef);
                    applied++;
                }
            }
            else if (hediff != null)
            {
                // 资格变化（如 IFF 研究完成后阵营不符）时即时撤除。
                pawn.health.RemoveHediff(hediff);
            }
        }

        if (logSummary)
        {
            ElectronicWarfareMod.Log(
                $"aura scan {parent.def.defName}: inRange={inRange}, eligible={eligible}, applied={applied}, buff={Props.isBuff}"
            );
        }
    }

    private void TauntNearbyPawns(Map map, bool logSummary)
    {
        if (parent is not EWDecoyBeacon decoy)
        {
            return;
        }

        int taunted = 0;
        var pawns = map.mapPawns.AllPawnsSpawned.ToList();
        foreach (var pawn in pawns)
        {
            if (!pawn.Spawned || pawn.Dead || pawn.Downed || pawn.InMentalState || pawn.Drafted)
            {
                continue;
            }
            if (!pawn.Position.InHorDistOf(parent.Position, Props.radius) || !IsEligible(pawn))
            {
                continue;
            }
            if (pawn.mindState == null)
            {
                continue;
            }

            bool alreadyTargeting = pawn.mindState.enemyTarget == decoy
                || pawn.CurJob?.targetA.Thing == decoy;
            if (alreadyTargeting)
            {
                continue;
            }

            var verb = pawn.CurrentEffectiveVerb;
            bool canShoot = verb != null && !verb.IsMeleeAttack && verb.CanHitTarget(decoy);
            bool canAttack = canShoot || pawn.CanReach(decoy, PathEndMode.Touch, Danger.Deadly);
            if (!canAttack)
            {
                continue;
            }

            pawn.mindState.enemyTarget = decoy;
            var curJobDef = pawn.CurJobDef;
            if (curJobDef == JobDefOf.AttackStatic
                || curJobDef == JobDefOf.AttackMelee
                || curJobDef == JobDefOf.Wait_Combat
                || curJobDef == JobDefOf.Goto)
            {
                pawn.jobs?.EndCurrentJob(JobCondition.InterruptForced, startNewJob: true);
            }
            taunted++;
        }

        if (logSummary)
        {
            ElectronicWarfareMod.Log($"decoy taunt {parent.def.defName}: radius={Props.radius}, taunted={taunted}");
        }
    }

    /// <summary>本信标的敌我资格模式：由 def 的 isBuff / isDecoy 推导（诱饵优先，增益次之，其余走研究演进）。</summary>
    public EWBeaconTargetMode TargetMode =>
        Props.isDecoy ? EWBeaconTargetMode.HostilesOnly
        : Props.isBuff ? EWBeaconTargetMode.FriendliesOnly
        : EWBeaconTargetMode.EvolvesWithIFF;

    public bool IsEligible(Pawn pawn)
    {
        return IsEligibleForBeacon(pawn, casterFaction ?? parent.Faction, TargetMode);
    }

    public static bool IsEligibleForBeacon(Pawn pawn, Faction faction, EWBeaconTargetMode mode)
    {
        if (pawn == null || pawn.Dead)
        {
            return false;
        }

        // 机械频段广播对所有模式一视同仁：「脑机科技」完成前只对机械体生效，
        // 完成后增益扩展至有机友军、减益与诱饵扩展至有机敌军。
        var isMech = pawn.RaceProps.IsMechanoid;
        if (!isMech && !ResearchDone("DMS_EW_BioSignal"))
        {
            return false;
        }

        switch (mode)
        {
            case EWBeaconTargetMode.FriendliesOnly:
                // 增益数据链以友方应答机为钥：只作用于施放者阵营的友军，绝不增益敌人，
                // 也不随 IFF 变为无差别（修复前增益与减益共用研究门槛，未研发 IFF 的
                // 无差别阶段里敌方机械体被增益）。阵营信息缺失时退回无差别（兜底）。
                return faction == null || pawn.Faction == faction;

            case EWBeaconTargetMode.HostilesOnly:
                // 2026-12-08 用户定稿：诱饵出厂即只拉敌方仇恨，敌我判定不依赖协同式识别；
                // 有机敌军门槛（BioSignal）已在上面统一把守。阵营缺失时宁可哑火不误伤。
                return faction != null && pawn.HostileTo(faction);

            default:
                // 随协同式识别演进：未研发 IFF 时减益无差别影响（机械体 / BioSignal 后的一切单位）。
                if (!ResearchDone("DMS_EW_CooperativeIFF"))
                {
                    return true;
                }
                if (faction == null)
                {
                    return true;
                }
                return pawn.HostileTo(faction);
        }
    }
}
