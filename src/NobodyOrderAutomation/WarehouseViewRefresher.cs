using System;
using System.Collections.Generic;

namespace NobodyOrderAutomation;

internal interface IWarehouseViewRefreshRuntime
{
    void RefreshPanel();
    void ShowOrders(int count);
}

internal static class WarehouseViewRefresher
{
    internal static void Refresh(
        IWarehouseViewRefreshRuntime runtime,
        int remainingOrderCount)
    {
        if (runtime == null)
        {
            throw new ArgumentNullException(nameof(runtime));
        }

        if (remainingOrderCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(remainingOrderCount));
        }

        List<Exception> failures = new();
        try
        {
            runtime.RefreshPanel();
        }
        catch (Exception exception)
        {
            failures.Add(exception);
        }

        try
        {
            runtime.ShowOrders(remainingOrderCount);
        }
        catch (Exception exception)
        {
            failures.Add(exception);
        }

        if (failures.Count > 0)
        {
            throw new AggregateException(
                "one or more warehouse view refresh operations failed",
                failures);
        }
    }
}
