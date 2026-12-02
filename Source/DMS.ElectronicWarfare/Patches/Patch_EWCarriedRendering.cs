using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 被携带单位的两处表现修正（2026-12-02，配合「救援」技能；均为类级注解，见 Patch_ExosuitRenderNodes 的说明）。
///   ① 隐形时背上的人仍可见：原版「被携带物」渲染节点（PawnRenderNodeWorker_Carried.PostDraw）直接调用
///      carriedThing.DrawNowAt，不经过节点的材质替换，所以不吃 PawnRenderFlags.Invisible——斗篷隐形后
///      穿戴者的身体不画，背上的单位却照画。这里在「携带者带隐形标志且手里有被携带物」时跳过本次绘制。
///      空手时该节点画的是武器，维持原版表现（隐形时武器仍显示）不动。
///   ② 站着被背起的人画成站立：原版 PawnUtility.GetPosture 对被携带者回落到 jobs.posture
///      （Pawn_CarryTracker 不是 IThingHolderWithDrawnPawn）——倒地者自带躺姿，未倒地的被携带者则沿用上一个
///      作业的站姿，悬在携带者背上。这里对「被携带且结果为站立」统一改为躺卧，与原版抬伤员一致。
/// </summary>
[HarmonyPatch(typeof(PawnRenderNodeWorker_Carried), nameof(PawnRenderNodeWorker_Carried.PostDraw))]
public static class Patch_EWCarriedNodeInvisible
{
    public static bool Prefix(PawnDrawParms parms)
    {
        // 只拦「隐形且背着东西」；武器绘制保持原样。
        return !(parms.pawn.carryTracker?.CarriedThing != null
                 && parms.flags.FlagSet(PawnRenderFlags.Invisible));
    }
}

[HarmonyPatch(typeof(PawnUtility), nameof(PawnUtility.GetPosture))]
public static class Patch_EWCarriedPosture
{
    public static void Postfix(Pawn p, ref PawnPosture __result)
    {
        // 每帧对每个 pawn 多次调用的热路径：先做枚举比较，被携带者才落到 CarriedBy。
        if (__result == PawnPosture.Standing && p.CarriedBy != null)
        {
            __result = PawnPosture.LayingOnGroundNormal;
        }
    }
}
