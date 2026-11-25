using System.Reflection;
using HarmonyLib;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 光学弱点标记命中率补丁：当射击目标带有 DMS_EW_H_OpticWeaknessMark 时，
/// 将 ShotReport.factorFromTargetSize 乘以 1.5（被命中概率 +50%，同时体现在实际判定与瞄准提示中）。
/// </summary>
[HarmonyPatch(typeof(ShotReport), nameof(ShotReport.HitReportFor))]
public static class Patch_ShotReport_OpticMarker
{
    private const float MarkedHitChanceFactor = 1.5f;
    private static readonly FieldInfo TargetSizeField = AccessTools.Field(typeof(ShotReport), "factorFromTargetSize");
    private static HediffDef opticMarkDef;

    private static HediffDef OpticMarkDef =>
        opticMarkDef ??= DefDatabase<HediffDef>.GetNamedSilentFail("DMS_EW_H_OpticWeaknessMark");

    [HarmonyPostfix]
    public static void Postfix(LocalTargetInfo target, ref ShotReport __result)
    {
        if (TargetSizeField == null || target.Thing is not Pawn pawn || pawn.health?.hediffSet == null)
        {
            return;
        }
        var def = OpticMarkDef;
        if (def == null || !pawn.health.hediffSet.HasHediff(def))
        {
            return;
        }

        object boxed = __result;
        float current = (float)TargetSizeField.GetValue(boxed);
        TargetSizeField.SetValue(boxed, current * MarkedHitChanceFactor);
        __result = (ShotReport)boxed;
    }
}
