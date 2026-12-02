using System.Collections.Generic;
using System.Linq;
using Fortified.Structures;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace DMS.ElectronicWarfare.Scenario;

/// <summary>
/// 「弃子」开局地图（2026-12-02）：先由 Fortified 的结构生成器按标签原样生成 DMS 的遗民前进基地
/// （useTag = DMS_OperationBase，forcedFaction = DMS_Legacy，外加卫星散布的中型废墟），再在其后摆放
/// 剧情道具。所有本地坐标以「基地矩形左下角」为原点（布局不旋转、基地居中），每个期望格都在附近
/// 找可用格兜底，并把最终位置写进日志，便于实机微调。
/// 本步骤只做地图：封存舱里的幽灵与开局单位由 ScenPart_EWLeftBehind 在剧本部件阶段（order 875）放入。
/// </summary>
public class GenStep_EWLeftBehindBase : GenStep_FFFGarrisonedStructure
{
    /// <summary>守军的战斗组点数；≤0 表示不生成。原版按站点威胁点数生成，开局时几乎为零。</summary>
    public float garrisonPoints = 600f;

    /// <summary>穿梭机中心（朝东，占地 5×3），须露天。</summary>
    public IntVec2 shuttleCell = new IntVec2(15, 16);

    /// <summary>化合燃料（必搬），每格一堆 100。</summary>
    public List<IntVec2> chemfuelCells = new List<IntVec2>();

    /// <summary>钢铁（可选战利品），每格一堆 75。</summary>
    public List<IntVec2> steelCells = new List<IntVec2>();

    /// <summary>包装食物（可选战利品），一堆 20。</summary>
    public IntVec2 mealCell = new IntVec2(43, 17);

    /// <summary>零部件（可选战利品），一堆 10。</summary>
    public IntVec2 componentCell = new IntVec2(44, 17);

    /// <summary>封存舱（1×2）位置。</summary>
    public IntVec2 capsuleCell = new IntVec2(44, 19);

    /// <summary>开局单位站位（封存舱旁）。</summary>
    public IntVec2 startCell = new IntVec2(43, 19);

    /// <summary>队友尸体，按 TeammateCorpseKinds 轮换兵种。</summary>
    public List<IntVec2> corpseCells = new List<IntVec2>();

    public override void Generate(Map map, GenStepParams parms)
    {
        base.Generate(map, parms);
        if (!hasLastStructure)
        {
            Log.Warning($"[DMS-EW] left behind: structure tagged \"{useTag}\" was not generated; scenario props skipped.");
            return;
        }

        var origin = new IntVec3(lastStructureRect.minX, 0, lastStructureRect.minZ);
        var inside = lastStructureRect;
        IntVec3 Local(IntVec2 local) => new IntVec3(origin.x + local.x, 0, origin.z + local.z);
        string Rel(IntVec3 cell) => cell.IsValid ? $"({cell.x - origin.x},{cell.z - origin.z})" : "none";

        // 基地可能压在山体上：Fortified 只清掉占地里的碎石，天然岩壁与矿脉会留在院子里。这里把基地矩形
        // （外扩 1 格）内的天然岩壁、矿脉与山顶清掉，基地建筑（钢墙等）不是天然岩石，不受影响。
        ClearNaturalRock(map, inside.ExpandedBy(1));

        // ① 穿梭机：空箱，玩家阵营。
        var shuttleDef = EWLeftBehindUtility.ShuttleDef;
        IntVec3 shuttleCenter = IntVec3.Invalid;
        if (shuttleDef != null)
        {
            shuttleCenter = EWLeftBehindUtility.FindCellNear(map, Local(shuttleCell), 8,
                c => inside.Contains(c) && EWLeftBehindUtility.IsFreeFootprint(map, c, Rot4.East, shuttleDef.Size, requireOpenSky: true));
            if (shuttleCenter.IsValid)
            {
                var shuttle = EWLeftBehindUtility.SpawnShuttle(shuttleCenter, map, Rot4.East, fuelled: false);
                if (shuttle != null)
                {
                    FFF_StructureUtility.ReserveUsedRect(map, shuttle.OccupiedRect(), 1);
                    MapGenerator.SetVar(EWLeftBehindUtility.ShuttleCenterVar, shuttleCenter);
                }
            }

            ElectronicWarfareMod.Log($"left behind: shuttle at base-local {Rel(shuttleCenter)} (wanted ({shuttleCell.x},{shuttleCell.z}))");
        }

        // ② 化合燃料：穿梭机南侧。起飞至少要 50，两堆 200 够飞约 25 格。
        foreach (var local in chemfuelCells)
        {
            EWLeftBehindUtility.SpawnStack(ThingDefOf.Chemfuel, 100, PlaceNear(map, Local(local), inside), map);
        }

        // ③ 可选战利品。
        foreach (var local in steelCells)
        {
            EWLeftBehindUtility.SpawnStack(ThingDefOf.Steel, 75, PlaceNear(map, Local(local), inside), map);
        }

        EWLeftBehindUtility.SpawnStack(ThingDefOf.MealSurvivalPack, 20, PlaceNear(map, Local(mealCell), inside), map);
        EWLeftBehindUtility.SpawnStack(ThingDefOf.ComponentIndustrial, 10, PlaceNear(map, Local(componentCell), inside), map);

        // ④ 封存舱与开局站位：东侧仓库东南角。站位写入 PlayerStartSpot——原版 850 步会避开已占用矩形，
        //    不自己指定的话出生点会落到基地外面。
        var capsuleDef = EWLeftBehindUtility.CapsuleDef;
        IntVec3 capsulePos = IntVec3.Invalid;
        if (capsuleDef != null)
        {
            capsulePos = EWLeftBehindUtility.FindCellNear(map, Local(capsuleCell), 6,
                c => inside.Contains(c) && EWLeftBehindUtility.IsFreeFootprint(map, c, Rot4.South, capsuleDef.Size, requireOpenSky: false));
            MapGenerator.SetVar(EWLeftBehindUtility.CapsuleCellVar, capsulePos);
        }

        IntVec3 startPos = EWLeftBehindUtility.FindCellNear(map, Local(startCell), 6,
            c => inside.Contains(c) && EWLeftBehindUtility.IsFreeStandableCell(map, c));
        if (startPos.IsValid)
        {
            MapGenerator.PlayerStartSpot = startPos;
        }

        MapGenerator.SetVar(EWLeftBehindUtility.StartCellVar, startPos);
        ElectronicWarfareMod.Log($"left behind: capsule at {Rel(capsulePos)}, start pawn at {Rel(startPos)} (wanted ({capsuleCell.x},{capsuleCell.z}) / ({startCell.x},{startCell.z}))");

        // ⑤ 队友尸体：西门到仓库的突入路线上。
        var kinds = EWLeftBehindUtility.TeammateCorpseKinds;
        for (var i = 0; i < corpseCells.Count; i++)
        {
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(kinds[i % kinds.Length]);
            EWLeftBehindUtility.SpawnCorpse(kind, PlaceNear(map, Local(corpseCells[i]), inside), map);
        }

        // ⑥ 守军。
        SpawnGarrison(map);
    }

