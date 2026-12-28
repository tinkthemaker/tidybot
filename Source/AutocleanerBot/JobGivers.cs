using AutocleanerBot.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace AutocleanerBot;

public sealed class JobGiver_ManualMoveHold : ThinkNode_JobGiver
{
    public override Job? TryGiveJob(Pawn pawn)
    {
        if (pawn is not PawnAutocleanerBot bot || bot.Paused || !bot.ManualHoldActive || !bot.ManualHoldSpot.IsValid)
        {
            return null;
        }

        if (bot.Position == bot.ManualHoldSpot)
        {
            return null;
        }

        return JobMaker.MakeJob(BotDefs.BotJob_MoveToHold, bot.ManualHoldSpot);
    }
}

public sealed class JobGiver_EmergencyShelter : ThinkNode_JobGiver
{
    public override Job? TryGiveJob(Pawn pawn)
    {
        if (pawn is not PawnAutocleanerBot bot || bot.Paused || bot.ManualHoldActive || bot.Map == null)
        {
            return null;
        }

        bool sheltering = bot.IsShelteringNow;
        bool limpHome = bot.NeedsRepair && !bot.IsAtSafeDock;
        if (!sheltering && !limpHome)
        {
            return null;
        }

        IntVec3 target = DockFinder.FindBestDockSpot(bot, emergencyShelter: sheltering);
        if (!target.IsValid || bot.Position == target)
        {
            return null;
        }

        int floor = LogicalFloorsCompat.FloorOf(bot);
        bot.LastDockSpot = target;
        bot.LastDockFloor = floor;
        return LogicalFloorsCompat.SetFloor(JobMaker.MakeJob(BotDefs.BotJob_GotoDock, target), floor);
    }
}

public sealed class JobGiver_BotClean : ThinkNode_JobGiver
{
    public override Job? TryGiveJob(Pawn pawn)
    {
        if (pawn is not PawnAutocleanerBot bot || bot.Paused || bot.ManualHoldActive || bot.Map == null)
        {
            return null;
        }

        if (bot.IsShelteringNow || bot.NeedsRepair || bot.LowPower)
        {
            return null;
        }

        // Hysteresis: finish charging to ResumePowerThreshold before leaving charger.
        if (!bot.FullEnoughToResume && DockFinder.IsCellPowered(bot.Map, bot.Position))
        {
            return null;
        }

        if (BotDefs.BotWorkGiver_CleanFilth.Worker is not WorkGiver_BotCleanFilth scanner)
        {
            return null;
        }

        Danger maxDanger = bot.playerSettings?.hostilityResponse == HostilityResponseMode.Ignore
            ? Danger.Some
            : Danger.None;

        int curFloor = LogicalFloorsCompat.FloorOf(bot);
        using (LogicalFloorsCompat.OnFloor(bot.Map, curFloor))
        {
            var filth = scanner.FilthOnFloor(bot, curFloor).Where(t => scanner.HasJobOnThing(bot, t));
            Thing? best = GenClosest.ClosestThing_Global_Reachable(
                bot.Position,
                bot.Map,
                filth,
                scanner.PathEndMode,
                TraverseParms.For(bot, maxDanger));
            if (best != null)
            {
                return scanner.JobOnThing(bot, best);
            }
        }

        if (!LogicalFloorsCompat.Available)
        {
            return null;
        }

        foreach (int floor in LogicalFloorsCompat.FloorsOn(bot.Map))
        {
            if (floor == curFloor)
            {
                continue;
            }

            Thing[] sorted;
            using (LogicalFloorsCompat.OnFloor(bot.Map, floor))
            {
                sorted = scanner.FilthOnFloor(bot, floor)
                    .Where(t => scanner.HasJobOnThing(bot, t))
                    .OrderBy(t => t.Position.DistanceToSquared(bot.Position))
                    .ToArray();
            }

            for (int i = 0; i < sorted.Length; i++)
            {
                Thing t = sorted[i];
                if (LogicalFloorsCompat.CanReach(bot, t, floor, scanner.PathEndMode))
                {
                    using (LogicalFloorsCompat.OnFloor(bot.Map, floor))
                    {
                        return scanner.JobOnThing(bot, t);
                    }
                }
            }
        }

        return null;
    }
}

public sealed class JobGiver_BotDock : ThinkNode_JobGiver
{
    public override Job? TryGiveJob(Pawn pawn)
    {
        if (pawn is not PawnAutocleanerBot bot || bot.Paused || bot.ManualHoldActive || bot.Map == null)
        {
            return null;
        }

        int floor = LogicalFloorsCompat.FloorOf(bot);
        if (bot.IsOnDockPad && DockFinder.IsCellPowered(bot.Map, bot.Position))
        {
            return null;
        }

        if (bot.HomeSpot.IsValid && bot.Position == bot.HomeSpot && bot.HomeFloor == floor)
        {
            return null;
        }

        if (bot.Position == bot.LastDockSpot && floor == bot.LastDockFloor && DockFinder.IsCellPowered(bot.Map, bot.Position))
        {
            return null;
        }

        IntVec3 spot = DockFinder.FindBestDockSpot(bot, emergencyShelter: false);
        if (!spot.IsValid || spot == bot.Position)
        {
            return null;
        }

        bot.LastDockSpot = spot;
        bot.LastDockFloor = floor;
        return LogicalFloorsCompat.SetFloor(JobMaker.MakeJob(BotDefs.BotJob_GotoDock, spot), floor);
    }
}

public sealed class JobGiver_BotCharge : ThinkNode_JobGiver
{
    public override Job? TryGiveJob(Pawn pawn)
    {
        if (pawn is not PawnAutocleanerBot bot || bot.Paused || bot.ManualHoldActive || bot.Map == null)
        {
            return null;
        }

        if (bot.Charge >= bot.MaxCharge)
        {
            return null;
        }

        if (!DockFinder.IsCellPowered(bot.Map, bot.Position))
        {
            return null;
        }

        return JobMaker.MakeJob(BotDefs.BotJob_Charge);
    }
}

public sealed class JobGiver_BotWaitForRepair : ThinkNode_JobGiver
{
    public override Job? TryGiveJob(Pawn pawn)
    {
        if (pawn is not PawnAutocleanerBot bot || bot.Paused || bot.ManualHoldActive)
        {
            return null;
        }

        if (!bot.NeedsRepair)
        {
            return null;
        }

        if (!bot.IsAtSafeDock && !bot.LowPower)
        {
            return null;
        }

        return JobMaker.MakeJob(BotDefs.BotJob_WaitForRepair);
    }
}

public sealed class JobGiver_BotHostilityResponse : JobGiver_ConfigurableHostilityResponse
{
    public override Job? TryGiveJob(Pawn pawn)
    {
        if (pawn is not PawnAutocleanerBot bot || bot.Paused)
        {
            return null;
        }

        // Prevent suicidal 1-damage Attack behavior; treat Attack as Flee safely.
        if (bot.playerSettings != null && bot.playerSettings.hostilityResponse == HostilityResponseMode.Attack)
        {
            bot.playerSettings.hostilityResponse = HostilityResponseMode.Flee;
        }

        // Already sheltering/moving to dock handles threat retreat deterministically.
        if (bot.CurJobDef == BotDefs.BotJob_GotoDock || bot.CurJobDef == BotDefs.BotJob_MoveToHold)
        {
            return null;
        }

        return base.TryGiveJob(pawn);
    }
}
