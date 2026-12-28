using AutocleanerBot.Core;
using RimWorld;
using Verse;
using Verse.AI;

namespace AutocleanerBot;

public sealed class JobDriver_GotoDock : JobDriver_Goto
{
    public override IEnumerable<Toil> MakeNewToils()
    {
        yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.OnCell);
        Toil face = ToilMaker.MakeToil("FaceOutward");
        face.initAction = () => pawn.Rotation = Rot4.South;
        yield return face;
    }
}

public sealed class JobDriver_MoveToHold : JobDriver_Goto
{
    public override IEnumerable<Toil> MakeNewToils()
    {
        yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.OnCell);
        Toil hold = ToilMaker.MakeToil("HoldPosition");
        hold.initAction = delegate
        {
            Map.pawnDestinationReservationManager.Reserve(pawn, job, pawn.Position);
            pawn.pather?.StopDead();
        };
        hold.defaultCompleteMode = ToilCompleteMode.Never;
        yield return hold;
    }
}

public sealed class JobDriver_ChargeBot : JobDriver
{
    private const int PowerTimeoutTicks = 400;

    private PawnAutocleanerBot? Bot => pawn as PawnAutocleanerBot;

    public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

    public override IEnumerable<Toil> MakeNewToils()
    {
        PawnAutocleanerBot? bot = Bot;
        if (bot == null)
        {
            EndJobWith(JobCondition.Incompletable);
            yield break;
        }

        int unpoweredTicks = 0;
        Toil charge = ToilMaker.MakeToil("ChargeBot");
        charge.initAction = delegate
        {
            Map.pawnDestinationReservationManager.Reserve(pawn, job, pawn.Position);
            pawn.pather?.StopDead();
            bot.EnsureChargingSource();
        };
        charge.tickAction = delegate
        {
            if (bot.Paused || bot.ManualHoldActive)
            {
                EndJobWith(JobCondition.InterruptForced);
                return;
            }

            if (!bot.EnsureChargingSource())
            {
                if (++unpoweredTicks >= PowerTimeoutTicks)
                {
                    EndJobWith(JobCondition.Incompletable);
                }
                return;
            }

            unpoweredTicks = 0;
            // Exact 1-tick charging math (rate / 60f).
            bot.Charge = BatteryMath.ApplyDelta(bot.Charge, bot.MaxCharge, AutocleanerBotMod.Config.ChargeRatePerSec, 1);
            if (bot.Charge >= bot.MaxCharge)
            {
                EndJobWith(JobCondition.Succeeded);
            }
        };
        charge.AddFinishAction(bot.StopCharging);
        charge.defaultCompleteMode = ToilCompleteMode.Never;
        yield return charge;
    }
}

public sealed class JobDriver_CleanBatch : JobDriver
{
    private float workDone;
    private float totalWorkDone;
    private float totalWorkRequired;

    private Filth? CurrentFilth => job.GetTarget(TargetIndex.A).Thing as Filth;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        pawn.ReserveAsManyAsPossible(job.GetTargetQueue(TargetIndex.A), job);
        return true;
    }

    public override IEnumerable<Toil> MakeNewToils()
    {
        PawnAutocleanerBot? bot = pawn as PawnAutocleanerBot;
        this.FailOn(() => bot == null || bot.Paused || bot.ManualHoldActive);

        Toil extract = Toils_JobTransforms.ClearDespawnedNullOrForbiddenQueuedTargets(TargetIndex.A);
        yield return extract;
        yield return Toils_JobTransforms.SucceedOnNoTargetInQueue(TargetIndex.A);
        yield return Toils_JobTransforms.ExtractNextTargetFromQueue(TargetIndex.A);

        Toil gotoFilth = Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.OnCell)
            .JumpIfDespawnedOrNullOrForbidden(TargetIndex.A, extract);
        yield return SkipOutsideHomeArea(gotoFilth, extract);

        Toil clean = ToilMaker.MakeToil("CleanFilth");
        clean.initAction = delegate
        {
            Filth? f = CurrentFilth;
            workDone = 0f;
            totalWorkDone = 0f;
            totalWorkRequired = f != null ? f.def.filth.cleaningWorkToReduceThickness * f.thickness : 0f;
        };
        clean.tickAction = delegate
        {
            Filth? filth = CurrentFilth;
            if (filth == null || bot == null)
            {
                ReadyForNextToil();
                return;
            }

            workDone += 1f;
            totalWorkDone += 1f;
            // Exact 1-tick cleaning drain math (rate / 60f).
            bot.Charge = BatteryMath.ApplyDelta(bot.Charge, bot.MaxCharge, -AutocleanerBotMod.Config.CleanDrainPerSec, 1);
            if (bot.LowPower)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            if (workDone > filth.def.filth.cleaningWorkToReduceThickness)
            {
                using (LogicalFloorsCompat.OnFloor(filth))
                {
                    filth.ThinFilth();
                }

                workDone = 0f;
                if (filth.Destroyed)
                {
                    clean.actor.records.Increment(RecordDefOf.MessesCleaned);
                    ReadyForNextToil();
                }
            }
        };
        clean.defaultCompleteMode = ToilCompleteMode.Never;
        clean.WithProgressBar(TargetIndex.A, () => totalWorkRequired > 0f ? totalWorkDone / totalWorkRequired : 0f, interpolateBetweenActorAndTarget: true);
        clean.PlaySustainerOrSound(() => SoundDefOf.Interact_CleanFilth);
        clean.JumpIfDespawnedOrNullOrForbidden(TargetIndex.A, extract);
        clean.AddFailCondition(() => CurrentFilth != null && LogicalFloorsCompat.FloorOf(pawn) != LogicalFloorsCompat.FloorOf(CurrentFilth!));
        yield return SkipOutsideHomeArea(clean, extract);
        yield return Toils_Jump.Jump(extract);
    }

    private Toil SkipOutsideHomeArea(Toil toil, Toil next)
    {
        if (!LogicalFloorsCompat.Available)
        {
            return toil.JumpIfOutsideHomeArea(TargetIndex.A, next);
        }

        toil.AddPreTickAction(delegate
        {
            Filth? filth = CurrentFilth;
            if (filth?.Map != null && !LogicalFloorsCompat.InHomeArea(filth))
            {
                JumpToToil(next);
            }
        });
        return toil;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref workDone, "workDone", 0f);
        Scribe_Values.Look(ref totalWorkDone, "totalWorkDone", 0f);
        Scribe_Values.Look(ref totalWorkRequired, "totalWorkRequired", 0f);
    }
}

