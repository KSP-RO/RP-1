using System;
using KodeKit;
using KodeUI;
using UnityEngine.UI;
using UITab = RP0.UIBase.UITab;

namespace RP0.Views
{
    /// <summary>
    /// The Settings tab of the Settings window. It edits the same draft as the legacy settings window, so with both UIs on
    /// the two windows show the same values.
    /// </summary>
    public class SettingsPanel : RP1Panel
    {
        private const float ColumnWidth = 290;

        /// <summary>The width of the window for both columns.</summary>
        public const float Width = 2 * ColumnWidth + 24;

        private static KCTSettingsDraft Draft => KCT_GUI.SettingsDraft;

        public override void Build(KodeWindow w, Layout page)
        {
            Draft.EnsureSaveSettings();

            Layout columns = RP1View.Columns(page);
            Layout save = RP1View.Column(columns, ColumnWidth);
            Layout all = RP1View.Column(columns, ColumnWidth);

            KodeWindow.Header(save, "This save", true);
            Note(save, "Affects this save only.");
            SaveSwitch(w, save, "Mod enabled", s => s.Enabled, (s, v) => s.Enabled = v);
            SaveSwitch(w, save, "Build times", s => s.BuildTimes, (s, v) => s.BuildTimes = v);
            SaveSwitch(w, save, "Tech unlock times", s => s.TechUnlockTimes, (s, v) => s.TechUnlockTimes = v);
            SaveSwitch(w, save, "KSC upgrade times", s => s.KSCUpgradeTimes, (s, v) => s.KSCUpgradeTimes = v);
            if (UIBase.IsTabAvailable(UITab.Contracts))
                CareerSettings(w, save);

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
            Tooltips.Add(KodeWindow.RowOf(legacy), "Show the windows of the old UI, and its KCT toolbar button.");
            Toggle newUI = w.SwitchRow(all, "New UI (preview)", () => Draft.NewUI, v => Draft.NewUI = v);
            Tooltips.Add(KodeWindow.RowOf(newUI), "Show the windows of the new UI, for those that have one. The RP-1 toolbar button opens it. With both UIs on, both windows show side by side.");
            Note(all, "One UI is always on.");

            KodeWindow.ActionBarRow bar = KodeWindow.ActionBar(page, w);
            KodeWindow.NameButton(bar.Normal("Cancel", KCT_GUI.CancelSettings), "Cancel");
            KodeWindow.NameButton(bar.Primary("Save", KCT_GUI.SaveSettings), "Save");
        }

        private static void CareerSettings(KodeWindow w, UIObject parent)
        {
            KodeWindow.Header(parent, "Contract payloads", true);
            Note(parent, "The payload that repeatable satellite contracts ask for. A change withdraws the offered contracts of that kind, so they come back with the new payload.");
            Payload(w, parent, "CommSat", () => Draft.CommsPayload, Draft.SetCommsPayload);
            Payload(w, parent, "WeatherSat", () => Draft.WeatherPayload, Draft.SetWeatherPayload);

            KodeWindow.Header(parent, "Newspaper", true);
            Layout title = KodeWindow.Row(parent);
            KodeWindow.Label(title, "Title", true);
            EditFields.Field(w, title, () => Draft.NewspaperTitle, s => Draft.NewspaperTitle = s, 200, kind: FieldKind.Text);
            Tooltips.Add(title.gameObject, "18 characters at most");
            Toggle screenshot = w.SwitchRow(parent, "Use the last screenshot", () => Draft.UseLastScreenshot, v => Draft.UseLastScreenshot = v);
            Tooltips.Add(KodeWindow.RowOf(screenshot), "Show your last screenshot in the newspaper instead of one taken automatically.");
        }

        private static void Payload(KodeWindow w, UIObject parent, string label, Func<int> get, Action<float> set)
        {
            Layout row = KodeWindow.Row(parent);
            KodeWindow.Label(RP1View.Cell(row, 80, true), label);
            w.Slider(row, () => get(), set, ContractPayloads.MinPayload, ContractPayloads.MaxPayload, label + " payload");
            int shown = int.MinValue;
            string text = "";
            UIText value = w.BoundLabel(row, "10,000 kg", () =>
            {
                int v = get();
                if (v != shown)
                {
                    shown = v;
                    text = $"{v:N0} kg";
                }
                return text;
            });
            value.tmpText.alignment = TMPro.TextAlignmentOptions.Right;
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
            UIText t = KodeWindow.Paragraph(parent, text);
            KodeWindow.ToneText(t, KodeWindow.Tone.Dim);
        }
    }
}
