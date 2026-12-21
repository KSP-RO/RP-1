using System;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using TMPro;
using UnityEngine;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// Simulation Configuration, in the editor: where and when the simulation of the vessel starts, then starts it. Opened
    /// by Simulate in Integration Info.
    /// </summary>
    public class SimConfigView : RP1View
    {
        private const float Width = 380;
        private const float FieldWidth = 110;

        private static readonly string[] ModeLabels = { "Circular", "Elliptical", "Hyperbolic" };
        private const string TimeFormats = "Valid formats: \"1y 2d 3h 4m 5s\" and \"31719845\".";
        private const string DateFormats = "Valid formats: \"1y 2d 3h 4m 5s\", \"31719845\", and \"1960-12-31 23:59:59\".";

        private string[] _bodyNames, _bodyGroups, _originNames;
        private int _builtShape;
        private string _problem = "";
        private string _kacText = "", _kacAlarm, _kacDeparts;

        // texts shown, made again only when their numbers change
        private string _altitudes = "", _level = "", _facilityLevel = "";
        private CelestialBody _altitudesBody;
        private int _shownLevel = -1, _shownFacilityLevel = -1;

        private static SimulationParams Params => SimulationSetup.GetParams();

        protected override string Title => "Simulation Configuration";
        protected override float MinWidth => Width;
        protected override string AgentName => "RP0.SimConfig";
        protected override Vector2 DefaultPosition => new Vector2(Screen.width / 2f - 190, Screen.height / 4f);

        /// <summary>Open with the legacy window, while the new UI is on. Closing it cancels the simulation.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.GUIStates.ShowSimConfig;
            set
            {
                if (!value && IsOpen)
                    KCT_GUI.CancelSimulationConfig();
            }
        }

        public override bool AvailableInScene =>
            HighLogic.LoadedSceneIsEditor && EditorLogic.fetch?.ship != null && SpaceCenterManagement.Instance != null &&
            SCMSaveSettings.Instance?.Enabled == true && !Milestones.NewspaperUI.IsOpen;

        protected override void BuildContents(KodeWindow w)
        {
            SimulationParams p = Params;
            p.UpdateStartInOrbit();
            _builtShape = Shape(p);
            BuildBodyNames();
            RefreshTexts(p);
            UIObject root = w.Root;
            bool hyperbolic = p.SimOrbitMode == SimOrbitMode.Hyperbolic;

            Layout bodyRow = KodeWindow.Row(root);
            KodeWindow.Label(bodyRow, hyperbolic ? "Target body" : "Body");
            BodyBox(w, bodyRow, () => IndexOfBody(p.SimulationBody), i => p.SimulationBody = SimulationForm.Bodies[i], false, "body");

            w.SwitchRow(root, "Start in orbit", () => p.SimulateInOrbit, p.SetStartInOrbit);

            if (p.UpdateStartInOrbit())
                OrbitSection(w, root, p);
            if (p.SimulateInOrbit)
                PlacementSection(w, root, p);

            TimeSection(w, root, hyperbolic);
            GroundStation(w, root, p);

            if (SimulationSetup.CanTogglePartFailures)
                w.CheckBox(root, "Enable part failures (TestFlight or TestLite)", () => !p.DisableFailures, v => p.DisableFailures = !v, null, "failures");

            // why the last Simulate or KAC load did nothing, until the next one
            UIText problem = w.Wrap(w.BoundLabel(root, () => _problem, true));
            KodeWindow.ToneText(problem, Tone.Bad);
            w.Visible(KodeWindow.CellOf(problem), () => _problem.Length > 0);

            Layout buttons = KodeWindow.Row(root);
            KodeWindow.FlexibleSpace(buttons);
            UIButton simulate = KodeWindow.Button(buttons, "Simulate", Simulate, ButtonRole.Primary);
            KodeWindow.NameButton(simulate, "simulate");
            Tooltips.Add(simulate.gameObject, "Start the simulation. Nothing done in it is kept.");
            UIButton cancel = KodeWindow.Button(buttons, "Cancel", () => IsOpen = false);
            KodeWindow.NameButton(cancel, "cancel");
            Tooltips.Add(cancel.gameObject, "Close without simulating");
        }

        private void OrbitSection(KodeWindow w, UIObject root, SimulationParams p)
        {
            w.Segmented(root, ModeLabels, () => (int)p.SimOrbitMode, i => SimulationForm.SetOrbitMode(p, (SimOrbitMode)i), ChoiceStyle.Joined, "Orbit");
            KodeWindow.PropertyGrid g = w.Properties(root);
            switch (p.SimOrbitMode)
            {
                case SimOrbitMode.Circular:
                    NumberField(g, "Orbit altitude", () => SimulationForm.OrbitAltitude, s => SimulationForm.OrbitAltitude = s, "km");
                    Note(w, root, () => _altitudes);
                    break;
                case SimOrbitMode.Elliptical:
                    NumberField(g, "Periapsis", () => SimulationForm.OrbitPe, s => SimulationForm.OrbitPe = s, "km");
                    NumberField(g, "Apoapsis", () => SimulationForm.OrbitAp, s => SimulationForm.OrbitAp = s, "km");
                    break;
                default:
                    HyperbolicSection(w, root, g, p);
                    break;
            }
        }

        private void HyperbolicSection(KodeWindow w, UIObject root, KodeWindow.PropertyGrid g, SimulationParams p)
        {
            Layout originRow = KodeWindow.Row(root);
            KodeWindow.Label(originRow, "Origin body");
            BodyBox(w, originRow, () => p.SimOriginBody == null ? 0 : IndexOfBody(p.SimOriginBody) + 1,
                i => p.SimOriginBody = i == 0 ? null : SimulationForm.Bodies[i - 1], true, "origin");

            UIButton kac = KodeWindow.Button(root, "Load from KAC alarm", () =>
            {
                _problem = SimulationForm.LoadKacWindow(p) ? "" : "Couldn't read departure/transfer time from the KAC alarm; enter those manually.";
            }, true);
            KodeWindow.NameButton(kac, "kac");
            BindText(w, kac, () => _kacText);
            Tooltips.Add(kac.gameObject, "Fill origin, departure date, transfer time, insertion ΔV and periapsis from the matching Kerbal Alarm Clock transfer-window alarm.");
            w.Visible(kac.gameObject, () => SimulationForm.RefreshKacWindow(p));

            g = w.Properties(root);
            Layout transfer = g.Field("Transfer time", () => SimulationForm.HypTransferTime, s => SimulationForm.HypTransferTime = s, FieldWidth, null,
                () => SimulationForm.IsDurationOrBlank(SimulationForm.HypTransferTime), FieldKind.Text);
            Tooltips.Add(transfer.gameObject, "Heliocentric transfer duration from the origin body (TWP arrival date − departure date). Used to solve the arrival v∞ direction that orients the approach plane. Accepts \"180d\", \"1y 2d 3h\", or plain seconds.");
            Layout dv = NumberField(g, "Insertion ΔV", () => SimulationForm.HypInsertionDV, s => SimulationForm.HypInsertionDV = s, "m/s");
            Tooltips.Add(dv.gameObject, "Insertion / capture ΔV at the target body from a transfer-window planner. Should match the periapsis altitude TWP assumed.");
            NumberField(g, "Periapsis altitude", () => SimulationForm.HypPeAlt, s => SimulationForm.HypPeAlt = s, "km");
        }

        private static void PlacementSection(KodeWindow w, UIObject root, SimulationParams p)
        {
            bool hyperbolic = p.SimOrbitMode == SimOrbitMode.Hyperbolic;
            KodeWindow.PropertyGrid g = w.Properties(root);
            Layout delay = g.Field("Delay", () => SimulationForm.Delay, s => SimulationForm.Delay = s, FieldWidth, "s",
                () => SimulationForm.IsWholeNumberOrBlank(SimulationForm.Delay));
            Tooltips.Add(delay.gameObject, "Seconds to wait after the launch before the vessel is put in orbit");

            string approach = hyperbolic ? "Leave blank to derive from the transfer." : null;
            Layout inc = NumberField(g, "Inclination", () => SimulationForm.Inclination, s => SimulationForm.Inclination = s, "°");
            Layout lan = NumberField(g, "LAN", () => SimulationForm.LAN, s => SimulationForm.LAN = s, "°");
            if (approach != null)
            {
                Tooltips.Add(inc.gameObject, approach);
                Tooltips.Add(lan.gameObject, approach);
            }

            if (hyperbolic)
            {
                Layout tpe = g.Field("Time to periapsis", () => SimulationForm.HypTimeToPe, s => SimulationForm.HypTimeToPe = s, FieldWidth, null,
                    () => SimulationForm.IsDurationOrBlank(SimulationForm.HypTimeToPe), FieldKind.Text);
                Tooltips.Add(tpe.gameObject, "Seconds before periapsis at which to place the vessel. Accepts \"3h\", \"1d 2h\", or plain seconds. 0 = at periapsis. Blank: the earliest point in the sphere of influence.");
            }
            else
            {
                NumberField(g, "Mean anomaly", () => SimulationForm.MeanAnomaly, s => SimulationForm.MeanAnomaly = s, "rad");
                NumberField(g, "Argument of periapsis", () => SimulationForm.ArgPe, s => SimulationForm.ArgPe = s, "°");
            }

            Layout autostage = g.Field("Autostage to stage", () => SimulationForm.AutostageTarget, s => SimulationForm.AutostageTarget = s, FieldWidth, null,
                () => SimulationForm.IsWholeNumberOrBlank(SimulationForm.AutostageTarget));
            Tooltips.Add(autostage.gameObject, "Blank disables autostage. Parts in stages above this number will be shed and destroyed at sim start (highlighted red in the editor; retained parts blue).");
        }

        private static void TimeSection(KodeWindow w, UIObject root, bool hyperbolic)
        {
            KodeWindow.PropertyGrid g = w.Properties(root);
            Layout time = g.Field(hyperbolic ? "Departure" : "Time", () => SimulationForm.Time, s => SimulationForm.Time = s, FieldWidth + 40, null,
                () => SimulationForm.IsTimeValid, FieldKind.Text);
            Tooltips.Add(time.gameObject, () => (hyperbolic ? "Departure date (the sim warps to arrival = departure + transfer time). " : "Blank: now. ") +
                (SimulationForm.FromNow ? TimeFormats : DateFormats));
            UnityEngine.UI.Toggle fromNow = w.CheckBox(root, "From now", () => SimulationForm.FromNow, v => SimulationForm.FromNow = v, null, "fromNow");
            Tooltips.Add(fromNow.gameObject, "If selected the game will warp forwards by the entered value. Otherwise the date and time will be set to the entered value.");
        }

        private void GroundStation(KodeWindow w, UIObject root, SimulationParams p)
        {
            Layout r = KodeWindow.Row(root);
            UIText label = KodeWindow.Label(r, "Ground station tech level", true);
            Tooltips.Add(label.gameObject, "RealAntennas ground station tech level used during the simulation. Determined by the Tracking Station level.");
            UIButton down = KodeWindow.IconButton(r, Sprites.ChevronDown, () => p.SetGroundStationTechLevel(p.GroundStationTechLevel - 1));
            KodeWindow.NameButton(down, "groundStation.down");
            Tooltips.Add(down.gameObject, "Lower the ground station tech level");
            UIText level = w.BoundLabel(r, "00", () => _level);
            level.tmpText.alignment = TextAlignmentOptions.Center;
            UIButton up = KodeWindow.IconButton(r, Sprites.ChevronUp, () => p.SetGroundStationTechLevel(p.GroundStationTechLevel + 1));
            KodeWindow.NameButton(up, "groundStation.up");
            Tooltips.Add(up.gameObject, "Raise the ground station tech level");

            UIText facility = w.BoundLabel(root, () => _facilityLevel, true);
            w.ToneText(facility, () => p.IsGroundStationTechLevelFromFacility ? Tone.Dim : Tone.Caution);
        }

        private static Layout NumberField(KodeWindow.PropertyGrid g, string label, Func<string> get, Action<string> set, string unit) =>
            g.Field(label, get, set, FieldWidth, unit, () => SimulationForm.IsNumberOrBlank(get()));

        private static void Note(KodeWindow w, UIObject parent, Func<string> text)
        {
            UIText t = w.Wrap(w.BoundLabel(parent, text, true));
            KodeWindow.ToneText(t, Tone.Dim);
        }

        // ---- bodies ----

        private void BuildBodyNames()
        {
            var bodies = SimulationForm.Bodies;
            _bodyNames = new string[bodies.Count];
            _bodyGroups = new string[bodies.Count];
            _originNames = new string[bodies.Count + 1];
            _originNames[0] = "(none)";
            string planet = null;
            for (int i = 0; i < bodies.Count; i++)
            {
                _bodyNames[i] = bodies[i].bodyName;
                _originNames[i + 1] = _bodyNames[i];
                // a planet and its moons are listed under the planet's name; the star has no group
                if (SimulationForm.DepthOf(i) == 1)
                    planet = bodies[i].bodyName;
                _bodyGroups[i] = SimulationForm.DepthOf(i) == 0 ? null : planet;
            }
        }

        /// <summary>A drop-down of the bodies, grouped by planet, with a filter field for a long list.</summary>
        private ComboBox BodyBox(KodeWindow w, UIObject row, Func<int> get, Action<int> set, bool withNone, string name)
        {
            var box = new ComboBox(w, row, get, set, withNone ? (Func<string[]>)(() => _originNames) : () => _bodyNames, true, null, name)
            {
                Filter = true,
                Group = withNone ? (Func<int, string>)(i => i == 0 ? null : _bodyGroups[i - 1]) : i => _bodyGroups[i],
            };
            return box;
        }

        private static int IndexOfBody(CelestialBody body)
        {
            var bodies = SimulationForm.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i] == body)
                    return i;
            }
            return 0;
        }

        // ---- simulate ----

        private void Simulate()
        {
            SimulationSetup.StartResult result = KCT_GUI.StartSimulation(Params, out bool timeToPeIgnored);
            // the window closes when the simulation starts, so this one is a toast
            if (timeToPeIgnored)
                Toasts.Show("Couldn't parse time to periapsis; using earliest in SOI", ToastSeverity.Warning);

            string problem;
            _problem = "";
            switch (result)
            {
                case SimulationSetup.StartResult.AlreadyInSimulation:
                    Dialogs.Message(Window.Root.gameObject, "Simulation error",
                        "Current save already appears to be a simulation. Starting a simulation inside a simulation isn't allowed.");
                    return;
                case SimulationSetup.StartResult.NoVessel: problem = "Can't simulate without a vessel"; break;
                case SimulationSetup.StartResult.NoOriginBody: problem = "Hyperbolic mode requires an origin body"; break;
                case SimulationSetup.StartResult.InvalidTransferTime: problem = "Enter a positive transfer time"; break;
                case SimulationSetup.StartResult.DateWithFromNow: problem = "Value must be of format \"1y 2d 3h 4m 5s\" or \"31719845\" when \"From now\" is selected."; break;
                case SimulationSetup.StartResult.InvalidTime: problem = "Please enter a valid time value."; break;
                case SimulationSetup.StartResult.BeforeGameStart: problem = "Cannot set time further back than the game start"; break;
                case SimulationSetup.StartResult.BackwardsWithPrincipia: problem = "Going backwards in time isn't allowed with Principia"; break;
                default: return;
            }
            _problem = problem;
        }

        // ---- refresh ----

        protected override void BeforeSync()
        {
            SimulationParams p = Params;
            p.UpdateStartInOrbit();
            if (Shape(p) != _builtShape)
            {
                RebuildRequested = true;
                return;
            }

            if (p.SimulateInOrbit)
                SimulationForm.UpdateAutostagePreview();
            else
                SimulationForm.ClearAutostagePreview();
            RefreshTexts(p);

            if (p.SimOrbitMode == SimOrbitMode.Hyperbolic && SimulationForm.RefreshKacWindow(p) &&
                (SimulationForm.KacWindow.AlarmName != _kacAlarm || SimulationForm.KacDepartsIn != _kacDeparts))
            {
                _kacAlarm = SimulationForm.KacWindow.AlarmName;
                _kacDeparts = SimulationForm.KacDepartsIn;
                _kacText = $"Load from KAC alarm: {_kacAlarm} (in {_kacDeparts})";
            }
        }

        private void RefreshTexts(SimulationParams p)
        {
            if (p.SimulationBody != _altitudesBody)
            {
                _altitudesBody = p.SimulationBody;
                _altitudes = $"Min {SimulationSetup.GetMinOrbitAltitudeKm(p.SimulationBody)} km, max {SimulationSetup.GetMaxOrbitAltitudeKm(p.SimulationBody)} km. Blank: 30 km above the atmosphere.";
            }
            int level = p.GroundStationTechLevel;
            if (level != _shownLevel)
            {
                _shownLevel = level;
                _level = level.ToString();
            }
            int facilityLevel = KCTUtilities.GetRAGroundStationTechLevelFromFacility();
            if (facilityLevel != _shownFacilityLevel)
            {
                _shownFacilityLevel = facilityLevel;
                _facilityLevel = $"The Tracking Station gives tech level {facilityLevel}";
            }
        }

        protected override void OnHidden()
        {
            SimulationForm.ClearAutostagePreview();
            if (!IsOpen)
                _problem = "";
        }

        /// <summary>
        /// A number for the sections built, after <see cref="SimulationParams.UpdateStartInOrbit"/>: it changes when the orbit
        /// sections appear or go, or the orbit mode changes.
        /// </summary>
        private static int Shape(SimulationParams p) => (int)p.SimOrbitMode * 2 + (p.SimulateInOrbit ? 1 : 0);
    }
}
