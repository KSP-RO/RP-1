using System;
using System.Collections.Generic;
using KodeKit;
using KodeUI;

namespace RP0.Views
{
    /// <summary>A window made of <see cref="RP1Panel"/>s: a tab for each, or no tabs when it has only one.</summary>
    public abstract class PanelView : RP1View
    {
        private class Tab
        {
            public string Title;
            public RP1Panel Panel;
            public Func<bool> Available;
        }

        private readonly List<Tab> _all = new List<Tab>();
        private readonly List<Tab> _tabs = new List<Tab>();
        private readonly HashSet<RP1Panel> _built = new HashSet<RP1Panel>();
        private Tab _selected;
        private Tab _shown;

        /// <summary>Adds a panel. <paramref name="available"/>: whether the current scene and game have it.</summary>
        protected void Add(string title, RP1Panel panel, Func<bool> available)
        {
            panel.Attach(this);
            _all.Add(new Tab { Title = title, Panel = panel, Available = available });
        }

        /// <summary>The current scene and game have at least one of the panels.</summary>
        protected bool HasPanels
        {
            get
            {
                foreach (Tab t in _all)
                {
                    if (t.Available())
                        return true;
                }
                return false;
            }
        }

        private int SelectedIndex => Math.Max(0, _tabs.IndexOf(_selected));

        /// <summary>Shows the tab of <paramref name="panel"/>.</summary>
        protected void Select(RP1Panel panel) => _selected = _all.Find(t => t.Panel == panel);

        protected override void BuildContents(KodeWindow w)
        {
            _tabs.Clear();
            foreach (Tab t in _all)
            {
                if (t.Available())
                    _tabs.Add(t);
            }

            _built.Clear();
            if (_tabs.Count == 1)
            {
                BuildPanel(w, KodeWindow.Panel(w.Root), _tabs[0].Panel);
                return;
            }

            string[] titles = new string[_tabs.Count];
            for (int i = 0; i < _tabs.Count; i++)
                titles[i] = _tabs[i].Title;
            Layout[] pages = w.Tabs(w.Root, titles, () => SelectedIndex, i => _selected = _tabs[i], "Tab");
            for (int i = 0; i < _tabs.Count; i++)
            {
                RP1Panel panel = _tabs[i].Panel;
                int index = i;
                w.LazyPanel(pages[i], () => SelectedIndex == index, p => BuildPanel(w, p, panel));
            }
        }

        private void BuildPanel(KodeWindow w, Layout page, RP1Panel panel)
        {
            panel.Build(w, page);
            _built.Add(panel);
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
