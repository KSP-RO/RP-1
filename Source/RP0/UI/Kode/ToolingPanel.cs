using System.Collections.Generic;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using RP0.Tooling;
using UnityEngine;

namespace RP0.Views
{
    /// <summary>
    /// The RP-1 window's Tooling tab: the tooling types, the untooled parts of the vessel in the editor, and a page per tooling
    /// type with what is tooled.
    /// </summary>
    public class ToolingPanel : RP1Panel
    {
        private const float RefreshInterval = 0.5f;
        private const float PartColumnWidth = 312;
        private const string ValueTemplate = "0,000.000 m";

        /// <summary>One tooled combination of a tooling type.</summary>
        private class ToolingLine
        {
            public float[] Values;
            public HashSet<string> Sources;
            public string Materials;
        }

        private class LineRow
        {
            public Layout Root;
            public UIText[] Values;
            public UIText Materials;
            public UIButton Refit;
            public string RefitTip = "";
            public int Index = -1;
        }

        private class UntooledLine
        {
            public Part Part;
            public string[] Cells;
        }

        private readonly UntooledPartsReport _untooled = new UntooledPartsReport();
        private readonly List<UntooledLine> _untooledLines = new List<UntooledLine>();
        private readonly List<ToolingLine> _toolingLines = new List<ToolingLine>();
        private readonly PartHighlight _highlight = new PartHighlight();
        private readonly TooledPreviewButton _preview = new TooledPreviewButton();

        // the tooling type shown, or null for the list of types
        private string _bucket;
        private string _builtBucket;
        // the part the shown type was last picked for; a part's PAW switches to its type once, so a type picked by hand stays
        private Part _lastAutoSwitchPart;

        private TableGrid _grid;
        private VirtualList<LineRow> _list;
        private Parameter[] _parameters;
        // the tooling database's generation the lines were read at
        private int _toolingsGeneration;
        private Part _rowPaw;
        private float _nextRefresh;
        private long _version;
        private int _hoveredRow = -1;
        private int _editorRow = -1;
        private string _allTooled = "";
        private string _toolAllTip = "";
        private bool _canAfford;

        public ToolingPanel()
        {
            _preview.Changed = () => _nextRefresh = 0;
        }

        private static bool Enabled => ToolingManager.Instance != null && ToolingManager.Instance.toolingEnabled;

        public override void Build(KodeWindow w, Layout page)
        {
            _grid = null;
            _list = null;
            _builtBucket = _bucket;
            if (_bucket == null)
                BuildTypes(w, page);
            else
                BuildBucket(w, page);
        }

        // ---- the list of tooling types, and the untooled parts ----

        private void BuildTypes(KodeWindow w, Layout page)
        {
            w.Visible(KodeWindow.Label(page, "Part tooling is disabled"), () => !Enabled && !_preview.Held);
            Layout body = KodeWindow.Panel(page);
            w.Visible(body.gameObject, () => Enabled || _preview.Held);

            KodeWindow.Header(body, "Tooling types", true);
            Layout grid = KodeWindow.UniformGrid(body, 3);
            foreach (KeyValuePair<string, List<string>> bucket in ToolingBuckets.GetBuckets())
            {
                string key = bucket.Key;
                UIButton b = KodeWindow.Button(grid, ToolingBuckets.GetTitle(key), () =>
                {
                    _lastAutoSwitchPart = ToolingPartResizer.PawTarget();
                    OpenBucket(key);
                });
                KodeWindow.NameButton(b, "type:" + key);
            }

            if (!HighLogic.LoadedSceneIsEditor)
                return;

            Refresh();
            Layout untooled = KodeWindow.Panel(body);
            w.Visible(untooled.gameObject, () => _untooled.Rows.Count > 0 || _preview.Held);
            KodeWindow.Header(untooled, "Untooled parts", true);

            var model = new TableModel(() => _untooledLines.Count, (int row, int key, CharBuffer into, ref string unit) =>
            {
                if (row < _untooledLines.Count)
                    into.Append(_untooledLines[row].Cells[key]);
            }) { Label = "Untooled parts" }.WithVersion(() => _version).WithHighlight(() => _hoveredRow >= 0 ? _hoveredRow : _editorRow);
            // fixed, so long part names end in "…" instead of squeezing the cost columns
            TableColumn part = model.AddColumn(0, "Part", TableWidthRule.Fixed, PartColumnWidth);
            part.Hideable = false;
            part.Alignment = TableAlignment.Left;
            model.AddColumn(1, RP1View.Funds + " Tooling cost").Hideable = false;
            model.AddColumn(2, RP1View.Funds + " Untooled").Hideable = false;
            model.AddColumn(3, RP1View.Funds + " Tooled").Hideable = false;
            KodeWindow.ScrollList(untooled, 204, out Layout list);
            var table = new TableGrid(list, model);
            // the hover card gives the rows a pointer target, which the part highlight reads
            table.RowCards((row, card) =>
            {
                if (row < _untooledLines.Count)
                    card.Text(_untooledLines[row].Cells[0]);
            });
            w.AddSync(() =>
            {
                model.Sync();
                table.Draw();
            });
            _grid = table;

            w.BoundLabel(untooled, "Total vessel cost if all parts are tooled: " + RP1View.Funds + "000,000,000", () => _allTooled);
            Layout buttons = KodeWindow.Row(untooled);
            _preview.Build(buttons);
            UIButton toolAll = null;
            toolAll = KodeWindow.Button(buttons, "Tool All", () => ConfirmToolAll(toolAll.gameObject), ButtonRole.Primary);
            KodeWindow.NameButton(toolAll, "toolAll");
            Tooltips.Add(toolAll.gameObject, () => _toolAllTip);
            RP1View.BindEnabled(w, toolAll, () => _canAfford);
        }

