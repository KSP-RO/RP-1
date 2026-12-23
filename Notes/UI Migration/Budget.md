# Budget window

Feature checklist for porting the Budget tab of the RP-1 window and its detail views. Taken from the IMGUI code in
`Source/RP0/UI/MaintenanceGUI.cs` (views) and `Source/RP0/Maintenance/BudgetReports.cs` (figures).

## Where it shows

- Tab "Budget" of the RP-1 window (`TopWindow`), opened from the RP-1 app launcher button.
- Career games only. Scenes: Space Center, Editor, Flight.
- Five detail views, opened by the ⓘ buttons on the Budget tab: Facilities, Integration, Construction, Programs,
  Astronaut costs. They have no tab button of their own and no back button; the player goes back with the Budget tab.

In the new UI it is a window of its own (`BudgetView`), also in the Tracking Station.

## Shared by every view

- [x] Period selector Day / Month / Year, in each view's header ("Budget (per [Day|Month|Year])").
- [x] The period is saved per game (`MaintenanceHandler.guiSelectedPeriod`) and shared by all six views.
- [x] Period lengths: 1, 30 and 365.25 days (`MaintenancePeriod.Days()`).
- [x] Number format: one decimal for Day, none for Month and Year.
- [x] Costs show as `(1,234)`, income as `+1,234`, zero as `0`.
- [x] Totals are bold.
- [x] Values follow the game live: upkeep changes when facilities, staff or crew change; subsidy, rollouts,
      constructions, programs and unlock credit also move with time.

## Budget (summary)

Model: `BudgetSummary`.

| Row | ⓘ opens | Notes |
|---|---|---|
| Facilities | Facilities | Buildings and launch complexes |
| Integration Teams | Integration | |
| Research Teams | | |
| Astronauts | Astronaut costs | Base, in flight and training |
| Avg. Subsidy | | Plain number, no sign or brackets: it only offsets costs |
| Net (after subsidy) | | Bold. Never positive |
| Rollout/Airlaunch Prep | | |
| Constructions | Construction | |
| Program Budget | Programs | |
| Balance | | Bold. Program budget + net + constructions + rollouts |
| Unlock Credit | | Credit gained from research over the period |

- [x] "Warp to Fund Target" button, Space Center only, tooltip "Warps to the fund target you specify in the resulting
      dialog".

### Warp to Fund Target flow

All steps are stock PopupDialogs. While any of them is open, the RP-1 window is hidden and KSC clicks are locked.

1. [x] Refused while automatic staff hiring runs (`SpaceCenterManagement.CanSetFundTarget`): message and "Understood".
2. [x] Input dialog: shows current funds and funds + unlock credit, a text field for the target (remembered while the
       scene lives), toggle "Include Unlock Credit", buttons "Estimate Time" and "Cancel".
3. [x] "Estimate Time" (`FundTargetProject.Plan`):
       - text isn't a number: "Failed to parse funds!";
       - target already reached: "Already at this funding!";
       - no time found within 2 years: error naming the limit;
       - otherwise asks "Warp? Estimated to take X and finish on DATE" with:
         - "Yes, Warp": warps now (`SpaceCenterManagement.WarpToFundTarget`);
         - "Add Warp Target": sets the target without warping, it then shows in the Space Center Management list
           (`SpaceCenterManagement.SetFundTarget`);
         - "Cancel".
4. [x] "Cancel" in step 3, and closing the "already reached" or "no time found" messages, also clear the current fund
       target. Decide during the port whether that is wanted.

## Facilities

Model: `FacilityUpkeepReport`.

- [x] Per site, in Space Center Management order: localized site name (bold), then one row per launch complex with
      its upkeep, then the site total.
- [x] A launch complex being built shows " (constructing)", one being modified " (modifying)".
- [x] A launch complex that isn't operational and has no upkeep is left out.
- [x] Then one row per other building with upkeep: Administration, Astronaut Complex, Mission Control,
      Tracking Station. Locked buildings are left out.
- [x] Grand total.

## Integration

Model: `IntegrationSalaryReport`.

- [x] One row per site that has integration engineers: localized site name and salary cost.
- [x] Total.

## Construction

Model: `ConstructionCostReport`.

- [x] Per site with constructions under way: site name and its cost over the period.
- [x] Under it, one row per construction with its cost over the period.
- [ ] Tooltip per construction: remaining cost; for a launch complex also its size limit, and for a pad its tonnage
      and whether it is human-rated (`KCTUtilities.GetConstructionTooltip`). The IMGUI version shows the text with the
      KCT tooltip id in front of it ("LC-2 0¶Dimensions: …"), because this window's tooltip code doesn't strip it. The
      port shows the text only.
- [x] Total.

## Programs

Model: `ProgramFundingReport`.

- [x] Per active program: title (bold), nominal deadline date, funding over the period.
- [x] Total.

## Astronaut costs

Model: `AstronautUpkeepReport`.

- [x] Corps size ("Corps: N astronauts").
- [x] Scrolling list (360 × 280) with columns Name, Retires NET, Upkeep. Only crew that are alive, not missing and have
      a retirement time.
- [x] "Retires NET" shows "(n/a)" when retirement is turned off in the difficulty settings.
- [x] Below the list: base cost, operational (in flight) cost, training cost and total.

## Not in the IMGUI version, to consider in the port

- Localization: every text is hardcoded English.
- The detail views could become sections of the Budget view, or a master/detail layout, instead of hidden tabs.
- The upkeep only changes on `MaintenanceHandler.OnRP0MaintenanceChanged` or the hourly update, so the reports could be
  refreshed on that event and a slow timer rather than every frame.
