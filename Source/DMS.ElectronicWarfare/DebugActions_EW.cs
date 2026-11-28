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
