using AutocleanerBot.Core;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace AutocleanerBot;

[StaticConstructorOnStartup]
public sealed class PawnAutocleanerBot : Pawn
{
    public float Charge = 100f;
    public bool Paused;
    public bool RecalledToDock;
    public bool AutoShelterOnThreat = true;

    public IntVec3 HomeSpot = IntVec3.Invalid;
    public int HomeFloor;

    public IntVec3 ManualHoldSpot = IntVec3.Invalid;
    public bool ManualHoldActive;

    public IntVec3 LastDockSpot = IntVec3.Invalid;
    public int LastDockFloor;

    private Thing? activeOutlet;
    private Building_BotDock? activeDock;

    private static readonly Texture2D IconRecallDock = ContentFinder<Texture2D>.Get("AutocleanerBot/UI/RecallDock");
    private static readonly Texture2D IconRecallAll = ContentFinder<Texture2D>.Get("AutocleanerBot/UI/RecallAll");
    private static readonly Texture2D IconAutoShelter = ContentFinder<Texture2D>.Get("AutocleanerBot/UI/AutoShelter");
    private static readonly Texture2D IconSetHome = ContentFinder<Texture2D>.Get("AutocleanerBot/UI/SetHome");
    private static readonly Texture2D IconMoveTo = ContentFinder<Texture2D>.Get("AutocleanerBot/UI/MoveTo");
    private static readonly Texture2D IconAreaSelect = ContentFinder<Texture2D>.Get("AutocleanerBot/UI/AreaSelect");
    private static readonly Texture2D IconPause = ContentFinder<Texture2D>.Get("AutocleanerBot/UI/Pause");
    private static readonly Texture2D IconResume = ContentFinder<Texture2D>.Get("AutocleanerBot/UI/Resume");
    private static readonly Texture2D IconPack = ContentFinder<Texture2D>.Get("UI/Designators/Uninstall");

    public AutocleanerBotDef? BotDef => def as AutocleanerBotDef;
    public float MaxCharge => BotDef?.maxCharge ?? AutocleanerBotMod.Config.MaxCharge;

    public bool HasBadHediff
    {
        get
        {
            var hediffs = health?.hediffSet?.hediffs;
            if (hediffs == null)
            {
                return false;
            }

            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i].def.isBad)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public bool HasDestroyedPart
    {
        get
        {
            var hediffs = health?.hediffSet?.hediffs;
            if (hediffs == null)
            {
                return false;
            }

            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_MissingPart)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public bool NeedsRepair =>
        RepairPolicy.NeedsRepair(health?.summaryHealth?.SummaryHealthPercent ?? 1f, HasBadHediff, AutocleanerBotMod.Config);

    public bool LowPower => BatteryMath.ShouldStartCharging(Charge, MaxCharge, AutocleanerBotMod.Config.LowPowerThreshold);
    public bool FullEnoughToResume => BatteryMath.ShouldFinishCharging(Charge, MaxCharge, AutocleanerBotMod.Config.ResumePowerThreshold);

    public bool IsAtSafeDock => Spawned && Map != null && (IsOnDockPad || (HomeSpot.IsValid && Position == HomeSpot && LogicalFloorsCompat.FloorOf(this) == HomeFloor) || DockFinder.IsInsideSafeArea(this, Position));
    public bool IsOnDockPad => DockFinder.DockAt(Map, Position) != null;

    public bool IsShelteringNow
    {
        get
        {
            if (Map == null)
            {
                return false;
            }

            CleanerThreatMapComponent? comp = Map.GetComponent<CleanerThreatMapComponent>();
            return comp != null && comp.IsAnyThreatFor(this);
        }
    }

    public string StatusLabel
    {
        get
        {
            if (Paused) return "AB_StatePaused".Translate();
            if (ManualHoldActive) return "AB_StateManualMove".Translate();
            CleanerThreatMapComponent? comp = Map?.GetComponent<CleanerThreatMapComponent>();
            if (comp != null && (comp.FleetRecallActive || RecalledToDock)) return "AB_StateRecalled".Translate();
            if (comp != null && comp.IsAnyThreatFor(this)) return "AB_StateSheltering".Translate();
            if (NeedsRepair) return IsAtSafeDock ? "AB_StateWaitRepair".Translate() : "AB_StateLimpHome".Translate();
            if (CurJobDef == BotDefs.BotJob_Charge) return "AB_StateCharging".Translate();
            if (CurJobDef == BotDefs.BotJob_Clean) return "AB_StateCleaning".Translate();
            return "AB_StateIdle".Translate();
        }
    }

    public PawnAutocleanerBot()
    {
        relations ??= new Pawn_RelationsTracker(this);
        thinker ??= new Pawn_Thinker(this);
    }

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        if (!respawningAfterLoad)
        {
            AutoShelterOnThreat = AutocleanerBotMod.Config.DefaultAutoShelterOnThreat;
            Charge = MaxCharge;
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref Charge, "botCharge", 100f);
        Scribe_Values.Look(ref Paused, "botPaused", false);
        Scribe_Values.Look(ref RecalledToDock, "botRecalledToDock", false);
        Scribe_Values.Look(ref AutoShelterOnThreat, "botAutoShelterOnThreat", true);
        Scribe_Values.Look(ref HomeSpot, "botHomeSpot", IntVec3.Invalid);
        Scribe_Values.Look(ref HomeFloor, "botHomeFloor", 0);
        Scribe_Values.Look(ref ManualHoldSpot, "botManualHoldSpot", IntVec3.Invalid);
        Scribe_Values.Look(ref ManualHoldActive, "botManualHoldActive", false);
        Scribe_Values.Look(ref LastDockSpot, "botLastDockSpot", IntVec3.Invalid);
        Scribe_Values.Look(ref LastDockFloor, "botLastDockFloor", 0);
    }

