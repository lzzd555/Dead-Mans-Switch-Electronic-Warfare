using System.Collections.Generic;
using System.Linq;
using DMS.ElectronicWarfare.Comps;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace DMS.ElectronicWarfare.Scenario;

/// <summary>
/// 「弃子」剧本部件（2026-12-02）。地图上的道具由 GenStep_EWLeftBehindBase 摆好，这里负责剩下的四件事：
///   ① 开局单位的伤势（Notify_PawnGenerated，重掷的每个新单位都会带上）；
///   ② 把封存着幽灵的封存舱放进地图，并把开局单位直接落到站位（GenerateIntoMap）——原版「站立」到达
///      仍是空投舱落地，会砸穿屋顶并随机散落，不适合室内开局；
///   ③ 出生点与穿梭机周围揭雾（PostMapGenerate）；
///   ④ 玩家全员离开开局图后销毁定居点与整张地图（Tick）——「飞走后一起消失」，settlement.Destroy()
///      不留 AbandonedSettlement 之类的残迹；
///   ⑤ 开局把佣兵限制在机库允许区域内（PostGameStart）——未征召的殖民者会自己闲逛 / 接加注工作
///      走出机库撞上守军，详见 RestrictStartersToHangar。
/// 注意一：GenerateIntoMap / PostMapGenerate 对之后生成的每张图都会调用，一律只处理开局图。
/// 注意二（2026-12-02 首次实机的教训）：开局图必须先是玩家家园地图。原版有两处硬性假设「开局存在
/// AnyPlayerHomeMap」——GameComponent_Anomaly.StartedNewGame 直接解引用它（空引用），HistoryAutoRecorder.Tick
/// 在无家园时对开局仍为空的 records 列表取 Last()（每 tick 报「空序列」，一次实机刷了 3476 个错）。
/// Odyssey 的逆重飞船开局同样以玩家定居点开局、起飞时才弃置，本部件照此办理：开局保持家园，
/// 全员离开时再整体销毁；历史记录器在「中途短暂无家园」时 records 已非空，不受影响。
/// 注意三（2026-12-03 第五次实机的教训）：**本部件不得持有任何实例状态**。Scenario/ScenPart 实例
/// 挂在 Def 上、整个进程会话只加载一次，同一会话里开第二局会原样复用——上一局残留的 mapDone 让
/// 第二局的封存舱 / 幽灵 / 开局佣兵全部没生成，且零殖民者的开局让殖民者栏保留了上一局的死条目
/// （阵营属于已销毁的旧世界），每帧画标签报「Faction has null relation with DMS_Colony」。原版部件
/// 全都无状态，所以这个坑只有自定义部件会踩。跨调用的临时数据（机库矩形）存 MapComponent_EWLeftBehind。
/// </summary>
public class ScenPart_EWLeftBehind : ScenPart
{
    /// <summary>全员离开判定的检查间隔（tick）。</summary>
    private const int CloseCheckIntervalTicks = 60;

    public override void Notify_PawnGenerated(Pawn pawn, PawnGenerationContext context, bool redressed = false)
    {
        if (context == PawnGenerationContext.PlayerStarter)
        {
            EWLeftBehindUtility.Wound(pawn);
        }
    }

    public override void GenerateIntoMap(Map map)
    {
        // 无状态守卫：GenerateIntoMap 每张图只会被 GenStep_ScenParts 调用一次，GameInitData 非空
        // 即「本次新开局」（之后生成的任何地图都拿不到），不需要完成标记。
        if (Find.GameInitData == null || !map.IsStartingMap)
        {
            return;
        }

        // 机库矩形存进地图组件：MapGenerator 变量生成结束即清空，部件字段又会跨局残留。
        map.GetComponent<MapComponent_EWLeftBehind>().hangarRect =
            MapGenerator.GetVar<CellRect>(EWLeftBehindUtility.HangarRectVar);

        // ① 封存舱与舱里的幽灵。
        var capsuleCell = MapGenerator.GetVar<IntVec3>(EWLeftBehindUtility.CapsuleCellVar);
        if (capsuleCell.InBounds(map))
        {
            EWLeftBehindUtility.SpawnSealedCapsule(EWLeftBehindUtility.MakeSealedGhost(map), capsuleCell, map, Rot4.South);
        }
        else
        {
            Log.Warning("[DMS-EW] left behind: the map step left no capsule cell; the sealed Ghost is missing.");
        }

        // ② 开局单位：第一个落在站位上，其余与起始物品落在近旁。
        var startCell = MapGenerator.GetVar<IntVec3>(EWLeftBehindUtility.StartCellVar);
        if (!startCell.InBounds(map))
        {
            startCell = map.Center;
            Log.Warning("[DMS-EW] left behind: the map step left no start cell; starting pawns placed at the map center.");
        }

        var first = true;
        foreach (Pawn pawn in Find.GameInitData.startingAndOptionalPawns)
        {
            if (pawn == null)
            {
                continue;
            }

            if (first && EWLeftBehindUtility.IsFreeStandableCell(map, startCell))
            {
                GenSpawn.Spawn(pawn, startCell, map);
                first = false;
            }
            else
            {
                GenPlace.TryPlaceThing(pawn, startCell, map, ThingPlaceMode.Near);
            }
        }

        foreach (ScenPart part in Find.Scenario.AllParts)
        {
            foreach (Thing thing in part.PlayerStartingThings())
            {
                GenPlace.TryPlaceThing(thing, startCell, map, ThingPlaceMode.Near);
            }
        }

        MapGenerator.PlayerStartSpot = startCell;
        ElectronicWarfareMod.Log($"left behind: map props placed, start pawn at {startCell}, capsule at {capsuleCell}");
    }