        private void ConfirmToolAll(GameObject owner)
        {
            EditorTooling.QuoteToolAll(out string costLine, out double credit, out bool canAfford);
            if (!canAfford)
                return;
            Dialogs.Confirm(owner, "Tooling Purchase", $"Tooling for all untooled parts will cost {costLine} (spending {credit:N0} unlock credit).",
                "Purchase All Toolings", () => EditorTooling.ToolAll(), false);
        }

        // ---- a tooling type's page ----

        private void BuildBucket(KodeWindow w, Layout page)
        {
            Layout head = KodeWindow.Row(page);
            KodeWindow.NameButton(KodeWindow.Button(head, "Back", () => OpenBucket(null)), "back");
            KodeWindow.Header(head, $"Toolings for type {ToolingBuckets.GetTitle(_bucket)}", true);

            _parameters = Parameters.GetParametersForToolingType(_bucket);
            LoadToolings();

            Layout headings = KodeWindow.Row(page);
            foreach (Parameter p in _parameters)
                KodeWindow.LiveLabel(headings, ValueTemplate, false).Text(p.Title);
            KodeWindow.Label(headings, "Materials", true);

            bool refit = _parameters.Length == 2;
            _rowPaw = ToolingPartResizer.PawTarget();
            _list = new VirtualList<LineRow>(w, page, 300, _toolingLines.Count, content => CreateRow(content, refit), r => (RectTransform)r.Root.transform, BindRow);
            _list.EmptyLabel("Nothing is tooled for this type yet.");
        }

        private void LoadToolings()
        {
            _toolingsGeneration = ToolingDatabase.Generation;
            _toolingLines.Clear();
            Flatten(ToolingBuckets.GetEntries(_bucket), 0, new float[_parameters.Length]);
        }

        private LineRow CreateRow(UIObject content, bool refit)
        {
            Layout row = KodeWindow.Row(content);
            var r = new LineRow { Root = row, Values = new UIText[_parameters.Length] };
            for (int k = 0; k < r.Values.Length; k++)
            {
                int column = k;
                UIText t = KodeWindow.LiveLabel(row, ValueTemplate, false);
                t.tmpText.raycastTarget = true;
                Tooltips.Add(t.gameObject, () => MarginTip(r.Index, column));
                r.Values[k] = t;
            }
            r.Materials = KodeWindow.LiveLabel(row, "[Al, Steel, Balloon]", true);
            if (refit)
            {
                r.Refit = KodeWindow.Button(row, "Refit", () => Refit(r.Index));
                Tooltips.Add(r.Refit.gameObject, () => r.RefitTip);
            }
            return r;
        }

        private void BindRow(LineRow r, int i)
        {
            r.Index = i;
            if (i < 0 || i >= _toolingLines.Count)
                return;
            ToolingLine line = _toolingLines[i];
            for (int k = 0; k < r.Values.Length; k++)
                r.Values[k].Text($"{line.Values[k]:F3} {_parameters[k].Unit}");
            r.Materials.Text(line.Materials);
            if (r.Refit != null)
            {
                bool hasSources = line.Sources != null && line.Sources.Count > 0;
                r.Refit.gameObject.SetActive(hasSources);
                if (hasSources)
                {
                    string why = ToolingPartResizer.WhyCantRefit(_rowPaw, _bucket, line.Sources, out string target);
                    r.Refit.interactable = why == null;
                    r.RefitTip = why ?? $"Refit {_rowPaw.partInfo?.title} to {target} at d={line.Values[0]:F3}m, L={line.Values[1]:F3}m";
                }
            }
        }

