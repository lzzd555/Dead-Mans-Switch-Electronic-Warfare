using System.Collections.Generic;
using DMS.ElectronicWarfare.Abilities;
using RimWorld;
using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>
/// 战术隐身斗篷配置：警戒半径（Ghost 缩至 4）、重构满格时长、扫描间隔与两枚 Hediff。
/// </summary>
public class CompProperties_EWStealthCloak : CompProperties
{
    public float alertRadius = 7f;
    public int reconstitutionTicks = 600; // 光学重构 0→100% 的时长（与 hediff 侧 fullChargeTicks 保持一致）
    public int scanIntervalTicks = 30;
    public HediffDef cloakHediff;
    public HediffDef reconstitutionHediff;

    /// <summary>
    /// 额外的静默骇入作业（按 JobDef 的 defName 配置，解析不到只记一次日志）。原版骇入作业与本模组的
    /// 「骇入/开锁」已在代码里放行，这里默认补上 Fortified 自带、不走原版骇入驱动的三个骇入作业：
    /// 机械舱骇入、停机机械体骇入、封锁覆盖。
    /// </summary>
    public List<string> quietHackJobs = new List<string>
    {
        "FFF_HackMechCapsule",
        "FFF_HackDeactivatedMech",
        "FFF_LockdownOverride",
    };

    /// <summary>
    /// 静默施放作业（按 JobDef 的 defName 配置，解析不到只记一次日志）：整段作业——走位、
    /// 前摇与施放——都不破隐，进度照常累积。默认放行无人机腰带的双目标部署作业
    /// （无人机由腰带弹射升空、自行飞往目标，穿戴者原地遥控，全程保持隐身）
    /// 与「救援」的背起作业（2026-12-02：背起友方单位是静默动作，被携带者随穿戴者走动 /
    /// 待命时隐身照常保持；把人放进穿梭机、床等仍走原版装运输舱作业，会破隐），
    /// 以及「系统过载」的骇入打击作业（2026-12-09 用户定稿：施放即攻击，但不破隐），
    /// 以及「炮塔接管发射器」的远程覆写作业（DMS_EW_UseTurretHijack）。
    /// </summary>
    public List<string> quietCastJobs = new List<string>
    {
        "DMS_EW_DeployDrone",
        "DMS_EW_Rescue",
        "DMS_EW_SystemCrash",
        "DMS_EW_UseTurretHijack",
    };

    /// <summary>
    /// 静默待机作业（按 JobDef 的 defName 配置，解析不到只记一次日志）：非攻击性的
    /// 「原地待命类」作业，与 Wait/Wait_Combat 同待遇——不破隐，进度照常累积。
    /// 默认为空；CE 软兼容补丁（Patches/EW_CECompat.xml）在加载 CE 时追加
    /// Combat Extended 的 JobDef_SetUpBipod（两脚架架设：穿戴者原地持械的被动姿态作业，
    /// BipodComp 会在站定时反复派发，不豁免则斗篷在 CE 下永远充不满——2026-12-13 实机诊断）。
    /// </summary>
    public List<string> quietIdleJobs = new List<string>();

    public CompProperties_EWStealthCloak()
    {
        compClass = typeof(CompEWStealthCloak);
    }
}

/// <summary>
/// 战术隐身斗篷（进度条模型）：
///   未征召——不挂任何 Hediff，无额外开销；
///   征召——挂「光学重构」Hediff，严重度即隐身进度（由 HediffComp_EWReconciliation 匀速推进，
///           DEV: Set severity 可直接校验），满 100% 施加「光学迷彩（隐形）」；
///   破隐——敌人踏入警戒圈（7 格，MG-KM "Ghost" 为 4 格），或穿戴者实际开火射击/近战挥击/
///           做出非静默技能或其他工作动作（通过门及瞄准 Stance_Warmup 阶段不提前破隐，实际触发 Verb 时
///           经 Patch_Pawn_NotifyUsedVerb_Cloak 立即破隐）：进度清零、撤除隐形，继续重新积累；
///   静默骇入——骇入相关作业（原版骇入、Fortified 的机械舱/停机机械体骇入与封锁覆盖、
///           Ghost 的「骇入/开锁」）全程不破隐，进度照常累积；
///   静默施放——无人机腰带的部署作业（DMS_EW_DeployDrone，2026-11-29 起默认放行，
///           Props.quietCastJobs 可按作业名追加）同样全程不破隐：无人机由腰带弹射升空
///           自行飞往目标，穿戴者原地遥控；
///   解除征召/脱下——Hediff 全部移除，进度归零。
/// 警戒圈显示见 Patch_Pawn_CloakAlertRadius（选中穿戴者时以 DMS 次声波发射器同款方式画圈）。
/// </summary>
public class CompEWStealthCloak : ThingComp
{
    /// <summary>MG-KM "Ghost" 的缩小警戒圈（设计 §3.3）。</summary>
    public const string GhostDefName = "DMS_Mech_Ghost";
    public const float GhostAlertRadius = 4f;

