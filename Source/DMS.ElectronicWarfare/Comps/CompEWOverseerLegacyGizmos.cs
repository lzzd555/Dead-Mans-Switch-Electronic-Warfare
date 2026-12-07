using System.Collections.Generic;
using Fortified;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>
/// 旧存档幽灵的御械 UI 自愈（2026-12-04）。thingClass 改挂 Fortified.HumanlikeOverseerMech 后，
/// 新培育的幽灵由类级 GetGizmos 覆写输出控制组 UI；但存档按保存的类名还原单位，旧幽灵的
/// 运行时类型仍是基类 HumanlikeMech，拿不到那份 gizmo（statBases 与 comps 则从 def 重建，
/// 带宽与 CompOverseer 本体不受影响）。本组件挂靠在 def 上——comps 读档时从 def 实例化，
/// 旧幽灵自动获得——仅当运行时类型恰为基类时，把 CompOverseer 的 dummy mechanitor 控制组
/// gizmo 转发出来；新幽灵（子类）不进此分支，避免 gizmo 重复。
/// 工作模式切换器（OverseerMechGizmo）刻意不补：幽灵是天生觉醒的独立单位，无待机/充电模式，
/// 且该 gizmo 需要类实现的 IOverseerMech 接口，基类实例无法提供。
/// </summary>
public class CompProperties_EWOverseerLegacyGizmos : CompProperties
{
    public CompProperties_EWOverseerLegacyGizmos()
    {
        compClass = typeof(CompEWOverseerLegacyGizmos);
    }
}

public class CompEWOverseerLegacyGizmos : ThingComp
{
    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        foreach (Gizmo gizmo in base.CompGetGizmosExtra())
        {
            yield return gizmo;
        }

        // 仅旧档：新幽灵是 HumanlikeOverseerMech，gizmo 已由类级覆写输出。
        if (parent.GetType() != typeof(HumanlikeMech))
        {
            yield break;
        }

        // 2026-12-07：旧幽灵已由 Patch_LegacyGhostOverseerMechanitor 动态挂真 tracker——
        // Pawn.GetGizmos 的 mechanitor 分支会输出完整控制 UI，此处转发仅在补丁失效时兜底，
        // 否则 gizmo 会重复。
        if (((Pawn)parent).mechanitor != null)
        {
            yield break;
        }

        var comp = parent.TryGetComp<CompOverseer>();
        if (comp == null || !comp.MechanitorActive)
        {
            yield break;
        }

        if (comp.dummyPawn == null)
        {
            comp.UpdateDummy();
        }
        if (comp.dummyPawn?.mechanitor == null)
        {
            yield break;
        }

        foreach (Gizmo gizmo2 in comp.dummyPawn.mechanitor.GetGizmos())
        {
            // 与 HumanlikeOverseerMech.GetGizmos 一致：不转发 Boss 召唤。
            if (!(gizmo2 is Command_CallBossgroup))
            {
                yield return gizmo2;
            }
        }
    }
}
