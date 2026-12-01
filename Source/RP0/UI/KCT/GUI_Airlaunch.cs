using System;
using System.Collections.Generic;
using UniLinq;
using UnityEngine;
using FitResult = RP0.AirlaunchTechLevel.FitResult;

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

        private static bool _showSuperseded;
        private static bool _showSupersededPending;   // toggle value, applied on the next Layout event so Layout and Repaint draw the same rows

        // Launch window
        private static string _sKscDistance = "500";
        private static string _sKscAzimuth = "90";
        private static string _sAltitude = "10000";
        private static string _sAzimuth = "270";
        private static string _sVelocity = "180";
        private static string _sDropAngle = "0";
        private static string _errorMsg;
        private static AirlaunchParams _airlaunchParams;
        private static string _airlaunchParamsKey;
        private static readonly CarrierGridState _simGrid = new CarrierGridState();

        // Prep window
        private static VesselProject _airlaunchPrepVessel;
        private static readonly CarrierGridState _prepGrid = new CarrierGridState();
        private static readonly List<CarrierPurchase> _airlaunchPurchases = new List<CarrierPurchase>();

        /// <summary>
        /// Input state of a carrier grid: the vessel to lift, the selected carrier and the entered release speed/altitude.
        /// </summary>
        private class CarrierGridState
        {
            public double VesselMass;
            public Vector3 VesselSize;
            public AirlaunchTechLevel Selected;
            public string VelocityText = string.Empty, AltitudeText = string.Empty;
            public double Velocity, Altitude;
            public bool ParseOk;

            public FitResult CheckFit(AirlaunchTechLevel c) => c.CheckFit(VesselMass, VesselSize);

            public List<AirlaunchTechLevel> GetFitting(IEnumerable<AirlaunchTechLevel> carriers) => carriers.Where(c => CheckFit(c) == FitResult.Fits).ToList();

            public bool SelectedInRange => Selected != null && ParseOk && Selected.EnvelopeContains(Velocity, Altitude);

            /// <summary>
            /// Selects the preferred carrier if it can lift the vessel, otherwise the first one that can,
            /// and fills in that carrier's max speed and altitude.
            /// </summary>
            public void Select(IEnumerable<AirlaunchTechLevel> carriers, AirlaunchTechLevel preferred)
            {
                List<AirlaunchTechLevel> fitting = GetFitting(carriers);
                Selected = fitting.Contains(preferred) ? preferred : fitting.FirstOrDefault();
                Velocity = Selected?.MaxVelocity ?? 0d;
                Altitude = Selected?.MaxAltitude ?? 0d;
                VelocityText = Velocity.ToString("0");
                AltitudeText = Altitude.ToString("0");
                ParseOk = true;
            }
        }

        /// <summary>
        /// A researched carrier that can lift the prep vessel but hasn't been bought, priced after strategies and unlock credit.
        /// </summary>
        private class CarrierPurchase
        {
            public readonly AirlaunchTechLevel Carrier;
            public readonly GUIContent Button;
            public readonly bool CanAfford;

            public CarrierPurchase(AirlaunchTechLevel carrier)
            {
                Carrier = carrier;
                UnlockCreditHandler.Instance.GetPrePostCostAndAffordability(carrier.PurchaseCost, TransactionReasonsRP0.PartOrUpgradeUnlock,
                    out double preCreditCost, out double postCreditCost, out double credit, out CanAfford);

                string text;
                if (postCreditCost > 0d && credit > 0d)
                    text = $"Buy √{postCreditCost:N0} + unlock credit";
                else if (postCreditCost > 0d)
                    text = $"Buy √{postCreditCost:N0}";
                else if (credit > 0d)
                    text = $"Buy ({credit:N0} unlock credit)";
                else
                    text = "Unlock (free)";

                string tooltip = credit > 0d ? $"Spending {credit:N0} unlock credit\n(Base cost √{preCreditCost:N0})"
                                             : $"Base cost √{preCreditCost:N0}";
                if (!CanAfford)
                    tooltip = "Not enough funds\n" + tooltip;
                Button = new GUIContent(text, tooltip);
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
        /// Toggle to also list carriers superseded by a better one (e.g. launch on the cheaper B-50 once the NB-52 is bought).
        /// Only shown when there is something to reveal.
        /// </summary>
        private static void DrawSupersededToggle(bool forSim)
        {
            if (AirlaunchTechLevel.GetAvailable(forSim, true).Count == AirlaunchTechLevel.GetAvailable(forSim).Count)
                return;
            if (Event.current.type == EventType.Layout && _showSupersededPending != _showSuperseded)
            {
                _showSuperseded = _showSupersededPending;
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
        /// <param name="prepVessel">Vessel to show prep cost and time for, or null to hide those columns (sims)</param>
        private static void DrawCarrierGrid(CarrierGridState s, IReadOnlyList<AirlaunchTechLevel> carriers, VesselProject prepVessel)
        {
            List<AirlaunchTechLevel> fitting = s.GetFitting(carriers);
            // The list changes when a carrier is bought or superseded ones are hidden
            if (!fitting.Contains(s.Selected))
                s.Select(fitting, null);

            if (fitting.Count == 0)
            {
                GUILayout.Label("None of your carrier aircraft can lift this vessel.", GetLabelStyleYellow());
            }
            else
            {
                bool velocityOk = double.TryParse(s.VelocityText, out s.Velocity);
                bool altitudeOk = double.TryParse(s.AltitudeText, out s.Altitude);
                s.ParseOk = velocityOk && altitudeOk;

                // Each range only counts carriers that can also reach the other entered value
                var forSpeed = altitudeOk ? fitting.Where(c => s.Altitude >= c.MinAltitude && s.Altitude <= c.MaxAltitude).ToList() : fitting;
                var forAltitude = velocityOk ? fitting.Where(c => s.Velocity >= c.MinVelocity && s.Velocity <= c.MaxVelocity).ToList() : fitting;
                string speedRange = forSpeed.Count > 0 ? $"{forSpeed.Min(c => c.MinVelocity):0} - {forSpeed.Max(c => c.MaxVelocity):0} m/s" : "none at this altitude";
                string altitudeRange = forAltitude.Count > 0 ? $"{forAltitude.Min(c => c.MinAltitude):0} - {forAltitude.Max(c => c.MaxAltitude):0} m" : "none at this speed";

                DrawReleaseInputs(s, speedRange, altitudeRange, isFilter: prepVessel != null);
                GUILayout.Space(5f);

                DrawCarrierTableHeader(withPrepColumns: prepVessel != null);
                foreach (AirlaunchTechLevel c in fitting)
                {
                    bool inRange = s.ParseOk && c.EnvelopeContains(s.Velocity, s.Altitude);
                    GUILayout.BeginHorizontal();
                    // Toggle drawn as a button: the selected carrier shows as pressed.
                    // Out of range carriers stay selected while typing; only the action buttons are disabled.
                    GUI.enabled = inRange;
                    if (GUILayout.Toggle(c == s.Selected, new GUIContent(c.title + c.SimAvailabilityTag, inRange ? null : "Entered speed or altitude is outside this carrier's range"),
                                         GUI.skin.button, GUILayout.Width(CarrierColWidth)))
                        s.Selected = c;
                    GUI.enabled = true;
                    DrawCarrierLimits(c);
                    if (prepVessel != null)
                    {
                        var prep = new ReconRolloutProject(prepVessel, ReconRolloutProject.RolloutReconType.AirlaunchMount, prepVessel.shipID.ToString(), carrier: c);
                        GUILayout.Label($"√{-CurrencyUtils.Funds(TransactionReasonsRP0.AirLaunchRollout, -prep.cost):N0}", GUILayout.Width(CostColWidth));
                        GUILayout.Label(RP0DTUtils.GetColonFormattedTime(prep.GetTimeLeft()), GUILayout.Width(TimeColWidth));
                    }
                    GUILayout.EndHorizontal();
                }
            }

            string tooLarge = string.Join(", ", carriers.Where(c => s.CheckFit(c) == FitResult.TooLarge).Select(c => c.title));
            string tooHeavy = string.Join(", ", carriers.Where(c => s.CheckFit(c) == FitResult.TooHeavy).Select(c => c.title));
            if (tooLarge.Length > 0 || tooHeavy.Length > 0)
                GUILayout.Space(5f);
            if (tooLarge.Length > 0)
                GUILayout.Label($"Vessel too large for: {tooLarge}");
            if (tooHeavy.Length > 0)
                GUILayout.Label($"Vessel too heavy for: {tooHeavy}");
        }

        /// <param name="isFilter">Prep window: the values only filter the carriers, the actual release values are entered at launch</param>
        private static void DrawReleaseInputs(CarrierGridState s, string speedRange, string altitudeRange, bool isFilter)
        {
            if (isFilter)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Filter carriers", GetBoldLabelStyle(), GUILayout.ExpandWidth(false));
                GUILayout.Label("(the exact release speed and altitude are set at launch)");
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                DrawCompactNumericField($"Speed ({speedRange}):", ref s.VelocityText, "m/s");
                GUILayout.Space(20f);
                DrawCompactNumericField($"Altitude ({altitudeRange}):", ref s.AltitudeText, "m");
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            else
            {
                DrawNumericField($"Release speed ({speedRange}):", ref s.VelocityText, "m/s");
                DrawNumericField($"Release altitude ({altitudeRange}):", ref s.AltitudeText, "m");
            }
            if (!s.ParseOk)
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
            VesselProject vessel = SpaceCenterManagement.Instance.EditorVessel;
            if (vessel == null || EditorDriver.editorFacility != EditorFacility.SPH)
            {
                GUIStates.ShowAirlaunchCapability = false;
                return;
            }
            GUILayout.BeginVertical();
            DrawSupersededToggle(false);
            IReadOnlyList<AirlaunchTechLevel> carriers = AirlaunchTechLevel.GetAvailable(false, _showSuperseded);
            var fitting = carriers.Where(c => c.CheckFit(vessel) == FitResult.Fits).ToList();
            Vector3 size = vessel.GetShipSize();
            GUILayout.Label($"Vessel: {vessel.GetTotalMass():0.#} t, {size.x:0.#} x {size.y:0.#} x {size.z:0.#} m");
            GUILayout.Space(5f);

            if (carriers.Count == 0)
            {
                GUILayout.Label("No carrier aircraft unlocked yet.");
            }
            else
            {
                GUILayout.Label("Can launch on:", GetBoldLabelStyle());
                if (fitting.Count == 0)
                {
                    AirlaunchTechLevel needed = AirlaunchTechLevel.GetFirstFittingConfig(vessel);
                    GUILayout.Label(needed != null ? $"None. Needs {needed.UnlockHint}" : "None. No carrier aircraft can lift this vessel.",
                                    GetLabelStyleYellow());
                }
                else
                {
                    DrawCarrierTableHeader(withPrepColumns: false);
                    foreach (AirlaunchTechLevel c in fitting)
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label(c.title, GUILayout.Width(CarrierColWidth));
                        DrawCarrierLimits(c);
                        GUILayout.EndHorizontal();
                    }
                }

                var notFitting = carriers.Where(c => !fitting.Contains(c)).ToList();
                if (notFitting.Count > 0)
                {
                    GUILayout.Space(5f);
                    GUILayout.Label("Can't launch on:", GetBoldLabelStyle());
                    foreach (AirlaunchTechLevel c in notFitting)
                    {
                        c.CanLaunchVessel(vessel, out string reason);
                        GUILayout.BeginHorizontal();
                        GUILayout.Label(c.title, GUILayout.Width(CarrierColWidth));
                        GUILayout.Label(reason);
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

        /// <summary>
        /// Cheapest purchased carrier that can lift the vessel, out of the carriers the prep window lists.
        /// </summary>
        private static AirlaunchTechLevel GetCheapestFittingCarrier(VesselProject b) =>
            AirlaunchTechLevel.GetAvailable(false, _showSuperseded).Where(c => c.CheckFit(b) == FitResult.Fits).OrderBy(c => c.CostMultiplier).FirstOrDefault();

        public static void OpenAirlaunchPrepWindow(VesselProject b)
        {
            _airlaunchPrepVessel = b;
            _prepGrid.VesselMass = b.GetTotalMass();
            _prepGrid.VesselSize = b.GetShipSize();
            // Pre-select the carrier the build list priced
            _prepGrid.Select(AirlaunchTechLevel.GetAvailable(false, _showSuperseded), GetCheapestFittingCarrier(b));
            RefreshCarrierPurchases();
            ShrinkAirlaunchWindows();
            GUIStates.ShowAirlaunchPrep = true;
        }

        /// <summary>
        /// Prices the carriers the player can buy for the prep vessel. Called on open and after buying a carrier.
        /// </summary>
        private static void RefreshCarrierPurchases()
        {
            _airlaunchPurchases.Clear();
            foreach (AirlaunchTechLevel c in AirlaunchTechLevel.GetPurchasable())
            {
                if (_prepGrid.CheckFit(c) == FitResult.Fits)
                    _airlaunchPurchases.Add(new CarrierPurchase(c));
            }
        }

        private static void CloseAirlaunchPrepWindow()
        {
            GUIStates.ShowAirlaunchPrep = false;
            _airlaunchPrepVessel = null;
            _airlaunchPurchases.Clear();
        }

        private static void DrawCarrierPurchaseSection()
        {
            if (_airlaunchPurchases.Count == 0)
                return;

            GUILayout.Space(5f);
            GUILayout.Label("Purchase carrier:", GetBoldLabelStyle());
            bool bought = false;
            foreach (CarrierPurchase p in _airlaunchPurchases)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(p.Carrier.title, GUILayout.Width(CarrierColWidth));
                DrawCarrierLimits(p.Carrier);
                GUI.enabled = p.CanAfford;
                if (GUILayout.Button(p.Button, GUILayout.Width(BuyButtonWidth)) && p.Carrier.Purchase())
                    bought = true;
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }

            // Not inside the loop, which iterates the list being refreshed
            if (bought)
            {
                RefreshCarrierPurchases();
                ShrinkAirlaunchWindows();
            }
        }

        public static void DrawAirlaunchPrepWindow(int windowID)
        {
            VesselProject b = _airlaunchPrepVessel;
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
            DrawCarrierGrid(_prepGrid, AirlaunchTechLevel.GetAvailable(false, _showSuperseded), b);
            DrawCarrierPurchaseSection();

            GUILayout.Space(5f);
            GUILayout.BeginHorizontal();
            AirlaunchTechLevel carrier = _prepGrid.Selected;
            GUI.enabled = _prepGrid.SelectedInRange;
            if (GUILayout.Button(carrier != null ? $"Prep on {carrier.title}" : "Select a carrier"))
            {
                string vpID = b.shipID.ToString();
                // Re-check in case the vessel got prepped, scrapped or moved while the window was open
                if (b.LC != null && b.LC.Warehouse.Contains(b) && !b.LC.Recon_Rollout.Exists(r => r.associatedID == vpID))
                {
                    b.LC.Recon_Rollout.Add(new ReconRolloutProject(b, ReconRolloutProject.RolloutReconType.AirlaunchMount, vpID, carrier: carrier)
                    {
                        airlaunchVelocity = _prepGrid.Velocity,
                        airlaunchAltitude = _prepGrid.Altitude
                    });
                }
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

        private static void ResetToMax()
        {
            AirlaunchTechLevel lvl = _airlaunchParams.Carrier;
            if (lvl != null)
            {
                _airlaunchParams.KscDistance = lvl.MaxKscDistance;
                _airlaunchParams.Altitude = lvl.MaxAltitude;
                _airlaunchParams.Velocity = lvl.MaxVelocity;
            }
        }

        /// <param name="mount">Completed mount project of the vessel, or null for sims</param>
        private static void InitAirlaunchParams(ReconRolloutProject mount)
        {
            _airlaunchParams = new AirlaunchParams(SpaceCenterManagement.Instance.AirlaunchParams);

            if (mount == null)
            {
                // Sims have no prep step: start on the last used carrier if it can lift this vessel
                SimulationParams simParams = SpaceCenterManagement.Instance.SimulationParams;
                _simGrid.VesselMass = simParams.VesselMass;
                _simGrid.VesselSize = simParams.VesselSize;
                _simGrid.Select(AirlaunchTechLevel.GetAvailable(true, _showSuperseded), _airlaunchParams.Carrier);
                _airlaunchParams.CarrierName = _simGrid.Selected?.name ?? string.Empty;
            }
            else
            {
                // Start from the carrier, speed and altitude chosen at prep time
                _airlaunchParams.CarrierName = mount.airlaunchCarrier;
                _airlaunchParams.Velocity = mount.airlaunchVelocity;
                _airlaunchParams.Altitude = mount.airlaunchAltitude;
            }
            // Keep the last used distance
            if (_airlaunchParams.KscDistance <= 0)
                _airlaunchParams.KscDistance = _airlaunchParams.Carrier?.MaxKscDistance ?? 0d;
            if (_airlaunchParams.Carrier != null)
                _airlaunchParams.DropAngle = _airlaunchParams.Carrier.ClampDropAngle(_airlaunchParams.DropAngle);

            SetAirlaunchStrings(true);
        }

        private static void SetAirlaunchStrings(bool all)
        {
            _sKscDistance = (_airlaunchParams.KscDistance / 1000).ToString();
            _sAltitude = _airlaunchParams.Altitude.ToString();
            _sVelocity = _airlaunchParams.Velocity.ToString();
            if (all)
            {
                _sAzimuth = _airlaunchParams.LaunchAzimuth.ToString();
                _sDropAngle = _airlaunchParams.DropAngle.ToString();
                _sKscAzimuth = _airlaunchParams.KscAzimuth.ToString();
            }
        }

        public static void DrawAirlaunchWindow(int windowID)
        {
            bool isSim = SpaceCenterManagement.Instance.IsSimulatedFlight;
            ReconRolloutProject mount = null;
            if (!isSim)
            {
                VesselProject vessel = SpaceCenterManagement.Instance.LaunchedVessel;
                string vpID = vessel.shipID.ToString();
                mount = vessel.LC?.Recon_Rollout.Find(r => r.associatedID == vpID && r.RRType == ReconRolloutProject.RolloutReconType.AirlaunchMount);
                // The window stays open while the build list is usable, so the vessel can get unmounted or scrapped meanwhile
                if (mount == null || !mount.IsComplete())
                {
                    CloseAirlaunchWindow();
                    return;
                }
            }

            // Re-initialize when switching between sim and real launches, between vessels or carriers, so a stale carrier isn't reused.
            string paramsKey = isSim ? "sim" + FlightGlobals.ActiveVessel?.id : mount.associatedID + "|" + mount.airlaunchCarrier;
            if (_airlaunchParams == null || _airlaunchParamsKey != paramsKey)
            {
                _airlaunchParamsKey = paramsKey;
                InitAirlaunchParams(mount);
                _airlaunchWindowPosition.width = isSim ? SimAirlaunchWindowWidth : RealAirlaunchWindowWidth;
                _airlaunchWindowPosition.height = 1;
            }

            GUILayout.BeginVertical();

            if (isSim)
            {
                // Sims have no prep step: pick the carrier, release speed and altitude here
                DrawSupersededToggle(true);
                DrawCarrierGrid(_simGrid, AirlaunchTechLevel.GetAvailable(true, _showSuperseded), null);
                GUILayout.Space(5f);
                _airlaunchParams.CarrierName = _simGrid.Selected?.name ?? string.Empty;
                _sVelocity = _simGrid.VelocityText;
                _sAltitude = _simGrid.AltitudeText;
            }
            else
            {
                GUILayout.Label($"Carrier aircraft: {_airlaunchParams.Carrier?.title ?? "none"}");
            }

            DrawNumericField("Distance from Space Center:", ref _sKscDistance, "km");
            DrawNumericField("Azimuth from Space Center:", ref _sKscAzimuth, "°");
            DrawNumericField("Launch azimuth:", ref _sAzimuth, "°");
            if (!isSim)
            {
                AirlaunchTechLevel carrier = _airlaunchParams.Carrier;
                DrawNumericField(carrier != null ? $"Release speed ({carrier.MinVelocity:0} - {carrier.MaxVelocity:0} m/s):" : "Release speed:", ref _sVelocity, "m/s");
                DrawNumericField(carrier != null ? $"Release altitude ({carrier.MinAltitude:0} - {carrier.MaxAltitude:0} m):" : "Release altitude:", ref _sAltitude, "m");
            }
            AirlaunchTechLevel angleCarrier = _airlaunchParams.Carrier;
            if (angleCarrier != null && angleCarrier.HasNoticeableDropAngle)
                DrawNumericField($"{(angleCarrier.ParachuteDrop ? "Pitch under parachute" : "Release angle")} ({angleCarrier.MinDropAngle:0.#} to {angleCarrier.MaxDropAngle:0.#}°):", ref _sDropAngle, "°");
            else
                _sDropAngle = "0";

            try
            {
                _airlaunchParams.LaunchAzimuth = double.Parse(_sAzimuth);
                _airlaunchParams.DropAngle = double.Parse(_sDropAngle);
                _airlaunchParams.KscDistance = double.Parse(_sKscDistance) * 1000;
                _airlaunchParams.KscAzimuth = double.Parse(_sKscAzimuth);
                _airlaunchParams.Altitude = double.Parse(_sAltitude);
                _airlaunchParams.Velocity = double.Parse(_sVelocity);

                _airlaunchParams.Validate(out _errorMsg);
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
                ResetToMax();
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

        private static void CloseAirlaunchWindow()
        {
            _centralWindowPosition.width = 150;
            _centralWindowPosition.x = (Screen.width - 150) / 2;
            GUIStates.ShowAirlaunch = false;
            GUIStates.ShowBuildList = true;
            _errorMsg = null;
            _airlaunchParams = null; // re-init on next open so a stale carrier isn't reused
        }

        private static void HandleLaunch()
        {
            try
            {
                bool isSim = SpaceCenterManagement.Instance.IsSimulatedFlight;
                _airlaunchParams.KCTVesselId = isSim ? FlightGlobals.ActiveVessel.id : SpaceCenterManagement.Instance.LaunchedVessel.shipID;

                // Mass and size were checked when picking the carrier: at prep time, or in the sim carrier grid
                bool valid = _airlaunchParams.Validate(out _errorMsg);
                if (valid)
                {
                    _errorMsg = null;
                    if (isSim)
                    {
                        var kct = SpaceCenterManagement.Instance;
                        kct.StartCoroutine(AirlaunchUtils.DoAirlaunchRoutine(_airlaunchParams, _airlaunchParams.KCTVesselId, skipCountdown: true));
                        ToggleVisibility(false);
                        return;
                    }

                    SpaceCenterManagement.Instance.AirlaunchParams = _airlaunchParams;
                    _airlaunchParams = null;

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
                _errorMsg = ex.Message;
                Debug.LogException(ex);
            }
        }

        #endregion
    }
}
