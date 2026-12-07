using System.Collections.Generic;
using HarmonyLib;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 生物合成脑 20 耐久的无 EBF 回退（2026-12-07 用户定稿：20 耐久不应强制依赖 EBF 框架）。
/// 原版部件最大生命的唯一公式是 BodyPartDef.GetMaxHealth = hitPoints × HealthScale
/// （HealthScale=年龄段×种族基础），全链路没有任何 hediff 输入点——原版义体在机制上
/// 抬不高部件血量（超凡仿生臂也只有 solid+效率，无耐久字段），这正是 EBF 框架存在的
/// 原因。def 里的 EBF MaxHPAdjust comp（scaleAdjustment 1.0=+100%，10→20）仅在装了
/// EBF 时加载（MayRequire，未装则 XML 节点整体跳过）；本补丁在其缺席时兜底：对挂着
/// 生物合成脑的部件把最大生命 ×2。EBF 在位时让位，避免双重叠加。
/// </summary>
[HarmonyPatch(typeof(BodyPartDef), nameof(BodyPartDef.GetMaxHealth))]
[HarmonyPatchCategory("DMS.EW.BiosyntheticBrainHP")]
public static class Patch_EWBiosyntheticBrainHitPoints
{
    public static void Postfix(BodyPartDef __instance, Pawn pawn, ref float __result)
    {
        // EBF 在位时其 MaxHPAdjust comp 已按 def 生效（scaleAdjustment 1.0），此处让位防双重叠加。
        if (ModsConfig.IsActive("V1024.EBFramework") || pawn?.health?.hediffSet?.hediffs == null)
        {
            return;
        }

        List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
        for (int i = 0; i < hediffs.Count; i++)
        {
            if (hediffs[i].def.defName == "DMS_EW_BiosyntheticBrain"
                && hediffs[i].Part != null
                && hediffs[i].Part.def == __instance)
            {
                __result *= 2f;
                return;
            }
        }
    }
}
