using System.Collections.Generic;
using DMS.ElectronicWarfare.Comps;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Menus;

/// <summary>
/// 独立作战单元的登乘入口（2026-11-30，用户实测反馈「右键进不去」）。
/// 原版把「建筑 / 载具自带的右键选项」对全部机械体隐藏（FloatMenuOptionProvider.MechanoidCanDo
/// 默认 false，转发这类选项的 FloatMenuOptionProvider_FromThing 没有覆写），下面两类目标全部中招：
///   ① Exosuit 框架的维护台 / 弹射台（Building_MaintenanceBay / Building_EjectorBay 的
///      GetFloatMenuOptions——龙骑兵「进入」选项；铁驭走的是选中维护台后弹出的选人 gizmo，
///      小人侧右键同样不可用）；
///   ② Vehicle Framework 的载具（VehiclePawn.GetFloatMenuOptions 的「登上 ×岗位」选项）。
/// 本提供器把这些目标自己的选项原样转发给配置了对应开关 / 钥匙的单位，不放开其他建筑；
/// 资格判定与后续任务全部沿用目标自己的实现（软依赖：只按类型全名识别，不引用其程序集）。
/// 提供器由 FloatMenuMakerMap 按子类自动实例化，无需注册。
/// </summary>
public class FloatMenuOptionProvider_EWIndependentAgentBoarding : FloatMenuOptionProvider
{
    private const string MaintenanceBayType = "Exosuit.Building_MaintenanceBay";
    private const string EjectorBayType = "Exosuit.Building_EjectorBay";
    private const string VehiclePawnType = "Vehicles.VehiclePawn";

    protected override bool Drafted => true;

    protected override bool Undrafted => true;

    protected override bool Multiselect => false;

    protected override bool MechanoidCanDo => true;



    protected override bool AppliesInt(FloatMenuContext context)
    {
        var pawn = context.FirstSelectedPawn;
        if (pawn == null)
        {
            return false;
        }
        return pawn.GetComp<CompEWIndependentAgent>()?.Props.canBoardVehicles == true
            || CanPilotDragoonFrames(pawn);
    }

    public override IEnumerable<FloatMenuOption> GetOptionsFor(Thing clickedThing, FloatMenuContext context)
    {
        var pawn = context.FirstSelectedPawn;
        if (pawn == null || clickedThing == null)
        {
            yield break;
        }

        // 龙骑兵维护台 / 弹射台：只有挂了 PilotExtension 钥匙（EW_GhostDragoonPilot.xml 在
        // 三件套齐备时追加）的单位才转发——否则会看到永远不可用的「不合格」提示。
        bool pilot = CanPilotDragoonFrames(pawn);
        if (IsType(clickedThing, MaintenanceBayType) || IsType(clickedThing, EjectorBayType))
        {
            // 诊断：右键点了维护台但钥匙不在场时留下明确痕迹（每 200 tick 一次，避免刷屏）。
            ElectronicWarfareMod.Log($"boarding: bay clicked by {pawn.LabelShort}, pilot key present = {pilot}");
        }
        if (pilot && (IsType(clickedThing, MaintenanceBayType) || IsType(clickedThing, EjectorBayType)))
        {
            foreach (var option in clickedThing.GetFloatMenuOptions(pawn))
            {
                ElectronicWarfareMod.Log($"boarding: bay offered \"{option.Label}\" to {pawn.LabelShort}");
                yield return option;
            }
        }

        // Vehicle Framework 载具：登上 ×岗位。岗位资格（CanOperateRole 对殖民地机械体的
        // 排除）另由 Patch_VehiclesRoleHandler 放行，这里只负责把选项摆出来。
        if (pawn.GetComp<CompEWIndependentAgent>()?.Props.canBoardVehicles == true
            && IsType(clickedThing, VehiclePawnType))
        {
            foreach (var option in clickedThing.GetFloatMenuOptions(pawn))
            {
                ElectronicWarfareMod.Log($"boarding: vehicle offered \"{option.Label}\" to {pawn.LabelShort}");
                yield return option;
            }
        }
    }

    /// <summary>按类型全名（含基类链）识别目标——软依赖，编译期不引用 Exosuit / Vehicles 程序集。</summary>
    private static bool IsType(Thing thing, string typeFullName)
    {
        for (var type = thing.GetType(); type != null; type = type.BaseType)
        {
            if (type.FullName == typeFullName)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 该单位种族 Def 是否挂有本模组的 ExosuitPilotMarker（canPilot=true）——
    /// EW_GhostDragoonPilot.xml 在机动龙骑兵在场时追加；不在场时恒为 false，转发自然不生效。
    /// </summary>
    private static bool CanPilotDragoonFrames(Pawn pawn)
    {
        return pawn?.def?.GetModExtension<ExosuitPilotMarker>()?.canPilot == true;
    }
}