    public override void TickInterval(int delta)
    {
        base.TickInterval(delta);
        if (Dead || !Spawned || Map == null)
        {
            return;
        }

        // Accurate delta-scaled idle drain when not actively cleaning or charging.
        if (CurJobDef != BotDefs.BotJob_Clean && CurJobDef != BotDefs.BotJob_Charge)
        {
            Charge = BatteryMath.ApplyDelta(Charge, MaxCharge, -AutocleanerBotMod.Config.IdleDrainPerSec, delta);
        }

        // Check threat/recall abort on cleaning jobs (never interrupts an active retreat/shelter job).
        if (this.IsHashIntervalTick(30) && CurJobDef == BotDefs.BotJob_Clean && !Paused)
        {
            if (IsShelteringNow || NeedsRepair)
            {
                jobs?.EndCurrentJob(JobCondition.InterruptForced);
            }
        }
    }

    public override void PostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
    {
        base.PostApplyDamage(dinfo, totalDamageDealt);
        if (Dead)
        {
            StopCharging();
            return;
        }

        // Never interrupt an active retreat, dock, or manual move-hold order on a scratch!
        if (CurJobDef == BotDefs.BotJob_Clean && NeedsRepair)
        {
            jobs?.EndCurrentJob(JobCondition.InterruptForced);
        }
    }

    public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
    {
        StopCharging();
        base.DeSpawn(mode);
    }

    public bool EnsureChargingSource()
    {
        if (Dead || !Spawned || Map == null)
        {
            return false;
        }

        Building_BotDock? dock = DockFinder.DockAt(Map, Position);
        if (dock != null)
        {
            if (activeOutlet != null)
            {
                ReleaseOutlet();
            }

            activeDock = dock;
            dock.SetCharging(true);
            return dock.IsPowered;
        }

        if (activeOutlet == null || !activeOutlet.Spawned || activeOutlet.Position != Position)
        {
            ReleaseOutlet();
            ThingDef? outletDef = BotDef?.fallbackOutletDef;
            if (outletDef != null)
            {
                using (LogicalFloorsCompat.OnFloor(this))
                {
                    activeOutlet = GenSpawn.Spawn(outletDef, Position, Map);
                }
            }
        }

        CompPowerTrader? trader = activeOutlet?.TryGetComp<CompPowerTrader>();
        return trader != null && trader.PowerOn;
    }

    public void StopCharging()
    {
        if (activeDock != null)
        {
            activeDock.SetCharging(false);
            activeDock = null;
        }

        ReleaseOutlet();
    }

