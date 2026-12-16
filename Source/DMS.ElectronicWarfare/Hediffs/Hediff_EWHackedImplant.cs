using Verse;

namespace DMS.ElectronicWarfare.Hediffs;

/// <summary>
/// 被骇入瘫痪的义体（「系统过载」技能施加，2026-12-09 用户定稿）：该部位效率被压到 1%（不是 0%）。
/// 部件效率公式（PawnCapacityUtility.CalculatePartEfficiency）是「乘积 + 各 hediff 阶段偏移之和，最后钳 0」：
/// 替换型义体的增益全部来自乘法（∏addedPartProps.partEfficiency），静态偏移无法对不同档位都恰好落在 1%
/// （−1 对 1.25 的仿生件剩 0.25，−1.49 对 1.1 的件会钳到 0）——所以按目标部位实际的义体效率乘积
/// 动态生成阶段：偏移 = 0.01 − 乘积，任何档位都恰好剩 1%。阶段对象必须每实例克隆，不得改写 def 里
/// 共享的 HediffStage。部位在瘫痪期间受损时，血量系数仍会进一步压低效率（可能钳到 0），属可接受边缘；
/// 瘫痪期间义体被手术摘除同理（乘积变了但偏移不再重算）。
/// 继承 HediffWithComps 以驱动 HediffComp_Disappears（20 秒 = 1200 ticks 后自行消退，无血无痛无永久伤）；
/// def 里的静态阶段（−100）只是 Part 未就绪时的兜底。不继承 ImplantHediffBase——那会把
/// countsAsAddedPartOrImplant 置 true，被「系统过载」的选件逻辑与原版疾病规避误当义体。
/// </summary>
public class Hediff_EWHackedImplant : HediffWithComps
{
    private const float TargetEfficiency = 0.01f;

    private HediffStage liveStage;
    private bool offsetResolved;

    public override HediffStage CurStage
    {
        get
        {
            if (!offsetResolved && Part != null && pawn != null)
            {
                offsetResolved = true;
                float product = 1f;
                foreach (var hediff in pawn.health.hediffSet.hediffs)
                {
                    if (hediff is Hediff_AddedPart added && hediff.Part == Part)
                    {
                        product *= added.def.addedPartProps?.partEfficiency ?? 1f;
                    }
                }
                liveStage = new HediffStage
                {
                    partEfficiencyOffset = TargetEfficiency - product,
                    becomeVisible = true,
                };
            }
            return liveStage ?? base.CurStage;
        }
    }
}
