using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Abilities;

/// <summary>
/// 「救援」的资格判定，集中在这里供技能效果组件与日志共用。
/// 原版「搬运单位」的右键入口只收倒地或自行停机者（FloatMenuOptionProvider_CarryPawn），而搬运槽
/// （Pawn_CarryTracker / ThingOwner.TryAdd）本身不检查被携带者的状态——有意识被携带者有原版先例（新生儿）。
/// 这里放开倒地限制，只保留体型与友军两条硬门槛。
/// </summary>
public static class EWRescueUtility
{
    /// <summary>可被背起的最大体型：人类基准 1.0；Ghost 自身 1.1，背不动同类。</summary>
    public const float MaxBodySize = 1f;

    /// <summary>
    /// carrier 能否背起 target。不是单位、已死亡、不在场上时静默返回 false（瞄准参数已经过滤掉这类目标）；
    /// 其余不满足的条件给出 reason，供瞄准时提示。
    /// </summary>
    public static bool CanCarry(Pawn carrier, Thing target, out TaggedString reason)
    {
        reason = TaggedString.Empty;
        var carried = target as Pawn;
        if (carrier == null || carried == null || !carried.Spawned || carried.Dead)
        {
            return false;
        }

        if (carrier.carryTracker == null || carrier.carryTracker.CarriedThing != null)
        {
            reason = "DMS.EW.RescueHandsFull".Translate();
            return false;
        }

        if (!carrier.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
        {
            // 原版搬运入口同样要求操作能力；沿用原版词条。
            reason = "Incapable".Translate();
            return false;
        }

        if (carried == carrier || carried.CarriedBy != null)
        {
            reason = "DMS.EW.RescueAlreadyCarried".Translate(carried.LabelShort);
            return false;
        }

        if (carried.Faction == null || carrier.Faction == null || carried.Faction != carrier.Faction)
        {
            reason = "DMS.EW.RescueNotFriendly".Translate(carried.LabelShort);
            return false;
        }

        if (carried.BodySize > MaxBodySize)
        {
            reason = "DMS.EW.RescueTooLarge".Translate(carried.LabelShort);
            return false;
        }

        return true;
    }
}
