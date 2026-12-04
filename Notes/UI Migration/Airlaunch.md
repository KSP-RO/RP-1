# Airlaunch windows

Feature checklist for porting the Airlaunch, Prep for Airlaunch and Airlaunch Capability windows. Taken from the IMGUI
code in `Source/RP0/UI/KCT/GUI_Airlaunch.cs` (view), with the logic in
`Source/RP0/SpaceCenter/AirlaunchCarrierSelection.cs`, `AirlaunchParams.cs` and `AirlaunchTechLevel.cs`.

Carriers are the `KCTAIRLAUNCHTECHS/AIRLAUNCHTECHLEVEL` configs (`Database.AirlaunchCarriers`). A carrier needs its tech researched and its
part upgrade bought for real launches (`IsUnlocked`); simulations also take carriers whose tech is researched or under
research (`IsAvailable`).

## Shared parts

### Carrier lists

- [ ] Lists show the available carriers in config order, without those superseded by another available carrier
      (`AirlaunchCarriers.GetListed`).
- [ ] "Show superseded carriers" toggle, only when it changes the list (`AirlaunchCarriers.HasSuperseded`). It sets
      `AirlaunchCarriers.IncludeSuperseded`, kept for the KSP session and shared by all three windows and the build
      list price. The IMGUI version applies it on the next Layout event and shrinks the windows.

### Carrier grid

Model: `AirlaunchCarrierGrid`, one for the prep window and one for simulations. Used to pick a carrier for a vessel.

- [ ] On open the grid selects the preferred carrier if it can lift the vessel, otherwise the first that can, and sets
      speed and altitude to its maximums (`Select`). The fields show them with no decimals (`SelectionVersion` tells
      when to refill them).
- [ ] Every frame the carriers are sorted into fitting, too large and too heavy (`Refresh`). When the selected one is
      no longer listed or no longer fits (after a purchase or the superseded toggle) the first fitting one is selected
      and the fields refilled.
