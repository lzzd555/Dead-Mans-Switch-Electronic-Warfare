using System;
using System.Collections.Generic;
using System.Linq;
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

    /// <summary>MapGenerator 变量名：生成步骤写入，剧本部件读取。</summary>
    public const string StartCellVar = "DMS_EW_LeftBehind_StartCell";
    public const string CapsuleCellVar = "DMS_EW_LeftBehind_CapsuleCell";
    public const string ShuttleCenterVar = "DMS_EW_LeftBehind_ShuttleCenter";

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
    /// 生成玩家阵营的穿梭机。空箱时把出厂燃料放干——原版 CompRefuelable 在登场时按目标油位加满，
    /// 这里放光后 ShouldAutoRefuelNow 成立，未征召的搬运工会自动去加注（加注本身没有单位种类门槛）。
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
        shuttle.SetFaction(Faction.OfPlayer);

        if (!fuelled)
        {
            var refuelable = shuttle.TryGetComp<CompRefuelable>();
            if (refuelable != null)
            {
                refuelable.ConsumeFuel(refuelable.Fuel);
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
    /// 开局佣兵的伤势：双腿骨裂（Crack）+ 躯干与一臂淤伤（Bruise）。两种伤都不出血（InjuryBase 没有 bleedRate），
    /// 所以开局稳定、不会流血致死，也不会感染；骨裂按部位生命的 55% 给严重度，移速与意识都被压下来但不会倒地。
    /// 伤完若仍倒地（体型/健康缩放导致），撤掉一条腿的骨裂——单人倒地既没法启动封存舱，原版也直接判负。
    /// </summary>
    public static void Wound(Pawn pawn)
    {
        if (pawn?.health == null || pawn.RaceProps?.body == null)
        {
            return;
        }

        var crack = DefDatabase<HediffDef>.GetNamedSilentFail("Crack");
        var bruise = DefDatabase<HediffDef>.GetNamedSilentFail("Bruise");
        if (crack == null || bruise == null)
        {
            return;
        }

        var parts = pawn.RaceProps.body.AllParts;
        var legs = parts.Where(p => p.def == BodyPartDefOf.Leg).ToList();
        var legInjuries = new List<Hediff>();
        foreach (var leg in legs)
        {
            var injury = AddInjury(pawn, crack, leg, 0.55f);
            if (injury != null)
            {
                legInjuries.Add(injury);
            }
        }

        AddInjury(pawn, bruise, parts.FirstOrDefault(p => p.def == BodyPartDefOf.Torso), 0.2f);
        AddInjury(pawn, bruise, parts.FirstOrDefault(p => p.def == BodyPartDefOf.Arm), 0.2f);

        if (pawn.Downed && legInjuries.Count > 0)
        {
            // 兜底：撤掉最后一条腿的骨裂，保证开局单位站得起来。
            pawn.health.RemoveHediff(legInjuries[legInjuries.Count - 1]);
            legInjuries.RemoveAt(legInjuries.Count - 1);
        }

        ElectronicWarfareMod.Log($"left behind: {pawn.LabelShort} wounded (leg cracks kept {legInjuries.Count}/{legs.Count}, downed={pawn.Downed}, moving={pawn.health.capacities.GetLevel(PawnCapacityDefOf.Moving):F2})");
    }

    private static Hediff AddInjury(Pawn pawn, HediffDef def, BodyPartRecord part, float healthFraction)
    {
        if (part == null || pawn.health.hediffSet.PartIsMissing(part))
        {
            return null;
        }

        var hediff = HediffMaker.MakeHediff(def, pawn, part);
        hediff.Severity = part.def.GetMaxHealth(pawn) * healthFraction;
        pawn.health.AddHediff(hediff, part);
        return hediff;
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
