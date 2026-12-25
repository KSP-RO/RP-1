using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Entry = RP0.VesselCostBreakdown.Entry;

namespace RP0.UI
{
    public class CostBreakdownGUI : UIBase
    {
        private float _lastUpdateTrigger = 0f;
        private readonly VesselCostBreakdown _breakdown = new VesselCostBreakdown();
        private readonly Dictionary<Entry, Rect> _costRects = new Dictionary<Entry, Rect>();
        private Vector2 _partCostsScroll = new Vector2();
        private bool _isToolingTempDisabled = false;
        private IEnumerator _activeUpdate = null;

        private static Entry DummyEntry = new Entry { Name = "(n/a)", EffectiveCost = -1, EffectiveCostModifier = 0 };
        private Entry _hoveredEntry;
        private readonly List<Part> _cachedHighlightedParts = new List<Part>();
        private Part _hoveredPart;
        private Texture2D _highlightRowStyle = null;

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

        protected override void OnStart()
        {
            GameEvents.onEditorShipModified.Add(ShipModifiedEvent);
        }

        protected override void OnDestroy()
        {
            GameEvents.onEditorShipModified.Remove(ShipModifiedEvent);
            if (_highlightRowStyle != null)
                UnityEngine.Object.Destroy(_highlightRowStyle);
        }

        public UITab RenderCostBreakdownTab()
        {
            VesselProject vessel = SpaceCenterManagement.Instance?.EditorVessel;
            if (vessel == null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("No vessel currently detected.", HighLogic.Skin.label, GUILayout.Width(500));
                GUILayout.EndHorizontal();
                return UITab.CostBreakdown;
            }

            if (_breakdown.IsEmpty)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Either there are no parts, or cost analysis is still running.", HighLogic.Skin.label, GUILayout.Width(500));
                GUILayout.EndHorizontal();
                return UITab.CostBreakdown;
            }

            Part newHoveredPart = Mouse.HoveredPart;
            if (newHoveredPart != null && EventSystem.current.IsPointerOverGameObject())
                newHoveredPart = null;
            if (newHoveredPart != _hoveredPart)
            {
                _hoveredPart = newHoveredPart;
                if (_hoveredPart != null && _breakdown.TryGetEntry(_hoveredPart, out Entry entry) && _costRects.TryGetValue(entry, out Rect r))
                {
                    float rowMid = r.y + r.height / 2f;
                    _partCostsScroll.y = Mathf.Max(0f, rowMid - 150f);
                }
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("Total Effective Cost", "Effective cost is a metric that includes the various cost multiplier tags attached to each part and resource.\n" +
                "This is usually the preferred metric for cost comparison between different rockets."), HighLogic.Skin.label, GUILayout.Width(312));
            GUILayout.Label($"{vessel.effectiveCost:N2}", RightLabel, GUILayout.Width(144));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("Effective Cost after Leader effects (conditional only)", "Unconditional integration speed buffs/debuffs are ignored."), HighLogic.Skin.label, GUILayout.Width(312));
            GUILayout.Label($"{vessel.ModifiedEC:N2}", RightLabel, GUILayout.Width(144));
            GUILayout.EndHorizontal();

            DrawHorizontalSeparator();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Part Name", BoldLabel, GUILayout.Width(312));
            GUILayout.Label(new GUIContent("Ind. Effective Cost", "Global effective-cost modifiers are not included unless they originate from the part."), BoldRightLabel, GUILayout.Width(144));
            GUILayout.EndHorizontal();

            _partCostsScroll = GUILayout.BeginScrollView(_partCostsScroll, GUILayout.Height(300), GUILayout.Width(500));

            Entry newHoveredEntry = DummyEntry;

