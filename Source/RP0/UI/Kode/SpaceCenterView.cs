using System;
using System.Collections.Generic;
using KodeKit;
using KodeUI;
using ROUtils;
using TMPro;
using UnityEngine;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// Space Center Management: the project that finishes next, and the work of the active space center in tabs: its launch
    /// complexes, constructions, research, and every project together.
    /// </summary>
    public class SpaceCenterView : RP1View
    {
        internal const float LeftWidth = 440;
        internal const float RightWidth = 420;
        private const float RefreshInterval = 0.5f;

        private enum TabId { LaunchComplexes, Constructions, Research, AllProjects }

        // the tab shown, kept for the game session
        private static TabId _tab = TabId.LaunchComplexes;

        private readonly LaunchComplexesPage _lcs = new LaunchComplexesPage();
        private readonly ConstructionsPage _constructions = new ConstructionsPage();
        private readonly ResearchPage _research = new ResearchPage();
        private readonly AllProjectsPage _all = new AllProjectsPage();
        private readonly List<TabId> _tabs = new List<TabId>();
        private readonly List<int> _counts = new List<int>();

        private float _nextRefresh;
        private int _builtShape;
        private string _next = "", _nextTime = "";

        private static NextProjectInfo NextProject => KCT_GUI.NextProject;

        public SpaceCenterView()
        {
            _lcs.Attach(this);
            _constructions.Attach(this);
            _research.Attach(this);
            _all.Attach(this);
        }

        /// <summary>The window shows only the lists of its tabs, not the properties of the selected item.</summary>
        internal static bool IsCompact => KCTSettings.IsSpaceCenterCompact;

        protected override string Title => "Space Center Management";
        protected override float MinWidth => IsCompact ? LeftWidth + 16 : LeftWidth + RightWidth + 24;
        protected override string AgentName => "RP0.SpaceCenter";
        protected override Vector2 DefaultPosition => new Vector2(200, 80);

        /// <summary>Open with the legacy Space Center Management window, while the new UI is on.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.GUIStates.ShowBuildList;
            set
            {
                KCT_GUI.GUIStates.ShowBuildList = value;
                if (!value)
                    KCT_GUI.GUIStates.ShowBLPlus = false;
                KCT_GUI.OnMainGuiVisibilityChanged();
            }
        }

        public override bool AvailableInScene =>
            SpaceCenterManagement.Instance?.ActiveSC != null && SCMSaveSettings.Instance?.Enabled == true && !Milestones.NewspaperUI.IsOpen &&
            (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedSceneIsEditor || HighLogic.LoadedSceneIsFlight ||
             HighLogic.LoadedScene == GameScenes.TRACKSTATION);

        /// <summary>Opens the window on <paramref name="lc"/>, with <paramref name="vesselId"/> selected when it is one of its vessels.</summary>
        public static void Show(LaunchComplex lc, Guid vesselId = default)
        {
            SpaceCenterView view = KodeUIHost.Get<SpaceCenterView>();
            view._lcs.Show(lc.ID, vesselId);
            view.Open(TabId.LaunchComplexes);
        }

        /// <summary>Shows <paramref name="c"/> in the Constructions tab.</summary>
        internal void ShowConstruction(ConstructionProject c)
        {
            _constructions.Select(c);
            Open(TabId.Constructions);
        }

        private void Open(TabId tab)
        {
            _tab = tab;
            if (IsOpen && Window != null)
                RequestRebuild();
            IsOpen = true;
            Window?.Behaviour.BringToFront();
        }

        private SpaceCenterPage PageOf(TabId tab)
        {
            switch (tab)
            {
                case TabId.Constructions: return _constructions;
                case TabId.Research: return _research;
                case TabId.AllProjects: return _all;
                default: return _lcs;
            }
        }

        protected override void BuildContents(KodeWindow w)
        {
            RefreshTabs();
            RefreshHeader();
            SpaceCenterPage shown = PageOf(_tab);
            shown.Refresh();
            _builtShape = Shape();

            TitleBar(w);
            NextRow(w, w.Root);

            var titles = new string[_tabs.Count];
            for (int i = 0; i < _tabs.Count; i++)
                titles[i] = _counts[i] >= 0 ? $"{PageOf(_tabs[i]).Title} ({_counts[i]})" : PageOf(_tabs[i]).Title;
            Layout[] pages = w.Tabs(w.Root, titles, () => Math.Max(0, _tabs.IndexOf(_tab)), i =>
            {
                if (_tabs[i] == _tab)
                    return;
                _tab = _tabs[i];
                RequestRebuild();
            }, "Tab");
            // only the shown page is built: a badge built in a hidden page keeps a wrong size when the page is shown
            shown.Build(w, pages[Math.Max(0, _tabs.IndexOf(_tab))]);
        }

        // ---- header ----

        /// <summary>The compact switch and the settings in the title bar. The date and the funds are in KSP's own UI.</summary>
        private void TitleBar(KodeWindow w)
        {
            // a text button: TitleButton is sized for an icon
            UIButton compact = KodeWindow.Button(w.TitleRow, IsCompact ? "Expand" : "Compact", () =>
            {
                KCTSettings.SetSpaceCenterCompact(!IsCompact);
                RequestRebuild();
            });
            compact.transform.SetSiblingIndex(w.CloseButton.transform.GetSiblingIndex());
            KodeWindow.NameButton(compact, "compact");
            Tooltips.Add(compact.gameObject, IsCompact
                ? "Show the properties of the selected item beside each list"
                : "Show only the lists, in a narrower window");

            if (HighLogic.LoadedScene != GameScenes.SPACECENTER)
                return;
            // a text button: TitleButton is sized for an icon
            UIButton settings = KodeWindow.Button(w.TitleRow, "Settings", KCT_GUI.OpenSettingsFromBuildList);
            settings.transform.SetSiblingIndex(w.CloseButton.transform.GetSiblingIndex());
            KodeWindow.NameButton(settings, "settings");
            Tooltips.Add(settings.gameObject, "Open the space center settings in place of this window");
        }

        private void NextRow(KodeWindow w, UIObject parent)
        {
            Layout r = KodeWindow.Row(parent);
            KodeWindow.ToneText(KodeWindow.Label(r, "Next"), Tone.Dim);
            UIText next = w.BoundLabel(r, () => _next, true);
            next.tmpText.overflowMode = TextOverflowModes.Ellipsis;
            Tooltips.Add(next.gameObject, () => _next);
            UIText time = w.BoundLabel(r, "000d 00:00:00", () => _nextTime);
            time.tmpText.alignment = TextAlignmentOptions.Right;

            if (HighLogic.LoadedSceneIsEditor)
                return;

            UIButton day = KodeWindow.Button(r, "+1 day", () => KCTWarpController.WarpBy(KCTWarpController.Day));
            KodeWindow.NameButton(day, "warp:day");
            Tooltips.Add(day.gameObject, () => $"Warp one day ahead. Funds gain/loss until then: {Funds}{SpaceCenterManagement.Instance.GetBudgetDelta(KCTWarpController.Day):N0}");
            BindEnabled(w, day, () => KCTWarpController.CanWarpBy);

            UIButton warp = KodeWindow.Button(r, "Warp to next", KCTWarpController.WarpToNextOrStop);
            KodeWindow.NameButton(warp, "warp:next");
            BindText(w, warp, () => KCTWarpController.IsWarping ? "Stop warp" : "Warp to next");
            Tooltips.Add(warp.gameObject, () => KCTWarpController.IsWarping ? "Stop the time warp"
                : double.IsNaN(NextProject.BudgetDelta) ? "Warp to the end of the next project"
                : $"Warp to the end of the next project. Funds gain/loss until then: {Funds}{NextProject.BudgetDelta:N0}");
            w.Visible(warp.gameObject, () => NextProject.CanWarp);
        }

        // ---- refresh ----

        protected override void BeforeSync()
        {
            if (Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            RefreshTabs();
            RefreshHeader();
            PageOf(_tab).Refresh();
            if (Shape() != _builtShape)
                RequestRebuild();
        }

        public override void OnSceneEnd()
        {
            _lcs.OnSceneEnd();
            _constructions.OnSceneEnd();
            _research.OnSceneEnd();
            _all.OnSceneEnd();
        }

        /// <summary>Refreshes at the next frame, after an action changed what the window shows.</summary>
        internal void RefreshSoon() => _nextRefresh = 0;

        private void RefreshTabs()
        {
            _tabs.Clear();
            _tabs.Add(TabId.LaunchComplexes);
            if (KSPUtils.CurrentGameIsCareer())
                _tabs.Add(TabId.Constructions);
            if (KSPUtils.CurrentGameHasScience())
                _tabs.Add(TabId.Research);
            _tabs.Add(TabId.AllProjects);
            if (!_tabs.Contains(_tab))
                _tab = TabId.LaunchComplexes;

            _counts.Clear();
            foreach (TabId t in _tabs)
                _counts.Add(PageOf(t).Count);
        }

        private void RefreshHeader()
        {
            NextProject.Update();
            // the KAC alarm follows the next project while a Space Center Management window is open
            NextProject.UpdateAlarm();
            if (NextProject.Project == null)
            {
                _next = "No active projects";
                _nextTime = string.Empty;
                return;
            }
            _next = string.IsNullOrEmpty(NextProject.Location) ? NextProject.Name : $"{NextProject.Name} · {NextProject.Location}";
            _nextTime = RP0DTUtils.GetColonFormattedTime(NextProject.TimeLeft);
        }

        /// <summary>
        /// A number for what the view builds: it changes with the tabs, their counts and the shown page's shape, so the view is
        /// built again.
        /// </summary>
        private int Shape()
        {
            unchecked
            {
                int h = (int)_tab;
                foreach (TabId t in _tabs)
                    h = h * 31 + (int)t;
                foreach (int c in _counts)
                    h = h * 31 + c;
                return h * 31 + PageOf(_tab).Shape();
            }
        }
    }
}
