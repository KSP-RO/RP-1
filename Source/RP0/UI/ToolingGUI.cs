using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using RP0.Tooling;
using System;

namespace RP0
{
    public class ToolingGUI : UIBase
    {
        private const float UpdateInterval = 0.5f;

        private string _currentBucket;
        private string _currentBucketTitle;
        // Last part we auto-switched the bucket on. Reset to null when no PAW is open or the user
        // manually clicked a bucket button, so subsequent PAWs trigger the auto-switch again.
        private Part _lastAutoSwitchPart;

        // Per-frame cache of the Refit-button context, recomputed at the top of RenderTypeTab so
        // DisplayRow doesn't redo it on every row x OnGUI pass. _rowRefitDisabledTip is non-null when
        // the button is disabled (no PAW or wrong bucket) -- DisplayRow shows it instead of computing
        // a per-row "Refit X to ..." tip.
        private Part _rowPawTarget;
        private bool _rowRefitEnabled;
        private string _rowRefitDisabledTip;

        private bool _isToolingTempDisabled = false;
        private float _nextUpdate = 0f;
        private readonly UntooledPartsReport _untooled = new UntooledPartsReport();
        private Vector2 _toolingTypesScroll = new Vector2();
        private Vector2 _untooledTypesScroll = new Vector2();
        private Part _highlightedPart = null;
        private Part _editorHoveredPart = null;
        private Texture2D _highlightRowStyle = null;
        private readonly Dictionary<Part, Rect> _partRowRects = new Dictionary<Part, Rect>();

        private Texture2D HighlightRowTex
        {
            get
            {
                if (_highlightRowStyle == null)
                {
                    _highlightRowStyle = new Texture2D(1, 1);
                    _highlightRowStyle.SetPixel(0, 0, new Color(1f, 1f, 0f, 0.15f));
                    _highlightRowStyle.Apply();
                }
                return _highlightRowStyle;
            }
        }

        protected override void OnDestroy()
        {
            if (_highlightRowStyle != null)
                UnityEngine.Object.Destroy(_highlightRowStyle);
        }

        public UITab RenderToolingTab()
        {
            MaybeUpdate();

            Part newEditorHoveredPart = Mouse.HoveredPart;
            if (newEditorHoveredPart != null && EventSystem.current.IsPointerOverGameObject())
                newEditorHoveredPart = null;
            if (newEditorHoveredPart != _editorHoveredPart)
            {
                _editorHoveredPart = newEditorHoveredPart;
                if (_editorHoveredPart != null && _partRowRects.TryGetValue(_editorHoveredPart, out Rect r))
                {
                    float rowMid = r.y + r.height / 2f;
                    _untooledTypesScroll.y = Mathf.Max(0f, rowMid - 102f);
                }
            }

            if (!_isToolingTempDisabled && !ToolingManager.Instance.toolingEnabled)
            {
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                GUILayout.Label("Part tooling is disabled", HighLogic.Skin.label);
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();

                return UITab.Tooling;
            }

            _currentBucket = _currentBucketTitle = null;
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label("Tooling Types", HighLogic.Skin.label);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            TryAutoSwitchBucket();

            int counter = 0;
            GUILayout.BeginHorizontal();
            foreach (KeyValuePair<string, List<string>> bucket in ToolingBuckets.GetBuckets())
            {
                if (counter % 3 == 0 && counter != 0)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }
                counter++;
                string title = ToolingBuckets.GetTitle(bucket.Key);
                if (GUILayout.Button(title, HighLogic.Skin.button))
                {
                    _currentBucket = bucket.Key;
                    _currentBucketTitle = title;
                    // Suppress auto-switch until the PAW target changes, so a manual pick sticks.
                    _lastAutoSwitchPart = ToolingPartResizer.PawTarget();
                }
            }
            GUILayout.EndHorizontal();

            Part pawPart = null;
            List<UIPartActionWindow> pawWindows = UIPartActionController.Instance?.windows;
            if (pawWindows != null && pawWindows.Count == 1)
                pawPart = pawWindows[0].part;
            Part rowHighlightPart = _editorHoveredPart ?? pawPart;

