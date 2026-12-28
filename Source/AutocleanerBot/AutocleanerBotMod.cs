using AutocleanerBot.Core;
using AutocleanerBot.Patches;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace AutocleanerBot;

public sealed class AutocleanerBotMod : Mod
{
    public const string HarmonyId = "tinkthemaker.autocleanerbot";

    public static AutocleanerBotSettings Settings { get; private set; } = new();
    public static BotConfig Config => Settings.Config;

    private Vector2 scrollPos;

    public AutocleanerBotMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<AutocleanerBotSettings>();

        var harmony = new Harmony(HarmonyId);
        // Assembly-scoped explicit class processors (never zero-arg PatchAll).
        harmony.CreateClassProcessor(typeof(Patch_GenAI_MachinesLike)).Patch();
        harmony.CreateClassProcessor(typeof(Patch_PawnTable_Pawns)).Patch();
        harmony.CreateClassProcessor(typeof(Patch_PlayerSettings_Hostility)).Patch();
        harmony.CreateClassProcessor(typeof(Patch_RaceProperties_IsFlesh)).Patch();
        LogicalFloorsCompat.PatchStairAccess(harmony);
    }

    public override string SettingsCategory() => "AB_SettingsCategory".Translate();

    public override void DoSettingsWindowContents(Rect inRect)
    {
        BotConfig cfg = Settings.Config;
        Rect viewRect = new(0f, 0f, inRect.width - 16f, 640f);
        Widgets.BeginScrollView(inRect, ref scrollPos, viewRect);
        Listing_Standard listing = new();
        listing.Begin(viewRect);

        Text.Font = GameFont.Medium;
        listing.Label("AB_SectionThreat".Translate());
        Text.Font = GameFont.Small;

        bool defaultShelter = cfg.DefaultAutoShelterOnThreat;
        listing.CheckboxLabeled("AB_DefaultAutoShelter".Translate(), ref defaultShelter);
        cfg.DefaultAutoShelterOnThreat = defaultShelter;

        string modeLabel = cfg.ThreatMode == ThreatDetectionMode.AnyMapHostile
            ? "AB_ThreatModeAnyMap".Translate()
            : "AB_ThreatModeProximity".Translate();
        if (listing.ButtonText("AB_ThreatMode".Translate(modeLabel)))
        {
            cfg.ThreatMode = cfg.ThreatMode == ThreatDetectionMode.AnyMapHostile
                ? ThreatDetectionMode.ProximityOnly
                : ThreatDetectionMode.AnyMapHostile;
        }

        listing.Label("AB_ThreatRadius".Translate(cfg.ThreatProximityRadius.ToString("F0")));
        cfg.ThreatProximityRadius = listing.Slider(cfg.ThreatProximityRadius, 8f, 60f);

        float cooldownSec = cfg.ThreatAllClearCooldownTicks / BatteryMath.TicksPerSecond;
        listing.Label("AB_AllClearCooldown".Translate(cooldownSec.ToString("F0")));
        cooldownSec = listing.Slider(cooldownSec, 0f, 60f);
        cfg.ThreatAllClearCooldownTicks = Mathf.RoundToInt(cooldownSec * BatteryMath.TicksPerSecond);

        listing.GapLine();
        Text.Font = GameFont.Medium;
        listing.Label("AB_SectionBattery".Translate());
        Text.Font = GameFont.Small;

        listing.Label("AB_IdleDrain".Translate(cfg.IdleDrainPerSec.ToString("F2")));
        cfg.IdleDrainPerSec = listing.Slider(cfg.IdleDrainPerSec, 0f, 1f);

        listing.Label("AB_CleanDrain".Translate(cfg.CleanDrainPerSec.ToString("F2")));
        cfg.CleanDrainPerSec = listing.Slider(cfg.CleanDrainPerSec, 0.1f, 5f);

        listing.Label("AB_ChargeRate".Translate(cfg.ChargeRatePerSec.ToString("F2")));
        cfg.ChargeRatePerSec = listing.Slider(cfg.ChargeRatePerSec, 0.5f, 10f);

        listing.Label("AB_LowPowerThreshold".Translate(cfg.LowPowerThreshold.ToStringPercent()));
        cfg.LowPowerThreshold = listing.Slider(cfg.LowPowerThreshold, 0.05f, 0.6f);

        listing.Label("AB_ResumePowerThreshold".Translate(cfg.ResumePowerThreshold.ToStringPercent()));
        cfg.ResumePowerThreshold = listing.Slider(cfg.ResumePowerThreshold, 0.5f, 1f);

        bool fallback = cfg.AllowFallbackCornerCharging;
        listing.CheckboxLabeled("AB_AllowFallbackCorners".Translate(), ref fallback);
        cfg.AllowFallbackCornerCharging = fallback;

        bool fastRandom = cfg.UseFastRandomCornerSearch;
        listing.CheckboxLabeled("AB_FastRandomCorner".Translate(), ref fastRandom);
        cfg.UseFastRandomCornerSearch = fastRandom;

        listing.GapLine();
        Text.Font = GameFont.Medium;
        listing.Label("AB_SectionRepair".Translate());
        Text.Font = GameFont.Small;

        listing.Label("AB_RepairStartHealth".Translate(cfg.RepairStartHealthPercent.ToStringPercent()));
        cfg.RepairStartHealthPercent = listing.Slider(cfg.RepairStartHealthPercent, 0.5f, 0.999f);

        listing.Label("AB_ComponentRepairHealth".Translate(cfg.ComponentRepairHealthPercent.ToStringPercent()));
        cfg.ComponentRepairHealthPercent = listing.Slider(cfg.ComponentRepairHealthPercent, 0.1f, 0.999f);

        bool deferRepair = cfg.DeferRepairDuringThreat;
        listing.CheckboxLabeled("AB_DeferRepairDuringThreat".Translate(), ref deferRepair);
        cfg.DeferRepairDuringThreat = deferRepair;

        listing.GapLine();
        Text.Font = GameFont.Medium;
        listing.Label("AB_SectionUI".Translate());
        Text.Font = GameFont.Small;

        bool showSchedule = cfg.ShowInScheduleTab;
        listing.CheckboxLabeled("AB_ShowInScheduleTab".Translate(), ref showSchedule);
        cfg.ShowInScheduleTab = showSchedule;

        listing.End();
        Widgets.EndScrollView();
    }
}
