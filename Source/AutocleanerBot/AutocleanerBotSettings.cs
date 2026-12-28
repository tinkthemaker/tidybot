using AutocleanerBot.Core;
using Verse;

namespace AutocleanerBot;

public sealed class AutocleanerBotSettings : ModSettings
{
    public readonly BotConfig Config = new();

    public override void ExposeData()
    {
        base.ExposeData();

        float idleDrain = Config.IdleDrainPerSec;
        float cleanDrain = Config.CleanDrainPerSec;
        float chargeRate = Config.ChargeRatePerSec;
        float lowThreshold = Config.LowPowerThreshold;
        float resumeThreshold = Config.ResumePowerThreshold;
        bool defaultShelter = Config.DefaultAutoShelterOnThreat;
        int threatMode = (int)Config.ThreatMode;
        float threatRadius = Config.ThreatProximityRadius;
        int allClearTicks = Config.ThreatAllClearCooldownTicks;
        float repairStart = Config.RepairStartHealthPercent;
        float componentThreshold = Config.ComponentRepairHealthPercent;
        bool deferRepair = Config.DeferRepairDuringThreat;
        bool fallbackCorners = Config.AllowFallbackCornerCharging;
        bool fastRandom = Config.UseFastRandomCornerSearch;
        bool showSchedule = Config.ShowInScheduleTab;

        Scribe_Values.Look(ref idleDrain, "idleDrainPerSec", 0.08f);
        Scribe_Values.Look(ref cleanDrain, "cleanDrainPerSec", 1.0f);
        Scribe_Values.Look(ref chargeRate, "chargeRatePerSec", 2.5f);
        Scribe_Values.Look(ref lowThreshold, "lowPowerThreshold", 0.25f);
        Scribe_Values.Look(ref resumeThreshold, "resumePowerThreshold", 0.95f);
        Scribe_Values.Look(ref defaultShelter, "defaultAutoShelterOnThreat", true);
        Scribe_Values.Look(ref threatMode, "threatMode", (int)ThreatDetectionMode.AnyMapHostile);
        Scribe_Values.Look(ref threatRadius, "threatProximityRadius", 25f);
        Scribe_Values.Look(ref allClearTicks, "threatAllClearCooldownTicks", 600);
        Scribe_Values.Look(ref repairStart, "repairStartHealthPercent", 0.95f);
        Scribe_Values.Look(ref componentThreshold, "componentRepairHealthPercent", 0.75f);
        Scribe_Values.Look(ref deferRepair, "deferRepairDuringThreat", true);
        Scribe_Values.Look(ref fallbackCorners, "allowFallbackCornerCharging", true);
        Scribe_Values.Look(ref fastRandom, "useFastRandomCornerSearch", false);
        Scribe_Values.Look(ref showSchedule, "showInScheduleTab", false);

        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            Config.IdleDrainPerSec = idleDrain;
            Config.CleanDrainPerSec = cleanDrain;
            Config.ChargeRatePerSec = chargeRate;
            Config.LowPowerThreshold = lowThreshold;
            Config.ResumePowerThreshold = resumeThreshold;
            Config.DefaultAutoShelterOnThreat = defaultShelter;
            Config.ThreatMode = Enum.IsDefined((ThreatDetectionMode)threatMode)
                ? (ThreatDetectionMode)threatMode
                : ThreatDetectionMode.AnyMapHostile;
            Config.ThreatProximityRadius = threatRadius;
            Config.ThreatAllClearCooldownTicks = allClearTicks;
            Config.RepairStartHealthPercent = repairStart;
            Config.ComponentRepairHealthPercent = componentThreshold;
            Config.DeferRepairDuringThreat = deferRepair;
            Config.AllowFallbackCornerCharging = fallbackCorners;
            Config.UseFastRandomCornerSearch = fastRandom;
            Config.ShowInScheduleTab = showSchedule;
        }
    }
}
