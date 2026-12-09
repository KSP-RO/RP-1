# Simulation windows

Feature checklist for porting the simulation configuration window, its body chooser and the in-simulation window.
Taken from the IMGUI code in `Source/RP0/UI/KCT/GUI_Simulation.cs` (view), with the logic in
`Source/RP0/SpaceCenter/SimulationSetup.cs` and `Source/RP0/SpaceCenter/SimulationParams.cs`.

## Simulation Configuration

### Where it shows

- [x] Editor only. Opened by the "Simulate" button of the Integration Info window, in build and in edit mode. While
      the space center features or build times are off in the save settings (`KCT_GUI.IsPrimarilyDisabled`), the
      toolbar button toggles this window instead.
- [x] Opening it locks the editor; Cancel unlocks it. In build mode it also shows the excess EC tip
      (`GameplayTips.CheckAndShowExcessECTip`).
- [x] 300 wide, draggable, kept on screen. Starts at the horizontal centre, a quarter from the top.
- [x] The parameters are stored in the save (`SimulationParams`, from `SimulationSetup.GetParams`). The text fields
      aren't: they start blank in each KSP session and keep their text between openings.

### Rows

- [x] "Body: " (hyperbolic mode: "Target body: "), the body name and "Select", which opens the body chooser for the
      target. The body defaults to Home.
- [x] Toggle " Start in orbit" (`SimulationParams.SetStartInOrbit`). A body other than Home forces it on. Turning it
      off resets the body to Home and the mode to Circular.
- [x] Orbit section, shown when the sim starts in orbit (`SimulationParams.UpdateStartInOrbit`: a body other than Home,
      start in orbit, or hyperbolic mode; this also turns start in orbit on):
      - mode selector Circular / Elliptical / Hyperbolic, three columns;
      - Circular: "Orbit Altitude (km): " field, then "Min: Nkm" and "Max: Nkm"
        (`SimulationSetup.GetMinOrbitAltitudeKm`, `GetMaxOrbitAltitudeKm`);
      - Elliptical: "Orbit Periapsis (km): " and "Orbit Apoapsis (km): " fields;
      - Hyperbolic: the KAC button (below), "Origin body: " with the name or "(none)" and "Select", which opens the body
        chooser for the origin; "Transfer time: ", "Insertion ΔV (m/s): " and "Periapsis altitude (km): " fields.
        Tooltips: transfer time explains it orients the approach plane and accepts "180d", "1y 2d 3h" or seconds;
        insertion ΔV comes from a transfer window planner and should match its periapsis.
- [x] Shown when the sim starts in orbit:
      - "Delay (s): " field, 3 characters, default "0";
      - "Inclination (degrees): " and "LAN (degrees): " fields. Hyperbolic mode tooltip "Leave blank to derive from the
        transfer.";
      - Hyperbolic: "Time to periapsis: " field, tooltip on the accepted formats, 0 = at periapsis;
      - otherwise "Mean Anomaly (radians): " and "Argument of Periapsis (degrees): " fields;
      - "Autostage to stage: " field, 3 characters, tooltip "Blank disables autostage. Parts in stages above this
        number will be shed and destroyed at sim start (highlighted red in the editor; retained parts blue)."
- [x] "Time: " (hyperbolic: "Departure: ") field and toggle " From Now" (default on). Tooltip lists the valid
      formats: with From Now "1y 2d 3h 4m 5s" and "31719845", without also "1960-12-31 23:59:59". Hyperbolic mode
      prefixes "Departure date (the sim warps to arrival = departure + transfer time). ".
- [x] "Ground Station (Planning) TechLevel: " with "-", the level and "+" (`SimulationParams.GroundStationTechLevel`,
      `SetGroundStationTechLevel`). Clamped to the RealAntennas levels. Tooltip: used during the simulation, set by the
      Tracking Station level.
- [x] Below it "Ground Station TechLevel: N" with the Tracking Station's level, yellow when the chosen level differs
      (`SimulationParams.IsGroundStationTechLevelFromFacility`).
- [x] Toggle " Enable Part Failures (TestFlight or TestLite)", only with one of them installed
      (`SimulationSetup.CanTogglePartFailures`). Stored inverted in `DisableFailures`.
- [x] Buttons "Simulate" and "Cancel".

### KAC transfer window

Model: `SimTransferWindowLookup`.

- [x] Button "⟳ Load from KAC alarm: <alarm> (in <time to departure>)", hyperbolic mode only, when KAC has a
      transfer-window alarm to the target or to its parent planet (Home excluded), from the origin if one is set.
      A direct match beats a parent match. Time to departure "?" when unknown.
- [x] Tooltip "Fill origin, departure date, transfer time, insertion ΔV and periapsis from the matching Kerbal Alarm
      Clock transfer-window alarm."
- [x] The lookup is cached and runs again when the target or origin changes, on a mode switch, on the button, when a
      KAC alarm changes and when KAC sets up its API again.
