using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Scenario;

/// <summary>
/// 「弃子」剧本部件（2026-12-02）。地图上的道具由 GenStep_EWLeftBehindBase 摆好，这里负责剩下的四件事：
///   ① 开局单位的伤势（Notify_PawnGenerated，重掷的每个新单位都会带上）；
///   ② 把封存着幽灵的封存舱放进地图，并把开局单位直接落到站位（GenerateIntoMap）——原版「站立」到达
///      仍是空投舱落地，会砸穿屋顶并随机散落，不适合室内开局；
///  ③ 出生点与穿梭机周围揭雾（PostMapGenerate）；
///   ④ 开局后把这张图改挂为敌对据点、销毁玩家定居点（PostGameStart）：原版 Game.InitNewGame 必须有
///      一座玩家定居点才肯出图，而本剧本的开局图不该是家园。改挂手法与原版定居点被摧毁时一致
///      （SettlementDefeatUtility：先改 info.parent，再 Destroy 旧对象）。之后这张图按原版据点地图运作：
///      不算家园、不吃叙事者事件，玩家全部离开后由 Site.ShouldRemoveMapNow 自动销毁，据点随之消失。
/// 注意：GenerateIntoMap / PostMapGenerate 对之后生成的每张图都会调用，一律只处理开局图。
/// </summary>
public class ScenPart_EWLeftBehind : ScenPart
{
    public const string SitePartDefName = "DMS_EW_SitePart_LeftBehindBase";

    private bool mapDone;
    private bool reparented;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref mapDone, "mapDone", false);
        Scribe_Values.Look(ref reparented, "reparented", false);
    }

    public override void Notify_PawnGenerated(Pawn pawn, PawnGenerationContext context, bool redressed = false)
    {
        if (context == PawnGenerationContext.PlayerStarter)
        {
            EWLeftBehindUtility.Wound(pawn);
        }
    }

    public override void GenerateIntoMap(Map map)
    {
        if (mapDone || Find.GameInitData == null || !map.IsStartingMap)
        {
            return;
        }

        mapDone = true;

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
        if (reparented)
        {
            return;
        }

        var map = Find.Maps.FirstOrDefault(m => m.IsStartingMap);
        if (map?.Parent is not Settlement settlement || settlement.Faction != Faction.OfPlayer)
        {
            Log.Warning("[DMS-EW] left behind: the starting map is not held by a player settlement; it stays as is.");
            return;
        }

        var faction = EWLeftBehindUtility.FindLegacyFaction();
        var sitePart = DefDatabase<SitePartDef>.GetNamedSilentFail(SitePartDefName);
        if (faction == null || sitePart == null)
        {
            Log.Warning("[DMS-EW] left behind: Legacy faction or site part missing; the starting map stays a player settlement.");
            return;
        }

        var site = SiteMaker.MakeSite(sitePart, settlement.Tile, faction);
        Find.WorldObjects.Add(site);

        // 先改挂、后销毁：MapParent.PostRemove 只在「自己还挂着地图」时才会把地图一起销毁。
        map.info.parent = site;
        settlement.Destroy();
        reparented = true;
        ElectronicWarfareMod.Log($"left behind: starting map re-parented to a {faction.Name} site; player settlement removed");
    }

    private static void UnfogAround(Map map, IntVec3 center, float radius)
    {
        if (!center.InBounds(map) || map.fogGrid == null)
        {
            return;
        }

        foreach (var cell in GenRadial.RadialCellsAround(center, radius, true))
        {
            if (cell.InBounds(map))
            {
                map.fogGrid.Unfog(cell);
            }
        }
    }
}