    /// <summary>期望格不可站立时在基地矩形内就近找一格；找不到就用期望格本身（SpawnStack / SpawnCorpse 自己会 Near 落点）。</summary>
    private static IntVec3 PlaceNear(Map map, IntVec3 preferred, CellRect inside)
    {
        var cell = EWLeftBehindUtility.FindCellNear(map, preferred, 4,
            c => inside.Contains(c) && EWLeftBehindUtility.IsFreeStandableCell(map, c));
        return cell.IsValid ? cell : preferred;
    }

    private void SpawnGarrison(Map map)
    {
        if (garrisonPoints <= 0f)
        {
            return;
        }

        // 与基类的 ResolveFaction 同序：forcedFaction → 地图所属派系。
        var faction = forcedFaction != null ? Find.FactionManager.FirstFactionOfDef(forcedFaction) : map.ParentFaction;
        if (faction == null)
        {
            Log.Warning("[DMS-EW] left behind: no faction for the garrison; skipped.");
            return;
        }

        var radius = Mathf.RoundToInt(defendRadius);
        var points = Mathf.Max(garrisonPoints, faction.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Combat, null));
        var pawns = PawnGroupMakerUtility.GeneratePawns(new PawnGroupMakerParms
        {
            groupKind = PawnGroupKindDefOf.Combat,
            tile = map.Tile,
            faction = faction,
            points = points,
            inhabitants = true,
        }, true).ToList();
        if (pawns.Count == 0)
        {
            return;
        }

        var center = lastStructureCenter;
        foreach (var pawn in pawns)
        {
            if (!CellFinder.TryFindRandomCellNear(center, map, radius, c => GenGrid.Standable(c, map), out var cell))
            {
                cell = CellFinder.RandomClosewalkCellNear(center, map, radius, null);
            }

            GenSpawn.Spawn(pawn, cell, map, Rot4.South, WipeMode.VanishOrMoveAside);
        }

        // 与 Fortified 的 SpawnDefenders 同款：驻防点 + 游走半径。
        LordMaker.MakeNewLord(faction, new LordJob_DefendPoint(center, defendRadius, null, false, true), map, pawns);
        ElectronicWarfareMod.Log($"left behind: garrison {pawns.Count} x {faction.Name} ({points:F0} pts) defending base center with radius {radius}");
    }

    private static void ClearNaturalRock(Map map, CellRect rect)
    {
        rect = rect.ClipInsideMap(map);
        foreach (var cell in rect)
        {
            var edifice = cell.GetEdifice(map);
            if (edifice != null && edifice.def.building != null
                && (edifice.def.building.isNaturalRock || edifice.def.building.isResourceRock))
            {
                edifice.Destroy();
            }

            if (map.roofGrid.RoofAt(cell) is RoofDef roof && roof.isNatural)
            {
                map.roofGrid.SetRoof(cell, null);
            }
        }
    }
}
