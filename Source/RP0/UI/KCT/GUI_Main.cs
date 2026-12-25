using System.Collections.Generic;
using UnityEngine;

namespace RP0
{
    public static partial class KCT_GUI
    {
        public static GUIStates GUIStates = new GUIStates();
        public static Stack<GUIStates> PrevGUIStates = new Stack<GUIStates>();
        public static GUIDataSaver GuiDataSaver = new GUIDataSaver();

        private static Rect _centralWindowPosition = new Rect((Screen.width - 150) / 2, (Screen.height - 50) / 2, 150, 50);
        private static Rect _blPlusPosition = new Rect(Screen.width - 500, 40, 100, 1);
        private static Rect _manageLCWindowPosition = new Rect(Screen.width - 880, 40, 450, 1);
        private static Rect _lcResourcesPosition = new Rect(_centralWindowPosition.xMin - 150, _centralWindowPosition.yMin, 250, 200);
        private static Vector2 _scrollPos;
        private static Vector2 _scrollPos2;
        private static GUISkin _windowSkin;
        private static GUIStyle _orangeText;

        // the detail windows the toolbar button hid, opened again by its next press
        private static DetailWindows _hiddenDetails;

        private static bool _unlockEditor;
        private static bool _isKSCLocked = false;
        private static bool _inSCSubscene = false;
        private static bool _rolloutTimeNeedsUpdate = true;
        public static bool InSCSubscene => _inSCSubscene;

        /// <summary>A KCT window that takes the player's attention is open, so clicks on the KSC buildings are locked.</summary>
        public static bool IsKSCLocked => _isKSCLocked;
        private static readonly List<GameScenes> _validScenes = new List<GameScenes> { GameScenes.FLIGHT, GameScenes.EDITOR, GameScenes.SPACECENTER, GameScenes.TRACKSTATION };
        private static GUIStyle _styleLabelRightAlign;
        private static GUIStyle _styleLabelRightAlignYellow;
        private static GUIStyle _styleLabelYellow;
        private static GUIStyle _styleLabelCenterAlign;
        private static GUIStyle _styleTextFieldRightAlign;

        /// <summary>
        /// Max amount of characters that can be entered for the name of a launch complex, pad or vessel.
        /// </summary>
        private const int _MaxNameChars = LCActions.MaxNameChars;

