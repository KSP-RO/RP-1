using System;
using System.Collections.Generic;
using UnityEngine;

namespace RP0
{
    public static partial class KCT_GUI
    {
        private static Rect _simulationWindowPosition = new Rect((Screen.width - 250) / 2, (Screen.height - 250) / 2, 250, 1);
        private static Rect _simulationConfigPosition = new Rect((Screen.width / 2) - 150, (Screen.height / 4), 300, 1);
        private static Vector2 _bodyChooserScrollPos;
        private static SimBodyTree _bodyChooserTree;
        private static bool _bodyChooserForOrigin;

        private static string _sOrbitAlt = "", _sOrbitPe = "", _sOrbitAp = "", _sOrbitInc = "", _sOrbitLAN = "", _sOrbitMNA = "", _sOrbitArgPe = "", _UTString = "", _sDelay = "0";
        private static string _sHypInsertionDV = "", _sHypPeAlt = "", _sHypTimeToPe = "", _sHypTransferTime = "", _sAutostageTarget = "";
        private static bool _fromCurrentUT = true;

        // KAC transfer-window lookup for the current hyperbolic target, to offer a "load from KAC alarm" button.
        private static readonly SimTransferWindowLookup _kacLookup = new SimTransferWindowLookup();
        private static string _kacDepartsLabel;            // "departs in …" text for the load button, made on each scan

        // Editor-side preview while the sim config window is up: parts with inverseStage >
        // _sAutostageTarget will be shed (and the shed vessels destroyed) when the sim begins —
        // highlighted red; the parts that will remain on the vessel are highlighted blue.
        private static int _autostageHighlightTarget = int.MinValue;
        private static readonly HashSet<Part> _autostageHighlightedParts = new HashSet<Part>();
        // Fairing parts faded out during the preview so the highlighted payload inside is visible.
        private static readonly HashSet<Part> _fadedFairingParts = new HashSet<Part>();

        public static void DrawSimulationWindow(int windowID)
        {
            GUILayout.BeginVertical();
            GUILayout.Label("This is a simulation.");
            GUILayout.Label("All progress will be lost after leaving the flight scene.");

            if (SimulationSetup.CanRestart && GUILayout.Button("Restart Simulation"))
            {
                GUIStates.ShowSimulationGUI = false;
                SimulationSetup.Restart();
                _centralWindowPosition.height = 1;
            }

            if (SimulationSetup.CanRevertToEditor && GUILayout.Button("Revert to Editor"))
            {
                GUIStates.ShowSimulationGUI = false;
                SimulationSetup.RevertToEditor();
                _centralWindowPosition.height = 1;
            }

            if (GUILayout.Button("Close"))
            {
                GUIStates.ShowSimulationGUI = !GUIStates.ShowSimulationGUI;
            }
            GUILayout.EndVertical();

            if (_simulationWindowPosition.width > 250)
                _simulationWindowPosition.width = 250;

            CenterWindow(ref _simulationWindowPosition);
        }

