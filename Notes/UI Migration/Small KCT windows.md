# Clear Launch, KCT Settings and First Run windows

Feature checklist for porting three small KCT windows. Taken from the IMGUI code in
`Source/RP0/UI/KCT/GUI_ClearLaunch.cs`, `GUI_Settings.cs` and `GUI_FirstRun.cs`, with the logic in
`Source/RP0/SpaceCenter/PendingLaunch.cs` and `Source/RP0/Settings/KCTSettingsDraft.cs`.

All three lock KSC clicks while open.

## Clear Launch

Title "Launch site not clear!", centered. Opens from Space Center Management when launching onto a pad or runway that
still has a landed vessel.

- [ ] "Recover Flight and Proceed": recovers every vessel landed at that site (`PendingLaunch.ClearLaunchSite`), then:
      - airlaunch: the Airlaunch window shows next;
      - vessel without crew seats: launches (`VesselProject.Launch`);
      - else: the Crew Select windows (`KCT_GUI.AssignInitialCrew`).
- [ ] "Cancel": drops the vessel to launch (`PendingLaunch.Cancel`), closes Airlaunch, back to Space Center Management.

## KCT Settings

Title "Settings", 420 wide. Space Center only: the gear button of Space Center Management, or right click on the KCT
toolbar button (not while First Run is open). Model: `KCTSettingsDraft`, loaded on opening, nothing changes until Save.

- [ ] Column "Save Settings", yellow "NOTE: Affects this save only", toggle buttons (`SCMSaveSettings`):
      "Mod Enabled", "Build Times", "Tech Unlock Times", "KSC Upgrade Times".
- [ ] Column "General Settings", yellow "NOTE: Affects all saves!" (`KCTSettings`):
      - "Max Timewarp" with "-" / "+" and the rate ("Nx"), limited to the stock warp rates
        (`DecreaseMaxTimeWarp`, `IncreaseMaxTimeWarp`);
      - toggle buttons "Auto Alarms", "Override Launch Button", "Use Message System" (inverse of DisableAllMessages),
        "Show sim watermark", "Debug Logging", "Autoclean KSC Debris", "Use Dates Not +Days", "Edit Keeps Buildorder".
- [ ] "Save" (`KCTSettingsDraft.Apply`): saves both, turns the mod off right away when "Mod Enabled" was cleared, marks
      the KSC building texts for refresh. Then the window closes, Space Center Management opens unless the mod is
      disabled or First Run is open, the KSC lock is dropped when the mod is off, and every rate is recalculated.
- [ ] "Cancel": discards, same window handling, rates recalculated.

## First Run

Title "Space Center Setup", 540 wide. Opens in the Space Center for a new career and while setup isn't done
(`SpaceCenterManagement.FirstRunNotComplete`). Closes for good when SCM is disabled or "Don't show again" was saved.

- [ ] "Follow the steps below to get set up." Numbered steps; done steps disappear and the rest renumber:
      1. Pick a site: "Go to Tracking Station" (saves the game, loads the Tracking Station). Always shown.
      2. "Choose your starting Programs." with explanation, "Go to Administration". Until `StartedProgram`.
      3. "Accept a Contract." with explanation, "Go to Mission Control". Until `AcceptedContract`.
      4. "Build a starting Launch Complex." with explanation, "Go to VAB" (saves, opens the VAB). Until
         `StarterLCBuilding`.
      5. "Assign your N starting Applicants", "Go to Staffing" (opens the Staffing window). Until
         `HiredStarterApplicants`.
- [ ] Administration and Mission Control open as overlays and close this window.
- [ ] Toggle "Don't show again", "Understood" closes; with the toggle it sets
      `SpaceCenterManagement.DontShowFirstRunAgain`.
- [ ] The window shrinks to fit when the number of steps changes.

## Not in the IMGUI version, to consider in the port

- Localization: every text is hardcoded English.
- KCT Settings: Cancel also recalculates every rate, though nothing changed.
- KCT Settings: when the window comes back without being opened through the gear or toolbar (restored window state),
  the save settings are reloaded but the general settings keep the values from the last opening.
- First Run: "Go to Tracking Station" and "Go to VAB" save the game before switching scene; the port must keep that.
