using System;
using System.Collections.Generic;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using Entry = RP0.VesselCostBreakdown.Entry;

namespace RP0.Views
{
    /// <summary>The RP-1 window's Cost Breakdown tab (editor): the effective cost of each part of the vessel.</summary>
    public class CostBreakdownPanel : RP1Panel
    {
        private const float PartColumnWidth = 312;
        private const string EffectiveCostTooltip = "Effective cost is a metric that includes the various cost multiplier tags attached to each part and resource.\n" +
            "This is usually the preferred metric for cost comparison between different rockets.";

        private class Line
        {
            public Entry Entry;
            public string Name;
            public string Cost;
            public string PerPart;
        }

        private readonly VesselCostBreakdown _breakdown = new VesselCostBreakdown();
        private readonly List<Line> _lines = new List<Line>();
        private readonly PartHighlight _highlight = new PartHighlight();
        private readonly TooledPreviewButton _preview = new TooledPreviewButton();
        private TableGrid _grid;
        private bool _dirty = true;
        private int _shipChangedFrame = -1;
        private long _version;
        private int _hoveredRow = -1;
        private int _editorRow = -1;
        private string _total = "";
        private string _afterLeaders = "";
        private double _shownTotal = double.NaN;
        private double _shownAfterLeaders = double.NaN;

        public CostBreakdownPanel()
        {
            GameEvents.onEditorShipModified.Add(_ => OnShipModified());
        }

        private static VesselProject Vessel => SpaceCenterManagement.Instance?.EditorVessel;

        private void OnShipModified()
        {
            _dirty = true;
            _shipChangedFrame = UnityEngine.Time.frameCount;
        }

        public override void Build(KodeWindow w, Layout page)
        {
            _grid = null;
            _dirty = true;
            w.Visible(KodeWindow.Label(page, "No vessel currently detected."), () => Vessel == null);
            w.Visible(KodeWindow.Label(page, "Either there are no parts, or cost analysis is still running."), () => Vessel != null && _breakdown.IsEmpty);

            Layout body = KodeWindow.Panel(page);
            w.Visible(body.gameObject, () => Vessel != null && !_breakdown.IsEmpty);

            KodeWindow.PropertyGrid g = w.Properties(body);
            Layout total = g.Value("Total effective cost", () => _total, null, "000,000,000.00");
            Tooltips.Add(total.gameObject, EffectiveCostTooltip);
            Layout leaders = g.Value("Effective cost after Leader effects (conditional only)", () => _afterLeaders, null, "000,000,000.00");
            Tooltips.Add(leaders.gameObject, "Unconditional integration speed buffs/debuffs are ignored.");

            var model = new TableModel(() => _lines.Count, (int row, int key, CharBuffer into, ref string unit) =>
            {
                if (row >= _lines.Count)
                    return;
                into.Append(key == 0 ? _lines[row].Name : _lines[row].Cost);
            }) { Label = "Part costs" }.WithVersion(() => _version).WithHighlight(() => _hoveredRow >= 0 ? _hoveredRow : _editorRow);
            // fixed, so long part names end in "…" instead of squeezing the cost columns
            TableColumn part = model.AddColumn(0, "Part", TableWidthRule.Fixed, PartColumnWidth);
            part.Hideable = false;
            part.Alignment = TableAlignment.Left;
            TableColumn cost = model.AddColumn(1, "Ind. effective cost");
            cost.Hideable = false;
            cost.Tooltip = "Global effective-cost modifiers are not included unless they originate from the part.";

            KodeWindow.ScrollList(body, 300, out Layout list);
            var grid = new TableGrid(list, model);
            grid.RowCards((row, card) =>
            {
                if (row < _lines.Count)
                    card.Text(_lines[row].PerPart);
            });
            w.AddSync(() =>
            {
                model.Sync();
                grid.Draw();
            });
            _grid = grid;

            _preview.Build(body);
        }

        public override void Update()
        {
            // the breakdown is made a frame after the change, once the part modules have caught up
            if (_dirty && UnityEngine.Time.frameCount > _shipChangedFrame)
            {
                _dirty = false;
                Refresh();
            }

            int hovered = PartHighlight.HoveredRow(_grid);
            if (hovered != _hoveredRow)
            {
                _hoveredRow = hovered;
                _highlight.Set(hovered >= 0 && hovered < _lines.Count ? _breakdown.GetParts(_lines[hovered].Entry) : null);
            }

            Part editorPart = PartHighlight.HoveredInEditor();
            _editorRow = -1;
            if (editorPart != null && _breakdown.TryGetEntry(editorPart, out Entry entry))
            {
                for (int i = 0; i < _lines.Count; i++)
                {
                    if (_lines[i].Entry.Equals(entry))
                    {
                        _editorRow = i;
                        break;
                    }
                }
            }

            // the vessel's costs are recalculated apart from the breakdown
            VesselProject vessel = Vessel;
            double total = vessel?.effectiveCost ?? double.NaN;
            double afterLeaders = vessel?.ModifiedEC ?? double.NaN;
            if (total != _shownTotal || afterLeaders != _shownAfterLeaders)
            {
                _shownTotal = total;
                _shownAfterLeaders = afterLeaders;
                _total = vessel != null ? $"{total:N2}" : "";
                _afterLeaders = vessel != null ? $"{afterLeaders:N2}" : "";
            }
        }

        public override void Hide()
        {
            _preview.Release();
            _highlight.Clear();
            _hoveredRow = -1;
        }

        private void Refresh()
        {
            ShipConstruct ship = EditorLogic.fetch?.ship;
            if (ship != null)
                _breakdown.Update(ship);

            _lines.Clear();
            foreach (KeyValuePair<Entry, int> kvp in _breakdown.SortedEntries)
            {
                Entry e = kvp.Key;
                int count = kvp.Value;
                _lines.Add(new Line
                {
                    Entry = e,
                    Name = count > 1 ? $"{count} x {e.Name}" : e.Name,
                    Cost = FormatCost(e.EffectiveCost * count, e.EffectiveCostModifier),
                    PerPart = FormatCost(e.EffectiveCost, e.EffectiveCostModifier) + " per part",
                });
            }
            _hoveredRow = -1;
            _highlight.Clear();
            _version++;
        }

        private static string FormatCost(double cost, double multiplier)
        {
            string s = $"{cost * multiplier:N2}";
            if (Math.Abs(multiplier - 1) > 0.001)
                s = $"<color={CurrencyModifierQueryRP0.TextStylingColor(multiplier < 1, true)}>({LocalizationHandler.FormatRatioAsPercent(multiplier)})</color> " + s;
            return s;
        }
    }
}