    public override void PostMapGenerate(Map map)
    {
        if (!map.IsStartingMap)
        {
            return;
        }

        // 出生点周围让玩家看见身处的房间，穿梭机位置作为一个已知地标；其余区域随视野揭开。
        UnfogAround(map, MapGenerator.GetVar<IntVec3>(EWLeftBehindUtility.StartCellVar), 9f);
        UnfogAround(map, MapGenerator.GetVar<IntVec3>(EWLeftBehindUtility.ShuttleCenterVar), 5f);
    }

    public override void PostGameStart()
    {
        // PostGameStart 只在新开局流程末尾被调用一次；关闭判定需要的「游戏已启动」条件由
        // Current.ProgramState == Playing 给出，部件不必（也不能，见类注释三）自己记状态。
        var map = Find.CurrentMap;
        if (map != null)
        {
            RestrictStartersToHangar(map.GetComponent<MapComponent_EWLeftBehind>().hangarRect);
        }
    }

    /// <summary>
    /// 2026-12-02 第三次实机教训：开局佣兵是个未征召的殖民者——闲逛根的兜底就是自己身边、目标
    /// 半径 7，落在墙外的闲逛目标照样让寻路寻出去；空箱穿梭机的自动加注更会直接派他去搬燃料
    /// （WanderUtility.GetColonyWanderRoot 与加注工作都不理会墙外的敌人）。修法与原版逆重飞船
    /// 开局同款（GravshipPlacementUtility 也把船员限制到船体区域）：开局建一个覆盖机库整屋
    /// （含墙线——出屋的正道是认领 + 拆墙，目标格不能被区域拦下）的玩家允许区域，把开局单位
    /// 限制进去——这是玩家自己的「限制」页签工具，看得见、随时可解除；幽灵不受限，机库外的活
    /// 全归它，正是剧本想要的分工。
    /// </summary>
    private static void RestrictStartersToHangar(CellRect rect)
    {
        var map = Find.CurrentMap;
        if (map == null || rect.IsEmpty)
        {
            return;
        }

        if (!map.areaManager.TryMakeNewAllowed(out var area))
        {
            return;
        }

        foreach (var cell in rect.ClipInsideMap(map))
        {
            // 墙格也照划：区域既拦「站过去」也拦「对墙作业」，墙不在区域内的话拆墙出不去。
            area[cell] = true;
        }

        area.RenamableLabel = "DMS.EW.HangarAreaLabel".Translate();
        var restricted = 0;
        foreach (var pawn in map.mapPawns.FreeColonistsSpawned)
        {
            if (pawn.GetComp<CompEWIndependentAgent>() != null)
            {
                continue; // 幽灵要在外面干活，绝不能限制。
            }

            pawn.playerSettings.AreaRestrictionInPawnCurrentMap = area;
            restricted++;
        }

        if (restricted > 0)
        {
            Messages.Message("DMS.EW.StarterConfined".Translate(area.RenamableLabel), MessageTypeDefOf.NeutralEvent, false);
        }

        ElectronicWarfareMod.Log($"left behind: {restricted} starter(s) restricted to the hangar allowed area ({area.TrueCount} cells)");
    }

