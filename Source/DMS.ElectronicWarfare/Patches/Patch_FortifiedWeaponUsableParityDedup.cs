using System.Collections.Generic;
using DMS.ElectronicWarfare.Colonist;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 殖民者平权单位（如玩家阵营幽灵）经 Patch_FloatMenu_SelectedPawnValid 已走原版/CE 浮动菜单
/// （CE 下为 CombatExtended.FloatMenuOptionProvider_PickUp，原版含 Equip/Wear/FromThing 等；
/// Fortified 的武器资格限制由 Patch_EquipmentUtility_CanEquip 在 CanEquip 内执行）。
/// 此时若 Fortified.FloatMenuOptionProvider_WeaponUsable 仍照常产出，会额外塞入重复的「拿取」
/// （FFF.TakeToInventory）、装备/穿戴/操控炮塔选项。此处仅对平权单位接管并保留 Fortified 独有的
/// 可收纳部署建筑（CompMinifyToInventory）右键选项；非平权 IWeaponUsable 机兵保持原行为。
/// </summary>
[HarmonyPatch(
    typeof(Fortified.FloatMenuOptionProvider_WeaponUsable),
    nameof(Fortified.FloatMenuOptionProvider_WeaponUsable.GetOptionsFor),
    new[] { typeof(Thing), typeof(FloatMenuContext) })]
public static class Patch_FortifiedWeaponUsableParityDedup
{
    [HarmonyPrefix]
    public static bool Prefix(Thing clickedThing, FloatMenuContext context, ref IEnumerable<FloatMenuOption> __result)
    {
        Pawn pawn = context?.FirstSelectedPawn;
        if (!GameComponent_EWColonistParity.IsParityPawn(pawn))
        {
            return true;
        }
        __result = GetUniqueFortifiedOptions(pawn, clickedThing);
        return false;
    }

    private static IEnumerable<FloatMenuOption> GetUniqueFortifiedOptions(Pawn pawn, Thing clickedThing)
    {
        if (clickedThing is ThingWithComps tmp
            && tmp.Spawned
            && tmp.def.category == ThingCategory.Building
            && tmp.TryGetComp<Fortified.CompMinifyToInventory>() != null)
        {
            FloatMenuOption deployable = Fortified.FloatMenuUtility.TryMakeFloatMenuForDeployable(pawn, tmp);
            if (deployable != null)
            {
                yield return deployable;
            }
        }
    }
}
