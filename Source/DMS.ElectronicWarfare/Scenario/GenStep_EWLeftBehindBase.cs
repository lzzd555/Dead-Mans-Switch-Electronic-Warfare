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

    /// <summary>
    /// 固定哨位（2026-12-09 用户定稿，同日改稿）：叠加在随机守军（garrisonPoints）之上的指定兵种哨兵，
    /// 出生位置固定、行为不固定——与随机守军并入同一个驻巡组（DefendPoint 基地中心 + defendRadius）。
    /// </summary>
    public class FixedSentinel
    {
        public string kindDef;
        public IntVec2 cell;
    }

    public List<FixedSentinel> fixedSentinels = new List<FixedSentinel>();

    /// <summary>机库（开局点所在）西墙的 x 列（基地本地坐标）。DMS 布局里这列只有零星墙段与滚动门。</summary>
    public int hangarWallX = 38;

    /// <summary>补墙列的 z 范围（含两端），对应机库南北墙之间。</summary>
    public int hangarWallFromZ = 15;
    public int hangarWallToZ = 32;

    /// <summary>
    /// 房间内物资散布半径（格）：份额落点附近小散开，保留「慌乱丢下」的小堆观感。
    /// 故意不叫 scatterRadius——基类 GenStep_FFFGarrisonedStructure 有同名字段（float，默认 24，
    /// 守军刷新圈与战利品仓库矩形在用），XML 加载按名绑定，同名隐藏会让两处配置互相踩。
    /// </summary>
    public int roomScatterRadius = 2;

    /// <summary>分撒物资总量（2026-12-08 用户定稿：均匀散进基地各个房间，不再锚定停机坪 / 机库 / 仓库三处）。
    /// 化合燃料 200（起飞至少 50，够飞约 25 格）、钢铁 300、包装食物 20（机库保底先扣）、零部件 20。</summary>
    public int chemfuelTotal = 200;
    public int steelTotal = 300;
    public int mealTotal = 20;
    public int componentTotal = 20;

    /// <summary>固定堆大小（2026-12-09 用户定稿）：钢铁每堆 30、零部件每堆 5，堆在各房间间轮转分布；
    /// 燃料与食物保持按房间份额自动分堆（perPile=0）。</summary>
    public int steelPerPile = 30;
    public int componentPerPile = 5;

    /// <summary>机库（初始小屋）保底食物：hangarMealPiles 堆 × hangarMealPerPile，从 mealTotal 里出。</summary>
    public int hangarMealPiles = 2;
    public int hangarMealPerPile = 5;

    /// <summary>参与分撒的房间最小格数（滤掉壁龛 / 管道间）。</summary>
    public int minRoomCellCount = 6;

    /// <summary>穿梭机中心（朝东，占地 5×3），须露天。</summary>
    public IntVec2 shuttleCell = new IntVec2(15, 16);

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

        // ⓪½ 货运电梯换后勤终端（2026-12-08 用户定稿）：布局自带的 DMS_VaultElevator 是通往地下库的
        // 传送门，开局图没有地下库，只是个开不了的死井；原位换成 DMS 后勤终端——玩家单位交互呼叫，
        // 过一会儿货车浮上来送一箱随机物资（共 2~4 车）。
        ReplaceElevatorWithLogisticTerminal(map, inside);

        // 机库整屋矩形（含四面墙线）传给剧本部件：开局佣兵的允许区域。墙格也要划进去——
        // 出屋的正道是认领 + 拆墙，拆墙作业的目标格不能被允许区域拦下。
        var hangarRect = CellRect.FromLimits(
            origin.x + hangarWallX, origin.z + hangarWallFromZ - 1,
            origin.x + hangarWallX + 8, origin.z + hangarWallToZ + 1);
        MapGenerator.SetVar(EWLeftBehindUtility.HangarRectVar, hangarRect);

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

        // ②③ 物资分撒（2026-12-08 用户定稿）：燃料 / 钢铁 / 食物（机库保底之外）/ 零部件均匀散进基地
        //    各个房间——每房间一份就近小散开；机库（初始小屋）另外保底一部分食物。
        SpreadSuppliesAcrossRooms(map, inside, hangarRect);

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

        // ⑥ 守军 + 固定哨位（叠加；哨位出生点固定，行为与随机组一同驻巡）。
        SpawnGarrison(map, startPos, SpawnFixedSentinels(map, inside, origin));
    }

    /// <summary>
    /// 固定哨位：按配置表生成指定兵种放在指定本地坐标（附近找可用格兜底），返回 pawn 列表
    /// 供并入 SpawnGarrison 的驻巡组——哨位只固定「生在哪」，巡逻行为与随机守军一致。
    /// 与 SpawnGarrison 同序解析派系。
    /// </summary>
    private List<Pawn> SpawnFixedSentinels(Map map, CellRect inside, IntVec3 origin)
    {
        var sentinels = new List<Pawn>();
        if (fixedSentinels.Count == 0)
        {
            return sentinels;
        }

        var faction = forcedFaction != null ? Find.FactionManager.FirstFactionOfDef(forcedFaction) : map.ParentFaction;
        if (faction == null)
        {
            Log.Warning("[DMS-EW] left behind: no faction for the fixed sentinels; skipped.");
            return sentinels;
        }

        foreach (var sentinel in fixedSentinels)
        {
            var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(sentinel.kindDef);
            if (kind == null)
            {
                ElectronicWarfareMod.Log($"left behind: fixed sentinel kind {sentinel.kindDef} is missing, skipped");
                continue;
            }

            var wanted = new IntVec3(origin.x + sentinel.cell.x, 0, origin.z + sentinel.cell.z);
            var pos = EWLeftBehindUtility.FindCellNear(map, wanted, 6,
                c => inside.Contains(c) && GenGrid.Standable(c, map) && c.GetFirstPawn(map) == null);
            if (!pos.IsValid)
            {
                ElectronicWarfareMod.Log($"left behind: fixed sentinel {sentinel.kindDef} could not find a cell near ({sentinel.cell.x},{sentinel.cell.z}), skipped");
                continue;
            }

            var pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction, PawnGenerationContext.NonPlayer, map.Tile,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, worldPawnFactionDoesntMatter: true));
            GenSpawn.Spawn(pawn, pos, map, Rot4.South, WipeMode.VanishOrMoveAside);
            sentinels.Add(pawn);
            ElectronicWarfareMod.Log(
                $"left behind: fixed sentinel {sentinel.kindDef} posted at ({pos.x - origin.x},{pos.z - origin.z}) (wanted ({sentinel.cell.x},{sentinel.cell.z})), joining the patrol");
        }

        return sentinels;
    }

    /// <summary>
    /// 布局自带的货运电梯（DMS_VaultElevator，通往地下库的传送门）在开局图上是个开不了的死井：
    /// 拆掉，原位换 DMS 后勤终端（DMS_LogisticTerminal，4×4 不可旋转）——玩家单位交互呼叫，
    /// 83~167 秒后货车从井口浮上来送 2~4 份随机物资，共 2~4 车。终端自造自带无派系。
    /// </summary>
    private static void ReplaceElevatorWithLogisticTerminal(Map map, CellRect inside)
    {
        Building elevator = null;
        foreach (var cell in inside)
        {
            if (cell.GetEdifice(map) is Building b && b.def.defName == EWLeftBehindUtility.VaultElevatorDefName)
            {
                elevator = b;
                break;
            }
        }

        if (elevator == null)
        {
            ElectronicWarfareMod.Log($"left behind: no {EWLeftBehindUtility.VaultElevatorDefName} found in the base; logistic terminal skipped.");
            return;
        }

        var center = elevator.OccupiedRect().CenterCell;
        // 2026-12-09 实机教训：电梯 def 标了 destroyable=false，Destroy 只会红字「Tried to destroy
        // non-destroyable thing」且拒绝执行（电梯原地留着、终端叠在旁边）。生成器内移除建筑用
        // DeSpawn——只把东西撤出地图，不走销毁校验与销毁通知；生成期电梯是空容器，无孤儿物品风险。
        elevator.DeSpawn(DestroyMode.Vanish);

        var terminalDef = DefDatabase<ThingDef>.GetNamedSilentFail(EWLeftBehindUtility.LogisticTerminalDefName);
        if (terminalDef == null)
        {
            Log.Warning($"[DMS-EW] left behind: {EWLeftBehindUtility.LogisticTerminalDefName} is missing (need DMS Core); the elevator is gone and nothing replaces it.");
            return;
        }

        var pos = EWLeftBehindUtility.FindCellNear(map, center, 4,
            c => inside.Contains(c) && EWLeftBehindUtility.IsFreeFootprint(map, c, Rot4.North, terminalDef.Size, requireOpenSky: false));
        if (!pos.IsValid)
        {
            pos = center;
        }

        var terminal = (Building)ThingMaker.MakeThing(terminalDef);
        GenSpawn.Spawn(terminal, pos, map, Rot4.North);
        FFF_StructureUtility.ReserveUsedRect(map, terminal.OccupiedRect(), 1);
        ElectronicWarfareMod.Log($"left behind: vault elevator replaced by logistic terminal at ({pos.x},{pos.z})");
    }

    /// <summary>
    /// 物资按房间分撒（2026-12-08 用户定稿）：收集基地矩形内整房包含的合围房间（滤掉太小的隔间、
    /// 连通基地外的院落自动出局——它们的 Room 会延伸到基地外；机库另行保底食物），
    /// 四类物资各按总量均分成房间数份，每房间随机落点、roomScatterRadius 内小散开（超堆叠上限拆堆）。
    /// </summary>
    private void SpreadSuppliesAcrossRooms(Map map, CellRect inside, CellRect hangarRect)
    {
        var rooms = new List<Room>();
        var seen = new HashSet<Room>();
        hangarRect = hangarRect.ClipInsideMap(map);

        // 生成期间 region/room 尚未构建（原版在 FinalizeInit 才统一重建，且 updater 平时禁用）：
        // 临时开启、手动重建一次供房间枚举使用；原版收尾仍会 SetAllDirty + 全量重建，这里只是多花一次功。
        var updater = map.regionAndRoomUpdater;
        var updaterWasEnabled = updater.Enabled;
        updater.Enabled = true;
        try
        {
            updater.RebuildAllRegionsAndRooms();

            foreach (var cell in inside)
            {
                if (!GenGrid.Standable(cell, map))
                {
                    continue;
                }

                var room = RegionAndRoomQuery.RoomAt(cell, map);
                if (room == null || !room.ProperRoom || !seen.Add(room))
                {
                    continue;
                }

                if (room.CellCount < minRoomCellCount || !room.Cells.All(inside.Contains))
                {
                    continue;
                }

                // 机库不参与均分：保底食物另放（见下），避免开局单位足不出屋就白拿一份。
                if (room.Cells.Any(hangarRect.Contains))
                {
                    continue;
                }

                rooms.Add(room);
            }
        }
        finally
        {
            updater.Enabled = updaterWasEnabled;
        }

        // 机库保底食物：屋里随机格散成小堆。
        var hangarAnchor = RandomStandableCellIn(hangarRect.Cells, map) ?? hangarRect.CenterCell;
        EWLeftBehindUtility.SpawnScatteredStacks(ThingDefOf.MealSurvivalPack, hangarMealPerPile, hangarMealPiles, hangarAnchor, map, roomScatterRadius);

        if (rooms.Count == 0)
        {
            Log.Warning("[DMS-EW] left behind: no rooms qualified for supply spread; only the hangar meals were placed.");
            return;
        }

        // 顺序随机化：哪类物资落哪个房间不该每次开局都一样。
        rooms = rooms.OrderBy(_ => Rand.Int).ToList();
        DistributeAcrossRooms(ThingDefOf.Chemfuel, chemfuelTotal, 0, rooms, map);
        DistributeAcrossRooms(ThingDefOf.Steel, steelTotal, steelPerPile, rooms, map);
        DistributeAcrossRooms(ThingDefOf.MealSurvivalPack, Mathf.Max(0, mealTotal - hangarMealPiles * hangarMealPerPile), 0, rooms, map);
        DistributeAcrossRooms(ThingDefOf.ComponentIndustrial, componentTotal, componentPerPile, rooms, map);
        ElectronicWarfareMod.Log(
            $"left behind: supplies spread over {rooms.Count} room(s) (chemfuel {chemfuelTotal}, steel {steelTotal}, meals {mealTotal} incl. {hangarMealPiles * hangarMealPerPile} hangar, components {componentTotal})");
    }

    /// <summary>
    /// 一种物资分到各房间：perPile &gt; 0 时按固定堆大小逐堆轮转分给各房间（300 钢 → 10 堆 × 30，
    /// 房间不够就让后面的房间多接几堆）；perPile = 0 时按房间份额（向上取整均分）。
    /// 房间内随机落点小散开；份额超堆叠上限自动拆堆（SpawnStack 会把超限数量整个截断丢弃）。
    /// </summary>
    private void DistributeAcrossRooms(ThingDef def, int total, int perPile, List<Room> rooms, Map map)
    {
        if (def == null || total <= 0)
        {
            return;
        }

        if (perPile > 0)
        {
            // 固定堆大小：逐堆轮转分给各房间（房间数少于堆数时从第一个房间继续接），
            // 每堆各自随机落点——同房间的多堆也散在屋里不同角落。
            var placed = 0;
            for (var left = total; left > 0; left -= perPile)
            {
                var pile = Mathf.Min(perPile, left);
                var anchor = RandomStandableCellIn(rooms[placed % rooms.Count].Cells, map);
                if (anchor.HasValue)
                {
                    EWLeftBehindUtility.SpawnScatteredStacks(def, pile, 1, anchor.Value, map, roomScatterRadius);
                }

                placed++;
            }

            return;
        }

        var perRoom = Mathf.CeilToInt((float)total / rooms.Count);
        var remaining = total;
        foreach (var room in rooms)
        {
            var share = Mathf.Min(perRoom, remaining);
            if (share <= 0)
            {
                break;
            }

            remaining -= share;
            var anchor = RandomStandableCellIn(room.Cells, map);
            if (!anchor.HasValue)
            {
                continue;
            }

            // 拆堆：超 stackLimit 的份额分多堆放（SpawnStack 会把超限数量整个截断丢弃）。
            var left = share;
            while (left > 0)
            {
                var pile = Mathf.Min(left, def.stackLimit);
                EWLeftBehindUtility.SpawnScatteredStacks(def, pile, 1, anchor.Value, map, roomScatterRadius);
                left -= pile;
            }
        }

        if (remaining > 0)
        {
            ElectronicWarfareMod.Log($"left behind: {def.defName}: {remaining} of {total} could not be placed (no standable cell in some rooms)");
        }
    }

    /// <summary>格子集合里随机挑一个可站立格（物资落点；具体能否放置由 SpawnScatteredStacks 的 Near 兜底）。</summary>
    private static IntVec3? RandomStandableCellIn(IEnumerable<IntVec3> cells, Map map)
    {
        var candidates = cells.Where(c => c.InBounds(map) && GenGrid.Standable(c, map)).ToList();
        return candidates.Count == 0 ? null : candidates[Rand.Range(0, candidates.Count)];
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

    private void SpawnGarrison(Map map, IntVec3 avoidStart, List<Pawn> fixedSentinels)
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

        // 固定哨位已在自己出生点 Spawn 完毕，这里只并入编组——放在刷点循环之后，
        // 免得哨位被当成随机守军重新找点搬家。
        var sentinels = fixedSentinels ?? new List<Pawn>();
        pawns.AddRange(sentinels);
        if (pawns.Count == 0)
        {
            return;
        }

        // 驻防 + 巡逻半径都用 defendRadius。此前照抄 Fortified 的 SpawnDefenders 把 defendRadius 传成了
        // wanderRadius，巡逻范围反而落到默认的 28——一圈罩进机库与停机坪，守军贴脸开局点。
        LordMaker.MakeNewLord(faction, new LordJob_DefendPoint(center, null, defendRadius, false, true), map, pawns);
        ElectronicWarfareMod.Log(
            $"left behind: garrison {pawns.Count} x {faction.Name} ({points:F0} pts + {sentinels.Count} fixed sentinel(s)) patrolling base center with radius {radius}, kept {minDistanceFromStart:F0}+ from the start cell");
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