    public CompProperties_EWStealthCloak Props => (CompProperties_EWStealthCloak)props;

    private HashSet<JobDef> quietHackJobDefs;
    private HashSet<JobDef> quietCastJobDefs;
    private HashSet<JobDef> quietIdleJobDefs;

    /// <summary>Props.quietHackJobs 解析出的 JobDef；首次用到时解析，之后沿用。</summary>
    private HashSet<JobDef> QuietHackJobDefs
    {
        get
        {
            if (quietHackJobDefs == null)
            {
                quietHackJobDefs = new HashSet<JobDef>();
                foreach (var defName in Props.quietHackJobs)
                {
                    var def = DefDatabase<JobDef>.GetNamedSilentFail(defName);
                    if (def != null)
                    {
                        quietHackJobDefs.Add(def);
                    }
                    else
                    {
                        // 上游改名或缺模组：只记日志，不影响斗篷其余功能。
                        ElectronicWarfareMod.Log($"cloak: quiet hack job \"{defName}\" not found, skipped");
                    }
                }
            }
            return quietHackJobDefs;
        }
    }

    /// <summary>Props.quietCastJobs 解析出的 JobDef；首次用到时解析，之后沿用。</summary>
    private HashSet<JobDef> QuietCastJobDefs
    {
        get
        {
            if (quietCastJobDefs == null)
            {
                quietCastJobDefs = new HashSet<JobDef>();
                foreach (var defName in Props.quietCastJobs)
                {
                    var def = DefDatabase<JobDef>.GetNamedSilentFail(defName);
                    if (def != null)
                    {
                        quietCastJobDefs.Add(def);
                    }
                    else
                    {
                        ElectronicWarfareMod.Log($"cloak: quiet cast job \"{defName}\" not found, skipped");
                    }
                }
            }
            return quietCastJobDefs;
        }
    }

    /// <summary>Props.quietIdleJobs 解析出的 JobDef；首次用到时解析，之后沿用。</summary>
    private HashSet<JobDef> QuietIdleJobDefs
    {
        get
        {
            if (quietIdleJobDefs == null)
            {
                quietIdleJobDefs = new HashSet<JobDef>();
                foreach (var defName in Props.quietIdleJobs)
                {
                    var def = DefDatabase<JobDef>.GetNamedSilentFail(defName);
                    if (def != null)
                    {
                        quietIdleJobDefs.Add(def);
                    }
                    else
                    {
                        // 上游改名或缺模组：只记日志，不影响斗篷其余功能。
                        ElectronicWarfareMod.Log($"cloak: quiet idle job \"{defName}\" not found, skipped");
                    }
                }
            }
            return quietIdleJobDefs;
        }
    }

    /// <summary>当前穿戴者的破隐警戒半径：Ghost 4 格，其余取 XML 配置（默认 7）。</summary>
    public float AlertRadius(Pawn wearer)
    {
        if (EWInterference.Installed(wearer))
        {
            return wearer.def.defName == GhostDefName ? 3f : 5f;
        }
        return wearer.def.defName == GhostDefName ? GhostAlertRadius : Props.alertRadius;
    }

    public override void Notify_Unequipped(Pawn pawn)
    {
        base.Notify_Unequipped(pawn);
        RemoveHediff(pawn, Props.cloakHediff);
        RemoveHediff(pawn, Props.reconstitutionHediff);
    }