            Part newHighlightedPart = null;
            if (_isToolingTempDisabled || _untooled.Rows.Count > 0)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Untooled Parts:", HighLogic.Skin.label, GUILayout.Width(312));
                GUILayout.Label("Tooling cost", RightLabel, GUILayout.Width(72));
                GUILayout.Label("Untooled", RightLabel, GUILayout.Width(72));
                GUILayout.Label("Tooled", RightLabel, GUILayout.Width(72));
                GUILayout.EndHorizontal();

                _untooledTypesScroll = GUILayout.BeginScrollView(_untooledTypesScroll, GUILayout.Height(204), GUILayout.Width(572));
                foreach (UntooledPartRow row in _untooled.Rows)
                {
                    if (Event.current.type == EventType.Repaint &&
                        row.Part != null && row.Part == rowHighlightPart &&
                        _partRowRects.TryGetValue(row.Part, out Rect highlightRect))
                    {
                        GUI.DrawTexture(highlightRect, HighlightRowTex);
                    }
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(row.Description, BoldLabel, GUILayout.Width(312));
                    GUILayout.Label($"√{row.ToolingCost:N0}", RightLabel, GUILayout.Width(72));
                    GUILayout.Label($"√{row.UntooledCost:N0}", RightLabel, GUILayout.Width(72));
                    GUILayout.Label($"√{row.TooledCost:N0}", RightLabel, GUILayout.Width(72));
                    GUILayout.EndHorizontal();
                    if (Event.current.type == EventType.Repaint && row.Part != null)
                    {
                        Rect rowRect = GUILayoutUtility.GetLastRect();
                        _partRowRects[row.Part] = rowRect;
                        if (rowRect.Contains(Event.current.mousePosition))
                            newHighlightedPart = row.Part;
                    }
                }
                GUILayout.EndScrollView();

                GUILayout.BeginHorizontal();
                GUILayout.Label($"Total vessel cost if all parts are tooled: √{_untooled.AllTooledCost:N0}");
                GUILayout.EndHorizontal();

                GUILayout.BeginVertical();
                try
                {
                    RenderToolingPreviewButton();
                    RenderToolAllButton();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
                GUILayout.EndVertical();
            }

            if (Event.current.type == EventType.Repaint && newHighlightedPart != _highlightedPart)
            {
                if (_highlightedPart != null)
                    _highlightedPart.SetHighlightDefault();
                _highlightedPart = newHighlightedPart;
                if (_highlightedPart != null)
                {
                    _highlightedPart.SetHighlightColor(Color.yellow);
                    _highlightedPart.SetHighlightType(Part.HighlightType.AlwaysOn);
                }
            }

            return _currentBucket == null ? UITab.Tooling : UITab.ToolingType;
        }

        /// <summary>
        /// Switches the current bucket to that of the part whose PAW is open, if it has one.
        /// Only fires once per PAW target so a manual bucket pick survives until the user opens a different part's PAW.
        /// </summary>
        private void TryAutoSwitchBucket()
        {
            Part pawForAutoSwitch = ToolingPartResizer.PawTarget();
            if (pawForAutoSwitch == null) { _lastAutoSwitchPart = null; return; }
            if (pawForAutoSwitch == _lastAutoSwitchPart) return;
            _lastAutoSwitchPart = pawForAutoSwitch;
            string bucketKey = ToolingBuckets.GetBucketOfPart(pawForAutoSwitch);
            if (bucketKey == null) return;
            _currentBucket = bucketKey;
            _currentBucketTitle = ToolingBuckets.GetTitle(bucketKey);
        }

