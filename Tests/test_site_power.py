"""Check the EW plan-level room, routing and power-source constraints."""

import unittest

if __package__:
    from .test_infiltration_sites import LAYOUTS, SOURCE, cells, components, trace_lines
else:
    from test_infiltration_sites import LAYOUTS, SOURCE, cells, components, trace_lines


DIRS = ((1, 0), (0, 1), (-1, 0), (0, -1))
ANCHOR_RADIUS = 14.9  # DMS_Anchor in DMS_ExplorationBuildings_Occultech.xml


def around(pos, cardinal=False):
    x, z = pos
    if cardinal:
        return {(x + dx, z + dz) for dx, dz in DIRS}
    return {(x + dx, z + dz) for dx in (-1, 0, 1) for dz in (-1, 0, 1)}


def cabinet_fits(room, free, walls):
    # A 2x1 substation needs an adjacent hacking cell inside the same room.
    usable = room & free
    for x, z in usable:
        for dx, dz in DIRS:
            if ((x + dx, z + dz) in usable and
                    (x - dz, z + dx) in usable and
                    (x + dz, z - dx) in walls):
                return True
    return False


class SitePowerTests(unittest.TestCase):
    def test_no_custom_cabinet_def_or_injected_translation(self):
        root = SOURCE.parents[1]
        for folder in ("Defs", "Languages"):
            for xml in (root / folder).rglob("*.xml"):
                self.assertNotIn(b"DMS_EW_Substation", xml.read_bytes(), str(xml))

    def test_indoor_hackable_feeders_can_reach_each_defense_area(self):
        self.assertEqual(len(LAYOUTS.getroot()), 10)
        for plan in LAYOUTS.getroot():
            with self.subTest(name=plan.findtext('defName')):
                def marked(key):
                    return set(cells(plan.findtext(key, '')))

                width, height = int(plan.findtext('width')), int(plan.findtext('height'))
                domain = {(x, z) for x in range(width) for z in range(height)}
                boundary = {(x, z) for x, z in domain if x in (0, width-1) or z in (0, height-1)}
                wall_lines = [li.text for li in plan.findall('walls/li')]
                perimeter = wall_lines[:int(plan.findtext('perimeterLines'))]
                fence = trace_lines([' '.join(perimeter) + ' ' + perimeter[0].split()[0]])
                outside = set().union(*(r for r in components(domain - fence) if boundary.intersection(r)))
                ground = domain - outside
                for li in plan.findall("aprons/li"):
                    (a, b), (c, d) = cells(li.text)
                    ground.update((x, z) for x in range(min(a,c), max(a,c)+1)
                                  for z in range(min(b,d), max(b,d)+1))

                doors = marked('doors') | marked('passages')
                walls = trace_lines(wall_lines + [li.text for li in plan.findall('frames/li')]) | doors
                streets = trace_lines(li.text for li in plan.findall('patrols/li'))
                crates = marked('supplies') | marked('archives')
                terminals = marked('terminals')
                vault = {(x + dx, z + dz) for x, z in marked('vault')
                          for dx in range(-5, 6) for dz in range(-5, 6)}
                reserved = set().union(*(around(point) for point in vault))
                walls -= reserved | crates | terminals
                ground |= walls | streets | reserved | crates | terminals

                forbidden = reserved | streets | marked('posts') | doors | terminals
                for camera in plan.findall('cameras/li'):
                    (x, y), (a, b) = cells(camera.text)
                    forbidden.update((x + i*(x-a), y + i*(y-b)) for i in range(3))
                for mark in doors | terminals:
                    forbidden |= around(mark, cardinal=True)
                for mark in crates | marked('cannons'):
                    forbidden |= around(mark)
                forbidden |= marked('scanners') | marked('sentries')
                marks = marked('powerRooms')
                self.assertTrue(marks)
                rooms = list(components(domain - walls - vault))
                anchors = cells(plan.findtext('realityAnchors', ''))
                if int(plan.findtext('points')) >= 20000:
                    self.assertEqual(len(anchors), 3)
                    self.assertEqual(len(set(anchors)), 3)
                    self.assertEqual(len(terminals), 3)
                else:
                    # The 15,000-point proving ground also has three terminals.
                    self.assertEqual(anchors, [])
                for anchor, terminal in zip(anchors, cells(plan.findtext('terminals', ''))):
                    self.assertNotIn(anchor, forbidden)
                    room = next(r for r in rooms if terminal in r)
                    self.assertIn(anchor, room)
                    self.assertFalse(room & boundary)
                    ax, az = anchor
                    field = {(x, z) for x, z in ground
                             if (x-ax)**2 + (z-az)**2 <= ANCHOR_RADIUS**2}
                    self.assertEqual(terminals & field, {terminal})
                    self.assertTrue(around(terminal, cardinal=True) <= field)
                    # Exclude the whole field before fitting either tile or the interaction cell.
                    forbidden |= field
                for marker in marks:
                    room = next(room for room in rooms if marker in room)
                    self.assertFalse(room & boundary, marker)
                    self.assertTrue(cabinet_fits(room, domain - forbidden, walls), marker)

                # Cables may pass through ordinary walls but never a vault.
                connected = set().union(*(r for r in components(ground - vault) if r & marks))
                self.assertEqual(connected, ground - vault)
                self.assertTrue(set(anchors) <= connected)
                self.assertTrue(all(cells(cam.text)[0] in connected for cam in plan.findall('cameras/li')))

    def test_anchors_use_live_fields_and_protect_cabinet_access(self):
        builder = (SOURCE / 'Installations/GenStep_EWInstallation.cs').read_text()
        defenses = (SOURCE / 'Installations/EWInstallationDefenses.cs').read_text()
        power = (SOURCE / 'Installations/EWInstallationPower.cs').read_text()
        self.assertLess(builder.index('PlaceRealityAnchors(terminals);'), builder.index('ConnectPower();'))
        self.assertIn('ThingDef.Named("DMS_Anchor")', defenses)
        self.assertIn('PlaceDevice(def, pos).TryGetComp<CompRealityAnchor>()', defenses)
        self.assertIn('anchor.Covers(terminal.Position)', defenses)
        self.assertIn('anchor.Covers(terminal.InteractionCell)', defenses)
        self.assertIn('!realityAnchors.Any(anchor => anchor.Covers(c))', power)
        self.assertIn('!free.Contains(access) || !area.All(free.Contains)', power)

    def test_dedicated_anchor_circuits_leave_a_gap_between_transmitters(self):
        power = (SOURCE / 'Installations/EWInstallationPower.cs').read_text()
        self.assertIn('d.parent.TryGetComp<CompRealityAnchor>() == null', power)
        self.assertIn('foreach (var consumer in shared)', power)
        self.assertIn('foreach (var consumer in devices)', power)
        self.assertLess(power.index('WireAnchors(cabinet,'), power.index('FeedRoutes(slots.Select'))
        self.assertIn('foreach (var d in GenAdj.CardinalDirections) cells.Add(pos + d)', power)
        self.assertIn('!slot.Footprint.Any(blocked.Contains)', power)
        self.assertIn('branch.Concat(slot.Footprint)', power)
        self.assertIn('blocked.UnionWith(isolated)', power)
        self.assertIn('slot.Footprint.Any(isolated.Contains)', power)
        self.assertIn('blocked.Contains(next)', power)

        # Each fixed consumer gets a transmitter under its own tile. Edge contact
        # with a camera once merged two anchor branches into the defense grid.
        for plan in LAYOUTS.getroot():
            anchors = cells(plan.findtext('realityAnchors', ''))
            fixed = {cells(c.text)[0] for c in plan.findall('cameras/li')}
            for tag in ('scanners', 'sentries', 'cannons', 'largeTowers', 'smallTowers'):
                fixed.update(cells(plan.findtext(tag, '')))
            for anchor in anchors:
                with self.subTest(site=plan.findtext('defName'), anchor=anchor):
                    neighbors = around(anchor, cardinal=True) | {anchor}
                    self.assertFalse(neighbors & fixed)
                    self.assertEqual(neighbors & set(anchors), {anchor})

    def test_real_transmitters_and_once_only_startup(self):
        source = (SOURCE / 'Installations/EWInstallationPower.cs').read_text()
        builder = (SOURCE / 'Installations/GenStep_EWInstallation.cs').read_text()
        self.assertLess(builder.index('RoofRooms();'), builder.index('ConnectPower();'))
        self.assertLess(builder.index('PlaceDefenses();'), builder.index('ConnectPower();'))
        self.assertLess(builder.index('ConnectPower();'), builder.index('Furnish();'))
        self.assertNotIn('"DMS_EW_Substation"', builder + source)
        for def_name in ('DMS_SubstationCabinet', 'HiddenConduit'):
            self.assertIn('"' + def_name + '"', source)
        self.assertNotIn('PowerConduit', source)
        self.assertIn('Place(buried, c)', source)
        self.assertIn('MakeBuilding(def, faction, stuff)', builder)
        self.assertIn('consumer.ConnectToTransmitter(end)', source)
        self.assertIn('vault.Contains(', source)
        self.assertIn('GenAdj.CardinalDirections', source)
        self.assertIn('ThingUtility.InteractionCellWhenAt', source)
        self.assertIn('ElectricityDisabled(map)', source)
        self.assertIn('HasActivePowerSource', source)
        self.assertEqual(source.count('UpdatePowerNetsAndConnections_First()'), 1)