        public static void SetGUIPositions()
        {
            GUISkin oldSkin = GUI.skin;
            if (HighLogic.LoadedScene == GameScenes.SPACECENTER && _windowSkin == null)
                _windowSkin = GUI.skin;
            GUI.skin = _windowSkin;

            if (_validScenes.Contains(HighLogic.LoadedScene) && SpaceCenterManagement.Instance != null)
            {
                if (GUIStates.ShowSettings && KCTSettings.UseLegacyUI)
                    _settingsPosition = DrawWindowWithTooltipSupport(_settingsPosition, "DrawSettingsWindow", "Settings", DrawSettingsWindow);
                if (!SCMSaveSettings.Instance.Enabled)
                    return;

                if (Milestones.NewspaperUI.IsOpen)
                    return;

                if (GUIStates.ShowEditorGUI && KCTSettings.UseLegacyUI)
                    EditorWindowPosition = DrawWindowWithTooltipSupport(EditorWindowPosition, "DrawEditorGUI", "Integration Info", DrawEditorGUI);
                else
                    _rolloutTimeNeedsUpdate = true; // as a simpler workaround, assume that the rollout effect needs updating if Editor GUI isn't already open
                if (GUIStates.ShowSimulationGUI && KCTSettings.UseLegacyUI)
                    _simulationWindowPosition = DrawWindowWithTooltipSupport(_simulationWindowPosition, "DrawSimGUI", "Simulation", DrawSimulationWindow);
                if (GUIStates.ShowSimConfig && KCTSettings.UseLegacyUI)
                    _simulationConfigPosition = DrawWindowWithTooltipSupport(_simulationConfigPosition, "DrawSimConfGUI", "Simulation Configuration", DrawSimulationConfigure);
                if (GUIStates.ShowSimBodyChooser && KCTSettings.UseLegacyUI)
                    _centralWindowPosition = DrawWindowWithTooltipSupport(_centralWindowPosition, "DrawSimBodyGUI", "Choose Body", DrawBodyChooser);
                if (GUIStates.ShowBuildList && KCTSettings.UseLegacyUI)
                {
                    ref Rect pos = ref (HighLogic.LoadedSceneIsEditor ? ref EditorBuildListWindowPosition : ref BuildListWindowPosition);
                    pos = DrawWindowWithTooltipSupport(pos, "DrawBuildListWindow", "Space Center Management", DrawBuildListWindow);
                }
                if (GUIStates.ShowClearLaunch && KCTSettings.UseLegacyUI)
                    _centralWindowPosition = DrawWindowWithTooltipSupport(_centralWindowPosition, "DrawClearLaunch", "Launch site not clear!", DrawClearLaunch);
                if (GUIStates.ShowShipRoster && KCTSettings.UseLegacyUI)
                    _crewListWindowPosition = DrawWindowWithTooltipSupport(_crewListWindowPosition, "DrawShipRoster", "Select Crew", DrawShipRoster);
                if (GUIStates.ShowCrewSelect && KCTSettings.UseLegacyUI)
                    _crewListWindowPosition = DrawWindowWithTooltipSupport(_crewListWindowPosition, "DrawCrewSelect", "Select Crew & Launch", DrawCrewSelect);
                //if (GUIStates.ShowUpgradeWindow)
                //    _upgradePosition = DrawWindowWithTooltipSupport(_upgradePosition, "DrawUpgradeWindow", "Upgrades", DrawUpgradeWindow);
                if (GUIStates.ShowPersonnelWindow && KCTSettings.UseLegacyUI)
                    _personnelPosition = DrawWindowWithTooltipSupport(_personnelPosition, "DrawPersonnelWindow", "Staffing", DrawPersonnelWindow);
                if (GUIStates.ShowBLPlus)
                    _blPlusPosition = DrawWindowWithTooltipSupport(_blPlusPosition, "DrawBLPlusWindow", "Options", DrawBLPlusWindow);
                if (GUIStates.ShowLCManagement && KCTSettings.UseLegacyUI)
                    _manageLCWindowPosition = DrawWindowWithTooltipSupport(_manageLCWindowPosition, "DrawLCManagentWindow", "Launch Complexes", DrawLCManagentWindow);
                if (GUIStates.ShowDismantlePad)
                    _centralWindowPosition = DrawWindowWithTooltipSupport(_centralWindowPosition, "DrawDismantlePadWindow", "Dismantle Pad", DrawDismantlePadOrLCWindow);
                if (GUIStates.ShowDismantleLC)
                    _centralWindowPosition = DrawWindowWithTooltipSupport(_centralWindowPosition, "DrawDismantlePadWindow", "Dismantle Launch Complex", DrawDismantlePadOrLCWindow);
                if (GUIStates.ShowRename)
                    _centralWindowPosition = DrawWindowWithTooltipSupport(_centralWindowPosition, "DrawRenameWindow", "Rename", DrawRenameWindow);
                if (GUIStates.ShowNewPad)
                    _centralWindowPosition = DrawWindowWithTooltipSupport(_centralWindowPosition, "DrawNewPadWindow", "New Launch Pad", DrawNewPadWindow);
                // Not drawn while the new UI is on as well: these windows write their fields into the design every frame,
                // which would undo the edits made in the new UI's window.
                bool legacyOnly = KCTSettings.UseLegacyUI && !KCTSettings.UseNewUI;
                if (GUIStates.ShowNewLC && legacyOnly)
                    _centralWindowPosition = DrawWindowWithTooltipSupport(_centralWindowPosition, "DrawNewLCWindow", "New Launch Complex", DrawNewLCWindow);
                if (GUIStates.ShowModifyLC && legacyOnly)
                    _centralWindowPosition = DrawWindowWithTooltipSupport(_centralWindowPosition, "DrawModifyLCWindow", "Modify Launch Complex", DrawNewLCWindow);
                if (GUIStates.ShowLCResources && legacyOnly)
                    _lcResourcesPosition = DrawWindowWithTooltipSupport(_lcResourcesPosition, "DrawLCResourcesWindow", "Resources", DrawLCResourcesWindow);
                if (GUIStates.ShowFirstRun && KCTSettings.UseLegacyUI)
                    _firstRunWindowPosition = DrawWindowWithTooltipSupport(_firstRunWindowPosition, "DrawFirstRun", "Space Center Setup", DrawFirstRun);
                if (GUIStates.ShowLaunchSiteSelector)
                    _centralWindowPosition = DrawWindowWithTooltipSupport(_centralWindowPosition, "DrawLaunchSiteChooser", "Select Site", DrawLaunchSiteChooser);

                // Only show plans if we don't have a popup
                // or allow overriding if New/ModifyLC is up
                if (_overrideShowBuildPlans || (GUIStates.ShowBuildPlansWindow && !_isKSCLocked && KCTSettings.UseLegacyUI))
                    _buildPlansWindowPosition = DrawWindowWithTooltipSupport(_buildPlansWindowPosition, "DrawBuildPlansWindow", "Plans", DrawBuildPlansWindow);

                // both flags can be true when it's necessary to first show ClearLaunch and then Airlaunch right after that
                // Not drawn while the new UI is on as well: their text fields are written into the launch parameters every frame.
                if (GUIStates.ShowAirlaunch && !GUIStates.ShowClearLaunch && legacyOnly)
                    _airlaunchWindowPosition = DrawWindowWithTooltipSupport(_airlaunchWindowPosition, "DrawAirlaunchWindow", "Airlaunch", DrawAirlaunchWindow);
                if (GUIStates.ShowAirlaunchPrep && legacyOnly)
                    _airlaunchPrepWindowPosition = DrawWindowWithTooltipSupport(_airlaunchPrepWindowPosition, "DrawAirlaunchPrepWindow", "Prep for Airlaunch", DrawAirlaunchPrepWindow);
                if (GUIStates.ShowAirlaunchCapability && HighLogic.LoadedSceneIsEditor && KCTSettings.UseLegacyUI)
                    _airlaunchCapabilityWindowPosition = DrawWindowWithTooltipSupport(_airlaunchCapabilityWindowPosition, "DrawAirlaunchCapabilityWindow", "Airlaunch Capability", DrawAirlaunchCapabilityWindow);

                if (_unlockEditor)
                {
                    EditorLogic.fetch.Unlock("KCTGUILock");
                    _unlockEditor = false;
                }

                if (_inSCSubscene && HighLogic.LoadedScene != GameScenes.SPACECENTER)
                {
                    _inSCSubscene = false;
                }
            }

            //Disable KSC things when certain windows are shown.
            if (GUIStates.ShowFirstRun || GUIStates.ShowRename || GUIStates.ShowNewPad || GUIStates.ShowNewLC || GUIStates.ShowModifyLC || GUIStates.ShowLCResources || GUIStates.ShowDismantleLC || GUIStates.ShowDismantlePad || GUIStates.ShowUpgradeWindow || GUIStates.ShowSettings || GUIStates.ShowCrewSelect || GUIStates.ShowShipRoster || GUIStates.ShowClearLaunch || GUIStates.ShowAirlaunch || GUIStates.ShowAirlaunchPrep || GUIStates.ShowLaunchSiteSelector)
            {
                if (!_isKSCLocked)
                {
                    InputLockManager.SetControlLock(ControlTypes.KSC_FACILITIES, SpaceCenterManagement.SCMKSCLock);
                    _isKSCLocked = true;
                }
            }
            else if (_isKSCLocked)
            {
                InputLockManager.RemoveControlLock(SpaceCenterManagement.SCMKSCLock);
                _isKSCLocked = false;
            }

            GUI.skin = oldSkin;
        }

