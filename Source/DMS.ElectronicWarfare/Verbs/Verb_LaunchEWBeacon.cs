using DMS.ElectronicWarfare.Comps;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Verbs;

/// <summary>
/// 战术无人机发射腰带的释放动词：向目标格投射一枚悬浮无人机信标实体，消耗 1 次充能。
/// 腰带本体只需原版 CompApparelReloadable + 本动词，施法者（caster）即腰带物品。
/// </summary>
public class Verb_LaunchEWBeacon : Verb
{
    private CompEWDroneBelt BeltComp => (caster as ThingWithComps)?.GetComp<CompEWDroneBelt>();

    public override bool Available()
    {
        var comp = BeltComp;
        if (comp == null || comp.BeaconDef == null)
        {
            return false;
        }
        return base.Available();
    }

    protected override bool TryCastShot()
    {
        var comp = BeltComp;
        if (comp == null || comp.BeaconDef == null)
        {
            return false;
        }

        var holder = caster as ThingWithComps;
        var reloadable = holder?.GetComp<CompApparelReloadable>();
        if (reloadable == null || !reloadable.CanBeUsed(out _))
        {
            return false;
        }

        var map = caster.Map;
        var cell = currentTarget.Cell;
        if (map == null || !cell.IsValid || !cell.InBounds(map))
        {
            return false;
        }

        var beacon = GenSpawn.Spawn(comp.BeaconDef, cell, map) as ThingWithComps;
        if (beacon == null)
        {
            return false;
        }

        // 信标记住投放者的阵营，供 IFF 敌我识别使用（Thing.Faction 在 1.7 为只读，存于 comp）。
        var wearer = caster as Apparel;
        var beaconComp = beacon.GetComp<CompEWDroneBeacon>();
        beaconComp?.SetCasterFaction(wearer?.Wearer?.Faction);

        reloadable.UsedOnce();
        return true;
    }
}
