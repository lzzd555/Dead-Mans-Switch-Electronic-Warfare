using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 幽灵的「不受监管」语义守卫（2026-12-07 实机：选中幽灵即 CanDraftMech NRE）。
/// 御械师与机兵间的 Overseer 关系是**双向存储**的：机兵侧（mech.relations→御械师，
/// GetOverseer 读这边）与御械师侧（mechanitor.relations→机兵，OverseenPawns 读这边）。
/// 原版人类御械师两侧都有但无害——人类不是机械体，征召/工作模式等代码不会对他们执行
/// GetOverseer 链。幽灵是机械体御械师：选中它出征召按钮时 CanDraftMech(幽灵) →
/// GetOverseer(幽灵) 读到御械师侧关系、把**它监管的机兵**当成它的监管者——机兵没有
/// mechanitor，`overseer.mechanitor.CanControlMechs` 当场 NRE。
/// 幽灵天生觉醒、永远不受控（设计定稿），此处置空 GetOverseer(幽灵)：
/// 御械师侧关系（OverseenPawns/带宽统计）不受影响，只砍掉错误的反向解析。
/// </summary>
[HarmonyPatch(typeof(MechanitorUtility), nameof(MechanitorUtility.GetOverseer))]
[HarmonyPatchCategory("DMS.EW.UncontrolledGhost")]
public static class Patch_EWUncontrolledGhost
{
    public static void Postfix(Pawn pawn, ref Pawn __result)
    {
        if (pawn != null && pawn.def.defName == "DMS_Mech_Ghost")
        {
            __result = null;
        }
    }
}
