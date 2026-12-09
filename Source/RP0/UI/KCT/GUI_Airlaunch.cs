using System;
using System.Collections.Generic;
using UniLinq;
using UnityEngine;

namespace RP0
{
    public static partial class KCT_GUI
    {
        private const float CarrierColWidth = 180f;
        private const float MassColWidth = 70f;
        private const float RangeColWidth = 110f;
        private const float CostColWidth = 70f;
        private const float TimeColWidth = 90f;
        private const float BuyButtonWidth = 220f;
        private const float SimAirlaunchWindowWidth = 500f;
        private const float RealAirlaunchWindowWidth = 380f;
        private const float PrepWindowWidth = 400f;   // minimum, the window grows to fit the carrier tables

        private static Rect _airlaunchWindowPosition = new Rect(Screen.width / 2 - SimAirlaunchWindowWidth / 2, Screen.height / 2 - 300, SimAirlaunchWindowWidth, 1);
        private static Rect _airlaunchPrepWindowPosition = new Rect(Screen.width / 2 - PrepWindowWidth / 2, Screen.height / 2 - 250, PrepWindowWidth, 1);
        private static Rect _airlaunchCapabilityWindowPosition = new Rect(Screen.width / 2 - 250, Screen.height / 2 - 200, 500, 1);
        private static GUIStyle _boldLabelStyle;

        private static bool _showSupersededPending;   // toggle value, applied on the next Layout event so Layout and Repaint draw the same rows

        // Launch window
        private static string _sKscDistance = "500";
        private static string _sKscAzimuth = "90";
        private static string _sAltitude = "10000";
        private static string _sAzimuth = "270";
        private static string _sVelocity = "180";
        private static string _errorMsg;
        private static readonly AirlaunchLaunchSetup _airlaunchLaunch = new AirlaunchLaunchSetup();
        private static readonly CarrierGridInput _simGridInput = new CarrierGridInput();

        // Prep window
        private static readonly AirlaunchPrepSetup _airlaunchPrep = new AirlaunchPrepSetup();
        private static readonly CarrierGridInput _prepGridInput = new CarrierGridInput();

        // Capability window
        private static readonly AirlaunchCapabilityReport _airlaunchCapability = new AirlaunchCapabilityReport();

        /// <summary>
        /// Text the player typed in the release speed and altitude fields of a carrier grid.
        /// </summary>
        private class CarrierGridInput
        {
            public string VelocityText = string.Empty, AltitudeText = string.Empty;
            private int _selectionVersion = -1;

            /// <summary>
            /// Fills the fields with the grid's values after it picked a carrier and set them to its maximums.
            /// </summary>
            public void SyncFrom(AirlaunchCarrierGrid grid)
            {
                if (_selectionVersion == grid.SelectionVersion)
                    return;
                _selectionVersion = grid.SelectionVersion;
                VelocityText = grid.Velocity.ToString("0");
                AltitudeText = grid.Altitude.ToString("0");
            }
        }

        private static GUIStyle GetOrangeTextStyle()
        {
            if (_orangeText == null)
            {
                _orangeText = new GUIStyle(GUI.skin.label);
                _orangeText.normal.textColor = XKCDColors.Orange;
            }
            return _orangeText;
        }

        private static GUIStyle GetBoldLabelStyle()
        {
            if (_boldLabelStyle == null)
                _boldLabelStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            return _boldLabelStyle;
        }

        /// <summary>
        /// Lets the airlaunch windows shrink to fit after their content changed.
        /// </summary>
        private static void ShrinkAirlaunchWindows()
        {
            _airlaunchWindowPosition.height = _airlaunchPrepWindowPosition.height = _airlaunchCapabilityWindowPosition.height = 1;
            _airlaunchPrepWindowPosition.width = PrepWindowWidth;
        }

        /// <summary>
        /// Toggle to also list carriers superseded by a better one. Only shown when there is something to reveal.
        /// </summary>
        private static void DrawSupersededToggle(bool forSim)
        {
            if (!AirlaunchCarriers.HasSuperseded(forSim))
                return;
            if (Event.current.type == EventType.Layout && _showSupersededPending != AirlaunchCarriers.IncludeSuperseded)
            {
                AirlaunchCarriers.IncludeSuperseded = _showSupersededPending;
                ShrinkAirlaunchWindows();
            }
            _showSupersededPending = GUILayout.Toggle(_showSupersededPending, "Show superseded carriers", GUILayout.ExpandWidth(false));
        }

