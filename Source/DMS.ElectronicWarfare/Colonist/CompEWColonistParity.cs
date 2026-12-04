using Verse;

namespace DMS.ElectronicWarfare.Colonist;

/// <summary>
/// 殖民者化标记：挂上本 comp 的单位在玩家阵营时按殖民者对待——
/// 出现在顶部殖民者栏（含头像）、参与社交/看法/恋爱、右键交互与工作页与殖民者一致（详见各 Patch_）。
/// 与 CompEWIndependentAgent（觉醒/征召/远行队）互补：那是"能独立行动"，这是"按殖民者呈现与互动"。
/// </summary>
public class CompProperties_EWColonistParity : CompProperties
{
    public CompProperties_EWColonistParity()
    {
        compClass = typeof(CompEWColonistParity);
    }
}

/// <summary>
/// 生命周期钩子：生成与读档后触发基建补建，并向全局注册表登记（补丁热路径 O(1) 判定用）。
/// 敌对阵营的同种单位不受影响——所有判定都要求玩家阵营。
/// </summary>
public class CompEWColonistParity : ThingComp
{
    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        GameComponent_EWColonistParity.NotifyParityPawnTouched(parent as Pawn);
    }

    public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
    {
        base.PostDeSpawn(map, mode);
        GameComponent_EWColonistParity.NotifyParityPawnTouched(parent as Pawn);
    }

    public override void PostDestroy(DestroyMode mode, Map previousMap)
    {
        base.PostDestroy(mode, previousMap);
        GameComponent_EWColonistParity.NotifyParityPawnTouched(parent as Pawn);
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        // 读档（ResolvingCrossRefs）阶段对象图尚未稳定，交给 GameComponent 的延迟队列统一补建。
        GameComponent_EWColonistParity.QueueEnsureInfrastructure(parent as Pawn);
        // 2026-12-04 实证：读档时世界段（含职位持有者校验）先于地图段初始化，注册只靠 Spawn/Tick
        // 会晚一拍——暴露阶段就尝试登记（LoadingVars 时派系未解析会自动无操作，幂等），
        // 尽量缩小注册表在读档期间为空的窗口。职位校验那一路已改为无状态判定（见
        // Patch_EWIdeoRoleAssignment），不依赖这里；此处惠及其它潜在的读档期消费者。
        GameComponent_EWColonistParity.NotifyParityPawnTouched(parent as Pawn);
    }

    public override void CompTick()
    {
        base.CompTick();
        // 惰性兜底：转阵营（DEV Recruit、贸易获得）不触发 SpawnSetup，用节流检查补登记。
        if (parent.IsHashIntervalTick(60))
        {
            GameComponent_EWColonistParity.NotifyParityPawnTouched(parent as Pawn);
        }
    }
}
