using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DMS.ElectronicWarfare.Comps;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Patches;

/// <summary>
/// 龙骑兵框架的渲染节点注入（2026-11-30；复刻 AssemblyMaster 对其机兵的渲染兼容，自有钥匙版）。
/// 机械体穿框架不显示装备的三个原因与对应处理：
///   ① 原版 PawnRenderTree.SetupDynamicNodes 对 HumanlikeOnly 的动态节点类型直接跳过
///      非 Humanlike 单位（DMS 机兵 intelligence=ToolUser）——WG 节点根本不会被创建；
///      → postfix 手动按 apparel.RenderNodeProperties（原版字段）创建并挂载；
///   ② ShouldAddNodeToTree 对机械体树上的 WG 标签节点返回 false → postfix 放行；
///   ③ HumanlikeMech 树缺偏移/隐藏 subworker → 由 Patches/EW_ExosuitRenderTree.xml 注入
///      （偏移用 Exosuit 框架自带类型；隐藏驾驶员用本模组 PawnRenderSubWorker_EWHidePilot）。
/// 钥匙：种族 Def 挂 ExosuitPilotMarker（canPilot）；穿着判定按 thingClass 全名
/// 「Exosuit.Exosuit_Core」识别框架本体——全程不引用 Exosuit 程序集，未装框架时零影响。
/// </summary>
[HarmonyPatch(typeof(PawnRenderTree), "SetupDynamicNodes")]
public static class Patch_ExosuitRenderNodes
{
    private const string CoreThingClass = "Exosuit.Exosuit_Core";
    internal static readonly string[] WgTags = { "WGApparel", "WGApparelBody", "WGApparelHead" };

    private static MethodInfo addChild;
    private static FieldInfo nodesByTagField;
    private static FieldInfo tmpChildTagNodesField;
    private static bool resolved;

    internal static bool CanPilot(Pawn pawn)
    {
        return pawn?.def?.GetModExtension<ExosuitPilotMarker>()?.canPilot == true;
    }

    private static bool WearingCore(Pawn pawn)
    {
        return pawn.apparel?.WornApparel.Any(a => a.def.thingClass?.FullName == CoreThingClass) == true;
    }

    /// <summary>为挂钥匙且穿着框架的单位手动创建 WG 渲染节点（原版动态节点流程跳过了机械体）。
    /// 注解形式对齐本项目已实机验证的类级写法——方法级注解在实机被 PatchAll 静默跳过
    /// （2026-11-30 启动验证日志：patched methods=11，两个渲染方法 False）。</summary>
    public static void Postfix(PawnRenderTree __instance)
    {
        var pawn = __instance.pawn;
        if (!CanPilot(pawn) || !WearingCore(pawn))
        {
            return;
        }
        ResolveReflection();
        if (addChild == null)
        {
            return;
        }

        int injected = 0;
        foreach (var apparel in pawn.apparel.WornApparel)
        {
            if (apparel.def.thingClass?.FullName != CoreThingClass
                || apparel.def.apparel.RenderNodeProperties == null)
            {
                continue;
            }
            foreach (var props in apparel.def.apparel.RenderNodeProperties)
            {
                InjectNode(__instance, pawn, apparel, props);
                injected++;
            }
        }
        RelinkTaggedChildren(__instance);
        ElectronicWarfareMod.Log($"exosuit render: injected {injected} WG nodes for {pawn.LabelShort}");
    }



    private static void ResolveReflection()
    {
        if (resolved)
        {
            return;
        }
        resolved = true;
        addChild = AccessTools.Method(typeof(PawnRenderTree), "AddChild")
            ?? AccessTools.Method(typeof(PawnRenderTree), "ProcessNode")
            ?? AccessTools.Method(typeof(PawnRenderTree), "TryAddChild");
        nodesByTagField = AccessTools.Field(typeof(PawnRenderTree), "nodesByTag");
        tmpChildTagNodesField = AccessTools.Field(typeof(PawnRenderTree), "tmpChildTagNodes");
        if (addChild == null)
        {
            ElectronicWarfareMod.Log("exosuit render: AddChild not found, node injection disabled");
        }
    }

