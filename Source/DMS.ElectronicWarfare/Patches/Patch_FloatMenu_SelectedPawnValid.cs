using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;
using DMS.ElectronicWarfare.Colonist;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 右键交互单点放行：1.7 浮动菜单由 FloatMenuOptionProvider 体系聚合，全部殖民者类提供器
/// （搬运/逮捕/携带/征召移动等）的机械体闸门只有基类 SelectedPawnValid 里的一条：
/// if (!MechanoidCanDo && pawn.RaceProps.IsMechanoid) return false;
/// 任何子类都不覆写该方法（只配置受保护属性），故这里一处 Transpiler 全部打通。
/// 入口门 ShouldGenerateFloatMenuForPawn 无阵营/种族判定，无需补丁；
/// 征召/指令入口由 Fortified 的 IsColonistPlayerControlled 补丁先行翻真。
/// 替换目标：get_IsMechanoid → ShouldBlockMechMenu（机械体且非殖民者化单位才挡）。
/// </summary>
[HarmonyPatch(typeof(FloatMenuOptionProvider), "SelectedPawnValid")]
public static class Patch_FloatMenu_SelectedPawnValid
{

    /// <summary>签名与 get_IsMechanoid 一致：吃 Pawn 出 bool。</summary>
    public static bool ShouldBlockMechMenu(Pawn pawn)
    {
        return pawn.RaceProps.IsMechanoid && !GameComponent_EWColonistParity.IsParityPawn(pawn);
    }

    private static readonly MethodInfo IsMechanoidGetter = AccessTools.PropertyGetter(typeof(RaceProperties), "IsMechanoid");

    private static readonly MethodInfo Replacement = AccessTools.Method(typeof(Patch_FloatMenu_SelectedPawnValid), "ShouldBlockMechMenu");

    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        // [MAP]机械族机械师 也补这个方法（其 IsDisallowedMechanoid）：谁后加载谁看到的是已改写的 IL，
        // 公共逻辑会在锚点为 0 且已有其替换调用时按已生效处理（见 RacePropertyGateTranspiler）。
        return RacePropertyGateTranspiler.Replace(instructions, __originalMethod, IsMechanoidGetter, Replacement,
            expected: 1, what: "浮动菜单 SelectedPawnValid", errorKey: 87910050);
    }
}