    private void ReleaseOutlet()
    {
        if (activeOutlet != null)
        {
            if (activeOutlet.Spawned)
            {
                activeOutlet.Destroy();
            }

            activeOutlet = null;
        }
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        if (Dead)
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }
            yield break;
        }

        if (Find.Selector.SingleSelectedThing == this)
        {
            yield return new Gizmo_BotStatus { Bot = this };
        }

        yield return new Command_Toggle
        {
            defaultLabel = "AB_GizmoRecallLabel".Translate(),
            defaultDesc = "AB_GizmoRecallDesc".Translate(),
            icon = IconRecallDock,
            isActive = () => RecalledToDock,
            toggleAction = delegate
            {
                RecalledToDock = !RecalledToDock;
                if (RecalledToDock)
                {
                    ManualHoldActive = false;
                    jobs?.EndCurrentJob(JobCondition.InterruptForced);
                }
            }
        };

        CleanerThreatMapComponent? threatComp = Map?.GetComponent<CleanerThreatMapComponent>();
        if (threatComp != null)
        {
            yield return new Command_Toggle
            {
                defaultLabel = "AB_GizmoFleetRecallLabel".Translate(),
                defaultDesc = "AB_GizmoFleetRecallDesc".Translate(),
                icon = IconRecallAll,
                isActive = () => threatComp.FleetRecallActive,
                toggleAction = delegate
                {
                    threatComp.FleetRecallActive = !threatComp.FleetRecallActive;
                    if (threatComp.FleetRecallActive && Map != null)
                    {
                        var pawns = Map.mapPawns.AllPawnsSpawned;
                        for (int i = 0; i < pawns.Count; i++)
                        {
                            if (pawns[i] is PawnAutocleanerBot b && b.Faction == Faction.OfPlayer && b.CurJobDef == BotDefs.BotJob_Clean)
                            {
                                b.ManualHoldActive = false;
                                b.jobs?.EndCurrentJob(JobCondition.InterruptForced);
                            }
                        }
                    }
                }
            };
        }

        yield return new Command_Toggle
        {
            defaultLabel = "AB_GizmoAutoShelterLabel".Translate(),
            defaultDesc = "AB_GizmoAutoShelterDesc".Translate(),
            icon = IconAutoShelter,
            isActive = () => AutoShelterOnThreat,
            toggleAction = () => AutoShelterOnThreat = !AutoShelterOnThreat
        };

        yield return new Command_Action
        {
            defaultLabel = "AB_GizmoMoveToLabel".Translate(),
            defaultDesc = "AB_GizmoMoveToDesc".Translate(),
            icon = IconMoveTo,
            action = StartMoveToTargeter
        };

        yield return new Command_Action
        {
            defaultLabel = "AB_GizmoSetHomeLabel".Translate(),
            defaultDesc = "AB_GizmoSetHomeDesc".Translate(),
            icon = IconSetHome,
            action = StartSetHomeTargeter
        };

        string areaLabel = playerSettings?.AreaRestrictionInPawnCurrentMap?.Label ?? "AB_AreaUnrestricted".Translate();
        yield return new Command_Action
        {
            defaultLabel = "AB_GizmoAreaLabel".Translate(areaLabel),
            defaultDesc = "AB_GizmoAreaDesc".Translate(),
            icon = IconAreaSelect,
            action = OpenAreaFloatMenu
        };

        yield return new Command_Toggle
        {
            defaultLabel = "AB_GizmoPauseLabel".Translate(),
            defaultDesc = "AB_GizmoPauseDesc".Translate(),
            icon = Paused ? IconResume : IconPause,
            isActive = () => Paused,
            toggleAction = delegate
            {
                Paused = !Paused;
                if (Paused)
                {
                    StopCharging();
                    jobs?.StopAll();
                }
            }
        };

        yield return new Command_Action
        {
            defaultLabel = "AB_GizmoPackLabel".Translate(),
            defaultDesc = "AB_GizmoPackDesc".Translate(),
            icon = IconPack,
            action = PackIntoCrate
        };

        foreach (Gizmo g in base.GetGizmos())
        {
            yield return g;
        }
    }

    public override string GetInspectString()
    {
        string baseStr = base.GetInspectString();
        string homeLine = HomeSpot.IsValid
            ? "AB_InspectHomeSet".Translate($"{HomeSpot.x}, {HomeSpot.z}")
            : "AB_InspectHomeAuto".Translate();
        return string.IsNullOrEmpty(baseStr) ? homeLine : $"{baseStr}\n{homeLine}";
    }

    public override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        base.DrawAt(drawLoc, flip);
        if (Dead || Map?.overlayDrawer == null)
        {
            return;
        }

        if (NeedsRepair)
        {
            Map.overlayDrawer.DrawOverlay(this, OverlayTypes.BrokenDown);
        }
        else if (CurJobDef == BotDefs.BotJob_Charge)
        {
            // Only show NeedsPower if attempting to charge on an unpowered cell.
            if (!DockFinder.IsCellPowered(Map, Position))
            {
                Map.overlayDrawer.DrawOverlay(this, OverlayTypes.NeedsPower);
            }
        }
        else if (LowPower)
        {
            Map.overlayDrawer.DrawOverlay(this, OverlayTypes.PowerOff);
        }
    }

    private void StartMoveToTargeter()
    {
        var parms = new TargetingParameters
        {
            canTargetLocations = true,
            canTargetPawns = false,
            canTargetBuildings = false,
            validator = targ => Map != null && targ.Cell.InBounds(Map) && targ.Cell.Standable(Map)
        };

        Find.Targeter.BeginTargeting(parms, targ =>
        {
            ManualHoldSpot = targ.Cell;
            ManualHoldActive = true;
            Paused = false;
            RecalledToDock = false;
            jobs?.EndCurrentJob(JobCondition.InterruptForced);
        });
    }

    private void StartSetHomeTargeter()
    {
        var parms = new TargetingParameters
        {
            canTargetLocations = true,
            canTargetBuildings = true,
            canTargetPawns = false,
            validator = targ => Map != null && targ.Cell.InBounds(Map) && targ.Cell.Standable(Map)
        };

        Find.Targeter.BeginTargeting(parms, targ =>
        {
            HomeSpot = targ.Cell;
            HomeFloor = LogicalFloorsCompat.FloorOf(this);
            LastDockSpot = HomeSpot;
            LastDockFloor = HomeFloor;
        });
    }

    private void OpenAreaFloatMenu()
    {
        if (Map?.areaManager == null || playerSettings == null)
        {
            return;
        }

        List<FloatMenuOption> options =
        [
            new FloatMenuOption("AB_AreaUnrestricted".Translate(), () => playerSettings.AreaRestrictionInPawnCurrentMap = null)
        ];

        List<Area> areas = Map.areaManager.AllAreas;
        for (int i = 0; i < areas.Count; i++)
        {
            Area area = areas[i];
            if (!area.AssignableAsAllowed())
            {
                continue;
            }

            Area captured = area;
            options.Add(new FloatMenuOption(captured.Label, () => playerSettings.AreaRestrictionInPawnCurrentMap = captured));
        }

        CleanerThreatMapComponent? comp = Map.GetComponent<CleanerThreatMapComponent>();
        if (comp != null)
        {
            string currentShelter = comp.ShelterArea?.Label ?? "AB_ShelterAreaFallback".Translate();
            options.Add(new FloatMenuOption("AB_SetShelterAreaPrefix".Translate(currentShelter), () =>
            {
                List<FloatMenuOption> sub =
                [
                    new FloatMenuOption("AB_ShelterAreaFallback".Translate(), () => comp.ShelterArea = null)
                ];
                for (int i = 0; i < areas.Count; i++)
                {
                    Area area = areas[i];
                    if (!area.AssignableAsAllowed())
                    {
                        continue;
                    }

                    Area captured = area;
                    sub.Add(new FloatMenuOption(captured.Label, () => comp.ShelterArea = captured));
                }
                Find.WindowStack.Add(new FloatMenu(sub));
            }));
        }

        if (HomeSpot.IsValid)
        {
            options.Add(new FloatMenuOption("AB_GizmoClearHome".Translate(), () => HomeSpot = IntVec3.Invalid));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    private void PackIntoCrate()
    {
        if (!Spawned || Map == null)
        {
            return;
        }

        IntVec3 pos = Position;
        Map map = Map;
        StopCharging();

        Thing crate = ThingMaker.MakeThing(BotDefs.AutocleanerBotItem);
        CompBotContainer? container = crate.TryGetComp<CompBotContainer>();
        if (container != null && container.TryStore(this))
        {
            GenSpawn.Spawn(crate, pos, map);
            Find.Selector.ClearSelection();
            Find.Selector.Select(crate);
        }
        else
        {
            crate.Destroy();
        }
    }
}
