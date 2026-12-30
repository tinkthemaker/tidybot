using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using TidyBot.Core;
using Xunit;

namespace TidyBot.Tests;

public sealed class TidyBotTests
{
    private static string RepoRoot => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    [Fact]
    public void BatteryMath_AccurateSixtyTicksPerSecondAndHysteresis()
    {
        float afterOneSecClean = BatteryMath.ApplyDelta(100f, 100f, -1.0f, 60);
        Assert.Equal(99f, afterOneSecClean, 4);

        float afterOneSecCharge = BatteryMath.ApplyDelta(50f, 100f, 2.5f, 60);
        Assert.Equal(52.5f, afterOneSecCharge, 4);

        Assert.Equal(0f, BatteryMath.ApplyDelta(1f, 100f, -10f, 60), 4);
        Assert.Equal(100f, BatteryMath.ApplyDelta(99f, 100f, 10f, 60), 4);

        Assert.True(BatteryMath.ShouldStartCharging(24f, 100f, 0.25f));
        Assert.False(BatteryMath.ShouldStartCharging(25f, 100f, 0.25f));
        Assert.False(BatteryMath.ShouldFinishCharging(94f, 100f, 0.95f));
        Assert.True(BatteryMath.ShouldFinishCharging(95f, 100f, 0.95f));
    }

    [Fact]
    public void ThreatShelterLogic_RespectsPriorityOrder()
    {
        var cfg = new BotConfig();

        var paused = new BotRuntimeState(true, true, true, true, true, true, true, true, true, false, true, false, false);
        Assert.Equal(BotDirective.Paused, ThreatShelterLogic.EvaluateMode(paused, cfg));

        var hold = paused with { Paused = false };
        Assert.Equal(BotDirective.ManualMoveHold, ThreatShelterLogic.EvaluateMode(hold, cfg));

        var fleet = hold with { ManualMoveHold = false, ManualRecallActive = false, MapThreatActive = false, InAllClearCooldown = false, ProximityThreatActive = false };
        Assert.Equal(BotDirective.EmergencyShelter, ThreatShelterLogic.EvaluateMode(fleet, cfg));

        var raid = fleet with { FleetRecallActive = false, MapThreatActive = true };
        Assert.Equal(BotDirective.EmergencyShelter, ThreatShelterLogic.EvaluateMode(raid, cfg));

        var limpHome = raid with { MapThreatActive = false, AtSafeDock = false };
        Assert.Equal(BotDirective.LimpHomeForRepair, ThreatShelterLogic.EvaluateMode(limpHome, cfg));

        var waitRepair = limpHome with { AtSafeDock = true };
        Assert.Equal(BotDirective.WaitForRepair, ThreatShelterLogic.EvaluateMode(waitRepair, cfg));

        var clean = waitRepair with { NeedsRepair = false, LowPower = false, FullEnoughToResume = true };
        Assert.Equal(BotDirective.Clean, ThreatShelterLogic.EvaluateMode(clean, cfg));
    }

    [Fact]
    public void RepairPolicy_FreeMinorRepairAndThreatDeferral()
    {
        var cfg = new BotConfig
        {
            RepairStartHealthPercent = 0.95f,
            ComponentRepairHealthPercent = 0.75f,
            DeferRepairDuringThreat = true
        };

        Assert.False(RepairPolicy.NeedsRepair(0.98f, hasBadHediff: true, cfg));
        Assert.True(RepairPolicy.NeedsRepair(0.90f, hasBadHediff: true, cfg));
        Assert.False(RepairPolicy.RequiresComponent(0.85f, hasDestroyedPart: false, cfg));
        Assert.True(RepairPolicy.RequiresComponent(0.85f, hasDestroyedPart: true, cfg));
        Assert.True(RepairPolicy.RequiresComponent(0.60f, hasDestroyedPart: false, cfg));

        Assert.False(RepairPolicy.CanColonistRepairNow(isSheltering: false, isAtSafeDock: false, mapUnderThreat: true, cfg));
        Assert.False(RepairPolicy.CanColonistRepairNow(isSheltering: true, isAtSafeDock: true, mapUnderThreat: true, cfg));
        Assert.True(RepairPolicy.CanColonistRepairNow(isSheltering: false, isAtSafeDock: true, mapUnderThreat: true, cfg));
        Assert.True(RepairPolicy.CanColonistRepairNow(isSheltering: false, isAtSafeDock: false, mapUnderThreat: false, cfg));
    }

