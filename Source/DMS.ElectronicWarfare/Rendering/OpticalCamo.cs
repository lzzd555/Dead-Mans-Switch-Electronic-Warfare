using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Rendering;

[DefOf]
public static class CamoDefOf
{
    public static HediffDef DMS_EW_H_ActiveCamouflage;
    public static HediffDef DMS_EW_H_StealthCloaked;
    public static ShaderDef DMS_EW_OpticalCamo;

    static CamoDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(CamoDefOf));
}

public class CamoNodeProperties : PawnRenderNodeProperties
{
    public CamoNodeProperties()
    {
        nodeClass = typeof(CamoNode);
        workerClass = typeof(CamoNodeWorker);
        pawnType = RenderNodePawnType.Any; // 包括使用 HumanlikeMech 渲染树的幽灵
        useGraphic = false;
    }
}

public class CamoNode : PawnRenderNode
{
    // 渲染树在并行预绘制的最后才填入矩阵。只保留本树的列表引用，在主线程读取。
    internal IReadOnlyList<PawnGraphicDrawRequest> Requests;

    public CamoNode(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree)
        : base(pawn, props, tree) { }
}

public class CamoNodeWorker : PawnRenderNodeWorker
{
    private static readonly int CamoData = Shader.PropertyToID("_CamoData");

    public override bool CanDrawNow(PawnRenderNode node, PawnDrawParms parms)
    {
        if (!parms.flags.FlagSet(PawnRenderFlags.Invisible) || parms.dead || parms.Portrait
            || parms.Cache || parms.Statue || parms.DrawNow || !base.CanDrawNow(node, parms))
        {
            return false;
        }

        // 两种隐身增删时原版都会重建渲染树，按实际状态选出唯一节点，与施加顺序无关。
        var set = parms.pawn.health.hediffSet;
        var winner = set.GetFirstHediffOfDef(CamoDefOf.DMS_EW_H_ActiveCamouflage)
            ?? set.GetFirstHediffOfDef(CamoDefOf.DMS_EW_H_StealthCloaked);
        return node.hediff == winner;
    }

    public override void AppendDrawRequests(PawnRenderNode node, PawnDrawParms parms, List<PawnGraphicDrawRequest> requests)
    {
        ((CamoNode)node).Requests = requests;
        requests.Add(new PawnGraphicDrawRequest(node));
    }

    public override void PostDraw(PawnRenderNode node, PawnDrawParms parms, Mesh mesh, Matrix4x4 matrix)
    {
        if (!parms.pawn.Spawned || parms.pawn.Fogged()) return;

        bool active = node.hediff.def == CamoDefOf.DMS_EW_H_ActiveCamouflage;
        int periodTicks = active ? 90 : 150;
        float phase = (node.hediff.ageTicks % periodTicks) / (float)periodTicks;
        var origin = parms.matrix.Position();
        var block = node.MatPropBlock;
        block.SetVector(CamoData, new Vector4(origin.x, origin.z, phase, active ? 1f : 0f));

        // 复用本帧真正隐身的身体、头发和衣物图层。跳过武器、携带物和状态图标。
        var requests = ((CamoNode)node).Requests;
        var shader = CamoDefOf.DMS_EW_OpticalCamo.Shader;
        for (int i = 0; i < requests.Count; i++)
        {
            var part = requests[i];
            if (part.mesh == null || part.material?.shader != ShaderDatabase.Invisible) continue;
            var texture = part.material.mainTexture;
            if (texture == null) continue;
            var overlay = MaterialPool.MatFrom(new MaterialRequest(texture, shader));
            GenDraw.DrawMeshNowOrLater(part.mesh, part.preDrawnComputedMatrix, overlay, drawNow: false, block);
        }
    }
}
