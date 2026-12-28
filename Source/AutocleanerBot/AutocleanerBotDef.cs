using RimWorld;
using Verse;

namespace AutocleanerBot;

public sealed class AutocleanerBotDef : ThingDef
{
    public ThingDef? fallbackOutletDef;
    public ThingDef? dockDef;
    public float maxCharge = 100f;
}

[DefOf]
public static class BotDefs
{
    public static ThingDef AutocleanerBot = null!;
    public static ThingDef AutocleanerBotItem = null!;
    public static ThingDef AutocleanerBotDock = null!;
    public static ThingDef AutocleanerBotOutlet = null!;
    public static PawnKindDef AutocleanerBotKind = null!;
    public static FleshTypeDef AutocleanerBotFlesh = null!;

    public static WorkGiverDef BotWorkGiver_CleanFilth = null!;
    public static WorkGiverDef BotWorkGiver_Repair = null!;

    public static JobDef BotJob_Clean = null!;
    public static JobDef BotJob_GotoDock = null!;
    public static JobDef BotJob_MoveToHold = null!;
    public static JobDef BotJob_Charge = null!;
    public static JobDef BotJob_WaitForRepair = null!;
    public static JobDef BotJob_Repair = null!;

    static BotDefs() => DefOfHelper.EnsureInitializedInCtor(typeof(BotDefs));
}
