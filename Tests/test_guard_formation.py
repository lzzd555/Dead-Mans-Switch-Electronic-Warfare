"""Guard formation contracts. Coordinate fixtures exercise the C# offset order.

No game process is started. Actual pawn motion, door crossing and speed still
need the isolated runtime scenario with a populated installation.
"""
from pathlib import Path
import re
import unittest

GUARDS = Path(__file__).resolve().parents[1] / "Source" / "DMS.ElectronicWarfare" / "Guards"
FORMATION = (GUARDS / "EWGuardFormation.cs").read_text()
PATROL = (GUARDS / "EWPatrol.cs").read_text()
MOVE = (GUARDS / "EWGuardState.cs").read_text()
OFFSETS = [
    tuple(map(int, match))
    for match in re.findall(r"\((-?\d+),\s*(-?\d+)\)", FORMATION.split("Offsets =", 1)[1].split("};", 1)[0])
]


def squad(guards, usable, forward=1):
    """One straight leg to marker (0,0). Use the same two passes as the game."""
    remaining, positions = list(guards), {}
    for gap in (2, 1):
        for side, back in OFFSETS:
            if not remaining:
                return positions
            u, v = cell = -back * forward, -side * forward
            if not usable(cell):
                continue
            if any((x - u)**2 + (y - v)**2 < gap**2 for x, y in positions.values()):
                continue
            closest = min(remaining, key=lambda p: (p[0]-u)**2 + (p[1]-v)**2)
            remaining.remove(closest)
            positions[closest] = cell
    return positions


class GuardFormationTests(unittest.TestCase):
    def test_open_lane_turnaround_and_file(self):
        pawns = [(-10, 0), (-12, 2), (-12, -2), (-13, 0)]
        open_ground = squad(pawns, lambda cell: True)
        self.assertEqual(open_ground[pawns[0]], (0, 0))
        self.assertEqual(len(set(open_ground.values())), 4)
        self.assertLess(open_ground[pawns[2]][1], 0)
        self.assertGreater(open_ground[pawns[1]][1], 0)

        # In a one-cell corridor use the centre line and leave one empty
        # cell between units. On reversal, the rearmost takes the new lead.
        lane = lambda cell: cell[1] == 0
        column = squad([(-10,0), (-12,0), (-14,0), (-16,0)], lane)
        self.assertEqual(list(column.values()), [(0,0), (-2,0), (-4,0), (-6,0)])
        reverse = squad([(x + 10, y) for x, y in column.values()], lane, -1)
        self.assertEqual(reverse[(4, 0)], (0, 0))
        self.assertEqual(set(reverse.values()), {(0,0), (2,0), (4,0), (6,0)})

    def test_door_or_short_lane_never_collapses_to_duplicate_marker(self):
        guards = [(-6, 0), (-8, 0), (-10, 0), (-12, 0)]
        clear = {(0,0), (-1,0), (-3,0), (-4,0)}  # door at (-2,0)
        self.assertEqual(set(squad(guards, clear.__contains__).values()), clear)
        self.assertEqual(len(squad(guards, lambda c: c == (0,0))), 1)
        for clause in ("gap = 2", "gap >= 1", "claimed.Add(cell)", "unassigned.RemoveAt(best)",
                       "GenSight.LineOfSight", "Reachable(candidate, cell)", "GetDoor(Map)",
                       "FirstReserverOf", "otherLord.loadID < lord.loadID"):
            self.assertIn(clause, FORMATION)
        self.assertIn("slot == pointCell", PATROL)
        self.assertIn("pawn.Position != slot", PATROL)
        self.assertIn("Advance(now)", PATROL)

    def test_alerts_override_spacing_and_job_interrupts_are_local(self):
        move = MOVE.split("internal Job NextMove", 1)[1].split("private Job WatchPost", 1)[0]
        self.assertLess(move.index("Engaged(now)"), move.index("WatchPost(pawn, now)"))
        self.assertLess(move.index("search.TryGetArea"), move.index("now < yieldUntil"))
        self.assertLess(move.index("now < yieldUntil"), move.index("FormationTarget"))
        self.assertIn("Move(dest, LocomotionUrgency.Walk)", move)
        self.assertIn("ahead.thingIDNumber >= id", MOVE)
        self.assertIn("EWGuardAI.InterruptMovement(pawn)", MOVE)
        march = MOVE.split("private static bool Marching", 1)[1].split("internal bool CanSee", 1)[0]
        for clause in ("JobGiver_EWGuardMove", "LocomotionUrgency.Walk", "stationary: false",
                       "SameDirection(pawn, ahead)", "nextCellCostLeft", "mate.pather.nextCell != next",
                       "otherEta == eta && mate.thingIDNumber > id"):
            self.assertIn(clause, march)
        self.assertNotIn("ShouldCollideWithPawns", FORMATION + MOVE)
        self.assertNotIn("MoveSpeed", FORMATION + MOVE)

    def test_watch_loop_anchored_to_post_and_serialized(self):
        watch = MOVE.split("private Job WatchPost", 1)[1].split("private Job Search", 1)[0]
        for clause in ("post + offset * steps", "cells > 3", "c.GetDoor(", "CanReserve(",
                       "pawn.Position != post", "Move(post,", "Rand.RangeInclusive(300, 600)"):
            self.assertIn(clause, watch)
        for field in ("post", "watchCell", "watchUntil", "slot", "inFormation", "yieldUntil"):
            self.assertIn(f"Scribe_Values.Look(ref {field},", MOVE)
        for field in ("waypoint", "plannedAt", "pointCell", "departAt", "regroupUntil"):
            self.assertIn(f"Scribe_Values.Look(ref {field},", PATROL)


if __name__ == "__main__":
    unittest.main()
