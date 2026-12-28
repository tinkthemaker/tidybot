using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace AutocleanerBot.Patches;

[HarmonyPatch(typeof(GenAI), nameof(GenAI.MachinesLike))]
public static class Patch_GenAI_MachinesLike
{
    public static bool Prefix(ref bool __result, Faction machineFaction, Pawn p)
    {
        // Applies in ALL jobs (cleaning, docking, charging, sheltering, waiting for repair).
        if (p is PawnAutocleanerBot && (p.Faction == machineFaction || p.Faction == null))
        {
            __result = true;
            return false;
        }

        return true;
    }
}

[HarmonyPatch(typeof(MainTabWindow_PawnTable), "Pawns", MethodType.Getter)]
public static class Patch_PawnTable_Pawns
{
    public static IEnumerable<Pawn> Postfix(IEnumerable<Pawn> pawns, MainTabWindow_PawnTable __instance)
    {
        HashSet<Pawn>? seen = null;
        bool inject = AutocleanerBotMod.Config.ShowInScheduleTab
            && __instance is MainTabWindow_Schedule
            && Find.CurrentMap != null;

        if (inject)
        {
            seen = new HashSet<Pawn>();
        }

        foreach (Pawn pawn in pawns)
        {
            seen?.Add(pawn);
            yield return pawn;
        }

        if (!inject || seen == null || Find.CurrentMap == null)
        {
            yield break;
        }

        IReadOnlyList<Pawn> all = Find.CurrentMap.mapPawns.AllPawnsSpawned;
        for (int i = 0; i < all.Count; i++)
        {
            Pawn candidate = all[i];
            if (candidate is PawnAutocleanerBot && candidate.Faction == Faction.OfPlayer && seen.Add(candidate))
            {
                yield return candidate;
            }
        }
    }
}

[HarmonyPatch(typeof(Pawn_PlayerSettings), nameof(Pawn_PlayerSettings.UsesConfigurableHostilityResponse), MethodType.Getter)]
public static class Patch_PlayerSettings_Hostility
{
    public static bool Prefix(ref bool __result, Pawn ___pawn)
    {
        if (___pawn?.RaceProps?.FleshType == BotDefs.AutocleanerBotFlesh)
        {
            __result = true;
            return false;
        }

        return true;
    }
}

[HarmonyPatch(typeof(RaceProperties), nameof(RaceProperties.IsFlesh), MethodType.Getter)]
public static class Patch_RaceProperties_IsFlesh
{
    public static bool Prefix(ref bool __result, RaceProperties __instance)
    {
        if (__instance.FleshType == BotDefs.AutocleanerBotFlesh)
        {
            __result = false;
            return false;
        }

        return true;
    }
}
