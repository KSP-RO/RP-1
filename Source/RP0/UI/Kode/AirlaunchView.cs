using System.Globalization;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using UnityEngine;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// Airlaunch: where and how the carrier aircraft releases the vessel. For a real launch the carrier was chosen at prep
    /// time; in a simulation it is picked here.
    /// </summary>
    public class AirlaunchView : RP1View
    {
        private const float RefreshInterval = 0.25f;
        private const float FieldWidth = 70;

        private static readonly NumberRange Positive = new NumberRange { Min = 0 };
        private static readonly NumberRange Azimuth = new NumberRange { Min = 0, Max = 359.999 };

        private readonly CarrierGridPanel _simGrid = new CarrierGridPanel(KCT_GUI.AirlaunchLaunch.SimGrid, AirlaunchLaunchSetup.GetSimCarriers, null);
        private float _nextRefresh;
        private int _builtShape;
        private bool _builtSim, _hasSuperseded, _reset;
        private string _error = "", _carrier = "", _allowed = "";

        protected override string Title => "Airlaunch";
        protected override float MinWidth => 420;
        protected override string AgentName => "RP0.Airlaunch";
        protected override Vector2 DefaultPosition => new Vector2(Screen.width / 2f - 250, Screen.height / 4f);

        private static AirlaunchLaunchSetup Setup => KCT_GUI.AirlaunchLaunch;
        private static AirlaunchParams Params => Setup.Params;

        /// <summary>Open with the legacy Airlaunch window, while the new UI is on. Closing it cancels the launch.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.GUIStates.ShowAirlaunch && !KCT_GUI.GUIStates.ShowClearLaunch;
            set
            {
                if (!value && IsOpen)
                    KCT_GUI.CloseAirlaunchWindow();
            }
        }

        /// <summary>The legacy window isn't drawn while the new UI is on.</summary>
        public override bool HasLegacyWindow => false;

        public override bool AvailableInScene =>
            SpaceCenterManagement.Instance != null && SCMSaveSettings.Instance?.Enabled == true && !Milestones.NewspaperUI.IsOpen &&
            (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedSceneIsFlight && SpaceCenterManagement.Instance.IsSimulatedFlight);

        protected override void BuildContents(KodeWindow w)
        {
            if (!Refresh())
                return;
            _builtSim = Setup.IsSim;
            _builtShape = _simGrid.Shape();
            UIObject root = w.Root;

            if (_builtSim)
                CarrierGridPanel.SupersededToggle(w, root, () => _hasSuperseded);

            KodeWindow.PropertyGrid g = w.Properties(root);
            if (!_builtSim)
                g.Value("Carrier aircraft", () => _carrier);
            g.Field("Distance from Space Center", () => Text(Params?.KscDistance / 1000), s => Set(p => p.KscDistance = CarrierGridPanel.Parse(s) * 1000),
                FieldWidth, "km", range: Positive);
            g.Field("Azimuth from Space Center", () => Text(Params?.KscAzimuth), s => Set(p => p.KscAzimuth = CarrierGridPanel.Parse(s)),
                FieldWidth, "°", range: Azimuth);
            g.Field("Launch azimuth", () => Text(Params?.LaunchAzimuth), s => Set(p => p.LaunchAzimuth = CarrierGridPanel.Parse(s)),
                FieldWidth, "°", range: Azimuth);
            if (_builtSim)
            {
                _simGrid.Build(w, root, false, g);
            }
            else
            {
                g.Field("Release speed", () => Text(Params?.Velocity), s => Set(p => p.Velocity = CarrierGridPanel.Parse(s)),
                    FieldWidth, "m/s", range: Positive);
                g.Field("Release altitude", () => Text(Params?.Altitude), s => Set(p => p.Altitude = CarrierGridPanel.Parse(s)),
                    FieldWidth, "m", range: Positive);
                CarrierGridPanel.AllowedRow(w, root, "Carrier allows", () => _allowed);
            }

            Layout problem = KodeWindow.Row(root);
            KodeWindow.ToneText(KodeWindow.Label(problem, "Cannot launch:"), Tone.Warn);
            KodeWindow.ToneText(w.Wrap(w.BoundLabel(problem, () => _error, true)), Tone.Warn);
            w.Visible(problem.gameObject, () => _error.Length > 0);

            Layout buttons = KodeWindow.Row(root);
            UIButton launch = KodeWindow.Button(buttons, "Launch", Launch, ButtonRole.Primary, true);
            KodeWindow.NameButton(launch, "launch");
            BindEnabled(w, launch, () => _error.Length == 0);
            if (!_builtSim)
            {
                UIButton max = KodeWindow.Button(buttons, "Max", () => Act(() => Params?.ResetToMax()), true);
                KodeWindow.NameButton(max, "max");
                Tooltips.Add(max.gameObject, "Distance, release speed and altitude to the carrier's maximums");
            }
            UIButton cancel = KodeWindow.Button(buttons, "Cancel", () => IsOpen = false, true);
            KodeWindow.NameButton(cancel, "cancel");
            Tooltips.Add(cancel.gameObject, "Don't launch, back to Space Center Management");
        }

        private void Launch()
        {
            string error = KCT_GUI.LaunchAirlaunch();
            if (error != null)
                Dialogs.Message(Window?.Root.gameObject, "Cannot airlaunch", error);
            RefreshSoon();
        }

        private void Set(System.Action<AirlaunchParams> set)
        {
            if (Params != null)
                set(Params);
            RefreshSoon();
        }

        private void Act(System.Action action)
        {
            action();
            RefreshSoon();
        }

        private static string Text(double? v) => v.HasValue ? v.Value.ToString("0.###", CultureInfo.InvariantCulture) : "";

        // ---- refresh ----

        protected override void BeforeSync()
        {
            if (Time.unscaledTime < _nextRefresh)
                return;
            if (!Refresh())
                return;
            // new parameters: the fields show them and the sim grid may list other carriers
            if (_reset || Setup.IsSim != _builtSim || _simGrid.Shape() != _builtShape)
                RequestRebuild();
        }

        private void RefreshSoon() => _nextRefresh = 0;

        // false when the window closed: the vessel is no longer mounted on its carrier
        private bool Refresh()
        {
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            AirlaunchLaunchSetup.RefreshResult result = Setup.Refresh();
            if (result == AirlaunchLaunchSetup.RefreshResult.NotMounted)
            {
                KCT_GUI.CloseAirlaunchWindow();
                return false;
            }
            _reset = result == AirlaunchLaunchSetup.RefreshResult.Reset;

            if (Setup.IsSim)
            {
                _hasSuperseded = AirlaunchCarriers.HasSuperseded(true);
                _simGrid.Refresh();
                Setup.ApplySimCarrier();
            }

            AirlaunchTechLevel carrier = Params.Carrier;
            _carrier = carrier?.title ?? "none";
            _allowed = carrier != null
                ? $"{carrier.MinVelocity:0} - {carrier.MaxVelocity:0} m/s, {carrier.MinAltitude:0} - {carrier.MaxAltitude:0} m, up to {carrier.MaxKscDistance / 1000:0.#} km away"
                : "";
            _error = Params.Validate(out string error) ? "" : error;
            return true;
        }
    }
}
