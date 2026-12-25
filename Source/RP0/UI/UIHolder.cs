using UnityEngine;
using KSP.UI.Screens;
using ROUtils;
using System.Collections.Generic;

namespace RP0
{
    /// <summary>
    /// The RP-1 toolbar button and the old UI's RP-1 window. With the new UI on, the button shows and hides the windows of the
    /// new UI, and the old window with them if the old UI is on too.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.AllGameScenes, false)]
    public class UIHolder : MonoBehaviour
    {
        private bool _isGuiEnabled = false;
        private Stack<bool> _wasGuiEnabled = new Stack<bool>();
        private ApplicationLauncherButton _button;
        private TopWindow _tw;

        public static UIHolder Instance { get; protected set; }

        // the parts of RP-1 that the new UI shows don't run in missions
        private static bool ControlsNewUI => KCTSettings.UseNewUI && !KSPUtils.CurrentGameIsMission();

        private static bool HasOldWindow => KCTSettings.UseLegacyUI && HighLogic.LoadedScene != GameScenes.TRACKSTATION;

        protected void Awake()
        {
            if (Instance != null)
                Destroy(Instance);

            Instance = this;

            GameEvents.onGUIApplicationLauncherReady.Add(OnGuiAppLauncherReady);
            GameEvents.onGameSceneLoadRequested.Add(OnSceneChange);
        }

        protected void Start()
        {
            _tw = new TopWindow();
            _tw.Start();

            Tooltip.RecreateInstance();    // Need to make sure that a new Tooltip instance is created after every scene change
        }

        protected void OnDestroy()
        {
            _tw.Destroy();
            _tw = null;
            GameEvents.onGUIApplicationLauncherReady.Remove(OnGuiAppLauncherReady);
            GameEvents.onGameSceneLoadRequested.Remove(OnSceneChange);
            if (_button != null)
            {
                ApplicationLauncher.Instance.RemoveModApplication(_button);
            }

            if (Instance == this)
                Instance = null;
        }

        protected void OnGUI()
        {
            if (_isGuiEnabled && !Milestones.NewspaperUI.IsOpen)
                _tw.OnGUI();
        }

        protected void Update()
        {
            UpdateButton();
        }

        public void HideIfShowing()
        {
            _wasGuiEnabled.Push(_isGuiEnabled);
            HideWindow();
            RefreshButton();
        }

        public void ShowIfWasHidden()
        {
            if (_wasGuiEnabled.Pop())
                ShowWindow();
            RefreshButton();
        }

        public void ShowWindow()
        {
            _isGuiEnabled = true;
        }

        public void HideWindow()
        {
            _isGuiEnabled = false;
        }

        private void OnSceneChange(GameScenes s)
        {
            if (s == GameScenes.FLIGHT)
                HideWindow();
        }

        private void OnGuiAppLauncherReady()
        {
            UpdateButton();
        }

        private void OnLeftClick()
        {
            if (!ControlsNewUI)
            {
                _isGuiEnabled = !_isGuiEnabled;
            }
            else if (SpaceCenterManagement.Instance != null)
            {
                KCT_GUI.ClickToggle();
                _isGuiEnabled = KCT_GUI.IsToolbarWindowOpen;
            }
            RefreshButton();
        }

        private void OnRightClick()
        {
            if (ControlsNewUI)
                KCT_GUI.OnRightClick();
        }

        /// <summary>
        /// Makes the button look pressed while its windows are shown. The old window has no close button, so it closes when the
        /// button goes off.
        /// </summary>
        public void RefreshButton()
        {
            if (!HasOldWindow || (ControlsNewUI && !KCT_GUI.IsToolbarWindowOpen))
                HideWindow();
            if (_button == null)
                return;

            if (ControlsNewUI ? KCT_GUI.IsToolbarWindowOpen : _isGuiEnabled)
                _button.SetTrue(false);
            else
                _button.SetFalse(false);
        }

        /// <summary>
        /// Adds the button while it has a window to open, and removes it otherwise. The player can switch the UI while the scene is loaded.
        /// </summary>
        private void UpdateButton()
        {
            if (!ApplicationLauncher.Ready || (ControlsNewUI || HasOldWindow) == (_button != null))
                return;

            if (_button != null)
            {
                ApplicationLauncher.Instance.RemoveModApplication(_button);
                _button = null;
                HideWindow();
                return;
            }

            _button = ApplicationLauncher.Instance.AddModApplication(
                null,
                null,
                null,
                null,
                null,
                null,
                ApplicationLauncher.AppScenes.ALWAYS & ~ApplicationLauncher.AppScenes.MAINMENU,
                GameDatabase.Instance.GetTexture("RP-1/maintecost", false));
            _button.onLeftClick = OnLeftClick;
            _button.onRightClick = OnRightClick;
            RefreshButton();
        }
    }
}
