using System.Collections.Generic;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using ROUtils;
using TMPro;
using UnityEngine;
using static RP0.Views.RP1View;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// The Constructions tab of Space Center Management: the constructions of the active space center on the left, the
    /// selected one's progress, work rate and cost as tiles on the right.
    /// </summary>
    public class ConstructionsPage : SpaceCenterPage
    {
        private const float ListHeight = 300;

        /// <summary>A construction row as shown.</summary>
        private class Line
        {
            public ConstructionProject Construction;
            public string Time = "";
            public double Fraction;
            public bool Running;
        }

        // the construction shown on the right, kept for the game session
        private static ConstructionProject _selected;

        private readonly List<Line> _lines = new List<Line>();
        private readonly ConstructionListReport _report = new ConstructionListReport();
        private string _site = "", _costPerDay = "", _remainingAll = "";
        private string _progress = "", _timeLeft = "", _completes = "", _workRate = "", _remaining = "";
        private readonly string[] _cost = { "", "", "" };
        private double _fraction;
        private bool _running, _canWarp;

        public override string Title => "Constructions";

        public override int Count => SpaceCenterManagement.Instance.ActiveSC.Constructions.Count;

        internal void Select(ConstructionProject c) => _selected = c;

        public override void Build(KodeWindow w, Layout page)
        {
            Layout left = SplitColumns(page, out Layout right);

            Layout head = KodeWindow.Row(left);
            KodeWindow.Header(head, "Constructions", true);
            KodeWindow.FlexibleSpace(head);
            KodeWindow.ToneText(w.BoundLabel(head, () => _site), Tone.Dim);

            KodeWindow.ScrollList(left, ListHeight, out Layout list, 2);
            foreach (Line line in _lines)
                ConstructionRow(w, list, line);
            if (_lines.Count == 0)
                Note(w, list, "No constructions under way: upgrade a facility or build a launch complex.");

            LayoutPanel totals = KodeWindow.Box(left);
            Total(w, totals, "Cost per day", () => _costPerDay);
            Total(w, totals, "Remaining cost of all constructions", () => _remainingAll);

            if (right == null)
                return;
            KodeWindow.Header(right, "Construction properties", true);
            if (_selected != null)
                Properties(w, right, _selected);
            else
                Note(w, right, "No construction selected.");
        }

        private void ConstructionRow(KodeWindow w, UIObject parent, Line line)
        {
            ConstructionProject c = line.Construction;
            string itemName = c.GetItemName();
            Layout r = KodeWindow.Row(parent);

            UIButton name = KodeWindow.ListRow(r, itemName, () => Select(c, true), out ButtonModel m);
            KodeWindow.NameButton(name, "construction:" + itemName);
            TMP_Text label = name.ChildText.tmpText;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            FillLeftover(name.gameObject);
            Tooltips.Add(name.gameObject, () => KCTUtilities.GetConstructionSummary(c, Funds));
            m.SetSelected(c == _selected);
            w.AddSync(() => m.SetSelected(c == _selected));

            Pill(w, Cell(r, 90, true), () => line.Fraction, () => line.Running);
            UIText time = w.BoundLabel(Cell(r, 110, true), "000d 00:00:00", () => line.Time);
            time.tmpText.alignment = TextAlignmentOptions.Right;
            CancelButton(r, c, true);
        }

        private void Select(ConstructionProject c, bool rebuild)
        {
            if (_selected == c)
                return;
            _selected = c;
            if (rebuild)
                View.RequestRebuild();
        }

        private static void Total(KodeWindow w, UIObject parent, string text, System.Func<string> value)
        {
            Layout r = KodeWindow.Row(parent);
            KodeWindow.Label(r, text, true).tmpText.fontStyle = FontStyles.Bold;
            w.BoundLabel(r, Funds + "000,000,000", value).tmpText.alignment = TextAlignmentOptions.Right;
        }

        private UIButton CancelButton(UIObject parent, ConstructionProject c, bool icon)
        {
            string itemName = c.GetItemName();
            UIButton b = null;
            void Ask() => Dialogs.Confirm(b.gameObject, "Stop construction",
                $"Stop building {itemName}? You have already spent {Funds}{c.spentRushCost:N0} on it ({c.SpentFraction:P0} of the total).",
                "Stop building", () =>
                {
                    c.CancelIfUnderWay();
                    RefreshSoon();
                });
            b = icon ? KodeWindow.IconButton(parent, Sprites.Cross, Ask) : KodeWindow.Button(parent, "Stop construction", Ask, ButtonRole.Danger);
            KodeWindow.NameButton(b, (icon ? "cancel:" : "construction.cancel:") + itemName);
            Tooltips.Add(b.gameObject, "Cancel this construction");
            return b;
        }

        // ---- right: the selected construction's tiles ----

        private void Properties(KodeWindow w, UIObject parent, ConstructionProject c)
        {
            Layout title = KodeWindow.Row(parent);
            BigTitle(title, c.GetItemName());
            LayoutPanel kind = w.Badge(title, KindOf(c), Tone.Normal);
            Tooltips.Add(kind.gameObject, () => KCTUtilities.GetConstructionSummary(c, Funds));

            Layout tiles = KodeWindow.UniformGrid(parent, 2);
            KodeWindow.StatTileHandle progress = w.StatTile(tiles, "Progress", () => _progress, "100.0 %", "Complete");
            Pill(w, progress.Panel, () => _fraction, () => _running);

            KodeWindow.StatTileHandle time = w.StatTile(tiles, "Time left", () => _timeLeft, "000d 00:00:00", null, null, 1.6f);
            KodeWindow.ToneText(w.BoundLabel(time.Panel, () => _completes, true), Tone.Dim);
            UIButton warp = KodeWindow.Button(time.Panel, "Warp to complete", () =>
            {
                if (KCTWarpController.CanWarpTo(c))
                    KCTWarpController.Create(c);
            });
            KodeWindow.NameButton(warp, "construction.warp");
            Tooltips.Add(warp.gameObject, () => WarpTip(c));
            w.Visible(warp.gameObject, () => _canWarp);

            KodeWindow.StatTileHandle rate = w.StatTile(parent, "Work rate", () => _workRate, "150 %", null, null, 2f);
            Layout slider = KodeWindow.Row(rate.Panel);
            w.Slider(slider, () => (float)c.workRate, v =>
            {
                c.SetWorkRate(v);
                RefreshSoon();
            }, 0f, 1.5f, "Work rate");
            KodeWindow.ToneText(KodeWindow.Label(slider, "150 %"), Tone.Dim);
            Tooltips.Add(rate.Value.gameObject, () => $"Daily cost multiplier: {c.RushMultiplier:P0}. Above 100 % the construction is rushed and costs more.");
            rate.Value.raycastTarget = true;
            rate.Foot("Cost per day", () => _cost[0], "(000,000.0)", CostTone);
            rate.Foot("Cost per month", () => _cost[1], "(0,000,000)", CostTone);
            rate.Foot("Cost per year", () => _cost[2], "(00,000,000)", CostTone);

            KodeWindow.StatTileHandle remaining = w.StatTile(parent, "Remaining cost", () => _remaining, "000,000,000", null, null, 2f);
            Note(w, remaining.Panel, "Cancelling refunds nothing already spent.");
            CancelButton(remaining.Panel, c, false);
        }

        private Tone CostTone() => _running ? Tone.Bad : Tone.Dim;

        private static string KindOf(ConstructionProject c)
        {
            switch (c)
            {
                case LCConstructionProject lcc:
                    return lcc.lcData.lcType == LaunchComplexType.Pad
                        ? $"Launch complex, {LaunchComplex.SupportedMassAsPrettyTextCalc(lcc.lcData.massMax)}"
                        : "Hangar";
                case PadConstructionProject _:
                    return "Launch pad";
                default:
                    return "Facility upgrade";
            }
        }

        // ---- refresh ----

        public override void Refresh()
        {
            LCSpaceCenter ksc = SpaceCenterManagement.Instance.ActiveSC;
            _site = KSCSwitcherInterop.GetSiteDisplayName(ksc.KSCName);
            Fit(_lines, ksc.Constructions.Count);
            for (int i = 0; i < ksc.Constructions.Count; i++)
            {
                ConstructionProject c = ksc.Constructions[i];
                Line line = _lines[i];
                line.Construction = c;
                line.Fraction = c.GetFractionComplete();
                line.Running = c.GetBuildRate() > 0d;
                line.Time = RP0DTUtils.GetColonFormattedTime(line.Running ? c.GetTimeLeft() : double.MaxValue);
            }
            _report.Update(ksc);
            _costPerDay = Funds + _report.CostPerDay.ToString("N0");
            _remainingAll = Funds + _report.RemainingCost.ToString("N0");

            if (_selected == null || !ksc.Constructions.Contains(_selected))
                _selected = ksc.Constructions.Count > 0 ? ksc.Constructions[0] : null;
            if (_selected != null)
                RefreshSelected(_selected);
        }

        private void RefreshSelected(ConstructionProject c)
        {
            _fraction = c.GetFractionComplete();
            _running = c.GetBuildRate() > 0d;
            _canWarp = KCTWarpController.CanWarpTo(c);
            _progress = _fraction.ToString("P1");
            double left = c.GetTimeLeft();
            _timeLeft = DTUtils.GetColonFormattedTime(_running ? left : double.MaxValue, false, 0d, false, true);
            _completes = _running ? "Completes " + RP0DTUtils.PrintDate(Planetarium.GetUniversalTime() + left, false) : "No progress at a work rate of 0 %";
            _workRate = c.workRate.ToString("P0");
            _remaining = Funds + c.RemainingCost.ToString("N0");
            double day = KCTWarpController.Day;
            _cost[0] = Money(c.GetConstructionCostOverTime(day * MaintenancePeriod.Day.Days()), "N1");
            _cost[1] = Money(c.GetConstructionCostOverTime(day * MaintenancePeriod.Month.Days()), "N0");
            _cost[2] = Money(c.GetConstructionCostOverTime(day * MaintenancePeriod.Year.Days()), "N0");
        }

        public override int Shape()
        {
            unchecked
            {
                int h = _lines.Count;
                foreach (Line l in _lines)
                    h = h * 31 + (l.Construction?.GetHashCode() ?? 0);
                return h * 31 + (_selected?.GetHashCode() ?? 0);
            }
        }
    }
}