        /// <summary>
        /// The window the toolbar button opens in a save that has Space Center Management turned off, and so no main window.
        /// </summary>
        private static DetailWindows FallbackWindow
        {
            get
            {
                if (!KCTSettings.UseNewUI || !SCMSaveSettings.IsPrimarilyDisabled || SpaceCenterManagement.Instance?.IsSimulatedFlight == true)
                    return DetailWindows.None;
                return HighLogic.LoadedSceneIsEditor ? DetailWindows.Vessel : DetailWindows.Crew;
            }
        }

        public static bool IsDetailOpen(DetailWindows window) => (GUIStates.OpenDetails & window) != 0;

        public static void SetDetailOpen(DetailWindows window, bool open)
        {
            if (open)
                GUIStates.OpenDetails |= window;
            else
                GUIStates.OpenDetails &= ~window;
            RefreshToolbarState();
        }

        /// <summary>
        /// The toolbar button: hides the main window of the scene with the detail windows, and shows the same windows again.
        /// </summary>
        public static void ClickToggle()
        {
            DetailWindows fallback = FallbackWindow;
            bool show = !GUIStates.IsMainGuiVisible && !GUIStates.ShowSimConfig && !GUIStates.ShowSimulationGUI &&
                (fallback == DetailWindows.None || GUIStates.OpenDetails == DetailWindows.None);
            if (show)
            {
                GUIStates.OpenDetails |= _hiddenDetails != DetailWindows.None ? _hiddenDetails : fallback;
                _hiddenDetails = DetailWindows.None;
            }
            else
            {
                _hiddenDetails = GUIStates.OpenDetails;
            }
            ToggleVisibility(show);
        }

