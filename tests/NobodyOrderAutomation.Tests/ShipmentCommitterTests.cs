using NobodyOrderAutomation;
using System;
using System.Collections.Generic;

internal static class ShipmentCommitterTests
{
    internal static IReadOnlyList<TestCase> Cases { get; } = new TestCase[]
    {
        new("shipment copies durability and transitions to delivery", ShipmentCopiesDurabilityAndTransitions),
        new("shipment transition failure rolls back inventory and durability", ShipmentTransitionFailureRollsBack),
        new("shipment exception after native commit is not rolled back", ShipmentExceptionAfterCommitIsAccepted),
        new("partial inventory removal restores exact removed quantity", PartialInventoryRemovalIsRolledBack),
        new("remove exception is fatal because mutation is unknown", RemoveExceptionIsFatal),
        new("snapshot failure is safe before inventory mutation", SnapshotFailureIsSafe),
        new("durability write failure rolls back safely", DurabilityWriteFailureRollsBack),
        new("status read failure after transition is fatal and not rolled back", StatusReadFailureIsFatal),
        new("rollback failure is fatal", RollbackFailureIsFatal),
        new("invalid quantity is rejected before mutation", InvalidQuantityIsRejected),
        new("zero inventory removal is safely rejected", ZeroInventoryRemovalIsRejected),
        new("impossible inventory removal counts are fatal", ImpossibleInventoryRemovalCountsAreFatal),
        new("transition returning without commit rolls back", TransitionWithoutCommitRollsBack),
        new("order durability snapshot failure is safe", OrderDurabilitySnapshotFailureIsSafe),
        new("durability rollback failure is fatal", DurabilityRollbackFailureIsFatal),
    };

    private static void ShipmentCopiesDurabilityAndTransitions()
    {
        FakeShipmentRuntime runtime = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 0);
        ShipmentCommitResult result = ShipmentCommitter.Commit(runtime, quantity: 1);

