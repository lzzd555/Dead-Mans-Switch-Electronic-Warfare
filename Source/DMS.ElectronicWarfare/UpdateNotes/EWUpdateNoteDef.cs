using System.Collections.Generic;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>
/// 本地随模组发行的版本更新说明 Def。
/// 通过内置的 label / description 字段复用 RimWorld 原生 DefInjected 本地化管线。
/// </summary>
public class EWUpdateNoteDef : Def
{
    public string version = string.Empty;
    public string releaseDate = string.Empty;
    public int order;

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (var err in base.ConfigErrors())
        {
            yield return err;
        }
        if (version.NullOrEmpty())
        {
            yield return "EWUpdateNoteDef lacks a non-empty <version>.";
        }
    }
}
