using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>One independent interlock per EW site map. Store positions and signed authorizations,
/// not references to terminals which can be destroyed before saving.</summary>
public sealed class EWVault : MapComponent
{
    private List<IntVec3> terminals;
    private IntVec3 gate = IntVec3.Invalid;
    private CellRect bounds;
    private int authorized;
    private bool failed;
    private bool opened;

    public EWVault(Map map) : base(map) { }

    public static void Build(Map map, Faction faction, CellRect outer, IntVec3 southDoor, List<IntVec3> terminals)
    {
        var state = map.GetComponent<EWVault>();
        if (state.gate.IsValid || !outer.EdgeCellsNoCorners.Contains(southDoor)
            || terminals.Count is < 2 or > 3 || terminals.Distinct().Count() != terminals.Count
            || terminals.Any(c => !c.InBounds(map) || outer.Contains(c)) || !outer.InBounds(map))
        {
            throw new ArgumentException("Invalid Electronic Warfare vault layout.");
        }

        var wallDef = ThingDef.Named("DMS_SuperWall");
        var gateDef = ThingDef.Named("DMS_EW_VaultGate");
        var terminalDef = ThingDef.Named("DMS_EW_VaultTerminal");
        state.gate = southDoor;
        state.bounds = outer;
        state.terminals = new List<IntVec3>(terminals);
        var gateRotation = southDoor.x == outer.minX || southDoor.x == outer.maxX ? Rot4.East : Rot4.North;
        foreach (var cell in outer.EdgeCells)
        {
            bool isGate = cell == southDoor;
            var barrier = EWInstallationBuilder.MakeBuilding(isGate ? gateDef : wallDef, faction);
            GenSpawn.Spawn(barrier, cell, map, isGate ? gateRotation : Rot4.North);
        }
        foreach (var cell in outer)
        {
            map.roofGrid.SetRoof(cell, RoofDefOf.RoofRockThick);
        }
        foreach (var cell in terminals)
        {
            // The hacking job walks to the rotated interaction cell before starting work.
            var direction = Rot4.South;
            foreach (var delta in GenAdj.CardinalDirections)
            {
                var front = cell + delta;
                if (!front.InBounds(map) || !front.Standable(map) || terminals.Contains(front)) continue;
                direction = Rot4.FromIntVec3(delta);
                break;
            }
            var console = EWInstallationBuilder.MakeBuilding(terminalDef, faction);
            GenSpawn.Spawn(console, cell, map, direction);
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref gate, "gate", IntVec3.Invalid);
        if (!gate.IsValid) return;
        Scribe_Values.Look(ref bounds, "bounds");
        Scribe_Collections.Look(ref terminals, "terminals", LookMode.Value);
        Scribe_Values.Look(ref authorized, "authorized");
        Scribe_Values.Look(ref failed, "failed");
        Scribe_Values.Look(ref opened, "opened");
    }

    internal string Report(IntVec3 position)
    {
        if (terminals == null) return null;
        int current = terminals.IndexOf(position);
        if (current < 0 && position != gate) return null;
        var lines = new List<string>();
        if (current >= 0) lines.Add("DMS.EW.VaultID".Translate(((char)('A' + current)).ToString()));
        if (failed)
            lines.Add("DMS.EW.VaultFailed".Translate());
        else if (opened)
            lines.Add("DMS.EW.VaultOpened".Translate());
        else
        {
            int count = 0;
            var pending = new List<string>();
            for (int i = 0; i < terminals.Count; i++)
            {
                if ((authorized & (1 << i)) != 0) count++;
                else if (!terminals[i].Fogged(map)) pending.Add(((char)('A' + i)).ToString());
            }
            lines.Add("DMS.EW.VaultProgress".Translate(count, terminals.Count));
            if (pending.Count > 0)
                lines.Add("DMS.EW.VaultPending".Translate(string.Join(", ", pending)));
        }
        return string.Join("\n", lines);
    }

