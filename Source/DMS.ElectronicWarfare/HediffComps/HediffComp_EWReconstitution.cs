using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.HediffComps;

/// <summary>
/// 光学重构进度配置：满格时长。
/// </summary>
public class HediffCompProperties_EWReconstitution : HediffCompProperties
{
    public int fullChargeTicks = 600;

    public HediffCompProperties_EWReconstitution()
    {
        compClass = typeof(HediffComp_EWReconstitution);
    }
}

/// <summary>
/// 「光学重构」Hediff 的进度引擎：严重度即隐身进度，每 tick 匀速递增至 100%。
/// 只递增不覆写（清零由 CompEWStealthCloak 在破隐时写入），DEV: Set severity 手调值得以保留。
/// label 后缀实时显示剩余时间（CompLabelInBracketsExtra，机制同原版 Disappears 的
/// showRemainingTime；ToStringSecondsFromTicks 随游戏语言本地化为"X秒"）。
/// </summary>
public class HediffComp_EWReconstitution : HediffComp
{
    public int FullChargeTicks => ((HediffCompProperties_EWReconstitution)props).fullChargeTicks;

    public override void CompPostTick(ref float severityAdjustment)
    {
        base.CompPostTick(ref severityAdjustment);

        if (parent.Severity < 1f)
        {
            parent.Severity = Mathf.Min(1f, parent.Severity + 1f / FullChargeTicks);
        }
    }

    public override string CompLabelInBracketsExtra
    {
        get
        {
            if (parent.Severity >= 1f)
            {
                return "DMS.EW.CloakReady".Translate();
            }
            int ticksLeft = Mathf.CeilToInt((1f - parent.Severity) * FullChargeTicks);
            return "DMS.EW.CloakCharging".Translate(ticksLeft.ToStringSecondsFromTicks("F0"));
        }
    }
}
