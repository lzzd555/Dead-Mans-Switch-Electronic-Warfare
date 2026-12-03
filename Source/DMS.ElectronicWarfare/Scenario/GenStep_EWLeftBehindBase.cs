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

    /// <summary>守军刷新点距开局站位的最小距离：机库虽然补墙封闭，也别把人刷在机库门口。</summary>
    public float minDistanceFromStart = 18f;

    /// <summary>机库（开局点所在）西墙的 x 列（基地本地坐标）。DMS 布局里这列只有零星墙段与滚动门。</summary>
    public int hangarWallX = 38;

    /// <summary>补墙列的 z 范围（含两端），对应机库南北墙之间。</summary>
    public int hangarWallFromZ = 15;
    public int hangarWallToZ = 32;

    /// <summary>
    /// 物资散落半径（格）：燃料 / 钢铁 / 食物按小堆散在锚点附近，不再是整齐的两三摞。
    /// 故意不叫 scatterRadius——基类 GenStep_FFFGarrisonedStructure 有同名字段（float，默认 24，
    /// 守军刷新圈与战利品仓库矩形在用），XML 加载按名绑定，同名隐藏会让两处配置互相踩。
    /// </summary>
    public int supplyScatterRadius = 5;

    /// <summary>每小堆的数量：化合燃料 2×2 堆（共 200）、钢铁 2 锚点×3 堆（共 150）、食物屋里 2 堆 + 停机坪 2 堆（共 20）。</summary>
    public int chemfuelPerPile = 50;
    public int steelPerPile = 25;
    public int mealPerPile = 5;

    /// <summary>停机坪侧的包装食物锚点（屋里那一半用 mealCell）。</summary>
    public IntVec2 shuttleMealCell = new IntVec2(13, 15);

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

        // ⓪ 机库西面补墙：开局点必须对守军是盲区（详见 SealHangarWestFace）。
        SealHangarWestFace(map, origin);

        // 机库整屋矩形（含四面墙线）传给剧本部件：开局佣兵的允许区域。墙格也要划进去——
        // 出屋的正道是认领 + 拆墙，拆墙作业的目标格不能被允许区域拦下。
        MapGenerator.SetVar(EWLeftBehindUtility.HangarRectVar, CellRect.FromLimits(
            origin.x + hangarWallX, origin.z + hangarWallFromZ - 1,
            origin.x + hangarWallX + 8, origin.z + hangarWallToZ + 1));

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

        // ② 化合燃料（必搬）：穿梭机旁散落成 4 小堆（2 锚点 × 2 堆 × 50，共 200——起飞至少 50，够飞约 25 格）。
        foreach (var local in chemfuelCells)
        {
            EWLeftBehindUtility.SpawnScatteredStacks(ThingDefOf.Chemfuel, chemfuelPerPile, 2, Local(local), map, supplyScatterRadius);
        }

        // ③ 可选战利品：钢铁在机库里散落成 6 小堆（2 锚点 × 3 堆 × 25，共 150）；
        //    包装食物屋里一半、停机坪一半（各 2 堆 × 5，共 20）；零部件一小堆。
        foreach (var local in steelCells)
        {
            EWLeftBehindUtility.SpawnScatteredStacks(ThingDefOf.Steel, steelPerPile, 3, Local(local), map, supplyScatterRadius);
        }

        EWLeftBehindUtility.SpawnScatteredStacks(ThingDefOf.MealSurvivalPack, mealPerPile, 2, Local(mealCell), map, supplyScatterRadius);
        EWLeftBehindUtility.SpawnScatteredStacks(ThingDefOf.MealSurvivalPack, mealPerPile, 2, Local(shuttleMealCell), map, supplyScatterRadius);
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
        SpawnGarrison(map, startPos);
    }

    /// <summary>
    /// 2026-12-03 用户定稿：开局小屋（机库）不做成敌对基地的一部分——
    ///   ① 小屋不留卷帘门：范围内的滚动门（Fortified 卷帘门一系）全部拆除，原位换上与周围相同的
    ///      钢墙，西面空缺格补齐——守军没有可以寻路穿行的大开口。原有的钢制人员门保留，由②转中立，
    ///      作为玩家随时可以打开的正式出口（守军理论上也能开中立门，但他们不巡到机库门口）；
    ///   ② 整个小屋中立：范围内所有建筑（含墙体、人员门与布局自带的家什）转无派系。原版无派系建筑
    ///      默认可「认领」（BuildingProperties.claimable=true），玩家也可以认领一段墙后拆除开辟出路。
    /// 沿革：2026-12-02 曾按「补墙封库只留滚动门」处理，但门会被任何一方寻路打开（佣兵闲逛 / 加注
    /// 都会自己穿门出去送死），遂有本定稿。
    /// </summary>
    private void SealHangarWestFace(Map map, IntVec3 origin)
    {
        var roomRect = CellRect.FromLimits(
            origin.x + hangarWallX, origin.z + hangarWallFromZ - 1,
            origin.x + hangarWallX + 8, origin.z + hangarWallToZ + 1).ClipInsideMap(map);

        // ① 拆卷帘门换墙（只拆滚动门；钢制人员门留给②转中立，是玩家的正式出口）。
        var doorsReplaced = 0;
        var doors = new List<Building_Door>();
        foreach (var cell in roomRect)
        {
            if (cell.GetEdifice(map) is Building_Door door && door is Fortified.Building_RollingDoor && !doors.Contains(door))
            {
                doors.Add(door);
            }
        }
        foreach (var door in doors)
        {
            var footprint = door.OccupiedRect();
            door.Destroy();
            foreach (var cell in footprint)
            {
                if (cell.InBounds(map) && roomRect.Contains(cell) && cell.GetEdifice(map) == null)
                {
                    GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.Steel), cell, map);
                }
            }

            doorsReplaced++;
        }

        // 西面墙列的空缺格兜底补墙（布局本来就有缺口）。
        var wallsAdded = 0;
        for (var z = hangarWallFromZ - 1; z <= hangarWallToZ + 1; z++)
        {
            var cell = new IntVec3(origin.x + hangarWallX, 0, origin.z + z);
            if (!cell.InBounds(map) || cell.GetEdifice(map) != null)
            {
                continue;
            }

            GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.Steel), cell, map);
            wallsAdded++;
        }

        // ② 整屋中立：范围内所有建筑转无派系（我们补的墙本就无派系，此处主要处理布局的遗民墙与家什）。
        var neutralized = 0;
        foreach (var cell in roomRect)
        {
            var edifice = cell.GetEdifice(map);
            if (edifice != null && edifice.Faction != null)
            {
                edifice.SetFaction(null);
                neutralized++;
            }
        }

        ElectronicWarfareMod.Log(
            $"left behind: hangar sealed ({doorsReplaced} rolling door(s) replaced by walls, {wallsAdded} gap wall(s) added), {neutralized} structure cell(s) neutralized");
    }

    /// <summary>期望格不可站立时在基地矩形内就近找一格；找不到就用期望格本身（SpawnStack / SpawnCorpse 自己会 Near 落点）。</summary>
    private static IntVec3 PlaceNear(Map map, IntVec3 preferred, CellRect inside)
    {
        var cell = EWLeftBehindUtility.FindCellNear(map, preferred, 4,
            c => inside.Contains(c) && EWLeftBehindUtility.IsFreeStandableCell(map, c));
        return cell.IsValid ? cell : preferred;
    }

    private void SpawnGarrison(Map map, IntVec3 avoidStart)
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
            // 刷新点只在驻巡圈内找，且离开局站位至少 minDistanceFromStart（TryFindRandomCellNear 不查墙、
            // 不查视线，纯随机——不排除的话守军可能直接刷在机库门口甚至（补墙前）机库里面）。
            if (!CellFinder.TryFindRandomCellNear(center, map, radius, c =>
                    GenGrid.Standable(c, map)
                    && (!avoidStart.IsValid || c.DistanceTo(avoidStart) >= minDistanceFromStart), out var cell))
            {
                cell = CellFinder.RandomClosewalkCellNear(center, map, radius, null);
            }

            GenSpawn.Spawn(pawn, cell, map, Rot4.South, WipeMode.VanishOrMoveAside);
        }

        // 驻防 + 巡逻半径都用 defendRadius。此前照抄 Fortified 的 SpawnDefenders 把 defendRadius 传成了
        // wanderRadius，巡逻范围反而落到默认的 28——一圈罩进机库与停机坪，守军贴脸开局点。
        LordMaker.MakeNewLord(faction, new LordJob_DefendPoint(center, null, defendRadius, false, true), map, pawns);
        ElectronicWarfareMod.Log(
            $"left behind: garrison {pawns.Count} x {faction.Name} ({points:F0} pts) patrolling base center with radius {radius}, kept {minDistanceFromStart:F0}+ from the start cell");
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
