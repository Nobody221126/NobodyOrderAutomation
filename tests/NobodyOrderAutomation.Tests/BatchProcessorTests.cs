using NobodyOrderAutomation;
using System;
using System.Collections.Generic;

internal static class BatchProcessorTests
{
    internal static IReadOnlyList<TestCase> Cases { get; } = new TestCase[]
    {
        new("non-contiguous order IDs", NonContiguousOrderIds),
        new("insufficient first order does not block later order", InsufficientFirstOrderDoesNotBlockLaterOrder),
        new("inventory depletion mid-batch", InventoryDepletionMidBatch),
        new("repeat run is native-state duplicate-safe", RepeatRunIsDuplicateSafe),
        new("malformed order is preserved", MalformedOrderIsPreserved),
        new("recoverable shipment failure does not block later order", RecoverableFailureDoesNotBlockLaterOrder),
        new("fatal shipment failure preserves partial result and stops", FatalFailurePreservesPartialResult),
        new("availability exception preserves partial result and stops", AvailabilityExceptionPreservesPartialResult),
        new("duplicate IDs in one snapshot are processed once", DuplicateIdsAreProcessedOnce),
        new("confirmed revenue includes only orders committed by this batch", ConfirmedRevenueIsScopedToBatch),
        new("confirmed item quantity counts units rather than orders", ConfirmedItemQuantityCountsUnits),
        new("empty snapshot completes without mutation", EmptySnapshotCompletesWithoutMutation),
        new("diagnostic callback failure does not change shipment outcome", DiagnosticCallbackFailureIsIgnored),
        new("TryShip exception preserves partial result and stops", TryShipExceptionPreservesPartialResult),
        new("already committed order is removed even when stock is zero", AlreadyCommittedOrderIgnoresStock),
        new("default attempt result is rejected as unknown", DefaultAttemptResultIsRejected),
        new("employee-committed order interleaves safely with batch shipments", EmployeeCommittedOrderInterleavesSafely),
    };

