using UnityEngine;
using UITab = RP0.UIBase.UITab;

namespace RP0.Views
{
    /// <summary>Settings: those of this save and of all saves, and the export of the career log.</summary>
    public class SettingsView : PanelView
    {
        private readonly SettingsPanel _settings = new SettingsPanel();

        public SettingsView()
        {
            Add("Settings", _settings, () => true);
            Add("Career Log", new CareerLogPanel(), () => UIBase.IsTabAvailable(UITab.CareerLog));
        }

        protected override string Title => "Settings";
        protected override float MinWidth => SettingsPanel.Width;
        protected override string AgentName => "RP0.Settings";
        protected override Vector2 DefaultPosition => new Vector2(Screen.width / 2 - SettingsPanel.Width / 2, 160);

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

        // opens on the settings, whichever tab was left open
        protected override void OnHidden()
        {
            base.OnHidden();
            Select(_settings);
        }
    }
}