            foreach (var kvp in _breakdown.SortedEntries)
            {
                Entry entry = kvp.Key;
                int multiplicity = kvp.Value;
                if (Event.current.type == EventType.Repaint && _hoveredPart != null && _breakdown.TryGetEntry(_hoveredPart, out Entry hoveredEntry) &&
                    entry.Equals(hoveredEntry) && _costRects.TryGetValue(hoveredEntry, out Rect highlightRect))
                {
                    GUI.DrawTexture(highlightRect, HighlightRowTex);
                }
                GUILayout.BeginHorizontal();
                string name = entry.Name;
                if (multiplicity > 1)
                    name = $"{multiplicity} x " + name;
                GUILayout.Label(name, BoldLabel, GUILayout.Width(312));
                GUIContent costAndTooltip = new GUIContent(FormatCostAndMultiplier(entry.EffectiveCost * multiplicity, entry.EffectiveCostModifier),
                                               FormatCostAndMultiplier(entry.EffectiveCost, entry.EffectiveCostModifier) + " per part");
                GUILayout.Label(costAndTooltip, RightLabel, GUILayout.Width(144));
                GUILayout.EndHorizontal();
                if (Event.current.type == EventType.Repaint)
                {
                    Rect rowRect = GUILayoutUtility.GetLastRect();
                    _costRects[entry] = rowRect;
                    if (rowRect.Contains(Event.current.mousePosition))
                        newHoveredEntry = entry;
                }
            }
            GUILayout.EndScrollView();
            GUILayout.BeginVertical();
            try
            {
                RenderToolingPreviewButton();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
            GUILayout.EndVertical();

            if (Event.current.type == EventType.Repaint && !newHoveredEntry.Equals(_hoveredEntry))
            {
                ChangeHoveredEntry(newHoveredEntry);
            }

            return UITab.CostBreakdown;
        }

        private void ChangeHoveredEntry(Entry newHoveredEntry)
        {
            if (_cachedHighlightedParts.Count != 0)
            {
                foreach (Part p in _cachedHighlightedParts)
                {
                    p.SetHighlightDefault();
                }
                _cachedHighlightedParts.Clear();
            }
            _hoveredEntry = newHoveredEntry;
            if (!_hoveredEntry.Equals(DummyEntry))
            {
                _cachedHighlightedParts.AddRange(_breakdown.GetParts(_hoveredEntry));
                foreach (Part p in _cachedHighlightedParts)
                {
                    p.SetHighlightColor(Color.yellow);
                    p.SetHighlightType(Part.HighlightType.AlwaysOn);
                }
            }
        }

        private void ShipModifiedEvent(ShipConstruct ship)
        {
            float now = Time.time;
            if (_lastUpdateTrigger < now)
            {
                if (_activeUpdate != null)
                    UIHolder.Instance?.StopCoroutine(_activeUpdate);
                _lastUpdateTrigger = now;
                _activeUpdate = Update(ship);
                UIHolder.Instance?.StartCoroutine(_activeUpdate);
            }
        }

        private IEnumerator Update(ShipConstruct ship)
        {
            // Stall a frame.
            yield return null;
            _breakdown.Update(ship);
        }

        private void RenderToolingPreviewButton()
        {
            var c = new GUIContent("Press to preview fully tooled integration time & cost", "Hold the button pressed and watch the cost & time values change in the Integration Info window");
            if (GUILayout.RepeatButton(c, HighLogic.Skin.button, GUILayout.Width(500)))
            {
                if (!_isToolingTempDisabled)
                {
                    _isToolingTempDisabled = true;
                    ToolingManager.Instance.SetFullyTooledPreview(true);
                }
            }
            else if (_isToolingTempDisabled && Event.current.type == EventType.Repaint)   // button events are handled on the Repaint pass
            {
                _isToolingTempDisabled = false;
                ToolingManager.Instance.SetFullyTooledPreview(false);
            }
        }

        private static string FormatCostAndMultiplier(double cost, double multiplier)
        {
            string ret = $"{cost * multiplier:N2}";
            const double eps = 0.001;
            if (Math.Abs(multiplier - 1) > eps)
            {
                ret = $"<color={CurrencyModifierQueryRP0.TextStylingColor(multiplier < 1, true)}>({LocalizationHandler.FormatRatioAsPercent(multiplier)})</color> " + ret;
            }
            return ret;
        }
    }

}
