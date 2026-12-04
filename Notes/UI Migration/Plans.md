# Plans window

Feature checklist for porting the Plans window. Taken from the IMGUI code in `Source/RP0/UI/KCT/GUI_BuildPlans.cs`
(view), with the logic in `Source/RP0/SpaceCenter/VesselPlans.cs`.

## Where it shows

- Title "Plans", 300 wide, top right. Toggled with the "Plans" button of Space Center Management. Scenes: Space Center
  and Editor.
- Hidden while KSC clicks are locked by another KCT window.
- Two modes: normal, and LC mode while New LC or Modify LC is open, where a plan adds its support to the LC form.

## Header

- [ ] LC mode: "Add LC Support For:".
- [ ] Editor, normal mode (`VesselPlans.CanAddEditorVessel`):
      - `NoVessel`: inert button "No vessel available";
      - `UntitledName` / `EmptyName`: button "Cannot Add a Plan Without a Valid Name", posting "Vessel must have a name
        other than 'Untitled Space Craft'." or "Vessel must have a name" (4 s, upper center);
      - `Ok`: "Add To Plans" (`VesselPlans.AddEditorVessel`): part checks without funds or facility checks, then the
        plan is saved. A plan of the same name is replaced ("Replacing previous plan for X in the Plans list."), then
        "Added X to plans list.".
- [ ] Normal mode: "Available Vessels".

## List

- [ ] "Name:" header, scrolling list 250 high.
- [ ] "No vessels in plans." when there are none.
- [ ] One row per plan whose parts all still exist (`VesselProject.AllPartsValid`), sorted by name.
- [ ] Red "X" (normal mode only): popup "Delete plan", "Are you sure you want to remove this vessel from the plans?",
      Yes (`VesselPlans.RemoveAt`) / No.
- [ ] Plan button: vessel name, tooltip "Cost: √N" (`VesselPlans.GetCost`).
      - LC mode: fills the LC form from the plan, keeping existing support.
      - Normal mode: `VesselPlans.Integrate` adds a copy to the Hangar (planes) or the first operational rocket LC
        that meets its requirements, with the usual integration checks except the part checks. Otherwise popup
        "No Suitable Launch Complex!", "Acknowledged", with:
        - `HangarNotOperational`: "The Hangar is not operational. Wait for it to finish renovating before integrating
          this vessel.";
        - `NoCompatibleLC`: "No operational launch complex can accommodate this vessel. Modify or build a compatible
          launch complex.";
        - `NoOperationalLC`: "No operational launch complex exists. Build a launch complex (or wait for one to finish
          construction) before integrating this vessel.".
- [ ] "Close".

## Also used elsewhere

- Space Center Management's "Add to plans" option on a vessel calls `KCT_GUI.AddVesselToPlansList` (`VesselPlans.Add`).

## Not in the IMGUI version, to consider in the port

- Localization: every text is hardcoded English.
- "No vessels in plans." doesn't show when every plan has missing parts: the list is just empty.
- The delete confirm removes by list index taken when "X" was clicked.
- A plan always goes to the LCs of the active site.
