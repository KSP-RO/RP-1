using System;
using System.Collections.Generic;
using System.Globalization;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using UniLinq;
using UnityEngine;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// The carrier aircraft that can lift a vessel: release speed and altitude fields, a table to pick a carrier from and the
    /// carriers the vessel doesn't fit. Used by the Airlaunch and Prep for Airlaunch windows.
    /// </summary>
    internal sealed class CarrierGridPanel
    {
        public const float CarrierWidth = 200;
        public const float MassWidth = 70;
        public const float RangeWidth = 110;
        private const float CostWidth = 80;
        private const float TimeWidth = 90;
        private const float FieldWidth = 70;

        private static readonly NumberRange Positive = new NumberRange { Min = 0 };

        private readonly AirlaunchCarrierGrid _grid;
        private readonly Func<IReadOnlyList<AirlaunchTechLevel>> _carriers;
        private readonly AirlaunchPrepSetup _prep;
        private readonly Dictionary<AirlaunchTechLevel, string> _costs = new Dictionary<AirlaunchTechLevel, string>();
        private readonly Dictionary<AirlaunchTechLevel, string> _times = new Dictionary<AirlaunchTechLevel, string>();
        private string _allowed = "", _tooLarge = "", _tooHeavy = "";

        /// <param name="prep">The prep to show the cost and time of mounting on each carrier for, or null to leave those columns out.</param>
        public CarrierGridPanel(AirlaunchCarrierGrid grid, Func<IReadOnlyList<AirlaunchTechLevel>> carriers, AirlaunchPrepSetup prep)
        {
            _grid = grid;
            _carriers = carriers;
            _prep = prep;
        }

        public void Refresh()
        {
            _grid.Refresh(_carriers());
            string speed = _grid.HasSpeedRange ? $"{_grid.MinSpeed:0} - {_grid.MaxSpeed:0} m/s" : "no speed at this altitude";
            string altitude = _grid.HasAltitudeRange ? $"{_grid.MinAltitude:0} - {_grid.MaxAltitude:0} m" : "no altitude at this speed";
            _allowed = speed + ", " + altitude;
            _tooLarge = string.Join(", ", _grid.TooLarge.Select(c => c.title));
            _tooHeavy = string.Join(", ", _grid.TooHeavy.Select(c => c.title));

            if (_prep == null)
                return;
            foreach (AirlaunchTechLevel c in _grid.Fitting)
            {
                _prep.GetPrepEstimate(c, out double cost, out double time);
                _costs[c] = $"{RP1View.Funds}{cost:N0}";
                _times[c] = RP0DTUtils.GetColonFormattedTime(time);
            }
        }

        /// <summary>Which carriers show in which list: a change needs a rebuild.</summary>
        public int Shape()
        {
            int h = 17;
            foreach (AirlaunchTechLevel c in _grid.Fitting)
                h = h * 31 + c.name.GetHashCode();
            h = h * 31 + 1;
            foreach (AirlaunchTechLevel c in _grid.TooLarge)
                h = h * 31 + c.name.GetHashCode();
            h = h * 31 + 2;
            foreach (AirlaunchTechLevel c in _grid.TooHeavy)
                h = h * 31 + c.name.GetHashCode();
            return h;
        }

        /// <param name="filter">The values only filter the carriers: the exact release speed and altitude are set at launch.</param>
        /// <param name="fields">The grid to add the speed and altitude fields to, so they line up with the caller's; null for a grid of their own.</param>
        public void Build(KodeWindow w, UIObject parent, bool filter, KodeWindow.PropertyGrid fields = null)
        {
            if (_grid.Fitting.Count == 0)
            {
                UIText none = KodeWindow.Label(parent, "None of your carrier aircraft can lift this vessel.");
                KodeWindow.ToneText(none, Tone.Warn);
            }
            else
            {
                if (filter)
                    KodeWindow.Label(parent, "<b>Filter carriers</b> <alpha=#A0>(the exact release speed and altitude are set at launch)");

                KodeWindow.PropertyGrid g = fields ?? w.Properties(parent);
                g.Field(filter ? "Speed" : "Release speed", () => _grid.Velocity.ToString("0", CultureInfo.InvariantCulture),
                    s => _grid.SetVelocity(Parse(s)), FieldWidth, "m/s", range: Positive);
                g.Field(filter ? "Altitude" : "Release altitude", () => _grid.Altitude.ToString("0", CultureInfo.InvariantCulture),
                    s => _grid.SetAltitude(Parse(s)), FieldWidth, "m", range: Positive);
                Layout allowed = AllowedRow(w, parent, "Carriers allow", () => _allowed);
                Tooltips.Add(allowed.gameObject, "The speeds of the carriers that reach the entered altitude, and the altitudes of those that reach the entered speed");

                Layout head = KodeWindow.Row(parent);
                CarrierHeader(head);
                HeaderCell(head, "Max mass", MassWidth);
                HeaderCell(head, "Speed", RangeWidth);
                HeaderCell(head, "Altitude", RangeWidth);
                if (_prep != null)
                {
                    HeaderCell(head, "Prep cost", CostWidth);
                    HeaderCell(head, "Prep time", TimeWidth);
                }

                foreach (AirlaunchTechLevel c in _grid.Fitting)
                    CarrierRow(w, parent, c);
            }

            UIText tooLarge = w.Wrap(w.BoundLabel(parent, () => "Vessel too large for: " + _tooLarge, true));
            w.Visible(tooLarge, () => _tooLarge.Length > 0);
            UIText tooHeavy = w.Wrap(w.BoundLabel(parent, () => "Vessel too heavy for: " + _tooHeavy, true));
            w.Visible(tooHeavy, () => _tooHeavy.Length > 0);
        }

        private void CarrierRow(KodeWindow w, UIObject parent, AirlaunchTechLevel c)
        {
            Layout row = KodeWindow.Row(parent);
            UIButton pick = KodeWindow.ListRow(RP1View.Cell(row, CarrierWidth, true), c.title + c.SimAvailabilityTag, () => _grid.Pick(c), out ButtonModel m);
            KodeWindow.NameButton(pick, "carrier:" + c.name);
            m.SetSelected(_grid.Selected == c);
            w.AddSync(() => m.SetSelected(_grid.Selected == c));
            RP1View.BindEnabled(w, pick, () => _grid.IsInRange(c));
            Tooltips.Add(pick.gameObject, () => CarrierTip(c));
            Limits(row, c);
            if (_prep != null)
            {
                w.BoundLabel(RP1View.Cell(row, CostWidth), () => _costs.TryGetValue(c, out string s) ? s : "");
                w.BoundLabel(RP1View.Cell(row, TimeWidth), () => _times.TryGetValue(c, out string s) ? s : "");
            }
        }

        private string CarrierTip(AirlaunchTechLevel c)
        {
            string tip = _grid.IsInRange(c) ? "Use this carrier" : "Entered speed or altitude is outside this carrier's range";
            if (_prep != null && _costs.TryGetValue(c, out string cost) && _times.TryGetValue(c, out string time))
                tip += $"\nPrep cost {cost}, prep time {time}";
            return tip;
        }

        /// <summary>The max mass, speed and altitude cells of a carrier's row.</summary>
        public static void Limits(UIObject row, AirlaunchTechLevel c)
        {
            KodeWindow.Label(RP1View.Cell(row, MassWidth), $"{c.MaxMass:0.#} t");
            KodeWindow.Label(RP1View.Cell(row, RangeWidth), $"{c.MinVelocity:0} - {c.MaxVelocity:0} m/s");
            KodeWindow.Label(RP1View.Cell(row, RangeWidth), $"{c.MinAltitude / 1000d:0.#} - {c.MaxAltitude / 1000d:0.#} km");
        }

        public static void HeaderCell(UIObject row, string text, float width) =>
            Dim(KodeWindow.Label(RP1View.Cell(row, width), text));

        /// <summary>A dim "label: text" line under a grid: what the entered values may be.</summary>
        public static Layout AllowedRow(KodeWindow w, UIObject parent, string label, Func<string> text)
        {
            Layout row = KodeWindow.Row(parent);
            Dim(KodeWindow.Label(row, label));
            Dim(w.BoundLabel(row, text, true));
            return row;
        }

        public static void CarrierHeader(UIObject row) => Dim(TitleCell(row, "Carrier"));

        /// <summary>A carrier's title in the carrier column, left-aligned like the column's list rows.</summary>
        public static UIText TitleCell(UIObject row, string title)
        {
            Layout cell = RP1View.Cell(row, CarrierWidth);
            cell.Padding(8, 8, 0, 0);
            cell.ChildAlignment(TextAnchor.MiddleLeft);
            return KodeWindow.Label(cell, title);
        }

        /// <summary>The "Show superseded carriers" check box, shown while it changes the list.</summary>
        public static void SupersededToggle(KodeWindow w, UIObject parent, Func<bool> hasSuperseded)
        {
            UnityEngine.UI.Toggle t = w.CheckBox(parent, "Show superseded carriers", () => AirlaunchCarriers.IncludeSuperseded,
                v => AirlaunchCarriers.IncludeSuperseded = v);
            Tooltips.Add(KodeWindow.RowOf(t), "Also list carriers a better one replaced, e.g. a cheaper one");
            w.Visible(t, hasSuperseded);
        }

        public static double Parse(string s) =>
            double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0d;

        private static void Dim(UIText t) => KodeWindow.ToneText(t, Tone.Dim);
    }
}
