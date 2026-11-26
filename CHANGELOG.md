# Changelog

## 1.1.0 - 2026-12-02

- Made repeated **Ship All** clicks idempotent against the game's native order status, including orders already handled by warehouse staff.
- Preserved successful shipments when a later order fails and stopped safely when native mutation state is uncertain.
- Restored exact inventory quantity and order durability after known-safe shipment failures.
- Rebound the native Warehouse order list after processing so shipped rows disappear immediately and insufficient-stock orders remain visible.
- Recreated the **Ship All** button reliably after Warehouse close/reopen cycles and delayed UI initialization.
- Added clear button feedback for shipped, no-stock, retry-failed, empty-list, and stopped outcomes.
- Added batch diagnostics for confirmed item quantity and confirmed order value.
- Expanded the regression suite to 49 cases covering duplicate protection, employee-interleaved orders, partial failures, rollback, UI refresh, retry behavior, and malformed runtime results.
- Validated large queues, repeated clicks, Warehouse reopen, and time-skip/staff interaction in game with BepInEx `6.0.0-be.791`.

## 1.0.0 - 2026-11-24

- Added a native **Ship All** button to the Warehouse screen.
- Added one-click processing for all fulfillable orders, including off-screen orders.
- Preserved insufficient-stock orders for later fulfillment.
- Removed packing animation and packing-time advancement from batch shipping.
- Added immediate order-list and inventory refresh.
- Used native delivery status transitions so online-shop revenue is recorded correctly.
- Added duplicate protection, transactional inventory rollback, and malformed-order handling.
- Published the source code for inspection under the Nobody Order Automation Source-Available License 1.0.
- Added third-party notices and a reproducible source-build workflow that does not redistribute game or BepInEx files.

