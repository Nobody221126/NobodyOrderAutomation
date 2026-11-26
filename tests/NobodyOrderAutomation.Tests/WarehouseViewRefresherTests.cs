using NobodyOrderAutomation;
using System;
using System.Collections.Generic;

internal static class WarehouseViewRefresherTests
{
    internal static IReadOnlyList<TestCase> Cases { get; } = new TestCase[]
    {
        new("warehouse refresh rebinds the exact remaining order count", RebindsRemainingOrders),
        new("warehouse refresh clears the order view at zero", ClearsEmptyOrderView),
        new("warehouse refresh still rebinds orders if inventory refresh fails", RebindsAfterPanelRefreshFailure),
        new("warehouse refresh reports both operation failures", ReportsBothRefreshFailures),
        new("warehouse refresh rejects a negative order count", RejectsNegativeOrderCount),
        new("warehouse refresh rejects a missing runtime", RejectsMissingRuntime),
    };

    private static void RebindsRemainingOrders()
    {
        FakeWarehouseView runtime = new();

        WarehouseViewRefresher.Refresh(runtime, remainingOrderCount: 6);

        AssertEx.Equal(2, runtime.Calls.Count);
        AssertEx.Equal("panel", runtime.Calls[0]);
        AssertEx.Equal("orders:6", runtime.Calls[1]);
    }

    private static void ClearsEmptyOrderView()
    {
        FakeWarehouseView runtime = new();

        WarehouseViewRefresher.Refresh(runtime, remainingOrderCount: 0);

        AssertEx.Equal("orders:0", runtime.Calls[1]);
    }

    private static void RebindsAfterPanelRefreshFailure()
    {
        FakeWarehouseView runtime = new() { ThrowRefreshingPanel = true };

        try
        {
            WarehouseViewRefresher.Refresh(runtime, remainingOrderCount: 1);
            throw new InvalidOperationException("refresh failure should be reported");
        }
        catch (AggregateException)
        {
            AssertEx.Equal("orders:1", runtime.Calls[^1]);
        }
    }

    private static void ReportsBothRefreshFailures()
    {
        FakeWarehouseView runtime = new()
        {
            ThrowRefreshingPanel = true,
            ThrowShowingOrders = true,
        };

        try
        {
            WarehouseViewRefresher.Refresh(runtime, remainingOrderCount: 2);
            throw new InvalidOperationException("both refresh failures should be reported");
        }
        catch (AggregateException exception)
        {
            AssertEx.Equal(2, exception.InnerExceptions.Count);
            AssertEx.Equal(2, runtime.Calls.Count);
            AssertEx.Equal("orders:2", runtime.Calls[1]);
        }
    }

    private static void RejectsNegativeOrderCount()
    {
        FakeWarehouseView runtime = new();

        try
        {
            WarehouseViewRefresher.Refresh(runtime, remainingOrderCount: -1);
            throw new InvalidOperationException("negative count should be rejected");
        }
        catch (ArgumentOutOfRangeException)
        {
            AssertEx.Equal(0, runtime.Calls.Count);
        }
    }

    private static void RejectsMissingRuntime()
    {
        try
        {
            WarehouseViewRefresher.Refresh(null!, remainingOrderCount: 0);
            throw new InvalidOperationException("missing runtime should be rejected");
        }
        catch (ArgumentNullException)
        {
        }
    }

    private sealed class FakeWarehouseView : IWarehouseViewRefreshRuntime
    {
        internal List<string> Calls { get; } = new();
        internal bool ThrowRefreshingPanel { get; init; }
        internal bool ThrowShowingOrders { get; init; }

        public void RefreshPanel()
        {
            Calls.Add("panel");
            if (ThrowRefreshingPanel)
            {
                throw new InvalidOperationException("simulated panel refresh failure");
            }
        }

        public void ShowOrders(int count)
        {
            Calls.Add($"orders:{count}");
            if (ThrowShowingOrders)
            {
                throw new InvalidOperationException("simulated order rebind failure");
            }
        }
    }
}