public sealed class JobDriver_WaitForRepair : JobDriver
{
    public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

    public override IEnumerable<Toil> MakeNewToils()
    {
        PawnAutocleanerBot? bot = pawn as PawnAutocleanerBot;
        if (bot == null)
        {
            EndJobWith(JobCondition.Incompletable);
            yield break;
        }

        Toil wait = ToilMaker.MakeToil("WaitForRepair");
        wait.initAction = delegate
        {
            Map.pawnDestinationReservationManager.Reserve(pawn, job, pawn.Position);
            pawn.pather?.StopDead();
        };
        wait.tickAction = delegate
        {
            if (pawn.IsHashIntervalTick(60))
            {
                if (!bot.NeedsRepair)
                {
                    EndJobWith(JobCondition.Succeeded);
                }
                else if (bot.Paused || bot.ManualHoldActive)
                {
                    EndJobWith(JobCondition.InterruptForced);
                }
            }
        };
        wait.defaultCompleteMode = ToilCompleteMode.Never;
        yield return wait;
    }
}

public sealed class JobDriver_RepairBot : JobDriver
{
    private const float WorkNeeded = 800f;
    private float workDone;

    private bool UsesComponent => job.GetTarget(TargetIndex.B).HasThing;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        if (!pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed))
        {
            return false;
        }

        if (UsesComponent && !pawn.Reserve(job.targetB, job, 1, 1, null, errorOnFailed))
        {
            return false;
        }

        return true;
    }

    public override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        if (UsesComponent)
        {
            yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.ClosestTouch)
                .FailOnDespawnedNullOrForbidden(TargetIndex.B)
                .FailOnSomeonePhysicallyInteracting(TargetIndex.B);
            yield return Toils_Haul.StartCarryThing(TargetIndex.B);
        }

        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);

        Toil repair = ToilMaker.MakeToil("RepairBot");
        repair.tickAction = delegate
        {
            Pawn actor = repair.actor;
            actor.skills?.Learn(SkillDefOf.Construction, 0.05f);
            workDone += actor.GetStatValue(StatDefOf.ConstructionSpeed) * 1.7f;
            if (workDone < WorkNeeded)
            {
                return;
            }

            if (TargetThingA is not PawnAutocleanerBot bot)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            if (UsesComponent)
            {
                Thing? carried = actor.carryTracker?.CarriedThing;
                if (carried != null && carried.def == ThingDefOf.ComponentIndustrial)
                {
                    Thing single = carried.SplitOff(1);
                    single.Destroy();
                }
                else
                {
                    Thing? targetComp = job.GetTarget(TargetIndex.B).Thing;
                    if (targetComp != null && !targetComp.Destroyed)
                    {
                        Thing single = targetComp.SplitOff(1);
                        single.Destroy();
                    }
                }
            }

            bot.health.Reset();
            actor.records.Increment(RecordDefOf.ThingsRepaired);
            EffecterDefOf.Deflect_Metal.Spawn().Trigger(bot, actor);
            EndJobWith(JobCondition.Succeeded);
        };
        repair.defaultCompleteMode = ToilCompleteMode.Never;
        repair.activeSkill = () => SkillDefOf.Construction;
        repair.FailOnDespawnedOrNull(TargetIndex.A);
        repair.FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch);
        repair.WithProgressBar(TargetIndex.A, () => workDone / WorkNeeded);
        repair.WithEffect(TargetThingA.def.repairEffect, TargetIndex.A);
        yield return repair;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref workDone, "workDone", 0f);
    }
}
