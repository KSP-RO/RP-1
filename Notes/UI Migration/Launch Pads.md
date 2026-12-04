# Launch pad windows: New Pad, Rename, Dismantle

Feature checklist for porting the New Launch Pad, Rename and Dismantle Pad / Dismantle Launch Complex windows. Taken
from the IMGUI code in `Source/RP0/UI/KCT/GUI_NewPad.cs` and `Source/RP0/UI/KCT/GUI_DismantlePadOrLC.cs` (views), with
the logic in `Source/RP0/SpaceCenter/LaunchComplex/LCActions.cs`.

## Where they show and how they open

All three are small centered windows that replace the Space Center Management (Build List) window while open, and
bring it back on close. They act on the active LC and its active pad; the opening button switches to them first.

- New Launch Pad: "New Pad" button of a pad LC in the LC management list, tooltip "Build an additional launch pad for
  this LC". Not in the editor. The name field starts as "LaunchPad N+1".
- Rename: "Rename" button of an LC or a pad in the LC management list, or of a vessel in the Build List. The field
  starts with the current name.
- Dismantle Pad: "Dismantle" button of an operational pad, tooltip "Permanently dismantle this pad", when the LC has
  more than one operational pad.
- Dismantle Launch Complex: "Dismantle" button of a pad LC in the LC management list, not in the editor. Red, with
  tooltip "Currently in use! No projects can be underway or vessels at pads/airlaunching.", when
  `LaunchComplex.CanDismantle` is false; clicking it then only shows that text in a "Can't Dismantle" dialog.

## New Launch Pad

Model: `LCActions.GetNewPadQuote(lc)` returns a `NewPadQuote`.

- [ ] Name text field, max 40 characters.
- [ ] Maximum tonnage, Minimum tonnage, Size Limits, Human Rated Yes/No of `NewPadQuote.Stats`: the LC's stats, or the
      stats it gets when it is being modified.
- [ ] When the cost is above 0: "Cost:" (`ModifiedCost`, after currency modifiers) and "Est. construction time:"
      (`BuildTime`). The cost is the pad part of the LC's cost times `AdditionalPadCostMult`.
- [ ] "Build": checks the name (`LCActions.ValidateNewPadName`):
      - Empty: screen message "Enter a name for the new launchpad";
      - Taken (another pad of the LC, case ignored): "Another launchpad with the same name already exists".
      Then closes and builds (`LCActions.BuildPad`): in career a pad under construction plus a construction project;
      otherwise an operational pad at once.
- [ ] "Cancel".

## Rename

- [ ] "Name:" text field, max 40 characters.
- [ ] "Save" renames and closes, by what was picked:
      - vessel: `LCActions.RenameVessel`;
      - pad: `LCLaunchPad.Rename`, which also updates what refers to the pad by name;
      - LC: `LaunchComplex.Rename`.
- [ ] No checks: empty and duplicate names are taken.
- [ ] "Cancel".

## Dismantle Pad / Dismantle Launch Complex

One window, two titles.

- [ ] Text "Are you sure you want to dismantle the currently selected launch complex, NAME? This cannot be undone!"
      or "... launch pad, NAME? ...".
- [ ] "Yes": tries to dismantle, then closes either way. Failures are screen messages (5 s, upper center).
- [ ] "No".

LC (`LCActions.DismantleLC`), checked in this order:

| Result | Message |
|---|---|
| IsHangar | Dismantle failed: can't dismantle the Hangar |
| InUse | Dismantle failed: Launch Complex in use |
| VesselWaitingOnPad | Dismantle failed: a vessel is currently waiting on the launch pad. |
| LCUnderConstruction | Dismantle failed: Launch Complex is currently under construction. Cancel construction first. |
| PadUnderConstruction | Dismantle failed: a pad is currently under construction. Cancel construction first. |
| PadNotDismantled | Dismantle failed dismantling pad NAME: REASON |
| Dismantled | (none) |

On success: pads deleted from the last, vessels in storage scrapped (refunded), active LC switched to the previous
one, LC deleted, `SCMEvents.OnLCDismantled` fired.

Pad (`LCActions.DismantlePad`):

- [ ] LastPad (fewer than two operational pads): nothing happens, no message.
- [ ] PadNotDismantled: "Dismantle failed: REASON" (reason from `LCLaunchPad.Delete`: vessel waiting, vessel on pad,
      ongoing rollout, under construction).

## Not in the IMGUI version, to consider in the port

- Localization: every text is hardcoded English.
- Rename doesn't check for empty or duplicate names, unlike New Pad.
- When one pad of an LC fails to dismantle, the pads handled before it are already gone and the LC stays.
- The dismantle window closes even when it failed; the reason is only a screen message.
- New Pad and Rename share one name field (`KCT_GUI._newName`), which filling the New LC window from a vessel also
  sets. Harmless, since both windows set it when opened; the port can give each window its own.