        public static void ToggleVisibility(bool isVisible)
        {
            if (SCMEvents.Instance.KCTButtonStockImportant)
                SCMEvents.Instance.KCTButtonStockImportant = false;

            if (!isVisible)
                GUIStates.OpenDetails = DetailWindows.None;

            if (HighLogic.LoadedScene == GameScenes.FLIGHT)
            {
                if (!SCMSaveSettings.IsPrimarilyDisabled)
                {
                    BuildListWindowPosition.height = 1;
                    // in a simulation the new UI shows only the Simulation window
                    GUIStates.ShowBuildList = isVisible && (KCTSettings.UseLegacyUI || !SpaceCenterManagement.Instance.IsSimulatedFlight);
                    GUIStates.ShowBLPlus = false;
                    ResetBLWindow();
                }

                if (SpaceCenterManagement.Instance.IsSimulatedFlight && (AirlaunchTechLevel.AnyTechResearched() || AirlaunchTechLevel.AnyUnderResearch()))
                {
                    GUIStates.ShowAirlaunch = isVisible;
                }
                if (SpaceCenterManagement.Instance.IsSimulatedFlight)
                {
                    GUIStates.ShowSimulationGUI = isVisible;
                    _simulationWindowPosition.height = 1;
                }
            }
            else if ((HighLogic.LoadedScene == GameScenes.EDITOR))
            {
                if (!SCMSaveSettings.IsPrimarilyDisabled)
                {
                    EditorWindowPosition.height = 1;
                    GUIStates.ShowEditorGUI = isVisible;
                    if (!isVisible)
                        GUIStates.ShowBuildList = false;
                    SpaceCenterManagement.ShowWindows[1] = isVisible;
                }
                else if (SCMSaveSettings.Instance.Enabled)
                {
                    GUIStates.ShowSimConfig = isVisible;
                }
            }
            else if ((HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedScene == GameScenes.TRACKSTATION) && !SCMSaveSettings.IsPrimarilyDisabled)
            {
                BuildListWindowPosition.height = 1;
                GUIStates.ShowBuildList = isVisible;
                GUIStates.ShowBuildPlansWindow = false;
                GUIStates.ShowBLPlus = false;
                ResetBLWindow();
                SpaceCenterManagement.ShowWindows[0] = isVisible;
            }

            RefreshToolbarState();
        }

        /// <summary>A window that <see cref="ClickToggle"/> opens is shown.</summary>
        public static bool IsToolbarWindowOpen => GUIStates.IsMainGuiVisible || GUIStates.ShowSimulationGUI ||
            (FallbackWindow != DetailWindows.None && GUIStates.OpenDetails != DetailWindows.None);

