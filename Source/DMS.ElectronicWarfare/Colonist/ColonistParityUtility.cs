using System.Collections.Generic;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Colonist;

/// <summary>
/// 殖民者化判定与基建补建。判定口径：挂 CompEWColonistParity 且为玩家阵营自由（非囚犯/非奴隶宿主）单位。
/// 基建补建的是原版只给类人单位创建的 tracker/设置——机械体天生缺这些，社交/页签/工作系统会 NRE 或空转。
/// </summary>
public static class ColonistParityUtility
{
    /// <summary>基建补建的节流键（同一单位 2500 tick 内不重复尝试）。</summary>
    private static readonly Dictionary<int, int> LastEnsureTick = new();

    public static bool IsEligible(Pawn pawn)
    {
        if (pawn == null || pawn.Destroyed || !pawn.RaceProps.IsMechanoid)
        {
            return false;
        }
        if (pawn.Faction != Faction.OfPlayer || pawn.IsPrisoner || pawn.HostFaction != null)
        {
            return false;
        }
        return pawn.GetComp<CompEWColonistParity>() != null;
    }

    /// <summary>社交互动随机发起资格（供 Patch_EWSocialGates 复核非种族条件）。</summary>
    public static bool PassesRandomInteractionConditions(Pawn p)
    {
        return !p.Downed
            && !p.InAggroMentalState
            && !p.IsInteractionBlocked(null, isInitiator: true, isRandom: true)
            && p.Faction != null
            && p.ageTracker != null
            && p.ageTracker.CurLifeStage.canInitiateSocialInteraction
            && !p.Inhumanized();
    }

    /// <summary>殖民者栏远行队条目资格（ColonistBar.CheckRecacheEntries Transpiler 的替换目标）。</summary>
    public static bool CountsAsColonistForBar(Pawn pawn)
    {
        return pawn.IsColonist || GameComponent_EWColonistParity.IsParityPawn(pawn);
    }

    /// <summary>
    /// 收集属于该 MapPawns 的殖民者化单位；无则返回 null（热路径零分配）。
    /// FreeColonists 语义含未生成但被地图持有的单位（如被搬运中），FreeColonistsSpawned 只要已生成。
    /// </summary>
    internal static List<Pawn> CollectPawnsForMap(MapPawns mapPawns, bool requireSpawned, List<Pawn> alreadyPresent)
    {
        IReadOnlyList<Pawn> parityPawns = GameComponent_EWColonistParity.ParityPawns;
        if (parityPawns.Count == 0)
        {
            return null;
        }
        List<Pawn> extra = null;
        for (int i = 0; i < parityPawns.Count; i++)
        {
            Pawn pawn = parityPawns[i];
            if (pawn == null || pawn.Dead || pawn.Destroyed)
            {
                continue;
            }
            // 防御性复核（2026-12-11）：缓存理论上只含合格单位，但跨局残留 / 外部注入曾把
            // 已销毁旧世界的单位送进这里——派系与地图判定全部重查，不合格一律拒收。
            if (!IsEligible(pawn))
            {
                continue;
            }
            Map heldMap = pawn.MapHeld;
            if (heldMap == null || heldMap.mapPawns != mapPawns)
            {
                continue;
            }
            if (requireSpawned && !pawn.Spawned)
            {
                continue;
            }
            if (alreadyPresent.Contains(pawn))
            {
                continue;
            }
            (extra ??= new List<Pawn>()).Add(pawn);
        }
        return extra;
    }

    /// <summary>
    /// OpinionOf/OpinionExplanation/SocialCard Transpiler 共用谓词：视为"有看法数据"的单位
    /// （原版硬编码 RaceProps.Humanlike 的位置替换为本方法，机械体幽灵按殖民者放行）。
    /// </summary>
    public static bool HasOpinionData(Pawn pawn)
    {
        return pawn.RaceProps.Humanlike || GameComponent_EWColonistParity.IsParityPawn(pawn);
    }

