using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace DMS.ElectronicWarfare;

internal static class EWAlarmEvents
{
    internal static MapComponent_EWAlarm Active(Thing source)
    {
        if (Current.ProgramState != ProgramState.Playing || !source.Spawned) return null;
        var map = source.Map;
        if (map.Disposed || map == MapGenerator.mapBeingGenerated || map.Parent is not EWInstallationSite
            || map.ParentFaction == null || source.Faction != map.ParentFaction) return null;
        return MapComponent_EWAlarm.For(map);
    }

    internal static void Lost(Pawn guard, PawnLostCondition condition)
    {
        // Lord.Notify_PawnLost runs after removing the pawn from its squad
        // but before despawning it. Conversion or leaving the map is not a kill.
        if (condition == PawnLostCondition.Killed)
            Active(guard)?.GuardLost(guard.Position, guard.thingIDNumber);
    }

    internal static bool HostileHit(Thing target, DamageInfo hit) =>
        hit.Amount > 0 && hit.Def.ExternalViolenceFor(target) &&
        target.Faction is { } defender && hit.Instigator?.Faction is { } attacker &&
        attacker != defender && attacker.HostileTo(defender);

    internal static void GateHit(Building_EWVaultGate gate, DamageInfo hit)
    {
        // The interlock does not use hit points. A projectile or blast can
        // still hit it, including when aimed at an adjacent floor tile.
        if (HostileHit(gate, hit)) Active(gate)?.Vault(gate.Position);
    }

    internal static void Noise(Thing source, Thing instigator, float range)
    {
        if (Current.ProgramState != ProgramState.Playing || source?.Spawned != true) return;
        var map = source.Map;
        if (map.Disposed || map == MapGenerator.mapBeingGenerated || map.Parent is not EWInstallationSite ||
            map.ParentFaction == null || instigator?.Faction == map.ParentFaction ||
            MapComponent_EWAlarm.For(map) is not { Level: < 2 } alarm) return;

        // Reuse vanilla hearing capacity and propagation through open doors.
        // Multiple witnesses to one shot give one report, at the shot's origin.
        bool heard = false;
        void Listen(Thing _, Pawn p)
        {
            if (!heard && p.Faction == map.ParentFaction && !p.Dead && !p.Downed && !p.InMentalState
                && p.GetLord()?.LordJob is LordJob_EWGuard) heard = true;
        }
        var origin = source.Position;
        if (origin.GetRegion(map) != null)
            GenClamor.DoClamor(source, range, Listen);
        else
        {
            // A turret or the wall under a blast may occupy an impassable cell.
            foreach (var offset in GenAdj.CardinalDirections)
            {
                var adjacent = origin + offset;
                if (!adjacent.InBounds(map) || !adjacent.Walkable(map)) continue;
                GenClamor.DoClamor(source, adjacent, range - 1, Listen);
                if (heard) break;
            }
        }
        if (heard) alarm.Noise(origin);
    }
}

[HarmonyPatch(typeof(Verb), "TryCastNextBurstShot")]
internal static class Patch_EWAlarmShot
{
    private static void Postfix(Verb __instance)
    {
        // Projectile and beam verbs stamp LastShotTick only on successful fire.
        // This also covers captured turrets, which never call Pawn.Notify_UsedVerb.
        var props = __instance.verbProps;
        if (__instance.LastShotTick != GenTicks.TicksGame || !props.ai_IsWeapon ||
            (props.soundCast == null && props.soundCastTail == null && props.soundCastBeam == null) ||
            (!props.Ranged && props.defaultProjectile == null)) return;
        var caster = __instance.Caster;
        if (caster is Pawn guard && EWAlarmEvents.Active(guard) is { } alarm
            && guard.GetLord()?.LordJob is LordJob_EWGuard)
            alarm.ReturnFire();
        else
            EWAlarmEvents.Noise(caster, caster, 28f);
    }
}

[HarmonyPatch(typeof(Explosion), nameof(Explosion.StartExplosion))]
internal static class Patch_EWAlarmExplosion
{
    private static void Postfix(Explosion __instance)
    {
        // The drone's non-damaging electronic pulse is a quiet deployment.
        if (__instance.doSoundEffects && __instance.damType?.defName != "DMS_EW_ElectroFearPulse")
            EWAlarmEvents.Noise(__instance, __instance.instigator, 42f);
    }
}

[HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage))]
internal static class Patch_EWAlarmHit
{
    private static void Postfix(Pawn __instance, DamageInfo dinfo)
    {
        // A guard killed outright cannot radio its own position.
        if (!__instance.Dead && !__instance.Downed && EWAlarmEvents.Active(__instance) is { } alarm &&
            __instance.GetLord()?.LordJob is LordJob_EWGuard && EWAlarmEvents.HostileHit(__instance, dinfo))
            alarm.Attack(__instance.Position, __instance.thingIDNumber);
    }
}

[HarmonyPatch(typeof(Building), nameof(Building.Destroy))]
internal static class Patch_EWAlarmDeviceLost
{
    private static void Prefix(Building __instance, DestroyMode mode,
        out (MapComponent_EWAlarm alarm, IntVec3 cell) __state)
    {
        __state = default;
        if (mode is not (DestroyMode.KillFinalize or DestroyMode.KillFinalizeLeavingsOnly or DestroyMode.Deconstruct) ||
            __instance.def.defName is not ("DMS_PerimeterScanner" or "DMS_Building_Camera" or
                "DMS_Building_Scanner_Large" or "DMS_Building_Scanner_Small" or "DMS_Anchor")) return;
        __state = (EWAlarmEvents.Active(__instance), __instance.Position);
    }

    private static void Postfix(Building __instance, (MapComponent_EWAlarm alarm, IntVec3 cell) __state)
    {
        if (__instance.Destroyed) __state.alarm?.Sabotage(__state.cell);
    }
}
