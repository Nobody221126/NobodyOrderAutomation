using System;
using System.Collections.Generic;

namespace NobodyOrderAutomation;

internal interface IShipmentCommitRuntime
{
    int OrderId { get; }
    int ItemId { get; }
    int InventoryDurability { get; }
    int OrderDurability { get; set; }
    bool IsInDelivery { get; }

    int RemoveInventory(int quantity);
    void RestoreInventory(int quantity);
    void TransitionToInDelivery();
}

internal enum ShipmentCommitState
{
    Committed,
    RejectedSafe,
    Fatal,
}

internal readonly struct ShipmentCommitResult
{
    private ShipmentCommitResult(ShipmentCommitState state, string message)
    {
        State = state;
        Message = message;
    }

    internal ShipmentCommitState State { get; }
    internal string Message { get; }

    internal static ShipmentCommitResult Committed(string message = "") =>
        new(ShipmentCommitState.Committed, message);

    internal static ShipmentCommitResult RejectedSafe(string message) =>
        new(ShipmentCommitState.RejectedSafe, message);

    internal static ShipmentCommitResult Fatal(string message) =>
        new(ShipmentCommitState.Fatal, message);
}

internal static class ShipmentCommitter
{
    internal static ShipmentCommitResult Commit(
        IShipmentCommitRuntime runtime,
        int quantity)
    {
        if (quantity <= 0)
        {
            return ShipmentCommitResult.RejectedSafe(
                $"invalid shipment quantity {quantity}");
        }

        int originalOrderDurability;
        int inventoryDurability;
        try
        {
            originalOrderDurability = runtime.OrderDurability;
            inventoryDurability = runtime.InventoryDurability;
        }
        catch (Exception exception)
        {
            return ShipmentCommitResult.RejectedSafe(
                $"shipment snapshot failed before inventory mutation: " +
                $"{exception.GetType().Name}: {exception.Message}");
        }

        int removed;
        try
        {
            removed = runtime.RemoveInventory(quantity);
        }
        catch (Exception exception)
        {
            return ShipmentCommitResult.Fatal(
                $"native RemoveItem raised {exception.GetType().Name}: {exception.Message}; " +
                "inventory mutation is unknown");
        }

        if (removed < 0 || removed > quantity)
        {
            return ShipmentCommitResult.Fatal(
                $"native RemoveItem returned impossible quantity {removed}, expected 0..{quantity}; " +
                "inventory mutation is unknown");
        }

        if (removed != quantity)
        {
            if (removed == 0)
            {
                return ShipmentCommitResult.RejectedSafe(
                    $"native RemoveItem returned 0, expected {quantity}; no inventory was removed");
            }

            return TryRestoreInventory(runtime, removed, out string restoreError)
                ? ShipmentCommitResult.RejectedSafe(
                    $"native RemoveItem returned {removed}, expected {quantity}; restored removed inventory")
                : ShipmentCommitResult.Fatal(
                    $"native RemoveItem returned {removed}, expected {quantity}; {restoreError}");
        }

        try
        {
            runtime.OrderDurability = inventoryDurability;
        }
        catch (Exception exception)
        {
            return RollBackKnownUncommitted(
                runtime,
                removed,
                originalOrderDurability,
                $"copying inventory durability failed: {exception.GetType().Name}: {exception.Message}");
        }

        Exception? transitionException = null;
        try
        {
            runtime.TransitionToInDelivery();
        }
        catch (Exception exception)
        {
            transitionException = exception;
        }

        bool committed;
        try
        {
            committed = runtime.IsInDelivery;
        }
        catch (Exception exception)
        {
            string transitionContext = transitionException == null
                ? "transition returned"
                : $"transition raised {transitionException.GetType().Name}: {transitionException.Message}";
            return ShipmentCommitResult.Fatal(
                $"{transitionContext}, then status read raised {exception.GetType().Name}: " +
                $"{exception.Message}; commit state is unknown and was not rolled back");
        }

        if (committed)
        {
            return transitionException == null
                ? ShipmentCommitResult.Committed()
                : ShipmentCommitResult.Committed(
                    $"native transition committed before raising " +
                    $"{transitionException.GetType().Name}: {transitionException.Message}");
        }

        string failure = transitionException == null
            ? "native transition returned without entering InDelivery"
            : $"native transition raised {transitionException.GetType().Name}: {transitionException.Message}";
        return RollBackKnownUncommitted(
            runtime,
            removed,
            originalOrderDurability,
            failure);
    }

    private static ShipmentCommitResult RollBackKnownUncommitted(
        IShipmentCommitRuntime runtime,
        int removedQuantity,
        int originalOrderDurability,
        string failure)
    {
        List<string> rollbackFailures = new();
        try
        {
            runtime.OrderDurability = originalOrderDurability;
        }
        catch (Exception exception)
        {
            rollbackFailures.Add(
                $"durability rollback raised {exception.GetType().Name}: {exception.Message}");
        }

        if (!TryRestoreInventory(runtime, removedQuantity, out string inventoryRestoreError))
        {
            rollbackFailures.Add(inventoryRestoreError);
        }

        return rollbackFailures.Count == 0
            ? ShipmentCommitResult.RejectedSafe($"{failure}; rollback completed")
            : ShipmentCommitResult.Fatal(
                $"{failure}; rollback incomplete: {string.Join("; ", rollbackFailures)}");
    }

    private static bool TryRestoreInventory(
        IShipmentCommitRuntime runtime,
        int quantity,
        out string error)
    {
        if (quantity <= 0)
        {
            error = quantity == 0
                ? string.Empty
                : $"invalid rollback quantity {quantity}";
            return quantity == 0;
        }

        try
        {
            runtime.RestoreInventory(quantity);
            error = string.Empty;
            return true;
        }
        catch (Exception exception)
        {
            error = $"inventory rollback raised {exception.GetType().Name}: {exception.Message}";
            return false;
        }
    }
}
