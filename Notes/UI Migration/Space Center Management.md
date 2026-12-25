# Space Center Management window

Feature checklist for porting the Space Center Management window (the KCT build list) and the windows it opens:
Launch Complexes (LC management), vessel Options and Select Site (launch site chooser). Taken from the IMGUI code in
`Source/RP0/UI/KCT/GUI_BuildList.cs` (views), with the logic in `Source/RP0/SpaceCenter/NextProjectInfo.cs`,
`ProjectListReports.cs`, `ResearchQueue.cs`, `WarehouseVesselStatus.cs`, `VesselOptionsStatus.cs` and the classes
named below.

## The KodeKit window

One window with the layout of prototype 6 (`SpaceCenterView`, a page class per tab in `Source/RP0/UI/Kode/`):

- Title bar: Compact/Expand and Settings (Space Center only); the date and funds are in KSP's own UI. Under it the
  next project, "+1 day" (`KCTWarpController.WarpBy`) and "Warp to next".
- Compact (`KCTSettings.CompactSpaceCenter`, saved in `KCT_Config.txt`): each tab shows only its left column, close
  to the width of the IMGUI window. The right column's properties, hiring and work rate are only in the full window.
- Launch complexes (`LaunchComplexesPage`): the former Launch Complexes window, with New LC, Staff and Plans under the
  list, and the recover button in flight.
- Constructions (`ConstructionsPage`, career): the list on the left, the selected one's progress, time left, work
  rate, costs and cancel on the right.
- Research (`ResearchPage`, games with science): the queue on the left, drag to reorder (`ResearchQueue.MoveTo` stops
  a tech at its parents and children), the selected tech and the researchers on the right.
- All projects (`AllProjectsPage`): the former Combined list and the storage of every LC. Not in the prototype.

## Windows and the toolbar button in the new UI

The new UI has one toolbar button, the one with the RP-1 logo (`UIHolder`). Right-click opens the settings. The KCT button
(`SpaceCenterManagement.UpdateToolbarControl`) is there only while the legacy UI is on.

With both UIs on, both buttons open and close the main window of the scene, since the two UIs share its open state. The RP-1
button then also opens the RP-1 window of the legacy UI (`TopWindow`). With only the legacy UI on, each button opens its own
windows as before.

| Scene | The button opens | Title bar icons for other windows |
|---|---|---|
| Space Center, Tracking Station, Flight | Space Center Management | Crew, Budget, Settings (Space Center only) |
| Editor | Integration Info | Vessel, Space Center Management, which has Crew and Budget |
| Flight, in a simulation | Simulation | |

- Detail windows (`DetailView`, open state `GUIStates.OpenDetails`), made of the tabs of the old RP-1 window:
  - Vessel (`VesselView`, editor only): Tooling, Cost Breakdown.
  - Crew (`CrewView`): Astronauts, Training.
  - Budget (`BudgetView`).
- The toolbar button hides the main window with the detail windows, and its next press shows the same ones again
  (`KCT_GUI.ClickToggle`). Closing only the main window leaves the detail windows open. A scene change closes them.
- The Avionics tab became a row in Integration Info. Settings and Career Log are in the Settings window.
- Saves with Space Center Management turned off (sandbox by default) have no main window. There the button opens Vessel
  in the editor, with an Avionics tab, and Crew in the other scenes. The detail windows then have the icons of each
  other.
- The icons (`WindowIcons`, `WindowLinks`) are green while their window is open. A right-click on a title bar lists them by
  name.

## Where it shows

- Window "Space Center Management", opened from the KCT toolbar button. Scenes: Space Center, Editor, Flight,
  Tracking Station. The editor has its own window position (`EditorBuildListWindowPosition`), both positions are saved
  (`GUIPosition`).
- Width 500, height follows the content. Draggable, clamped to the screen.
- The Launch Complexes, Options and Select Site windows open from it; see below.

## Header: next project

Model: `NextProjectInfo` (`Update`, then `UpdateAlarm`).

