namespace AutocleanerBot.Core;

public enum BotDirective
{
    Paused = 0,
    ManualMoveHold = 1,
    EmergencyShelter = 2,
    LimpHomeForRepair = 3,
    WaitForRepair = 4,
    Charge = 5,
    Clean = 6,
    DockIdle = 7
}

public readonly record struct BotRuntimeState(
    bool Paused,
    bool ManualMoveHold,
    bool FleetRecallActive,
    bool ManualRecallActive,
    bool AutoShelterOnThreat,
    bool MapThreatActive,
    bool InAllClearCooldown,
    bool ProximityThreatActive,
    bool NeedsRepair,
    bool AtSafeDock,
    bool LowPower,
    bool FullEnoughToResume,
    bool HasChargingSource);

public static class ThreatShelterLogic
{
    public static bool IsThreatTriggered(BotRuntimeState state, BotConfig config)
    {
        if (!state.AutoShelterOnThreat)
        {
            return false;
        }

        return config.ThreatMode == ThreatDetectionMode.ProximityOnly
            ? state.ProximityThreatActive || state.InAllClearCooldown
            : state.MapThreatActive || state.InAllClearCooldown;
    }

    public static BotDirective EvaluateMode(BotRuntimeState state, BotConfig config)
    {
        if (state.Paused)
        {
            return BotDirective.Paused;
        }

        if (state.ManualMoveHold)
        {
            return BotDirective.ManualMoveHold;
        }

        if (state.FleetRecallActive || state.ManualRecallActive || IsThreatTriggered(state, config))
        {
            return BotDirective.EmergencyShelter;
        }

        if (state.NeedsRepair)
        {
            return state.AtSafeDock ? BotDirective.WaitForRepair : BotDirective.LimpHomeForRepair;
        }

        if (state.LowPower || (!state.FullEnoughToResume && state.HasChargingSource))
        {
            return BotDirective.Charge;
        }

        return BotDirective.Clean;
    }
}
