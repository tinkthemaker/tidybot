namespace AutocleanerBot.Core;

public static class RepairPolicy
{
    public static bool NeedsRepair(float summaryHealthPercent, bool hasBadHediff, BotConfig config)
        => hasBadHediff && summaryHealthPercent < config.RepairStartHealthPercent;

    /// <summary>
    /// Minor scratches above ComponentRepairHealthPercent (with no destroyed body parts)
    /// are repaired by labor alone; heavy damage or destroyed parts consume 1 ComponentIndustrial.
    /// </summary>
    public static bool RequiresComponent(float summaryHealthPercent, bool hasDestroyedPart, BotConfig config)
        => hasDestroyedPart || summaryHealthPercent < config.ComponentRepairHealthPercent;

    public static bool CanColonistRepairNow(bool isSheltering, bool isAtSafeDock, bool mapUnderThreat, BotConfig config)
    {
        if (!config.DeferRepairDuringThreat || !mapUnderThreat)
        {
            return true;
        }

        return isAtSafeDock && !isSheltering;
    }
}
