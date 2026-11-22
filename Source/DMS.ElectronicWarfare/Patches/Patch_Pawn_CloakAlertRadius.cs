using System.Linq;
using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 选中穿战术隐身斗篷的小人时，画出破隐警戒圈——学习 DMS 次声波发射器
/// （CompSubsonicEmitter.PostDrawExtraSelectionOverlays）的显示方式：
/// GenDraw.DrawRadiusRing。圈内出现敌人会清零光学重构进度。
/// 仅征召状态显示（未征召时斗篷完全静默）；圈为蓝色以区别于普通选中高亮。
/// 斗篷是穿着在身的 apparel（非地图实体），故经由 Pawn 的选中绘制钩子转发。
/// </summary>
[HarmonyPatch(typeof(Pawn), "DrawExtraSelectionOverlays")]
public static class Patch_Pawn_CloakAlertRadius
{
    /// <summary>警戒圈颜色：半透明光学蓝。</summary>
    private static readonly Color AlertRingColor = new(0.35f, 0.6f, 1f, 0.6f);

    public static void Postfix(Pawn __instance)
    {
        if (__instance.apparel == null || !__instance.Spawned || !__instance.Drafted)
        {
            return;
        }

        var cloak = __instance.apparel.WornApparel
            .Select(a => a.TryGetComp<CompEWStealthCloak>())
            .FirstOrDefault(c => c != null);
        if (cloak != null)
        {
            GenDraw.DrawRadiusRing(__instance.Position, cloak.AlertRadius(__instance), AlertRingColor);
        }
    }
}
