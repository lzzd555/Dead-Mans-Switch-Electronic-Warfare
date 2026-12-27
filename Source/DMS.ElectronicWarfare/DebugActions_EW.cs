using System.Collections.Generic;
using System.Linq;
using DMS.ElectronicWarfare.Scenario;
using Fortified;
using LudeonTK;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>
/// 开发者模式快捷生成：玩家阵营的 MG-KM "Ghost"（落点=鼠标格，生成即"觉醒"可征召，
/// 由 CompEWIndependentAgent 在 SpawnSetup 中置 woken）。用于快速测试。
/// </summary>
public static class DebugActions_EW
{
    [DebugAction("DMS-EW", "生成 Ghost（玩家阵营·已觉醒）", actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void SpawnPlayerGhost()
    {
        var request = new PawnGenerationRequest(
            PawnKindDef.Named("DMS_Mech_Ghost"),
            Faction.OfPlayer,
            PawnGenerationContext.NonPlayer,
            forceGenerateNewPawn: true,
            allowDead: false,
            allowDowned: false);
        Pawn pawn = PawnGenerator.GeneratePawn(request);
        GenSpawn.Spawn(pawn, UI.MouseCell(), Find.CurrentMap);
        CameraJumper.TryJumpAndSelect(pawn);
        Messages.Message("DMS.EW.DevSpawnedGhost".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent, false);
    }

    [DebugAction("DMS-EW", "EW 生成潜入幽灵 / Spawn infiltration Ghost", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void SpawnInfiltrationGhost()
    {
        SpawnInfiltrationGhostAt(Find.CurrentMap, UI.MouseCell());
    }

    private static void SpawnInfiltrationGhostAt(Map map, IntVec3 cell)
    {
        if (map == null || !cell.InBounds(map) || cell.Fogged(map) || !cell.Standable(map) ||
            cell.GetFirstPawn(map) != null || map.GetComponent<EWVault>()?.BlocksJump(cell) == true)
        {
            Messages.Message("DMS.EW.DevGhostInvalidCell".Translate(), MessageTypeDefOf.RejectInput, false);
            return;
        }

        // 沿用「弃子」的斗篷和满装腰带。认知干涉模块只加给这次生成的测试单位。
        var pawn = EWLeftBehindUtility.MakeSealedGhost(map);
        var module = EWInterference.DMS_EW_InterferenceModule;
        if (!EWLeftBehindUtility.SealedGhostApparel.All(name => pawn.apparel.WornApparel.Any(a => a.def.defName == name)) ||
            !ModificationInstallValidator.TryFindInstallPart(pawn, ThingDef.Named(module.defName), null,
                out var brain, out _, checkInventory: false) || brain == null)
        {
            Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);
            Messages.Message("DMS.EW.DevGhostGearFailed".Translate(), MessageTypeDefOf.RejectInput, false);
            return;
        }

        pawn.health.AddHediff(module, brain);
        pawn.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(pawn, cell, map);
        if (pawn.needs?.energy != null) pawn.needs.energy.CurLevelPercentage = 1f;
        // 原版切换征召时会重置自由射击。
        pawn.drafter.Drafted = true;
        pawn.drafter.FireAtWill = false;
        DebugTools.curTool = null;
        CameraJumper.TryJumpAndSelect(pawn);
        Messages.Message("DMS.EW.DevGhostReady".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent, false);
    }

    /// <summary>
    /// 龙骑兵驾驶 / 登乘链路的一键体检（2026-11-30）：逐项检查右键「进入维护台」与「登上载具」
    /// 依赖的每个环节，结果写日志与消息框——用于实机定位断点。
    /// </summary>
    [DebugAction("DMS-EW", "测试：检查幽灵的龙骑兵驾驶/登乘条件", actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void DiagnoseGhostBoarding()
    {
        var lines = new List<string>();

        // ① 幽灵 def 上的驾驶钥匙：本模组 ExosuitPilotMarker 为主，DMSAM 扩展为参考
        var ghostDef = ThingDef.Named("DMS_Mech_Ghost");
        bool marker = ghostDef.GetModExtension<Comps.ExosuitPilotMarker>()?.canPilot == true;
        object extension = ghostDef.modExtensions?.FirstOrDefault(e => e.GetType().FullName == "DMS_Exosuit_Patch.ExosuitPilotExtension");
        lines.Add($"Ghost def 本模组 PilotMarker: {(marker ? "在场, canPilot=true（右键与闸门放行应生效）" : "缺失（EW_GhostDragoonPilot 补丁未生效：机动龙骑兵未装？）")}");
        lines.Add($"Ghost def DMSAM ExosuitPilotExtension: {(extension == null ? "不在场（未装 AssemblyMaster，属正常——放行由本模组补丁承担）" : "在场（AssemblyMaster 兼容层也会参与）")}");

        // ② AssemblyMaster 的目标登记表是否已收录幽灵（Patch_Bay 等放行的依据）
        var initializer = GenTypes.GetTypeInAnyAssembly("DMS_Exosuit_Patch.DMS_Patch_Initializer");
        var targetDefs = initializer?.GetField("TargetDefs", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.GetValue(null) as System.Collections.IEnumerable;
        bool registered = false;
        if (targetDefs != null)
        {
            foreach (var def in targetDefs)
            {
                if (def is ThingDef td && td == ghostDef)
                {
                    registered = true;
                }
            }
        }
        lines.Add($"DMSAM TargetDefs 收录 Ghost: {(initializer == null ? "DMS_Patch_Initializer 不存在（AssemblyMaster 未装？）" : registered ? "是" : "否（钥匙是在 DMSAM 扫描之后才挂上的？）")}");

        // ③ Exosuit / Vehicles 类型是否在场（提供器转发的识别目标）
        lines.Add($"Exosuit.Building_MaintenanceBay 类型: {(GenTypes.GetTypeInAnyAssembly("Exosuit.Building_MaintenanceBay") != null ? "在场" : "缺失")}");
        lines.Add($"Vehicles.VehiclePawn 类型: {(GenTypes.GetTypeInAnyAssembly("Vehicles.VehiclePawn") != null ? "在场" : "缺失")}");

        // ④ 登乘开关与门控 def
        var agent = Find.Selector.SingleSelectedThing as Pawn;
        if (agent?.def == ghostDef || (agent != null && agent.GetComp<Comps.CompEWIndependentAgent>() != null))
        {
            lines.Add($"选中 {agent.LabelShort}: canBoardVehicles = {agent.GetComp<Comps.CompEWIndependentAgent>().Props.canBoardVehicles}");
        }
        else
        {
            lines.Add("未选中带独立作战组件的单位（canBoardVehicles 未检查，不影响龙骑兵项）");
        }
        lines.Add($"门控 def DMS_DragoonTrainingActive: {(DefDatabase<HediffDef>.GetNamedSilentFail("DMS_DragoonTrainingActive") != null ? "在场" : "缺失（AssemblyMaster 的 SyntheticPAT 层未加载）")}");
        lines.Add($"门控 def DMS_Apparel_PF3_Core: {(DefDatabase<ThingDef>.GetNamedSilentFail("DMS_Apparel_PF3_Core") != null ? "在场" : "缺失（MobileDragoon 未装）")}");

        foreach (var line in lines)
        {
            ElectronicWarfareMod.Log("boarding diag: " + line);
        }
        Messages.Message(string.Join("\\n", lines), MessageTypeDefOf.SilentInput, false);
    }

    /// <summary>
    /// 「骇入/开锁」与右键骇入的实机测试场景：在鼠标格右侧并排生成三扇门——
    /// 敌方阵营的门（机械族阵营，恒为敌对）、DMS 密封门、可骇入门（原版古代防爆门，需 Odyssey）。
    /// </summary>
    [DebugAction("DMS-EW", "测试：在鼠标处生成敌方门、密封门与可骇入门", actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void SpawnLockpickTestDoors()
    {
        var map = Find.CurrentMap;
        var root = UI.MouseCell();
        var enemy = Faction.OfMechanoids ?? Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => f.HostileTo(Faction.OfPlayer));
        var spawned = new List<string>();

        if (enemy != null)
        {
            var door = (Building_Door)GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Door), root, map);
            door.SetFaction(enemy);
            spawned.Add("enemy door (" + enemy.Name + ")");
        }

        var sealedDef = DefDatabase<ThingDef>.GetNamedSilentFail("DMS_SealedRollingDoor_Single");
        if (sealedDef != null)
        {
            GenSpawn.Spawn(ThingMaker.MakeThing(sealedDef), root + new IntVec3(2, 0, 0), map);
            spawned.Add("sealed door");
        }

        var hackableDef = DefDatabase<ThingDef>.GetNamedSilentFail("AncientBlastDoor");
        if (hackableDef != null)
        {
            GenSpawn.Spawn(ThingMaker.MakeThing(hackableDef), root + new IntVec3(4, 0, 0), map);
            spawned.Add("hackable door");
        }

        Messages.Message("[DEV] spawned: " + (spawned.Count == 0 ? "nothing (no hostile faction?)" : string.Join(", ", spawned)), new LookTargets(root, map), MessageTypeDefOf.NeutralEvent, false);
    }

    /// <summary>
    /// 「弃子」开局与「救援」技能的实机测试场景（2026-12-02）：免开新局，在鼠标格附近摆出
    /// 封存着幽灵的封存舱、空箱穿梭机、化合燃料、三样战利品与两具队友尸体——道具走与真实开局
    /// 同一套生成逻辑（EWLeftBehindUtility），可以直接验证骇入开舱、救援背人、装舱与起飞。
    /// 穿梭机需要露天，放在鼠标格东侧；其余道具围绕鼠标格。
    /// </summary>
    [DebugAction("DMS-EW", "测试：在鼠标处生成「弃子」剧本道具（封存舱·幽灵 / 空箱穿梭机 / 燃料 / 物资 / 尸体）", actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void SpawnLeftBehindProps()
    {
        var map = Find.CurrentMap;
        var root = UI.MouseCell();
        if (map == null || !root.InBounds(map))
        {
            return;
        }

        var lines = new List<string>();

        // 先放占地最大的穿梭机（须露天），再放其余道具。
        var shuttleDef = EWLeftBehindUtility.ShuttleDef;
        var shuttleCell = EWLeftBehindUtility.FindCellNear(map, root + new IntVec3(6, 0, 0), 8,
            c => EWLeftBehindUtility.IsFreeFootprint(map, c, Rot4.East, shuttleDef.Size, requireOpenSky: true));
        if (shuttleCell.IsValid)
        {
            EWLeftBehindUtility.SpawnShuttle(shuttleCell, map, Rot4.East, fuelled: false);
            lines.Add($"shuttle @ {shuttleCell}");
        }
        else
        {
            lines.Add("shuttle: no open-sky spot near the mouse cell");
        }

        var capsuleCell = EWLeftBehindUtility.FindCellNear(map, root, 6,
            c => EWLeftBehindUtility.IsFreeFootprint(map, c, Rot4.South, EWLeftBehindUtility.CapsuleDef?.Size ?? new IntVec2(1, 2), requireOpenSky: false));
        if (capsuleCell.IsValid)
        {
            EWLeftBehindUtility.SpawnSealedCapsule(EWLeftBehindUtility.MakeSealedGhost(map), capsuleCell, map, Rot4.South);
            lines.Add($"stasis capsule (sealed Ghost) @ {capsuleCell}");
        }

        EWLeftBehindUtility.SpawnStack(ThingDefOf.Chemfuel, 100, root + new IntVec3(-2, 0, 0), map);
        EWLeftBehindUtility.SpawnStack(ThingDefOf.Chemfuel, 100, root + new IntVec3(-2, 0, 1), map);
        EWLeftBehindUtility.SpawnStack(ThingDefOf.Steel, 75, root + new IntVec3(-2, 0, -1), map);
        EWLeftBehindUtility.SpawnStack(ThingDefOf.Steel, 75, root + new IntVec3(-2, 0, -2), map);
        EWLeftBehindUtility.SpawnStack(ThingDefOf.MealSurvivalPack, 20, root + new IntVec3(2, 0, 0), map);
        EWLeftBehindUtility.SpawnStack(ThingDefOf.ComponentIndustrial, 10, root + new IntVec3(2, 0, -1), map);
        lines.Add("chemfuel 2x100, steel 2x75, meals 20, components 10");

        var kinds = EWLeftBehindUtility.TeammateCorpseKinds;
        for (var i = 0; i < 2; i++)
        {
            EWLeftBehindUtility.SpawnCorpse(DefDatabase<PawnKindDef>.GetNamedSilentFail(kinds[i]), root + new IntVec3(3, 0, i == 0 ? 2 : -2), map);
        }

        lines.Add("teammate corpses x2");
        ElectronicWarfareMod.Log("left behind DEV props: " + string.Join("; ", lines));
        Messages.Message("DMS.EW.DevLeftBehindProps".Translate(), new LookTargets(root, map), MessageTypeDefOf.NeutralEvent, false);
    }

    /// <summary>「弃子」开局的受伤佣兵（玩家阵营的雇佣枪手，双腿骨裂 + 淤伤），落点 = 鼠标格。</summary>
    [DebugAction("DMS-EW", "测试：生成受伤的雇佣枪手（玩家阵营）", actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void SpawnWoundedMercenary()
    {
        var map = Find.CurrentMap;
        var kind = DefDatabase<PawnKindDef>.GetNamedSilentFail("Mercenary_Gunner");
        if (map == null || kind == null)
        {
            return;
        }

        var pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, Faction.OfPlayer, PawnGenerationContext.NonPlayer, map.Tile,
            forceGenerateNewPawn: true, allowDead: false, allowDowned: false, canGeneratePawnRelations: false));
        EWLeftBehindUtility.Wound(pawn);
        if (!GenPlace.TryPlaceThing(pawn, UI.MouseCell(), map, ThingPlaceMode.Near))
        {
            pawn.Destroy();
            return;
        }

        CameraJumper.TryJumpAndSelect(pawn);
        Messages.Message("DMS.EW.DevWoundedMerc".Translate(pawn.LabelShortCap, pawn.health.capacities.GetLevel(PawnCapacityDefOf.Moving).ToStringPercent()), pawn, MessageTypeDefOf.PositiveEvent, false);
    }

    /// <summary>
    /// 生物合成脑的实机测试辅助（2026-12-07）：原版 DEV「造成伤害」即使指定大脑，伤害也会先结算在
    /// 头壳上（外层部件先行）。本工具绕过伤害结算，直接对大脑部件挂一条真实可治疗的切口损伤——
    /// 与战斗中大脑中弹等价（意识塌陷、可医疗、可被手术替换验证）。脑 10 HP，每次 8 点，点两次即毁。
    /// </summary>
    [DebugAction("DMS-EW", "测试：对单位大脑直接施加损伤（切口 8 点）", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void DamageBrain(Pawn pawn)
    {
        var brain = pawn.health.hediffSet.GetBrain();
        if (brain == null)
        {
            Messages.Message("[DEV] " + pawn.LabelShort + " has no brain part", pawn, MessageTypeDefOf.RejectInput, false);
            return;
        }

        var injury = HediffMaker.MakeHediff(HediffDefOf.Cut, pawn, brain);
        injury.Severity = 8f;
        pawn.health.AddHediff(injury);
        Messages.Message($"[DEV] {pawn.LabelShort}: brain cut 8 ({pawn.health.summaryHealth.SummaryHealthPercent.ToStringPercent()})", pawn, MessageTypeDefOf.NeutralEvent, false);
    }

    /// <summary>
    /// 合成器官排异的实机测试（2026-12-07）：DMS_SyntheticRejection 由器官 hediff 上的
    /// Fortified.HediffGiver_RandomSilent 每 60 tick 掷骰（Hediff.cs:436 的 def 级 giver 节拍），
    /// mtbDays=40——平均 40 个游戏日才自然发作，正常游玩等不起。本工具对选中单位立即施加一次
    /// 排异（与自然触发同一 hediff、同落躯干），用于验证发作效果与神经凝胶治疗链路。
    /// </summary>
    [DebugAction("DMS-EW", "测试：立即触发选中单位的合成器官排异", actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void ForceSyntheticRejection()
    {
        var pawn = Find.Selector.SingleSelectedThing as Pawn;
        var rejection = DefDatabase<HediffDef>.GetNamedSilentFail("DMS_SyntheticRejection");
        if (pawn == null || rejection == null)
        {
            return;
        }

        // 与 giver 的 partsToAffect=Torso 同位：人体躯干即 body.corePart。
        var torso = pawn.RaceProps.body.corePart;
        pawn.health.AddHediff(HediffMaker.MakeHediff(rejection, pawn, torso), torso);
        Messages.Message($"[DEV] {pawn.LabelShort}: synthetic rejection forced on {torso.Label}", pawn, MessageTypeDefOf.NegativeHealthEvent, false);
    }

    /// <summary>
    /// 协同式识别可见性体检（2026-12-08 实机：前置完成却不在 Occultech 分页显示）。
    /// 逐环节打印探明链的真实运行时状态：def 加载（tab/类别/坐标）、原版 IsHidden、
    /// Fortified 探明框架（IsManaged/IsUndiscovered）、完成度与前置链，直接定位断点。
    /// </summary>
    [DebugAction("DMS-EW", "测试：诊断协同式识别的研究可见性", actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void DiagnoseIffVisibility()
    {
        var iff = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("DMS_EW_CooperativeIFF");
        var basis = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("DMS_EW_Basis");
        if (iff == null)
        {
            Messages.Message("[DEV] DMS_EW_CooperativeIFF def 未加载！", MessageTypeDefOf.RejectInput, false);
            return;
        }

        var lines = new List<string>
        {
            $"def: tab={iff.tab?.defName ?? "无"} category={iff.knowledgeCategory?.defName ?? "无"} pos=({iff.researchViewX},{iff.researchViewY})",
            $"vanilla: IsHidden={iff.IsHidden} hideWhen允许={Find.Storyteller.difficulty.AllowedBy(iff.hideWhen)}",
            $"探明框架: IsManaged={ResearchDiscoveryUtility.IsManaged(iff)} IsUndiscovered={ResearchDiscoveryUtility.IsUndiscovered(iff)}",
            $"完成度: IsFinished={iff.IsFinished} progress={Find.ResearchManager.GetProgress(iff)} cost={iff.Cost}",
            $"前置: PrerequisitesCompleted={iff.PrerequisitesCompleted} Basis.IsFinished={basis?.IsFinished ?? false} Basis.progress={(basis != null ? Find.ResearchManager.GetProgress(basis) : -1f)}/{basis?.Cost}",
        };
        foreach (var line in lines)
        {
            ElectronicWarfareMod.Log("IFF diag: " + line);
        }
        Messages.Message(string.Join("\\n", lines), MessageTypeDefOf.SilentInput, false);
    }

    /// <summary>协同式识别强制探明（诊断确认卡在探明环节时的解锁手段，走 Fortified 官方入口）。</summary>
    [DebugAction("DMS-EW", "测试：强制探明协同式识别", actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void ForceDiscoverIff()
    {
        var iff = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("DMS_EW_CooperativeIFF");
        if (iff == null)
        {
            return;
        }
        bool ok = ResearchDiscoveryUtility.ForceDiscover(iff, suppressLetter: false);
        Messages.Message($"[DEV] ForceDiscover({iff.defName}) = {ok}", MessageTypeDefOf.TaskCompletion, false);
    }

    /// <summary>随时在主菜单或局内预览版本更新说明窗口。</summary>
    [DebugAction("DMS-EW", "测试：打开版本更新介绍窗口", actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.Entry | AllowedGameStates.Playing)]
    private static void OpenUpdateNotesDialog()
    {
        UpdateNotes.EWUpdateNotesUtility.OpenDialog(openedAutomatically: false);
    }
}
