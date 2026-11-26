using System;
using System.Collections.Generic;

namespace NobodyOrderAutomation;

internal readonly struct BatchOrder
{
    internal BatchOrder(int orderId, int itemId, int quantity, int totalPrice = 0)
    {
        OrderId = orderId;
        ItemId = itemId;
        Quantity = quantity;
        TotalPrice = totalPrice;
    }

    internal int OrderId { get; }
    internal int ItemId { get; }
    internal int Quantity { get; }
    internal int TotalPrice { get; }
}

internal enum ShipAttemptKind
{
    Unknown = 0,
    Committed,
    AlreadyCommitted,
    Insufficient,
    RejectedSafe,
    Fatal,
}

internal readonly struct ShipAttemptResult
{
    private ShipAttemptResult(ShipAttemptKind kind, string message, int available)
    {
        Kind = kind;
        Message = message;
        Available = available;
    }

    internal ShipAttemptKind Kind { get; }
    internal string Message { get; }
    internal int Available { get; }

    internal static ShipAttemptResult Committed(string message = "") =>
        new(ShipAttemptKind.Committed, message, 0);

    internal static ShipAttemptResult AlreadyCommitted(string message) =>
        new(ShipAttemptKind.AlreadyCommitted, message, 0);

    internal static ShipAttemptResult Insufficient(int available, string message = "") =>
        new(ShipAttemptKind.Insufficient, message, available);

    internal static ShipAttemptResult RejectedSafe(string message) =>
        new(ShipAttemptKind.RejectedSafe, message, 0);

    internal static ShipAttemptResult Fatal(string message) =>
        new(ShipAttemptKind.Fatal, message, 0);
}

internal interface IShipAllRuntime
{
    ShipAttemptResult TryShip(BatchOrder order);
}

internal enum BatchEventKind
{
    Confirmed,
    Duplicate,
    Insufficient,
    Malformed,
    RecoverableFailure,
    FatalFailure,
}

internal readonly struct BatchEvent
{
    internal BatchEvent(BatchEventKind kind, BatchOrder order, int available = 0, string error = "")
    {
        Kind = kind;
        Order = order;
        Available = available;
        Error = error;
    }

    internal BatchEventKind Kind { get; }
    internal BatchOrder Order { get; }
    internal int Available { get; }
    internal string Error { get; }
}

internal sealed class BatchProcessResult
{
    internal string CompletionReason { get; set; } = "all-snapshot-orders-examined";
    internal int ConfirmedCount { get; set; }
    internal int ConfirmedItemQuantity { get; set; }
    internal int InsufficientCount { get; set; }
    internal int DuplicateCount { get; set; }
    internal int MalformedCount { get; set; }
    internal int RecoverableFailureCount { get; set; }
    internal int FatalFailureCount { get; set; }
    internal long ConfirmedOrderValue { get; set; }
    internal HashSet<int> OrderIdsToRemoveFromPanel { get; } = new();
}

internal static class ShipAllBatchProcessor
{
    internal static BatchProcessResult Process(
        IReadOnlyList<BatchOrder> orders,
        IShipAllRuntime runtime,
        Action<BatchEvent>? report = null)
    {
        BatchProcessResult result = new();
        HashSet<int> seenOrderIds = new();

        foreach (BatchOrder order in orders)
        {
            if (order.OrderId <= 0 || order.ItemId <= 0 || order.Quantity <= 0)
            {
                result.MalformedCount++;
                ReportSafely(report, new BatchEvent(BatchEventKind.Malformed, order));
                continue;
            }

            if (!seenOrderIds.Add(order.OrderId))
            {
                result.DuplicateCount++;
                ReportSafely(report, new BatchEvent(BatchEventKind.Duplicate, order));
                continue;
            }

            ShipAttemptResult attempt;
            try
            {
                attempt = runtime.TryShip(order);
            }
            catch (Exception exception)
            {
                attempt = ShipAttemptResult.Fatal(
                    $"TryShip raised {exception.GetType().Name}: {exception.Message}");
            }

            switch (attempt.Kind)
            {
                case ShipAttemptKind.Committed:
                    result.OrderIdsToRemoveFromPanel.Add(order.OrderId);
                    result.ConfirmedCount++;
                    result.ConfirmedItemQuantity += order.Quantity;
                    result.ConfirmedOrderValue += order.TotalPrice;
                    ReportSafely(report, new BatchEvent(
                        BatchEventKind.Confirmed,
                        order,
                        attempt.Available,
                        attempt.Message));
                    break;

                case ShipAttemptKind.AlreadyCommitted:
                    result.OrderIdsToRemoveFromPanel.Add(order.OrderId);
                    result.DuplicateCount++;
                    ReportSafely(report, new BatchEvent(
                        BatchEventKind.Duplicate,
                        order,
                        attempt.Available,
                        attempt.Message));
                    break;

                case ShipAttemptKind.Insufficient:
                    result.InsufficientCount++;
                    ReportSafely(report, new BatchEvent(
                        BatchEventKind.Insufficient,
                        order,
                        attempt.Available,
                        attempt.Message));
                    break;

                case ShipAttemptKind.RejectedSafe:
                    result.RecoverableFailureCount++;
                    ReportSafely(report, new BatchEvent(
                        BatchEventKind.RecoverableFailure,
                        order,
                        attempt.Available,
                        attempt.Message));
                    break;

                case ShipAttemptKind.Fatal:
                    result.FatalFailureCount++;
                    result.CompletionReason = $"fatal-order-{order.OrderId}";
                    ReportSafely(report, new BatchEvent(
                        BatchEventKind.FatalFailure,
                        order,
                        attempt.Available,
                        attempt.Message));
                    return result;

                default:
                    result.FatalFailureCount++;
                    result.CompletionReason = $"unknown-attempt-order-{order.OrderId}";
                    ReportSafely(report, new BatchEvent(
                        BatchEventKind.FatalFailure,
                        order,
                        attempt.Available,
                        $"unknown attempt kind {(int)attempt.Kind}"));
                    return result;
            }
        }

        return result;
    }

    private static void ReportSafely(Action<BatchEvent>? report, BatchEvent batchEvent)
    {
        if (report == null)
        {
            return;
        }

        try
        {
            report(batchEvent);
        }
        catch
        {
            // Diagnostics must never change shipment state or batch control flow.
        }
    }
}
