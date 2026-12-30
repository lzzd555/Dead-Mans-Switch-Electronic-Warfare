using System.Collections.Generic;
using System.Reflection;
using Fortified;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace DMS.ElectronicWarfare;

/// <summary>
/// 只读取扫描器已触发的开关量，沿用 Fortified 的供电、阵营、范围和灯效判定。
/// 不持有触发者，不查询其位置、路径、隐形状态或房间。其他地图的设备不会登记。
/// </summary>
public sealed class MapComponent_EWGuardSearch : MapComponent
{
    private List<EWGuardSearchZone> zones = new();

    public MapComponent_EWGuardSearch(Map map) : base(map) { }

    internal void Register(Thing scanner, int zone)
    {
        var comp = scanner.TryGetComp<CompPerimeterScanner>();
        if (comp == null && scanner.TryGetComp<CompAlertScanner>() == null) return;
        EWGuardSearchZone group = null;
        foreach (var other in zones)
        {
            if (other.devices.Contains(scanner)) return;
            if (other.zone == zone || (comp != null && other.Overlaps(scanner, comp.Props.range))) group = other;
        }
        if (group == null)
        {
            group = new EWGuardSearchZone { zone = zone };
            zones.Add(group);
        }
        group.devices.Add(scanner);
    }

    internal bool SignalAlarm(CompAlertScanner scanner)
    {
        var group = zones.Find(z => z.devices.Contains(scanner.parent));
        if (group == null) return false;
        group.Pulse(this, scanner, GenTicks.TicksGame);
        return true;
    }

    public override void MapComponentTick()
    {
        if (zones.Count == 0 || GenTicks.TicksGame % 30 != 0) return;
        for (int i = zones.Count - 1; i >= 0; i--)
        {
            EWGuardSearchZone group = zones[i];
            group.Tick(this, GenTicks.TicksGame);
            if (group.devices.Count == 0 && !group.center.IsValid) zones.RemoveAt(i);
        }
    }

    internal bool TryGetArea(Pawn pawn, out IntVec3 center, out int radius)
    {
        foreach (var group in zones)
        {
            if (group.center.IsValid && group.responders.Contains(pawn))
            {
                center = group.center;
                radius = group.radius;
                return true;
            }
        }
        center = IntVec3.Invalid;
        radius = 0;
        return false;
    }

    public override void ExposeData()
    {
        Scribe_Collections.Look(ref zones, "ewScannerZones", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            zones ??= new();
            zones.RemoveAll(z => z == null);
        }
    }
}

/// <summary>一组同防区的设备共用一队搜索人员。登记的是守卫引用，存档中没有隐形目标引用。</summary>
public sealed class EWGuardSearchZone : IExposable
{
    private static readonly FieldInfo Triggered = AccessTools.Field(typeof(CompPerimeterScanner), "triggered");
    private const int SweepTicks = 600;
    private const int DispatchRange = 40;
    private const int SquadSize = 4;

    internal int zone;
    internal List<Thing> devices = new();
    internal List<Pawn> responders = new();
    internal IntVec3 center = IntVec3.Invalid;
    internal int radius;
    private int releaseAt;
    private int rotateAt;
    private int lastScanner = -1;
    private int nextAttempt;
    private bool dispatched;

    internal void Pulse(MapComponent_EWGuardSearch owner, CompAlertScanner scanner, int now)
    {
        // A perimeter search in progress takes priority. A camera reports a
        // fixed stretch of its lane, never a pawn or its actual location.
        var alarm = MapComponent_EWAlarm.For(owner.map);
        if (alarm == null && center.IsValid) return;
        var device = scanner.parent;
        var props = scanner.Props;
        center = device.Position;
        radius = (int)System.Math.Ceiling(props.radius);
        if (props.scanWidth > 0 && props.scanHeight > 0)
        {
            var forward = new Rot4(device.Rotation.AsInt + props.scanRotationOffset).FacingCell;
            radius = props.scanWidth / 2;
            for (int i = 1; i <= 6 && i < props.scanHeight; i++)
            {
                var next = device.Position + forward * i;
                if (!next.InBounds(owner.map) || !next.CanBeSeenOverFast(owner.map)) break;
                if (next.Walkable(owner.map)) center = next;
            }
        }
        if (alarm != null)
        {
            alarm.Sighting(center, camera: true);
            center = IntVec3.Invalid;
            return;
        }
        releaseAt = now + Rand.RangeInclusive(900, 1500);
        Dispatch(owner, device, now);
        dispatched = responders.Count != 0;
    }

    internal bool Overlaps(Thing scanner, int range)
    {
        var footprint = scanner.OccupiedRect().ExpandedBy(range);
        foreach (var other in devices)
        {
            var comp = other?.TryGetComp<CompPerimeterScanner>();
            if (comp != null && other.Spawned && footprint.Overlaps(other.OccupiedRect().ExpandedBy(comp.Props.range)))
                return true;
        }
        return false;
    }

