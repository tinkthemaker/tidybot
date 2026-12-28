using RimWorld;
using Verse;

namespace AutocleanerBot;

/// <summary>
/// Standable 1x1 powered charging dock pad. Draws 5W standby and 50W when a bot charges on it.
/// </summary>
public sealed class Building_BotDock : Building
{
    public const float StandbyWatts = -5f;
    public const float ChargingWatts = -50f;

    private bool isChargingBot;
    private CompPowerTrader? powerComp;

    public CompPowerTrader? TraderComp => powerComp ??= GetComp<CompPowerTrader>();
    public bool IsPowered => TraderComp != null && TraderComp.PowerOn && TraderComp.PowerNet != null && TraderComp.PowerNet.HasActivePowerSource;
    public bool IsChargingBot => isChargingBot;

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        powerComp = GetComp<CompPowerTrader>();
        UpdatePowerDraw();
    }

    public void SetCharging(bool charging)
    {
        if (isChargingBot == charging)
        {
            return;
        }

        isChargingBot = charging;
        UpdatePowerDraw();
    }

    public override void TickRare()
    {
        base.TickRare();
        if (isChargingBot && !HasChargingBotHere())
        {
            isChargingBot = false;
        }

        UpdatePowerDraw();
    }

    public override string GetInspectString()
    {
        string baseStr = base.GetInspectString();
        string status = isChargingBot ? "AB_DockStatusCharging".Translate() : "AB_DockStatusStandby".Translate();
        return string.IsNullOrEmpty(baseStr) ? status : $"{baseStr}\n{status}";
    }

    private bool HasChargingBotHere()
    {
        if (!Spawned || Map == null)
        {
            return false;
        }

        List<Thing> things = Position.GetThingList(Map);
        for (int i = 0; i < things.Count; i++)
        {
            if (things[i] is PawnAutocleanerBot bot && bot.CurJobDef == BotDefs.BotJob_Charge)
            {
                return true;
            }
        }

        return false;
    }

    private void UpdatePowerDraw()
    {
        CompPowerTrader? comp = TraderComp;
        if (comp != null)
        {
            comp.PowerOutput = isChargingBot ? ChargingWatts : StandbyWatts;
        }
    }
}
