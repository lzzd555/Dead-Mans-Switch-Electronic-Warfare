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
}
