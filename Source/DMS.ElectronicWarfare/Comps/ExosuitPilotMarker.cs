using Verse;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>
/// 「可驾驶龙骑兵框架」标记（2026-11-30 重做：不再依赖 AssemblyMaster 的
/// DMS_Exosuit_Patch.ExosuitPilotExtension——实机日志证实用户未必装配 AssemblyMaster）。
/// 由 Patches/EW_GhostDragoonPilot.xml 在检测到机动龙骑兵（DMS_Apparel_PF3_Core）时
/// 挂到 DMS_Mech_Ghost 上；Harmony 放行（Patch_ExosuitMaintenanceBay）与右键转发
/// （FloatMenuOptionProvider_EWIndependentAgentBoarding）都以本标记为钥匙。
/// 若玩家同时装配 AssemblyMaster，其自有兼容层（按它的扩展识别）与我们的放行互不冲突
/// ——双方都只在判定失败时翻 true。
/// </summary>
public class ExosuitPilotMarker : DefModExtension
{
    public bool canPilot = true;
}