        /// <summary>Makes the toolbar buttons look pressed while a window they open is shown.</summary>
        private static void RefreshToolbarState()
        {
            if (IsToolbarWindowOpen)
                SpaceCenterManagement.ToolbarControl?.SetTrue(false);
            else
                SpaceCenterManagement.ToolbarControl?.SetFalse(false);
            UIHolder.Instance?.RefreshButton();
        }

        /// <summary>
        /// A window of the toolbar button was opened or closed without the button, e.g. by its own close button. Puts the
        /// button and the remembered window visibility in step with it.
        /// </summary>
        public static void OnMainGuiVisibilityChanged()
        {
            if (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedScene == GameScenes.TRACKSTATION)
                SpaceCenterManagement.ShowWindows[0] = GUIStates.ShowBuildList;
            else if (HighLogic.LoadedSceneIsEditor && !SCMSaveSettings.IsPrimarilyDisabled)
                SpaceCenterManagement.ShowWindows[1] = GUIStates.ShowEditorGUI;

            RefreshToolbarState();
        }

        public static void RestorePrevUIState()
        {
            if (PrevGUIStates.Count == 0) return;

            GUIStates = PrevGUIStates.Pop();

            if (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedScene == GameScenes.EDITOR)
            {
                int idx = HighLogic.LoadedScene == GameScenes.SPACECENTER ? 0 : 1;
                SpaceCenterManagement.ShowWindows[idx] = GUIStates.IsMainGuiVisible;
            }

            RefreshToolbarState();
        }

        public static void BackupUIState()
        {
            PrevGUIStates.Push(GUIStates.Clone());
        }

        public static void EnsureEditModeIsVisible()
        {
            GUIStates.ShowEditorGUI = true;
            RefreshToolbarState();
        }

        public static void OnRightClick()
        {
            if (HighLogic.LoadedScene == GameScenes.SPACECENTER && SCMSaveSettings.IsLoaded && !GUIStates.ShowFirstRun)
            {
                if (!GUIStates.ShowSettings)
                {
                    ShowSettings();
                }
                else
                {
                    GUIStates.ShowSettings = false;
                }
            }
        }

        public static void HideAll()
        {
            GUIStates.ShowEditorGUI = false;
            GUIStates.ShowBuildList = false;
            GUIStates.ShowClearLaunch = false;
            GUIStates.ShowShipRoster = false;
            GUIStates.ShowCrewSelect = false;
            GUIStates.ShowSettings = false;
            GUIStates.ShowUpgradeWindow = false;
            GUIStates.ShowPersonnelWindow = false;
            GUIStates.ShowBLPlus = false;
            GUIStates.ShowRename = false;
            GUIStates.ShowDismantlePad = false;
            GUIStates.ShowDismantleLC = false;
            GUIStates.ShowNewLC = false;
            GUIStates.ShowLCResources = false;
            GUIStates.ShowNewPad = false;
            GUIStates.ShowModifyLC = false;
            GUIStates.ShowFirstRun = false;
            GUIStates.ShowLaunchSiteSelector = false;
            GUIStates.ShowAirlaunch = false;
            GUIStates.ShowAirlaunchPrep = false;
            GUIStates.ShowAirlaunchCapability = false;
            GUIStates.ShowLCManagement = false;
            GUIStates.ShowSimulationGUI = false;
            GUIStates.ShowSimConfig = false;
            GUIStates.ShowSimBodyChooser = false;
            GUIStates.OpenDetails = DetailWindows.None;

            ResetBLWindow();
        }

        public static void ResetFormulaRateHolders()
        {
            _fundsCost = int.MinValue;
            _nodeRate = int.MinValue;
        }

        public static void CenterWindow(ref Rect window)
        {
            window.x = (float)((Screen.width - window.width) / 2.0);
            window.y = (float)((Screen.height - window.height) / 2.0);
        }