    /// <summary>
    /// 基建补建（幂等，全部判空后才动手）：
    /// interactions/story+traits/skills 记录/timetable/outfits/drugs/workSettings/信仰/社交可见性。
    /// 不做背景故事（用户明确不需要）——角色页对空背景有判空渲染。
    /// </summary>
    public static void EnsureInfrastructure(Pawn pawn)
    {
        if (!IsEligible(pawn) || pawn.Dead)
        {
            return;
        }
        int tick = Find.TickManager?.TicksGame ?? 0;
        if (LastEnsureTick.TryGetValue(pawn.thingIDNumber, out int last) && tick - last < 2500)
        {
            return;
        }
        LastEnsureTick[pawn.thingIDNumber] = tick;

        EnsureAdultAge(pawn);

        // 社交发起方：InteractionTracker（Fortified 觉醒时可能已建，判空即可）。
        if (pawn.interactions == null)
        {
            pawn.interactions = new Pawn_InteractionsTracker(pawn);
        }

        // story + traits：恋爱取向判断（RelationsUtility.AttractedToGender 直接读 story.traits）、
        // 传教/随机互动的特质查询都要求非空；无背景故事时 Childhood/Adulthood 保持 null（角色页判空渲染）。
        pawn.story ??= new Pawn_StoryTracker(pawn);
        pawn.story.traits ??= new TraitSet(pawn);

        EnsureSkillRecords(pawn);

        // 日程/指派页签（殖民者栏注入后这两个页面会列出幽灵）。
        if (pawn.timetable == null)
        {
            pawn.timetable = new Pawn_TimetableTracker(pawn);
            pawn.timetable.SetAssignment(0, TimeAssignmentDefOf.Anything);
        }
        pawn.outfits ??= new Pawn_OutfitTracker(pawn);
        pawn.drugs ??= new Pawn_DrugPolicyTracker(pawn);
        // 食物政策列（指派页）与食物搜寻路径都用 foodRestriction；机械体不进食，建空 tracker 仅为防 NRE。
        if (pawn.foodRestriction == null)
        {
            pawn.foodRestriction = new Pawn_FoodRestrictionTracker(pawn);
        }

        // 工作系统：启用并初始化优先级（全工作类型默认 3，与殖民者新入队一致）。
        if (pawn.workSettings == null)
        {
            pawn.workSettings = new Pawn_WorkSettings(pawn);
        }
        if (!pawn.workSettings.Initialized)
        {
            pawn.workSettings.EnableAndInitializeIfNotAlreadyInitialized();
        }
        SyncWorkPrioritiesToEnabledTypes(pawn);

        // 文化：分配殖民地主流信仰（已有信仰不动；与 CompEWIndependentAgent.EnsureIdeology 同口径，
        // 这里提前到入队时，供社交卡信仰显示与传教互动使用）。
        if (ModsConfig.IdeologyActive && pawn.ideo == null)
        {
            pawn.ideo = new Pawn_IdeoTracker(pawn);
        }
        if (ModsConfig.IdeologyActive && pawn.ideo != null && pawn.ideo.Ideo == null)
        {
            Ideo primary = Faction.OfPlayerSilentFail?.ideos?.PrimaryIdeo;
            if (primary != null)
            {
                pawn.ideo.SetIdeo(primary);
                // 一次性诊断：社交页的职位区（信念/职位/选择职位）以 pawn.Ideo != null 为前提，
                // 任命仪式同样要求有信仰——记一条，实机排查「为什么没有职位按钮」时可直接判定。
                ElectronicWarfareMod.Log($"colonist parity: {pawn.LabelShort} assigned colony ideology {primary.name} (enables social tab role UI and role rituals)");
            }
        }

        // 社交卡"关系人"列表要求 everSeenByPlayer，机械体不会自然获得，这里置位。
        if (pawn.relations != null && !pawn.relations.everSeenByPlayer)
        {
            pawn.relations.everSeenByPlayer = true;
        }
    }

