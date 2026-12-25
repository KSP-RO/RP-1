using System;
using System.Collections.Generic;
using KodeKit;
using KodeUI;
using UnityEngine;

namespace RP0.Views
{
    /// <summary>
    /// One RP-1 window drawn with KodeKit. The view builds widgets and binds them to RP-1's models; KodeUIHost creates,
    /// syncs and destroys its window.
    /// </summary>
    public abstract class RP1View
    {
        /// <summary>
        /// The funds icon, as stock KSP shows it in TextMeshPro texts: KSP's TMP font has no √. Not for table cells, whose
        /// columns are sized by the characters of their text, markup included.
        /// </summary>
        public const string Funds = "<sprite=\"CurrencySpriteAsset\" name=\"Funds\" tint=1>";

        // where each window was last placed, kept for the game session
        private static readonly Dictionary<Type, Vector2> _positions = new Dictionary<Type, Vector2>();

        private bool _beforeSyncFailed;

        public KodeWindow Window { get; private set; }

        /// <summary>The player wants the window open. The host shows it when the scene and the UI allow.</summary>
        public virtual bool IsOpen { get; set; }

        /// <summary>
        /// A legacy window shows the same thing now, so the player isn't stuck when this window can't be built.
        /// </summary>
        public virtual bool HasLegacyWindow => KCTSettings.UseLegacyUI;

        /// <summary>Hides an open window for a while, e.g. while a stock dialog it opened is shown.</summary>
        public bool Suspended { get; set; }

        /// <summary>Set when the window's structure must change; the host destroys and builds the view again.</summary>
        public bool RebuildRequested { get; protected set; }

        protected abstract string Title { get; }

        protected abstract float MinWidth { get; }

        /// <summary>The window's name for the agent bridge, the same in every language.</summary>
        protected abstract string AgentName { get; }

        /// <summary>Top-left corner in screen pixels the first time the window opens.</summary>
        protected virtual Vector2 DefaultPosition => new Vector2(300, 120);

        /// <summary>Whether the window can be shown in the current scene and game.</summary>
        public virtual bool AvailableInScene => true;

        /// <summary>Adds the window's contents. Called once per build.</summary>
        protected abstract void BuildContents(KodeWindow w);

        /// <summary>Per-frame work of the view, before the bindings run.</summary>
        protected virtual void BeforeSync() { }

        public void Build(RectTransform canvas)
        {
            RebuildRequested = false;
            Window = new KodeWindow(canvas, Title, MinWidth, Vector2.zero);
            Window.ModuleName = AgentName;
            Window.OnClose = () => IsOpen = false;
            BuildContents(Window);
            Canvas.ForceUpdateCanvases();
            Window.Behaviour.ScreenTopLeft = _positions.TryGetValue(GetType(), out Vector2 p) ? p : OnScreen(DefaultPosition);
            Window.Behaviour.Moved = b => _positions[GetType()] = b.ScreenTopLeft;
            Window.Behaviour.BringToFront();
            Window.RecoverFocus(this);
        }

        /// <summary>The built window's width in screen pixels, which grows with the UI scale.</summary>
        protected float ScreenWidth => ScreenWidthOf(Window);

        /// <summary>The width of a built window in screen pixels.</summary>
        protected static float ScreenWidthOf(KodeWindow window)
        {
            RectTransform rt = window.Root.rectTransform;
            Canvas c = rt.GetComponentInParent<Canvas>();
            return rt.rect.width * (c != null ? c.scaleFactor : 1f);
        }

        // moves a top-left corner left as far as needed for the whole window to fit the screen's width
        private Vector2 OnScreen(Vector2 topLeft) =>
            new Vector2(Mathf.Clamp(topLeft.x, 0, Mathf.Max(0, Screen.width - ScreenWidth)), topLeft.y);

        public void SetVisible(bool visible)
        {
            if (Window.Root.gameObject.activeSelf == visible)
                return;
            if (visible)
                Window.Behaviour.BringToFront();
            else
                OnHidden();
            Window.Root.gameObject.SetActive(visible);
        }

        /// <summary>The window was hidden or destroyed: undo what only holds while it is seen (a held preview, part highlights).</summary>
        protected virtual void OnHidden() { }

        /// <summary>
        /// The scene is ending, and the next one can have another game loaded: forget objects and values of the current game.
        /// KSP makes new crew objects in each scene, even in the same game.
        /// </summary>
        public virtual void OnSceneEnd() { }

        /// <summary>Asks the host to destroy and build the window again.</summary>
        public void RequestRebuild() => RebuildRequested = true;

        /// <summary>
        /// A dialog opened from this window is shown. A rebuild waits for it: it would destroy the dialog's owner, which
        /// dismisses the dialog.
        /// </summary>
        public bool HasOpenDialog =>
            Window?.Root != null && Dialogs.Queue.Current?.Owner is GameObject owner && owner != null &&
            owner.transform.IsChildOf(Window.Root.transform);

