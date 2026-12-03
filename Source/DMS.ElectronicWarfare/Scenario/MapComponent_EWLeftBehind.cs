using Verse;

namespace DMS.ElectronicWarfare.Scenario;

/// <summary>
/// 「弃子」开局的地图侧状态：机库矩形（开局佣兵允许区域的覆盖范围）。
/// 存在地图组件而不是剧本部件的字段上——部件实例挂在 Def 上，同一进程会话里开第二局时会被
/// 原样复用，任何实例状态都会污染下一局（2026-12-03 实机教训：第二局拿到上一局残留的 mapDone，
/// 封存舱 / 幽灵 / 开局佣兵全部没生成）。地图组件随地图生灭，天然按局隔离。矩形只在开局当次使用，
/// 无需存档。
/// </summary>
public class MapComponent_EWLeftBehind : MapComponent
{
    public CellRect hangarRect;

    public MapComponent_EWLeftBehind(Map map) : base(map)
    {
    }
}