        AssertEx.Equal(ShipmentCommitState.Committed, result.State);
        AssertEx.Equal(2, runtime.InventoryCount);
        AssertEx.Equal(82, runtime.OrderDurability);
        AssertEx.Equal(1, runtime.TransitionCalls);
        AssertEx.True(runtime.IsInDelivery, "order must be in delivery after a successful shipment");
        AssertEx.Equal(0, runtime.RestoreCalls);
    }

    private static void ShipmentTransitionFailureRollsBack()
    {
        FakeShipmentRuntime runtime = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 17) { ThrowDuringTransition = true };
        ShipmentCommitResult result = ShipmentCommitter.Commit(runtime, quantity: 1);

        AssertEx.Equal(ShipmentCommitState.RejectedSafe, result.State);
        AssertEx.Equal(3, runtime.InventoryCount);
        AssertEx.Equal(17, runtime.OrderDurability);
        AssertEx.Equal(1, runtime.RestoreCalls);
        AssertEx.True(!runtime.IsInDelivery, "failed transition must leave the order waiting");
    }

    private static void ShipmentExceptionAfterCommitIsAccepted()
    {
        FakeShipmentRuntime runtime = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 17)
        {
            ThrowDuringTransition = true,
            CommitBeforeThrow = true,
        };
        ShipmentCommitResult result = ShipmentCommitter.Commit(runtime, quantity: 1);

        AssertEx.Equal(ShipmentCommitState.Committed, result.State);
        AssertEx.Equal(2, runtime.InventoryCount);
        AssertEx.Equal(82, runtime.OrderDurability);
        AssertEx.Equal(0, runtime.RestoreCalls);
        AssertEx.True(runtime.IsInDelivery, "native committed state must win over a wrapper exception");
    }

    private static void PartialInventoryRemovalIsRolledBack()
    {
        FakeShipmentRuntime runtime = new(inventoryCount: 4, inventoryDurability: 82, orderDurability: 17) { ForcedRemovedQuantity = 2 };
        ShipmentCommitResult result = ShipmentCommitter.Commit(runtime, quantity: 3);

        AssertEx.Equal(ShipmentCommitState.RejectedSafe, result.State);
        AssertEx.Equal(4, runtime.InventoryCount);
        AssertEx.Equal(2, runtime.RestoredQuantity);
        AssertEx.Equal(17, runtime.OrderDurability);
        AssertEx.Equal(0, runtime.TransitionCalls);
    }

    private static void RemoveExceptionIsFatal()
    {
        FakeShipmentRuntime runtime = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 17) { ThrowDuringRemove = true };
        ShipmentCommitResult result = ShipmentCommitter.Commit(runtime, quantity: 1);

        AssertEx.Equal(ShipmentCommitState.Fatal, result.State);
        AssertEx.Equal(0, runtime.RestoreCalls);
    }

    private static void SnapshotFailureIsSafe()
    {
        FakeShipmentRuntime runtime = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 17) { ThrowReadingInventoryDurability = true };
        ShipmentCommitResult result = ShipmentCommitter.Commit(runtime, quantity: 1);

        AssertEx.Equal(ShipmentCommitState.RejectedSafe, result.State);
        AssertEx.Equal(3, runtime.InventoryCount);
        AssertEx.Equal(0, runtime.RemoveCalls);
    }

    private static void DurabilityWriteFailureRollsBack()
    {
        FakeShipmentRuntime runtime = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 17) { ThrowWritingNewDurability = true };
        ShipmentCommitResult result = ShipmentCommitter.Commit(runtime, quantity: 1);

        AssertEx.Equal(ShipmentCommitState.RejectedSafe, result.State);
        AssertEx.Equal(3, runtime.InventoryCount);
        AssertEx.Equal(17, runtime.OrderDurability);
        AssertEx.Equal(1, runtime.RestoreCalls);
    }

    private static void StatusReadFailureIsFatal()
    {
        FakeShipmentRuntime runtime = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 17) { ThrowReadingStatus = true };
        ShipmentCommitResult result = ShipmentCommitter.Commit(runtime, quantity: 1);

        AssertEx.Equal(ShipmentCommitState.Fatal, result.State);
        AssertEx.Equal(2, runtime.InventoryCount);
        AssertEx.Equal(0, runtime.RestoreCalls);
    }

    private static void RollbackFailureIsFatal()
    {
        FakeShipmentRuntime runtime = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 17)
        {
            ThrowDuringTransition = true,
            ThrowDuringRestore = true,
        };
        ShipmentCommitResult result = ShipmentCommitter.Commit(runtime, quantity: 1);

        AssertEx.Equal(ShipmentCommitState.Fatal, result.State);
        AssertEx.Equal(2, runtime.InventoryCount);
    }

    private static void InvalidQuantityIsRejected()
    {
        FakeShipmentRuntime runtime = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 17);

        ShipmentCommitResult result = ShipmentCommitter.Commit(runtime, quantity: 0);

        AssertEx.Equal(ShipmentCommitState.RejectedSafe, result.State);
        AssertEx.Equal(0, runtime.RemoveCalls);
        AssertEx.Equal(3, runtime.InventoryCount);
    }

    private static void ZeroInventoryRemovalIsRejected()
    {
        FakeShipmentRuntime runtime = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 17)
        {
            ForcedRemovedQuantity = 0,
        };

        ShipmentCommitResult result = ShipmentCommitter.Commit(runtime, quantity: 1);

        AssertEx.Equal(ShipmentCommitState.RejectedSafe, result.State);
        AssertEx.Equal(0, runtime.RestoreCalls);
        AssertEx.Equal(3, runtime.InventoryCount);
    }

    private static void ImpossibleInventoryRemovalCountsAreFatal()
    {
        FakeShipmentRuntime negative = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 17)
        {
            ForcedRemovedQuantity = -1,
        };
        FakeShipmentRuntime excessive = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 17)
        {
            ForcedRemovedQuantity = 2,
        };

        ShipmentCommitResult negativeResult = ShipmentCommitter.Commit(negative, quantity: 1);
        ShipmentCommitResult excessiveResult = ShipmentCommitter.Commit(excessive, quantity: 1);

        AssertEx.Equal(ShipmentCommitState.Fatal, negativeResult.State);
        AssertEx.Equal(ShipmentCommitState.Fatal, excessiveResult.State);
        AssertEx.Equal(0, negative.RestoreCalls);
        AssertEx.Equal(0, excessive.RestoreCalls);
    }

    private static void TransitionWithoutCommitRollsBack()
    {
        FakeShipmentRuntime runtime = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 17)
        {
            TransitionLeavesWaiting = true,
        };

        ShipmentCommitResult result = ShipmentCommitter.Commit(runtime, quantity: 1);

        AssertEx.Equal(ShipmentCommitState.RejectedSafe, result.State);
        AssertEx.Equal(3, runtime.InventoryCount);
        AssertEx.Equal(17, runtime.OrderDurability);
        AssertEx.Equal(1, runtime.RestoreCalls);
    }

    private static void OrderDurabilitySnapshotFailureIsSafe()
    {
        FakeShipmentRuntime runtime = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 17)
        {
            ThrowReadingOrderDurability = true,
        };

        ShipmentCommitResult result = ShipmentCommitter.Commit(runtime, quantity: 1);

        AssertEx.Equal(ShipmentCommitState.RejectedSafe, result.State);
        AssertEx.Equal(0, runtime.RemoveCalls);
        AssertEx.Equal(3, runtime.InventoryCount);
    }

    private static void DurabilityRollbackFailureIsFatal()
    {
        FakeShipmentRuntime runtime = new(inventoryCount: 3, inventoryDurability: 82, orderDurability: 17)
        {
            ThrowDuringTransition = true,
            ThrowRestoringDurability = true,
        };

        ShipmentCommitResult result = ShipmentCommitter.Commit(runtime, quantity: 1);

        AssertEx.Equal(ShipmentCommitState.Fatal, result.State);
        AssertEx.Equal(3, runtime.InventoryCount);
        AssertEx.Equal(1, runtime.RestoreCalls);
    }

    private sealed class FakeShipmentRuntime : IShipmentCommitRuntime
    {
        private int _orderDurability;
        private bool _isInDelivery;

        internal FakeShipmentRuntime(int inventoryCount, int inventoryDurability, int orderDurability)
        {
            InventoryCount = inventoryCount;
            InventoryDurabilityValue = inventoryDurability;
            _orderDurability = orderDurability;
        }

        public int OrderId => 5212;
        public int ItemId => 10;
        public int InventoryDurability
        {
            get
            {
                if (ThrowReadingInventoryDurability) throw new InvalidOperationException("simulated inventory durability read failure");
                return InventoryDurabilityValue;
            }
        }

        public int OrderDurability
        {
            get
            {
                if (ThrowReadingOrderDurability) throw new InvalidOperationException("simulated order durability read failure");
                return _orderDurability;
            }
            set
            {
                if (ThrowWritingNewDurability && value == InventoryDurabilityValue) throw new InvalidOperationException("simulated order durability write failure");
                if (ThrowRestoringDurability && value != InventoryDurabilityValue) throw new InvalidOperationException("simulated order durability rollback failure");
                _orderDurability = value;
            }
        }

        public bool IsInDelivery
        {
            get
            {
                if (ThrowReadingStatus) throw new InvalidOperationException("simulated status read failure");
                return _isInDelivery;
            }
        }

        internal int InventoryDurabilityValue { get; }
        internal int InventoryCount { get; private set; }
        internal int TransitionCalls { get; private set; }
        internal int RestoreCalls { get; private set; }
        internal int RestoredQuantity { get; private set; }
        internal int RemoveCalls { get; private set; }
        internal bool ThrowDuringTransition { get; init; }
        internal bool CommitBeforeThrow { get; init; }
        internal bool ThrowDuringRemove { get; init; }
        internal bool ThrowDuringRestore { get; init; }
        internal bool ThrowReadingInventoryDurability { get; init; }
        internal bool ThrowReadingOrderDurability { get; init; }
        internal bool ThrowWritingNewDurability { get; init; }
        internal bool ThrowRestoringDurability { get; init; }
        internal bool ThrowReadingStatus { get; init; }
        internal bool TransitionLeavesWaiting { get; init; }
        internal int? ForcedRemovedQuantity { get; init; }

        public int RemoveInventory(int quantity)
        {
            RemoveCalls++;
            if (ThrowDuringRemove) throw new InvalidOperationException("simulated remove failure");
            int removed = ForcedRemovedQuantity ?? quantity;
            InventoryCount -= removed;
            return removed;
        }

        public void RestoreInventory(int quantity)
        {
            RestoreCalls++;
            if (ThrowDuringRestore) throw new InvalidOperationException("simulated restore failure");
            RestoredQuantity += quantity;
            InventoryCount += quantity;
        }

        public void TransitionToInDelivery()
        {
            TransitionCalls++;
            if (CommitBeforeThrow) _isInDelivery = true;
            if (ThrowDuringTransition) throw new InvalidOperationException("simulated native transition failure");
            if (TransitionLeavesWaiting) return;
            _isInDelivery = true;
        }
    }
}
