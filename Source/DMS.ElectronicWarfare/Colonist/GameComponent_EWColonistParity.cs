using System.Collections.Generic;
using Verse;
using RimWorld;
using RimWorld.Planet;

namespace DMS.ElectronicWarfare.Colonist;

/// <summary>
/// 殖民者化注册表：维护"当前按殖民者对待的玩家阵营单位"缓存（殖民者栏/社交等补丁热路径 O(1) 查询），
/// 并以延迟队列在读档安全时机补建基础设施（tracker 们）。工程首个 GameComponent。
/// 缓存由事件驱动刷新（comp 生命周期 + 每秒一次对账），不在属性 getter 里扫描全图 pawn。
/// </summary>
public class GameComponent_EWColonistParity : GameComponent
{
    /// <summary>当前地图上的活跃殖民者化单位（含已 Despawn 但未销毁的，如被装进运输舱）。</summary>
    private static readonly HashSet<Pawn> ActiveParityPawns = new();

    /// <summary>待补建基建的单位（读档期入队，ComponentTick 里择机执行）。</summary>
    private static readonly HashSet<Pawn> PendingInfrastructure = new();

    private static List<Pawn> parityPawnsCache = new();

    public GameComponent_EWColonistParity(Game game)
    {
    }

    /// <summary>
    /// 注册表用静态集合便于补丁热路径直达；换局/读档时清空后立即对账重建
    /// （读档期间的 PostSpawnSetup/PostExposeData 入队发生在此之前，会被这次清空覆盖，故这里重扫一遍）。
    /// </summary>
    public override void FinalizeInit()
    {
        ActiveParityPawns.Clear();
        PendingInfrastructure.Clear();
        Reconcile();
    }

    /// <summary>只读快照：殖民者栏等补丁遍历用。</summary>
    public static IReadOnlyList<Pawn> ParityPawns => parityPawnsCache;

    public static bool IsParityPawn(Pawn pawn)
    {
        return pawn != null && ActiveParityPawns.Contains(pawn);
    }

    /// <summary>
    /// comp 生命周期回调统一入口：登记/更新状态并按需补建。
    /// 幂等：状态没变化时零开销。
    /// </summary>
    public static void NotifyParityPawnTouched(Pawn pawn)
    {
        if (pawn == null || pawn.Destroyed || Current.Game == null)
        {
            return;
        }
        bool shouldActive = ColonistParityUtility.IsEligible(pawn);
        bool wasActive = ActiveParityPawns.Contains(pawn);
        if (shouldActive == wasActive)
        {
            return;
        }
        if (shouldActive)
        {
            ActiveParityPawns.Add(pawn);
            RebuildCache();
            QueueEnsureInfrastructure(pawn);
            ElectronicWarfareMod.Log($"colonist parity: {pawn.LabelShort} registered");
        }
        else
        {
            ActiveParityPawns.Remove(pawn);
            RebuildCache();
            ElectronicWarfareMod.Log($"colonist parity: {pawn.LabelShort} unregistered");
        }
        NotifyColonistDisplaysDirty();
    }

    /// <summary>
    /// 名单变化后让殖民者栏 / 工作页重算。这一步不能省：殖民者栏只在被标记为脏时才重建条目
    /// （ColonistBar.CheckRecacheEntries 开头的 entriesDirty 判断），而原版的标脏时机是 MapPawns 的
    /// pawn 增删通知——那一刻幽灵尚未登记（登记要等到 comp 的 tick 或转阵营之后），栏用旧名单算完
    /// 就不再重算，直到下一个 pawn 增删。2026-12-01 实机：补丁全部打上、幽灵也登记了，栏依旧是空的，
    /// 就是因为没人再通知它。只在游戏进行中调用（读档过程中 Find.ColonistBar 可能尚未就绪）。
    /// </summary>
    private static void NotifyColonistDisplaysDirty()
    {
        if (Current.ProgramState != ProgramState.Playing || Current.Game == null)
        {
            return;
        }
        Find.ColonistBar?.MarkColonistsDirty();
        MainTabWindowUtility.NotifyAllPawnTables_PawnsChanged();
    }

    public static void QueueEnsureInfrastructure(Pawn pawn)
    {
        if (pawn != null && !pawn.Destroyed)
        {
            PendingInfrastructure.Add(pawn);
        }
    }

    public override void GameComponentTick()
    {
        // 读档后延迟补建：Scribe.mode 回到 NoSide 且 pawn 已 Spawn 再执行，避免对象图未就绪。
        if (PendingInfrastructure.Count > 0 && (int)Scribe.mode == 0 && Current.ProgramState == ProgramState.Playing)
        {
            List<Pawn> ready = null;
            foreach (Pawn pawn in PendingInfrastructure)
            {
                if (pawn.Destroyed)
                {
                    continue;
                }
                if (pawn.Spawned || pawn.CarriedBy != null || pawn.IsCaravanMember())
                {
                    (ready ??= new List<Pawn>()).Add(pawn);
                }
            }
            if (ready != null)
            {
                foreach (Pawn pawn in ready)
                {
                    if (ColonistParityUtility.IsEligible(pawn))
                    {
                        ColonistParityUtility.EnsureInfrastructure(pawn);
                    }
                    PendingInfrastructure.Remove(pawn);
                }
            }
        }

        // 低频对账（每 ~3.3 秒一次）：捕捉转阵营、复活等未走 comp 钩子的状态变化。
        if (Find.TickManager != null && Find.TickManager.TicksGame % 200 == 0)
        {
            Reconcile();
        }
    }

    private static void Reconcile()
    {
        bool changed = false;

        // 清理：已销毁/已转出玩家阵营的。
        ActiveParityPawns.RemoveWhere(p =>
        {
            bool gone = p == null || p.Destroyed || !ColonistParityUtility.IsEligible(p);
            if (gone)
            {
                changed = true;
            }
            return gone;
        });

        // 发现：遍历玩家阵营pawn（量级小）。
        foreach (Map map in Find.Maps)
        {
            List<Pawn> pawns = map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer);
            foreach (Pawn pawn in pawns)
            {
                if (!ActiveParityPawns.Contains(pawn) && pawn.GetComp<CompEWColonistParity>() != null)
                {
                    ActiveParityPawns.Add(pawn);
                    QueueEnsureInfrastructure(pawn);
                    changed = true;
                }
            }
        }

        if (changed)
        {
            RebuildCache();
        }
    }

    private static void RebuildCache()
    {
        parityPawnsCache.Clear();
        parityPawnsCache.AddRange(ActiveParityPawns);
    }
}
