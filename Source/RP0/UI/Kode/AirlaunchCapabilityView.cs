using System.Collections.Generic;
using KodeKit;
using KodeUI;
using UnityEngine;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// Airlaunch Capability: which carrier aircraft can and can't launch the vessel in the hangar editor, live.
    /// </summary>
    public class AirlaunchCapabilityView : RP1View
    {
        private const float RefreshInterval = 0.5f;

        private readonly AirlaunchCapabilityReport _report = new AirlaunchCapabilityReport();
        private readonly List<string> _reasons = new List<string>();
        private float _nextRefresh;
        private int _builtShape;
        private bool _hasSuperseded;
        private string _vessel = "", _none = "";

        protected override string Title => "Airlaunch Capability";
        protected override float MinWidth => 460;
        protected override string AgentName => "RP0.AirlaunchCapability";
        protected override Vector2 DefaultPosition => new Vector2(Screen.width / 2f - 250, Screen.height / 4f);

        /// <summary>Open with the legacy Airlaunch Capability window, while the new UI is on.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.GUIStates.ShowAirlaunchCapability;
            set => KCT_GUI.GUIStates.ShowAirlaunchCapability = value;
        }

        /// <summary>Only for a vessel in the hangar editor.</summary>
        public override bool AvailableInScene =>
            HighLogic.LoadedSceneIsEditor && SpaceCenterManagement.Instance != null && SCMSaveSettings.Instance?.Enabled == true &&
            AirlaunchCapabilityReport.GetVessel() != null;

        protected override void BuildContents(KodeWindow w)
        {
            Refresh();
            _builtShape = Shape();
            UIObject root = w.Root;

            CarrierGridPanel.SupersededToggle(w, root, () => _hasSuperseded);
            w.Properties(root).Value("Vessel", () => _vessel);

            if (_report.Carriers.Count == 0)
            {
                KodeWindow.Label(root, "No carrier aircraft unlocked yet.");
            }
            else
            {
                KodeWindow.Label(root, "<b>Can launch on</b>");
                if (_report.Fitting.Count == 0)
                {
                    UIText none = w.Wrap(w.BoundLabel(root, () => _none, true));
                    KodeWindow.ToneText(none, Tone.Warn);
                }
                else
                {
                    Layout head = KodeWindow.Row(root);
                    CarrierGridPanel.CarrierHeader(head);
                    CarrierGridPanel.HeaderCell(head, "Max mass", CarrierGridPanel.MassWidth);
                    CarrierGridPanel.HeaderCell(head, "Speed", CarrierGridPanel.RangeWidth);
                    CarrierGridPanel.HeaderCell(head, "Altitude", CarrierGridPanel.RangeWidth);
                    foreach (AirlaunchTechLevel c in _report.Fitting)
                    {
                        Layout row = KodeWindow.Row(root);
                        CarrierGridPanel.TitleCell(row, c.title);
                        CarrierGridPanel.Limits(row, c);
                    }
                }

                if (_report.NotFitting.Count > 0)
                {
                    KodeWindow.Label(root, "<b>Can't launch on</b>");
                    for (int i = 0; i < _report.NotFitting.Count; i++)
                    {
                        int index = i;
                        Layout row = KodeWindow.Row(root);
                        CarrierGridPanel.TitleCell(row, _report.NotFitting[i].Key.title);
                        w.BoundLabel(row, () => index < _reasons.Count ? _reasons[index] : "", true);
                    }
                }
            }

            Layout buttons = KodeWindow.Row(root);
            KodeWindow.FlexibleSpace(buttons);
            UIButton close = KodeWindow.Button(buttons, "Close", () => IsOpen = false);
            KodeWindow.NameButton(close, "close");
        }

        protected override void BeforeSync()
        {
            if (Time.unscaledTime < _nextRefresh)
                return;
            Refresh();
            if (Shape() != _builtShape)
                RequestRebuild();
        }

        private void Refresh()
        {
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            VesselProject vessel = AirlaunchCapabilityReport.GetVessel();
            if (vessel == null)
                return;
            _report.Update(vessel);
            _hasSuperseded = AirlaunchCarriers.HasSuperseded(false);
            Vector3 size = _report.VesselSize;
            _vessel = $"{_report.VesselMass:0.#} t, {size.x:0.#} x {size.y:0.#} x {size.z:0.#} m";
            AirlaunchTechLevel needed = _report.NeededCarrier;
            _none = needed != null ? $"None. Needs {needed.UnlockHint}" : "None. No carrier aircraft can lift this vessel.";
            _reasons.Clear();
            foreach (KeyValuePair<AirlaunchTechLevel, string> kvp in _report.NotFitting)
                _reasons.Add(kvp.Value);
        }

        // which carriers are in which list: a change needs a rebuild
        private int Shape()
        {
            int h = _report.Carriers?.Count ?? -1;
            foreach (AirlaunchTechLevel c in _report.Fitting)
                h = h * 31 + c.name.GetHashCode();
            h = h * 31 + 1;
            foreach (KeyValuePair<AirlaunchTechLevel, string> kvp in _report.NotFitting)
                h = h * 31 + kvp.Key.name.GetHashCode();
            return h;
        }
    }
}
