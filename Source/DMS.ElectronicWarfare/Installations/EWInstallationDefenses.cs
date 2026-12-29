using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace DMS.ElectronicWarfare;

internal sealed partial class EWInstallationBuilder
{
    private readonly List<CompRealityAnchor> realityAnchors = new();

    private void PlaceRealityAnchors(List<IntVec3> terminals)
    {
        if (plan.realityAnchors.NullOrEmpty()) return;
        var def = ThingDef.Named("DMS_Anchor");
        foreach (var pos in Cells(plan.realityAnchors))
        {
            var terminal = terminals[realityAnchors.Count].GetFirstThing<Building_EWVaultTerminal>(map);
            if (terminal == null || !indoor.Contains(pos) || !Free(pos) || clearance.Contains(pos) || streets.Contains(pos))
                throw new InvalidOperationException($"[DMS-EW] {siteKey}: invalid reality anchor position {pos}.");

            var anchor = PlaceDevice(def, pos).TryGetComp<CompRealityAnchor>();
            // Covers uses the native field radius even before the network is powered.
            if (anchor == null || !anchor.Covers(terminal.Position) || !anchor.Covers(terminal.InteractionCell))
                throw new InvalidOperationException($"[DMS-EW] {siteKey}: anchor at {pos} misses terminal {terminal.Position}.");
            realityAnchors.Add(anchor);
            reserved.Add(pos);
        }
    }

    // DMS GateKeeper and Sentry have quite different ranges (59.9 and 15.9).
    // Test actual lines past the compound walls, including the random terrain.
    private static IntVec3[] SightRing(int radius) => Enumerable.Range(0, 32)
        .Select(i => new IntVec3((int)Math.Round(radius * Math.Cos(i * Math.PI / 16)), 0,
                                 (int)Math.Round(radius * Math.Sin(i * Math.PI / 16)))).ToArray();

    private static readonly IntVec3[] NearRing = SightRing(8), StreetRing = SightRing(14),
        FarRing = SightRing(24), ApproachRing = SightRing(42);

    private int VisibleDirections(IntVec3 origin, IntVec3[] ring)
    {
        int count = 0;
        foreach (var delta in ring)
        {
            var target = origin + delta;
            if (GenSight.LineOfSight(origin, target, map, skipFirstCell: true) && target.CanBeSeenOverFast(map))
                count++;
        }
        return count;
    }

