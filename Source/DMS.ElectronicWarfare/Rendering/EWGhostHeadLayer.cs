using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Rendering;

public sealed class EWGhostControllerVisibility : PawnRenderSubWorker
{
    public override bool CanDrawNowSub(PawnRenderNode node, PawnDrawParms parms) =>
        parms.pawn?.story?.hairDef?.defName != EWGhostHair.Name;
}

// Only the cloned Ghost tree uses this node. SynFA still recognizes the
// original Lady path when it registers layers and switches hair styles.
public sealed class EWGhostHeadLayer : PawnRenderNode
{
    public EWGhostHeadLayer(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree)
        : base(pawn, props, tree) { }

    public override Graphic GraphicFor(Pawn pawn)
    {
        if (Props.texPath.EndsWith("/Default", System.StringComparison.Ordinal) &&
            pawn.story?.hairDef?.defName == EWGhostHair.Name)
            return pawn.story.hairDef.GraphicFor(pawn, pawn.story.HairColor);

        string path = Props.texPath;
        string texture = path.Substring(path.LastIndexOf('/') + 1) switch
        {
            "Default" => "Things/Pawn/Ghost/Hair/Default",
            "hair-back" => "Things/Pawn/Ghost/Hair/hair-back",
            "hair-up" => "Things/Pawn/Ghost/Hair/hair-up",
            _ => null
        };
        // Legacy fallback and separate hardware layers retain their baked colors.
        return texture == null ? base.GraphicFor(pawn) :
            GraphicDatabase.Get<Graphic_Multi>(texture, ShaderDatabase.Cutout, Vector2.one, Color.white);
    }
}