        private static void DrawCarrierTableHeader(bool withPrepColumns)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Carrier", GUILayout.Width(CarrierColWidth));
            GUILayout.Label("Max mass", GUILayout.Width(MassColWidth));
            GUILayout.Label("Speed", GUILayout.Width(RangeColWidth));
            GUILayout.Label("Altitude", GUILayout.Width(RangeColWidth));
            if (withPrepColumns)
            {
                GUILayout.Label("Prep cost", GUILayout.Width(CostColWidth));
                GUILayout.Label("Prep time", GUILayout.Width(TimeColWidth));
            }
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// Max mass, speed and altitude cells of a carrier table row.
        /// </summary>
        private static void DrawCarrierLimits(AirlaunchTechLevel c)
        {
            GUILayout.Label($"{c.MaxMass:0.#} t", GUILayout.Width(MassColWidth));
            GUILayout.Label($"{c.MinVelocity:0} - {c.MaxVelocity:0} m/s", GUILayout.Width(RangeColWidth));
            GUILayout.Label($"{c.MinAltitude / 1000d:0.#} - {c.MaxAltitude / 1000d:0.#} km", GUILayout.Width(RangeColWidth));
        }

        /// <summary>
        /// Draws release speed/altitude inputs above the table of carriers that can lift the vessel,
        /// then the lists of carriers that can't.
        /// </summary>
        /// <param name="prep">Prep setup to show prep cost and time for, or null to hide those columns (sims)</param>
        private static void DrawCarrierGrid(AirlaunchCarrierGrid grid, CarrierGridInput input, IReadOnlyList<AirlaunchTechLevel> carriers, AirlaunchPrepSetup prep)
        {
            grid.Refresh(carriers);
            input.SyncFrom(grid);

            if (grid.Fitting.Count == 0)
            {
                GUILayout.Label("None of your carrier aircraft can lift this vessel.", GetLabelStyleYellow());
            }
            else
            {
                grid.SetRelease(double.TryParse(input.VelocityText, out double velocity) ? velocity : (double?)null,
                                double.TryParse(input.AltitudeText, out double altitude) ? altitude : (double?)null);

                string speedRange = grid.HasSpeedRange ? $"{grid.MinSpeed:0} - {grid.MaxSpeed:0} m/s" : "none at this altitude";
                string altitudeRange = grid.HasAltitudeRange ? $"{grid.MinAltitude:0} - {grid.MaxAltitude:0} m" : "none at this speed";

                DrawReleaseInputs(grid, input, speedRange, altitudeRange, isFilter: prep != null);
                GUILayout.Space(5f);

                DrawCarrierTableHeader(withPrepColumns: prep != null);
                foreach (AirlaunchTechLevel c in grid.Fitting)
                {
                    bool inRange = grid.IsInRange(c);
                    GUILayout.BeginHorizontal();
                    // Toggle drawn as a button: the selected carrier shows as pressed.
                    // Out of range carriers stay selected while typing; only the action buttons are disabled.
                    GUI.enabled = inRange;
                    if (GUILayout.Toggle(c == grid.Selected, new GUIContent(c.title + c.SimAvailabilityTag, inRange ? null : "Entered speed or altitude is outside this carrier's range"),
                                         GUI.skin.button, GUILayout.Width(CarrierColWidth)))
                        grid.Pick(c);
                    GUI.enabled = true;
                    DrawCarrierLimits(c);
                    if (prep != null)
                    {
                        prep.GetPrepEstimate(c, out double cost, out double time);
                        GUILayout.Label($"√{cost:N0}", GUILayout.Width(CostColWidth));
                        GUILayout.Label(RP0DTUtils.GetColonFormattedTime(time), GUILayout.Width(TimeColWidth));
                    }
                    GUILayout.EndHorizontal();
                }
            }

            string tooLarge = string.Join(", ", grid.TooLarge.Select(c => c.title));
            string tooHeavy = string.Join(", ", grid.TooHeavy.Select(c => c.title));
            if (tooLarge.Length > 0 || tooHeavy.Length > 0)
                GUILayout.Space(5f);
            if (tooLarge.Length > 0)
                GUILayout.Label($"Vessel too large for: {tooLarge}");
            if (tooHeavy.Length > 0)
                GUILayout.Label($"Vessel too heavy for: {tooHeavy}");
        }

