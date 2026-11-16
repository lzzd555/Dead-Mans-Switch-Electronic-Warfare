using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>
/// 电子战术协同配置：成长 Hediff、依赖的斗篷与单阶段等效穿戴时长。
/// </summary>
public class CompProperties_EWTacticalSynergy : CompProperties
{
    public HediffDef synergyHediff;
    public ThingDef cloakDef;
    public int ticksPerStage = 300000; // 5 游戏日

    public CompProperties_EWTacticalSynergy()
    {
        compClass = typeof(CompEWTacticalSynergy);
    }
}

/// <summary>
/// 「电子战术协同」：MG-KM "Ghost" 穿戴战术隐身斗篷时按穿戴时间累积成长，
/// 征召状态累积速率 ×2；脱下时暂停累积并保留进度，重新穿戴立即恢复生效。
/// 进度存于本 comp（随 pawn 存档），Hediff 严重度 = 进度 / 4 阶段总量。
/// </summary>
public class CompEWTacticalSynergy : ThingComp
{
    private int accruedTicks;

    public CompProperties_EWTacticalSynergy Props => (CompProperties_EWTacticalSynergy)props;

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Values.Look(ref accruedTicks, "accruedTicks");
    }

    public override void CompTick()
    {
        base.CompTick();

        var pawn = parent as Pawn;
        if (pawn == null || pawn.Dead || pawn.health == null || !pawn.IsHashIntervalTick(60))
        {
            return;
        }

        bool wearingCloak = WearingCloak(pawn);
        var hediff = pawn.health.hediffSet.GetFirstHediffOfDef(Props.synergyHediff);

        if (!wearingCloak)
        {
            // 脱下：暂停累积并保留进度，效果随 Hediff 移除而消失。
            if (hediff != null)
            {
                pawn.health.RemoveHediff(hediff);
            }
            return;
        }

        accruedTicks += 60 * (pawn.Drafted ? 2 : 1);

        float severity = Mathf.Min(1f, accruedTicks / (float)(Props.ticksPerStage * 4));
        if (hediff == null)
        {
            hediff = pawn.health.AddHediff(Props.synergyHediff);
        }
        if (hediff != null)
        {
            hediff.Severity = severity;
        }
    }

    private bool WearingCloak(Pawn pawn)
    {
        return pawn.apparel != null && pawn.apparel.WornApparel.Any(a => a.def == Props.cloakDef);
    }
}
