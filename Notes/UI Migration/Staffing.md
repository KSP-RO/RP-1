# Staffing window

The new UI has no Staffing window. Engineers are hired, fired, assigned and auto hired in the Engineers tile of the Launch
complexes tab of Space Center Management, researchers in the Researchers tile of its Research tab. The steps of 100 and
Max are not in the new UI.

Feature checklist for porting the Staffing (personnel) window. Taken from the IMGUI code in
`Source/RP0/UI/KCT/GUI_Personnel.cs` (view), with the logic in `Source/RP0/SpaceCenter/Staffing.cs`.

## Where it shows and how it opens

- Window "Staffing", 450 wide, draggable. Space Center and editor.
- Opens from the "Staff" button of the Space Center Management (Build List) window, or "Go to Staffing" in the first
  run window. Both select the active LC. The Staff button is yellow when engineers are idle, green when there are free
  applicants.
- "Close" closes it and selects the active LC again.

## Amount step

- [x] The buttons act in steps: 1, Left Shift 10, Left Ctrl 100, the modifier key (`GameSettings.MODIFIER_KEY`) as
      many as possible (`Staffing.MaxStep`). The keys are read by the view each frame.
- [x] Hint line "Hold LeftShift for x10, LeftCtrl for x100, and KEY for Max Possible".
- KodeKit: no modifier keys. A "Step" picker (1 / 10 / 100 / Max, `Staffing.Steps`) in the Engineers and Researchers
  tiles sets the step of the assign, hire and fire buttons. Both tiles share it for the game session.

## Header

- [x] Applicants.
- [x] Total Engineers, with "Salary and Facilities" per year after currency modifiers
      (`Staffing.EngineerSalaryPerYear`). Only when the maintenance handler exists.
- [x] Total Researchers, same (`Staffing.ResearcherSalaryPerYear`).
- [x] Tab buttons "Engineers" and "Researchers"; Researchers only in games with science.

## Hire / fire row (career only)

Model: `HireFireQuote.Get(isResearch, step)`.

- [x] "Hire/Fire Engineers:" or "Hire/Fire Researchers:".
- [x] "Fire N": N is the step, or all that can be fired for the max step (`Fireable`: all researchers, or the
      unassigned engineers of the site). Red and does nothing when N is more than can be fired (`CanFire`).
      Action: `Staffing.Fire`.
- [x] "Hire N: √COST": N is the step, or for the max step all applicants plus as many as the funds pay for, at least
      one. Applicants are free; the rest cost the hire cost after currency modifiers each. Red and does nothing when
      the funds don't cover it (`CanAffordHire`). Action: `Staffing.Hire` (engineers are hired unassigned).
- [x] "Auto hire", tooltip "Schedules staff to be hired over time". See below.

## Engineers tab

- [x] Engineers of the site, Unassigned.
- [x] Hire / fire row.
- [x] LC selector: "<<NAME" and "NAME>>" buttons to the previous/next operational LC when there are several; the
      current LC's name, with " (rushing)" when rushing. If the selected LC goes away or offline, the active LC is
      selected (`Staffing.GetValidLCIndex`).
- [x] "Assigned:" row: "-N" button, the LC's engineers, "+N" button, "Max: N".
      - "+N": the step, limited to the room at the LC and, in career, to the unassigned engineers
        (`Staffing.GetAssignAmount`). Can show 0 or less; then it does nothing (`Staffing.Assign`).
      - "-N": the step, limited to the LC's engineers (`Staffing.GetUnassignAmount`, `Staffing.Unassign`).
- [x] Efficiency: hangar shows the max efficiency with tooltip on hangar efficiency; a pad LC shows its efficiency
      with the range "(min% - max%)" and tooltip on how it grows.
- [x] Rate line, by `IntegrationRatePreview.Update(lc, delta)`:
      - "Vessel Rate: BASE => RATE BP/sec";
      - with a vessel and a leader/strategy effect: "Vessel Rate (with Leaders): BASE => RATE => RATE×MULT BP/sec".
- [x] Current work line, by `WorkKind`:
      - Vessel: "Current Vessel: NAME", "(max of N eng.)" when its engineer cap differs from the LC's, time left;
      - LCProject (first LC project to complete, e.g. rollout or recondition): "Current Project: NAME VESSEL", cap
        note likewise, time left;
      - None: "No current projects at LC".
- [x] Hover preview: while the pointer is on "+N" or "-N", the rate and time left show the values with those engineers
      added or taken off. Hovering Hire/Fire doesn't change the engineer preview.

## Researchers tab

- [x] Researchers count.
- [x] Hire / fire row.
- [x] "Rate:" by `ResearchRatePreview.Update(delta)`: "PER_DAY => WITH_EFFICIENCY sci/day"; when either is 0.1 or
      less, per year instead ("sci/yr"). Days are Kerbin days with Kerbin time.
- [x] Efficiency, tooltip "Researching new Electronics Research nodes and gathering more science will increase this".
- [x] "Current Research: NODE" with time left, or "No current research".
- [x] Hover preview: while the pointer is on Hire or Fire, the rate and time left show the values with those
      researchers added or taken off.

## Auto hire dialog

- [x] Refused while a fund target is set (`Staffing.CanAutoHire`): "This functionality cannot be used while there's
      Warp To Fund Target in progress." with "Understood".
- [x] Otherwise dialog "Auto hire engineers" / "Auto hire researchers":
      - engineers: "LC: NAME" (the selected LC);
      - "Final count (current: N[, max: M])" and a text field (max 7 characters) starting at the current count;
      - "Reserve funds" and a text field (max 12 characters) starting at the current funds;
      - "Add" and "Cancel".
- [x] "Add": commas are removed, then parsed. Errors in one "Error" dialog, each on its own line:
      "Failed to parse staff count!", "Failed to parse reserve funds!", "Staff count must be greater than the existing
      amount!" (`Staffing.IsAutoHireTargetValid`).
- [x] On success `Staffing.StartAutoHire`: replaces any running auto hire. Engineers stop at the LC's maximum. It
      shows in the Space Center Management list and hires whenever funds allow above the reserve.

## Not in the IMGUI version, to consider in the port

- Localization: every text is hardcoded English.
- The assign buttons can read "+0" or "+-N" when the LC is full or above its maximum.
- The step keys are fixed to Left Shift and Left Ctrl.
- The auto hire button for engineers is hidden only when the site has no active LC; it uses the LC selected in the
  window, not the active one.