    [Fact]
    public void DockScoring_EnforcesAreaAndPrefersHomeThenDockPad()
    {
        var list = new[]
        {
            new DockCandidate(1, 1, 0, DockCandidateKind.AssignedHome, InRequiredArea: false, IsPowered: true, DistanceSq: 1),
            new DockCandidate(4, 4, 0, DockCandidateKind.PoweredCorner, InRequiredArea: true, IsPowered: true, DistanceSq: 4),
            new DockCandidate(8, 8, 0, DockCandidateKind.DockPad, InRequiredArea: true, IsPowered: true, DistanceSq: 64)
        };

        DockCandidate? chosen = DockScoring.SelectBest(list, requireArea: true);
        Assert.NotNull(chosen);
        Assert.Equal(DockCandidateKind.DockPad, chosen!.Value.Kind);
    }

    [Fact]
    public void AssetsAndBodiesXml_AreCompleteAndDistinct()
    {
        string texDir = Path.Combine(RepoRoot, "Textures", "TidyBot");
        string[] expectedSprites =
        [
            "TidyBot_south.png",
            "TidyBot_north.png",
            "TidyBot_east.png",
            "TidyBotItem.png",
            "TidyBotUnfinished.png",
            "TidyBotDock.png"
        ];
        foreach (string s in expectedSprites)
        {
            Assert.True(File.Exists(Path.Combine(texDir, s)), $"Missing sprite: {s}");
        }

        string uiDir = Path.Combine(texDir, "UI");
        string[] expectedIcons =
        [
            "RecallDock.png", "RecallAll.png", "AutoShelter.png",
            "SetHome.png", "MoveTo.png", "AreaSelect.png", "Pause.png", "Resume.png"
        ];
        foreach (string ic in expectedIcons)
        {
            Assert.True(File.Exists(Path.Combine(uiDir, ic)), $"Missing UI icon: {ic}");
        }

        string bodies = File.ReadAllText(Path.Combine(RepoRoot, "1.7", "Defs", "Bodies.xml"));
        Assert.Contains("front left wheel", bodies);
        Assert.Contains("front right wheel", bodies);
        Assert.Contains("rear left wheel", bodies);
        Assert.Contains("rear right wheel", bodies);

        string previewPath = Path.Combine(RepoRoot, "About", "Preview.png");
        Assert.True(File.Exists(previewPath), "Missing About/Preview.png");
        long sizeBytes = new FileInfo(previewPath).Length;
        Assert.True(sizeBytes > 0 && sizeBytes < 1_048_576, $"Preview.png must be under 1 MB (actual: {sizeBytes} bytes).");

        string tidyBotXml = File.ReadAllText(Path.Combine(RepoRoot, "1.7", "Defs", "TidyBot.xml"));
        Assert.Contains("<researchPrerequisite>MicroelectronicsBasics</researchPrerequisite>", tidyBotXml);
        Assert.Contains("<li>TableMachining</li>", tidyBotXml);
        Assert.Contains("<Steel>60</Steel>", tidyBotXml);
        Assert.Contains("<Plasteel>10</Plasteel>", tidyBotXml);
        Assert.Contains("<ComponentIndustrial>2</ComponentIndustrial>", tidyBotXml);
    }

    [Fact]
    public void CompiledAssembly_CleanDependenciesAndExplicitHarmonyPatches()
    {
        string asmDir = Path.Combine(RepoRoot, "1.7", "Assemblies");
        string dllPath = Path.Combine(asmDir, "TidyBot.dll");
        Assert.True(File.Exists(dllPath));
        Assert.False(File.Exists(Path.Combine(asmDir, "0Harmony.dll")));

        using var stream = File.OpenRead(dllPath);
        using var pe = new PEReader(stream);
        MetadataReader reader = pe.GetMetadataReader();

        var refs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (AssemblyReferenceHandle h in reader.AssemblyReferences)
        {
            refs.Add(reader.GetString(reader.GetAssemblyReference(h).Name));
        }

        Assert.DoesNotContain("HugsLib", refs);
        Assert.DoesNotContain("VEF", refs);

        var types = new HashSet<string>(StringComparer.Ordinal);
        foreach (TypeDefinitionHandle h in reader.TypeDefinitions)
        {
            TypeDefinition td = reader.GetTypeDefinition(h);
            string ns = reader.GetString(td.Namespace);
            string name = reader.GetString(td.Name);
            types.Add(string.IsNullOrEmpty(ns) ? name : $"{ns}.{name}");
        }

        Assert.Contains("TidyBot.PawnTidyBot", types);
        Assert.Contains("TidyBot.Building_BotDock", types);
        Assert.Contains("TidyBot.CompBotContainer", types);
        Assert.Contains("TidyBot.CleanerThreatMapComponent", types);
        Assert.Contains("TidyBot.Patches.Patch_GenAI_MachinesLike", types);
        Assert.Contains("TidyBot.Patches.Patch_PawnTable_Pawns", types);
        Assert.Contains("TidyBot.Patches.Patch_PlayerSettings_Hostility", types);
        Assert.Contains("TidyBot.Patches.Patch_RaceProperties_IsFlesh", types);
    }
}
