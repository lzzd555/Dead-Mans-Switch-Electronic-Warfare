using System.Collections.Generic;
using DMS.ElectronicWarfare.Gizmos;
using DMS.ElectronicWarfare.Rendering;
using Fortified;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>
/// 独立作战单元标记：MG-KM "Ghost" 搭载高阶湿件神经计算机（设计文档 §3.3），
/// 玩家幽灵始终觉醒，可接受监管，同时保留独立行动能力。
/// </summary>
public class CompProperties_EWIndependentAgent : CompProperties
{
    /// <summary>
    /// 可自行组建远行队。Fortified.HumanlikeMech 本就实现 ICaravanOwner，框架里远行队相关的放行
    /// （成队校验、物品可达性、搬运职责、走出地图边缘直接建队或加入、重编、仅带机械体定居）
    /// 全部挂在 CanCaravan 上；由 Patch_IndependentAgentCanFormCaravan 按本配置打开。
    /// </summary>
    public bool canFormCaravan;

    /// <summary>
    /// 可作为穿梭机驾驶员。原版只认「自由殖民者」（人类），由 Patch_IndependentAgentShuttlePilot 补认。
    /// 「进入穿梭机」/「发射逆重飞船」等建筑自带的右键选项自 2026-12-03 起走原版 FromThing
    /// （Patch_FloatMenu_SelectedPawnValid 的总闸对独立作战单元放行，原先的载具转发提供器已删——
    /// 它只会原样转发同样的选项，造成右键菜单双份）。
    /// </summary>
    public bool canPilotShuttle;

    /// <summary>
    /// 乘穿梭机 / 运输舱前往敌方据点、进攻定居点、前往轨道时，算作机上「可作战的殖民者」。
    /// 原版的这三类到达选项都先过 TransportersArrivalActionUtility.AnyNonDownedColonist，只认 IsColonist；
    /// 机上只有这类单位时选项会全部消失，由 Patch_IndependentAgentTransportArrival 补认。
    /// </summary>
    public bool canAssaultByTransporter;

    /// <summary>
    /// 可登上 Vehicle Framework 载具：右键「登上」选项自 2026-12-03 起走原版 FromThing（总闸放行，
    /// 原先的登乘转发提供器已删），岗位资格由 Patch_VehiclesRoleHandler 放行
    /// （CanOperateRole 排除 IsColonyMech）。软依赖，未装 VF 时无副作用。
    /// </summary>
    public bool canBoardVehicles;

    public CompProperties_EWIndependentAgent()
    {
        compClass = typeof(CompEWIndependentAgent);
    }
}

/// <summary>
/// 玩家幽灵的觉醒人格与监管关系相互独立。直接同步标志，
/// 避免 Fortified.Wake() 改名、发信或误删与下属的关系。
/// </summary>
public class CompEWIndependentAgent : ThingComp
{
    public CompProperties_EWIndependentAgent Props => (CompProperties_EWIndependentAgent)props;

    private MechWorkModeDef selfWorkMode;
    private bool ghostHairInitialized;
    private FloatRange rechargeThresholds = MechanitorControlGroup.DefaultMechRechargeThresholds;

    /// <summary>无监管（独立）状态下的自身工作模式，默认 Work；持久化在存档中。</summary>
    public MechWorkModeDef SelfWorkMode
    {
        get => selfWorkMode ?? MechWorkModeDefOf.Work;
        set
        {
            if (value == null || value == SelfWorkMode)
            {
                return;
            }
            selfWorkMode = value;
            if (parent is Pawn pawn)
            {
                if (value != MechWorkModeDefOf.Recharge && pawn.CurJobDef == JobDefOf.MechCharge && RestUtility.IsCharging(pawn))
                {
                    pawn.jobs?.EndCurrentJob(JobCondition.InterruptForced);
                }
                if (value != MechWorkModeDefOf.SelfShutdown && pawn.CurJobDef == JobDefOf.SelfShutdown)
                {
                    pawn.jobs?.EndCurrentJob(JobCondition.InterruptForced);
                }
                pawn.GetComp<CompCanBeDormant>()?.WakeUp();
                pawn.jobs?.CheckForJobOverride();
            }
        }
    }

