using System.Collections.Generic;
using Fortified;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>
/// 独立作战单元标记：MG-KM "Ghost" 搭载高阶湿件神经计算机（设计文档 §3.3），
/// 生成即为"觉醒"状态——脱离御械师指挥链，直接可征召、无指挥半径限制。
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
    /// 可操作重力飞船驾驶台（「发射逆重飞船」）。原版把建筑自带的右键选项对全部机械体隐藏，
    /// 由 FloatMenuOptionProvider_EWIndependentAgentVehicle 把驾驶台自己的选项补出来；资格与任务沿用原版。
    /// </summary>
    public bool canLaunchGravship;

    /// <summary>
    /// 可作为穿梭机驾驶员。原版只认「自由殖民者」（人类），由 Patch_IndependentAgentShuttlePilot 补认。
    /// </summary>
    public bool canPilotShuttle;

    /// <summary>
    /// 乘穿梭机 / 运输舱前往敌方据点、进攻定居点、前往轨道时，算作机上「可作战的殖民者」。
    /// 原版的这三类到达选项都先过 TransportersArrivalActionUtility.AnyNonDownedColonist，只认 IsColonist；
    /// 机上只有这类单位时选项会全部消失，由 Patch_IndependentAgentTransportArrival 补认。
    /// </summary>
    public bool canAssaultByTransporter;

    /// <summary>
    /// 可登上 Vehicle Framework 载具：右键「登上」选项由 Boarding 提供器转发（原版把建筑 /
    /// 载具自带右键选项对全部机械体隐藏），岗位资格由 Patch_VehiclesRoleHandler 放行
    /// （CanOperateRole 排除 IsColonyMech）。软依赖，未装 VF 时无副作用。
    /// </summary>
    public bool canBoardVehicles;

    public CompProperties_EWIndependentAgent()
    {
        compClass = typeof(CompEWIndependentAgent);
    }
}

/// <summary>
/// 玩家阵营的 Ghost 一旦入队（生成、DEV: Recruit 转阵营、复活、贸易获得等任意途径）
/// 即置 CompDeadManSwitch.woken：
/// Patch_Pawn_DraftController_ShowDraftGizmo 与 Patch_InMechanitorCommandRange 均以
/// woken 为征召按钮与无限指挥半径的开关。直接置位不走 Wake()——避免随机改名与信件。
/// 敌对阵营的 Ghost 不受影响（保持御械师指挥链的原版行为）。
/// </summary>
public class CompEWIndependentAgent : ThingComp
{
    public CompProperties_EWIndependentAgent Props => (CompProperties_EWIndependentAgent)props;

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);

        EnsureRelations();

        if (!respawningAfterLoad)
        {
            TryWake(); // 旧存档不追溯，避免改变进行中的关系状态。
        }
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        // 借 gizmo 获取时机做惰性检查：SetFaction 转玩家阵营后（如原版 DEV: Recruit）
        // 不触发 SpawnSetup，在下一次被选中时在此补唤醒，征召按钮当帧即出现。
        TryWake();
        yield break;
    }

    private void TryWake()
    {
        var pawn = parent as Pawn;
        if (pawn == null || pawn.Faction != Faction.OfPlayer)
        {
            return;
        }

        var dms = parent.GetComp<CompDeadManSwitch>();
        if (dms != null && !dms.woken)
        {
            dms.woken = true;
            ElectronicWarfareMod.Log($"independent agent {pawn.LabelShort}: woken on joining player faction");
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