        public static void DrawSimulationConfigure(int windowID)
        {
            SimulationParams simParams = SimulationSetup.GetParams();
            GUILayout.BeginVertical();

            bool isHyperbolic = simParams.SimOrbitMode == SimOrbitMode.Hyperbolic;

            GUILayout.BeginHorizontal();
            GUILayout.Label(isHyperbolic ? "Target body: " : "Body: ");
            GUILayout.Label(simParams.SimulationBody.bodyName);
            if (GUILayout.Button("Select", GUILayout.ExpandWidth(false)))
            {
                _bodyChooserForOrigin = false;
                GUIStates.ShowSimConfig = false;
                GUIStates.ShowSimBodyChooser = true;
                _centralWindowPosition.height = 1;
                _simulationConfigPosition.height = 1;
            }
            GUILayout.EndHorizontal();

            {
                bool prev = simParams.SimulateInOrbit;
                simParams.SetStartInOrbit(GUILayout.Toggle(simParams.SimulateInOrbit, " Start in orbit"));
                isHyperbolic = simParams.SimOrbitMode == SimOrbitMode.Hyperbolic;
                if (simParams.SimulateInOrbit != prev)
                    _simulationConfigPosition.height = 1;
            }
            if (simParams.UpdateStartInOrbit())
            {
                DrawOrbitModeRow(simParams);

                if (simParams.SimOrbitMode == SimOrbitMode.Circular)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Orbit Altitude (km): ");
                    _sOrbitAlt = GUILayout.TextField(_sOrbitAlt, GUILayout.Width(100));
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Min: " + SimulationSetup.GetMinOrbitAltitudeKm(simParams.SimulationBody) + "km");
                    GUILayout.Label("Max: " + SimulationSetup.GetMaxOrbitAltitudeKm(simParams.SimulationBody) + "km");
                    GUILayout.EndHorizontal();
                }
                else if (simParams.SimOrbitMode == SimOrbitMode.Elliptical)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Orbit Periapsis (km): ");
                    _sOrbitPe = GUILayout.TextField(_sOrbitPe, GUILayout.Width(100));
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Orbit Apoapsis (km): ");
                    _sOrbitAp = GUILayout.TextField(_sOrbitAp, GUILayout.Width(100));
                    GUILayout.EndHorizontal();
                }
                else // Hyperbolic
                {
                    RefreshKacLookup(simParams);
                    if (_kacLookup.HasWindow)
                    {
                        GUILayout.BeginHorizontal();
                        if (GUILayout.Button(new GUIContent($"⟳ Load from KAC alarm: {_kacLookup.Window.AlarmName} (in {_kacDepartsLabel})",
                            "Fill origin, departure date, transfer time, insertion ΔV and periapsis from the matching Kerbal Alarm Clock transfer-window alarm.")))
                        {
                            // Re-scan on click so the freshest matching alarm is what gets loaded.
                            _kacLookup.Invalidate();
                            RefreshKacLookup(simParams);
                            if (_kacLookup.HasWindow) ApplyKacWindow(simParams);
                        }
                        GUILayout.EndHorizontal();
                    }

                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Origin body: ");
                    GUILayout.Label(simParams.SimOriginBody != null ? simParams.SimOriginBody.bodyName : "(none)");
                    if (GUILayout.Button("Select", GUILayout.ExpandWidth(false)))
                    {
                        _bodyChooserForOrigin = true;
                        GUIStates.ShowSimConfig = false;
                        GUIStates.ShowSimBodyChooser = true;
                        _centralWindowPosition.height = 1;
                        _simulationConfigPosition.height = 1;
                    }
                    GUILayout.EndHorizontal();

                    GUILayout.BeginHorizontal();
                    GUILayout.Label(new GUIContent("Transfer time: ", "Heliocentric transfer duration from the origin body (TWP arrival date − departure date). Used to solve the arrival v∞ direction that orients the approach plane. Accepts \"180d\", \"1y 2d 3h\", or plain seconds."));
                    _sHypTransferTime = GUILayout.TextField(_sHypTransferTime, GUILayout.Width(80));
                    GUILayout.EndHorizontal();

                    GUILayout.BeginHorizontal();
                    GUILayout.Label(new GUIContent("Insertion ΔV (m/s): ", "Insertion / capture ΔV at the target body from a transfer-window planner. Should match the periapsis altitude TWP assumed."));
                    _sHypInsertionDV = GUILayout.TextField(_sHypInsertionDV, GUILayout.Width(80));
                    GUILayout.EndHorizontal();

                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Periapsis altitude (km): ");
                    _sHypPeAlt = GUILayout.TextField(_sHypPeAlt, GUILayout.Width(80));
                    GUILayout.EndHorizontal();
                }
            }

            if (simParams.SimulateInOrbit)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Delay (s): ");
                _sDelay = GUILayout.TextField(_sDelay, 3, GUILayout.Width(40));
                GUILayout.EndHorizontal();

