using System;
using DMS.ElectronicWarfare.Buildings;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Scenario;

/// <summary>
/// 「弃子」开局共用的生成逻辑：地图生成步骤（GenStep_EWLeftBehindBase）与 DEV 调试动作都从这里取，
/// 保证测试道具与真实开局一致。坐标均由调用方给出，这里只负责「造出来、放下去」。
/// </summary>
public static class EWLeftBehindUtility
{
    public const string GhostKindDefName = "DMS_Mech_Ghost";
    public const string CapsuleDefName = "DMS_EW_StasisCapsule";
    public const string LegacyFactionDefName = "DMS_Legacy";

    /// <summary>DMS Core 的玩家穿梭机（Odyssey 门控）；缺失时退回原版乘客穿梭机。</summary>
    public const string ShuttleDefName = "DMS_Shuttle_Player";
    public const string FallbackShuttleDefName = "PassengerShuttle";

    public const string CloakDefName = "DMS_EW_Apparel_StealthCloak";
    public const string BeltDefName = "DMS_EW_Belt_ElectroFear";

    /// <summary>DMS 布局自带的货运电梯（骇入后通往地下库的传送门）——开局图没有地下库，是个死井，须拆。</summary>
    public const string VaultElevatorDefName = "DMS_VaultElevator";

    /// <summary>DMS 后勤终端（2026-12-08 用户定稿）：玩家单位交互呼叫，83~167 秒后货车浮上来送 2~4 份随机物资，共 2~4 车。</summary>
    public const string LogisticTerminalDefName = "DMS_LogisticTerminal";

    /// <summary>开局佣兵的固定伤势（意识 / 移动上限 50%，2 天消退）。</summary>
    public const string GraveInjuryHediffDefName = "DMS_EW_H_GraveInjury";

    /// <summary>MapGenerator 变量名：生成步骤写入，剧本部件读取。</summary>
    public const string StartCellVar = "DMS_EW_LeftBehind_StartCell";
    public const string CapsuleCellVar = "DMS_EW_LeftBehind_CapsuleCell";
    public const string ShuttleCenterVar = "DMS_EW_LeftBehind_ShuttleCenter";
    public const string HangarRectVar = "DMS_EW_LeftBehind_HangarRect";

    /// <summary>封存舱里幽灵的穿戴（先腰带后斗篷，层位不重叠）。</summary>
    public static readonly string[] SealedGhostApparel = { BeltDefName, CloakDefName };

    /// <summary>小队队友的兵种（原版 Core），用于尸体。</summary>
    public static readonly string[] TeammateCorpseKinds =
    {
        "Mercenary_Sniper",
        "Mercenary_Slasher",
        "Mercenary_Heavy",
        "Mercenary_Gunner",
    };

    public static ThingDef ShuttleDef
    {
        get
        {
            return DefDatabase<ThingDef>.GetNamedSilentFail(ShuttleDefName)
                ?? DefDatabase<ThingDef>.GetNamedSilentFail(FallbackShuttleDefName);
        }
    }

    public static ThingDef CapsuleDef => DefDatabase<ThingDef>.GetNamedSilentFail(CapsuleDefName);

    public static Faction FindLegacyFaction()
    {
        var def = DefDatabase<FactionDef>.GetNamedSilentFail(LegacyFactionDefName);
        return def == null ? null : Find.FactionManager.FirstFactionOfDef(def);
    }

