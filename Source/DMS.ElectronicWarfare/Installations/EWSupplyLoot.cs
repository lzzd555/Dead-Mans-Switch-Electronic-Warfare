using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

public static partial class EWInstallationLoot
{
    // One peripheral budget per installation, including every gun and item of
    // armour. Core rewards, the research route and salvage are accounted separately.
    private static readonly Dictionary<string, IntRange> SupplyBudgets = new()
    {
        ["relay"] = new(2500, 4000), ["transfer"] = new(4000, 6000),
        ["archives"] = new(3000, 5000), ["dispatch"] = new(6000, 9000),
        ["refit"] = new(8000, 12000), ["array"] = new(10000, 15000),
        ["range"] = new(12000, 18000), ["compute"] = new(15000, 22000),
        ["blueprint"] = new(18000, 25000), ["vault"] = new(18000, 25000)
    };

    private static readonly string[] SmallArms =
    {
        "DMS_TacticalPistol", "DMS_Revolver", "DMS_KnuckledusterRevolver",
        "DMS_SurvivalRifle", "DMS_PDW", "DMS_Gun_RecoillessLight"
    };
    private static readonly string[] Rifles =
    {
        "DMS_AssaultRifle", "DMS_AntiMaterialRifle", "DMS_ZlobinRifle", "DMS_VykhlopRifle",
        "DMS_KS23K", "DMS_PKM", "DMS_YekaterinRifle", "DMS_AtlantGrenadeLauncher"
    };
    private static readonly string[] HeavyWeapons =
    {
        "DMS_SniperCannon", "DMS_Gun_MK44_Autocannon", "DMS_Gun_2A38M", "DMS_Gun_DawnbladeM",
        "DMS_Gsh30Gatlinggun", "DMS_AerialAutocannon", "DMS_KordMachineGun", "DMS_VladimirovMachineGun"
    };
    private static readonly string[] BodyArmour =
    {
        "DMS_Apparel_TacticalHelmet", "DMS_Apparel_TacticalVest", "DMS_Apparel_ArrayHelmet"
    };
    private static readonly string[] PremiumGear =
    {
        "DMS_Apparel_PowerSkeleton", "DMS_Apparel_ArrayHelmet", "DMS_Apparel_TacticalVest",
        "DMS_AntiMaterialRifle", "DMS_AssaultRifle", "DMS_VykhlopRifle",
        "DMS_SyntheticArm", "DMS_SyntheticEye", "BionicEye", "BionicArm"
    };

    private static float Value(List<Thing> items) => items.Sum(t => t.MarketValue * t.stackCount);

    private static void Equip(List<Thing> items, IEnumerable<string> pool, float allowance, bool premium = false, float preferAtLeast = 0f)
    {
        // Ancient Corps is optional. The DMS Core options remain in every pool.
        var choices = pool.Select(Item).Where(d => d != null && d.BaseMarketValue > 0f)
            .OrderBy(d => d.BaseMarketValue).ToList();
        float limit = premium ? allowance / 1.35f : allowance;
        var inBudget = choices.Where(d => d.BaseMarketValue <= limit && items.All(t => t.def != d)).ToList();
        // Prefer serviceable gear over low-value sidearms in the armoury.
        // Prices can change under CE, so fall back to the best affordable choice.
        var preferred = inBudget.Where(d => d.BaseMarketValue >= preferAtLeast).ToList();
        var chosen = preferred.Count > 0 ? preferred.RandomElement()
            : inBudget.Count > 0 ? inBudget[^1] : choices[0];
        Add(items, chosen.defName);
        if (premium)
            items[^1].TryGetComp<CompQuality>()?.SetQuality(Rand.Chance(0.4f) ? QualityCategory.Excellent
                : QualityCategory.Good, ArtGenerationContext.Outsider);
    }