- [ ] No fitting carrier: "None of your carrier aircraft can lift this vessel." in yellow, no inputs or table.
- [ ] Speed and altitude fields (`SetRelease`, null for a field that isn't a number). Their labels show the range the
      fitting carriers allow: the speed range only counts carriers that can reach the entered altitude and vice versa
      (`MinSpeed`/`MaxSpeed`, `MinAltitude`/`MaxAltitude`). Without any: "none at this altitude" / "none at this speed".
      - Prep window: bold "Filter carriers" and "(the exact release speed and altitude are set at launch)", then
        "Speed (<range>):" and "Altitude (<range>):" on one row, fields 70 wide.
      - Simulation: "Release speed (<range>):" and "Release altitude (<range>):" rows.
      - "Enter a numeric speed and altitude" in orange when a field isn't a number (`ReleaseValid`).
- [ ] Table, columns Carrier (180), Max mass (70), Speed (110), Altitude (110); the prep window adds Prep cost (70) and
      Prep time (90).
      - Carrier cell: toggle drawn as a button, pressed for the selected one (`Pick`). Title plus `SimAvailabilityTag`
        (" (not purchased)", " (researching)"). Disabled when the entered values are outside its envelope
        (`IsInRange`), tooltip "Entered speed or altitude is outside this carrier's range"; a selected carrier stays
        selected while typing.
      - "<mass> t", "<min> - <max> m/s", "<min> - <max> km".
      - Prep cost "√N" and colon-formatted time of mounting the vessel on that carrier (`AirlaunchPrepSetup.GetPrepEstimate`).
- [ ] Below: "Vessel too large for: <titles>" and "Vessel too heavy for: <titles>" when any (`TooLarge`, `TooHeavy`).

## Airlaunch Capability window (editor)

Model: `AirlaunchCapabilityReport`, updated every frame.

- [ ] Opened and closed by "Airlaunch Capability" in the editor's integration info (see `Integration Info.md`).
      Closes itself outside the hangar editor or without an editor vessel (`GetVessel`). Shown in the editor only.
- [ ] Title "Airlaunch Capability", 500 wide, draggable, kept fully on screen.
- [ ] Superseded toggle for real launches.
- [ ] "Vessel: <mass> t, <x> x <y> x <z> m".
- [ ] No listed carrier: "No carrier aircraft unlocked yet."
- [ ] Otherwise bold "Can launch on:", then the table of fitting carriers without prep columns; with none, in yellow
      "None. Needs <hint>" (`NeededCarrier`, `UnlockHint` like "NB-52B (purchase in R&D)") or "None. No carrier
      aircraft can lift this vessel.".
- [ ] Bold "Can't launch on:" with one row per other carrier: title and reason, "mass N t > M t max" or
      "size x x y x z m > ... m max" (`NotFitting`).
- [ ] "Close".

## Prep for Airlaunch window

Model: `AirlaunchPrepSetup`.

- [ ] Opened by "Prep for airlaunch" in Space Center Management (`Open`). The grid starts on the cheapest purchased
      carrier that can lift the vessel, the one the build list priced (`AirlaunchCarriers.GetCheapestFitting`).
- [ ] Title "Prep for Airlaunch", at least 400 wide and growing to fit, draggable, kept fully on screen. Locks the KSC
      facilities while shown.
- [ ] "<ship> (<mass> t)" and the superseded toggle on one row.
- [ ] Carrier grid with prep columns, for real launches (`GetCarriers`).
- [ ] Bold "Purchase carrier:" with one row per researched, not bought carrier that can lift the vessel
      (`Purchases`, priced on open and after each purchase): title, limits, and a button 220 wide (`Buy`):
      - "Buy √N + unlock credit", "Buy √N", "Buy (N unlock credit)" or "Unlock (free)" from `PostCreditCost` and
        `Credit`;
      - tooltip "Spending N unlock credit\n(Base cost √M)" or "Base cost √M", with "Not enough funds\n" in front when
        it can't be afforded; disabled then (`CanAfford`).
- [ ] "Prep on <carrier>", or "Select a carrier" without one; enabled when the entered values are within the selected
      carrier's envelope (`Grid.SelectedInRange`). It mounts the vessel with the entered speed and altitude
      (`StartPrep`), unless the vessel got prepped, scrapped or moved meanwhile, and closes the window.
- [ ] "Cancel": closes the window.

## Airlaunch window

Model: `AirlaunchLaunchSetup`, the parameters in `AirlaunchParams`.

### Where it shows

- [ ] Space Center: launching a mounted vessel from Space Center Management, when the runway is clear. With a vessel on
      the runway it shows after "Launch site not clear!" is answered with recover.
- [ ] Flight, during a simulation: the toolbar button shows it with the Simulation window when a carrier tech is
      researched or under research.
- [ ] Title "Airlaunch", 500 wide in simulations and 380 for real launches, draggable (not with the right or middle
      mouse button), kept fully on screen.
- [ ] Locks the KSC facilities while shown.

### Parameters

- [ ] Every frame `Refresh` looks up the vessel's completed mount. Without one (unmounted or scrapped meanwhile) the
      window closes as with "Cancel".
- [ ] New parameters are made when there are none yet, or when the launch switched between simulation and real, to
      another vessel or to another carrier. They start as a copy of the last launch's:
      - real launch: carrier, speed and altitude chosen at prep time;
      - simulation: the grid gets the mass and size the vessel had when the simulation started
        (`SimulationParams.VesselMass`, `VesselSize`) and starts on the last used carrier if it can lift the vessel;
      - with no distance yet, the carrier's maximum distance.
      Defaults: KSC azimuth 90°, launch azimuth 270°.
- [ ] The copy lives for the KSP session. "Cancel" drops it, as does a real launch.

### Rows

- [ ] Simulation: superseded toggle and the carrier grid for simulations (`GetSimCarriers`). The selected carrier and
      the grid's speed and altitude are the launch's (`ApplySimCarrier`).
- [ ] Real launch: "Carrier aircraft: <title>" or "none".
- [ ] "Distance from Space Center:" km (`KscDistance`, stored in m), "Azimuth from Space Center:" ° (`KscAzimuth`),
      "Launch azimuth:" ° (`LaunchAzimuth`).
- [ ] Real launch: "Release speed (<min> - <max> m/s):" and "Release altitude (<min> - <max> m):" from the carrier, or
      without the range when there is no carrier.
- [ ] Fields 70 wide, unit labels 30.
- [ ] Error line in orange, checked every frame, empty when all is fine:
      - "Parsing error" when a field isn't a number;
      - otherwise the text of `AirlaunchParams.Validate`: "No carrier aircraft selected", "Invalid KSC azimuth",
        "Invalid Launch azimuth" (azimuths in [0, 360)), "Altitude needs to be between MIN and MAX m", "Velocity needs
        to be between MIN and MAX m/s", "Distance from Space Center needs to be between 0 and MAX km".

### Buttons

- [ ] "Launch" (`AirlaunchLaunchSetup.PrepareLaunch`):
      - Invalid: the error line shows why;
      - SimAirlaunchStarted: the airlaunch of the active vessel starts at once, without the countdown; all KCT windows
        hide;
      - ReadyForLaunch: the parameters become the next launch's, then the vessel launches (`VesselProject.Launch`), or
        for a crewable vessel the "Select Crew" roster opens with the crew assigned.
      - An exception shows its message on the error line.
- [ ] "Max", real launches only: distance, altitude and velocity to the carrier's maximums (`AirlaunchParams.ResetToMax`).
      Azimuths stay.
- [ ] "Cancel": closes the window and opens Space Center Management, also in flight.

## Not in the IMGUI version, to consider in the port

- Localization: every text is hardcoded English, and `Validate` and `CanLaunchVessel` return English text, so the port
  needs result enums for them.
- A field of the Airlaunch window that fails to parse leaves the fields before it updated and the rest at their last
  valid values. "Launch" then validates and uses those values, so an airlaunch can start with numbers other than the
  ones shown.
- Numbers are parsed with the current culture.
- The minimum distance from the Space Center is fixed at 0.
- The prep columns build a mount project per carrier every frame.
- The simulation grid uses the vessel's mass and size from the start of the simulation, not the current ones.
