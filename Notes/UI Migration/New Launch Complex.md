# New Launch Complex window

Feature checklist for porting the New LC / Modify LC window and its Resources window. Taken from the IMGUI code in
`Source/RP0/UI/KCT/GUI_NewLC.cs` (view), with the logic in `Source/RP0/SpaceCenter/LaunchComplex/LCDesign.cs`.

## Where it shows and how it opens

- One window in two modes: New (`GUIStates.ShowNewLC`) and Modify (`GUIStates.ShowModifyLC`). Width 300.
- New, from the Space Center Management (Build List) window: "New LC" button, tooltip "Design and build a new Launch
  Complex". Keeps the stats of the last design, only the name is reset to "Launch Complex N".
- New, from the editor (VAB only): "New LC" button. Needs a vessel in the editor, otherwise the "build a vessel first"
  dialog. Fills the design from the vessel (`LCDesign.SetFromVessel` without an LC).
- Modify, from the editor: "Modify" button of the active LC (yellow when `LaunchComplex.CanModifyButton` is false, with
  a tooltip on in-use limits). Needs a vessel. Starts from the LC's stats widened to fit the vessel
  (`LCDesign.AddVesselSupport` with the LC).
- In the Build Plans window, with the New LC window open, clicking a plan widens the design to also fit that vessel
  (`LCDesign.AddVesselSupport` without an LC). Plans too light for the tonnage the design needs are ignored.
- Hides the Build List while open; on close the Build List comes back unless the window was opened in the editor with
  the Build List hidden.

## Model

`LCDesign`: `Data` holds the stats (`LCData`) the fields edit. Each frame the view parses the fields into `Data`, then
calls `Update(existingLC, limitsParsed)`, which:

