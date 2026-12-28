using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace DMS.ElectronicWarfare;

/// <summary>Generation only. Each lord receives its own starting phase of the same circuit.</summary>
internal sealed class EWPatrolPlan
{
    internal readonly List<IntVec3> points = new();
    internal readonly List<IntVec3> checkpoints = new();
    internal readonly List<List<PawnKindDef>> teams = new();
    private readonly int priority;
    private float length;
    private int airCount, groundCount;

    internal EWPatrolPlan(int priority) => this.priority = priority;
    private float Weight => length * priority;

    internal static void Distribute(List<EWPatrolPlan> routes, List<PawnKindDef> ground, List<PawnKindDef> falcons)
    {
        if (routes.Count == 0) throw new InvalidOperationException("EW: no usable patrol routes");
        foreach (var r in routes)
        {
            // Open paths already include the return trip. Include the closing segment on loops too.
            for (int i = 0; i < r.points.Count; i++)
                r.length += r.points[i].DistanceTo(r.points[(i + 1) % r.points.Count]);
        }

        // Flights use the long lanes, never a ground escort. Where a mod
        // drastically shrinks the roster, reserve enough flights for coverage.
        int flights = Math.Max((falcons.Count + 3) / 4, Math.Min(falcons.Count, routes.Count - ground.Count));
        int cursor = 0;
        for (int i = 0; i < flights; i++)
        {
            var r = routes.OrderByDescending(r => i < routes.Count - ground.Count && r.airCount == 0)
                .ThenByDescending(r => r.Weight / (2 * r.teams.Count + 1)).First();
            int size = TeamSize(falcons.Count, flights, i);
            r.teams.Add(falcons.GetRange(cursor, size));
            r.airCount += size;
            cursor += size;
        }

        // Apportion individual guards before splitting them into squads. A
        // two-cell shuttle does not need four bodies just to cover the lane.
        for (int i = 0; i < ground.Count; i++)
        {
            var r = routes.OrderByDescending(r => r.groundCount + r.airCount == 0)
                .ThenByDescending(r => r.length > 8 && r.groundCount + r.airCount < 2)
                .ThenByDescending(r => r.Weight / (2 * (r.groundCount + r.airCount) + 1)).First();
            r.groundCount++;
        }

        cursor = 0;
        foreach (var r in routes)
        {
            int groups = (r.groundCount + 3) / 4;
            for (int i = 0; i < groups; i++)
            {
                int size = TeamSize(r.groundCount, groups, i);
                r.teams.Add(ground.GetRange(cursor, size));
                cursor += size;
            }
        }
    }

    private static int TeamSize(int count, int groups, int i) =>
        count / groups + (i < count % groups ? 1 : 0);

    internal List<IntVec3> StaggeredPath(int team)
    {
        float target = length * team / teams.Count;
        int i = 0;
        while (i + 1 < points.Count)
        {
            float segment = points[i].DistanceTo(points[i + 1]);
            if (target < segment / 2) break;
            target -= segment;
            i++;
        }
        return points.Skip(i).Concat(points.Take(i)).ToList();
    }
}
