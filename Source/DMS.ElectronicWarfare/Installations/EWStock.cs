using System.Collections.Generic;
using System.Linq;
using Verse;

namespace DMS.ElectronicWarfare;

// Scribe each lot independently. The world site owns it until map generation
// transfers the same objects to shelves and containers, without re-rolling.
public sealed class EWStock : IExposable
{
    public string role;
    public List<Thing> items;

    public static List<EWStock> Prepare(string key, EWLayoutDef plan)
    {
        var roles = plan.InventoryRoles;
        var lots = EWInstallationLoot.RollSupplies(key, roles);
        return roles.Select((role, i) => new EWStock { role = role, items = lots[i] }).ToList();
    }

    public void ExposeData()
    {
        Scribe_Values.Look(ref role, "role");
        Scribe_Collections.Look(ref items, "items", LookMode.Deep);
    }
}
