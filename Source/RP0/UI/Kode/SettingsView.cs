using System;
using KodeKit;
using KodeUI;
using UnityEngine;
using UnityEngine.UI;

namespace RP0.Views
{
    /// <summary>
    /// The Space Center Management settings on KodeKit. It edits the same draft as the legacy settings window, so with both UIs
    /// on the two windows show the same values.
    /// </summary>
    public class SettingsView : RP1View
    {
        private const float ColumnWidth = 230;

        private static KCTSettingsDraft Draft => KCT_GUI.SettingsDraft;

        protected override string Title => "Settings";
        protected override float MinWidth => 2 * ColumnWidth + 24;
        protected override string AgentName => "RP0.Settings";
        protected override Vector2 DefaultPosition => new Vector2(Screen.width / 2 - 250, 160);

        /// <summary>Open while the settings are, and the new UI is on. Closing the window cancels the edit.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.GUIStates.ShowSettings;
            set
            {
                if (!value && KCT_GUI.GUIStates.ShowSettings)
                    KCT_GUI.CancelSettings();
            }
        }

        public override bool AvailableInScene =>
            HighLogic.LoadedScene == GameScenes.SPACECENTER && SpaceCenterManagement.Instance != null && SCMSaveSettings.Instance != null;

        protected override void BuildContents(KodeWindow w)
        {
            Draft.EnsureSaveSettings();

            Layout columns = Columns(w.Root);
            Layout save = Column(columns, ColumnWidth);
            Layout all = Column(columns, ColumnWidth);

            KodeWindow.Header(save, "This save", true);
            Note(save, "Affects this save only.");
            SaveSwitch(w, save, "Mod enabled", s => s.Enabled, (s, v) => s.Enabled = v);
            SaveSwitch(w, save, "Build times", s => s.BuildTimes, (s, v) => s.BuildTimes = v);
            SaveSwitch(w, save, "Tech unlock times", s => s.TechUnlockTimes, (s, v) => s.TechUnlockTimes = v);
            SaveSwitch(w, save, "KSC upgrade times", s => s.KSCUpgradeTimes, (s, v) => s.KSCUpgradeTimes = v);

            KodeWindow.Header(all, "All saves", true);
            Note(all, "Affects every save.");
            Layout warp = KodeWindow.Row(all);
            KodeWindow.Label(warp, "Max time warp", true);
            string[] rates = Draft.MaxTimeWarpChoices();
            new ComboBox(w, warp, () => Draft.MaxTimeWarp, i => Draft.MaxTimeWarp = i, () => rates, false);
            w.SwitchRow(all, "Auto alarms", () => Draft.AutoAlarms, v => Draft.AutoAlarms = v);
            w.SwitchRow(all, "Override launch button", () => Draft.OverrideLaunchButton, v => Draft.OverrideLaunchButton = v);
            w.SwitchRow(all, "Use message system", () => !Draft.DisableAllMessages, v => Draft.DisableAllMessages = !v);
            w.SwitchRow(all, "Show sim watermark", () => Draft.ShowSimWatermark, v => Draft.ShowSimWatermark = v);
            w.SwitchRow(all, "Debug logging", () => Draft.DebugLogging, v => Draft.DebugLogging = v);
            w.SwitchRow(all, "Autoclean KSC debris", () => Draft.CleanUpKSCDebris, v => Draft.CleanUpKSCDebris = v);
            w.SwitchRow(all, "Use dates, not +days", () => Draft.UseDates, v => Draft.UseDates = v);
            w.SwitchRow(all, "Edit keeps build order", () => Draft.InPlaceEdit, v => Draft.InPlaceEdit = v);

            KodeWindow.Header(all, "User interface", true);
            Toggle legacy = w.SwitchRow(all, "Legacy UI", () => Draft.LegacyUI, v => Draft.LegacyUI = v);
            Tooltips.Add(KodeWindow.RowOf(legacy), "Show the windows of the old UI.");
            Toggle newUI = w.SwitchRow(all, "New UI (preview)", () => Draft.NewUI, v => Draft.NewUI = v);
            Tooltips.Add(KodeWindow.RowOf(newUI), "Show the windows of the new UI, for those that have one. With both UIs on, both windows show side by side.");
            Note(all, "One UI is always on.");

            KodeWindow.ActionBarRow bar = KodeWindow.ActionBar(w.Root, w);
            KodeWindow.NameButton(bar.Normal("Cancel", KCT_GUI.CancelSettings), "Cancel");
            KodeWindow.NameButton(bar.Primary("Save", KCT_GUI.SaveSettings), "Save");
        }

        /// <summary>A switch on the draft's settings of this save, which are gone once the draft is saved or discarded.</summary>
        private static void SaveSwitch(KodeWindow w, UIObject parent, string label, Func<SCMSaveSettings, bool> get, Action<SCMSaveSettings, bool> set)
        {
            w.SwitchRow(parent, label, () => Draft.SaveSettings != null && get(Draft.SaveSettings), v =>
            {
                if (Draft.SaveSettings != null)
                    set(Draft.SaveSettings, v);
            });
        }

        private static void Note(UIObject parent, string text)
        {
            UIText t = KodeWindow.Label(parent, text, true);
            KodeWindow.ToneText(t, KodeWindow.Tone.Dim);
        }
    }
}
