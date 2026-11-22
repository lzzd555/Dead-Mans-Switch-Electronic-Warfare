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
}
