using UnityEngine;

namespace RP0
{
    public static partial class KCT_GUI
    {
        private static Rect _simulationWindowPosition = new Rect((Screen.width - 250) / 2, (Screen.height - 250) / 2, 250, 1);
        private static Rect _simulationConfigPosition = new Rect((Screen.width / 2) - 150, (Screen.height / 4), 300, 1);
        private static Vector2 _bodyChooserScrollPos;
        private static bool _bodyChooserForOrigin;
        private static string _kacDepartsLabel;            // "departs in …" text for the load button, made on each scan
        private static string _kacAlarmName;

        public static void DrawSimulationWindow(int windowID)
        {
            GUILayout.BeginVertical();
            GUILayout.Label("This is a simulation.");
            GUILayout.Label("All progress will be lost after leaving the flight scene.");

            if (SimulationSetup.CanRestart && GUILayout.Button("Restart Simulation"))
                RestartSimulation();

            if (SimulationSetup.CanRevertToEditor && GUILayout.Button("Revert to Editor"))
                RevertSimulationToEditor();

            if (GUILayout.Button("Close"))
            {
                GUIStates.ShowSimulationGUI = !GUIStates.ShowSimulationGUI;
            }
            GUILayout.EndVertical();

            if (_simulationWindowPosition.width > 250)
                _simulationWindowPosition.width = 250;

            CenterWindow(ref _simulationWindowPosition);
        }

        /// <summary>Closes the in-flight simulation window and starts the simulation again.</summary>
        public static void RestartSimulation()
        {
            GUIStates.ShowSimulationGUI = false;
            SimulationSetup.Restart();
            _centralWindowPosition.height = 1;
        }

        /// <summary>Closes the in-flight simulation window and goes back to the editor.</summary>
        public static void RevertSimulationToEditor()
        {
            GUIStates.ShowSimulationGUI = false;
            SimulationSetup.RevertToEditor();
            _centralWindowPosition.height = 1;
        }

        /// <summary>Closes the simulation configuration without starting, and unlocks the editor.</summary>
        public static void CancelSimulationConfig()
        {
            SimulationForm.ClearAutostagePreview();
            GUIStates.ShowSimConfig = false;
            _centralWindowPosition.height = 1;
            _unlockEditor = true;
        }

        /// <summary>
        /// Starts the simulation with the configuration's fields. The configuration closes when it started.
        /// </summary>
        public static SimulationSetup.StartResult StartSimulation(SimulationParams simParams, out bool timeToPeIgnored)
        {
            SimulationSetup.StartResult result = SimulationForm.Start(simParams, out timeToPeIgnored);
            if (result == SimulationSetup.StartResult.Started)
            {
                GUIStates.ShowSimConfig = false;
                _centralWindowPosition.height = 1;
            }
            return result;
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
                    SimulationForm.OrbitAltitude = GUILayout.TextField(SimulationForm.OrbitAltitude, GUILayout.Width(100));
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
                    SimulationForm.OrbitPe = GUILayout.TextField(SimulationForm.OrbitPe, GUILayout.Width(100));
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Orbit Apoapsis (km): ");
                    SimulationForm.OrbitAp = GUILayout.TextField(SimulationForm.OrbitAp, GUILayout.Width(100));
                    GUILayout.EndHorizontal();
                }
                else // Hyperbolic
                {
                    if (RefreshKacLabel(simParams))
                    {
                        GUILayout.BeginHorizontal();
                        if (GUILayout.Button(new GUIContent($"⟳ Load from KAC alarm: {_kacAlarmName} (in {_kacDepartsLabel})",
                            "Fill origin, departure date, transfer time, insertion ΔV and periapsis from the matching Kerbal Alarm Clock transfer-window alarm.")))
                        {
                            if (!SimulationForm.LoadKacWindow(simParams))
                                ScreenMessages.PostScreenMessage(new ScreenMessage(
                                    "Couldn't read departure/transfer time from the KAC alarm; enter those manually.", 8f, ScreenMessageStyle.UPPER_CENTER));
                            _simulationConfigPosition.height = 1;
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
                    SimulationForm.HypTransferTime = GUILayout.TextField(SimulationForm.HypTransferTime, GUILayout.Width(80));
                    GUILayout.EndHorizontal();

                    GUILayout.BeginHorizontal();
                    GUILayout.Label(new GUIContent("Insertion ΔV (m/s): ", "Insertion / capture ΔV at the target body from a transfer-window planner. Should match the periapsis altitude TWP assumed."));
                    SimulationForm.HypInsertionDV = GUILayout.TextField(SimulationForm.HypInsertionDV, GUILayout.Width(80));
                    GUILayout.EndHorizontal();

                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Periapsis altitude (km): ");
                    SimulationForm.HypPeAlt = GUILayout.TextField(SimulationForm.HypPeAlt, GUILayout.Width(80));
                    GUILayout.EndHorizontal();
                }
            }

            if (simParams.SimulateInOrbit)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Delay (s): ");
                SimulationForm.Delay = GUILayout.TextField(SimulationForm.Delay, 3, GUILayout.Width(40));
                GUILayout.EndHorizontal();

                // In hyperbolic mode these override the transfer-derived approach plane per-axis; leave a
                // field blank to derive that axis from the v∞. (The KAC button fills inclination from TWP.)
                string approachHint = isHyperbolic ? "Leave blank to derive from the transfer." : "";
                GUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent("Inclination (degrees): ", approachHint));
                SimulationForm.Inclination = GUILayout.TextField(SimulationForm.Inclination, GUILayout.Width(50));
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent("LAN (degrees): ", approachHint));
                SimulationForm.LAN = GUILayout.TextField(SimulationForm.LAN, GUILayout.Width(50));
                GUILayout.EndHorizontal();

