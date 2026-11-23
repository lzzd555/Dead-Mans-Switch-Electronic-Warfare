using System;
using System.Linq;
using Fortified;
using UnityEngine;
using Verse;

namespace DMS.ElectronicWarfare.Compatibility;

[StaticConstructorOnStartup]
internal static class GhostFaceCompatibility
{
    private const string RetextureId = "DanielLBY.DeadManSwitch.SynNARTex";
    private const string GhostHead = "Things/Synthroid/Ghost/head";
    private const string LadyHead = "Things/Automatroid/seperated/ladyHead_Bald";
    private const string CompatHead = "Things/Synthroid/Ghost/DMS_EW_CompatHead";
    private const int Size = 512;

    // Trace the original Ghost face in PNG coordinates, excluding the fringe and hardware.
    private static readonly Vector2[] SouthFace =
    [
        new(200, 290), new(207, 299), new(216, 274), new(223, 259), new(232, 236),
        new(238, 245), new(245, 263), new(254, 271), new(263, 275), new(271, 250),
        new(279, 235), new(286, 252), new(294, 273), new(301, 264), new(307, 271),
        new(308, 303), new(304, 319), new(287, 328), new(255, 338), new(224, 329),
        new(204, 319), new(198, 311)
    ];

    private static readonly Vector2[] EastFace =
    [
        new(306, 218), new(320, 228), new(329, 241), new(335, 258), new(336, 266),
        new(334, 289), new(331, 307), new(323, 321), new(310, 328), new(291, 330),
        new(284, 308), new(286, 291), new(291, 278), new(298, 289), new(298, 263)
    ];

    static GhostFaceCompatibility()
    {
        var provider = LoadedModManager.RunningModsListForReading.FirstOrDefault(pack =>
            string.Equals(pack.PackageIdPlayerFacing, RetextureId, StringComparison.OrdinalIgnoreCase));
        if (provider == null)
            return;

        var ghost = DefDatabase<ThingDef>.GetNamedSilentFail("DMS_Mech_Ghost");
        if (!TryInstall(ghost?.GetModExtension<HumanlikeMechExtension>(), ghost?.modContentPack?.GetContentHolder<Texture2D>(),
            provider.GetContentHolder<Texture2D>(), out var reason))
            Log.Warning($"[DMS-EW] Ghost face retexture skipped: {reason}. Keeping the existing head graphic.");
        else
            ElectronicWarfareMod.Log("Ghost face retexture enabled.");
    }

    internal static bool TryInstall(HumanlikeMechExtension extension, ModContentHolder<Texture2D> original,
        ModContentHolder<Texture2D> donor, out string reason)
    {
        reason = null;
        if (donor == null)
            return false;
        if (original == null || extension?.headGraphic?.texPath != GhostHead || extension.headGraphicHaired?.texPath != GhostHead)
        {
            reason = "the expected Ghost head definition was not found";
            return false;
        }

        var south = original.Get(GhostHead + "_south");
        var east = original.Get(GhostHead + "_east");
        var north = original.Get(GhostHead + "_north");
        var west = original.Get(GhostHead + "_west");
        var ladySouth = donor.Get(LadyHead + "_south");
        var ladyEast = donor.Get(LadyHead + "_east");
        if (!new[] { south, east, north, west, ladySouth, ladyEast }.All(t => t != null && t.width == Size && t.height == Size))
        {
            reason = "a required 512×512 directional texture is missing or has a different size";
            return false;
        }

        Texture2D renderedSouth = null, renderedEast = null, renderedNorth = null, renderedWest = null;
        try
        {
            var southPixels = ReadPixels(south);
            var eastPixels = ReadPixels(east);
            var northPixels = ReadPixels(north);
            var westPixels = ReadPixels(west);
            var ladySide = ReadPixels(ladyEast);
            // Fortified's head mesh flips west-facing UVs, so both side textures use east-facing pixel coordinates.
            if (!Composite(southPixels, ReadPixels(ladySouth), SouthFace, 0) ||
                !Composite(eastPixels, ladySide, EastFace, 12) ||
                !Composite(westPixels, ladySide, EastFace, 12) ||
                !northPixels.Any(pixel => pixel.a >= 250))
            {
                reason = "a required texture did not contain usable head pixels";
                return false;
            }

            renderedSouth = CreateTexture(south, southPixels, "_south");
            renderedEast = CreateTexture(east, eastPixels, "_east");
            renderedNorth = CreateTexture(north, northPixels, "_north");
            renderedWest = CreateTexture(west, westPixels, "_west");
        }
        catch (Exception ex) when (ex is InvalidOperationException or IndexOutOfRangeException or ArgumentException)
        {
            UnityEngine.Object.Destroy(renderedSouth);
            UnityEngine.Object.Destroy(renderedEast);
            UnityEngine.Object.Destroy(renderedNorth);
            UnityEngine.Object.Destroy(renderedWest);
            reason = $"could not compose its textures ({ex.Message})";
            return false;
        }

        var head = CopyGraphic(extension.headGraphic);
        var haired = CopyGraphic(extension.headGraphicHaired);
        original.contentList.Add(CompatHead + "_south", renderedSouth);
        original.contentList.Add(CompatHead + "_east", renderedEast);
        original.contentList.Add(CompatHead + "_north", renderedNorth);
        original.contentList.Add(CompatHead + "_west", renderedWest);
        extension.headGraphic = head;
        extension.headGraphicHaired = haired;
        return true;
    }