        public void Sync()
        {
            try
            {
                BeforeSync();
            }
            catch (Exception e)
            {
                if (!_beforeSyncFailed)
                {
                    _beforeSyncFailed = true;
                    RP0Debug.LogError($"The update of the \"{Title}\" window threw (logged once, its bindings still update):");
                    Debug.LogException(e);
                }
            }
            Window.Sync();
        }

        /// <summary>
        /// Destroys the window. <paramref name="rebuilding"/>: the window is built again right away, so a field being edited
        /// keeps its edit.
        /// </summary>
        public void Destroy(bool rebuilding = false)
        {
            if (Window == null)
                return;
            OnHidden();
            Window.Undo?.Detach();
            if (rebuilding)
                Window.RememberFocus(this);
            else
                Window.EndFocusedEdit();
            if (Window.Root != null)
                UnityEngine.Object.Destroy(Window.Root.gameObject);
            Window = null;
        }

        /// <summary>A row of columns, aligned at the top.</summary>
        internal static Layout Columns(UIObject parent)
        {
            Layout l = parent.Add<Layout>("Columns");
            l.Horizontal().ControlChildSize(true, true).ChildForceExpand(false, false).Spacing(8).ChildAlignment(TextAnchor.UpperLeft);
            l.FlexibleLayout(1, 0);
            l.Finish();
            return l;
        }

        /// <summary>One column of <see cref="Columns"/>.</summary>
        internal static Layout Column(UIObject parent, float width)
        {
            Layout l = parent.Add<Layout>("Column");
            l.Vertical().ControlChildSize(true, true).ChildForceExpand(true, false).Spacing(4);
            l.PreferredWidth(width);
            l.FlexibleLayout(1, 0);
            l.Finish();
            return l;
        }

        /// <summary>
        /// A fixed-width cell, so cells of several rows line up. With <paramref name="fill"/> its contents stretch to its width.
        /// </summary>
        public static Layout Cell(UIObject parent, float width, bool fill = false)
        {
            Layout l = parent.Add<Layout>("Cell");
            l.Horizontal().ControlChildSize(true, true).ChildForceExpand(fill, false).ChildAlignment(TextAnchor.MiddleCenter);
            l.PreferredWidth(width);
            l.FlexibleLayout(0, -1);
            l.Finish();
            return l;
        }

        /// <summary>
        /// The element takes only the width its row has left, so a long text can't push the cells after it out of line. Give
        /// its text an ellipsis.
        /// </summary>
        public static void FillLeftover(GameObject go)
        {
            var le = go.GetComponent<UnityEngine.UI.LayoutElement>() ?? go.AddComponent<UnityEngine.UI.LayoutElement>();
            le.minWidth = 0;
            le.preferredWidth = 0;
            le.flexibleWidth = 1;
        }

        /// <summary>A menu bar in a row keeps the width of its triggers, and leaves the rest of the row to the other elements.</summary>
        public static void KeepMenuWidth(MenubarView bar)
        {
            var le = bar.GetComponent<UnityEngine.UI.LayoutElement>();
            if (le != null)
                le.flexibleWidth = -1;
        }

        /// <summary>A progress pill: its fraction as a percent, with moving stripes while <paramref name="running"/>.</summary>
        internal static KodeWindow.MeterHandle Pill(KodeWindow w, UIObject parent, Func<double> fraction, Func<bool> running)
        {
            var model = new KodeKit.Headless.GaugeModel(fraction, null, null, null, null, null, (b, v) => b.Append(v * 100, 1).Append(" %")) { Label = "Progress" };
            return w.PillProgress(parent, model, "100.0 %", running);
        }

        /// <summary>A progress pill that keeps the width of its text and doesn't grow with the row.</summary>
        internal static void FixedPill(KodeWindow w, UIObject parent, Func<double> fraction, Func<bool> running)
        {
            KodeWindow.MeterHandle pill = Pill(w, parent, fraction, running);
            pill.gameObject.GetComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 0;
        }

        /// <summary>The tooltip of a button that warps to the end of <paramref name="p"/>.</summary>
        internal static string WarpTip(ISpaceCenterProject p) =>
            $"Warp to the end. Funds gain/loss until then: {Funds}{KCTWarpController.BudgetDeltaUntilDone(p):N0}";

        /// <summary>Turns a button on or off as <paramref name="enabled"/> says, checked every frame.</summary>
        public static void BindEnabled(KodeWindow w, UIButton b, Func<bool> enabled)
        {
            var button = b.GetComponent<UnityEngine.UI.Button>();
            button.interactable = enabled();
            w.AddSync(() =>
            {
                bool e = enabled();
                if (button.interactable != e)
                    button.interactable = e;
            });
        }

        /// <summary>Keeps the button's text on <paramref name="text"/>, checked every frame.</summary>
        public static void BindText(KodeWindow w, UIButton b, Func<string> text)
        {
            string last = null;
            w.AddSync(() =>
            {
                string s = text();
                if (s == last)
                    return;
                last = s;
                b.ChildText.Text(s);
            });
        }
    }
}
