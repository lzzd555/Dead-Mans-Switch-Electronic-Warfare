using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Abilities;

/// <summary>「系统过载」技能配置：hackedImplantHediff 为施加的「被骇入的义体」HediffDef。</summary>
public class CompProperties_AbilityEWSystemCrash : CompProperties_AbilityEffect
{
    public HediffDef hackedImplantHediff;
    public EffecterDef impactEffecter;

    public CompProperties_AbilityEWSystemCrash()
    {
        compClass = typeof(CompAbilityEffect_EWSystemCrash);
    }
}

/// <summary>
/// 「系统过载」（2026-12-09 用户定稿）：对敌对目标的一次骇入打击，冷却 4 小时（10000 ticks）、
/// 射程 22、前摇 2 秒（随瞄准时间系数缩短）。
///   机械体——眩晕 30 秒（1800 ticks，StunFor 直呼，不走原版 EMP 的适应性递减）；
///   血肉敌人——**全部**合法义体瘫痪 20 秒（部位效率压到 1%，非 0%；同部位多件共享一个瘫痪件），
///             同一目标立即被点燃（TryAttachFire，原版火附着管线，会打断其当前作业）。
/// 合法义体＝替换型（Hediff_AddedPart，增益全部来自部位效率乘法，归零即真失效）且返还物品科技层 ≥ 工业
/// （木腿/义齿等中世纪件不算电子件）；增强型植入体（乐丝芯片、肤腺、体侧武器件）增益在各自 hediff 的
/// statOffsets/verbs 里，部位归零压不掉，不纳入目标集（详见 [[rimworld-implant-taxonomy]]）。
/// 作业名 DMS_EW_SystemCrash 在斗篷的静默施放列表里：走位、前摇与施放全程不破隐（用户定稿不破隐）。
/// 持有者：幽灵（PawnKindDef.abilities，旧存档由 CompEWIndependentAgent 回填）与
/// 生物合成脑携带者（HediffComp_EWAbilityGranter）。
/// </summary>
public class CompAbilityEffect_EWSystemCrash : CompAbilityEffect
{
    private const int StunTicks = 1800; // 机械体眩晕：30 秒（真实秒，60 ticks/秒）
    private const float IgniteFireSize = 0.3f; // 血肉目标点燃的初始火苗

    private new CompProperties_AbilityEWSystemCrash Props => (CompProperties_AbilityEWSystemCrash)props;

    public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
    {
        if (!base.Valid(target, throwMessages))
        {
            return false;
        }
        if (!CanTarget(parent.pawn, target.Pawn, out var reason))
        {
            if (throwMessages && target.HasThing && !reason.NullOrEmpty())
            {
                Messages.Message(reason, target.Thing, MessageTypeDefOf.RejectInput, false);
            }
            return false;
        }
        return true;
    }

    public override bool CanApplyOn(LocalTargetInfo target, LocalTargetInfo dest)
    {
        return base.CanApplyOn(target, dest) && CanTarget(parent.pawn, target.Pawn, out _);
    }

    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
    {
        base.Apply(target, dest); // 完成音等

        var caster = parent.pawn;
        var victim = target.Pawn;
        if (!CanTarget(caster, victim, out _))
        {
            return; // 前摇期间目标转态（敌对解除/义体被摘）则空放
        }

        var impactEffecter = Props.impactEffecter.Spawn();
        impactEffecter.Trigger(new TargetInfo(victim), new TargetInfo(victim));

        if (victim.RaceProps.IsMechanoid)
        {
            victim.stances.stunner.StunFor(StunTicks, caster);
            Messages.Message("DMS.EW.SystemCrashStun".Translate(victim.LabelShort), victim, MessageTypeDefOf.SilentInput, false);
            ElectronicWarfareMod.Log($"system crash: {caster.LabelShort} stunned mechanoid {victim.LabelShort} for {StunTicks} ticks");
            return;
        }

        var implants = LegalImplants(victim).ToList();
        if (implants.Count == 0)
        {
            return; // CanTarget 已保证有合法义体，理论上到不了这里
        }

        // 全部合法义体逐部位瘫痪（效率公式按部位求值，同部位多件共享一个瘫痪件）；
        // 同部位已有瘫痪件则先移除重挂：刷新 20 秒计时，避免叠两条同样的 hediff。
        foreach (var part in implants.Select(h => h.Part).Distinct())
        {
            var existing = victim.health.hediffSet.hediffs
                .FirstOrDefault(h => h.def == Props.hackedImplantHediff && h.Part == part);
            if (existing != null)
            {
                victim.health.RemoveHediff(existing);
            }
            victim.health.AddHediff(Props.hackedImplantHediff, part);
        }
        victim.TryAttachFire(IgniteFireSize, caster);
        Messages.Message(
            "DMS.EW.SystemCrashHit".Translate(victim.LabelShort, implants.Count.ToString()),
            victim, MessageTypeDefOf.SilentInput, false);
        ElectronicWarfareMod.Log(
            $"system crash: {caster.LabelShort} hacked {implants.Count} implants on {victim.LabelShort} ({string.Join(", ", implants.Select(h => h.def.defName))})");
    }

    /// <summary>合法目标：敌对 Pawn，且为机械体（走眩晕）或身上装有合法义体（走瘫痪）。</summary>
    public static bool CanTarget(Pawn caster, Pawn victim, out TaggedString reason)
    {
        reason = null;
        if (victim == null || victim == caster)
        {
            reason = "DMS.EW.SystemCrashInvalid".Translate();
            return false;
        }
        if (!victim.HostileTo(caster))
        {
            reason = "DMS.EW.SystemCrashNotHostile".Translate(victim.LabelShort);
            return false;
        }
        if (!victim.RaceProps.IsMechanoid && !LegalImplants(victim).Any())
        {
            reason = "DMS.EW.SystemCrashNoImplants".Translate(victim.LabelShort);
            return false;
        }
        return true;
    }

    /// <summary>合法义体：见类注释——替换型 + 返还物品科技层 ≥ 工业。</summary>
    public static IEnumerable<Hediff_AddedPart> LegalImplants(Pawn victim)
    {
        return victim.health.hediffSet.hediffs.OfType<Hediff_AddedPart>()
            .Where(h => h.def.spawnThingOnRemoved != null
                     && h.def.spawnThingOnRemoved.techLevel >= TechLevel.Industrial);
    }
}