                if (isHyperbolic)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(new GUIContent("Time to periapsis: ", "Seconds before periapsis at which to place the vessel. Accepts \"3h\", \"1d 2h\", or plain seconds. 0 = at periapsis."));
                    SimulationForm.HypTimeToPe = GUILayout.TextField(SimulationForm.HypTimeToPe, GUILayout.Width(80));
                    GUILayout.EndHorizontal();
                }
                else
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Mean Anomaly (radians): ");
                    SimulationForm.MeanAnomaly = GUILayout.TextField(SimulationForm.MeanAnomaly, GUILayout.Width(50));
                    GUILayout.EndHorizontal();

                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Argument of Periapsis (degrees): ");
                    SimulationForm.ArgPe = GUILayout.TextField(SimulationForm.ArgPe, GUILayout.Width(50));
                    GUILayout.EndHorizontal();
                }

                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent("Autostage to stage: ", "Blank disables autostage. Parts in stages above this number will be shed and destroyed at sim start (highlighted red in the editor; retained parts blue)."));
                SimulationForm.AutostageTarget = GUILayout.TextField(SimulationForm.AutostageTarget, 3, GUILayout.Width(40));
                GUILayout.EndHorizontal();
                SimulationForm.UpdateAutostagePreview();
            }

            string s1 = "Valid formats: \"1y 2d 3h 4m 5s\" and \"31719845\".";
            string s2 = "Valid formats: \"1y 2d 3h 4m 5s\", \"31719845\", and \"1960-12-31 23:59:59\".";

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            string utFormats = SimulationForm.FromNow ? s1 : s2;
            string utLabel = isHyperbolic ? "Departure: " : "Time: ";
            string utTooltip = isHyperbolic
                ? "Departure date (the sim warps to arrival = departure + transfer time). " + utFormats
                : utFormats;
            GUILayout.Label(new GUIContent(utLabel, utTooltip));
            SimulationForm.Time = GUILayout.TextField(SimulationForm.Time, GUILayout.Width(110));
            SimulationForm.FromNow = GUILayout.Toggle(SimulationForm.FromNow, new GUIContent(" From Now", "If selected the game will warp forwards by the entered value. Otherwise the date and time will be set to the entered value."));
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
                ShowSimulationStartResult(StartSimulation(simParams, out bool timeToPeIgnored), timeToPeIgnored);
            }

            if (GUILayout.Button("Cancel"))
            {
                CancelSimulationConfig();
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
                SimulationForm.SetOrbitMode(simParams, (SimOrbitMode)sel);
                _simulationConfigPosition.height = 1;
            }
        }

        // The lookup is cached, so this is cheap every frame. The label is made again only when it scanned.
        private static bool RefreshKacLabel(SimulationParams simParams)
        {
            if (!SimulationForm.RefreshKacWindow(simParams))
                return false;
            if (_kacAlarmName != SimulationForm.KacWindow.AlarmName || _kacDepartsLabel == null)
            {
                _kacAlarmName = SimulationForm.KacWindow.AlarmName;
                double timeToDeparture = SimulationForm.KacTimeToDeparture;
                _kacDepartsLabel = !double.IsNaN(timeToDeparture)
                    ? RP0DTUtils.PrintDateDeltaCompact(timeToDeparture, true, false)
                    : "?";
            }
            return true;
        }

        public static void DrawBodyChooser(int windowID)
        {
            _bodyChooserScrollPos = GUILayout.BeginScrollView(_bodyChooserScrollPos, GUILayout.Height(500));
            GUILayout.BeginVertical();

            var bodies = SimulationForm.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                GUILayout.BeginHorizontal();
                if (SimulationForm.DepthOf(i) == 2)
                    GUILayout.Space(20f);
                if (GUILayout.Button(bodies[i].bodyName))
                    SelectSimBody(bodies[i]);
                GUILayout.EndHorizontal();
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

        private static void ShowSimulationStartResult(SimulationSetup.StartResult result, bool timeToPeIgnored)
        {
            if (timeToPeIgnored)
                PostSimMessage("Couldn't parse time to periapsis; using earliest in SOI");

            switch (result)
            {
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
    }
}
