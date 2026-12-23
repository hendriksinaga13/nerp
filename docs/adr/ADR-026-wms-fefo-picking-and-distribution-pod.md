# ADR-026: Warehouse Management (WMS) FEFO/FIFO Picking & Distribution Fleet/POD

- **Date**: 2026-12-22
- **Status**: Accepted (Owner approved Phase 8 design)
- **Owner**: Product Owner

## Locked Decisions
1. **Two Bounded Modules**:
   - `NERP.Modules.Warehouse` (PostgreSQL schema `wms`, fail-closed RLS): Zones/Bins, Bin Stock, Putaway, FEFO/FIFO Picking, Packing, and Cycle Count.
   - `NERP.Modules.Distribution` (PostgreSQL schema `distribution`, fail-closed RLS): Fleet/Vehicles, Routes, Dispatch Manifests, and Proof of Delivery (POD).
   - Both modules remain strictly decoupled from each other and from all other domain modules.
2. **FEFO / FIFO Picking & Bin Verification**:
   - Creating a Pick Task automatically allocates bins in strict **FEFO** order (`expiry_date ASC NULLS LAST`) followed by **FIFO** (`received_at_utc ASC`).
   - Confirming Putaway or Picking requires matching `scannedBinCode` (`409 WMS_BIN_SCAN_MISMATCH` on mismatch).
3. **Fleet Capacity & Chain-of-Custody POD**:
   - Dispatch Manifests validate cumulative shipment weight (kg) and volume (m3) against the assigned vehicle's capacity (`409 DIST_VEHICLE_OVERLOAD`).
   - POD records `Delivered`, `PartialRejected`, or `Failed` with recipient name, UTC timestamp, and mandatory reason for any rejected/failed quantity, emitting `distribution.pod.recorded` outbox events.
