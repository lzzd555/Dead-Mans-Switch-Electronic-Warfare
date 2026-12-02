using DMS.ElectronicWarfare.Comps;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Menus;

/// <summary>
/// 独立作战单元扛着人时的右键入口（2026-12-02，配合「救援」技能）。
/// 原版 FloatMenuOptionProvider_CarryingPawn 给出「把 X 放进穿梭机 / 放到床上 / 关押 / 放进休眠舱」，
/// 但它没有覆写 MechanoidCanDo（默认 false），选项对全部机械体隐藏——幽灵背着一个未倒地的殖民者
/// 右键穿梭机什么都看不到，只能把人放到地上再想办法（原版 EnterTransporter 作业一开始就会放下
/// 身上的单位，登机后舱里只有幽灵，没有驾驶员）。
/// 本提供器继承原版 CarryingPawn 提供器，只对带独立作战组件的单位放开 MechanoidCanDo：
/// 人类仍走原版提供器（原版对机械体本就不生效，不会出现双份选项）；放床、关押、装舱的作业与
/// 资格判定全部沿用原版。
/// </summary>
public class FloatMenuOptionProvider_EWIndependentAgentCarrying : FloatMenuOptionProvider_CarryingPawn
{
    protected override bool MechanoidCanDo => true;

    protected override bool AppliesInt(FloatMenuContext context)
    {
        return base.AppliesInt(context)
            && context.FirstSelectedPawn?.GetComp<CompEWIndependentAgent>() != null;
    }
}