- [x] "Next:", then the name and location of the project that finishes next (`KCTUtilities.GetNextThingToFinish`) and
      its time left. "No Active Projects" when there is none.
- [x] Name and location by project type:

| Project | Name | Location |
|---|---|---|
| Vessel integration | ship name | LC name, "Vessel" without LC |
| Reconditioning | "Reconditioning" | pad name |
| Rollout / Rollback | "<ship> Rollout at <pad>" / "<ship> Rollback at <pad>" | empty |
| Recovery | "<ship> Recovery" | LC name |
| Airlaunch mount / unmount | "<ship> Mounting" / "<ship> Unmounting", "Airlaunch Operations" without vessel | LC name |
| Research | tech name | "Tech" |
| Construction | name | "KSC" |
| Training | "Training" | course name |
| Astronaut R&R, fund/staff target | name | empty |

- [x] Not in the editor: "Warp to Complete" while not warping (`KCTWarpController.Create(null)`), tooltip with the
      fund gain/loss until then (`SpaceCenterManagement.GetBudgetDelta`), no tooltip beyond 5 years. While warping,
      "Stop Warp" (`KCTWarpController.StopAnyWarp`).
- [x] KAC alarm: with "Auto alarms" on, keeps one alarm "RP-1: <name>" at the finish time of the next project: creates,
      moves or deletes it when the next project, its name or its time changes (`NextProjectInfo.UpdateAlarm`). Crew
      projects get a Crew alarm, research a ScienceLab alarm, the rest a Raw alarm.

## Header: buttons

- [x] Toggle buttons Integration, Construction (career only), Research (games with science), Combined. One list at a
      time; pressing the selected one closes it.
- [x] "Staff": opens the Staff window. Yellow, tooltip "Some engineers are idle!" when
      `LCSpaceCenter.HasIdleEngineers`; else green, "Applicants can be hired for free!" when there are applicants;
      else "Hire/fire/reassign staff".
- [x] "Plans": shows or hides the Plans window.
- [x] Settings icon, Space Center only: opens the settings and closes this window and Options.

## Integration list

Scrolling list, 450 high.

- [x] Flight only, at the top: "Recover Active Vessel To Warehouse" when the active vessel can be recovered into
      storage (`KCTUtilities.CanRecoverActiveVesselToStorage`, VAB first, then SPH). Calls
      `KCTUtilities.RecoverActiveVesselToStorage`; on failure an "Error!" popup that suggests reloading or the stock
      recovery.
- [x] One section per operational LC of the active site, separated by a line. "No vessels integrating or in storage.
      Go to the VAB or SPH to start building." when no LC has anything.
