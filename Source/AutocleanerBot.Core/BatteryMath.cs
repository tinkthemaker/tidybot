namespace AutocleanerBot.Core;

public static class BatteryMath
{
    public const float TicksPerSecond = 60f;

    /// <summary>
    /// Applies a per-second rate scaled accurately by delta ticks (positive charges, negative drains).
    /// Eliminates the legacy 2x rate bug from dividing by dischargePeriodTicks inside a 60 Hz tickAction.
    /// </summary>
    public static float ApplyDelta(float current, float max, float ratePerSecond, int deltaTicks)
    {
        if (max <= 0f || deltaTicks <= 0)
        {
            return Math.Clamp(current, 0f, Math.Max(0f, max));
        }

        float delta = ratePerSecond * (deltaTicks / TicksPerSecond);
        return Math.Clamp(current + delta, 0f, max);
    }

    public static float ChargeFraction(float current, float max)
        => max <= 0f ? 0f : Math.Clamp(current / max, 0f, 1f);

    public static bool ShouldStartCharging(float current, float max, float lowThreshold)
        => ChargeFraction(current, max) < Math.Clamp(lowThreshold, 0f, 1f);

    public static bool ShouldFinishCharging(float current, float max, float resumeThreshold)
        => ChargeFraction(current, max) >= Math.Clamp(resumeThreshold, 0f, 1f);
}
