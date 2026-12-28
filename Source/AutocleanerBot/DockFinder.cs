using AutocleanerBot.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace AutocleanerBot;

internal static class DockFinder
{
    private const int FloodFillLimit = 3000;

    internal static Building_BotDock? DockAt(Map? map, IntVec3 pos)
    {
        if (map == null || !pos.InBounds(map))
        {
            return null;
        }

        List<Thing> things = pos.GetThingList(map);
        for (int i = 0; i < things.Count; i++)
        {
            if (things[i] is Building_BotDock dock)
            {
                return dock;
            }
        }

        return null;
    }

    internal static bool IsCellPowered(Map map, IntVec3 pos)
    {
        Building_BotDock? dock = DockAt(map, pos);
        if (dock != null)
        {
            return dock.IsPowered;
        }

        CompPower? power = PowerConnectionMaker.BestTransmitterForConnector(pos, map);
        return power?.PowerNet != null && power.PowerNet.HasActivePowerSource;
    }

    internal static bool IsInsideSafeArea(PawnAutocleanerBot bot, IntVec3 pos)
    {
        if (bot.Map == null)
        {
            return false;
        }

        CleanerThreatMapComponent? comp = bot.Map.GetComponent<CleanerThreatMapComponent>();
        Area? area = comp?.EffectiveShelterAreaFor(bot);
        return area == null || area[pos];
    }

    internal static IntVec3 FindBestDockSpot(PawnAutocleanerBot bot, bool emergencyShelter)
    {
        Map? map = bot.Map;
        if (map == null)
        {
            return IntVec3.Invalid;
        }

        CleanerThreatMapComponent? comp = map.GetComponent<CleanerThreatMapComponent>();
        Area? requiredArea = emergencyShelter
            ? comp?.EffectiveShelterAreaFor(bot)
            : bot.playerSettings?.AreaRestrictionInPawnCurrentMap;
        if (requiredArea != null && requiredArea.TrueCount == 0)
        {
            requiredArea = null;
        }

        int floor = LogicalFloorsCompat.FloorOf(bot);
        var candidates = new List<DockCandidate>();

        // 1. Assigned Home Spot (always highest priority if reachable and standable).
        if (bot.HomeSpot.IsValid && bot.HomeSpot.InBounds(map) && bot.HomeSpot.Standable(map) && bot.HomeFloor == floor)
        {
            bool inArea = requiredArea == null || requiredArea[bot.HomeSpot];
            bool powered = IsCellPowered(map, bot.HomeSpot);
            candidates.Add(new DockCandidate(bot.HomeSpot.x, bot.HomeSpot.z, floor, DockCandidateKind.AssignedHome, inArea, powered, bot.Position.DistanceToSquared(bot.HomeSpot)));
        }

        // 2. All spawned AutocleanerBotDock pads on the map.
        List<Thing> docks = map.listerThings.ThingsOfDef(BotDefs.AutocleanerBotDock);
        for (int i = 0; i < docks.Count; i++)
        {
            if (docks[i] is not Building_BotDock dock || !dock.Spawned || !dock.Position.Standable(map))
            {
                continue;
            }

            if (LogicalFloorsCompat.FloorOf(dock) != floor)
            {
                continue;
            }

            bool inArea = requiredArea == null || requiredArea[dock.Position];
            if (requiredArea != null && !inArea)
            {
                continue;
            }

            if (!bot.CanReach(dock.Position, PathEndMode.OnCell, Danger.Some))
            {
                continue;
            }

            candidates.Add(new DockCandidate(dock.Position.x, dock.Position.z, floor, DockCandidateKind.DockPad, inArea, dock.IsPowered, bot.Position.DistanceToSquared(dock.Position)));
        }

        DockCandidate? preferred = DockScoring.SelectBest(candidates, requireArea: requiredArea != null);
        if (preferred.HasValue)
        {
            return new IntVec3(preferred.Value.X, 0, preferred.Value.Z);
        }

        // 3. Safe fallback corner near a powered conduit (strictly inside Allowed/Shelter area, never Danger.Deadly).
        if (AutocleanerBotMod.Config.AllowFallbackCornerCharging)
        {
            IntVec3 corner = FindFallbackCorner(bot, map, requiredArea);
            if (corner.IsValid)
            {
                return corner;
            }
        }

        // 4. Last resort for emergency shelter: any standable cell inside ShelterArea.
        if (emergencyShelter && requiredArea != null)
        {
            if (requiredArea[bot.Position] && bot.Position.Standable(map))
            {
                return bot.Position;
            }

            if (RCellFinder.TryFindRandomCellNearWith(
                    bot.Position,
                    c => requiredArea[c] && c.Standable(map) && bot.CanReach(c, PathEndMode.OnCell, Danger.Some),
                    map,
                    out IntVec3 safeCell))
            {
                return safeCell;
            }
        }

        return IntVec3.Invalid;
    }

    private static IntVec3 FindFallbackCorner(PawnAutocleanerBot bot, Map map, Area? requiredArea)
    {
        if (AutocleanerBotMod.Config.UseFastRandomCornerSearch)
        {
            if (RCellFinder.TryFindRandomCellNearWith(
                    bot.Position,
                    c => IsValidCorner(c, map, requiredArea, requireWalls: true) && bot.CanReach(c, PathEndMode.OnCell, Danger.Some),
                    map,
                    out IntVec3 fastCorner))
            {
                return fastCorner;
            }
            return IntVec3.Invalid;
        }

        IntVec3 bestCorner = IntVec3.Invalid;
        IntVec3 fallbackRoofed = IntVec3.Invalid;
        PathGrid grid = map.pathing.For(TraverseParms.For(TraverseMode.NoPassClosedDoors)).pathGrid;
        CellIndices indices = map.cellIndices;

        map.floodFiller.FloodFill(
            bot.Position,
            c => !c.GetTerrain(map).IsWater && grid.WalkableFast(indices.CellToIndex(c)),
            c =>
            {
                if (IsValidCorner(c, map, requiredArea, requireWalls: true))
                {
                    bestCorner = c;
                    return true;
                }

                if (!fallbackRoofed.IsValid && IsValidCorner(c, map, requiredArea, requireWalls: false))
                {
                    fallbackRoofed = c;
                }

                return false;
            },
            FloodFillLimit);

        return bestCorner.IsValid ? bestCorner : fallbackRoofed;
    }

    private static bool IsValidCorner(IntVec3 pos, Map map, Area? requiredArea, bool requireWalls)
    {
        if (!pos.InBounds(map) || !pos.Roofed(map) || !pos.Standable(map))
        {
            return false;
        }

        if (requiredArea != null && !requiredArea[pos])
        {
            return false;
        }

        if (requireWalls)
        {
            int horiz = (new IntVec3(pos.x + 1, pos.y, pos.z).Impassable(map) ? 1 : 0)
                + (new IntVec3(pos.x - 1, pos.y, pos.z).Impassable(map) ? 1 : 0);
            int vert = (new IntVec3(pos.x, pos.y, pos.z + 1).Impassable(map) ? 1 : 0)
                + (new IntVec3(pos.x, pos.y, pos.z - 1).Impassable(map) ? 1 : 0);
            if (horiz < 1 || vert < 1)
            {
                return false;
            }
        }

        return IsCellPowered(map, pos);
    }
}