        public void RenderTypeTab()
        {
            // Same auto-switch behaviour as RenderToolingTab: opening a PAW on a different tank
            // jumps into that tank's bucket. Needed here because the user is already inside a
            // bucket page (RenderToolingTab doesn't run), and otherwise the page is stuck.
            TryAutoSwitchBucket();

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label($"Toolings for type {_currentBucketTitle}", HighLogic.Skin.label);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            Parameter[] parameters = Parameters.GetParametersForToolingType(_currentBucket);
            DisplayTypeHeadings(parameters);
            UpdateRowRefitContext();
            // Match the Untooled Parts list width above (3*80 + 312 + scrollbar padding) so the
            // tooling rows have room for the subcategory-prefixed badges ("Modular Booster Tank - Al").
            _toolingTypesScroll = GUILayout.BeginScrollView(_toolingTypesScroll, GUILayout.Width(572), GUILayout.Height(300));
            try
            {
                var values = new float[parameters.Length];
                DisplayRows(ToolingBuckets.GetEntries(_currentBucket), 0, values, parameters);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
            GUILayout.EndScrollView();
        }

        private void UpdateRowRefitContext()
        {
            _rowPawTarget = ToolingPartResizer.PawTarget();
            if (_rowPawTarget == null)
            {
                _rowRefitEnabled = false;
                _rowRefitDisabledTip = "Open a part's PAW (right-click) to enable.";
                return;
            }
            _rowRefitEnabled = ToolingBuckets.IsPartInBucket(_rowPawTarget, _currentBucket, out string currentType);
            _rowRefitDisabledTip = _rowRefitEnabled
                ? null
                : $"{_rowPawTarget.partInfo?.title} is a {currentType ?? "non-tank"} part -- switch to its bucket to refit.";
        }

        private static void RenderToolAllButton()
        {
            if (GUILayout.Button("Tool All", HighLogic.Skin.button))
            {
                EditorTooling.GetUntooledPartsAndCost(out _, out float toolingCost);
                var cmq = UnlockCreditHandler.Instance.GetPrePostCostAndAffordability(toolingCost, TransactionReasonsRP0.ToolingPurchase, out double preCost, out double postCost, out double credit, out bool canAfford);
                string buttonText = canAfford ? "Purchase All Toolings" : "Can't Afford";
                string costline = cmq.GetCostLineOverride(true, false, true, true);
                if (string.IsNullOrEmpty(costline))
                    costline = "nothing";

                var dialog = new MultiOptionDialog(
                        "ConfirmAllToolingsPurchase",
                        $"Tooling for all untooled parts will cost {costline} (spending {credit:N0} unlock credit).",
                        "Tooling Purchase",
                        HighLogic.UISkin,
                        new Rect(0.5f, 0.5f, 150f, 60f),
                        new DialogGUIFlexibleSpace(),
                        new DialogGUIVerticalLayout(
                            new DialogGUIFlexibleSpace(),
                            new DialogGUIButton(buttonText, () => { if (canAfford) EditorTooling.ToolAll(); }, 140f, 30f, true),
                            new DialogGUIButton("Close", () => { }, 140f, 30f, true)));

                PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f),
                                             new Vector2(0.5f, 0.5f),
                                             dialog,
                                             false,
                                             HighLogic.UISkin).HideGUIsWhilePopup();
            }
        }

        private void RenderToolingPreviewButton()
        {
            var c = new GUIContent("Press to preview fully tooled integration time & cost", "Hold the button pressed and watch the cost & time values change in the Integration Info window");
            if (GUILayout.RepeatButton(c, HighLogic.Skin.button))
            {
                if (!_isToolingTempDisabled)
                {
                    _isToolingTempDisabled = true;
                    ToolingManager.Instance.SetFullyTooledPreview(true);
                    Update();
                }
            }
            else if (_isToolingTempDisabled && Event.current.type == EventType.Repaint)   // button events are handled on the Repaint pass
            {
                _isToolingTempDisabled = false;
                ToolingManager.Instance.SetFullyTooledPreview(false);
                Update();
            }
        }

        private void MaybeUpdate()
        {
            if (HighLogic.LoadedSceneIsEditor && Time.time > _nextUpdate)
            {
                _nextUpdate = Time.time + UpdateInterval;
                Update();
            }
        }

        private void Update()
        {
            _untooled.Update();

            if (_highlightedPart != null && !_untooled.Contains(_highlightedPart))
            {
                _highlightedPart.SetHighlightDefault();
                _highlightedPart = null;
            }
        }

        private void DisplayTypeHeadings(Parameter[] parameters)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(parameters[0].Title, HighLogic.Skin.label, GUILayout.Width(80));
            for (int i = 1; i < parameters.Length; ++i)
            {
                GUILayout.Label("×", HighLogic.Skin.label);
                GUILayout.Label(parameters[i].Title, HighLogic.Skin.label, GUILayout.Width(80));
            }
            GUILayout.EndHorizontal();
        }

        private string GetToolingMargin(float value, string unit)
        {
            if (value > 1e-6f)
            {
                return $"Margin: {ToolingDatabase.toolingMargin * 100:F3}%\nLow Tolerance: {ToolingDatabase.GetLowComparison(value):F3} {unit}\nHigh Tolerance: {ToolingDatabase.GetHighComparison(value):F3} {unit}";
            }
            else
            {
                return "";
            }
        }

        private void DisplayRow(float[] values, Parameter[] parameters, ToolingEntry leaf)
        {
            string toolingMargin = GetToolingMargin(values[0], parameters[0].Unit);
            GUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent($"{values[0]:F3} {parameters[0].Unit}", toolingMargin), HighLogic.Skin.label, GUILayout.Width(80));
            for (int i = 1; i < values.Length; ++i)
            {
                GUILayout.Label("×", HighLogic.Skin.label);
                toolingMargin = GetToolingMargin(values[i], parameters[i].Unit);
                GUILayout.Label(new GUIContent($"{values[i]:F3} {parameters[i].Unit}", toolingMargin), HighLogic.Skin.label, GUILayout.Width(80));
            }
            if (leaf?.Sources != null && leaf.Sources.Count > 0)
            {
                GUILayout.Label($"  [{string.Join(", ", ToolingBuckets.GetMaterialLabels(leaf.Sources))}]", HighLogic.Skin.label);

                // Refit button: writes these dims (and switches material if needed) to the part
                // whose PAW is currently open. Disabled when the PAW's tank type belongs to a
                // different bucket - refit only crosses materials within the same construction
                // family (for a Tank-Sep-* part we don't want an Isogrid Tanks refit to apply).
                if (parameters.Length == 2)
                {
                    GUILayout.FlexibleSpace();
                    bool prev = GUI.enabled;
                    GUI.enabled = _rowRefitEnabled;
                    string tip;
                    string targetType = null;
                    if (_rowRefitDisabledTip != null)
                    {
                        tip = _rowRefitDisabledTip;
                    }
                    else
                    {
                        targetType = ToolingPartResizer.PickRfType(_rowPawTarget, leaf.Sources);
                        if (targetType == null)
                        {
                            // Bucket matches but the part can't accept any material this row is
                            // tooled for (tech-locked or incompatible) -- refuse instead of forcing
                            // an invalid tank type onto it.
                            GUI.enabled = false;
                            tip = $"{_rowPawTarget.partInfo?.title} can't use any material this tooling is for (tech-locked or incompatible).";
                        }
                        else
                        {
                            tip = $"Refit {_rowPawTarget.partInfo?.title} to {targetType} at d={values[0]:F3}m, L={values[1]:F3}m";
                        }
                    }
                    if (GUILayout.Button(new GUIContent("Refit", tip), HighLogic.Skin.button, GUILayout.Width(60), GUILayout.Height(20)))
                        ToolingPartResizer.Resize(_rowPawTarget, values[0], values[1], targetType);
                    GUI.enabled = prev;
                }
            }
            GUILayout.EndHorizontal();
        }

        private void DisplayRows(List<ToolingEntry> entries, int parameterIndex, float[] values, Parameter[] parameters)
        {
            if (entries == null) return;
            foreach (var toolingEntry in entries)
            {
                values[parameterIndex] = toolingEntry.Value;
                if (parameterIndex + 1 == parameters.Length)
                    DisplayRow(values, parameters, toolingEntry);
                else
                    DisplayRows(toolingEntry.Children, parameterIndex + 1, values, parameters);
            }
        }
    }
}
