using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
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
}
