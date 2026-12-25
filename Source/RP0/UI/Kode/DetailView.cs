using KodeKit;
using KodeUI;
using UnityEngine;

namespace RP0.Views
{
    /// <summary>
    /// A window that opens from an icon in the title bar of a main window: Vessel from Integration Info, the others from Space
    /// Center Management. The toolbar button hides and shows it with the main window.
    /// </summary>
    public abstract class DetailView : PanelView
    {
        private const float CascadeStep = 40;

        // where the window opened in this scene, so building it again doesn't move it
        private Vector2? _placed;

        protected abstract DetailWindows Id { get; }

        /// <summary>The name of the window in the ids of the icons that open it.</summary>
        public string LinkName => Id.ToString();

        /// <summary>The icon that opens the window.</summary>
        public abstract Sprite LinkIcon { get; }

        /// <summary>The tooltip of the icons that open the window.</summary>
        public abstract string LinkTip { get; }

        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.IsDetailOpen(Id);
            set => KCT_GUI.SetDetailOpen(Id, value);
        }

        /// <summary>How many steps down the window opens, so that several of them don't cover each other's title bar.</summary>
        protected abstract int CascadeIndex { get; }

        /// <summary>Right of the scene's main window; near the middle of the screen when that window is closed.</summary>
        protected override Vector2 DefaultPosition
        {
            get
            {
                if (_placed.HasValue)
                    return _placed.Value;
                KodeWindow main = HighLogic.LoadedSceneIsEditor ? KodeUIHost.Get<IntegrationInfoView>().Window : KodeUIHost.Get<SpaceCenterView>().Window;
                Vector2 p;
                if (main?.Root != null && main.Root.gameObject.activeInHierarchy)
                {
                    p = main.Behaviour.ScreenTopLeft;
                    p.x += ScreenWidthOf(main);
                }
                else
                {
                    p = new Vector2(Screen.width * 0.4f, Screen.height * 0.15f);
                }
                p += new Vector2(CascadeStep, CascadeStep) * CascadeIndex;
                _placed = p;
                return p;
            }
        }

        // the old UI has these in its RP-1 window, which opens on its own
        public override bool HasLegacyWindow => false;

        public override bool AvailableInScene => HighLogic.CurrentGame != null && !Milestones.NewspaperUI.IsOpen && HasPanels;

        protected override void BuildContents(KodeWindow w)
        {
            // without a main window the toolbar button opens one of these, so they link to each other
            Link<VesselView>(w, DetailWindows.Vessel);
            Link<CrewView>(w, DetailWindows.Crew);
            Link<BudgetView>(w, DetailWindows.Budget);
            base.BuildContents(w);
        }

        private void Link<T>(KodeWindow w, DetailWindows other) where T : DetailView, new()
        {
            if (other != Id)
                WindowLinks.Detail<T>(w, () => SCMSaveSettings.IsPrimarilyDisabled);
        }

        public override void OnSceneEnd()
        {
            base.OnSceneEnd();
            _placed = null;
        }
    }
}