        private string MarginTip(int row, int column)
        {
            if (row < 0 || row >= _toolingLines.Count)
                return null;
            float value = _toolingLines[row].Values[column];
            if (value <= 1e-6f)
                return null;
            string unit = _parameters[column].Unit;
            return $"Margin: {ToolingDatabase.toolingMargin * 100:F3}%\nLow Tolerance: {ToolingDatabase.GetLowComparison(value):F3} {unit}\nHigh Tolerance: {ToolingDatabase.GetHighComparison(value):F3} {unit}";
        }

        private void Refit(int row)
        {
            if (row < 0 || row >= _toolingLines.Count)
                return;
            ToolingLine line = _toolingLines[row];
            Part paw = ToolingPartResizer.PawTarget();
            if (ToolingPartResizer.WhyCantRefit(paw, _bucket, line.Sources, out string target) != null)
                return;
            ToolingPartResizer.Resize(paw, line.Values[0], line.Values[1], target);
            _rowPaw = null;
        }

        private void Flatten(List<ToolingEntry> entries, int parameter, float[] values)
        {
            if (entries == null)
                return;
            foreach (ToolingEntry e in entries)
            {
                values[parameter] = e.Value;
                if (parameter + 1 < values.Length)
                {
                    Flatten(e.Children, parameter + 1, values);
                    continue;
                }
                _toolingLines.Add(new ToolingLine
                {
                    Values = (float[])values.Clone(),
                    Sources = e.Sources,
                    Materials = e.Sources != null && e.Sources.Count > 0 ? $"[{string.Join(", ", ToolingBuckets.GetMaterialLabels(e.Sources))}]" : "",
                });
            }
        }

        // ---- per frame ----

        private void OpenBucket(string key)
        {
            _bucket = key;
            if (_bucket != _builtBucket)
                View.RequestRebuild();
        }

        private void TryAutoSwitchBucket()
        {
            Part paw = ToolingPartResizer.PawTarget();
            if (paw == null)
            {
                _lastAutoSwitchPart = null;
                return;
            }
            if (paw == _lastAutoSwitchPart)
                return;
            _lastAutoSwitchPart = paw;
            string key = ToolingBuckets.GetBucketOfPart(paw);
            if (key != null)
                OpenBucket(key);
        }

        public override void Update()
        {
            if (Enabled || _preview.Held)
                TryAutoSwitchBucket();

            if (_list != null)
            {
                if (_toolingsGeneration != ToolingDatabase.Generation)
                {
                    LoadToolings();
                    _list.SetCount(_toolingLines.Count);
                    _list.Rebind();
                }
                Part paw = ToolingPartResizer.PawTarget();
                if (paw != _rowPaw)
                {
                    _rowPaw = paw;
                    _list.Rebind();
                }
                return;
            }

            if (!HighLogic.LoadedSceneIsEditor)
                return;
            if (Time.unscaledTime >= _nextRefresh)
                Refresh();

            int hovered = PartHighlight.HoveredRow(_grid);
            if (hovered != _hoveredRow)
            {
                _hoveredRow = hovered;
                Part p = hovered >= 0 && hovered < _untooledLines.Count ? _untooledLines[hovered].Part : null;
                _highlight.Set(p != null ? new[] { p } : null);
            }

            Part rowPart = PartHighlight.HoveredInEditor() ?? ToolingPartResizer.PawTarget();
            _editorRow = -1;
            if (rowPart != null)
            {
                for (int i = 0; i < _untooledLines.Count; i++)
                {
                    if (_untooledLines[i].Part == rowPart)
                    {
                        _editorRow = i;
                        break;
                    }
                }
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
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            if (EditorLogic.fetch?.ship == null)
                return;
            _untooled.Update();
            _untooledLines.Clear();
            foreach (UntooledPartRow row in _untooled.Rows)
            {
                _untooledLines.Add(new UntooledLine
                {
                    Part = row.Part,
                    Cells = new[] { row.Description, $"{row.ToolingCost:N0}", $"{row.UntooledCost:N0}", $"{row.TooledCost:N0}" },
                });
            }
            _allTooled = $"Total vessel cost if all parts are tooled: {RP1View.Funds}{_untooled.AllTooledCost:N0}";

            if (_untooled.Rows.Count > 0 && UnlockCreditHandler.Instance != null)
            {
                EditorTooling.QuoteToolAll(out string costLine, out double credit, out _canAfford);
                _toolAllTip = _canAfford
                    ? $"Tool all parts for {costLine} (spending {credit:N0} unlock credit)."
                    : $"Can't afford: tooling all parts costs {costLine}.";
            }
            else
            {
                _canAfford = false;
                _toolAllTip = "No untooled parts.";
            }

            _hoveredRow = -1;
            _highlight.Clear();
            _version++;
        }
    }
}
