using System;

namespace NobodyOrderAutomation;

internal static class ShipAllButtonRetryPolicy
{
    private const float InitialDelaySeconds = 0.5f;
    private const float MaximumDelaySeconds = 5f;

    internal static float GetDelaySeconds(int consecutiveFailures)
    {
        if (consecutiveFailures <= 0)
        {
            return 0f;
        }

        int exponent = Math.Min(consecutiveFailures - 1, 4);
        float delay = InitialDelaySeconds * (1 << exponent);
        return Math.Min(delay, MaximumDelaySeconds);
    }
}
