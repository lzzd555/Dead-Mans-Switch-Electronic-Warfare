using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// Fortified 框架会为"selectable 且 Item 类别"的东西无条件提供「拿取到物品栏」右键选项
/// （FloatMenuUtility.GetExtraFloatMenuOptionsFor，判定只看 selectable + category==2，
/// 不查 EverHaulable——这正是悬浮无人机可被拿走的根因）。
/// 无人机为查看存续/光环而必须 selectable，故在选项枚举处按 def 前缀整体滤除：
/// 对无人机而言 Fortified 的装备/穿着/搬运选项本就全部不适用。
/// </summary>
[HarmonyPatch(typeof(Fortified.FloatMenuUtility), nameof(Fortified.FloatMenuUtility.GetExtraFloatMenuOptionsFor),
    new[] { typeof(FloatMenuContext), typeof(Thing), typeof(Fortified.MechWeaponExtension) })]
public static class Patch_FortifiedNoPocketDrones
{
    public const string DroneDefPrefix = "DMS_EW_Beacon_";

    public static void Postfix(ref IEnumerable<FloatMenuOption> __result, Thing clickedThing)
    {
        if (clickedThing != null && clickedThing.def.defName.StartsWith(DroneDefPrefix))
        {
            // 惰性替换：枚举时过滤为空（迭代器方法的 postfix 需替换 __result 才能生效）。
            __result = Enumerable.Empty<FloatMenuOption>();
        }
    }
}
