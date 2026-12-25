using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using Verse;
using DMS.ElectronicWarfare.Colonist;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 转阵营时同步登记：幽灵常以非玩家阵营生成，再经 DEV「转为玩家阵营」/ 招募 / 贸易入队。
/// 原版 Pawn.SetFaction 在改阵营的过程中就把殖民者栏标脏，栏随后重算；若此刻幽灵尚未登记，
/// 重算出的名单里就没有它，且之后没人再通知栏（2026-12-01 实机：补丁全部打上、幽灵几帧后在
/// comp tick 里登记了，栏却一直是空的）。本后置补丁在 SetFaction 返回前完成登记，
/// 登记本身会再标一次脏（NotifyColonistDisplaysDirty），保证栏用的是含幽灵的名单。
/// </summary>
[HarmonyPatch(typeof(Pawn), "SetFaction")]
public static class Patch_EWSetFaction_RegisterParity
{
    public static void Postfix(Pawn __instance)
    {
        if (__instance.RaceProps.IsMechanoid)
        {
            __instance.GetComp<CompEWIndependentAgent>()?.SyncAwakening();
            GameComponent_EWColonistParity.NotifyParityPawnTouched(__instance);
        }
    }
}
