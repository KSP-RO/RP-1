# Crew Select windows

Feature checklist for porting the crew windows shown before a crewed launch. Taken from the IMGUI code in
`Source/RP0/UI/KCT/GUI_CrewSelect.cs` (view), with the logic in `Source/RP0/SpaceCenter/LaunchCrewSelection.cs`.

## Where it shows

- Two windows sharing one centered position: the seat list (`DrawShipRoster`, title "Select Crew") and the crew picker
  (`DrawCrewSelect`, title "Select Crew & Launch"). Only one is open at a time.
- Opens on launching a crewable vessel (`VesselProject.IsCrewable`) from Space Center Management, after the Clear Launch
  window, or after the Airlaunch window. The caller sets `SpaceCenterManagement.LaunchedVessel` and calls
  `KCT_GUI.AssignInitialCrew` (`LaunchCrewSelection.AssignInitialCrew`), which fills every seat it can.
- When no seat could be filled, the untrained crew gameplay tip shows (`GameplayTips.ShowUntrainedTip`) one frame later.
- While either window is open, KSC clicks are locked.
- The model instance lives as long as the game: the seat list keeps its state across scenes until Cancel or Launch.

## Seat list

Model: `LaunchCrewSelection`, refreshed with `Update` each frame. One `CrewedPartRow` per crewable part, in craft order.

- [ ] Toggle " Randomize Filling" (`KCT_GUI.AssignRandomCrew`, saved to `KCTSettings.RandomizeCrew` on Launch and
      Cancel, loaded from it at game start).
- [ ] "Fill All" (`FillAllPods`) and "Clear All" (`RemoveAllCrewFromPods`).
- [ ] Scrolling list, height 25 per row (part rows plus seats) + 10, at most half the screen.
- [ ] Per crewable part: part title cut to 25 characters, "Fill" (`FillPart`) and "Clear" (`ClearPart`).
- [ ] Per seat with crew: "<name>, <trait> <level>", toggles "Chute" (tooltip "Include Parachute") and "EVA" (tooltip
      "Include EVA pack") bound to the seat's `HasChute` / `HasJetpack`, shown only when the part's tech is researched
      (`ChutePartAvailable`, `JetpackPartAvailable`), and "Remove" (`RemoveFromSeat`).
- [ ] Empty seat: "Empty", and "Add" when the part has possible crew (`CrewedPartRow.PossibleCrew`). Add opens the
      crew picker for that seat with `GetCrewForSeat`.
- [ ] Crew who start training after being seated lose their seat (`Update`).
- [ ] Possible crew: available, not inactive, not seated, trained for every crewable part of the vessel
      (`CrewHandler.CanCrewLaunchOnVessel`) and with mission training for this part (`CrewHandler.CheckCrewForPart`).
      Tourists count too.
- [ ] Orange "No trained crew found for this vessel. Check proficiency and mission training status of your
      astronauts." when no seat is taken and no part has possible crew (`HasAssignableCrew`).
- [ ] "Launch" and, when the vessel's tanks aren't full, "Fill Tanks & Launch" (`Launch`). Launch packs the chosen
      chute and EVA pack into each naut's inventory and launches. A seated naut in training stops it:
      popup "Cannot Launch!", "<name> is currently in training and cannot be launched. Please remove them from the crew
      manifest.", "OK".
- [ ] "Cancel" (`Cancel`): drops the vessel and the crew, back to Space Center Management.

## Crew picker

- [ ] Sort row: "Sort:", ▲ key1 ▼, ▲ key2 ▼. Keys Name, Type, Level; starts Name then Level (`CrewSortOrder`). The two
      keys are never the same: stepping key1 onto key2 swaps them, stepping key2 onto key1 skips it. The list is only
      sorted after a sort button is used, before that it is in roster order.
- [ ] Header Name / Courage / Stupidity.
- [ ] One button per naut, 56 high: name padded with spaces to the width of the second line, then
      "<trait> (<level>) <★ per level>". With Community Trait Icons installed: the trait icon, text left aligned.
- [ ] Courage and stupidity as read-only sliders.
- [ ] Clicking a naut seats them (`AssignToSeat`) and goes back to the seat list.
- [ ] "Cancel" goes back to the seat list.

## Not in the IMGUI version, to consider in the port

- Localization: every text is hardcoded English.
- The window titles look swapped: the picker is titled "Select Crew & Launch" but has no launch button.
- "Fill All" with randomize makes a new `System.Random` per seat, so seats filled in the same millisecond get the same
  random index. Per-part "Fill" uses one shared random.
- `AssignInitialCrew` sets `craftID` on the shared part prefabs.
- `GetStringSize` (view) sets `GUI.skin.box.alignment` to MiddleLeft for good.
- Launch packs inventories of the crew checked before a naut in training, then refuses.
- The crew picker never refreshes: crew that become unavailable while it is open can still be picked.
