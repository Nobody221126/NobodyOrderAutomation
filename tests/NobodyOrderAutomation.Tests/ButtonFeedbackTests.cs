using NobodyOrderAutomation;
using System.Collections.Generic;

internal static class ButtonFeedbackTests
{
    internal static IReadOnlyList<TestCase> Cases { get; } = new TestCase[]
    {
        new("button feedback reports shipped count", ReportsShippedCount),
        new("button feedback reports no stock", ReportsNoStock),
        new("button feedback prioritizes fatal stop", ReportsFatalStop),
        new("button feedback reports recoverable failures", ReportsRecoverableFailures),
        new("button feedback reports empty order list", ReportsNoOrders),
        new("button feedback reports retry failure without shipments", ReportsRetryFailure),
    };

    private static void ReportsShippedCount()
    {
        AssertEx.Equal("Shipped 50", ShipAllButtonFeedback.Resolve(50, 18, 0, 0, 68));
    }

    private static void ReportsNoStock()
    {
        AssertEx.Equal("No stock", ShipAllButtonFeedback.Resolve(0, 18, 0, 0, 18));
    }

    private static void ReportsFatalStop()
    {
        AssertEx.Equal("Stopped", ShipAllButtonFeedback.Resolve(12, 0, 0, 1, 13));
    }

    private static void ReportsRecoverableFailures()
    {
        AssertEx.Equal("Shipped 4 (1 failed)", ShipAllButtonFeedback.Resolve(4, 0, 1, 0, 5));
    }

    private static void ReportsNoOrders()
    {
        AssertEx.Equal("No orders", ShipAllButtonFeedback.Resolve(0, 0, 0, 0, 0));
    }

    private static void ReportsRetryFailure()
    {
        AssertEx.Equal("Retry failed", ShipAllButtonFeedback.Resolve(0, 0, 1, 0, 1));
    }
}
