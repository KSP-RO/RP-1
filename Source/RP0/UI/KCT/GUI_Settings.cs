using UnityEngine;

namespace RP0
{
    public static partial class KCT_GUI
    {
        private const int _settingsWidth = 420, _settingsHeight = 100;
        private static Rect _settingsPosition = new Rect((Screen.width - _settingsWidth) / 2, (Screen.height - _settingsHeight) / 2, _settingsWidth, _settingsHeight);
        private static readonly KCTSettingsDraft _settingsDraft = new KCTSettingsDraft();

        /// <summary>
        /// The settings being edited. The settings windows of both UIs edit this one draft.
        /// </summary>
        public static KCTSettingsDraft SettingsDraft => _settingsDraft;

        public static void DrawSettingsWindow(int windowID)
        {
            _settingsDraft.EnsureSaveSettings();

            SCMSaveSettings workingSaveSettings = _settingsDraft.SaveSettings;
            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal();

            //Save settings
            GUILayout.BeginVertical(GUILayout.Width(_settingsWidth / 2));
            GUILayout.Label("Save Settings", _yellowText);
            GUILayout.Label("NOTE: Affects this save only", _yellowText);
            GUILayout.BeginVertical(HighLogic.Skin.textArea);
            workingSaveSettings.Enabled = GUILayout.Toggle(workingSaveSettings.Enabled, "Mod Enabled", HighLogic.Skin.button);
            workingSaveSettings.BuildTimes = GUILayout.Toggle(workingSaveSettings.BuildTimes, "Build Times", HighLogic.Skin.button);
            workingSaveSettings.TechUnlockTimes = GUILayout.Toggle(workingSaveSettings.TechUnlockTimes, "Tech Unlock Times", HighLogic.Skin.button);
            workingSaveSettings.KSCUpgradeTimes = GUILayout.Toggle(workingSaveSettings.KSCUpgradeTimes, "KSC Upgrade Times", HighLogic.Skin.button);
            GUILayout.EndVertical();
            GUILayout.EndVertical();

            //General settings
            GUILayout.BeginVertical(GUILayout.Width(_settingsWidth / 2));
            GUILayout.Label("General Settings", _yellowText);
            GUILayout.Label("NOTE: Affects all saves!", _yellowText);
            GUILayout.BeginVertical(HighLogic.Skin.textArea);
            GUILayout.Label("Max Timewarp");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-", GUILayout.ExpandWidth(false)))
            {
                _settingsDraft.DecreaseMaxTimeWarp();
            }
            //current warp setting
            GUILayout.Label(_settingsDraft.MaxTimeWarpRate + "x");
            if (GUILayout.Button("+", GUILayout.ExpandWidth(false)))
            {
                _settingsDraft.IncreaseMaxTimeWarp();
            }
            GUILayout.EndHorizontal();

            _settingsDraft.AutoAlarms = GUILayout.Toggle(_settingsDraft.AutoAlarms, "Auto Alarms", HighLogic.Skin.button);
            _settingsDraft.OverrideLaunchButton = GUILayout.Toggle(_settingsDraft.OverrideLaunchButton, "Override Launch Button", HighLogic.Skin.button);
            _settingsDraft.DisableAllMessages = !GUILayout.Toggle(!_settingsDraft.DisableAllMessages, "Use Message System", HighLogic.Skin.button);
            _settingsDraft.ShowSimWatermark = GUILayout.Toggle(_settingsDraft.ShowSimWatermark, "Show sim watermark", HighLogic.Skin.button);
            _settingsDraft.DebugLogging = GUILayout.Toggle(_settingsDraft.DebugLogging, "Debug Logging", HighLogic.Skin.button);
            _settingsDraft.CleanUpKSCDebris = GUILayout.Toggle(_settingsDraft.CleanUpKSCDebris, "Autoclean KSC Debris", HighLogic.Skin.button);
            _settingsDraft.UseDates = GUILayout.Toggle(_settingsDraft.UseDates, "Use Dates Not +Days", HighLogic.Skin.button);
            _settingsDraft.InPlaceEdit = GUILayout.Toggle(_settingsDraft.InPlaceEdit, "Edit Keeps Buildorder", HighLogic.Skin.button);
            _settingsDraft.LegacyUI = GUILayout.Toggle(_settingsDraft.LegacyUI, new GUIContent("Legacy UI", "Show the windows of the old UI, and its KCT toolbar button"), HighLogic.Skin.button);
            _settingsDraft.NewUI = GUILayout.Toggle(_settingsDraft.NewUI, new GUIContent("New UI (preview)", "Show the windows of the new UI, for those that have one. The RP-1 toolbar button opens it. With both UIs on, both windows show side by side."), HighLogic.Skin.button);
            GUILayout.EndVertical();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Save", GUILayout.ExpandWidth(false)))
                SaveSettings();
            if (GUILayout.Button("Cancel", GUILayout.ExpandWidth(false)))
                CancelSettings();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();

            if (!Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
                GUI.DragWindow();
        }

        /// <summary>
        /// Applies the draft, closes the settings and shows the build list again.
        /// </summary>
        public static void SaveSettings()
        {
            _settingsDraft.Apply();
            SpaceCenterManagement.UpdateToolbarControl();

            GUIStates.ShowSettings = false;
            if (!SCMSaveSettings.IsPrimarilyDisabled && !GUIStates.ShowFirstRun)
            {
                ResetBLWindow();
                GUIStates.ShowBuildList = true;
            }
            RefreshToolbarState();
            if (!SCMSaveSettings.Instance.Enabled) InputLockManager.RemoveControlLock(SpaceCenterManagement.SCMKSCLock);

            SpaceCenterManagement.Instance.RecalculateBuildRates();

            ResetFormulaRateHolders();
        }

        /// <summary>
        /// Discards the draft, closes the settings and shows the build list again.
        /// </summary>
        public static void CancelSettings()
        {
            _settingsDraft.Discard();
            GUIStates.ShowSettings = false;
            if (!SCMSaveSettings.IsPrimarilyDisabled && !GUIStates.ShowFirstRun)
            {
                ResetBLWindow();
                GUIStates.ShowBuildList = true;
                RefreshToolbarState();
            }

            SpaceCenterManagement.Instance.RecalculateBuildRates();
        }

        private static void ShowSettings()
        {
            _settingsDraft.LoadSaveSettings();
            _settingsDraft.LoadGeneralSettings();

            GUIStates.ShowSettings = !GUIStates.ShowSettings;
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
