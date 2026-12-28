using RimWorld;
using UnityEngine;
using Verse;

namespace AutocleanerBot;

/// <summary>
/// Lossless ThingOwner&lt;Pawn&gt; container for packed autocleaner bots.
/// Eliminates the legacy Scribe_References save-loss bug completely.
/// </summary>
public sealed class CompBotContainer : ThingComp, IThingHolder
{
    private ThingOwner<Pawn> innerContainer;

    public PawnAutocleanerBot? ContainedBot => innerContainer.Count > 0 ? innerContainer[0] as PawnAutocleanerBot : null;

    public CompBotContainer()
    {
        innerContainer = new ThingOwner<Pawn>(this, oneStackOnly: true);
    }

    public void GetChildHolders(List<IThingHolder> outChildren)
        => ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());

    public ThingOwner GetDirectlyHeldThings() => innerContainer;

    public bool TryStore(PawnAutocleanerBot bot)
    {
        if (innerContainer.Count > 0)
        {
            return false;
        }

        bot.StopCharging();
        if (bot.Spawned)
        {
            bot.DeSpawn();
        }

        return innerContainer.TryAdd(bot, canMergeWithExistingStacks: false);
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Deep.Look(ref innerContainer, "innerContainer", this);
        innerContainer ??= new ThingOwner<Pawn>(this, oneStackOnly: true);
    }

    public override void PostDestroy(DestroyMode mode, Map previousMap)
    {
        innerContainer.ClearAndDestroyContents(mode);
        base.PostDestroy(mode, previousMap);
    }

    public override string CompInspectStringExtra()
    {
        PawnAutocleanerBot? bot = ContainedBot;
        if (bot == null)
        {
            return string.Empty;
        }

        float healthPct = bot.health?.summaryHealth?.SummaryHealthPercent ?? 1f;
        float chargePct = bot.Charge / Mathf.Max(1f, bot.MaxCharge);
        return $"{ "AB_InspectPackedHealth".Translate(healthPct.ToStringPercent()) }\n{ "AB_InspectPackedCharge".Translate(chargePct.ToStringPercent()) }";
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        yield return new Command_Action
        {
            defaultLabel = "AB_GizmoActivateLabel".Translate(),
            defaultDesc = "AB_GizmoActivateDesc".Translate(),
            icon = TexCommand.Install,
            action = DeployBot
        };
    }

    private void DeployBot()
    {
        if (!parent.Spawned || parent.Map == null)
        {
            return;
        }

        IntVec3 pos = parent.Position;
        Map map = parent.Map;
        PawnAutocleanerBot? bot = ContainedBot;

        if (bot != null)
        {
            innerContainer.Remove(bot);
            GenSpawn.Spawn(bot, pos, map);
        }
        else
        {
            var req = new PawnGenerationRequest(BotDefs.AutocleanerBotKind, Faction.OfPlayer)
            {
                FixedBiologicalAge = 0f,
                FixedChronologicalAge = 0f
            };
            bot = GenSpawn.Spawn(PawnGenerator.GeneratePawn(req), pos, map) as PawnAutocleanerBot;
        }

        parent.Destroy();
        if (bot != null)
        {
            Find.Selector.ClearSelection();
            Find.Selector.Select(bot);
        }
    }
}
