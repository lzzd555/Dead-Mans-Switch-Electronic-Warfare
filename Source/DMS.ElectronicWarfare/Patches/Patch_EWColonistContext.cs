using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using DMS.ElectronicWarfare.Colonist;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 「殖民者身份」的精准放行。
///
/// 背景：Pawn.IsColonist 要求 RaceProps.Humanlike，幽灵恒 false。原版有 230+ 处读它（故事叙述者、事件、
/// 死亡结算、商队、损伤……），全局翻 true 风险过大，本模组刻意不做（与 [MAP]机械族机械师 一致）。
/// 但社交/文化的几个入口只认它：
///   - 社交页「求爱」按钮  SocialCardUtility.CanDrawTryRomance → IsFreeColonist
///   - 右键小人「求爱」    FloatMenuOptionProvider_Romance      → IsColonist
///   - 角色页「选择职位」  SocialCardUtility.DrawPawnRoleSelection → IsFreeNonSlaveColonist
///   - 任命职位的仪式角色  RitualRoleIdeoRoleChanger.AppliesToPawn → IsFreeNonSlaveColonist
/// 这三个属性是链式的，全部汇聚到 Pawn.IsColonist 这一个 getter。
///
/// 做法：不碰 IsColonist 的全局语义，而是「调用上下文放行」——进入这几个入口方法时置一个计数标志，
/// IsColonist 的 Postfix 仅在标志为真且 pawn 是登记的幽灵时返回 true。其余 230+ 处读取看到的仍是原值。
/// 用计数而非布尔以支持入口嵌套（CharacterCardUtility 内部会再调 DrawPawnRoleSelection）。
/// Finalizer 作为退出钩子的可靠性：Harmony 只要挂了 finalizer 就在方法末尾无条件执行（正常返回与异常各一次），
/// 已核对 MethodCreator 的生成逻辑。
/// </summary>
public static class ColonistContextScope
{
    private static int depth;

    /// <summary>当前是否处在「社交/文化入口」的调用上下文里。</summary>
    public static bool Active => depth > 0;

    /// <summary>是否应把该 pawn 当作殖民者：原值为真照旧；否则仅在上下文内对登记的幽灵放行。</summary>
    public static bool ShouldCountAsColonist(Pawn pawn)
    {
        return Active && GameComponent_EWColonistParity.IsParityPawn(pawn);
    }

    internal static void Enter()
    {
        depth++;
    }

    internal static void Exit()
    {
        if (depth > 0)
        {
            depth--;
        }
    }
}

/// <summary>被标记为「社交/文化入口」的方法集合。</summary>
internal static class ColonistContextTargets
{
    /// <summary>入口清单。解析不到的方法会被跳过并记日志；一个都解析不到时整套机制不启用。</summary>
    internal static readonly List<MethodBase> List = Build();

    private static List<MethodBase> Build()
    {
        var list = new List<MethodBase>();
        Add(list, typeof(SocialCardUtility), "CanDrawTryRomance");
        Add(list, typeof(SocialCardUtility), "DrawPawnRoleSelection");
        // 右键「求爱」：门槛是被点击的目标 clickedPawn.IsColonist——所以上下文内要对任何登记的幽灵放行，
        // 而不只是发起方。方法名是 GetSingleOptionFor（该提供器覆写的是它，不是 GetOptionsFor）。
        Add(list, typeof(FloatMenuOptionProvider_Romance), "GetSingleOptionFor");
        Add(list, typeof(RitualRoleIdeoRoleChanger), "AppliesToPawn");
        // 任命职位的真正校验：仪式成功 → RitualOutcomeEffectWorker_RoleChange → Precept_Role.Assign → ValidatePawn，
        // 且 Precept_RoleSingle 在读档等时机反复用它复核（不放行则读一次档职位就被清掉）。
        // 调用发生在 UI 上下文之外，所以必须自己成为上下文入口。
        Add(list, typeof(Precept_Role), "ValidatePawn");
        return list;
    }

    private static void Add(List<MethodBase> list, Type type, string name)
    {
        var candidates = AccessTools.GetDeclaredMethods(type).FindAll(m => m.Name == name);
        if (candidates.Count == 0)
        {
            Log.Warning($"[DMS-EW] colonist context: entry {type.Name}.{name} not found, skipped.");
            return;
        }
        // 同名重载（如 GetOptionsFor 有 Pawn / Thing 两个版本）全部标记。
        list.AddRange(candidates);
    }
}

/// <summary>上下文标记：每个入口方法 Prefix 进入、Finalizer 退出（异常路径也保证退出，标志不会卡死）。</summary>
[HarmonyPatch]
public static class Patch_EWColonistContext_Markers
{
    public static IEnumerable<MethodBase> TargetMethods()
    {
        return ColonistContextTargets.List;
    }

    public static bool Prepare()
    {
        return ColonistContextTargets.List.Count > 0;
    }

    [HarmonyPriority(Priority.First)]
    [HarmonyPrefix]
    public static void Prefix()
    {
        ColonistContextScope.Enter();
    }

    [HarmonyPriority(Priority.First)]
    [HarmonyFinalizer]
    public static Exception Finalizer()
    {
        ColonistContextScope.Exit();
        return null;
    }
}

/// <summary>
/// Pawn.IsColonist 的唯一改动点：只在上下文内对幽灵放行。IsFreeColonist / IsFreeNonSlaveColonist 都经由它，
/// 因此三个属性同时生效，无需逐个补。原方法里 IsSlave/HostFaction 等条件在幽灵上本就满足（非奴隶、无宿主阵营），
/// 这里只额外保留 IsSubhuman 判断以对齐原语义。
/// </summary>
[HarmonyPatch(typeof(Pawn), "IsColonist", MethodType.Getter)]
public static class Patch_EWIsColonist_InSocialContext
{
    [HarmonyPriority(Priority.Last)]
    [HarmonyPostfix]
    public static void Postfix(Pawn __instance, ref bool __result)
    {
        if (!__result && !__instance.IsSubhuman && ColonistContextScope.ShouldCountAsColonist(__instance))
        {
            __result = true;
        }
    }
}
