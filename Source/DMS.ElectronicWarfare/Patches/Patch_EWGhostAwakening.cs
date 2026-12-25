using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using DMS.ElectronicWarfare.Comps;
using Fortified;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

[HarmonyPatch]
public static class Patch_EWGhostAwakening
{
    // 保留 CompTick 的正常计时。只替换玩家幽灵周期性的失去觉醒、随机觉醒和离家处理。
    [HarmonyPrefix]
    [HarmonyPatch(typeof(CompDeadManSwitch), "TryTriggerDMS")]
    public static bool BeforeDmsCheck(CompDeadManSwitch __instance)
    {
        if (__instance.parent is not Pawn pawn || !CompEWIndependentAgent.IsPlayerGhost(pawn) || pawn.Dead)
        {
            return true;
        }
        CompEWIndependentAgent.KeepAwake(__instance);
        return false;
    }

    // 接管资格看控制组，实际带宽看 ControlledPawns。无监管者的幽灵不占用带宽。
    internal static bool HasInsufficientBandwidth(Pawn mech)
    {
        var tracker = mech.GetOverseer()?.mechanitor;
        return tracker != null && !tracker.ControlledPawns.Contains(mech);
    }

    // Fortified 对觉醒机兵无条件返回 Overseen。保留真实带宽不足，避免掩盖警报。
    [HarmonyPostfix]
    [HarmonyAfter("Fortified")]
    [HarmonyPatch(typeof(CompOverseerSubject), nameof(CompOverseerSubject.State), MethodType.Getter)]
    public static void AfterState(CompOverseerSubject __instance, ref OverseerSubjectState __result)
    {
        var pawn = __instance.Parent;
        if (CompEWIndependentAgent.IsPlayerGhost(pawn) && HasInsufficientBandwidth(pawn))
        {
            __result = OverseerSubjectState.RequiresBandwidth;
        }
    }

    [HarmonyPostfix]
    [HarmonyAfter("Fortified")]
    [HarmonyPatch(typeof(MechanitorUtility), nameof(MechanitorUtility.CanDraftMech))]
    public static void AfterCanDraft(Pawn mech, ref AcceptanceReport __result)
    {
        if (!__result.Accepted || !CompEWIndependentAgent.IsPlayerGhost(mech))
        {
            return;
        }
        if (mech.needs?.energy?.IsLowEnergySelfShutdown == true)
        {
            __result = "IsLowEnergySelfShutdown".Translate(mech.Named("PAWN"));
        }
        else if (HasInsufficientBandwidth(mech))
        {
            __result = "MechControllerInsufficientBandwidth".Translate(mech.GetOverseer().Named("PAWN"));
        }
    }
}

// 在框架选出离家对象、发信之前过滤幽灵，保留其它觉醒机兵的原有候选顺序和概率。
[HarmonyPatch(typeof(GameComponent_DMS), nameof(GameComponent_DMS.GameComponentTick))]
public static class Patch_EWGhostLeaveCandidate
{
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var find = AccessTools.Method(typeof(List<Pawn>), nameof(List<Pawn>.Find));
        var replacement = AccessTools.Method(typeof(Patch_EWGhostLeaveCandidate), nameof(FindCandidate));
        var codes = new List<CodeInstruction>(instructions);
        var matches = codes.FindAll(code => code.Calls(find));
        if (matches.Count != 1)
        {
            Log.Warning("[DMS-EW] Fortified departure candidate lookup changed; skipping candidate filter.");
            return codes;
        }
        matches[0].opcode = OpCodes.Call;
        matches[0].operand = replacement;
        return codes;
    }

    private static Pawn FindCandidate(List<Pawn> pawns, Predicate<Pawn> predicate)
    {
        return pawns.Find(pawn => !CompEWIndependentAgent.IsPlayerGhost(pawn) && predicate(pawn));
    }
}