- forces a new LC to the pad type; for the hangar keeps its tonnage and forces human-rated;
- sets `massOrig` (the LC's for a modify, the new tonnage for a new LC), which drives the upgrade limits;
- works out `MinTonnage`, `TotalCost`, `OldTotalCost`, `BuildTime`, `BuildCost`, `BuildCostPerDay`,
  `AdditionalPadCost`, `HasUpkeep`, `DailyUpkeep`.

`MaxEngineers`, `AdditionalPadBuildCost`, `GetEfficiencyPreview()` and the limit flags are worked out when read.

## Header

Modify:

- [x] LC name.
- [x] Current tonnage limits ("min-maxt" or "unlimited"), size limits ("LxWxHm"), Human Rated Yes/No.
- [x] Max Engineers of the LC.
- [x] Yearly Upkeep, tooltip "Daily: √N" (`LCDesign.GetDailyUpkeep`). Pads still being built don't count.

New:

- [x] Name text field, max 40 characters (`_MaxNameChars`).

Then the label "New Limits" (modify) or "Launch Complex Limits:" (new).

## Limits

Text fields strip `,`, `.` and `-` as typed. Character limits: tonnage 6, sizes 4 (`LCDesign.MaxTonnageChars`,
`MaxSizeChars`). They keep costs, and with them construction times, small enough for the date formatting.

- [x] Maximum tonnage field. Not for the hangar.
- [x] Minimum tonnage (`MinTonnage`), yellow in the editor when the vessel is lighter
      (`IsEditorVesselBelowMinTonnage`). Not for the hangar.
- [x] "Upgrade Limit for max tng" (`LCData.MaxPossibleMass`) and "Downgrade Limit for max tng" (`MinPossibleMass`).
      On a modify each turns yellow when the tonnage is past it (`IsAboveUpgradeLimit`, `IsBelowDowngradeLimit`).
      Not for the hangar.
- [x] Length, Width, Height fields with "m".
- [x] Parsing: the tonnage is parsed as it is typed; the sizes are parsed from the previous frame's text. A failed
      parse sets that stat to 0 and skips the ones after it. Costs are 0 until all four parse.
- [x] "Show/Hide Resources" toggles the Resources window.
- [x] "Human-Rated" toggle, for a new LC or a pad LC. The hangar is always human-rated.

## Costs

Shown only when `TotalCost` is above 0.

- [x] Max Engineers of the design (`MaxEngineers`).
- [x] "Build Cost:" or "Modify Cost:" with tooltip "Daily: √N" (`BuildCost`, `BuildCostPerDay`).
- [x] "Extra Pad Cost:", tooltip "Cost to build additional pads past the first once LC is constructed"
      (`AdditionalPadBuildCost`). For a new LC or a pad LC.
- [x] "Est. construction time:", tooltip "At 100% work rate" (`BuildTime`).
- [x] "Est. Yearly Upkeep:", tooltip "Daily: √N", when there is any upkeep (`HasUpkeep`, `DailyUpkeep`).

Rules in `Update`, for reference: a pad size change costs at least 1000; shrinking costs half; additional pads raise
the pad part of a modify by `AdditionalPadCostMult` each; renovating the building scales with the size change and is
capped at the new building cost; resources cost by `LCData.ResModifyCost`.

## Efficiency

Not for the hangar. `GetEfficiencyPreview()`:

- [x] "Closest Existing LC:" name of the first LC sharing the closest efficiency, or "None".
- [x] "Commonality:" closeness in percent.
- [x] At 100% commonality: "Uses shared efficiency:" with that efficiency, tooltip "Increases in efficiency will be
      fully shared between these two LCs." Otherwise "Starting Efficiency:", tooltip "Based on current efficiency of
      the closest LC, if any, and the current tech level. Will be recalculated when this LC becomes operational."

## Buttons

- [x] Toggle "Assign free engineers on complete" / "Reassign free engineers on complete" with its tooltip, default on
      (`AssignEngineersOnComplete`).
- [x] "Build" / "Modify". Checks first (`Validate`), each failure a screen message:
      - NoSize: "Please enter a valid size";
      - InvalidTonnage: "Please enter a valid tonnage limit";
      - AboveUpgradeLimit / BelowDowngradeLimit (modify): "Cannot upgrade tonnage above the limit of Nt" /
        "Cannot downgrade tonnage below the limit of Nt";
      - LCBusy (modify): "Please wait for any rollout, rollback, or recovery to complete";
      - NoName (new): "Enter a name for the new launch complex";
      - NameTaken (new): "Another launch complex with the same name already exists" (same site, case ignored).
      The hangar only needs a size.
- [x] In the editor, if the vessel wouldn't fit (`IsIncompatibleWithEditorVessel`): confirm dialog "Are You Sure?"
      with Yes / No.
- [x] Then `Commit(existingLC, out unsupportedVessels)`:
      - VesselsUnsupported (modify): dialog "Can't Modify" listing the vessels in the build list and storage that
        the new stats don't support. The window stays open.
      - Built / Modified (not career): done at once. Window closes.
      - ConstructionStarted (career, new): LC added, not operational, construction queued. Window closes.
      - RenovationStarted (career, modify): engineers unassigned, an auto hire for the LC is cleared, the active LC
        switches to the previous one, the LC goes offline, its pads under construction get the new pad cost. Window
        closes and dialog "Renovation Begun" says the engineers were unassigned and whether they come back.
- [x] "Clean" (modify, not the hangar): sets the stats to fit only the editor vessel (`SetFromVessel` with the LC).
- [x] "Existing" (modify): resets the stats to the LC's (`SetFrom`).
- [x] "Cancel": closes.

## Resources window

Shown next to the left of the LC window, same top and height, 250 wide, while `GUIStates.ShowLCResources`.

- [x] Scrolling list (215 wide) with columns Resource and Amount.
- [x] One row per resource the LC type can support (`LCDesign.ResourceNames`, rebuilt by `RefreshResourceNames` when
      the type changes; only on Layout in IMGUI).
- [x] Amount field, 90 wide, max 7 characters (`MaxResourceChars`), strips `,`, `.` and `-`. An empty or non-numeric
      field, or 0, removes the resource; otherwise it is rounded up (`SetResourceAmount`).
- [x] "Clear Resources" sets every field to 0. Not in the editor.
- [x] When the design is filled from an LC or vessel, the fields show its amounts rounded up, others "0". A vessel
      adds resources above a share of its mass, with 10% margin and at least 250.

## Not in the IMGUI version, to consider in the port

- Localization: every text is hardcoded English.
- Opening "New LC" from Space Center Management keeps the last design's stats; only the name resets.
- When a modify has no cost, the LC's pads still under construction get the full pad cost instead of the additional
  pad cost.
- The size fields are parsed before they are drawn, so the costs lag one frame behind typing.
- The fields can't take decimals; `.` and `,` are stripped.
- The Resources window has no close button; only the "Show/Hide Resources" button closes it.
