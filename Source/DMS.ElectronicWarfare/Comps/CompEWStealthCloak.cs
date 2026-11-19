using System;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>
/// 战术隐身斗篷配置：警戒半径（Ghost 可缩至 4）、光学重构冷却与扫描间隔。
/// </summary>
public class CompProperties_EWStealthCloak : CompProperties
{
    public float alertRadius = 7f;
    public int reconstitutionTicks = 600;
    public int scanIntervalTicks = 30;
    public HediffDef cloakHediff;

    public CompProperties_EWStealthCloak()
    {
        compClass = typeof(CompEWStealthCloak);
    }
}

/// <summary>
/// 战术隐身斗篷：常驻潜行三条件——①征召；②仅移动（Goto）或战斗待命（Wait_Combat）；
/// ③警戒半径内无敌对单位。条件不满足立即破隐并进入光学重构冷却，
/// 冷却期间需连续保持条件直至耗尽才能重新隐形。隐形本体由 DMS_EW_H_StealthCloaked
/// （核心 HediffComp_Invisibility）承载，本 comp 只管理其存续。
/// </summary>
public class CompEWStealthCloak : ThingComp
{
    /// <summary>Ghost 种族注册的警戒半径覆写（普通种族使用 XML 配置）；MG-KM 块接线。</summary>
    public static Func<Pawn, float?> AlertRadiusOverride;

    private int reconstitutionRemaining;

    public CompProperties_EWStealthCloak Props => (CompProperties_EWStealthCloak)props;

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Values.Look(ref reconstitutionRemaining, "reconstitutionRemaining");
    }

    public override void Notify_Unequipped(Pawn pawn)
    {
        base.Notify_Unequipped(pawn);
        RemoveCloakHediff(pawn);
        reconstitutionRemaining = 0;
    }

    public override void CompTick()
    {
        base.CompTick();

        var wearer = (parent as Apparel)?.Wearer;
        if (wearer == null || wearer.Dead || wearer.health == null)
        {
            reconstitutionRemaining = 0;
            return;
        }

        if (!wearer.IsHashIntervalTick(Props.scanIntervalTicks))
        {
            return;
        }

        bool conditionsHold = ConditionsHold(wearer);
        var hediff = wearer.health.hediffSet.GetFirstHediffOfDef(Props.cloakHediff);

        if (conditionsHold)
        {
            if (hediff == null)
            {
                if (reconstitutionRemaining <= 0)
                {
                    wearer.health.AddHediff(Props.cloakHediff);
                }
                else
                {
                    // 重构冷却倒数：仅在条件持续满足时进行。
                    reconstitutionRemaining -= Props.scanIntervalTicks;
                }
            }
        }
        else if (hediff != null)
        {
            // 破隐：撤除隐形并进入光学重构冷却。
            wearer.health.RemoveHediff(hediff);
            reconstitutionRemaining = Props.reconstitutionTicks;
        }
        else if (reconstitutionRemaining > 0 && reconstitutionRemaining < Props.reconstitutionTicks)
        {
            // 冷却中途条件中断：重新计时。
            reconstitutionRemaining = Props.reconstitutionTicks;
        }
    }

    private bool ConditionsHold(Pawn wearer)
    {
        if (!wearer.Drafted || wearer.Dead)
        {
            return false;
        }

        var jobDef = wearer.CurJob?.def;
        if (jobDef != JobDefOf.Goto && jobDef != JobDefOf.Wait_Combat)
        {
            return false;
        }

        var map = wearer.Map;
        if (map == null)
        {
            return false;
        }

        float radius = AlertRadiusOverride?.Invoke(wearer) ?? Props.alertRadius;
        foreach (var pawn in map.mapPawns.AllPawnsSpawned)
        {
            if (pawn != wearer && !pawn.Dead && pawn.HostileTo(wearer)
                && pawn.Position.InHorDistOf(wearer.Position, radius))
            {
                return false;
            }
        }
        return true;
    }

    private void RemoveCloakHediff(Pawn pawn)
    {
        if (pawn?.health == null || Props.cloakHediff == null)
        {
            return;
        }

        var hediff = pawn.health.hediffSet.GetFirstHediffOfDef(Props.cloakHediff);
        if (hediff != null)
        {
            pawn.health.RemoveHediff(hediff);
        }
    }
}