    private static void InjectNode(PawnRenderTree tree, Pawn pawn, Apparel apparel, PawnRenderNodeProperties props)
    {
        try
        {
            if (props.parentTagDef == null && apparel.def.apparel.parentTagDef != null)
            {
                props.parentTagDef = apparel.def.apparel.parentTagDef;
            }
            var node = (PawnRenderNode)Activator.CreateInstance(
                props.nodeClass ?? typeof(PawnRenderNode), pawn, props, tree);
            node.apparel = apparel;
            addChild.Invoke(tree, new object[2] { node, null });
        }
        catch (Exception ex)
        {
            Log.WarningOnce($"[DMS-EW] exosuit render node inject failed for {apparel.def.defName}: {ex.Message}",
                apparel.def.shortHash ^ 0x5A17);
        }
    }

    /// <summary>把按 tag 挂起的子节点重新指到树中对应节点（框架自身的 PostSetupApparelTags 同款逻辑，双跑无害）。</summary>
    private static void RelinkTaggedChildren(PawnRenderTree tree)
    {
        if (nodesByTagField?.GetValue(tree) is not Dictionary<PawnRenderNodeTagDef, PawnRenderNode> nodesByTag
            || tmpChildTagNodesField?.GetValue(tree) is not Dictionary<PawnRenderNodeTagDef, List<PawnRenderNode>> tmpChildTagNodes)
        {
            return;
        }
        foreach (var pair in tmpChildTagNodes)
        {
            if (nodesByTag.TryGetValue(pair.Key, out var parent))
            {
                pair.Value.ForEach(child => child.parent = parent);
            }
        }
    }
}

/// <summary>
/// WG 标签节点在机械体树上被 ShouldAddNodeToTree 拒绝时翻回允许（AssemblyMaster Patch_ShouldAdd_WG 同款）。
/// 独立类 + 类级注解（本项目实机验证的形式；方法级注解曾整体未被应用）。
/// </summary>
[HarmonyPatch(typeof(PawnRenderTree), "ShouldAddNodeToTree")]
public static class Patch_ExosuitRenderNodes_ShouldAdd
{
    public static void Postfix(PawnRenderNodeProperties props, ref bool __result, Pawn ___pawn)
    {
        if (__result || !Patch_ExosuitRenderNodes.CanPilot(___pawn) || props?.tagDef == null)
        {
            return;
        }
        if (Patch_ExosuitRenderNodes.WgTags.Contains(props.tagDef.defName))
        {
            __result = true;
        }
    }
}

/// <summary>
/// 驾驶员隐身 subworker（复刻 AssemblyMaster 的 PawnRenderSubWorker_DMS_HideBody）：
/// 挂钥匙的单位穿上龙骑兵框架时，把自身 Body / Head 节点缩放归零——只绘制框架外壳。
/// </summary>
public class PawnRenderSubWorker_EWHidePilot : PawnRenderSubWorker
{
    private static PawnRenderNodeTagDef bodyTag;
    private static PawnRenderNodeTagDef headTag;
    private static bool loaded;

    private static void Load()
    {
        if (loaded)
        {
            return;
        }
        loaded = true;
        bodyTag = PawnRenderNodeTagDefOf.Body
            ?? DefDatabase<PawnRenderNodeTagDef>.GetNamedSilentFail("Body");
        headTag = PawnRenderNodeTagDefOf.Head
            ?? DefDatabase<PawnRenderNodeTagDef>.GetNamedSilentFail("Head");
    }

    public override void TransformScale(PawnRenderNode node, PawnDrawParms parms, ref Vector3 scale)
    {
        if (scale == Vector3.zero)
        {
            return;
        }
        var pawn = parms.pawn;
        if (pawn?.def?.GetModExtension<ExosuitPilotMarker>()?.canPilot != true)
        {
            return;
        }
        if (pawn.apparel?.WornApparel.Any(a => a.def.thingClass?.FullName == "Exosuit.Exosuit_Core") != true)
        {
            return;
        }
        Load();
        if (node.Props.tagDef != bodyTag && node.Props.tagDef != headTag)
        {
            return;
        }
        // 只有树里真的挂上了 WG 框架节点才隐藏驾驶员——注入失败时保持幽灵可见，
        // 避免「身体藏了、框架没画」的两头落空（2026-11-30 实机教训）。
        if (node.tree != null
            && DefDatabase<PawnRenderNodeTagDef>.GetNamedSilentFail("WGApparelBody") is { } wgBody
            && !node.tree.TryGetNodeByTag(wgBody, out _))
        {
            return;
        }
        scale = Vector3.zero;
    }
}