    private void PlaceDefenses()
    {
        // DMS attachments face the supporting wall. Fortified scans in the
        // opposite direction. Transform both cells with the rest of the plan.
        var cameras = new List<Thing>();
        foreach (var line in plan.cameras)
        {
            var pair = Cells(line).ToArray();
            var pos = pair[0];
            var wall = pair[1];
            if (wall.GetEdifice(map)?.def != ThingDefOf.Wall || !Free(pos) || clearance.Contains(pos))
                throw new InvalidOperationException($"EW: invalid camera mount in {siteKey} at {line}");
            var facing = Rot4.FromIntVec3(wall - pos);
            cameras.Add(PlaceDevice(ThingDef.Named("DMS_Building_Camera"), pos, facing));
            // Keep the lens clear of cabinets, yard props and nearby guns.
            for (int step = 0; step <= 2; step++) reserved.Add(pos - facing.FacingCell * step);
        }

        // Keep all of the marked service areas and door approaches usable.
        var avoid = Cells(plan.posts).ToHashSet();
        foreach (var c in Cells(plan.heavyBerths).Concat(Cells(plan.mediumBerths)).Concat(Cells(plan.lightBerths)))
            avoid.UnionWith(CellRect.CenteredOn(c, 3, 3));
        foreach (var c in Cells(plan.loadingBays))
            avoid.UnionWith(CellRect.CenteredOn(c, rotation.IsHorizontal ? 5 : 9, rotation.IsHorizontal ? 9 : 5));
        var lanes = new HashSet<IntVec3>(streets);
        foreach (var line in plan.serviceRoads) Trace(line, lanes);
        bool Available(IntVec3 c) => ground.Contains(c) && !avoid.Contains(c) && !clearance.Contains(c) && Free(c);

        // The DMS tower scans visible hostiles with line of sight. It shares
        // the real power grid, but not the cloak detector's targeting rules.
        void Towers(string marks, string defName)
        {
            var tower = ThingDef.Named(defName);
            foreach (var mark in Cells(marks))
            {
                var pos = Nearby(mark, 9, c => GenAdj.OccupiedRect(c, Rot4.North, tower.size)
                    .All(v => Available(v) && !v.Roofed(map) && !lanes.Contains(v)));
                if (!pos.IsValid) throw new InvalidOperationException("EW: no watchtower position near " + mark);
                var thing = PlaceDevice(tower, pos);
                avoid.UnionWith(thing.OccupiedRect().ExpandedBy(1));
                map.GetComponent<MapComponent_EWGuardSearch>().Register(thing, Zone(pos));
            }
        }
        var scanner = Def("DMS_PerimeterScanner");
        if (scanner != null)
        {
            foreach (var mark in Cells(plan.scanners))
            {
                var pos = Nearby(mark, 8, c => Available(c) && !streets.Contains(c));
                if (!pos.IsValid) pos = Nearby(mark, 8, Available);
                if (!pos.IsValid) throw new InvalidOperationException("EW: no scanner location at " + mark);
                var thing = PlaceDevice(scanner, pos);
                sensors.Add(pos);
                EWGuardAI.RegisterScanner(thing, siteKey == "array" ? 0 : sensors.Count - 1);
            }
        }
        Towers(plan.largeTowers, "DMS_Building_Scanner_Large");
        Towers(plan.smallTowers, "DMS_Building_Scanner_Small");
        // Zone selection depends on the final perimeter scanner positions.
        foreach (var camera in cameras)
            map.GetComponent<MapComponent_EWGuardSearch>().Register(camera, Zone(camera.Position));

        var cannon = ThingDef.Named("DMS_Turret_GateKeeper");
        var sentry = ThingDef.Named("DMS_Turret_Sentry");
        var heavyMarks = Cells(plan.cannons).ToList();
        var positions = new List<IntVec3>();

        // Each heavy anchor owns its sector. Reserve later anchors as we go,
        // so a particularly open courtyard cannot take the next sector's gun.
        const int separation = 28;
        for (int i = 0; i < heavyMarks.Count; i++)
        {
            var mark = heavyMarks[i];
            float best = float.MinValue;
            var pos = IntVec3.Invalid;
            foreach (var c in GenRadial.RadialCellsAround(mark, 12, true))
            {
                if (!area.Contains(c) || c.Roofed(map) ||
                    (c.x < area.CenterCell.x) != (mark.x < area.CenterCell.x) ||
                    (c.z < area.CenterCell.z) != (mark.z < area.CenterCell.z)) continue;
                int nearest = 48 * 48;
                for (int j = 0; j < heavyMarks.Count; j++)
                {
                    if (i == j) continue;
                    var other = j < i ? positions[j] : heavyMarks[j];
                    nearest = Math.Min(nearest, c.DistanceToSquared(other));
                }
                if (nearest < separation * separation) continue;
                bool usable = true;
                foreach (var v in GenAdj.OccupiedRect(c, Rot4.North, cannon.size))
                {
                    if (!Available(v) || v.Roofed(map) || lanes.Contains(v))
                    {
                        usable = false;
                        break;
                    }
                }
                if (!usable) continue;
                int medium = VisibleDirections(c, StreetRing);
                int far = VisibleDirections(c, FarRing);
                float score = medium + 2 * far + 2 * VisibleDirections(c, ApproachRing)
                    + VisibleDirections(c, NearRing) * 0.5f - c.DistanceTo(mark)
                    + (float)Math.Sqrt(nearest) * 0.75f;
                if (far < 2 && medium < 9) score -= 100f;
                if (score > best) { best = score; pos = c; }
            }
            if (!pos.IsValid)
                throw new InvalidOperationException($"EW: no heavy gun position near {mark} for {siteKey}");
            PlaceDevice(cannon, pos);
            positions.Add(pos);
        }

        foreach (var mark in Cells(plan.sentries))
        {
            // Favor corners with a usable short field across a path. A closed
            // closet has no value, nor should a short-range tripod take a plaza.
            float best = float.MinValue;
            var pos = IntVec3.Invalid;
            foreach (var c in GenRadial.RadialCellsAround(mark, 9, true))
            {
                if (!area.Contains(c) || !Available(c) || c.Roofed(map) || streets.Contains(c)) continue;
                if (positions.Any(other => other.InHorDistOf(c, 4))) continue;
                int near = VisibleDirections(c, NearRing);
                int medium = VisibleDirections(c, StreetRing);
                if (near < 4 || medium < 1) continue;
                bool roadside = GenAdj.AdjacentCells.Any(d => lanes.Contains(c + d));
                float score = Math.Min(near, 16) + Math.Min(medium, 7) - VisibleDirections(c, FarRing)
                    + (roadside ? 3 : 0) - 1.4f * c.DistanceTo(mark);
                if (score > best) { best = score; pos = c; }
            }
            if (!pos.IsValid) pos = Nearby(mark, 14, c => Available(c) && !c.Roofed(map) && !streets.Contains(c));
            if (!pos.IsValid) throw new InvalidOperationException("EW: no sentry location at " + mark);
            PlaceDevice(sentry, pos);
            positions.Add(pos);
        }
    }

    private Thing PlaceDevice(ThingDef def, IntVec3 pos, Rot4? facing = null)
    {
        var device = Place(def, pos, rot: facing);
        devices.Add(device.TryGetComp<CompPowerTrader>() ??
            throw new InvalidOperationException("EW: missing power consumer on " + def.defName));
        return device;
    }
}