    private static void FillWeapons(string role, List<Thing> items, float allowance, bool advanced)
    {
        switch (role)
        {
            case "weapon":
                Equip(items, advanced ? SmallArms.Concat(Rifles) : SmallArms, allowance, preferAtLeast: advanced ? 300f : 100f);
                break;
            case "armory":
                Equip(items, BodyArmour, allowance * 0.3f, preferAtLeast: 200f);
                Equip(items, advanced ? Rifles : SmallArms, allowance - Value(items) - 300f, preferAtLeast: 600f);
                Equip(items, SmallArms, allowance - Value(items), preferAtLeast: 400f);
                while (items.Count < 5 && Value(items) < Math.Max(1500f, allowance - 350f))
                    Equip(items, advanced ? SmallArms.Concat(Rifles) : SmallArms, allowance - Value(items),
                        preferAtLeast: 1500f - Value(items));
                break;
            case "heavy":
                Equip(items, HeavyWeapons, allowance);
                if (allowance - Value(items) >= 1900f)
                    Equip(items, HeavyWeapons, allowance - Value(items));
                break;
            case "gear":
                Equip(items, PremiumGear, allowance, premium: true, preferAtLeast: 650f);
                if (allowance - Value(items) >= 900f)
                    Equip(items, BodyArmour, allowance - Value(items), true);
                break;
        }
    }

    private readonly record struct Lot(string Name, int Min = 1, int Max = 1);
    private static readonly Lot Components = new("ComponentIndustrial", 3, 12);
    private static readonly Lot Stamped = new("ComponentStamped", 2, 8);
    private static readonly Lot Advanced = new("ComponentSpacer", 2, 5);
    private static readonly Lot Medicine = new("MedicineIndustrial", 3, 12);
    private static readonly Lot Drones = new("DMS_EW_BeaconDrone", 2, 5);
    private static readonly Lot Rations = new("DMS_CombatRation", 5, 15);
    private static readonly Lot Fibres = new("Plasfiber", 20, 55);

    private static List<Lot> StockFor(string key, string role)
    {
        var stock = role switch
        {
            "control" => new List<Lot> { Drones, Stamped, Components, new("DMS_EncryptedTransmitter"),
                new("DMS_EW_Belt_FireControl"), new("DMS_EW_Belt_Decoy") },
            "data" => new List<Lot> { Stamped, Components, Drones, new("DMS_EncryptedTransmitter"),
                new("PulsarEmitterUnit"), new("DMS_EW_Belt_Jamming") },
            "workshop" => new List<Lot> { Stamped, Fibres, Components, new("Artifuscle", 20, 50),
                new("Plasteel", 15, 45), new("ReinforcedBarrel", 1, 2) },
            "crew" => new List<Lot> { Rations, Medicine, new("MealSurvivalPack", 5, 16),
                new("Neutroamine", 20, 45), new("MedicineUltratech", 2, 5), new("DMS_ProstheticEye") },
            "power" => new List<Lot> { Stamped, Components, new("Chemfuel", 30, 70),
                new("Plasteel", 15, 40), new("PulsarEmitterUnit") },
            _ => new List<Lot> { Rations, Medicine, Components, Stamped, new("MealSurvivalPack", 5, 16),
                new("Plasteel", 10, 30), new("Steel", 40, 100) }
        };
        stock.Add(Advanced);
        if (key == "refit" && role is ("workshop" or "crew" or "store"))
            stock.Add(new Lot(new[] { "DMS_SyntheticEye", "DMS_SyntheticArm", "DMS_ProstheticArm",
                "DMS_ProstheticLeg", "DMS_SyntheticKidney" }.RandomElement()));
        if (key is ("range" or "blueprint") && role is ("workshop" or "store"))
            stock.Add(new("DMS_EW_Belt_ServoLock"));
        if (role is "data" or "control")
        {
            if (CanResearchFrom(Item("DMS_DataCache_Restricted"))) stock.Add(new("DMS_DataCache_Restricted"));
            if (key is "compute" or "array" or "vault" or "blueprint")
            {
                stock.Add(new("ComponentTransmitter"));
                if (CanResearchFrom(Item("DMS_DataCache_Sealed"))) stock.Add(new("DMS_DataCache_Sealed"));
            }
        }
        return stock;
    }

