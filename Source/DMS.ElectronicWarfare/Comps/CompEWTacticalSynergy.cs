using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>
/// 电子战术协同配置：成长 Hediff、依赖的斗篷、单阶段等效穿戴时长与阶段数。
/// </summary>
public class CompProperties_EWTacticalSynergy : CompProperties
{
    public HediffDef synergyHediff;
    public ThingDef cloakDef;
    public int ticksPerStage = 300000; // 5 游戏日
    public int stageCount = 6;

    public CompProperties_EWTacticalSynergy()
    {
        compClass = typeof(CompEWTacticalSynergy);
    }
}

/// <summary>
/// 「电子战术协同」：MG-KM "Ghost" 穿戴战术隐身斗篷时按穿戴时间累积成长，
/// 征召状态累积速率 ×2；脱下时暂停累积并保留进度，重新穿戴立即恢复生效。
/// Hediff 严重度即进度（0~1），全程 = ticksPerStage × stageCount（默认 6 阶段 = 30 游戏日），
/// 第 k 阶阈值 (k-1)/stageCount——严格每阶段 5 日晋级：
/// comp 只做"递增"，不按内部计时覆写——因此健康页 DEV: Set severity 的手调值
/// 会作为新起点被保留，可随时人为校验/跳档。
/// </summary>
public class CompEWTacticalSynergy : ThingComp
{
    private float savedSeverity; // 脱下斗篷时保留的进度

    public CompProperties_EWTacticalSynergy Props => (CompProperties_EWTacticalSynergy)props;

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Values.Look(ref savedSeverity, "savedSeverity");
    }

    public override void CompTick()
    {
        base.CompTick();

        var pawn = parent as Pawn;
        if (pawn == null || pawn.Dead || pawn.health == null || !pawn.IsHashIntervalTick(60))
        {
            return;
        }

        var hediff = pawn.health.hediffSet.GetFirstHediffOfDef(Props.synergyHediff);

        if (!WearingCloak(pawn))
        {
            // 脱下：效果随 Hediff 移除而消失，进度存回本 comp。
            if (hediff != null)
            {
                savedSeverity = Mathf.Clamp01(hediff.Severity);
                pawn.health.RemoveHediff(hediff);
            }
            return;
        }

        if (hediff == null)
        {
            hediff = pawn.health.AddHediff(Props.synergyHediff);
            if (hediff != null)
            {
                hediff.Severity = savedSeverity; // 恢复上次进度（或 DEV 手调后的存档值）。
            }
        }
        if (hediff != null)
        {
            // 全程 stageCount 阶段 = ticksPerStage × stageCount；征召累积 ×2。只递增不覆写。
            float delta = 60f * (pawn.Drafted ? 2f : 1f) / (Props.ticksPerStage * Props.stageCount);
            hediff.Severity = Mathf.Min(1f, Mathf.Max(0f, hediff.Severity) + delta);
        }
    }

    private bool WearingCloak(Pawn pawn)
    {
        return pawn.apparel != null && pawn.apparel.WornApparel.Any(a => a.def == Props.cloakDef);
    }
}