    /// <summary>
    /// 生成封存中的幽灵：无派系（无派系的机械体不与任何一方敌对，守军不会动它），
    /// 穿战术隐身斗篷与电子惊惧腰带，未登场。技能由 PawnKindDef 的 abilities 随生成发放。
    /// </summary>
    public static Pawn MakeSealedGhost(Map map)
    {
        var kind = PawnKindDef.Named(GhostKindDefName);
        var pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, null, PawnGenerationContext.NonPlayer, map.Tile,
            forceGenerateNewPawn: true, allowDead: false, allowDowned: false,
            canGeneratePawnRelations: false, worldPawnFactionDoesntMatter: true));

        foreach (var defName in SealedGhostApparel)
        {
            var def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                ElectronicWarfareMod.Log($"left behind: apparel {defName} is missing, the sealed Ghost goes without it");
                continue;
            }

            // 原版 PawnApparelGenerator 的做法：ThingMaker 造出 Apparel 再 Wear（不丢替换件）。
            pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(def), dropReplacedApparel: false);
        }

        return pawn;
    }

    /// <summary>把 occupant 封进 cell 处的封存舱。占位由调用方保证。</summary>
    public static Building_EWStasisCapsule SpawnSealedCapsule(Pawn occupant, IntVec3 cell, Map map, Rot4 rot)
    {
        if (CapsuleDef == null || occupant == null)
        {
            return null;
        }

        var capsule = (Building_EWStasisCapsule)ThingMaker.MakeThing(CapsuleDef);
        GenSpawn.Spawn(capsule, cell, map, rot);
        capsule.Seal(occupant);
        return capsule;
    }

    /// <summary>
    /// 生成穿梭机（用户设计 2026-12-03 定稿）：开局**无派系中立**——不属于玩家，没有任何「占用」：
    /// 不挂加注需求（空箱放干出厂燃料 + 关自动加注），也不进殖民者建筑清单。玩家可以随时用「认领」
    /// 设计器接管（def 未关 claimable）；骇开封存舱（幽灵苏醒）时 Building_EWStasisCapsule.
    /// OnHacked 也会自动接管并打开自动加注，转移工作从那一刻开始。
    /// </summary>
    public static Building SpawnShuttle(IntVec3 center, Map map, Rot4 rot, bool fuelled)
    {
        var def = ShuttleDef;
        if (def == null)
        {
            Log.Warning("[DMS-EW] left behind: no shuttle ThingDef (need Odyssey or DMS Core); shuttle skipped.");
            return null;
        }

        var shuttle = (Building)ThingMaker.MakeThing(def);
        GenSpawn.Spawn(shuttle, center, map, rot);

        if (!fuelled)
        {
            var refuelable = shuttle.TryGetComp<CompRefuelable>();
            if (refuelable != null)
            {
                refuelable.ConsumeFuel(refuelable.Fuel);
                refuelable.allowAutoRefuel = false;
            }
        }

        return shuttle;
    }

    /// <summary>在 near 附近放下一堆物资（未禁用，搬运工会去搬）。</summary>
    public static Thing SpawnStack(ThingDef def, int count, IntVec3 near, Map map)
    {
        if (def == null)
        {
            return null;
        }

        var thing = ThingMaker.MakeThing(def);
        thing.stackCount = Mathf.Min(count, def.stackLimit);
        return GenPlace.TryPlaceThing(thing, near, map, ThingPlaceMode.Near) ? thing : null;
    }

    /// <summary>
    /// 把物资散落成若干小堆（用户设计 2026-12-03）：不再是整齐的一两摞，而是逃跑时慌乱丢下的样子——
    /// 每堆在锚点 radius 格内随机落点，SpawnStack 自己还会再 Near 兜底。
    /// </summary>
    public static void SpawnScatteredStacks(ThingDef def, int perPile, int piles, IntVec3 near, Map map, int radius)
    {
        if (def == null)
        {
            return;
        }

        for (var i = 0; i < piles; i++)
        {
            var cell = CellFinder.RandomClosewalkCellNear(near, map, radius, null);
            if (!cell.IsValid)
            {
                cell = near;
            }

            SpawnStack(def, perPile, cell, map);
        }
    }

    /// <summary>
    /// 原版「散布洞穴杂物」的同款配方：forceDead 让生成器自己 Kill 并登记到 WorldPawns
    /// （Corpse 的内部单位按引用存档，不登记读档会丢），装备留在尸体上；不生成亲缘关系。
    /// </summary>
    public static Corpse SpawnCorpse(PawnKindDef kind, IntVec3 near, Map map)
    {
        if (kind == null)
        {
            return null;
        }

        var pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, null, PawnGenerationContext.NonPlayer, map.Tile,
            forceGenerateNewPawn: true, allowDead: true,
            canGeneratePawnRelations: false, worldPawnFactionDoesntMatter: true, forceDead: true));
        if (!pawn.Dead)
        {
            pawn.Kill(null, null);
        }

        if (pawn.relations != null)
        {
            pawn.relations.hidePawnRelations = true;
        }

        var corpse = pawn.Corpse;
        if (corpse == null)
        {
            ElectronicWarfareMod.Log($"left behind: no corpse for {kind.defName}, skipped");
            return null;
        }

        return GenPlace.TryPlaceThing(corpse, near, map, ThingPlaceMode.Near) ? corpse : null;
    }

    /// <summary>
    /// 开局佣兵的伤势（2026-12-02 改版，应用户要求）：挂固定 hediff「身受重伤」——意识与移动上限各 50%，
    /// 2 天（120000 ticks）后自行消退；无疼痛、不可治疗。取代初版的随机 Crack/Bruise：随机伤口叠加
    /// 疼痛不可控，容易把开局单位直接疼倒（首次实机日志里就有候选者差点倒地）；意识 0.5 远高于倒地
    /// 阈值，本方案下开局单位必然站得住。
    /// </summary>
    public static void Wound(Pawn pawn)
    {
        if (pawn?.health == null)
        {
            return;
        }

        var def = DefDatabase<HediffDef>.GetNamedSilentFail(GraveInjuryHediffDefName);
        if (def == null)
        {
            ElectronicWarfareMod.Log($"left behind: hediff {GraveInjuryHediffDefName} is missing, the starter goes unwounded");
            return;
        }

        var hediff = HediffMaker.MakeHediff(def, pawn);
        hediff.Severity = 1f;
        pawn.health.AddHediff(hediff);
        ElectronicWarfareMod.Log($"left behind: {pawn.LabelShort} gravely wounded (consciousness/moving capped at 50%, 2 days, downed={pawn.Downed})");
    }

    /// <summary>在期望格附近按方环向外找第一个满足条件的格；找不到返回 Invalid。</summary>
    public static IntVec3 FindCellNear(Map map, IntVec3 preferred, int maxRadius, Predicate<IntVec3> valid)
    {
        if (!preferred.InBounds(map))
        {
            return IntVec3.Invalid;
        }

        if (valid(preferred))
        {
            return preferred;
        }

        for (var radius = 1; radius <= maxRadius; radius++)
        {
            for (var dx = -radius; dx <= radius; dx++)
            {
                for (var dz = -radius; dz <= radius; dz++)
                {
                    if (Mathf.Abs(dx) != radius && Mathf.Abs(dz) != radius)
                    {
                        continue;
                    }

                    var cell = preferred + new IntVec3(dx, 0, dz);
                    if (cell.InBounds(map) && valid(cell))
                    {
                        return cell;
                    }
                }
            }
        }

        return IntVec3.Invalid;
    }

    /// <summary>1×1 摆件的落点：在场内、可站立、没有建筑也没有单位。</summary>
    public static bool IsFreeStandableCell(Map map, IntVec3 cell)
    {
        return cell.InBounds(map)
            && GenGrid.Standable(cell, map)
            && cell.GetEdifice(map) == null
            && cell.GetFirstPawn(map) == null;
    }

    /// <summary>建筑（含多格）的落点：占地每格可站立、没有地基 / 建筑 / 单位；可要求露天（穿梭机不能在屋顶下起飞）。</summary>
    public static bool IsFreeFootprint(Map map, IntVec3 center, Rot4 rot, IntVec2 size, bool requireOpenSky)
    {
        if (!center.InBounds(map))
        {
            return false;
        }

        foreach (var cell in GenAdj.OccupiedRect(center, rot, size))
        {
            if (!cell.InBounds(map) || !GenGrid.Standable(cell, map) || cell.GetFirstPawn(map) != null)
            {
                return false;
            }

            if (requireOpenSky && cell.Roofed(map))
            {
                return false;
            }
        }

        return true;
    }
}
