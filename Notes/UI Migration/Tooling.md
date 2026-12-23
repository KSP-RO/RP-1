# Tooling window

Feature checklist for porting the Tooling tab of the RP-1 window and its bucket page. Taken from the IMGUI code in
`Source/RP0/UI/ToolingGUI.cs` (view), with the logic in `Source/RP0/Tooling/ToolingBuckets.cs`,
`Source/RP0/Tooling/EditorTooling.cs` and `Source/RP0/Tooling/ToolingPartResizer.cs`.

## Where it shows

- Tab "Tooling" of the RP-1 window. Career games only. Scenes: Space Center, Editor, Flight; the untooled parts list
  only fills in the editor.
- The editor opens the RP-1 window on this tab.
- A bucket page ("Toolings for type X"), opened by a bucket button or by opening a part's PAW. No back button; the
  player goes back with the Tooling tab button.

In the new UI the tab is in the Vessel window (`VesselView`), in the editor only.

## Tooling tab

- [x] "Part tooling is disabled" and nothing else when tooling is off (`ToolingManager.toolingEnabled`), except while the
      fully tooled preview is held.
- [x] "Tooling Types": one button per bucket, three per row, sorted by title (`ToolingBuckets.GetBuckets`, `GetTitle`).
      Buckets group database types: avionics by category letter, tanks by construction (Conventional, Isogrid, Balloon,
      Fuselage, Service Module, Shielded, Cryogenic, Other) with HP / Non-HP variants, other types one bucket each.
- [x] Opening the PAW of a part (exactly one PAW open) switches to that part's bucket (`ToolingBuckets.GetBucketOfPart`).
      Fires once per PAW target, so a bucket the player picked by hand stays until another part's PAW opens. Works on
      the bucket page too.

### Untooled parts (editor)

Model: `UntooledPartsReport`, refreshed every 0.5 s.

- [x] Shown when the vessel has untooled parts, or while the preview is held.
- [x] Scrolling list (572 × 204) with columns: part (title, tooling type, dimensions), Tooling cost, Untooled, Tooled.
      Costs in √, after currency modifiers. A part with several untooled modules has its part cost on one row only.
- [x] "Total vessel cost if all parts are tooled: √N".
- [ ] Hovering a row highlights its part in yellow. Hovering a part in the editor, or opening its PAW, highlights its
      row; hovering a part also scrolls the list to its row.
- [x] Hold button "Press to preview fully tooled integration time & cost", tooltip "Hold the button pressed and watch
      the cost & time values change in the Integration Info window". While held every part counts as tooled
      (`ToolingManager.SetFullyTooledPreview`).
- [x] "Tool All": dialog "Tooling Purchase" with the cost line and the unlock credit spent; button "Purchase All
      Toolings", or "Can't Afford" that does nothing; "Close". Buying: `EditorTooling.ToolAll`.

## Bucket page

- [x] Title "Toolings for type <bucket title>".
- [x] Column headings from the bucket's parameters (`Parameters.GetParametersForToolingType`), e.g. Diameter × Length.
- [x] One row per tooled combination (`ToolingBuckets.GetEntries`, merged over all types of the bucket), values with
      three decimals and unit. Tooltip per value: tooling margin and the low and high tolerance.
- [x] Materials the row is tooled for, e.g. "[Al, Steel]" (`ToolingBuckets.GetMaterialLabels`).
- [x] "Refit" button on rows of two-parameter buckets: resizes the part whose PAW is open to the row's dimensions, and
      switches its material if needed (`ToolingPartResizer.Resize`). Disabled, with the reason as tooltip, when:
      - no PAW or several PAWs are open;
      - the part's tank type is in another bucket (`ToolingBuckets.IsPartInBucket`);
      - the part can't use any material of the row (`ToolingPartResizer.PickRfType`).
      Enabled, the tooltip says "Refit <part> to <material> at d=…m, L=…m".
- [x] Scrolling list (572 × 300).

## Not in the IMGUI version, to consider in the port

- Localization: every text is hardcoded English.
- A back button on the bucket page.
