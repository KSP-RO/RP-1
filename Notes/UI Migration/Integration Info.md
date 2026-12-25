# Integration Info window

Feature checklist for porting the Integration Info window of the editor. Taken from the IMGUI code in
`Source/RP0/UI/KCT/GUI_Editor.cs` (view), with the logic in `Source/RP0/SpaceCenter/EditorIntegration.cs`
(`EditorIntegration`, `EditorBuildReport`, `EditorEditReport`).

## Where it shows

- Editor (VAB and SPH), title "Integration Info", 275 wide. Shown with `GUIStates.ShowEditorGUI`, toggled with the KCT
  toolbar button; visibility and position are saved (`GUIPosition`, `SpaceCenterManagement.ShowWindows[1]`).
- Hovering the window locks editor input ("KCTEditorMouseLock").
- Two modes: a new vessel (build mode), or an edit of a vessel in an integration list
  (`SpaceCenterManagement.EditorShipEditingMode`).
- The leader effect on the rollout rate is read once per opening of the window (`EditorIntegration.RolloutRateLeader`,
  reset by `ResetRolloutRateLeader` while the window is closed).

In the new UI icons in the title bar open the Vessel and Space Center Management windows, a row shows the avionics (both
modes), and the launch complex controls are a section that can be folded.

## Integration rate row (both modes)

- [x] "Integration at [text field] BP/s:" with buttons "C" (tooltip "Display integration rate for current engineers")
      and "M" (tooltip "Display integration rate for max engineers", `EditorIntegration.GetRateWithMaxEngineers`).
- [x] The field starts at the rate with the current engineers and resets to it when engineers, the LC or the vessel's
      first figures change (`KCT_GUI.BuildRateForDisplay = null` from the model).
- [x] A field that isn't a number shows "Invalid Integration Rate" instead of the times.

## Build mode

Model: `EditorBuildReport`, `Update` each frame, then `UpdateRate` with the parsed field.

- [x] With the debug toolbar open: "BP Cost: N" and "EC: N".
- [x] "Leader Effect on Integration Rate: X%" when the leader multiplier isn't 1 (`HasLeaderEffect`).
- [x] "Integration Time: <date delta> at <efficiency>%", "infinity" for a rate of 0 or less.
- [x] "Rollout Time: <date delta> at <efficiency after integration>%" when the vessel has rollout BP, tooltip "Uses the
      predicted efficiency after integration is complete."
- [x] "Engineer Cap: N" in the SPH, or for a non-human-rated vessel at a human-rated pad LC (`ShowEngineerCap`).
- [x] "Net Salary: √N" with a positive rate, tooltip "The extra salary paid above the idle rate for these engineers".
- [x] "Launch Cost: √rollout + √reconditioning" when the vessel has a rollout cost, tooltip "Launch costs consist of
      rollout + pad reconditioning".
- [x] "Unlock Cost: √N", "Tooling Cost: √N", and "Unlock Credit: √N" when either is shown.
- [x] "Needs: <tech>" with one more line per tech (`RequiredTechTitles`).
- [x] Yellow warnings (`LCCheck`): "Warning: wrong LC type, switch to hangar|a rocket LC", or "Warning: cannot integrate
      at Hangar|this LC:" with the failed checks (`FailedChecks`; more than 5 show 4 and "... and N more errors") and
      "Modify Hangar" or "Modify LC or select another LC".
- [x] "Airlaunch Capability" in the hangar editor with parts, when carriers are configured
      (`ShowAirlaunchCapability`): toggles the Airlaunch Capability window (see `Airlaunch.md`).
- [x] "Simulate": opens the simulation configuration, locks the editor, shows the excess EC tip.
- [x] "Integrate" unless "Override Launch Button" is set (`EditorIntegration.Integrate`).
- [x] "Show/Hide Management": toggles Space Center Management, not while New/Modify LC is open.

## Launch complex controls (build mode)

Model: `EditorIntegration.GetLCState`, `CanCycleLCs`.

- [x] Right LC type (`RightType`): "<<" and ">>" in the VAB with more than one rocket LC, not while Modify LC is open
      (`LCSpaceCenter.SwitchToPrevLaunchComplex` / `SwitchToNextLaunchComplex`, then the rate field resets). Between
      them "<LC name> (<mass>)", tooltip "Size limit: …\nHuman-Rated: Yes|No".
- [x] `CanSwitchToLC`: "Switch to LC" (tooltip about the Hangar being selected).
- [x] `NoLC`: "No LC Available" (tooltip "Build a new one."); `NoLCSomeConstructing`: "No LC Available Now".
- [x] `CanSwitchToHangar`: "Switch to Hangar" (`EditorIntegration.SwitchToHangar`); `HangarUnavailable`:
      "Hangar Unavailable" (tooltip "The Hangar is currently being modified.").
- [x] "New LC" for a VAB ship (tooltip about the 10% margin): `EditorIntegration.UpdateVesselForLC`, then the New LC
      window filled from the vessel, or the localized "build a vessel first" popup for an empty editor.
- [x] "Modify" with the right LC type, yellow when `LaunchComplex.CanModifyButton` is false (tooltip adds "Currently in
      use! …"): same flow, opens Modify LC.

## Edit mode

Model: `EditorEditReport`.

- [x] "Original: X%" (never below 0) and "Edited: X%" (`KCTUtilities.GetShipEditProgress`).
- [x] "Remaining: <time>" with tooltip saying whether it assumes the head of the list or the current place
      (`IsInIntegrationList`). NaN time for a rate of 0 or less.
- [x] "Rollout Time: <time> at <efficiency>%" when the vessel has rollout BP.
- [x] "Engineer Cap: N" in the SPH or for a non-human-rated vessel at a human-rated LC, else an empty line.
- [x] "Save Edits" (`KCTUtilities.TrySaveShipEdits`) and "Cancel Edits" (`EditorIntegration.CancelEdits`, then back to
      the Space Center).
- [x] "Simulate": opens the simulation configuration with the edited vessel (`EditorIntegration.SetLaunchedVesselFromEdit`).
- [x] "Fill Tanks" when the tanks aren't full (`EditorIntegration.FillTanks`).

## Not in the IMGUI version, to consider in the port

- Localization: almost every text is hardcoded English.
- Build mode and edit mode format times differently (date delta vs. duration) and show "infinity" vs. NaN.
- In edit mode, "M" uses the active LC, while the times use the edited vessel's LC.
- Build mode's wrong-LC check uses `EditorDriver.editorFacility`; "New LC" uses `EditorLogic.fetch.ship.shipFacility`.
- The window width keeps getting reset to 275 by a workaround.
