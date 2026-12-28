using AutocleanerBot.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace AutocleanerBot;

public sealed class WorkGiver_BotCleanFilth : WorkGiver_Scanner
{
    private const int MinTicksSinceThickened = 10;
    private const int MaxBatchCount = 15;
    private const int RadialScanCells = 100;

    public override PathEndMode PathEndMode => PathEndMode.OnCell;
    public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForGroup(ThingRequestGroup.Filth);
    public override int MaxRegionsToScanBeforeGlobalSearch => 4;

    public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
    {
        if (pawn is not PawnAutocleanerBot || pawn.Map == null)
        {
            return [];
        }

        return pawn.Map.listerFilthInHomeArea.FilthInHomeArea;
    }

    internal IEnumerable<Thing> FilthOnFloor(Pawn pawn, int floor)
    {
        if (!LogicalFloorsCompat.Available)
        {
            return PotentialWorkThingsGlobal(pawn);
        }

        return pawn.Map.listerFilthInHomeArea.FilthInHomeArea
            .Where(t => LogicalFloorsCompat.FloorOf(t) == floor);
    }

    public override bool ShouldSkip(Pawn pawn, bool forced)
        => pawn is not PawnAutocleanerBot || pawn.Map == null || pawn.Map.listerFilthInHomeArea.FilthInHomeArea.Count == 0;

    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (pawn is not PawnAutocleanerBot || t is not Filth filth || filth.Map == null || filth.Map != pawn.Map)
        {
            return false;
        }

        return filth.Position.InAllowedArea(pawn)
            && LogicalFloorsCompat.InHomeArea(filth)
            && filth.TicksSinceThickened >= MinTicksSinceThickened
            && pawn.CanReserve(t, 1, -1, null, forced);
    }

    public override Job? JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (!HasJobOnThing(pawn, t, forced))
        {
            return null;
        }

        Job job = JobMaker.MakeJob(BotDefs.BotJob_Clean);
        job.AddQueuedTarget(TargetIndex.A, t);
        Map map = t.Map;
        int floor = LogicalFloorsCompat.FloorOf(t);
        Room? room = t.GetRoom(RegionType.Set_Passable);

        for (int i = 0; i < RadialScanCells; i++)
        {
            IntVec3 cell = t.Position + GenRadial.RadialPattern[i];
            if (!cell.InBounds(map) || RegionAndRoomQuery.RoomAt(cell, map, RegionType.Set_Passable) != room)
            {
                continue;
            }

            IReadOnlyList<Thing> things = LogicalFloorsCompat.Available
                ? LogicalFloorsCompat.ThingsAt(map, floor, cell)
                : cell.GetThingList(map);

            for (int j = 0; j < things.Count; j++)
            {
                Thing other = things[j];
                if (other != t && LogicalFloorsCompat.FloorOf(other) == floor && HasJobOnThing(pawn, other, forced))
                {
                    job.AddQueuedTarget(TargetIndex.A, other);
                }
            }

            if (job.GetTargetQueue(TargetIndex.A).Count >= MaxBatchCount)
            {
                break;
            }
        }

        if (job.targetQueueA != null && job.targetQueueA.Count >= 5)
        {
            job.targetQueueA.SortBy(targ => targ.Cell.DistanceToSquared(pawn.Position));
        }

        return LogicalFloorsCompat.SetFloor(job, floor);
    }
}

public sealed class WorkGiver_RepairBot : WorkGiver_Scanner
{
    public override PathEndMode PathEndMode => PathEndMode.Touch;
    public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForDef(BotDefs.AutocleanerBot);

    public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        => pawn.Map.listerThings.ThingsOfDef(BotDefs.AutocleanerBot);

    public override bool ShouldSkip(Pawn pawn, bool forced)
        => pawn.Map.listerThings.ThingsOfDef(BotDefs.AutocleanerBot).Count == 0;

    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (t is not PawnAutocleanerBot bot || !bot.NeedsRepair)
        {
            return false;
        }

        CleanerThreatMapComponent? threatComp = pawn.Map.GetComponent<CleanerThreatMapComponent>();
        bool underThreat = threatComp != null && (threatComp.MapThreatActive || threatComp.InAllClearCooldown);
        if (!RepairPolicy.CanColonistRepairNow(bot.IsShelteringNow, bot.IsAtSafeDock, underThreat, AutocleanerBotMod.Config))
        {
            JobFailReason.Is("AB_RepairNotSafe".Translate());
            return false;
        }

        if (bot.CurJobDef == BotDefs.BotJob_Clean || bot.CurJobDef == BotDefs.BotJob_GotoDock)
        {
            JobFailReason.Is("AB_RepairNotStationary".Translate());
            return false;
        }

        bool needsComp = RepairPolicy.RequiresComponent(
            bot.health?.summaryHealth?.SummaryHealthPercent ?? 1f,
            bot.HasDestroyedPart,
            AutocleanerBotMod.Config);

        if (needsComp && FindClosestComponent(pawn) == null)
        {
            JobFailReason.Is("AB_RepairNoComponents".Translate());
            return false;
        }

        return pawn.CanReserve(t, 1, -1, null, forced);
    }

    public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        PawnAutocleanerBot bot = (PawnAutocleanerBot)t;
        bool needsComp = RepairPolicy.RequiresComponent(
            bot.health?.summaryHealth?.SummaryHealthPercent ?? 1f,
            bot.HasDestroyedPart,
            AutocleanerBotMod.Config);

        if (!needsComp)
        {
            return JobMaker.MakeJob(BotDefs.BotJob_Repair, t);
        }

        Thing comp = FindClosestComponent(pawn)!;
        Job job = JobMaker.MakeJob(BotDefs.BotJob_Repair, t, comp);
        job.count = 1;
        return job;
    }

    private static Thing? FindClosestComponent(Pawn pawn)
        => GenClosest.ClosestThingReachable(
            pawn.Position,
            pawn.Map,
            ThingRequest.ForDef(ThingDefOf.ComponentIndustrial),
            PathEndMode.ClosestTouch,
            TraverseParms.For(pawn, pawn.NormalMaxDanger()),
            9999f,
            x => !x.IsForbidden(pawn) && pawn.CanReserve(x, 1, 1));
}
