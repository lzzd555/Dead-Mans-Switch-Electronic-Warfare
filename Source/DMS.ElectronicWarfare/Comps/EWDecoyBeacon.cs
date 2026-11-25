using Verse;
using Verse.AI;

namespace DMS.ElectronicWarfare.Comps;

/// <summary>
/// 诱饵无人机实体：实现 IAttackTarget，使周围 24 格内符合条件的单位（受两项封存科技强化）
/// 可直接将其作为远程与近战攻击目标。
/// </summary>
public class EWDecoyBeacon : ThingWithComps, IAttackTarget
{
    public CompEWDroneBeacon BeaconComp => GetComp<CompEWDroneBeacon>();

    Thing IAttackTarget.Thing => this;

    public LocalTargetInfo TargetCurrentlyAimingAt => LocalTargetInfo.Invalid;

    public float TargetPriorityFactor => 100f;

    public bool ThreatDisabled(IAttackTargetSearcher disabledFor)
    {
        return Destroyed || !Spawned;
    }
}