- [x] Clicking looks up again, then:
      - sets the origin body (`ApplyOrigin`);
      - Departure field: the departure UT, From Now off;
      - transfer time;
      - insertion ΔV and periapsis; both cleared when the alarm is for the parent planet of a moon target
        (`KacTransferWindow.IsParentMatch`);
      - clears inclination and LAN, so they are derived from the transfer;
      - "Couldn't read departure/transfer time from the KAC alarm; enter those manually." for 8 s when the alarm
        lacks either (`HasTransferTimes`).
      A value the alarm doesn't have leaves its field as it was.

### Autostage preview

- [x] While the window shows the autostage field, the editor vessel is highlighted: red for parts that autostage sheds
      (`SimulationSetup.IsShedByAutostage`), blue for the rest, seen through other parts. Fairings and cargo bays fade
      to 15% opacity.
- [x] Only when the number is valid and not negative (`SimulationSetup.IsAutostageOn`). Redone when the number changes.
- [x] Cleared on Simulate and Cancel.

### Simulate

Model: `SimulationSetup.Start`. The checks run in this order and stop at the first problem:

| Result | Message |
|---|---|
| AlreadyInSimulation | Popup "Simulation error": "Current save already appears to be a simulation. Starting a simulation inside a simulation isn't allowed.", button "Understood" |
| NoVessel | "Can't simulate without a vessel" |
| NoOriginBody | "Hyperbolic mode requires an origin body" |
| InvalidTransferTime | "Enter a positive transfer time" |
| DateWithFromNow | "Value must be of format "1y 2d 3h 4m 5s" or "31719845" when "From Now" is selected." |
| InvalidTime | "Please enter a valid time value." |
| BeforeGameStart | "Cannot set time further back than the game start" |
| BackwardsWithPrincipia | "Going backwards in time isn't allowed with Principia" |

- [x] Messages are screen messages, 6 s, upper centre.
- [x] A time to periapsis that can't be read is no error: "Couldn't parse time to periapsis; using earliest in SOI",
      before any later error message.
- [x] Field rules, blank or not a number:
      - altitude: default 30 km above the atmosphere (30 km without one); a typed altitude is kept above the
        atmosphere and 1 km inside the SOI;
      - periapsis and apoapsis: the same default, apoapsis clamped like the altitude, periapsis not above apoapsis;
      - insertion ΔV: 0, also when negative;
      - hyperbolic periapsis: the default when 0 or less; at least 1 km (below the atmosphere is allowed, for
        aerobraking), at most 1 km inside the SOI;
      - transfer time: required, above 0;
      - inclination, LAN, argument of periapsis: modulo 360;
      - inclination and LAN in hyperbolic mode: blank or invalid means derived from the transfer;
      - inclination and LAN otherwise: 0 (a blank LAN is stored as NaN, which the orbit placement reads as 0);
      - mean anomaly: π (apoapsis), modulo 2π;
      - time to periapsis: blank or invalid means the earliest point inside the SOI;
      - autostage: off;
      - delay: 0.
- [x] Time: blank starts now. From Now warps forward by the time span; it refuses text with "-" or ":". Otherwise the
      text is a date or a UT. In hyperbolic mode the time is the departure (blank: now) and the sim starts at departure
      plus transfer time.
- [x] Started: the window closes, a backup save is made, the vessel is saved as Ships/temp.craft and flown from the
      selected launch site one second later. The VAB uses the active pad's site unless another valid site was picked;
      the SPH falls back to "Runway".

## Choose Body

- [x] Opened by either "Select" button. Replaces the configuration window; picking a body reopens it.
- [x] Centred, scrolling list 500 high. Buttons for the star, its planets and their moons (moons indented by 20),
      each level sorted by orbit size (`SimBodyTree`). Moons of moons aren't listed.
- [x] Picking sets the target body, or the origin body when opened from "Origin body".

## Simulation (in flight)

- [x] Flight scene during a simulation. Shown by the toolbar button, and by the altimeter's recover button.
      In a simulation the toolbar button also shows the Airlaunch window when airlaunch tech is researched or under
      research.
- [x] 250 wide, centred.
- [x] "This is a simulation." and "All progress will be lost after leaving the flight scene."
- [x] "Restart Simulation", when the flight can revert to launch (`SimulationSetup.CanRestart`, `Restart`).
- [x] "Revert to Editor", when the flight can revert to the editor (`SimulationSetup.CanRevertToEditor`,
      `RevertToEditor`).
- [x] "Close".

## Not in the IMGUI version, to consider in the port

- Localization: every text is hardcoded English.
- The text fields could start from the stored `SimulationParams` instead of blank.
- The body chooser has no cancel button; the configuration window stays hidden until a body is picked.
- A blank periapsis or apoapsis in elliptical mode takes the default in metres and then multiplies it by 1000, so a
  blank apoapsis gives 1000 times the default altitude, clamped at the SOI.
- Transfer time and time to periapsis parse "180d" as 179 days and "1y" as 0: ROUtils `TryParseTimeString` subtracts
  one from years and days when `isTimespan` is true, which is what these fields pass.
- "Max" shows the SOI altitude, but altitudes are clamped 1 km below it.
- The time to departure on the KAC button is taken when the lookup runs and doesn't count down.
- The autostage highlights stay when the window is closed with the toolbar button, and freeze when "Start in orbit" is
  turned off.
- A check that fails leaves the parameters checked before it stored in the save.