    public override void Tick()
    {
        if (Current.ProgramState != ProgramState.Playing || Find.TickManager.TicksGame % CloseCheckIntervalTicks != 0)
        {
            return;
        }

        var map = Find.Maps.FirstOrDefault(m => m.IsStartingMap);
        if (map == null)
        {
            return; // 开局图已消失（玩家起飞 / DEV 清图）——没有状态可记，直接没有下次。
        }

        if (map.Parent is not Settlement settlement || settlement.Faction != Faction.OfPlayer)
        {
            return; // 已经不是玩家定居点（旧存档/玩家自行处理过），交给原版。
        }

        if (AnyPlayerPawnOnMap(map))
        {
            return;
        }

        settlement.Destroy();
        ElectronicWarfareMod.Log("left behind: every player pawn has left the forward base; settlement and map removed");
        Messages.Message("DMS.EW.EscapeMapClosed".Translate(), MessageTypeDefOf.NeutralEvent, false);
    }

    /// <summary>
    /// 地图上是否还有玩家单位：在场者、被背着者（carryTracker 持有、未登场）与停在穿梭机等容器里的单位
    /// 都算——参照原版 MapPawns.AnyPawnBlockingMapRemoval 的口径（场上的 + AllPawnsUnspawned 里
    /// SpawnedOrAnyParentSpawned 的）。幽灵不是 IsColonist（机械体），按独立作战组件识别；
    /// 封存中的幽灵是无派系的，天然不算——只要佣兵还在，地图就不会被误关。
    /// </summary>
    private static bool AnyPlayerPawnOnMap(Map map)
    {
        foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
        {
            if (IsPlayerUnit(pawn))
            {
                return true;
            }
        }

        foreach (Pawn pawn in map.mapPawns.AllPawnsUnspawned)
        {
            if (pawn.SpawnedOrAnyParentSpawned && IsPlayerUnit(pawn))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPlayerUnit(Pawn pawn)
    {
        return pawn.Faction == Faction.OfPlayer && !pawn.Dead
            && (pawn.IsColonist || pawn.GetComp<CompEWIndependentAgent>() != null);
    }

    /// <summary>
    /// 沿未阻挡迷雾的格子在 radius 范围内做有界广搜揭雾，并像原版 FloodFillerFog 一样顺带揭开
    /// 所有 8 邻接的 MakeFog 边界建筑（墙、门等）。
    /// 2026-12-19 修复：原先直接按 GenRadial 逐格 Unfog 会① 穿墙把隔壁房间 / 机库外揭出一截
    /// （拆机库西墙时因墙外已揭雾，Notify_FogBlockerRemoved 甚至不会触发院落揭雾）；
    /// ② 在半径边缘留下「门前地板已揭雾、门本身仍在半径外保持迷雾」的孤岛——之后玩家出屋触发
    /// FloodFillerFog 时，原版洪泛遇已揭雾格即止步，不会再把该格邻接的墙/门纳入边界揭雾，
    /// 导致穿梭机左侧的门 (10,18) 与旁墙 (10,17) 永久糊着一块黑雾。
    /// </summary>
    private static void UnfogAround(Map map, IntVec3 center, float radius)
    {
        if (!center.InBounds(map) || map.fogGrid == null || radius < 0f)
        {
            return;
        }

        if (IsFogBlocker(center, map))
        {
            if (map.fogGrid.IsFogged(center))
            {
                map.fogGrid.Unfog(center);
            }

            return;
        }

        var radiusSq = radius * radius;
        var visited = new HashSet<IntVec3> { center };
        var queue = new Queue<IntVec3>();
        queue.Enqueue(center);

        while (queue.Count > 0)
        {
            var cell = queue.Dequeue();
            if (map.fogGrid.IsFogged(cell))
            {
                map.fogGrid.Unfog(cell);
            }

            for (var i = 0; i < 4; i++)
            {
                var next = cell + GenAdj.CardinalDirections[i];
                if (!next.InBounds(map) || next.DistanceToSquared(center) > radiusSq || IsFogBlocker(next, map))
                {
                    continue;
                }

                if (visited.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        foreach (var cell in visited)
        {
            for (var i = 0; i < 8; i++)
            {
                var adj = cell + GenAdj.AdjacentCells[i];
                if (adj.InBounds(map) && map.fogGrid.IsFogged(adj) && IsFogBlocker(adj, map))
                {
                    map.fogGrid.Unfog(adj);
                }
            }
        }
    }

    private static bool IsFogBlocker(IntVec3 cell, Map map)
    {
        var edifice = cell.GetEdifice(map);
        return edifice != null && edifice.def.MakeFog;
    }
}