- [x] LC header: rocket or hangar icon, "<LC name> (<mass range>)" in bold, "<assigned>/<max> eng" (tooltip "Engineers
      assigned / max"), "Rush" toggle (`LaunchComplex.SetRushing`), tooltip with the rush rate and salary multipliers,
      plus "LC will not gain efficiency" for pad LCs.
- [x] Pad LCs: repairs, then reconditionings (below), then integration, then storage.
- [x] Bottom row: "New LC" (tooltip "Design and build a new Launch Complex"; in the editor it recalculates the editor
      vessel first, `SpaceCenterManagement.EditorRecalculation`), and "Manage LCs" when the site has more than one LC
      (tooltip "View, reorder, and manage all Launch Complexes"), which opens or closes the Launch Complexes window.

### Repairs (pad LCs)

- [x] Per repair: "Warp To" (not in the editor, only with progress; gain/loss tooltip), "X" that asks "Cancel Repair"
      / "Are you sure you want to cancel this repair?" (`LaunchComplex.CancelVesselRepair`), icon, "Repair: <ship>",
      percent done, time left.

### Reconditioning (pad LCs)

- [x] Per reconditioning: "Warp To" (not in the editor, only with progress; gain/loss tooltip), icon,
      "Reconditioning: <pad>", percent done, time left.

### Vessels integrating

Model: `IntegrationListReport`.

- [x] Per vessel with valid parts: in the editor "X" (scrap, below); elsewhere "*" that opens or closes the Options
      window for this vessel.
- [ ] "^" except on the first, "v" except on the last (`LaunchComplex.MoveUpInBuildList` / `MoveDownInBuildList`).
      With the modifier key: to the top / bottom.
- [x] Icon, ship name, percent done, time left. Vessels not integrating yet show an estimate that starts after the
      vessels before them (and the LC's blocking operations), with the LC efficiency gained on the way.
- [x] Scrap: "Scrap Vessel" / "Are you sure you want to scrap this vessel? You will regain <refund>."
      (`KCTUtilities.GetScrapRefund`), Yes scraps (`KCTUtilities.ScrapVessel`).

### Storage

Model: `WarehouseVesselStatus`, a new one per row per refresh. Also shown at the bottom of the Combined list.

- [x] Per stored vessel with valid parts: "*" (Options) when `HasOptions` and not in the editor; else a gap.
- [x] Icon of the running operation (`IconProject`), ship name in the status colour.
- [x] LC being built or modified: name in red, "(site reconstructing)", nothing else.
- [ ] Status (`State`):

| State | Text | Colour |
|---|---|---|
| InStorage | In Storage | default |
| RollingOut | Rolling Out to <pad> | yellow |
| AtPad | At <pad> | green |
| RollingBack | Rolling Back from <pad> | yellow |
| Recovering | Recovering | red |
| AirlaunchPrep | name of the operation | yellow |
| AirlaunchReady | Ready | green |

- [x] Recovering: time left of the recovery, nothing else.
- [x] Pad LC, nothing running, not in the editor, `ShowsRollout`: rollout cost after modifiers when it has a cost
      (`RolloutCost`), and a "Rollout" button that shows the rollout time while hovered (`RolloutPreview`). Green;
      yellow when no pad is free or the vessel fails the LC checks (`MeetsFacilityRequirements`). Pressing it
      (`StartRollout`):
      - one free pad: rolls out;
      - several free pads: "Roll Out" / "Select a launch pad to roll out to:", one button per pad and "Cancel"
        (`RolloutToPad`);
      - a vessel still waits on the pad in flight: "Cannot Roll out!" / "<vessel> is already waiting on the launch
        pad.";
      - LC checks failed: "Cannot Launch!" listing the failed checks;
      - pads reconditioning: "You must finish reconditioning at least one pad before you can roll out to it!";
      - pads busy: "All pads are in use by other vessels".
- [x] Rolling out, not in the editor: button with the time left; pressing it turns the rollout into a rollback.
- [x] Rolling back, not in the editor: the time left; a button that turns it back into a rollout when
      `CanReverseRollback`, else a label.
- [x] At pad, not in the Tracking Station: with the modifier key "Roll Back"; otherwise, not in the editor, a launch
      button by `GetPadLaunchState`: "Launch" (green), "No Pad" / "Repairs Required" (red), "Reconditioning" (yellow).
      Launch flow:
      1. `PrepareRocketLaunch`: makes the vessel's pad active; LC checks failed: "Cannot Launch!" popup;
         reconditioning: screen message "Cannot launch while launch pad is being reconditioned. It will be finished in
         <time>".
      2. The no-active-contract warning (`GameplayTips.ShowNoActiveContractWarning`), if it applies.
      3. `LaunchFromPad`: launches; or, for a crewable vessel, closes this window and opens crew assignment; or, when
         vessels are at the launch site, opens the Clear Launch window.
- [x] Hangar: "Prep for airlaunch" (125 wide) when a carrier tech is researched and the vessel has no LC operation
      (`CanPrepareAirlaunch`). Shown in the editor too. Pressing it opens the Prep for Airlaunch window (see
      `Airlaunch.md`).
      - A purchased carrier can lift the vessel (`CheapestCarrier`): the cost and, while hovered, the time of the prep
        on the cheapest such carrier (`AirlaunchPrepPreview`, `AirlaunchPrepCost`).
      - None can: no cost. The button is enabled only when a carrier that can is for sale (`CanBuyFittingCarrier`),
        tooltip "No purchased carrier can lift this vessel."; otherwise disabled, tooltip "No current carrier aircraft
        can lift this vessel. Needs <carrier hint>." (`NeededCarrier`) or "No carrier aircraft can lift this vessel.".
- [x] Hangar, airlaunch prep running: button with the time left, "Unmount" once mounted; pressing it reverses it.
- [x] Hangar, not in the editor or Tracking Station, nothing running (`CanLaunchFromRunway`): "Launch", or "Airlaunch"
      when mounted. Flow:
      1. `CheckRunwayLaunch`: LC checks failed: "Cannot Launch!" popup naming the Hangar; runway destroyed: screen
         message "You must repair the runway prior to launch!".
      2. The no-active-contract warning.
      3. `LaunchFromRunway`: launches; or opens the Airlaunch window; or crew assignment; or the Clear Launch window
         for the Runway (and the Airlaunch window behind it when mounted).

## Construction list

Model: `ConstructionListReport`, `ConstructionProject`. Career only.

- [x] Columns Name, Progress, Completes / Time Left (by the "use dates" setting). Scrolling list, 350 high.
      "No constructions under way at this space center." when empty.
- [x] Per construction: "X" that asks "Cancel Construction?", naming what was spent so far and the share of the total
      (`ConstructionProject.CancelIfUnderWay`); icon; name and percent with a tooltip (remaining cost; LC size and pad
      tonnage/human-rating, `KCTUtilities.GetConstructionTooltip`); time left, never-ending without progress.
- [x] "Warp" (gain/loss tooltip), not in the editor, disabled without progress. It is always drawn so the sliders below
      keep their control IDs.
- [x] Second row: "Work rate" in percent (tooltip "Daily cost multiplier"), slider 0-150% in 5% steps
      (`ConstructionProject.SetWorkRate`), remaining cost.
- [x] Totals: "Cost/day" and "Remaining cost of all constructions".

## Research list

Model: `ResearchQueueReport`, `ResearchQueue`. Games with science only.

- [x] Columns Name, Progress, Completes / Time Left. Scrolling list, 350 high. "No tech nodes are being researched!
      Begin research by unlocking tech in the R&D building." when empty.
- [x] Per tech: "X" that asks "Cancel Node?", warns that dependent techs are cancelled too and lists training
      courses for the tech (`ResearchQueue.Cancel`).
- [ ] "^" / "v" when `ShowMoveUp` / `ShowMoveDown`, disabled when the tech's parent is right above or its child right
      below (`ResearchQueue.MoveUp` / `MoveDown`; with the modifier key as far as the parents/children allow).
- [x] Icon, name, percent, rate dot (below), then time left, "Waiting for PreReq", or for queued techs an estimate
      after the techs before them.
- [x] "Warp" for techs being researched, not in the editor.
- [x] Bottom: "Work rate" in percent and a slider 0-100% in 5% steps for the whole queue
      (`ResearchQueue.SetWorkRate`).
- [x] Rate dot "•", tooltip "<band>\nResearch rate: <mult>x" (`ResearchQueue.GetRateBand`): below 0.5 red
      "Speculative R&D", below 0.85 orange "Bleeding edge R&D", above 1.15 green "Catching up with competition", else
      yellow "State-of-the art R&D".

## Combined list

Model: `CombinedProjectList`.

- [x] All projects of all sites sorted by estimated finish: integration, LC operations, repairs, constructions,
      research, training, fund and staff targets, astronauts on R&R. Completed ones are skipped. Scrolling list.
- [x] "X" on staff and fund targets clears them.
- [x] Name by type: "<LC>: Reconditioning <pad>", "<LC>: Rollout <ship> to <pad>", "<operation>: <ship>" for
      airlaunch, "<LC>: <operation> <ship>", "<LC>: <ship>" for vessels; constructions with the cost tooltip; training
      with the list of students as tooltip.
- [x] Percent, rate dot for techs, then by `TimeState`: time left, "Waiting for PreReq", "(site reconstructing)",
      "(part not purchased)", or the estimate.
- [x] Below: "Storage" with all stored vessels of the active site (Storage rows above), "No vessels in storage!" when
      none.

## Options window (vessel)

Model: `VesselOptionsStatus`. Opens left of the Space Center Management window, from the "*" of a vessel.

- [x] "Select LaunchSite": planes without LC operation (`CanSelectLaunchSite`). Opens Select Site; "No Launch Sites"
      popup when the editor has no sites ("Try visiting an editor first.").
- [x] "Scrap" (`CanScrap`): the scrap popup above.
- [x] "Edit" (`CanEdit`): saves and opens the vessel in its editor for editing (`KCTUtilities.StartVesselEdit`).
- [x] "Rename": opens the rename window.
- [x] "Duplicate" (`KCTUtilities.DuplicateVessel`), "Add to Plans".
- [x] "Rollback" when the vessel has a rollout (`Rollout`).
- [x] "Warp To" while integrating with progress (`CanWarpTo`), gain/loss tooltip.
- [x] "Move to Top" while integrating (`CanMoveToTop`, `LaunchComplex.MoveToTopOfBuildList`). Does something only
      while the Integration list is selected.
- [x] "Close".

## Launch Complexes window

Opens from "Manage LCs".

- [x] One row per LC of the active site: "▲" / "▼" (`LCSpaceCenter.CanMoveLaunchComplexUp` / `Down`,
      `SwapLaunchComplexes`; the hangar stays first), "<name> (<mass range>)" greyed when not operational, tooltip
      size limit and human-rated.
- [x] "Rename": makes it the active LC and opens the rename window.
- [x] Pad LCs, not in the editor: "Dismantle", red with tooltip "Currently in use! ..." when `LaunchComplex.CanDismantle`
      is false (then a "Can't Dismantle" popup); otherwise opens the Dismantle window. "New Pad" opens the New Pad window
      with the name "LaunchPad <n>".
- [x] Pad LCs: one row per pad, indented: "<pad> (<launch site>)" when it has a custom site
      (`LCLaunchPad.HasCustomLaunchSite`); "Rename"; "Location" (opens Select Site for the pad, or a "No Launch Sites"
      popup); "Dismantle" when `LaunchComplex.CanDismantlePad`.
- [x] "Close".

## Select Site window

- [x] One button per launch site (`KCTUtilities.GetLaunchSites`), scrolling, centered.
- [x] For a vessel: sets `VesselProject.launchSite`. For a pad: sets `LCLaunchPad.launchSiteName` and goes back to the
      Launch Complexes window.

## Not in the IMGUI version, to consider in the port

- Localization: every text is hardcoded English, except the LC operation names.
- The KAC alarm only follows the next project while this window is drawn. It belongs in a timer or event of its own.
- Every list and every stored vessel's status is rebuilt on every IMGUI event, including a rollout preview and LC
  checks per stored vessel. Refresh on list changes and a slow timer instead.
- The Integration list's "No vessels integrating!" texts never show: the section is only drawn for LCs with vessels.
- The rollout button's red colour and the "You must repair the launchpad" popup can't happen: the button only shows
  when a pad is better than non-operational.
- `LaunchComplex.GetReconditioning` looks for the name "LaunchPad Reconditioning", but the localized name is
  "Reconditioning", so it never finds one: the "Reconditioning" launch button and the reconditioning launch check never
  happen.
- "No Pad" and "Repairs Required" are only colours: pressing them still tries to launch ("No Pad" throws).
- The modifier key shows "Roll Back" for a vessel at a pad even in the editor.
- The runway launch checks and clears the Runway even when the plane has another launch site.
- "Move to Top" does nothing outside the Integration list. The research "X" refreshes the research rates before the
  player confirms.
- In flight, both recover buttons show when the vessel has no build facility recorded.
