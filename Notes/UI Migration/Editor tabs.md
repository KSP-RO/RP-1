# Cost Breakdown and Avionics tabs

Feature checklist for porting the editor-only tabs of the RP-1 window. Taken from the IMGUI code in
`Source/RP0/UI/CostBreakdownGUI.cs` and `Source/RP0/UI/AvionicsGUI.cs`, with the logic in
`Source/RP0/SpaceCenter/VesselCostBreakdown.cs` and `ControlLockerUtils`.

## Cost Breakdown

Editor, career games only. Model: `VesselCostBreakdown`, recomputed one frame after each ship change.

- [ ] "No vessel currently detected." without an editor vessel; "Either there are no parts, or cost analysis is still
      running." while the breakdown is empty.
- [ ] "Total Effective Cost" of the vessel, with a tooltip explaining effective cost.
- [ ] "Effective Cost after Leader effects (conditional only)", tooltip "Unconditional integration speed buffs/debuffs
      are ignored."
- [ ] List (500 × 300) with columns Part Name and Ind. Effective Cost (tooltip: global modifiers are left out unless
      they come from the part). Most expensive first. Identical parts share a row as "N x <name>".
- [ ] Part names add the tooling type and dimensions for tooled parts, and the engine configuration for engines.
- [ ] Cost with two decimals. When the part's tags give a leader modifier other than 1, the percentage goes in front,
      green for a discount and red for a penalty. Tooltip: the cost of one part.
- [ ] Hovering a row highlights all its parts in yellow. Hovering a part in the editor highlights its row and scrolls to
      it.
- [ ] Hold button to preview the fully tooled cost, as on the Tooling tab (`ToolingManager.SetFullyTooledPreview`).

## Avionics

Editor, every game mode. Refreshed every 0.25 s from `ControlLockerUtils.ShouldLock`. Empty without parts.

- [ ] "Supports:" mass the avionics can control, in t with three decimals.
- [ ] "Vessel:" vessel mass.
- [ ] "Insufficient avionics!" in bold, or "Avionics are sufficient".

## Not in the IMGUI version, to consider in the port

- Localization: every text is hardcoded English.