    internal void NotifyTerminal(IntVec3 cell, bool hacked)
    {
        if (opened || failed || terminals == null) return;
        int index = terminals.IndexOf(cell);
        if (index < 0 || (authorized & (1 << index)) != 0) return;
        if (!hacked)
        {
            failed = true;
            Messages.Message("DMS.EW.VaultFailed".Translate(), new TargetInfo(cell, map),
                MessageTypeDefOf.NegativeEvent, historical: true);
            return;
        }
        authorized |= 1 << index;
        if (authorized == (1 << terminals.Count) - 1)
        {
            opened = true;
            // The sealed barrier isn't a Building_Door and cannot be directly picked or claimed.
            if (gate.GetEdifice(map) is Building_EWVaultGate barrier) barrier.DeSpawn();
        }
        Messages.Message(Report(cell), new TargetInfo(cell, map), MessageTypeDefOf.PositiveEvent,
            historical: opened);
    }

    internal IEnumerable<IntVec3> DefensePoints()
    {
        if (gate.IsValid) yield return gate;
        if (terminals == null) yield break;
        foreach (var cell in terminals)
            if (cell.GetEdifice(map) is Building_EWVaultTerminal) yield return cell;
    }

    internal bool BlocksJump(IntVec3 cell) => gate.IsValid && !opened && bounds.Contains(cell);

    internal int TerminalCoveredBy(CompRealityAnchor anchor) => terminals?.FindIndex(anchor.Covers) ?? -1;
}

// Hidden wires cannot be followed visually. Read the actual circuit so the
// label survives a save/load and disappears if the dedicated line is severed.
[HarmonyPatch(typeof(Fortified.CompSubstationPower), nameof(Fortified.CompSubstationPower.CompInspectStringExtra))]
public static class Patch_EWAnchorCabinet
{
    public static void Postfix(Fortified.CompSubstationPower __instance, ref string __result)
    {
        var map = __instance.parent.Map;
        if (map?.Parent is not EWInstallationSite || __instance.PowerNet?.powerComps is not { Count: 2 } devices) return;
        var load = devices[0] == __instance ? devices[1] : devices[0];
        var anchor = load.parent.TryGetComp<CompRealityAnchor>();
        if (anchor == null) return;
        int index = map.GetComponent<EWVault>().TerminalCoveredBy(anchor);
        if (index >= 0)
            __result += "\n" + "DMS.EW.AnchorFeed".Translate(((char)('A' + index)).ToString());
    }
}

public sealed class Building_EWVaultGate : Building
{
    // The interlock is neither a vanilla door nor a linked wall atlas. Register
    // its Wall flag explicitly so both adjoining walls use their continuous edge.
    private void RefreshJambs(Map map)
    {
        map.linkGrid.Notify_LinkerCreatedOrDestroyed(this);
        map.mapDrawer.MapMeshDirty(Position, MapMeshFlagDefOf.Things, regenAdjacentCells: true, regenAdjacentSections: false);
    }

    public override void PreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
    {
        base.PreApplyDamage(ref dinfo, out absorbed);
        EWAlarmEvents.GateHit(this, dinfo);
    }

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        RefreshJambs(map);
    }

    public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
    {
        var map = Map;
        base.DeSpawn(mode);
        RefreshJambs(map);
    }

    public override string GetInspectString() => Map?.GetComponent<EWVault>()?.Report(Position) ?? base.GetInspectString();
}

public sealed class Building_EWVaultTerminal : Building, IHackable
{
    public void OnHacked(Pawn hacker) => Map?.GetComponent<EWVault>()?.NotifyTerminal(Position, true);
    public void OnLockedOut(Pawn hacker) { }

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        var alarm = EWAlarmEvents.Active(this);
        var vault = Map?.GetComponent<EWVault>();
        var cell = Position;
        base.Destroy(mode);
        if (Destroyed && mode is DestroyMode.KillFinalize or DestroyMode.KillFinalizeLeavingsOnly or DestroyMode.Deconstruct)
            alarm?.Vault(cell);
        if (Destroyed) vault?.NotifyTerminal(cell, false);
    }

    public override string GetInspectString()
    {
        string status = Map?.GetComponent<EWVault>()?.Report(Position);
        string original = base.GetInspectString();
        if (string.IsNullOrEmpty(original)) return status ?? "";
        return string.IsNullOrEmpty(status) ? original : status + "\n" + original;
    }
}

// JumpUtility checks fog but not roof thickness; a drone can reveal the locked interior.
[HarmonyPatch(typeof(JumpUtility), nameof(JumpUtility.ValidJumpTarget))]
public static class Patch_EWVaultJump
{
    public static void Postfix(Map map, IntVec3 cell, ref bool __result)
    {
        if (__result && map?.GetComponent<EWVault>()?.BlocksJump(cell) == true)
            __result = false;
    }
}
