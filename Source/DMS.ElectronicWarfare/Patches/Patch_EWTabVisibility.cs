using HarmonyLib;
using RimWorld;
using Verse;
using DMS.ElectronicWarfare.Colonist;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 页签可见性。两个页签各被一道门挡着：
///   - 角色页：原版 ITab_Pawn_Character.IsVisible 只看 story != null（幽灵已补建 story，本就为真），
///     但 Fortified 的 Patch_ITab_Pawn_Character_IsVisible 把一切人形机兵的角色页签主动隐藏（其机兵无 story 数据）；
///   - 社交页：原版门槛是 RaceProps.IsFlesh，机械体 fleshType=Mechanoid 恒 false——改 fleshType 会牵动损伤/疾病系统，故补页签。
/// </summary>
public static class Patch_EWTabVisibility
{
    /// <summary>ITab.SelThing（protected，= Find.Selector.SingleSelectedThing）；页签每帧刷新，缓存访问器。</summary>
    private static readonly System.Reflection.MethodInfo SelThingGetter =
        AccessTools.Property(typeof(ITab), "SelThing")?.GetGetMethod(nonPublic: true);

    /// <summary>当前检查窗选中的 pawn；选中尸体时取其内的 pawn。</summary>
    private static Pawn SelectedPawn(ITab tab)
    {
        object selected = SelThingGetter?.Invoke(tab, null);
        if (selected is Pawn pawn)
        {
            return pawn;
        }
        return (selected as Corpse)?.InnerPawn;
    }

    /// <summary>
    /// 反转 Fortified 对人形机兵角色页签的隐藏。幽灵已补建 story/traits/skills 基建
    /// （ColonistParityUtility.EnsureInfrastructure），角色页可正常渲染技能/特质/性别/年龄（背景故事区对 null 判空）。
    /// </summary>
    [HarmonyPriority(Priority.Last)]
    [HarmonyPatch(typeof(ITab_Pawn_Character), "IsVisible", MethodType.Getter)]
    public static class Patch_CharacterTab
    {
        public static void Postfix(ref bool __result, ITab_Pawn_Character __instance)
        {
            if (__result)
            {
                return;
            }
            Pawn pawn = SelectedPawn(__instance);
            if (pawn != null && pawn.story != null && GameComponent_EWColonistParity.IsParityPawn(pawn))
            {
                __result = true;
            }
        }
    }

    [HarmonyPriority(Priority.Last)]
    [HarmonyPatch(typeof(ITab_Pawn_Social), "IsVisible", MethodType.Getter)]
    public static class Patch_SocialTab
    {
        public static void Postfix(ref bool __result, ITab_Pawn_Social __instance)
        {
            if (__result)
            {
                return;
            }
            Pawn pawn = SelectedPawn(__instance);
            if (pawn != null && GameComponent_EWColonistParity.IsParityPawn(pawn))
            {
                __result = true;
            }
        }
    }
}
