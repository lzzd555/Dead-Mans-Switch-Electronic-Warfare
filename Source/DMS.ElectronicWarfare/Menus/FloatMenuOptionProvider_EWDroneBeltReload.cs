using System.Collections.Generic;
using System.Linq;
using DMS.ElectronicWarfare.Colonist;
using DMS.ElectronicWarfare.Comps;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Menus;

/// <summary>
/// 无人机腰带的补充入口（2026-11-30，用户实测「幽灵没法补充无人机」）。
/// 充能补充走原版流程：选中穿戴者右键弹药堆（信标无人机），由 FloatMenuOptionProvider_Reload
/// 给出「装填 ×（剩余充能）」——但该提供器没有覆写 MechanoidCanDo（默认 false），选项对
/// 全部机械体隐藏，非平权机械体右键信标无人机堆什么都看不到。腰带与充能系统本身没有机械体限制。
/// 本提供器继承原版 Reload 提供器，仅对「非平权且穿着本模组无人机腰带的机械体」放开
/// MechanoidCanDo：人类殖民者与已进入殖民者平权体系的幽灵均走原版提供器（避免双份装填选项）；
/// 装填动作、弹药判定与 JobDriver_Reload 全部沿用原版。
/// </summary>
public class FloatMenuOptionProvider_EWDroneBeltReload : FloatMenuOptionProvider_Reload
{

    protected override bool MechanoidCanDo => true;

    protected override bool AppliesInt(FloatMenuContext context)
    {
        var pawn = context.FirstSelectedPawn;
        return pawn != null
            && pawn.RaceProps.IsMechanoid
            && !GameComponent_EWColonistParity.IsParityPawn(pawn)
            && pawn.apparel != null
            && pawn.apparel.WornApparel.Any(apparel => apparel.GetComp<CompEWDroneBelt>() != null);
    }
}