    private static GraphicData CopyGraphic(GraphicData original)
    {
        var copy = new GraphicData();
        copy.CopyFrom(original);
        copy.texPath = CompatHead;
        return copy;
    }

    private static Color32[] ReadPixels(Texture2D texture)
    {
        try
        {
            return texture.GetPixels32();
        }
        catch (Exception ex) when (ex is InvalidOperationException or IndexOutOfRangeException or ArgumentException)
        {
            // RimWorld can upload compressed mod textures and discard their CPU pixels.
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32);
            var readable = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                readable.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
                return readable.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(readable);
            }
        }
    }

    private static Texture2D CreateTexture(Texture2D original, Color32[] pixels, string suffix)
    {
        var result = new Texture2D(Size, Size, TextureFormat.RGBA32, original.mipmapCount > 1)
        {
            name = CompatHead + suffix,
            filterMode = original.filterMode,
            wrapMode = original.wrapMode,
            anisoLevel = original.anisoLevel
        };
        try
        {
            result.SetPixels32(pixels);
            result.Apply();
            return result;
        }
        catch
        {
            UnityEngine.Object.Destroy(result);
            throw;
        }
    }

    private static bool Composite(Color32[] original, Color32[] donor, Vector2[] contour, int xOffset)
    {
        var minX = (int)contour.Min(p => p.x);
        var maxX = (int)contour.Max(p => p.x);
        var minY = (int)contour.Min(p => p.y);
        var maxY = (int)contour.Max(p => p.y);
        var blended = 0;
        for (var y = minY; y <= maxY; y++)
        {
            var row = (Size - 1 - y) * Size; // Unity stores pixel rows bottom-first.
            for (var x = minX; x <= maxX; x++)
            {
                var weight = MaskWeight(new Vector2(x, y), contour);
                var index = row + x;
                var source = donor[row + x - xOffset];
                var target = original[index];
                if (weight <= 0f || source.a < 250 || target.a < 250)
                    continue;

                var color = Color32.Lerp(target, source, weight);
                color.a = target.a;
                original[index] = color;
                blended++;
            }
        }
        return blended >= 100;
    }

    private static float MaskWeight(Vector2 point, Vector2[] contour)
    {
        var inside = false;
        var distanceSq = float.PositiveInfinity;
        for (var i = 0; i < contour.Length; i++)
        {
            var a = contour[i];
            var b = contour[(i + 1) % contour.Length];
            var edge = b - a;
            var delta = point - a;
            if ((a.y > point.y) != (b.y > point.y) && point.x < a.x + edge.x * delta.y / edge.y)
                inside = !inside;
            var projected = edge * Mathf.Clamp01(Vector2.Dot(delta, edge) / edge.sqrMagnitude);
            distanceSq = Mathf.Min(distanceSq, (delta - projected).sqrMagnitude);
        }
        return inside ? Mathf.Clamp01(Mathf.Sqrt(distanceSq) / 3f) : 0f;
    }
}