        /// <param name="isFilter">Prep window: the values only filter the carriers, the actual release values are entered at launch</param>
        private static void DrawReleaseInputs(AirlaunchCarrierGrid grid, CarrierGridInput input, string speedRange, string altitudeRange, bool isFilter)
        {
            if (isFilter)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Filter carriers", GetBoldLabelStyle(), GUILayout.ExpandWidth(false));
                GUILayout.Label("(the exact release speed and altitude are set at launch)");
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                DrawCompactNumericField($"Speed ({speedRange}):", ref input.VelocityText, "m/s");
                GUILayout.Space(20f);
                DrawCompactNumericField($"Altitude ({altitudeRange}):", ref input.AltitudeText, "m");
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            else
            {
                DrawNumericField($"Release speed ({speedRange}):", ref input.VelocityText, "m/s");
                DrawNumericField($"Release altitude ({altitudeRange}):", ref input.AltitudeText, "m");
            }
            if (!grid.ReleaseValid)
                GUILayout.Label("Enter a numeric speed and altitude", GetOrangeTextStyle());
        }

        private static void DrawNumericField(string label, ref string text, string unit)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.ExpandWidth(true));
            text = GUILayout.TextField(text, GUILayout.Width(70f));
            GUILayout.Label(unit, GUILayout.Width(30f));
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// Label, field and unit packed together, for placing several inputs on one row.
        /// </summary>
        private static void DrawCompactNumericField(string label, ref string text, string unit)
        {
            GUILayout.Label(label, GUILayout.ExpandWidth(false));
            text = GUILayout.TextField(text, GUILayout.Width(70f));
            GUILayout.Label(unit, GUILayout.ExpandWidth(false));
        }

        #region Capability window (editor)

