using System;
using Verse;

namespace DMS.ElectronicWarfare;

// All times are simulation ticks. No wall clock and no live target references.
// Incidents below the current level cannot extend its deadline.
internal sealed class EWAlarmState : IExposable
{
    internal int level;
    internal string reason;
    internal IntVec3 focus = IntVec3.Invalid;
    private int expires;
    private int contactUntil;
    private int scannerUntil;
    private IntVec3 scanner = IntVec3.Invalid;
    private int previousAnomaly = -1, firstAnomaly = -1;
    private int previousLoss = -1, firstLoss = -1;
    private int lastAttack = -1, battleStarted = -1;
    private int lastFront = -1;
    private IntVec3 front = IntVec3.Invalid;

    internal bool High;
    internal int Duration => level == 0 ? 0 : (High ? 3600 : 1800) << (level - 1);
    internal bool Fighting(int now) => now < contactUntil;
    internal bool Scanning(int now) => now < scannerUntil;
    internal int Remaining(int now) => Math.Clamp(expires - now, 0, Duration);

    private void Raise(int severity, string cause, IntVec3 cell, int now)
    {
        if (severity < level) return;
        level = severity;
        reason = cause;
        focus = cell;
        expires = now + Duration;
    }

    // Keep the last two distinct events, so a window can straddle a previous one.
    private static bool Third(ref int first, ref int previous, int now, int window)
    {
        bool repeat = first >= 0 && now - first <= window;
        first = previous;
        previous = now;
        return repeat;
    }

    internal void Anomaly(string cause, IntVec3 cell, int now)
    {
        if (level > 1) return;
        // A burst of shots or shrapnel from one blast is a single incident.
        bool repeated = (previousAnomaly < 0 || now - previousAnomaly >= 120)
            && Third(ref firstAnomaly, ref previousAnomaly, now, 900);
        Raise(repeated ? 2 : 1, repeated ? "Multiple" : cause, cell, now);
    }

    internal void Scan(IntVec3 cell, int now)
    {
        if (!Scanning(now)) Anomaly("Scanner", cell, now);
        scanner = cell;
        scannerUntil = now + 31;
        if (level == 1) Raise(1, "Scanner", cell, now);
    }

    internal void Loss(IntVec3 cell, int now)
    {
        if (Third(ref firstLoss, ref previousLoss, now, 1200))
            Raise(3, "Losses", cell, now);
    }

    internal void Breach(IntVec3 cell, int now) => Raise(3, "Vault", cell, now);

    // Actual return fire counts even when rounds miss. Never read the
    // target of the verb: keep using the last confirmed area.
    internal void ReturnFire(int now)
    {
        if (level >= 2 && SustainedBattle(now)) Raise(3, "Battle", focus, now);
    }

    private bool SustainedBattle(int now)
    {
        if (lastAttack < 0 || now - lastAttack > 240) battleStarted = now;
        lastAttack = now;
        return now - battleStarted >= 720;
    }

    internal void Contact(IntVec3 cell, int now, bool attacked = false, bool camera = false)
    {
        // Two concurrent fights must be spatially distinct. A moving target
        // crossing the edge of a scanner zone is still a single contact.
        bool split = lastFront >= 0 && now - lastFront <= 300 && !front.InHorDistOf(cell, 45);
        if (!camera)
        {
            lastFront = now;
            front = cell;
            contactUntil = now + 30;
        }
        if (split || (attacked && SustainedBattle(now)))
            Raise(3, "Battle", cell, now);
        else if (level == 3)
        {
            // A live combatant keeps full alert active. A camera can update
            // the last sighting but cannot keep the whole garrison mobilized.
            focus = cell;
            if (!camera) expires = now + Duration;
        }
        else Raise(2, attacked ? "Attack" : "Sighted", cell, now);
    }

    internal void Tick(int now)
    {
        if (level == 0) return;
        if (Fighting(now) || (level == 1 && Scanning(now)))
            expires = now + Duration;
        if (now < expires) return;
        level--;
        expires += Duration;
        if (level == 1 && Scanning(now)) Raise(1, "Scanner", scanner, now);
        if (level == 0)
        {
            reason = null;
            focus = IntVec3.Invalid;
        }
    }

    public void ExposeData()
    {
        Scribe_Values.Look(ref level, "level");
        Scribe_Values.Look(ref reason, "reason");
        Scribe_Values.Look(ref focus, "focus", IntVec3.Invalid);
        Scribe_Values.Look(ref expires, "expires");
        Scribe_Values.Look(ref contactUntil, "contactUntil");
        Scribe_Values.Look(ref scannerUntil, "scannerUntil");
        Scribe_Values.Look(ref scanner, "scanner", IntVec3.Invalid);
        Scribe_Values.Look(ref previousAnomaly, "previousAnomaly", -1);
        Scribe_Values.Look(ref firstAnomaly, "firstAnomaly", -1);
        Scribe_Values.Look(ref previousLoss, "previousLoss", -1);
        Scribe_Values.Look(ref firstLoss, "firstLoss", -1);
        Scribe_Values.Look(ref lastAttack, "lastAttack", -1);
        Scribe_Values.Look(ref battleStarted, "battleStarted", -1);
        Scribe_Values.Look(ref lastFront, "lastFront", -1);
        Scribe_Values.Look(ref front, "front", IntVec3.Invalid);
    }
}
