using System.Collections.Generic;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Abilities;

/// <summary>
/// 「系统过载」技能持有状态对账（Game.FillComponents 反射自动实例化，无需注册）：
/// 读档/新局完成（FinalizeInit）即扫描地图与世界单位——装有生物合成脑者补授、已无脑却仍持有者收回
/// （机械体豁免收回：幽灵经 PawnKindDef.abilities 持有，旧存档由 CompEWIndependentAgent 回填）。
/// 为什么不用 HediffComp 的 CompPostTick 惰性补授：读档后玩家常在暂停状态下翻单位——tick 不走，
/// 授予永远不触发（2026-12-09 实机教训：日志见幽灵在读档管线里即时补上，装脑殖民者始终没有）。
/// 运行时装/摘脑的即时授予与收回仍由 HediffComp_EWAbilityGranter 完成，这里只做读档对账。
/// </summary>
public class GameComponent_EWSystemCrashSync : GameComponent
{
    private static HediffDef brainDef;
    private static AbilityDef abilityDef;

    public GameComponent_EWSystemCrashSync(Game game)
    {
    }

    public override void FinalizeInit()
    {
        brainDef ??= DefDatabase<HediffDef>.GetNamedSilentFail("DMS_EW_BiosyntheticBrain");
        abilityDef ??= DefDatabase<AbilityDef>.GetNamedSilentFail("DMS_EW_Ability_SystemCrash");
        if (brainDef == null || abilityDef == null)
        {
            return;
        }

        foreach (var pawn in AllPawns())
        {
            var tracker = pawn.abilities;
            if (tracker == null)
            {
                continue;
            }
            bool hasBrain = pawn.health?.hediffSet?.HasHediff(brainDef) ?? false;
            bool hasAbility = tracker.GetAbility(abilityDef) != null;
            if (hasBrain && !hasAbility)
            {
                tracker.GainAbility(abilityDef);
                ElectronicWarfareMod.Log($"system crash sync: granted to {pawn.LabelShort} (biosynthetic brain)");
            }
            else if (!hasBrain && hasAbility && !pawn.RaceProps.IsMechanoid)
            {
                tracker.RemoveAbility(abilityDef);
                ElectronicWarfareMod.Log($"system crash sync: revoked from {pawn.LabelShort} (no biosynthetic brain)");
            }
        }
    }

    private static IEnumerable<Pawn> AllPawns()
    {
        if (Find.Maps != null)
        {
            foreach (var map in Find.Maps)
            {
                foreach (var pawn in map.mapPawns.AllPawnsSpawned)
                {
                    yield return pawn;
                }
            }
        }
        if (Find.World?.worldPawns != null)
        {
            foreach (var pawn in Find.World.worldPawns.AllPawnsAlive)
            {
                yield return pawn;
            }
        }
    }
}
