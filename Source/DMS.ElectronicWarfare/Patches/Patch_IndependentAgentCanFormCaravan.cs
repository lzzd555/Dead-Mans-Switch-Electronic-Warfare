using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 独立作战单元可自行组建远行队（设计文档 §3.3）。Fortified.HumanlikeMech 实现了
/// ICaravanOwner，但 CanCaravan 默认 false；框架内远行队相关的放行——成队校验
/// （CaravanUtility.IsOwner）、物品可达性、集结时的搬运与抬人职责、走出地图边缘直接
/// 建队或加入、重编按钮、仅带机械体定居——全部以 ICaravanOwner.CanCaravan 为条件。
/// 这里按 CompProperties_EWIndependentAgent.canFormCaravan 覆写基类 getter。
/// 不改 thingClass：存档按保存时的类名还原，换成子类不会作用于已有单位；
/// HumanlikeOverseerMech 等自有覆写的类型不经此 getter，不受影响。
/// </summary>
[HarmonyPatch(typeof(Fortified.HumanlikeMech), nameof(Fortified.HumanlikeMech.CanCaravan), MethodType.Getter)]
public static class Patch_IndependentAgentCanFormCaravan
{
    public static void Postfix(Pawn __instance, ref bool __result)
    {
        if (__result)
        {
            return;
        }

        var comp = __instance.GetComp<CompEWIndependentAgent>();
        if (comp != null && comp.Props.canFormCaravan)
        {
            __result = true;
        }
    }
}
