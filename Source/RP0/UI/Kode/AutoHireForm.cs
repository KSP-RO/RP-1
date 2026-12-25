using System;
using System.Globalization;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// The auto hire fields of the engineers of one launch complex, or of the researchers, as a folding section: what they
    /// hold until the player starts it.
    /// </summary>
    internal sealed class AutoHireForm
    {
        private const float CountWidth = 80;
        private const float FundsWidth = 110;

        private static readonly NumberRange CountRange = WholeRange(7);
        private static readonly NumberRange FundsRange = WholeRange(12);

        private readonly bool _research;
        private LaunchComplex _lc;
        private bool _filled;
        private string _count = "", _reserve = "", _problem = "";
        private AutoHireCheck _check;

        public AutoHireForm(bool research) => _research = research;

        /// <summary>The fields start over from the current count and funds at the next <see cref="Refresh"/>.</summary>
        public void Reset()
        {
            _filled = false;
            _lc = null;
        }

        /// <summary>
        /// Checks the fields against <paramref name="lc"/> (null for researchers). The fields start over from the current count
        /// and funds when the launch complex changes.
        /// </summary>
        public void Refresh(LaunchComplex lc)
        {
            if (!_filled || lc != _lc)
            {
                _lc = lc;
                _filled = true;
                _count = Staffing.GetStaffCount(lc).ToString(CultureInfo.InvariantCulture);
                _reserve = Math.Floor(Funding.Instance?.Funds ?? 0).ToString("F0", CultureInfo.InvariantCulture);
            }

            _check = Staffing.CheckAutoHire((int)Whole(_count), lc);
            switch (_check)
            {
                case AutoHireCheck.FundTargetActive:
                    _problem = "Auto hire can't be used while Warp To Fund Target is in progress.";
                    break;
                case AutoHireCheck.NotAboveCurrent:
                    _problem = $"The final count must be above the current {Staffing.GetStaffCount(lc):N0}.";
                    break;
                default:
                    _problem = string.Empty;
                    break;
            }
        }

        public void Build(KodeWindow w, UIObject parent, string key, Action refreshSoon)
        {
            w.Section(parent, "Auto hire", false, body =>
            {
                string what = _research ? "researchers" : $"engineers for {_lc?.Name}, up to its maximum of {_lc?.MaxEngineers:N0},";
                UIText note = w.Wrap(KodeWindow.Label(body, $"Hires {what} over time, whenever the funds are above the reserve.", true));
                KodeWindow.ToneText(note, Tone.Dim);

                KodeWindow.PropertyGrid g = w.Properties(body);
                g.Field("Final count", () => _count, s => _count = s, CountWidth, null, range: CountRange);
                g.Field("Reserve funds", () => _reserve, s => _reserve = s, FundsWidth, null, range: FundsRange);
                UIText problem = w.Wrap(w.BoundLabel(body, () => _problem, true));
                KodeWindow.ToneText(problem, Tone.Warn);
                w.Visible(problem, () => _check != AutoHireCheck.OK);

                UIButton start = KodeWindow.Button(body, "Start auto hire", () => Start(refreshSoon));
                KodeWindow.NameButton(start, _research ? "startAutoHireResearchers" : "startAutoHireEngineers");
                RP1View.BindEnabled(w, start, () => _check == AutoHireCheck.OK);
            }, key);
        }

        private void Start(Action refreshSoon)
        {
            LaunchComplex lc = _research ? null : _lc;
            if (Staffing.TryStartAutoHire((int)Whole(_count), Whole(_reserve), lc) != AutoHireCheck.OK)
                return;
            HireStaffProject target = SpaceCenterManagement.Instance.staffTarget;
            Toasts.Show($"Auto hire started: {target.GetItemName()}" + (lc != null ? $" at {lc.Name}." : "."), ToastSeverity.Info);
            refreshSoon();
        }

        /// <summary>Whole numbers from 0 up to <paramref name="digits"/> digits; thousands separators are taken.</summary>
        private static NumberRange WholeRange(int digits) =>
            new NumberRange { Min = 0, Max = Math.Pow(10, digits) - 1, Parser = ParseWhole };

        private static bool ParseWhole(string text, out double value)
        {
            bool ok = long.TryParse(text, NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out long v);
            value = v;
            return ok;
        }

        private static double Whole(string text) => ParseWhole(text, out double v) ? v : 0d;
    }
}