    public override void CompTick()
    {
        base.CompTick();

        var wearer = (parent as Apparel)?.Wearer;
        if (wearer == null || wearer.Dead || wearer.health == null
            || !wearer.IsHashIntervalTick(Props.scanIntervalTicks))
        {
            return;
        }

        var reconstitution = GetHediff(wearer, Props.reconstitutionHediff);

        if (!wearer.Drafted)
        {
            // 未征召：不保留任何 Hediff（进度归零，重新征召从 0 重构）。
            if (reconstitution != null)
            {
                wearer.health.RemoveHediff(reconstitution);
                ElectronicWarfareMod.Log($"cloak {wearer.LabelShort}: undrafted, cleared");
            }
            RemoveHediff(wearer, Props.cloakHediff);
            return;
        }

        if (reconstitution == null)
        {
            reconstitution = wearer.health.AddHediff(Props.reconstitutionHediff);
            if (reconstitution != null)
            {
                reconstitution.Severity = 0f;
                ElectronicWarfareMod.Log($"cloak {wearer.LabelShort}: reconstituting");
            }
        }

        // 破隐：敌人踏入警戒圈，或非静默的开火冷却/技能/其他工作动作（瞄准不提前破隐，
        // 实际触发 Verb 时由 NotifyWearerUsedVerb 立即破隐）——清零进度并撤除隐形（继续重新积累）。
        if (HostileInAlertRadius(wearer) || WearerActionBlocked(wearer))
        {
            BreakStealth(wearer);
            return;
        }

        // 满 100%：进入光学隐身（进度推进由 HediffComp_EWReconciliation 每 tick 匀速完成）。
        if (reconstitution != null && reconstitution.Severity >= 1f
            && GetHediff(wearer, Props.cloakHediff) == null)
        {
            wearer.health.AddHediff(Props.cloakHediff);
            ElectronicWarfareMod.Log($"cloak {wearer.LabelShort}: cloaked");
        }
    }

    /// <summary>
    /// 穿戴者实际触发 Verb（开火射击、近战挥击、非静默施放）的瞬间立即破隐并清零重构进度。
    /// 静默骇入/静默施放/静默待机作业豁免。
    /// </summary>
    public void NotifyWearerUsedVerb(Pawn wearer, Verb verb)
    {
        if (wearer == null || wearer.Dead || !wearer.Drafted || wearer.health == null)
        {
            return;
        }
        if (IsQuietJob(wearer.CurJob))
        {
            return;
        }
        bool wasCloaked = GetHediff(wearer, Props.cloakHediff) != null;
        BreakStealth(wearer);
        if (wasCloaked)
        {
            ElectronicWarfareMod.Log($"cloak {wearer.LabelShort}: broke stealth on verb {verb?.GetType().Name ?? "null"}");
        }
    }

    private void BreakStealth(Pawn wearer)
    {
        var reconstitution = GetHediff(wearer, Props.reconstitutionHediff);
        if (reconstitution != null)
        {
            reconstitution.Severity = 0f;
        }
        RemoveHediff(wearer, Props.cloakHediff);
    }

    private bool IsQuietJob(Job job)
    {
        return EWHackUtility.IsQuietHackJob(job, QuietHackJobDefs)
            || IsQuietCastJob(job)
            || IsQuietIdleJob(job);
    }