    private static void NonContiguousOrderIds()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 3 });
        BatchProcessResult result = Run(runtime,
            new BatchOrder(5212, 10, 1),
            new BatchOrder(5225, 10, 1),
            new BatchOrder(5300, 10, 1));

        AssertEx.Equal(3, result.ConfirmedCount);
        AssertEx.Equal(0, result.InsufficientCount);
        AssertEx.Equal(0, runtime.Inventory[10]);
    }

    private static void InsufficientFirstOrderDoesNotBlockLaterOrder()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 0, [20] = 1 });
        BatchProcessResult result = Run(runtime,
            new BatchOrder(100, 10, 1),
            new BatchOrder(200, 20, 1));

        AssertEx.Equal(1, result.InsufficientCount);
        AssertEx.Equal(1, result.ConfirmedCount);
        AssertEx.True(!result.OrderIdsToRemoveFromPanel.Contains(100), "insufficient order must remain visible");
        AssertEx.True(result.OrderIdsToRemoveFromPanel.Contains(200), "fulfilled later order must be removed");
    }

    private static void InventoryDepletionMidBatch()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 2 });
        BatchProcessResult result = Run(runtime,
            new BatchOrder(1, 10, 1),
            new BatchOrder(2, 10, 1),
            new BatchOrder(3, 10, 1));

        AssertEx.Equal(2, result.ConfirmedCount);
        AssertEx.Equal(1, result.InsufficientCount);
        AssertEx.Equal(0, runtime.Inventory[10]);
        AssertEx.True(!result.OrderIdsToRemoveFromPanel.Contains(3), "order encountered after depletion must remain");
    }

    private static void RepeatRunIsDuplicateSafe()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 2 });
        BatchOrder[] orders = { new(1, 10, 1), new(2, 10, 1) };

        BatchProcessResult first = ShipAllBatchProcessor.Process(orders, runtime);
        BatchProcessResult second = ShipAllBatchProcessor.Process(orders, runtime);

        AssertEx.Equal(2, first.ConfirmedCount);
        AssertEx.Equal(0, second.ConfirmedCount);
        AssertEx.Equal(2, second.DuplicateCount);
        AssertEx.Equal(0, runtime.Inventory[10]);
        AssertEx.Equal(2, runtime.ShippedOrderIds.Count);
    }

    private static void MalformedOrderIsPreserved()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 1 });
        BatchProcessResult result = Run(runtime,
            new BatchOrder(0, 10, 1),
            new BatchOrder(2, 10, 1));

        AssertEx.Equal(1, result.MalformedCount);
        AssertEx.Equal(1, result.ConfirmedCount);
        AssertEx.True(!result.OrderIdsToRemoveFromPanel.Contains(0), "malformed order must not be removed");
    }

    private static void RecoverableFailureDoesNotBlockLaterOrder()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 3 });
        runtime.Attempts[2] = ShipAttemptResult.RejectedSafe("simulated safe rollback");

        BatchProcessResult result = Run(runtime,
            new BatchOrder(1, 10, 1),
            new BatchOrder(2, 10, 1),
            new BatchOrder(3, 10, 1));

        AssertEx.Equal(2, result.ConfirmedCount);
        AssertEx.Equal(1, result.RecoverableFailureCount);
        AssertEx.Equal(0, result.FatalFailureCount);
        AssertEx.True(!result.OrderIdsToRemoveFromPanel.Contains(2), "safely rejected order must remain pending");
        AssertEx.True(result.OrderIdsToRemoveFromPanel.Contains(3), "later order must still be attempted");
    }

    private static void FatalFailurePreservesPartialResult()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 3 });
        runtime.Attempts[2] = ShipAttemptResult.Fatal("simulated uncertain state");

        BatchProcessResult result = Run(runtime,
            new BatchOrder(1, 10, 1),
            new BatchOrder(2, 10, 1),
            new BatchOrder(3, 10, 1));

        AssertEx.Equal(1, result.ConfirmedCount);
        AssertEx.Equal(1, result.FatalFailureCount);
        AssertEx.True(result.OrderIdsToRemoveFromPanel.Contains(1), "confirmed order before failure must remain in cleanup result");
        AssertEx.True(!result.OrderIdsToRemoveFromPanel.Contains(2), "uncertain order must remain visible");
        AssertEx.True(!runtime.AttemptedOrderIds.Contains(3), "fatal failure must stop later mutation");
    }

    private static void AvailabilityExceptionPreservesPartialResult()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 3 })
        {
            ThrowAvailabilityForOrderId = 2,
        };

        BatchProcessResult result = Run(runtime,
            new BatchOrder(1, 10, 1),
            new BatchOrder(2, 10, 1),
            new BatchOrder(3, 10, 1));

        AssertEx.Equal(1, result.ConfirmedCount);
        AssertEx.Equal(1, result.FatalFailureCount);
        AssertEx.True(result.OrderIdsToRemoveFromPanel.Contains(1), "partial cleanup must survive availability exception");
        AssertEx.True(!runtime.AttemptedOrderIds.Contains(3), "availability exception must stop the batch");
    }

    private static void DuplicateIdsAreProcessedOnce()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 2 });

        BatchProcessResult result = Run(runtime,
            new BatchOrder(1, 10, 1),
            new BatchOrder(1, 10, 1));

        AssertEx.Equal(1, result.ConfirmedCount);
        AssertEx.Equal(1, result.DuplicateCount);
        AssertEx.Equal(1, runtime.ShippedOrderIds.Count);
        AssertEx.Equal(1, runtime.Inventory[10]);
    }

    private static void ConfirmedRevenueIsScopedToBatch()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 2, [20] = 0 });

        BatchProcessResult result = Run(runtime,
            new BatchOrder(1, 10, 1, totalPrice: 176),
            new BatchOrder(2, 20, 1, totalPrice: 1080),
            new BatchOrder(3, 10, 1, totalPrice: 46));

        AssertEx.Equal(2, result.ConfirmedCount);
        AssertEx.Equal(1, result.InsufficientCount);
        AssertEx.Equal(222L, result.ConfirmedOrderValue);
    }

    private static void ConfirmedItemQuantityCountsUnits()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 3 });

        BatchProcessResult result = Run(runtime,
            new BatchOrder(1, 10, 2, totalPrice: 200),
            new BatchOrder(2, 10, 1, totalPrice: 100));

        AssertEx.Equal(2, result.ConfirmedCount);
        AssertEx.Equal(3, result.ConfirmedItemQuantity);
        AssertEx.Equal(0, runtime.Inventory[10]);
    }

    private static void EmptySnapshotCompletesWithoutMutation()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 3 });

        BatchProcessResult result = ShipAllBatchProcessor.Process(Array.Empty<BatchOrder>(), runtime);

        AssertEx.Equal("all-snapshot-orders-examined", result.CompletionReason);
        AssertEx.Equal(0, result.ConfirmedCount);
        AssertEx.Equal(0, runtime.AttemptedOrderIds.Count);
        AssertEx.Equal(3, runtime.Inventory[10]);
    }

    private static void DiagnosticCallbackFailureIsIgnored()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 1 });

        BatchProcessResult result = ShipAllBatchProcessor.Process(
            new[] { new BatchOrder(1, 10, 1) },
            runtime,
            _ => throw new InvalidOperationException("simulated diagnostic failure"));

        AssertEx.Equal(1, result.ConfirmedCount);
        AssertEx.Equal(0, result.FatalFailureCount);
        AssertEx.Equal(0, runtime.Inventory[10]);
    }

    private static void TryShipExceptionPreservesPartialResult()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 3 })
        {
            ThrowTryShipForOrderId = 2,
        };

        BatchProcessResult result = Run(runtime,
            new BatchOrder(1, 10, 1),
            new BatchOrder(2, 10, 1),
            new BatchOrder(3, 10, 1));

        AssertEx.Equal(1, result.ConfirmedCount);
        AssertEx.Equal(1, result.FatalFailureCount);
        AssertEx.True(result.OrderIdsToRemoveFromPanel.Contains(1), "confirmed order before exception must remain in cleanup result");
        AssertEx.True(!runtime.AttemptedOrderIds.Contains(3), "runtime exception must stop later mutation");
    }

    private static void AlreadyCommittedOrderIgnoresStock()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 0 });
        runtime.ShippedOrderIds.Add(1);

        BatchProcessResult result = Run(runtime, new BatchOrder(1, 10, 1));

        AssertEx.Equal(0, result.ConfirmedCount);
        AssertEx.Equal(1, result.DuplicateCount);
        AssertEx.True(result.OrderIdsToRemoveFromPanel.Contains(1), "native committed order must be removed from the pending panel");
        AssertEx.Equal(0, runtime.Inventory[10]);
    }

    private static void DefaultAttemptResultIsRejected()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 1 });
        runtime.Attempts[1] = default;

        BatchProcessResult result = Run(runtime, new BatchOrder(1, 10, 1));

        AssertEx.Equal(0, result.ConfirmedCount);
        AssertEx.Equal(1, result.FatalFailureCount);
        AssertEx.True(!result.OrderIdsToRemoveFromPanel.Contains(1), "unknown runtime result must not remove the order");
        AssertEx.Equal(1, runtime.Inventory[10]);
    }

    private static void EmployeeCommittedOrderInterleavesSafely()
    {
        FakeRuntime runtime = new(new Dictionary<int, int> { [10] = 2 });
        runtime.ShippedOrderIds.Add(2);

        BatchProcessResult result = Run(runtime,
            new BatchOrder(1, 10, 1, totalPrice: 100),
            new BatchOrder(2, 10, 1, totalPrice: 200),
            new BatchOrder(3, 10, 1, totalPrice: 300));

        AssertEx.Equal(2, result.ConfirmedCount);
        AssertEx.Equal(1, result.DuplicateCount);
        AssertEx.Equal(2, result.ConfirmedItemQuantity);
        AssertEx.Equal(400L, result.ConfirmedOrderValue);
        AssertEx.Equal(0, runtime.Inventory[10]);
        AssertEx.Equal(3, result.OrderIdsToRemoveFromPanel.Count);
    }

    private static BatchProcessResult Run(FakeRuntime runtime, params BatchOrder[] orders)
    {
        return ShipAllBatchProcessor.Process(orders, runtime);
    }

    private sealed class FakeRuntime : IShipAllRuntime
    {
        internal FakeRuntime(Dictionary<int, int> inventory)
        {
            Inventory = inventory;
        }

        internal Dictionary<int, int> Inventory { get; }
        internal List<int> ShippedOrderIds { get; } = new();
        internal List<int> AttemptedOrderIds { get; } = new();
        internal Dictionary<int, ShipAttemptResult> Attempts { get; } = new();
        internal int? ThrowAvailabilityForOrderId { get; init; }
        internal int? ThrowTryShipForOrderId { get; init; }

        private int GetAvailable(BatchOrder order)
        {
            if (ThrowAvailabilityForOrderId == order.OrderId)
            {
                throw new InvalidOperationException("simulated availability failure");
            }

            return Inventory.TryGetValue(order.ItemId, out int count) ? count : 0;
        }

        public ShipAttemptResult TryShip(BatchOrder order)
        {
            AttemptedOrderIds.Add(order.OrderId);
            if (ThrowTryShipForOrderId == order.OrderId)
            {
                throw new InvalidOperationException("simulated TryShip failure");
            }

            if (ShippedOrderIds.Contains(order.OrderId))
            {
                return ShipAttemptResult.AlreadyCommitted("native status is no longer WaitPay");
            }

            if (Attempts.TryGetValue(order.OrderId, out ShipAttemptResult configured))
            {
                return configured;
            }

            int available = GetAvailable(order);
            if (available < order.Quantity)
            {
                return ShipAttemptResult.Insufficient(available, "insufficient");
            }

            Inventory[order.ItemId] = available - order.Quantity;
            ShippedOrderIds.Add(order.OrderId);
            return ShipAttemptResult.Committed();
        }
    }
}
