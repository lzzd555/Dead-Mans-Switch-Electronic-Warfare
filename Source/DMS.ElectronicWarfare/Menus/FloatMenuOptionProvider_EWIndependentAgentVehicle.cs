using System.Collections.Generic;
using DMS.ElectronicWarfare.Comps;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Menus;

/// <summary>
/// 独立作战单元的载具入口（设计文档 §3.3）。原版把「建筑自带的右键选项」对全部机械体隐藏
/// （FloatMenuOptionProvider.MechanoidCanDo 默认 false，转发这类选项的 FloatMenuOptionProvider_FromThing
/// 没有覆写），穿梭机的「进入穿梭机」与重力飞船驾驶台的「发射逆重飞船」都出自这里。
/// 本提供器只把这两类建筑自己的选项补给配置了对应开关的单位，不放开其他建筑；
/// 资格判定与后续任务全部沿用原版（CompShuttle / CompPilotConsole 的 CompFloatMenuOptions）。
/// 提供器由 FloatMenuMakerMap 按子类自动实例化，无需注册。
/// </summary>
public class FloatMenuOptionProvider_EWIndependentAgentVehicle : FloatMenuOptionProvider
{
    protected override bool Drafted => true;

    protected override bool Undrafted => true;

    protected override bool Multiselect => false;

    protected override bool MechanoidCanDo => true;

    protected override bool AppliesInt(FloatMenuContext context)
    {
        var agent = context.FirstSelectedPawn?.GetComp<CompEWIndependentAgent>();
        return agent != null && (agent.Props.canPilotShuttle || agent.Props.canLaunchGravship);
    }

    public override IEnumerable<FloatMenuOption> GetOptionsFor(Thing clickedThing, FloatMenuContext context)
    {
        var thing = clickedThing as ThingWithComps;
        var pawn = context.FirstSelectedPawn;
        var agent = pawn?.GetComp<CompEWIndependentAgent>();
        if (thing == null || agent == null)
        {
            yield break;
        }

        if (agent.Props.canPilotShuttle && thing.GetComp<CompShuttle>() is CompShuttle shuttle)
        {
            foreach (FloatMenuOption option in shuttle.CompFloatMenuOptions(pawn))
            {
                ElectronicWarfareMod.Log($"independent agent {pawn.LabelShort}: shuttle offered \"{option.Label}\"");
                yield return option;
            }
        }

        if (agent.Props.canLaunchGravship && thing.GetComp<CompPilotConsole>() is CompPilotConsole console)
        {
            // 原版驾驶台任务用操作者的信仰取起航仪式，先补上。
            agent.EnsureIdeology();
            foreach (FloatMenuOption option in console.CompFloatMenuOptions(pawn))
            {
                ElectronicWarfareMod.Log($"independent agent {pawn.LabelShort}: gravship pilot console offered \"{option.Label}\"");
                yield return option;
            }
        }
    }
}
