namespace NobodyOrderAutomation;

internal static class ShipAllButtonFeedback
{
    internal static string Resolve(
        int confirmedCount,
        int insufficientCount,
        int recoverableFailureCount,
        int fatalFailureCount,
        int snapshotCount)
    {
        if (fatalFailureCount > 0)
        {
            return "Stopped";
        }

        if (recoverableFailureCount > 0)
        {
            return confirmedCount > 0
                ? $"Shipped {confirmedCount} ({recoverableFailureCount} failed)"
                : "Retry failed";
        }

        if (confirmedCount > 0)
        {
            return $"Shipped {confirmedCount}";
        }

        if (insufficientCount > 0)
        {
            return "No stock";
        }

        return snapshotCount == 0 ? "No orders" : "Nothing shipped";
    }
}
