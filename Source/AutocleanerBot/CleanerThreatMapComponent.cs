using RimWorld;
using Verse;
using Verse.AI;

namespace AutocleanerBot;

/// <summary>
/// Per-map cached threat detector, fleet-recall flag, and optional Raid Shelter Area.
/// Zero static references retained across saves.
/// </summary>
public sealed class CleanerThreatMapComponent : MapComponent
{
    private const int ThreatCheckIntervalTicks = 30;

    public bool FleetRecallActive;
    public Area? ShelterArea;

    private bool mapThreatActive;
    private int lastThreatSeenTick = -999999;
    private int nextCheckTick;

    public bool MapThreatActive => mapThreatActive;

    public bool InAllClearCooldown
    {
        get
        {
            if (mapThreatActive)
            {
                return false;
            }

            int cooldown = AutocleanerBotMod.Config.ThreatAllClearCooldownTicks;
            return cooldown > 0 && (Find.TickManager.TicksGame - lastThreatSeenTick) < cooldown;
        }
    }

    public CleanerThreatMapComponent(Map map) : base(map)
    {
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref FleetRecallActive, "fleetRecallActive", false);
        Scribe_References.Look(ref ShelterArea, "shelterArea");
        Scribe_Values.Look(ref lastThreatSeenTick, "lastThreatSeenTick", -999999);
    }

    public override void MapComponentTick()
    {
        int now = Find.TickManager.TicksGame;
        if (now < nextCheckTick)
        {
            return;
        }

        nextCheckTick = now + ThreatCheckIntervalTicks;
        bool active = GenHostility.AnyHostileActiveThreatToPlayer(map, countDormantPawnsAsHostile: false, canBeFogged: false);
        mapThreatActive = active;
        if (active)
        {
            lastThreatSeenTick = now;
        }
    }

    public bool IsHostileNear(IntVec3 pos, float radius)
    {
        if (radius <= 0f)
        {
            return false;
        }

        float radiusSq = radius * radius;
        var targets = map.attackTargetsCache.TargetsHostileToFaction(Faction.OfPlayer);
        foreach (IAttackTarget target in targets)
        {
            if (target.Thing == null || !target.Thing.Spawned || target.ThreatDisabled(null))
            {
                continue;
            }

            if (target.Thing.Position.DistanceToSquared(pos) <= radiusSq)
            {
                return true;
            }
        }

        return false;
    }

    public Area? EffectiveShelterAreaFor(Pawn pawn)
    {
        if (ShelterArea != null && ShelterArea.Map == map && ShelterArea.TrueCount > 0)
        {
            return ShelterArea;
        }

        Area? allowed = pawn.playerSettings?.AreaRestrictionInPawnCurrentMap;
        return allowed != null && allowed.TrueCount > 0 ? allowed : null;
    }

    public bool IsAnyThreatFor(PawnAutocleanerBot bot)
    {
        if (FleetRecallActive || bot.RecalledToDock)
        {
            return true;
        }

        if (!bot.AutoShelterOnThreat)
        {
            return false;
        }

        if (AutocleanerBotMod.Config.ThreatMode == Core.ThreatDetectionMode.ProximityOnly)
        {
            return IsHostileNear(bot.Position, AutocleanerBotMod.Config.ThreatProximityRadius) || InAllClearCooldown;
        }

        return mapThreatActive || InAllClearCooldown;
    }
}
