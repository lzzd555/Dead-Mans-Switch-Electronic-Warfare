using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 战术隐身斗篷破隐时机：原版与 CE 都在实际发射/挥击时调用 Pawn.Notify_UsedVerb
/// （且早于遍历 hediffSet 的 Pawn_HealthTracker.Notify_UsedVerb，可安全移除隐形 Hediff）。
/// 瞄准阶段（Stance_Warmup）不再提前破隐，改在真正开火的这一 tick 立即清零重构进度并退出隐身。
/// </summary>
[HarmonyPatch(typeof(Pawn), nameof(Pawn.Notify_UsedVerb), new[] { typeof(Pawn), typeof(Verb) })]
public static class Patch_Pawn_NotifyUsedVerb_Cloak
{
    [HarmonyPostfix]
    public static void Postfix(Pawn __instance, Pawn pawn, Verb verb)
    {
        Pawn wearer = __instance ?? pawn;
        var wornApparel = wearer?.apparel?.WornApparel;
        if (wornApparel == null)
        {
            return;
        }
        for (int i = 0; i < wornApparel.Count; i++)
        {
            var cloak = wornApparel[i].TryGetComp<CompEWStealthCloak>();
            if (cloak != null)
            {
                cloak.NotifyWearerUsedVerb(wearer, verb);
                return;
            }
        }
    }
}
