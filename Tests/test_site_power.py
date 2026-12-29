"""Check the EW plan-level room, routing and power-source constraints."""

import unittest

if __package__:
    from .test_infiltration_sites import LAYOUTS, SOURCE, cells, components, trace_lines
else:
    from test_infiltration_sites import LAYOUTS, SOURCE, cells, components, trace_lines


DIRS = ((1, 0), (0, 1), (-1, 0), (0, -1))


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
                for marker in marks:
                    room = next(room for room in rooms if marker in room)
                    self.assertFalse(room & boundary, marker)
                    self.assertTrue(cabinet_fits(room, domain - forbidden, walls), marker)

                # Cables may pass through ordinary walls but never a vault.
                connected = set().union(*(r for r in components(ground - vault) if r & marks))
                self.assertEqual(connected, ground - vault)
                self.assertTrue(all(cells(cam.text)[0] in connected for cam in plan.findall('cameras/li')))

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
        self.assertIn('Place(buried, c, owner: faction)', source)
        self.assertIn('consumer.ConnectToTransmitter(end)', source)
        self.assertIn('vault.Contains(', source)
        self.assertIn('GenAdj.CardinalDirections', source)
        self.assertIn('ThingUtility.InteractionCellWhenAt', source)
        self.assertIn('ElectricityDisabled(map)', source)
        self.assertIn('HasActivePowerSource', source)
        self.assertEqual(source.count('UpdatePowerNetsAndConnections_First()'), 1)