    /// <summary>无监管（独立）状态下的自动充电阈值（默认 5% ~ 100%）。</summary>
    public FloatRange RechargeThresholds
    {
        get => rechargeThresholds;
        set
        {
            var min = Mathf.Clamp01(value.min);
            var max = Mathf.Clamp(value.max, min, 1f);
            rechargeThresholds = new FloatRange(min, max);
        }
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Defs.Look(ref selfWorkMode, "ewSelfWorkMode");
        Scribe_Values.Look(ref ghostHairInitialized, "ewGhostHairInitialized");
        Scribe_Values.Look(ref rechargeThresholds, "ewRechargeThresholds", MechanitorControlGroup.DefaultMechRechargeThresholds);
        // 包括读档时仍在远行队或容器内、没有走 SpawnSetup 的旧幽灵。
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            InitializeGhostHair();
            SyncAwakening();
        }
    }

    // Bald and Lady were both aliases for the baked-in purple Ghost style.
    // Migrate only once so deliberately choosing Lady or white dye survives saves.
    private void InitializeGhostHair()
    {
        if (ghostHairInitialized || parent is not Pawn pawn || pawn.story == null || !EWGhostHair.IsGhost(pawn))
            return;
        var hair = DefDatabase<HairDef>.GetNamedSilentFail(EWGhostHair.Name);
        if (hair == null) return;
        ghostHairInitialized = true;
        if (pawn.story.hairDef?.defName is null or "Bald" or "DMS_Hair_Lady_Universal" or
            "DMS_Hair_Ghost_Default" or EWGhostHair.Name)
        {
            pawn.story.hairDef = hair;
            if (pawn.story.HairColor == Color.white) pawn.story.HairColor = EWGhostHair.DefaultColor;
        }
    }

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);

        InitializeGhostHair();
        EnsureRelations();

        // 登场即补一次信仰（幂等）：原版驾驶台的起航任务读操作者的信仰，此前由已删除的
        // 载具转发提供器在右键时补，现在提前到登场时机；仅玩家阵营，敌对单位不沾玩家信仰。
        if ((parent as Pawn)?.Faction == Faction.OfPlayer)
        {
            EnsureIdeology();
        }

        // 「系统过载」回填（幂等）：PawnKindDef.abilities 只在单位生成时授予，
        // 模组更新前已存在于存档里的 Ghost 在登场（含读档重生成，respawningAfterLoad）时补上。
        EnsureSystemCrash();

        // 登场和重新登场只恢复觉醒，不动控制组。
        SyncAwakening();
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        EnsureSystemCrash(); // 世界加载等 PostSpawnSetup 未重跑的路径，借选中时机兜底
        if (parent is Pawn pawn && pawn.Faction == Faction.OfPlayer && !pawn.Drafted && pawn.GetMechControlGroup() == null)
        {
            yield return new Gizmo_EWIndependentMechControl(this);
        }
    }

    internal static bool IsPlayerGhost(Pawn pawn)
    {
        return pawn?.def?.defName == CompEWStealthCloak.GhostDefName && pawn.Faction?.IsPlayer == true;
    }

    internal void SyncAwakening()
    {
        if (parent is Pawn pawn && IsPlayerGhost(pawn) && pawn.health?.Dead == false
            && pawn.GetComp<CompDeadManSwitch>() is { } dms)
        {
            KeepAwake(dms);
        }
    }

    internal static void KeepAwake(CompDeadManSwitch dms)
    {
        // 旧档可能已有待触发的随机觉醒或离家计时。保留原名、工作模式和监管关系。
        dms.woken = true;
        dms.woken_Lurk = false;
        dms.outgoing = false;
        dms.outgoingTime = 0;
    }

    private AbilityDef systemCrashAbility;

    /// <summary>
    /// 「系统过载」技能回填（幂等）：按 defName 静默解析，解析不到（def 改名/删除）不报错；
    /// 仅在已持有缺失时授予。新单位由 PawnKindDef.abilities 在生成时授予，不走这里。
    /// </summary>
    private void EnsureSystemCrash()
    {
        var pawn = parent as Pawn;
        if (pawn?.abilities == null)
        {
            return;
        }
        systemCrashAbility ??= DefDatabase<AbilityDef>.GetNamedSilentFail("DMS_EW_Ability_SystemCrash");
        if (systemCrashAbility != null && pawn.abilities.GetAbility(systemCrashAbility) == null)
        {
            pawn.abilities.GainAbility(systemCrashAbility);
            ElectronicWarfareMod.Log($"independent agent {pawn.LabelShort}: granted system crash ability (backfill)");
        }
    }

    /// <summary>
    /// 原版只给血肉单位、以及正被玩家机械师监管的机械体建关系追踪器（PawnComponentsUtility.AddAndRemoveDynamicComponents），
    /// 没被接管过的 Ghost 的 pawn.relations 是 null。Fortified.CompDeadManSwitch.Wake() 却直接对它解引用
    /// （它的 Overseer 属性做了判空，Wake 没有）——DEV 的「觉醒」按钮与真实觉醒流程都会走到，直接空引用。
    /// 这里补建一个空的追踪器，与原版对受控机械体的做法一致；已存在则不动。
    /// </summary>
    private void EnsureRelations()
    {
        var pawn = parent as Pawn;
        if (pawn != null && pawn.relations == null)
        {
            pawn.relations = new Pawn_RelationsTracker(pawn);
            ElectronicWarfareMod.Log($"independent agent {pawn.LabelShort}: relations tracker created for Fortified.CompDeadManSwitch.Wake()");
        }
    }

    /// <summary>
    /// 原版驾驶台任务直接用操作者的信仰取起航仪式（pawn.Ideo.GetPrecept），而机械体通常没有信仰。
    /// 在它第一次操作驾驶台时把殖民地主流信仰赋给它；已有信仰的不动。
    /// </summary>
    public void EnsureIdeology()
    {
        var pawn = parent as Pawn;
        if (pawn == null || (pawn.ideo != null && pawn.ideo.Ideo != null))
        {
            return;
        }

        var primary = Faction.OfPlayerSilentFail?.ideos?.PrimaryIdeo;
        if (primary == null)
        {
            return;
        }

        pawn.ideo ??= new Pawn_IdeoTracker(pawn);
        pawn.ideo.SetIdeo(primary);
        ElectronicWarfareMod.Log($"independent agent {pawn.LabelShort}: assigned colony ideology for the gravship pilot console");
    }
}
