namespace AutocleanerBot.Core;

public enum ThreatDetectionMode
{
    AnyMapHostile = 0,
    ProximityOnly = 1
}

public sealed class BotConfig
{
    public float MaxCharge { get; set; } = 100f;
    public float IdleDrainPerSec { get; set; } = 0.08f;
    public float CleanDrainPerSec { get; set; } = 1.0f;
    public float ChargeRatePerSec { get; set; } = 2.5f;
    public float LowPowerThreshold { get; set; } = 0.25f;
    public float ResumePowerThreshold { get; set; } = 0.95f;

    public bool DefaultAutoShelterOnThreat { get; set; } = true;
    public ThreatDetectionMode ThreatMode { get; set; } = ThreatDetectionMode.AnyMapHostile;
    public float ThreatProximityRadius { get; set; } = 25f;
    public int ThreatAllClearCooldownTicks { get; set; } = 600;

    public float RepairStartHealthPercent { get; set; } = 0.95f;
    public float ComponentRepairHealthPercent { get; set; } = 0.75f;
    public bool DeferRepairDuringThreat { get; set; } = true;

    public bool AllowFallbackCornerCharging { get; set; } = true;
    public bool UseFastRandomCornerSearch { get; set; }
    public bool ShowInScheduleTab { get; set; }
}