    private static void FillSupplies(string key, string role, List<Thing> box, float target)
    {
        // Roll sets of complementary items. Leave enough for the next picks,
        // then use the remaining value to increase one stack at a time.
        var stock = StockFor(key, role);
        stock.Shuffle();
        int count = target < 600f ? 3 : target < 1100f ? 4 : Rand.RangeInclusive(4, 6);
        // Let a useful high-value part lead a specialized batch. Averaging
        // the full allowance across the cheap stacks first prices it out.
        if (key == "refit" || target >= 1100f || Rand.Chance(0.35f))
        {
            var featured = stock.FirstOrDefault(lot => lot.Max == 1 &&
                (IsBionic(lot) || Item(lot.Name)?.BaseMarketValue >= 400f) &&
                Item(lot.Name)?.BaseMarketValue <= target - Value(box) - 200f);
            if (featured.Name != null) Add(box, featured.Name);
        }
        foreach (var lot in stock)
        {
            if (box.Count >= count) break;
            var def = Item(lot.Name);
            if (def == null || box.Any(t => t.def == def)) continue;
            float rest = target - Value(box);
            float cap = rest / (1f + (count - box.Count - 1) * 0.44f);
            float price = Math.Max(1f, def.BaseMarketValue);
            int qty = Math.Min(Math.Min(lot.Max, def.stackLimit), (int)(cap / price));
            if (qty >= lot.Min)
                Add(box, lot.Name, Rand.RangeInclusive(lot.Min, qty));
        }
        foreach (var lot in new[] { Components, Stamped, Medicine })
        {
            if (box.Select(t => t.def).Distinct().Count() >= 3) break;
            if (box.All(t => t.def.defName != lot.Name)) Add(box, lot.Name, lot.Min);
        }
        // Grow the chosen stacks first to preserve the room's identity.
        foreach (var item in box)
        {
            var lot = stock.Find(c => c.Name == item.def.defName);
            int room = Math.Min(lot.Max, item.def.stackLimit) - item.stackCount;
            int increase = (int)((target - Value(box)) / Math.Max(1f, item.MarketValue));
            item.stackCount += Math.Max(0, Math.Min(room, increase));
        }
        float balance = target - Value(box);
        if (balance >= 200f)
        {
            var extra = box.FirstOrDefault(t => t.def.defName == Advanced.Name);
            int qty = Math.Min(5, (int)(balance / Item(Advanced.Name).BaseMarketValue));
            if (extra != null) extra.stackCount = Math.Min(extra.def.stackLimit, extra.stackCount + qty);
            else if (qty > 0) Add(box, Advanced.Name, qty);
        }

        static bool IsBionic(Lot lot) => lot.Name.StartsWith("DMS_Synthetic", StringComparison.Ordinal) ||
            lot.Name.StartsWith("DMS_Prosthetic", StringComparison.Ordinal);
    }

    internal static List<List<Thing>> RollSupplies(string key, List<string> roles)
    {
        var result = roles.Select(_ => new List<Thing>()).ToList();
        var supplies = new List<int>();
        var budget = SupplyBudgets[key];
        int spread = budget.max - budget.min;
        float remaining = Rand.RangeInclusive(budget.min + spread / 4, budget.max - spread / 8);
        for (int i = 0; i < roles.Count; i++)
        {
            float allowance = roles[i] switch
            {
                "weapon" => budget.min < 6000 ? 500f : 1000f,
                "armory" => budget.min < 6000 ? 1750f : 2500f,
                "gear" => 2000f,
                "heavy" => 3800f,
                _ => 0f
            };
            if (allowance == 0) { supplies.Add(i); continue; }
            FillWeapons(roles[i], result[i], allowance, budget.min >= 6000);
            remaining -= Value(result[i]);
        }
        // Preserve a guaranteed batch of drones for itinerant operators.
        if (supplies.Count == 0) return result;
        Add(result[supplies[0]], Drones.Name, Drones.Min);
        float weight = 0;
        var shares = new float[supplies.Count];
        for (int i = 0; i < shares.Length; i++)
        {
            shares[i] = Rand.Range(0.8f, 1.2f);
            weight += shares[i];
        }
        // A richer stash makes a detour worthwhile.
        if (budget.min >= 6000)
        {
            int special = Rand.Range(0, supplies.Count);
            shares[special] += 1.5f;
            weight += 1.5f;
        }
        for (int i = 0; i < supplies.Count; i++)
        {
            int slot = supplies[i];
            FillSupplies(key, roles[slot], result[slot], remaining * shares[i] / weight);
            remaining -= Value(result[slot]);
            weight -= shares[i];
        }
        return result;
    }
}
