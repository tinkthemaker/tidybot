using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace AutocleanerBot;

internal static class LogicalFloorsCompat
{
    private static readonly Func<Map, int[]>? getFloors;
    private static readonly Func<Thing, int>? getFloor;
    private static readonly Func<Map, int, IDisposable>? enterFloor;
    private static readonly Func<Map, int, AreaManager>? getAreaManager;
    private static readonly Func<Map, int, IntVec3, Thing[]>? getThingsAtCell;
    private static readonly Func<Pawn, Map, int, IntVec3, PathEndMode, bool>? canReachCell;
    private static readonly Action<Job, int>? setJobFloor;

    internal static bool Available =>
        getFloors != null && getFloor != null && enterFloor != null && getAreaManager != null
        && getThingsAtCell != null && canReachCell != null && setJobFloor != null;

    static LogicalFloorsCompat()
    {
        Type? api = AccessTools.TypeByName("LogicalFloors.API.FloorApi");
        if (api == null)
        {
            return;
        }

        getFloors = Bind<Func<Map, int[]>>(api, "GetFloors", typeof(Map));
        getFloor = Bind<Func<Thing, int>>(api, "GetFloor", typeof(Thing));
        enterFloor = Bind<Func<Map, int, IDisposable>>(api, "EnterFloor", typeof(Map), typeof(int));
        getAreaManager = Bind<Func<Map, int, AreaManager>>(api, "GetAreaManager", typeof(Map), typeof(int));
        getThingsAtCell = Bind<Func<Map, int, IntVec3, Thing[]>>(api, "GetThingsAtCell", typeof(Map), typeof(int), typeof(IntVec3));
        canReachCell = Bind<Func<Pawn, Map, int, IntVec3, PathEndMode, bool>>(api, "CanReachCell", typeof(Pawn), typeof(Map), typeof(int), typeof(IntVec3), typeof(PathEndMode));
        setJobFloor = Bind<Action<Job, int>>(api, "SetJobFloor", typeof(Job), typeof(int));
    }

    private static T? Bind<T>(Type api, string name, params Type[] args) where T : class
    {
        MethodInfo? mi = AccessTools.Method(api, name, args);
        return mi == null ? null : Delegate.CreateDelegate(typeof(T), mi, throwOnBindFailure: false) as T;
    }

    internal static void PatchStairAccess(Harmony harmony)
    {
        if (!Available)
        {
            return;
        }

        Type? type = AccessTools.TypeByName("LogicalFloors.FloorAccess");
        MethodInfo? canUse = type == null ? null : AccessTools.Method(type, "CanUse", [typeof(Pawn)]);
        if (canUse != null)
        {
            harmony.Patch(canUse, postfix: new HarmonyMethod(typeof(LogicalFloorsCompat), nameof(AllowBotStairs)));
        }
    }

    private static void AllowBotStairs(Pawn __0, ref bool __result)
    {
        if (__0 is PawnAutocleanerBot bot && bot.Spawned && !bot.Dead && !bot.Downed && bot.Faction == Faction.OfPlayer)
        {
            __result = true;
        }
    }

    internal static int FloorOf(Thing thing) => Available ? getFloor!(thing) : 0;
    internal static int[] FloorsOn(Map map) => Available ? getFloors!(map) : [0];
    internal static IDisposable? OnFloor(Map map, int floor) => Available ? enterFloor!(map, floor) : null;
    internal static IDisposable? OnFloor(Thing thing) => thing.Map == null ? null : OnFloor(thing.Map, FloorOf(thing));

    internal static bool InHomeArea(Thing thing)
    {
        if (thing.Map == null)
        {
            return false;
        }

        AreaManager manager = Available ? getAreaManager!(thing.Map, FloorOf(thing)) : thing.Map.areaManager;
        return manager.Home[thing.Position];
    }

    internal static Thing[] ThingsAt(Map map, int floor, IntVec3 cell)
        => Available ? getThingsAtCell!(map, floor, cell) : [];

    internal static bool CanReach(Pawn pawn, Thing thing, int floor, PathEndMode mode)
        => Available && canReachCell!(pawn, pawn.Map, floor, thing.Position, mode);

    internal static Job SetFloor(Job job, int floor)
    {
        if (Available)
        {
            setJobFloor!(job, floor);
        }

        return job;
    }
}
