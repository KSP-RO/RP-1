using System;

namespace RP0
{
    /// <summary>
    /// Copy of the Space Center Management settings for the player to edit. Nothing changes until Apply.
    /// </summary>
    public class KCTSettingsDraft
    {
        /// <summary>
        /// Settings of the current save. Null until LoadSaveSettings, and again after Apply or Discard.
        /// </summary>
        public SCMSaveSettings SaveSettings;

        // Settings of the current save, from RP0Settings, and their values when they were loaded
        public string NewspaperTitle = "";
        public bool UseLastScreenshot;
        private int _loadedCommsPayload, _loadedWeatherPayload;
        private string _loadedNewspaperTitle = "";
        private bool _loadedUseLastScreenshot;

        // Settings of every save, from KCTSettings
        public int MaxTimeWarp;
        public bool DisableAllMessages;
        public bool ShowSimWatermark;
        public bool OverrideLaunchButton;
        public bool AutoAlarms;
        public bool CleanUpKSCDebris;
        public bool UseDates;
        public bool InPlaceEdit;
        public bool DebugLogging;
        private bool _legacyUI = true;
        private bool _newUI;

        /// <summary>The payload the repeatable CommSat contracts ask for.</summary>
        public int CommsPayload { get; private set; }

        /// <summary>The payload the repeatable WeatherSat contracts ask for.</summary>
        public int WeatherPayload { get; private set; }

        private static RP0Settings GameSettings => HighLogic.CurrentGame?.Parameters.CustomParams<RP0Settings>();

        /// <summary>
        /// Show the windows drawn with IMGUI. One of the two UIs is always on: turning off the only one turns the other on.
        /// </summary>
        public bool LegacyUI
        {
            get => _legacyUI;
            set
            {
                _legacyUI = value;
                if (!value)
                    _newUI = true;
            }
        }

        /// <summary>
        /// Show the windows drawn with KodeKit, for each window that has one. Turning off the only UI turns the other on.
        /// </summary>
        public bool NewUI
        {
            get => _newUI;
            set
            {
                _newUI = value;
                if (!value)
                    _legacyUI = true;
            }
        }

        /// <summary>
        /// Time warp rate of the MaxTimeWarp index.
        /// </summary>
        public float MaxTimeWarpRate => TimeWarp.fetch.warpRates[MaxTimeWarp];

        /// <summary>
        /// The time warp rates MaxTimeWarp can choose from, as text.
        /// </summary>
        public string[] MaxTimeWarpChoices()
        {
            float[] rates = TimeWarp.fetch.warpRates;
            var choices = new string[rates.Length];
            for (int i = 0; i < rates.Length; i++)
                choices[i] = rates[i] + "x";
            return choices;
        }

        public void LoadSaveSettings()
        {
            SaveSettings = new SCMSaveSettings(SCMSaveSettings.Instance);
            CommsPayload = _loadedCommsPayload = ContractPayloads.CommsPayload;
            WeatherPayload = _loadedWeatherPayload = ContractPayloads.WeatherPayload;
            NewspaperTitle = _loadedNewspaperTitle = GameSettings?.NewspaperTitle ?? "";
            UseLastScreenshot = _loadedUseLastScreenshot = GameSettings?.UseLastScreenshot ?? false;
        }

        public void SetCommsPayload(float payload)
        {
            CommsPayload = ContractPayloads.Round(payload);
        }

        public void SetWeatherPayload(float payload)
        {
            WeatherPayload = ContractPayloads.Round(payload);
        }

        /// <summary>
        /// Writes the changed ones only: the old UI's RP-1 window can change the others while the draft is open.
        /// </summary>
        private void ApplyGameSettings()
        {
            RP0Settings settings = GameSettings;
            if (settings == null)
                return;
            if (CommsPayload != _loadedCommsPayload)
                ContractPayloads.SetCommsPayload(CommsPayload);
            if (WeatherPayload != _loadedWeatherPayload)
                ContractPayloads.SetWeatherPayload(WeatherPayload);
            if (NewspaperTitle != _loadedNewspaperTitle)
                settings.NewspaperTitle = NewspaperTitle;
            if (UseLastScreenshot != _loadedUseLastScreenshot)
                settings.UseLastScreenshot = UseLastScreenshot;
        }

        /// <summary>
        /// Loads the settings of the current save when the draft has none.
        /// </summary>
        public void EnsureSaveSettings()
        {
            if (SaveSettings == null)
                LoadSaveSettings();
        }

        public void LoadGeneralSettings()
        {
            MaxTimeWarp = KCTSettings.Instance.MaxTimeWarp;
            DisableAllMessages = KCTSettings.Instance.DisableAllMessages;
            ShowSimWatermark = KCTSettings.Instance.ShowSimWatermark;
            OverrideLaunchButton = KCTSettings.Instance.OverrideLaunchButton;
            AutoAlarms = KCTSettings.Instance.AutoAlarms;
            CleanUpKSCDebris = KCTSettings.Instance.CleanUpKSCDebris;
            UseDates = KCTSettings.Instance.UseDates;
            InPlaceEdit = KCTSettings.Instance.InPlaceEdit;
            DebugLogging = KCTSettings.Instance.DebugLogging;
            _legacyUI = KCTSettings.Instance.LegacyUI;
            _newUI = KCTSettings.Instance.NewUI;
        }

        public void DecreaseMaxTimeWarp()
        {
            MaxTimeWarp = Math.Max(MaxTimeWarp - 1, 0);
        }

        public void IncreaseMaxTimeWarp()
        {
            MaxTimeWarp = Math.Min(MaxTimeWarp + 1, TimeWarp.fetch.warpRates.Length - 1);
        }

        /// <summary>
        /// Makes the draft the active settings and saves them. Turning the mod off for this save disables it right away.
        /// </summary>
        public void Apply()
        {
            SCMSaveSettings.SetActive(SaveSettings);
            SCMSaveSettings.Instance.Save();
            SaveSettings = null;
            ApplyGameSettings();

            if (!SCMSaveSettings.Instance.Enabled)
                KCTUtilities.DisableModFunctionality();
            KCTSettings.Instance.MaxTimeWarp = MaxTimeWarp;
            KCTSettings.Instance.DisableAllMessages = DisableAllMessages;
            KCTSettings.Instance.ShowSimWatermark = ShowSimWatermark;
            KCTSettings.Instance.OverrideLaunchButton = OverrideLaunchButton;
            KCTSettings.Instance.AutoAlarms = AutoAlarms;
            KCTSettings.Instance.CleanUpKSCDebris = CleanUpKSCDebris;
            KCTSettings.Instance.UseDates = UseDates;
            KCTSettings.Instance.InPlaceEdit = InPlaceEdit;
            KCTSettings.Instance.DebugLogging = DebugLogging;
            KCTSettings.Instance.LegacyUI = LegacyUI;
            KCTSettings.Instance.NewUI = NewUI;

            KCTSettings.Instance.Save();

            Harmony.PatchKSCFacilityContextMenu.AreTextsUpdated = false;
        }

        public void Discard()
        {
            SaveSettings = null;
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
