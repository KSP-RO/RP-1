using KodeKit;
using KodeUI;
using UnityEngine;

namespace RP0.Views
{
    /// <summary>The Vessel window's Avionics tab, in saves without Integration Info: whether the vessel's avionics can control it.</summary>
    public class AvionicsPanel : RP1Panel
    {
        private const float RefreshInterval = 0.25f;

        private readonly EditorAvionicsReport _report = new EditorAvionicsReport();
        private float _nextRefresh;
        private string _supported = "";
        private string _vessel = "";

        public override void Build(KodeWindow w, Layout page)
        {
            Refresh();
            UIText none = KodeWindow.Label(page, "No vessel in the editor.");
            w.Visible(none, () => !_report.HasParts);

            Layout values = KodeWindow.Panel(page);
            w.Visible(values.gameObject, () => _report.HasParts);
            KodeWindow.PropertyGrid g = w.Properties(values);
            g.Value("Supports:", () => _supported, null, "000,000.000 t");
            g.Value("Vessel:", () => _vessel, null, "000,000.000 t");
            UIText verdict = w.BoundLabel(values, "Avionics are sufficient", () => _report.Sufficient ? "Avionics are sufficient" : "<b>Insufficient avionics!</b>");
            w.ToneText(verdict, () => _report.Sufficient ? KodeWindow.Tone.Good : KodeWindow.Tone.Bad);
        }

        public override void Update()
        {
            if (Time.unscaledTime < _nextRefresh)
                return;
            Refresh();
        }

        private void Refresh()
        {
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            _report.Update();
            _supported = $"{_report.SupportedMass:N3} t";
            _vessel = $"{_report.VesselMass:N3} t";
        }
    }
}
