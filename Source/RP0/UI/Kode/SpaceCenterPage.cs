using System.Collections.Generic;
using KodeKit;
using KodeUI;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// One tab of Space Center Management. Its view state lives as long as the window's view, across rebuilds and scenes.
    /// </summary>
    public abstract class SpaceCenterPage
    {
        /// <summary>The window the page is in.</summary>
        protected SpaceCenterView View { get; private set; }

        internal void Attach(SpaceCenterView view) => View = view;

        /// <summary>The tab's title, without its count.</summary>
        public abstract string Title { get; }

        /// <summary>The number shown after the tab's title, -1 for none.</summary>
        public virtual int Count => -1;

        /// <summary>Adds the page's contents to its tab page. Called after <see cref="Refresh"/>, each time the window is built.</summary>
        public abstract void Build(KodeWindow w, Layout page);

        /// <summary>Reads what the page shows from the game, while the tab is shown.</summary>
        public abstract void Refresh();

        /// <summary>
        /// A number for what the page builds: it changes when a row or a fixed text the page built changes, so the window is
        /// built again.
        /// </summary>
        public abstract int Shape();

        /// <summary>The scene is ending: forget objects and values of the current game. See <see cref="RP1View.OnSceneEnd"/>.</summary>
        public virtual void OnSceneEnd() { }

        /// <summary>Refreshes at the next frame, after an action changed what the window shows.</summary>
        protected void RefreshSoon() => View.RefreshSoon();

        private static readonly string[] StaffStepLabels = { "1", "10", "100", "Max" };

        // the step of the hire, fire and assign buttons, shared by the engineer and researcher tiles for the game session
        private static int _staffStepIndex;

        /// <summary>The staff step picked, one of <see cref="Staffing.Steps"/>.</summary>
        protected static int StaffStep => Staffing.Steps[_staffStepIndex];

        /// <summary>The picker of <see cref="StaffStep"/>, in a row of its own.</summary>
        protected void StaffStepPicker(KodeWindow w, UIObject parent)
        {
            Layout row = KodeWindow.Row(parent);
            KodeWindow.Label(row, "Step");
            w.Segmented(row, StaffStepLabels, () => _staffStepIndex, i =>
            {
                _staffStepIndex = i;
                RefreshSoon();
            }, ChoiceStyle.Joined, "Staff step");
            Tooltips.Add(row.gameObject, "How many staff the hire, fire and assign buttons act on. Max: as many as possible.");
        }

        protected static string HireText(HireFireQuote q) => q.HireCost > 0
            ? $"Hire {q.HireAmount:N0} · {RP1View.Funds}{q.HireCost:N0}"
            : $"Hire {q.HireAmount:N0} · free";

        protected static string FireText(HireFireQuote q) => $"Fire {q.FireAmount:N0}";

        /// <summary>
        /// The page's list column on the left and the properties column on the right. <paramref name="right"/> is null in the
        /// compact window, which shows only the list.
        /// </summary>
        protected static Layout SplitColumns(Layout page, out Layout right)
        {
            Layout columns = RP1View.Columns(page);
            Layout left = RP1View.Column(columns, SpaceCenterView.LeftWidth);
            right = SpaceCenterView.IsCompact ? null : RP1View.Column(columns, SpaceCenterView.RightWidth);
            return left;
        }

        protected static void Note(KodeWindow w, UIObject parent, string text)
        {
            UIText t = w.Wrap(w.BoundLabel(parent, () => text, true));
            KodeWindow.ToneText(t, Tone.Dim);
        }

        protected static void Fit<T>(List<T> lines, int count) where T : new()
        {
            while (lines.Count < count)
                lines.Add(new T());
            if (lines.Count > count)
                lines.RemoveRange(count, lines.Count - count);
        }

        /// <summary>A cost as the budget shows it: negative amounts in parentheses.</summary>
        protected static string Money(double v, string format) => v < 0 ? $"({(-v).ToString(format)})" : v.ToString(format);

        /// <summary>The big name at the top of a page's properties.</summary>
        protected static UIText BigTitle(UIObject parent, string text)
        {
            UIText name = KodeWindow.Label(parent, text);
            KodeWindow.Styled(name.gameObject, th => name.tmpText.fontSize = UnityEngine.Mathf.Round(th.FontSize * 1.6f));
            return name;
        }
    }
}