    private bool HostileInAlertRadius(Pawn wearer)
    {
        var map = wearer.Map;
        if (map == null)
        {
            return false;
        }

        float radius = AlertRadius(wearer);
        foreach (var pawn in map.mapPawns.AllPawnsSpawned)
        {
            if (pawn != wearer && !pawn.Dead && pawn.HostileTo(wearer)
                && pawn.Position.InHorDistOf(wearer.Position, radius))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 攻击/技能/工作动作判定。两个维度缺一不可：
    /// ① job 白名单（Goto/Wait/Wait_Combat/Wait_MaintainPosture/AttackStatic）——装填、
    ///    工作等会换 job；Wait_MaintainPosture 是原版 1.7 的站立待机作业（CE 环境下征召机兵
    ///    的待命作业正是它），AttackStatic 放行手动下令射击的瞄准阶段（真正开火瞬间由
    ///    NotifyWearerUsedVerb 破隐）；
    /// ② 姿态 Stance——仅在非瞄准、非开门等待的忙态（Stance_Busy 且非 Stance_Warmup 且非
    ///    IsDoorOpeningStance，例如开火后的 Stance_Cooldown）视为动作破隐；通过门（原版
    ///    Building_Door 与 Fortified 感应门）及瞄准前摇（Stance_Warmup）不提前破隐，开火瞬间由
    ///    Patch_Pawn_NotifyUsedVerb_Cloak 立即触发破隐并清零重构进度。
    /// 两个维度之前先放行静默作业：静默骇入（EWHackUtility.IsQuietHackJob）、静默施放
    /// （IsQuietCastJob，默认含无人机部署）与静默待机（IsQuietIdleJob，CE 兼容注入
    /// JobDef_SetUpBipod——BipodComp 对站定持械者反复派发架设作业，不豁免则 CE 下永不隐身）
    /// ——整段作业的走位、前摇与施放都不破隐。
    /// </summary>
    private bool WearerActionBlocked(Pawn wearer)
    {
        var job = wearer.CurJob;
        if (EWHackUtility.IsQuietHackJob(job, QuietHackJobDefs))
        {
            return false;
        }
        if (IsQuietCastJob(job))
        {
            return false;
        }
        if (IsQuietIdleJob(job))
        {
            return false;
        }
        var jobDef = job?.def;
        // Keep the installation's new unpacking step as quiet as taking the
        // contents. Do not exempt unrelated IOpenable targets such as pods.
        if (jobDef == JobDefOf.Open && wearer.Map?.Parent is EWInstallationSite &&
            (job.targetA.Thing is Fortified.Building_SurplusContainer or Building_EWCache) && EWInterference.Installed(wearer))
        {
            return false;
        }
        if (jobDef == JobDefOf.TakeInventory && EWInterference.Installed(wearer))
        {
            return false;
        }
        if (jobDef != JobDefOf.Goto && jobDef != JobDefOf.Wait_Combat && jobDef != JobDefOf.Wait
            && jobDef != JobDefOf.Wait_MaintainPosture && jobDef != JobDefOf.AttackStatic)
        {
            return true;
        }
        var stance = wearer.stances?.curStance;
        return stance is Stance_Busy && !(stance is Stance_Warmup) && !IsDoorOpeningStance(stance);
    }

    /// <summary>
    /// 开门等待姿态判定：原版 Pawn_PathFollower 推开手动门/慢门，以及 Fortified 感应门
    /// （Patch_SensorDoor_TryEnter）都会给穿戴者挂一个 verb == null、neverAimWeapon == true、
    /// focusTarg 为门本体的 Stance_Cooldown；该等待过程属于正常通行，不破隐。
    /// 朝门开火或砸门时 verb != null 且 neverAimWeapon == false（且砸门换 AttackMelee 作业、
    /// 开火触发 NotifyWearerUsedVerb），仍会正常破隐。
    /// </summary>
    private static bool IsDoorOpeningStance(Stance stance)
    {
        if (stance is not Stance_Cooldown cooldown || cooldown.verb != null || !cooldown.neverAimWeapon)
        {
            return false;
        }

        var targetThing = cooldown.focusTarg.Thing;
        if (targetThing is Building_Door)
        {
            return true;
        }

        return targetThing is ThingWithComps twc
            && twc.GetComp<Fortified.CompBuildingMover>()?.Props.sensorDoor == true;
    }

    /// <summary>作业是否为配置的静默施放作业（Props.quietCastJobs，默认含无人机部署）。</summary>
    private bool IsQuietCastJob(Job job)
    {
        return job?.def != null && QuietCastJobDefs.Contains(job.def);
    }

    /// <summary>
    /// 作业是否为配置的静默待机作业（Props.quietIdleJobs，默认为空，CE 兼容补丁注入
    /// JobDef_SetUpBipod）。Wait_MaintainPosture 是原版 1.7 的站立待机作业，直接进白名单——
    /// 它与 Wait/Wait_Combat 同属「原地不动」族，2026-12-13 实机诊断：CE 环境下征召待命的
    /// 机兵拿到的待机作业是它而非 Wait_Combat，不豁免则进度永远充不满。
    /// </summary>
    private bool IsQuietIdleJob(Job job)
    {
        return job?.def != null && QuietIdleJobDefs.Contains(job.def);
    }

    private static Hediff GetHediff(Pawn pawn, HediffDef def)
    {
        return def == null ? null : pawn.health.hediffSet.GetFirstHediffOfDef(def);
    }

    private static void RemoveHediff(Pawn pawn, HediffDef def)
    {
        var hediff = GetHediff(pawn, def);
        if (hediff != null)
        {
            pawn.health.RemoveHediff(hediff);
        }
    }
}