                // In hyperbolic mode these override the transfer-derived approach plane per-axis; leave a
                // field blank to derive that axis from the v∞. (The KAC button fills inclination from TWP.)
                string approachHint = isHyperbolic ? "Leave blank to derive from the transfer." : "";
                GUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent("Inclination (degrees): ", approachHint));
                _sOrbitInc = GUILayout.TextField(_sOrbitInc, GUILayout.Width(50));
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent("LAN (degrees): ", approachHint));
                _sOrbitLAN = GUILayout.TextField(_sOrbitLAN, GUILayout.Width(50));
                GUILayout.EndHorizontal();

                if (isHyperbolic)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(new GUIContent("Time to periapsis: ", "Seconds before periapsis at which to place the vessel. Accepts \"3h\", \"1d 2h\", or plain seconds. 0 = at periapsis."));
                    _sHypTimeToPe = GUILayout.TextField(_sHypTimeToPe, GUILayout.Width(80));
                    GUILayout.EndHorizontal();
                }
                else
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Mean Anomaly (radians): ");
                    _sOrbitMNA = GUILayout.TextField(_sOrbitMNA, GUILayout.Width(50));
                    GUILayout.EndHorizontal();

                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Argument of Periapsis (degrees): ");
                    _sOrbitArgPe = GUILayout.TextField(_sOrbitArgPe, GUILayout.Width(50));
                    GUILayout.EndHorizontal();
                }

                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent("Autostage to stage: ", "Blank disables autostage. Parts in stages above this number will be shed and destroyed at sim start (highlighted red in the editor; retained parts blue)."));
                _sAutostageTarget = GUILayout.TextField(_sAutostageTarget, 3, GUILayout.Width(40));
                GUILayout.EndHorizontal();
                UpdateAutostageHighlights();
            }

            string s1 = "Valid formats: \"1y 2d 3h 4m 5s\" and \"31719845\".";
            string s2 = "Valid formats: \"1y 2d 3h 4m 5s\", \"31719845\", and \"1960-12-31 23:59:59\".";

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            string utFormats = _fromCurrentUT ? s1 : s2;
            string utLabel = isHyperbolic ? "Departure: " : "Time: ";
            string utTooltip = isHyperbolic
                ? "Departure date (the sim warps to arrival = departure + transfer time). " + utFormats
                : utFormats;
            GUILayout.Label(new GUIContent(utLabel, utTooltip));
            _UTString = GUILayout.TextField(_UTString, GUILayout.Width(110));
            _fromCurrentUT = GUILayout.Toggle(_fromCurrentUT, new GUIContent(" From Now", "If selected the game will warp forwards by the entered value. Otherwise the date and time will be set to the entered value."));
            GUILayout.EndHorizontal();
            GUILayout.Space(4);

            DrawGroundStationTechLevelRow(simParams);
            GUILayout.Space(4);

            if (SimulationSetup.CanTogglePartFailures)
            {
                simParams.DisableFailures = !GUILayout.Toggle(!simParams.DisableFailures, " Enable Part Failures (TestFlight or TestLite)");
                GUILayout.Space(4);
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Simulate"))
            {
                ClearAutostageHighlights();
                StartSim(simParams);
            }

            if (GUILayout.Button("Cancel"))
            {
                ClearAutostageHighlights();
                GUIStates.ShowSimConfig = false;
                _centralWindowPosition.height = 1;
                _unlockEditor = true;
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            CheckEditorLock();
            GUI.DragWindow();  // movable instead of locked to screen centre
            ClampWindow(ref _simulationConfigPosition, strict: false);
        }

        private static void DrawGroundStationTechLevelRow(SimulationParams simParams)
        {
            int curLevel = KCTUtilities.GetRAGroundStationTechLevelFromFacility();
            int simLevel = simParams.GroundStationTechLevel;

            GUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("Ground Station (Planning) TechLevel: ", "RealAntennas ground station tech level used during the simulation. Determined by the Tracking Station level."));
            if (GUILayout.Button("-", GUILayout.ExpandWidth(false)))
                simLevel--;
            GUILayout.Label($"{simLevel}", GetLabelCenterAlignStyle(), GUILayout.Width(20));
            if (GUILayout.Button("+", GUILayout.ExpandWidth(false)))
                simLevel++;
            GUILayout.EndHorizontal();

            simParams.SetGroundStationTechLevel(simLevel);

            GUILayout.Label(simParams.IsGroundStationTechLevelFromFacility ? $"Ground Station TechLevel: {curLevel}" : $"<color=yellow>Ground Station TechLevel: {curLevel}</color>");
        }

        private static readonly string[] _orbitModeLabels = { "Circular", "Elliptical", "Hyperbolic" };

        private static void DrawOrbitModeRow(SimulationParams simParams)
        {
            int prev = (int)simParams.SimOrbitMode;
            int sel = GUILayout.SelectionGrid(prev, _orbitModeLabels, 3);
            if (sel != prev)
            {
                simParams.SimOrbitMode = (SimOrbitMode)sel;
                _simulationConfigPosition.height = 1;
                _kacLookup.Invalidate();
            }
        }

        // The lookup is cached, so this is cheap every frame. The cache is also invalidated on mode switch
        // and on the load button.
        private static void RefreshKacLookup(SimulationParams simParams)
        {
            if (_kacLookup.Refresh(simParams.SimulationBody, simParams.SimOriginBody))
            {
                double timeToDeparture = _kacLookup.TimeToDeparture;
                _kacDepartsLabel = !double.IsNaN(timeToDeparture)
                    ? RP0DTUtils.PrintDateDeltaCompact(timeToDeparture, true, false)
                    : "?";
            }
        }

        // Fill the hyperbolic-mode fields from the cached KAC alarm. Departure goes into the Time field
        // as an absolute UT (the hyperbolic Time field is the departure date).
        private static void ApplyKacWindow(SimulationParams simParams)
        {
            _kacLookup.ApplyOrigin(simParams);
            var w = _kacLookup.Window;
            if (!double.IsNaN(w.DepartureUT)) { _UTString = w.DepartureUT.ToString("F0"); _fromCurrentUT = false; }
            if (!double.IsNaN(w.TransferSeconds)) _sHypTransferTime = w.TransferSeconds.ToString("F0");
            if (w.IsParentMatch)
            {
                // A parent (planet) alarm matched a moon target: its insertion ΔV / periapsis are the planet's,
                // not the moon's. Clear both (don't leave a stale value) so the moon sim derives v∞ from the
                // transfer and defaults its periapsis.
                _sHypInsertionDV = "";
                _sHypPeAlt = "";
            }
            else
            {
                if (!double.IsNaN(w.InsertionDV)) _sHypInsertionDV = w.InsertionDV.ToString("F0");
                if (!double.IsNaN(w.PeriapsisAltKm)) _sHypPeAlt = w.PeriapsisAltKm.ToString("F0");
            }
            // Approach plane: clear both inclination and LAN so they're derived from the transfer. TWP
            // reports no insertion LAN, and the derived inclination already matches its insertion inc, so
            // filling one but not the other would just be inconsistent.
            _sOrbitInc = "";
            _sOrbitLAN = "";
            _simulationConfigPosition.height = 1;

            // The departure date and transfer time drive the whole solve; if either couldn't be read from
            // the alarm notes, warn rather than silently leaving a stale value in the field.
            if (!_kacLookup.HasTransferTimes)
                ScreenMessages.PostScreenMessage(new ScreenMessage(
                    "Couldn't read departure/transfer time from the KAC alarm; enter those manually.", 8f, ScreenMessageStyle.UPPER_CENTER));

            RP0Debug.Log($"Loaded KAC window '{w.AlarmName}': origin={w.OriginBodyName} departUT={w.DepartureUT} tof={w.TransferSeconds} insDV={w.InsertionDV} peAlt={w.PeriapsisAltKm}km");
        }

        public static void DrawBodyChooser(int windowID)
        {
            _bodyChooserScrollPos = GUILayout.BeginScrollView(_bodyChooserScrollPos, GUILayout.Height(500));
            GUILayout.BeginVertical();

            if (_bodyChooserTree == null)
                _bodyChooserTree = SimBodyTree.Build();

            CelestialBody root = _bodyChooserTree.Root;
            if (root != null)
            {
                if (GUILayout.Button(root.bodyName))
                    SelectSimBody(root);

                if (_bodyChooserTree.TryGetChildren(root, out var planets))
                {
                    foreach (CelestialBody planet in planets)
                    {
                        if (GUILayout.Button(planet.bodyName))
                            SelectSimBody(planet);

                        if (_bodyChooserTree.TryGetChildren(planet, out var moons))
                        {
                            foreach (CelestialBody moon in moons)
                            {
                                GUILayout.BeginHorizontal();
                                GUILayout.Space(20f);
                                if (GUILayout.Button(moon.bodyName))
                                    SelectSimBody(moon);
                                GUILayout.EndHorizontal();
                            }
                        }
                    }
                }
            }

            GUILayout.EndVertical();
            GUILayout.EndScrollView();

            CheckEditorLock();
            CenterWindow(ref _centralWindowPosition);
        }

        private static void SelectSimBody(CelestialBody body)
        {
            if (_bodyChooserForOrigin)
                SpaceCenterManagement.Instance.SimulationParams.SimOriginBody = body;
            else
                SpaceCenterManagement.Instance.SimulationParams.SimulationBody = body;
            _bodyChooserForOrigin = false;
            GUIStates.ShowSimBodyChooser = false;
            GUIStates.ShowSimConfig = true;
            _centralWindowPosition.height = 1;
        }

        private static void StartSim(SimulationParams simParams)
        {
            SimulationInput input = ParseSimulationInput();
            SimulationSetup.StartResult result = SimulationSetup.Start(simParams, input, out bool timeToPeIgnored);

            if (timeToPeIgnored)
                PostSimMessage("Couldn't parse time to periapsis; using earliest in SOI");

            switch (result)
            {
                case SimulationSetup.StartResult.Started:
                    //_unlockEditor = true;
                    GUIStates.ShowSimConfig = false;
                    _centralWindowPosition.height = 1;
                    break;
                case SimulationSetup.StartResult.AlreadyInSimulation:
                    string msg = "Current save already appears to be a simulation. Starting a simulation inside a simulation isn't allowed.";
                    PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), "simErrorPopup", "Simulation error", msg, "Understood", false, HighLogic.UISkin).HideGUIsWhilePopup();
                    break;
                case SimulationSetup.StartResult.NoVessel:
                    PostSimMessage("Can't simulate without a vessel");
                    break;
                case SimulationSetup.StartResult.NoOriginBody:
                    PostSimMessage("Hyperbolic mode requires an origin body");
                    break;
                case SimulationSetup.StartResult.InvalidTransferTime:
                    PostSimMessage("Enter a positive transfer time");
                    break;
                case SimulationSetup.StartResult.DateWithFromNow:
                    PostSimMessage("Value must be of format \"1y 2d 3h 4m 5s\" or \"31719845\" when \"From Now\" is selected.");
                    break;
                case SimulationSetup.StartResult.InvalidTime:
                    PostSimMessage("Please enter a valid time value.");
                    break;
                case SimulationSetup.StartResult.BeforeGameStart:
                    PostSimMessage("Cannot set time further back than the game start");
                    break;
                case SimulationSetup.StartResult.BackwardsWithPrincipia:
                    PostSimMessage("Going backwards in time isn't allowed with Principia");
                    break;
            }
        }

        private static void PostSimMessage(string text)
        {
            var message = new ScreenMessage(text, 6f, ScreenMessageStyle.UPPER_CENTER);
            ScreenMessages.PostScreenMessage(message);
        }

        // Only parses the text fields. Defaults for blank fields and the checks are up to SimulationSetup.Start.
        private static SimulationInput ParseSimulationInput()
        {
            return new SimulationInput
            {
                OrbitAltitude = ParseSimNumber(_sOrbitAlt),
                OrbitPe = ParseSimNumber(_sOrbitPe),
                OrbitAp = ParseSimNumber(_sOrbitAp),
                HypInsertionDV = ParseSimNumber(_sHypInsertionDV),
                HypPeAlt = ParseSimNumber(_sHypPeAlt),
                HypTransferTime = ParseSimDuration(_sHypTransferTime),
                HypTimeToPe = ParseSimDuration(_sHypTimeToPe),
                Inclination = ParseSimNumber(_sOrbitInc),
                LAN = ParseSimNumber(_sOrbitLAN),
                ArgPe = ParseSimNumber(_sOrbitArgPe),
                MeanAnomaly = ParseSimNumber(_sOrbitMNA),
                AutostageTarget = ParseSimInt(_sAutostageTarget),
                DelaySeconds = ParseSimInt(_sDelay),
                Time = ParseSimTime(),
                TimeLooksLikeDate = _UTString.Contains("-") || _UTString.Contains(":"),
                FromNow = _fromCurrentUT,
            };
        }

        private static SimInputNumber ParseSimNumber(string s)
        {
            if (string.IsNullOrWhiteSpace(s))
                return SimInputNumber.Blank;
            return double.TryParse(s, out double value) ? SimInputNumber.FromValue(value) : SimInputNumber.Invalid;
        }

        // Accepts "180d", "1y 2d 3h" or plain seconds.
        private static SimInputNumber ParseSimDuration(string s)
        {
            if (string.IsNullOrWhiteSpace(s))
                return SimInputNumber.Blank;
            if (ROUtils.DTUtils.TryParseTimeString(s, isTimespan: true, out double value) || double.TryParse(s, out value))
                return SimInputNumber.FromValue(value);
            return SimInputNumber.Invalid;
        }

        private static int? ParseSimInt(string s) => int.TryParse(s, out int value) ? value : (int?)null;

        // With "From Now" the time field is a time span, otherwise a date or a UT.
        private static SimInputNumber ParseSimTime()
        {
            if (string.IsNullOrWhiteSpace(_UTString))
                return SimInputNumber.Blank;
            // Invalid when the string has HH:mm but no YYYY-MM-DD, or fails TryParseTimeString
            if ((_UTString.Contains(":") && !System.Text.RegularExpressions.Regex.IsMatch(_UTString, @"^\d{4}-\d{2}-\d{2}")) ||
                !ROUtils.DTUtils.TryParseTimeString(_UTString, isTimespan: !_fromCurrentUT, out double ut))
                return SimInputNumber.Invalid;
            return SimInputNumber.FromValue(ut);
        }

        private static void UpdateAutostageHighlights()
        {
            int target = ParseSimInt(_sAutostageTarget) ?? -1;
            if (!SimulationSetup.IsAutostageOn(target))
                target = -1;

            if (target == _autostageHighlightTarget) return;
            _autostageHighlightTarget = target;

            foreach (Part p in _autostageHighlightedParts)
            {
                if (p != null) p.SetHighlightDefault();
            }
            _autostageHighlightedParts.Clear();
            RestoreFairingOpacity();

            if (!SimulationSetup.IsAutostageOn(target) || EditorLogic.fetch == null || EditorLogic.fetch.ship == null) return;

            // Red = will be shed at sim start; blue = will remain on the vessel.
            foreach (Part p in EditorLogic.fetch.ship.parts)
            {
                p.highlightType = Part.HighlightType.AlwaysOn;
                p.SetHighlightColor(SimulationSetup.IsShedByAutostage(p, target) ? XKCDColors.Red : XKCDColors.Blue);
                p.SetHighlight(true, false);
                if (p.highlighter != null) p.highlighter.SeeThroughOn();
                _autostageHighlightedParts.Add(p);

                // Fade occluding shells (fairings, cargo bays) so the highlighted payload inside is visible.
                if (IsOccludingPart(p))
                {
                    p.SetOpacity(0.15f);
                    _fadedFairingParts.Add(p);
                }
            }
        }

        // True for parts that enclose/occlude others — fairings (by module name, mod-agnostic) and stock
        // cargo bays (ModuleCargoBay, which also covers service bays and fairing-like shrouds derived from it).
        private static bool IsOccludingPart(Part p)
        {
            foreach (PartModule m in p.Modules)
            {
                if (m is ModuleCargoBay) return true;
                string n = m.moduleName;
                if (!string.IsNullOrEmpty(n) && n.IndexOf("Fairing", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static void RestoreFairingOpacity()
        {
            foreach (Part p in _fadedFairingParts)
            {
                if (p != null) p.SetOpacity(1f);
            }
            _fadedFairingParts.Clear();
        }

        private static void ClearAutostageHighlights()
        {
            foreach (Part p in _autostageHighlightedParts)
            {
                if (p != null) p.SetHighlightDefault();
            }
            _autostageHighlightedParts.Clear();
            RestoreFairingOpacity();
            _autostageHighlightTarget = int.MinValue;
        }
    }
}