    /// <summary>
    /// 恋爱门槛的年龄修正。原版给机械体随机 0～2500 岁（PawnGenerator：Rand.Range(0f, 2500f)），而整个恋爱/生育系统
    /// 以 16 岁为硬门槛：社交页「求爱」按钮 CanDrawTryRomance 先判 AgeBiologicalYearsFloat >= 16（不满足时连
    /// IsFreeColonist 都不会被执行到）、RomanceEligible 同样、SecondaryRomanceChanceFactor→LovinAgeFactor 对 <16 岁返回 0。
    /// 2026-12-01 实机：一只随机到 14 岁的玩家幽灵因此永远看不到求爱（概率约 14/2500）。
    /// 这里只对「玩家阵营 + 不满 16 岁」的幽灵把生物学年龄抬到 18 岁（成年曲线的满值起点），不改已成年者；
    /// 敌对阵营的幽灵不受影响（IsEligible 要求玩家阵营）。幂等。
    /// </summary>
    private const float RomanceAgeGate = 16f;

    private const float AdultAgeTarget = 18f;

    private static void EnsureAdultAge(Pawn pawn)
    {
        if (pawn.ageTracker == null || pawn.ageTracker.AgeBiologicalYearsFloat >= RomanceAgeGate)
        {
            return;
        }
        long ticks = (long)(AdultAgeTarget * 3600000f);
        pawn.ageTracker.AgeBiologicalTicks = ticks;
        if (pawn.ageTracker.AgeChronologicalTicks < ticks)
        {
            pawn.ageTracker.AgeChronologicalTicks = ticks;
        }
        ElectronicWarfareMod.Log($"colonist parity: {pawn.LabelShort} was under {RomanceAgeGate} (random mech age); raised to {AdultAgeTarget} so romance UI unlocks");
    }

    /// <summary>
    /// 补齐缺失的技能记录：RitualRoleColonist（usedSkill）、传教（Social）等处直接 GetSkill，
    /// 缺记录时原版会报错。机械体等级由 mechFixedSkillLevel 生效，这里只保证记录存在，不抬等级。
    /// </summary>
    private static void EnsureSkillRecords(Pawn pawn)
    {
        if (pawn.skills == null)
        {
            pawn.skills = new Pawn_SkillTracker(pawn);
        }
        List<SkillRecord> skills = pawn.skills.skills;
        HashSet<SkillDef> missing = null;
        foreach (SkillDef def in DefDatabase<SkillDef>.AllDefsListForReading)
        {
            bool found = false;
            for (int i = 0; i < skills.Count; i++)
            {
                if (skills[i].def == def)
                {
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                (missing ??= new HashSet<SkillDef>()).Add(def);
            }
        }
        if (missing == null)
        {
            return;
        }
        foreach (SkillDef def in missing)
        {
            skills.Add(new SkillRecord(pawn, def));
        }
        ElectronicWarfareMod.Log($"colonist parity: {pawn.LabelShort} backfilled {missing.Count} skill records");
    }

    /// <summary>
    /// 把工作优先级收敛到 race.mechEnabledWorkTypes 白名单内：
    /// 启用的给默认优先级 3，未启用的禁用。XML 侧扩白名单后这里自动跟随。
    /// </summary>
    private static void SyncWorkPrioritiesToEnabledTypes(Pawn pawn)
    {
        if (pawn.workSettings?.EverWork != true)
        {
            return;
        }
        List<WorkTypeDef> mechEnabled = pawn.RaceProps.mechEnabledWorkTypes;
        foreach (WorkTypeDef workType in DefDatabase<WorkTypeDef>.AllDefsListForReading)
        {
            bool allowed = mechEnabled != null && mechEnabled.Contains(workType);
            if (allowed)
            {
                if (!pawn.WorkTypeIsDisabled(workType) && pawn.workSettings.GetPriority(workType) == 0)
                {
                    pawn.workSettings.SetPriority(workType, 3);
                }
            }
            else if (pawn.workSettings.GetPriority(workType) > 0)
            {
                pawn.workSettings.Disable(workType);
            }
        }
    }
}
