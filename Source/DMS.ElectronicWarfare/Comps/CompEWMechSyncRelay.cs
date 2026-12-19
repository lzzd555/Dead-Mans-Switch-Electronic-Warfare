using RimWorld;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>
/// 机械指挥同步手环配置：无状态中继范围（默认 25 格）。
/// </summary>
public class CompProperties_EWMechSyncRelay : CompProperties
{
    public float relayRange = 25f;
    public bool coverWholeMap;

    public CompProperties_EWMechSyncRelay()
    {
        compClass = typeof(CompEWMechSyncRelay);
    }
}

/// <summary>
/// 机械指挥同步手环（自研无状态替代 Fortified.CompSubRelay）。
/// 2026-12-19 修复：上游 CompSubRelay 对穿戴型服饰有状态机缺陷——
///   ① 手环掉在地上时 CompTick 将其移出全局 allSubRelays，穿戴后既无 Notify_Equipped
///      也不在 CompTick 里重新加入（只把 isActive 置 true），导致新制作/掉落后穿戴必须读档才能生效；
///   ② CheckUtility.HasSubRelayInMapAndInbound 对未 Spawned 的服饰跳过同图校验。
/// 这里改为纯实时扫描同图己方穿戴者，无静态列表、无 CompTick、无需存档字段（旧存档多余的
/// &lt;isActive&gt; 节点会被 RimWorld Scribe 自动忽略）。
/// </summary>
public class CompEWMechSyncRelay : ThingComp
{
    public CompProperties_EWMechSyncRelay Props => (CompProperties_EWMechSyncRelay)props;

    public bool Covers(IntVec3 origin, IntVec3 targetCell)
    {
        return Props.coverWholeMap
            || origin.DistanceToSquared(targetCell) <= Props.relayRange * Props.relayRange;
    }

    public override void CompDrawWornExtras()
    {
        base.CompDrawWornExtras();
        if (Props.coverWholeMap || parent is not Apparel apparel || apparel.WornByCorpse)
        {
            return;
        }

        var wearer = apparel.Wearer;
        if (wearer == null || wearer.Dead || wearer.Faction != Faction.OfPlayer
            || !wearer.Spawned || wearer.Map != Find.CurrentMap)
        {
            return;
        }

        if (AnySelectedDraftedMechs() || (wearer.Drafted && Find.Selector.IsSelected(wearer)))
        {
            GenDraw.DrawRadiusRing(wearer.PositionHeld, Props.relayRange, Color.white);
        }
    }

    private static bool AnySelectedDraftedMechs()
    {
        var selected = Find.Selector?.SelectedPawns;
        if (selected == null)
        {
            return false;
        }

        for (var i = 0; i < selected.Count; i++)
        {
            var p = selected[i];
            if (p != null && p.Faction == Faction.OfPlayer && p.OverseerSubject != null && p.Drafted)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>同图任一存活己方单位（含被背负者）是否穿戴了有效且覆盖 targetCell 的同步手环。</summary>
    public static bool IsCoveredByAnyWearer(Map map, IntVec3 targetCell)
    {
        if (map == null || !targetCell.IsValid)
        {
            return false;
        }

        var pawns = map.mapPawns.PawnsInFaction(Faction.OfPlayer);
        for (var i = 0; i < pawns.Count; i++)
        {
            var wearer = pawns[i];
            if (wearer == null || wearer.Dead || wearer.MapHeld != map || !wearer.PositionHeld.IsValid
                || (!wearer.Spawned && wearer.ParentHolder is not Pawn_CarryTracker))
            {
                continue;
            }

            var worn = wearer.apparel?.WornApparel;
            if (worn == null)
            {
                continue;
            }

            for (var j = 0; j < worn.Count; j++)
            {
                var apparel = worn[j];
                if (apparel == null || apparel.WornByCorpse)
                {
                    continue;
                }

                if (apparel.GetComp<CompEWMechSyncRelay>() is CompEWMechSyncRelay relay
                    && relay.Covers(wearer.PositionHeld, targetCell))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
