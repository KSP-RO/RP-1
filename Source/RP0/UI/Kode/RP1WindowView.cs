using System.Collections.Generic;
using KodeKit;
using KodeUI;
using UnityEngine;
using UITab = RP0.UIBase.UITab;

namespace RP0.Views
{
    /// <summary>
    /// The RP-1 window on KodeKit: the toolbar button's window, with the legacy window's tabs. The open state and the tab are
    /// the legacy window's, so both UIs show the same.
    /// </summary>
    public class RP1WindowView : RP1View
    {
        private class Tab
        {
            public UITab Id;
            public string Title;
            public RP1Panel Panel;
        }

        private readonly List<Tab> _all = new List<Tab>();
        private readonly List<Tab> _tabs = new List<Tab>();
        private readonly HashSet<RP1Panel> _built = new HashSet<RP1Panel>();
        private Tab _shown;

        public RP1WindowView()
        {
            Add(UITab.Budget, "Budget", new BudgetPanel());
            Add(UITab.Tooling, "Tooling", new ToolingPanel());
            Add(UITab.CostBreakdown, "Cost Breakdown", new CostBreakdownPanel());
            Add(UITab.Astronauts, "Astronauts", new AstronautsPanel());
            Add(UITab.Training, "Training", new TrainingPanel(() => Select(UITab.Astronauts)));
            Add(UITab.Avionics, "Avionics", new AvionicsPanel());
            Add(UITab.Contracts, "Settings", new GameSettingsPanel());
            Add(UITab.CareerLog, "Career Log", new CareerLogPanel());
        }

        private void Add(UITab id, string title, RP1Panel panel)
        {
            panel.Attach(this);
            _all.Add(new Tab { Id = id, Title = title, Panel = panel });
        }

        protected override string Title => "RP-1";
        protected override float MinWidth => 600;
        protected override string AgentName => "RP0.Main";
        // right of the legacy window, which opens at (500, 240)
        protected override Vector2 DefaultPosition => new Vector2(1100, 240);

        /// <summary>Open with the legacy RP-1 window (the toolbar button), while the new UI is on.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && UIHolder.Instance != null && UIHolder.Instance.IsShowing && !Milestones.NewspaperUI.IsOpen;
            set
            {
                if (!value)
                    UIHolder.Instance?.Close();
            }
        }

        public override bool AvailableInScene => HighLogic.CurrentGame != null && UIHolder.Instance != null;

        /// <summary>The tab a page without a tab button belongs to.</summary>
        private static UITab MainTabOf(UITab tab)
        {
            switch (tab)
            {
                case UITab.Facilities:
                case UITab.Integration:
                case UITab.Construction:
                case UITab.Programs:
                case UITab.AstronautCosts:
                    return UITab.Budget;
                case UITab.ToolingType:
                    return UITab.Tooling;
                case UITab.NewCourse:
                    return UITab.Training;
                case UITab.Naut:
                    return UITab.Astronauts;
                default:
                    return tab;
            }
        }

        private int SelectedIndex
        {
            get
            {
                UITab id = MainTabOf(TopWindow.CurrentTab);
                for (int i = 0; i < _tabs.Count; i++)
                {
                    if (_tabs[i].Id == id)
                        return i;
                }
                return 0;
            }
        }

        private void Select(UITab id)
        {
            if (MainTabOf(TopWindow.CurrentTab) != id)
                TopWindow.SwitchTabTo(id);
        }

        protected override void BuildContents(KodeWindow w)
        {
            _tabs.Clear();
            foreach (Tab t in _all)
            {
                if (UIBase.IsTabAvailable(t.Id))
                    _tabs.Add(t);
            }

            string[] titles = new string[_tabs.Count];
            for (int i = 0; i < _tabs.Count; i++)
                titles[i] = _tabs[i].Title;

            _built.Clear();
            Layout[] pages = w.Tabs(w.Root, titles, () => SelectedIndex, i => Select(_tabs[i].Id), "Tab");
            for (int i = 0; i < _tabs.Count; i++)
            {
                RP1Panel panel = _tabs[i].Panel;
                int index = i;
                w.LazyPanel(pages[i], () => SelectedIndex == index, p =>
                {
                    panel.Build(w, p);
                    _built.Add(panel);
                });
            }
        }

        protected override void BeforeSync()
        {
            if (_tabs.Count == 0)
                return;
            Tab tab = _tabs[SelectedIndex];
            if (tab != _shown)
            {
                _shown?.Panel.Hide();
                _shown = tab;
            }
            // a tab's page is built in the window's sync, after this
            if (_built.Contains(tab.Panel))
                tab.Panel.Update();
        }

        protected override void OnHidden()
        {
            _shown?.Panel.Hide();
            _shown = null;
        }

        public override void OnSceneEnd()
        {
            foreach (Tab t in _all)
                t.Panel.OnSceneEnd();
        }
    }
}