    internal void Tick(MapComponent_EWGuardSearch owner, int now)
    {
        if (Triggered?.FieldType != typeof(bool))
        {
            Log.WarningOnce("[DMS-EW] Fortified perimeter scanner state unavailable; guard searches disabled.", 564873110);
            return;
        }
        Map map = owner.map;
        devices.RemoveAll(d => d?.Map != map || !d.Spawned || d.Faction == null || d.Faction.IsPlayer);
        responders.RemoveAll(p => !Eligible(p, map, now));

        var alarm = MapComponent_EWAlarm.For(map);
        if (alarm != null && responders.Count > 0) responders.Clear();
        int current = devices.FindIndex(d => d.thingIDNumber == lastScanner);
        int start = current < 0 ? 0 : now < rotateAt ? current : current + 1;
        for (int i = 0; i < devices.Count; i++)
        {
            Thing scanner = devices[(start + i) % devices.Count];
            var comp = scanner.TryGetComp<CompPerimeterScanner>();
            if (comp == null || !(bool)Triggered.GetValue(comp) || comp.PowerTraderComp?.PowerOn == false) continue;
            // 连续触发时轮换检查，不能让同一盏灯永久垄断调查队。
            if (!center.IsValid || scanner.thingIDNumber != lastScanner || now >= rotateAt)
            {
                if (scanner.thingIDNumber != lastScanner)
                    foreach (var pawn in responders) EWGuardAI.InterruptMovement(pawn);
                lastScanner = scanner.thingIDNumber;
                center = scanner.Position;
                radius = comp.Props.range;
                rotateAt = now + SweepTicks;
            }
            if (alarm != null)
            {
                alarm.Scan(scanner.Position);
                return;
            }
            releaseAt = 0;
            if (!dispatched && now >= nextAttempt)
            {
                Dispatch(owner, scanner, now);
                nextAttempt = now + 180;
                dispatched = responders.Count != 0;
            }
            return;
        }

        if (!center.IsValid) return;
        if (releaseAt == 0) releaseAt = now + Rand.RangeInclusive(900, 1500);
        if (now < releaseAt) return;
        foreach (var pawn in responders) EWGuardAI.InterruptMovement(pawn);
        responders.Clear();
        center = IntVec3.Invalid;
        lastScanner = -1;
        releaseAt = rotateAt = nextAttempt = 0;
        dispatched = false;
    }

    private static bool Eligible(Pawn pawn, Map map, int now)
    {
        return pawn != null && pawn.Spawned && pawn.Map == map && !pawn.Dead && !pawn.Downed
            && !pawn.InMentalState && pawn.Faction != null && !pawn.Faction.IsPlayer
            && pawn.GetLord()?.LordJob is LordJob_EWGuard { stationary: false } squad
            && squad.lord.faction == pawn.Faction && pawn.mindState.enemyTarget == null
            && !squad.StateFor(pawn).Engaged(now);
    }

    private void Dispatch(MapComponent_EWGuardSearch owner, Thing scanner, int now)
    {
        var candidates = new List<(Pawn pawn, int score)>();
        foreach (var lord in owner.map.lordManager.lords)
        {
            if (lord.faction != scanner.Faction || lord.LordJob is not LordJob_EWGuard { stationary: false } squad)
                continue;
            foreach (var pawn in lord.ownedPawns)
            {
                if (!Eligible(pawn, owner.map, now) || !pawn.Position.InHorDistOf(center, DispatchRange)
                    || owner.TryGetArea(pawn, out _, out _) || !pawn.CanReach(scanner, PathEndMode.Touch, Danger.Deadly))
                    continue;
                int score = pawn.Position.DistanceToSquared(center);
                if (squad.zone != zone) score += DispatchRange * DispatchRange + 1;
                candidates.Add((pawn, score));
            }
        }
        candidates.Sort((a, b) => a.score.CompareTo(b.score));
        for (int i = 0; i < candidates.Count && responders.Count < SquadSize; i++)
        {
            responders.Add(candidates[i].pawn);
            EWGuardAI.InterruptMovement(candidates[i].pawn);
        }
    }

    public void ExposeData()
    {
        Scribe_Values.Look(ref zone, "zone");
        Scribe_Collections.Look(ref devices, "devices", LookMode.Reference);
        Scribe_Collections.Look(ref responders, "responders", LookMode.Reference);
        Scribe_Values.Look(ref center, "center", IntVec3.Invalid);
        Scribe_Values.Look(ref radius, "radius");
        Scribe_Values.Look(ref releaseAt, "releaseAt");
        Scribe_Values.Look(ref rotateAt, "rotateAt");
        Scribe_Values.Look(ref lastScanner, "lastScanner", -1);
        Scribe_Values.Look(ref nextAttempt, "nextAttempt");
        Scribe_Values.Look(ref dispatched, "dispatched");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            devices ??= new();
            responders ??= new();
            devices.RemoveAll(d => d == null);
            responders.RemoveAll(p => p == null);
        }
    }
}
