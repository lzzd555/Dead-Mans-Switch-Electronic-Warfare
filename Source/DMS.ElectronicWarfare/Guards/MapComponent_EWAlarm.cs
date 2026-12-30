using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.Sound;

namespace DMS.ElectronicWarfare;

public sealed partial class MapComponent_EWAlarm : MapComponent
{
    private EWAlarmState state = new();
    private HashSet<int> fallen = new();
    private HashSet<int> unseen = new();
    private int rating;
    private int lastLevel;
    private int lastDamage = -1;
    private int lastDefender;

    public MapComponent_EWAlarm(Map map) : base(map) { }

    public override void FinalizeInit()
    {
        if (map.Parent is not EWInstallationSite site || site.MainSitePartDef?.defName is not string name
            || !name.StartsWith(EWSiteSchedule.SitePrefix, StringComparison.Ordinal)) return;
        rating = EWSiteSchedule.ChallengeRating(name.Substring(EWSiteSchedule.SitePrefix.Length));
        state.High = rating == 3;
        lastLevel = Level;
        // Orders are rebuilt from the persisted incident, using surviving guards only.
        nextDispatch = 0;
    }

    internal static MapComponent_EWAlarm For(Map map)
    {
        if (map?.Parent is not EWInstallationSite) return null;
        var alarm = map.GetComponent<MapComponent_EWAlarm>();
        return alarm?.rating >= 2 ? alarm : null;
    }

    internal int Level => state.level;
    internal string Reason => state.reason;
    internal int DurationTicks => state.Duration;
    internal int RemainingTicks => state.Remaining(GenTicks.TicksGame);
    internal bool InCombat => state.Fighting(GenTicks.TicksGame);
    internal bool ScannerActive => state.Scanning(GenTicks.TicksGame);

    internal void Scan(IntVec3 cell) => state.Scan(cell, GenTicks.TicksGame);
    internal void Noise(IntVec3 cell) => state.Anomaly("Noise", cell, GenTicks.TicksGame);
    internal void Sabotage(IntVec3 cell) => state.Anomaly("Sabotage", cell, GenTicks.TicksGame);
    internal void Vault(IntVec3 cell) => state.Breach(cell, GenTicks.TicksGame);
    internal void ReturnFire() => state.ReturnFire(GenTicks.TicksGame);
    internal void Sighting(IntVec3 cell, bool camera = false) =>
        state.Contact(cell, GenTicks.TicksGame, camera: camera);

    internal void Attack(IntVec3 cell, int defenderId)
    {
        int now = GenTicks.TicksGame;
        // Multiple pellets in the same hit are one contact. A hit identifies
        // the victim's area, never the hidden shooter's exact position.
        if (lastDamage == now && lastDefender == defenderId) return;
        lastDamage = now;
        lastDefender = defenderId;
        state.Contact(cell, now, attacked: true);
    }

    internal void GuardLost(IntVec3 cell, int defenderId)
    {
        if (!fallen.Add(defenderId)) return;
        unseen.Add(defenderId);
        state.Loss(cell, GenTicks.TicksGame);
    }

    private void CheckWrecks(int now)
    {
        // Only casualties from registered squads. The pre-placed wrecks in
        // the yard and bodies from other factions are never alarm sources.
        foreach (var thing in map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse))
        {
            if (thing is not Corpse corpse || corpse.InnerPawn is not Pawn dead ||
                !unseen.Contains(dead.thingIDNumber)) continue;
            foreach (var lord in map.lordManager.lords)
            {
                if (lord.LordJob is not LordJob_EWGuard || lord.faction != map.Parent.Faction) continue;
                foreach (var guard in lord.ownedPawns)
                {
                    if (!Available(guard) || !guard.Position.InHorDistOf(thing.Position, 14)
                        || !GenSight.LineOfSight(guard.Position, thing.Position, map, skipFirstCell: true)) continue;
                    unseen.Remove(dead.thingIDNumber);
                    state.Anomaly("Wreck", thing.Position, now);
                    return;
                }
            }
        }
    }

    public override void MapComponentTick()
    {
        if (rating < 2) return;
        int now = GenTicks.TicksGame;
        if (unseen.Count != 0 && now % 90 == 0) CheckWrecks(now);
        if (Level == 0 && lastLevel == 0) return;
        state.Tick(now);
        if (Level > lastLevel && Level >= 2 && Find.CurrentMap == map)
            (Level == 3 ? MessageTypeDefOf.ThreatBig : MessageTypeDefOf.ThreatSmall).sound?.PlayOneShotOnCamera(map);
        if (lastLevel != Level || now >= nextDispatch) Dispatch(now);
        lastLevel = Level;
    }

    public override void ExposeData()
    {
        Scribe_Values.Look(ref fullAt, "ewAlarmFullAt");
        Scribe_Deep.Look(ref state, "ewAlarmState");
        Scribe_Collections.Look(ref fallen, "ewAlarmFallen", LookMode.Value);
        Scribe_Collections.Look(ref unseen, "ewAlarmUnseen", LookMode.Value);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            state ??= new();
            fallen ??= new();
            unseen ??= new();
        }
    }
}
