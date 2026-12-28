using RimWorld;
using Verse;

namespace TidyBot;

public sealed class TidyBotDef : ThingDef
{
    public ThingDef? fallbackOutletDef;
    public ThingDef? dockDef;
    public float maxCharge = 100f;
}

[DefOf]
public static class BotDefs
{
    public static ThingDef TidyBot = null!;
    public static ThingDef TidyBotItem = null!;
    public static ThingDef TidyBotDock = null!;
    public static ThingDef TidyBotOutlet = null!;
    public static PawnKindDef TidyBotKind = null!;
    public static FleshTypeDef TidyBotFlesh = null!;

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
