using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Fortified;
using UnityEngine;
using Verse;

var game = Path.GetDirectoryName(File.ResolveLinkTarget(Path.Combine(args[0], "Assembly-CSharp.dll"), true)?.FullName
    ?? Path.GetFullPath(Path.Combine(args[0], "Assembly-CSharp.dll")));
var fortified = Path.GetFullPath(args[1]);
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    var file = Path.Combine(name.Name == "Fortified" ? fortified : game, name.Name + ".dll");
    return File.Exists(file) ? context.LoadFromAssemblyPath(file) : null;
};
var mod = Assembly.LoadFrom(Path.GetFullPath("Assemblies/DMS.ElectronicWarfare.dll"));
var compat = mod.GetType("DMS.ElectronicWarfare.Compatibility.GhostFaceCompatibility");
Require(compat != null, "Ghost has no optional face compatibility.");
var install = compat.GetMethod("TryInstall", BindingFlags.Static | BindingFlags.NonPublic);
Run(install);
if (args.Length > 2)
    RunWithInstalledArt(install, args[2]);

static void Require(bool condition, string message)
{
    if (!condition)
        throw new Exception(message);
}

[MethodImpl(MethodImplOptions.NoInlining)]
static void Run(MethodInfo install)
{
    const string ghost = "Things/Synthroid/Ghost/head";
    const string lady = "Things/Automatroid/seperated/ladyHead_Bald";
    var stock = new Color32(252, 224, 214, 255);
    var feature = new Color32(30, 50, 70, 255);
    var westStock = new Color32(110, 110, 110, 255);
    var original = new ModContentHolder<Texture2D>(null);
    var optional = new ModContentHolder<Texture2D>(null);
    var ext = new HumanlikeMechExtension
    {
        headGraphic = new GraphicData { texPath = ghost, drawSize = new Vector2(1.4f, 1.4f) },
        headGraphicHaired = new GraphicData { texPath = ghost, drawSize = new Vector2(1.4f, 1.4f) },
        headOffset = new Vector3(0, 0, -0.05f)
    };
    var normalHead = ext.headGraphic;
    var normalHaired = ext.headGraphicHaired;
    foreach (var direction in new[] { "_south", "_east", "_north" })
        original.contentList.Add(ghost + direction, Solid(stock));
    original.contentList.Add(ghost + "_west", Solid(westStock));

    bool Install(ModContentHolder<Texture2D> provider) =>
        (bool)install.Invoke(null, new object[] { ext, original, provider, null });

    Require(!Install(null), "Disabled provider must not install a graphic.");
    Require(ext.headGraphic == normalHead && ext.headGraphicHaired == normalHaired &&
        original.contentList.Count == 4, "Disabled provider must leave the originals untouched.");

    optional.contentList.Add(lady + "_south", Solid(feature));
    Require(!Install(optional), "A missing side asset must fall back, not install a partial graphic.");
    Require(ext.headGraphic == normalHead && ext.headGraphicHaired == normalHaired &&
        original.contentList.Count == 4, "Failed composition must not register any directions.");

    optional.contentList.Add(lady + "_east", Solid(new Color32(0, 0, 0, 0)));
    Require(!Install(optional) && ext.headGraphic == normalHead && original.contentList.Count == 4,
        "A fully transparent donor must not be used.");

    optional.contentList[lady + "_east"] = Solid(feature);
    Require(Install(optional), "Both valid donor directions should install a replacement.");
    var replacement = ext.headGraphic.texPath;
    Require(replacement != ghost && ext.headGraphicHaired.texPath == replacement &&
        ext.headGraphic.drawSize == normalHead.drawSize && ext.headGraphicHaired.drawSize == normalHaired.drawSize &&
        ext.headOffset.z == -0.05f, "Both graphics must change without changing Ghost's scale or offset.");

    var south = original.Get(replacement + "_south");
    var east = original.Get(replacement + "_east");
    Require(Sample(south, 255, 305).Equals(feature), "The front face must use the donor pixels.");
    Require(Sample(east, 313, 277).Equals(feature), "The side face must use the donor pixels.");
    Require(Sample(south, 255, 260).Equals(stock) && Sample(east, 225, 263).Equals(stock),
        "The front fringe and side hardware must keep their original pixels.");
    Require(original.Get(replacement + "_north").GetPixels32().SequenceEqual(original.Get(ghost + "_north").GetPixels32()),
        "The rear-facing sprite must be pixel-identical.");
    var west = original.Get(replacement + "_west");
    Require(west != null, "The replacement graphic must use the explicit west sprite instead of mirroring east.");
    Require(Sample(west, 313, 277).Equals(feature), "Both side face textures must use the same UV coordinates.");
    Require(Sample(west, 287, 227).Equals(westStock), "Composition must keep the west side lock intact.");
    Require(Sample(original.Get(ghost + "_south"), 255, 305).Equals(stock), "The original graphic must remain unchanged.");
    original.contentList[ghost + "_north"] = Solid(new Color32(0, 0, 0, 0));
    ext.headGraphic = normalHead;
    ext.headGraphicHaired = normalHaired;
    Require(!Install(optional) && ext.headGraphic == normalHead,
        "An unreadable rear sprite must not be replaced with an empty head.");
    Console.WriteLine("Ghost face compatibility contracts passed.");
}

