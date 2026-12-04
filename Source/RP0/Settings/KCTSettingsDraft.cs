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

        /// <summary>
        /// Time warp rate of the MaxTimeWarp index.
        /// </summary>
        public float MaxTimeWarpRate => TimeWarp.fetch.warpRates[MaxTimeWarp];

        public void LoadSaveSettings()
        {
            SaveSettings = new SCMSaveSettings(SCMSaveSettings.Instance);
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