        /// <summary>
        /// Clamps a window to the screen
        /// </summary>
        /// <param name="window">The window Rect</param>
        /// <param name="strict">If true, none of the window can go past the edge.
        /// If false, half the window can. Defaults to false.</param>
        public static void ClampWindow(ref Rect window, bool strict = false)
        {
            if (strict)
            {
                if (window.x < 0)
                    window.x = 0;
                if (window.x + window.width > Screen.width)
                    window.x = Screen.width - window.width;

                if (window.y < 0)
                    window.y = 0;
                if (window.y + window.height > Screen.height)
                    window.y = Screen.height - window.height;
            }
            else
            {
                float halfW = window.width / 2;
                float halfH = window.height / 2;
                if (window.x + halfW < 0)
                    window.x = -halfW;
                if (window.x + halfW > Screen.width)
                    window.x = Screen.width - halfW;

                if (window.y + halfH < 0)
                    window.y = -halfH;
                if (window.y + halfH > Screen.height)
                    window.y = Screen.height - halfH;
            }
        }

        private static GUIStyle GetLabelRightAlignStyle()
        {
            if (_styleLabelRightAlign == null)
            {
                _styleLabelRightAlign = new GUIStyle(GUI.skin.label);
                _styleLabelRightAlign.alignment = TextAnchor.LowerRight;
            }
            return _styleLabelRightAlign;
        }

        private static GUIStyle GetLabelRightAlignStyleYellow()
        {
            if (_styleLabelRightAlignYellow == null)
            {
                _styleLabelRightAlignYellow = new GUIStyle(GUI.skin.label);
                _styleLabelRightAlignYellow.normal.textColor = XKCDColors.KSPMellowYellow;
                _styleLabelRightAlignYellow.hover.textColor = XKCDColors.KSPMellowYellow;
                _styleLabelRightAlignYellow.active.textColor = XKCDColors.KSPMellowYellow;
                _styleLabelRightAlignYellow.focused.textColor = XKCDColors.KSPMellowYellow;
                _styleLabelRightAlignYellow.alignment = TextAnchor.LowerRight;
            }
            return _styleLabelRightAlignYellow;
        }

        private static GUIStyle GetLabelStyleYellow()
        {
            if (_styleLabelYellow == null)
            {
                _styleLabelYellow = new GUIStyle(GUI.skin.label);
                _styleLabelYellow.normal.textColor = XKCDColors.KSPMellowYellow;
                _styleLabelYellow.hover.textColor = XKCDColors.KSPMellowYellow;
                _styleLabelYellow.active.textColor = XKCDColors.KSPMellowYellow;
                _styleLabelYellow.focused.textColor = XKCDColors.KSPMellowYellow;
            }
            return _styleLabelYellow;
        }

        private static GUIStyle GetLabelCenterAlignStyle()
        {
            if (_styleLabelCenterAlign == null)
            {
                _styleLabelCenterAlign = new GUIStyle(GUI.skin.label);
                _styleLabelCenterAlign.alignment = TextAnchor.LowerCenter;
            }
            return _styleLabelCenterAlign;
        }

        private static GUIStyle GetTextFieldRightAlignStyle()
        {
            if (_styleTextFieldRightAlign == null)
            {
                _styleTextFieldRightAlign = new GUIStyle(GUI.skin.textField);
                _styleTextFieldRightAlign.alignment = TextAnchor.LowerRight;
            }
            return _styleTextFieldRightAlign;
        }

        public static void EnterSCSubcene()
        {
            _inSCSubscene = true;
        }
        public static void ExitSCSubcene()
        {
            _inSCSubscene = false;
        }

        public static void OnDestroy()
        {
            _wasShowBuildList = false;
            _overrideShowBuildPlans = false;
            _hiddenDetails = DetailWindows.None;
        }
    }
}

/*
    KerbalConstructionTime (c) by Michael Marvin, Zachary Eck

    KerbalConstructionTime is licensed under a
    Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International License.

    You should have received a copy of the license along with this
    work. If not, see <http://creativecommons.org/licenses/by-nc-sa/4.0/>.
*/