[MethodImpl(MethodImplOptions.NoInlining)]
static void RunWithInstalledArt(MethodInfo install, string donorTextures)
{
    const string ghost = "Things/Synthroid/Ghost/head";
    const string lady = "Things/Automatroid/seperated/ladyHead_Bald";
    var original = new ModContentHolder<Texture2D>(null);
    var optional = new ModContentHolder<Texture2D>(null);
    var ext = new HumanlikeMechExtension
    {
        headGraphic = new GraphicData { texPath = ghost, graphicClass = typeof(Graphic_Multi) },
        headGraphicHaired = new GraphicData { texPath = ghost, graphicClass = typeof(Graphic_Multi) }
    };
    foreach (var direction in new[] { "_south", "_east", "_north", "_west" })
        original.contentList.Add(ghost + direction, ReadPng(Path.Combine("Textures", ghost + direction + ".png")));
    foreach (var direction in new[] { "_south", "_east" })
        optional.contentList.Add(lady + direction, ReadPng(Path.Combine(donorTextures, lady + direction + ".png")));

    var call = new object[] { ext, original, optional, null };
    Require((bool)install.Invoke(null, call), $"The installed textures must compose successfully: {call[3]}");
    var south = original.Get(ext.headGraphic.texPath + "_south");
    var east = original.Get(ext.headGraphic.texPath + "_east");
    Require(Sample(south, 255, 305).Equals(Sample(optional.Get(lady + "_south"), 255, 305)),
        "The real front sprite should use the donor's nose region.");
    Require(Sample(east, 313, 277).Equals(Sample(optional.Get(lady + "_east"), 301, 277)),
        "The real side sprite should align with the donor's eye.");
    var west = original.Get(ext.headGraphic.texPath + "_west");
    var headMeshes = MeshPool.GetMeshSetForSize(1.4f, 1.4f);
    var westFlipped = MeshPool.GetMetaData(headMeshes.MeshAt(Rot4.West)).flipped;
    var eastFlipped = MeshPool.GetMetaData(headMeshes.MeshAt(Rot4.East)).flipped;
    int TextureX(int screenX, bool flipped) => flipped ? west.width - 1 - screenX : screenX;
    Require(Sample(west, TextureX(198, westFlipped), 277).Equals(Sample(east, TextureX(313, eastFlipped), 277)),
        "The west-facing mesh should render the donor eye on the left.");
    var stockEast = original.Get(ghost + "_east");
    var stockWest = original.Get(ghost + "_west");
    Require(Sample(stockWest, TextureX(198, westFlipped), 277).Equals(Sample(stockEast, TextureX(313, eastFlipped), 277)),
        "With the donor disabled the west-facing mesh should render Ghost's original eye on the left.");
    for (var y = 215; y < 262; y++)
        for (var screenX = 211; screenX < 244; screenX++)
        {
            var x = TextureX(screenX, westFlipped);
            var stockPixel = Sample(stockWest, x, y);
            if (!stockPixel.Equals(Sample(stockEast, x, y)))
                Require(Sample(west, x, y).Equals(stockPixel), $"The west clips should stay intact at ({x}, {y}).");
        }
    foreach (var direction in new[] { "_south", "_east", "_north", "_west" })
    {
        var before = original.Get(ghost + direction).GetPixels32();
        var after = original.Get(ext.headGraphic.texPath + direction).GetPixels32();
        Require(before.Select(c => c.a).SequenceEqual(after.Select(c => c.a)),
            $"The real {direction} sprite must keep its original silhouette.");
    }
    Console.WriteLine("Installed Ghost and Lady texture checks passed.");
}

static Texture2D ReadPng(string path)
{
    var texture = new Texture2D(2, 2);
    Require(texture.LoadImage(File.ReadAllBytes(path)), $"Cannot decode {path}.");
    return texture;
}

static Color32 Sample(Texture2D tex, int x, int y) => tex.GetPixels32()[(511 - y) * 512 + x];

static Texture2D Solid(Color32 color)
{
    var tex = new Texture2D(512, 512, TextureFormat.RGBA32, false);
    var pixels = new Color32[512 * 512];
    Array.Fill(pixels, color);
    tex.SetPixels32(pixels);
    return tex;
}