        /// <summary>
        /// Lists the unlocked carriers live that can and can't launch the vessel currently in the editor.
        /// </summary>
        public static void DrawAirlaunchCapabilityWindow(int windowID)
        {
            VesselProject vessel = AirlaunchCapabilityReport.GetVessel();
            if (vessel == null)
            {
                GUIStates.ShowAirlaunchCapability = false;
                return;
            }
            GUILayout.BeginVertical();
            DrawSupersededToggle(false);
            AirlaunchCapabilityReport report = _airlaunchCapability;
            report.Update(vessel);
            Vector3 size = report.VesselSize;
            GUILayout.Label($"Vessel: {report.VesselMass:0.#} t, {size.x:0.#} x {size.y:0.#} x {size.z:0.#} m");
            GUILayout.Space(5f);

            if (report.Carriers.Count == 0)
            {
                GUILayout.Label("No carrier aircraft unlocked yet.");
            }
            else
            {
                GUILayout.Label("Can launch on:", GetBoldLabelStyle());
                if (report.Fitting.Count == 0)
                {
                    AirlaunchTechLevel needed = report.NeededCarrier;
                    GUILayout.Label(needed != null ? $"None. Needs {needed.UnlockHint}" : "None. No carrier aircraft can lift this vessel.",
                                    GetLabelStyleYellow());
                }
                else
                {
                    DrawCarrierTableHeader(withPrepColumns: false);
                    foreach (AirlaunchTechLevel c in report.Fitting)
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label(c.title, GUILayout.Width(CarrierColWidth));
                        DrawCarrierLimits(c);
                        GUILayout.EndHorizontal();
                    }
                }

                if (report.NotFitting.Count > 0)
                {
                    GUILayout.Space(5f);
                    GUILayout.Label("Can't launch on:", GetBoldLabelStyle());
                    foreach (KeyValuePair<AirlaunchTechLevel, string> kvp in report.NotFitting)
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label(kvp.Key.title, GUILayout.Width(CarrierColWidth));
                        GUILayout.Label(kvp.Value);
                        GUILayout.EndHorizontal();
                    }
                }
            }

            GUILayout.Space(5f);
            if (GUILayout.Button("Close"))
                GUIStates.ShowAirlaunchCapability = false;
            GUILayout.EndVertical();

            if (!Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
                GUI.DragWindow();
            ClampWindow(ref _airlaunchCapabilityWindowPosition, strict: true);
        }

        #endregion

        #region Prep window

        public static void OpenAirlaunchPrepWindow(VesselProject b)
        {
            _airlaunchPrep.Open(b);
            ShrinkAirlaunchWindows();
            GUIStates.ShowAirlaunchPrep = true;
        }

        /// <summary>
        /// The prep for airlaunch being set up, shared by the legacy and the new prep windows.
        /// </summary>
        public static AirlaunchPrepSetup AirlaunchPrep => _airlaunchPrep;

        /// <summary>
        /// The airlaunch of the launched vessel, shared by the legacy and the new airlaunch windows.
        /// </summary>
        public static AirlaunchLaunchSetup AirlaunchLaunch => _airlaunchLaunch;

        public static void CloseAirlaunchPrepWindow()
        {
            GUIStates.ShowAirlaunchPrep = false;
            _airlaunchPrep.Close();
        }

        private static void DrawCarrierPurchaseSection()
        {
            IReadOnlyList<AirlaunchCarrierPurchase> purchases = _airlaunchPrep.Purchases;
            if (purchases.Count == 0)
                return;

            GUILayout.Space(5f);
            GUILayout.Label("Purchase carrier:", GetBoldLabelStyle());
            AirlaunchCarrierPurchase toBuy = null;
            foreach (AirlaunchCarrierPurchase p in purchases)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(p.Carrier.title, GUILayout.Width(CarrierColWidth));
                DrawCarrierLimits(p.Carrier);
                GUI.enabled = p.CanAfford;
                if (GUILayout.Button(GetPurchaseButtonContent(p), GUILayout.Width(BuyButtonWidth)))
                    toBuy = p;
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }

            // Buying refreshes the purchase list, so it can't happen inside the loop above
            if (toBuy != null && _airlaunchPrep.Buy(toBuy))
                ShrinkAirlaunchWindows();
        }

        private static GUIContent GetPurchaseButtonContent(AirlaunchCarrierPurchase p)
        {
            string text;
            if (p.PostCreditCost > 0d && p.Credit > 0d)
                text = $"Buy √{p.PostCreditCost:N0} + unlock credit";
            else if (p.PostCreditCost > 0d)
                text = $"Buy √{p.PostCreditCost:N0}";
            else if (p.Credit > 0d)
                text = $"Buy ({p.Credit:N0} unlock credit)";
            else
                text = "Unlock (free)";

            string tooltip = p.Credit > 0d ? $"Spending {p.Credit:N0} unlock credit\n(Base cost √{p.PreCreditCost:N0})"
                                           : $"Base cost √{p.PreCreditCost:N0}";
            if (!p.CanAfford)
                tooltip = "Not enough funds\n" + tooltip;
            return new GUIContent(text, tooltip);
        }

        public static void DrawAirlaunchPrepWindow(int windowID)
        {
            VesselProject b = _airlaunchPrep.Vessel;
            if (b == null)
            {
                CloseAirlaunchPrepWindow();
                return;
            }

            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{b.shipName} ({b.GetTotalMass():0.#} t)");
            DrawSupersededToggle(false);
            GUILayout.EndHorizontal();
            DrawCarrierGrid(_airlaunchPrep.Grid, _prepGridInput, AirlaunchPrepSetup.GetCarriers(), _airlaunchPrep);
            DrawCarrierPurchaseSection();

            GUILayout.Space(5f);
            GUILayout.BeginHorizontal();
            AirlaunchTechLevel carrier = _airlaunchPrep.Grid.Selected;
            GUI.enabled = _airlaunchPrep.Grid.SelectedInRange;
            if (GUILayout.Button(carrier != null ? $"Prep on {carrier.title}" : "Select a carrier"))
            {
                _airlaunchPrep.StartPrep();
                CloseAirlaunchPrepWindow();
            }
            GUI.enabled = true;
            if (GUILayout.Button("Cancel"))
            {
                CloseAirlaunchPrepWindow();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            if (!Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
                GUI.DragWindow();
            ClampWindow(ref _airlaunchPrepWindowPosition, strict: true);
        }

        #endregion

        #region Launch window

        private static void SetAirlaunchStrings(bool all)
        {
            AirlaunchParams airlaunchParams = _airlaunchLaunch.Params;
            _sKscDistance = (airlaunchParams.KscDistance / 1000).ToString();
            _sAltitude = airlaunchParams.Altitude.ToString();
            _sVelocity = airlaunchParams.Velocity.ToString();
            if (all)
            {
                _sAzimuth = airlaunchParams.LaunchAzimuth.ToString();
                _sKscAzimuth = airlaunchParams.KscAzimuth.ToString();
            }
        }

        public static void DrawAirlaunchWindow(int windowID)
        {
            switch (_airlaunchLaunch.Refresh())
            {
                case AirlaunchLaunchSetup.RefreshResult.NotMounted:
                    // The window stays open while the build list is usable, so the vessel can get unmounted or scrapped meanwhile
                    CloseAirlaunchWindow();
                    return;
                case AirlaunchLaunchSetup.RefreshResult.Reset:
                    SetAirlaunchStrings(true);
                    _airlaunchWindowPosition.width = _airlaunchLaunch.IsSim ? SimAirlaunchWindowWidth : RealAirlaunchWindowWidth;
                    _airlaunchWindowPosition.height = 1;
                    break;
            }

            bool isSim = _airlaunchLaunch.IsSim;
            AirlaunchParams airlaunchParams = _airlaunchLaunch.Params;

            GUILayout.BeginVertical();

            if (isSim)
            {
                // Sims have no prep step: pick the carrier, release speed and altitude here
                DrawSupersededToggle(true);
                DrawCarrierGrid(_airlaunchLaunch.SimGrid, _simGridInput, AirlaunchLaunchSetup.GetSimCarriers(), null);
                GUILayout.Space(5f);
                _airlaunchLaunch.ApplySimCarrier();
                _sVelocity = _simGridInput.VelocityText;
                _sAltitude = _simGridInput.AltitudeText;
            }
            else
            {
                GUILayout.Label($"Carrier aircraft: {airlaunchParams.Carrier?.title ?? "none"}");
            }

            DrawNumericField("Distance from Space Center:", ref _sKscDistance, "km");
            DrawNumericField("Azimuth from Space Center:", ref _sKscAzimuth, "°");
            DrawNumericField("Launch azimuth:", ref _sAzimuth, "°");
            if (!isSim)
            {
                AirlaunchTechLevel carrier = airlaunchParams.Carrier;
                DrawNumericField(carrier != null ? $"Release speed ({carrier.MinVelocity:0} - {carrier.MaxVelocity:0} m/s):" : "Release speed:", ref _sVelocity, "m/s");
                DrawNumericField(carrier != null ? $"Release altitude ({carrier.MinAltitude:0} - {carrier.MaxAltitude:0} m):" : "Release altitude:", ref _sAltitude, "m");
            }

            try
            {
                airlaunchParams.LaunchAzimuth = double.Parse(_sAzimuth);
                airlaunchParams.KscDistance = double.Parse(_sKscDistance) * 1000;
                airlaunchParams.KscAzimuth = double.Parse(_sKscAzimuth);
                airlaunchParams.Altitude = double.Parse(_sAltitude);
                airlaunchParams.Velocity = double.Parse(_sVelocity);

                airlaunchParams.Validate(out _errorMsg);
            }
            catch
            {
                _errorMsg = "Parsing error";
            }

            GUILayout.Label(_errorMsg ?? string.Empty, GetOrangeTextStyle());

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Launch"))
            {
                HandleLaunch();
            }
            if (!isSim && GUILayout.Button("Max"))
            {
                airlaunchParams.ResetToMax();
                SetAirlaunchStrings(false);
            }
            if (GUILayout.Button("Cancel"))
            {
                CloseAirlaunchWindow();
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();

            if (!Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
                GUI.DragWindow();
            ClampWindow(ref _airlaunchWindowPosition, strict: true);
        }

        /// <summary>
        /// Closes the airlaunch window, drops its parameters and opens Space Center Management.
        /// </summary>
        public static void CloseAirlaunchWindow()
        {
            _centralWindowPosition.width = 150;
            _centralWindowPosition.x = (Screen.width - 150) / 2;
            GUIStates.ShowAirlaunch = false;
            GUIStates.ShowBuildList = true;
            _errorMsg = null;
            _airlaunchLaunch.Clear(); // re-init on next open so a stale carrier isn't reused
        }

        private static void HandleLaunch()
        {
            _errorMsg = LaunchAirlaunch();
        }

        /// <summary>
        /// Starts the airlaunch with the current parameters: at once in a simulation, otherwise through the crew windows
        /// for a crewable vessel or straight away. Returns why it couldn't start, or null.
        /// </summary>
        public static string LaunchAirlaunch()
        {
            string errorMsg = null;
            try
            {
                AirlaunchParams.LaunchResult result = _airlaunchLaunch.PrepareLaunch(out errorMsg);
                if (result == AirlaunchParams.LaunchResult.SimAirlaunchStarted)
                {
                    ToggleVisibility(false);
                }
                else if (result == AirlaunchParams.LaunchResult.ReadyForLaunch)
                {
                    VesselProject b = SpaceCenterManagement.Instance.LaunchedVessel;
                    if (!b.IsCrewable())
                    {
                        b.Launch();
                    }
                    else
                    {
                        GUIStates.ShowAirlaunch = false;
                        SpaceCenterManagement.ToolbarControl?.SetFalse();
                        _centralWindowPosition.height = 1;
                        AssignInitialCrew();
                        GUIStates.ShowShipRoster = true;
                    }
                }
            }
            catch (Exception ex)
            {
                errorMsg = ex.Message;
                Debug.LogException(ex);
            }
            return errorMsg;
        }

        #endregion
    }
}
