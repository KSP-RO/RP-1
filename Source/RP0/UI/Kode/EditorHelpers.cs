using System;
using System.Collections.Generic;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RP0.Views
{
    /// <summary>Highlights parts of the vessel in the editor in yellow while their list row is hovered.</summary>
    internal sealed class PartHighlight
    {
        private readonly List<Part> _parts = new List<Part>();

        public void Set(IEnumerable<Part> parts)
        {
            Clear();
            if (parts == null)
                return;
            foreach (Part p in parts)
            {
                if (p == null)
                    continue;
                p.SetHighlightColor(Color.yellow);
                p.SetHighlightType(Part.HighlightType.AlwaysOn);
                _parts.Add(p);
            }
        }

        public void Clear()
        {
            foreach (Part p in _parts)
            {
                if (p != null)
                    p.SetHighlightDefault();
            }
            _parts.Clear();
        }

        /// <summary>The part under the pointer in the editor, unless the pointer is over a window.</summary>
        public static Part HoveredInEditor()
        {
            Part p = Mouse.HoveredPart;
            if (p != null && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return null;
            return p;
        }

        /// <summary>The row of <paramref name="grid"/> under the pointer, or -1.</summary>
        public static int HoveredRow(TableGrid grid)
        {
            if (grid == null || !(Tooltips.Hover.Hovered is TableGrid.RowHover h))
                return -1;
            return grid.RowKey(h.Row) == h ? h.Row : -1;
        }
    }

    /// <summary>
    /// The button that counts every part as tooled while held, so the integration info shows the fully tooled cost and time.
    /// </summary>
    internal sealed class TooledPreviewButton
    {
        private ButtonModel _model;

        public bool Held { get; private set; }

        /// <summary>The preview began or ended.</summary>
        public Action Changed;

        public UIButton Build(UIObject parent)
        {
            UIButton b = KodeWindow.RepeatButton(parent, "Hold to preview fully tooled integration time & cost", () => { }, out _model);
            KodeWindow.NameButton(b, "previewTooled");
            Tooltips.Add(b.gameObject, "Hold the button pressed and watch the cost & time values change in the Integration Info window");
            _model.Hold.Changed += Apply;
            return b;
        }

        private void Apply()
        {
            bool held = _model != null && _model.Hold.Held;
            if (held == Held)
                return;
            Held = held;
            ToolingManager.Instance?.SetFullyTooledPreview(held);
            Changed?.Invoke();
        }

        /// <summary>Ends the preview, e.g. when the button is no longer shown.</summary>
        public void Release()
        {
            _model?.Hold.Release();
            Apply();
        }
    }
}
