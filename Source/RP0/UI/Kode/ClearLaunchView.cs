using System.Collections.Generic;
using KodeKit;
using KodeUI;
using UnityEngine;

namespace RP0.Views
{
    /// <summary>
    /// Launch site not clear: vessels are landed where the vessel is about to launch. Recovers them and goes on with the
    /// launch, or cancels it.
    /// </summary>
    public class ClearLaunchView : RP1View
    {
        protected override string Title => "Launch site not clear!";
        protected override float MinWidth => 380;
        protected override string AgentName => "RP0.ClearLaunch";
        protected override Vector2 DefaultPosition => new Vector2(Screen.width / 2f - 190, Screen.height / 3f);

        /// <summary>Open with the legacy window, while the new UI is on. Closing it cancels the launch.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.GUIStates.ShowClearLaunch;
            set
            {
                if (!value && IsOpen)
                    KCT_GUI.CancelClearLaunch();
            }
        }

        public override bool AvailableInScene =>
            HighLogic.LoadedScene == GameScenes.SPACECENTER && SpaceCenterManagement.Instance != null &&
            SCMSaveSettings.Instance?.Enabled == true && !Milestones.NewspaperUI.IsOpen;

        protected override void BuildContents(KodeWindow w)
        {
            UIObject root = w.Root;
            List<string> vessels = PendingLaunch.VesselsAt(KCT_GUI.LaunchSiteToClear);
            string names = vessels.Count > 0 ? string.Join(", ", vessels) : "none";
            KodeWindow.PropertyGrid g = w.Properties(root);
            g.Value("Launching", () => SpaceCenterManagement.Instance.LaunchedVessel.shipName);
            g.Value("In the way", () => names);
            KodeWindow.Paragraph(root, "Recover the vessels in the way to go on with the launch.");

            Layout buttons = KodeWindow.Row(root);
            UIButton recover = KodeWindow.Button(buttons, "Recover and launch", KCT_GUI.ProceedClearLaunch, ButtonRole.Danger, true);
            KodeWindow.NameButton(recover, "recover");
            Tooltips.Add(recover.gameObject, "Recovers the vessels in the way, then goes on with the launch");
            UIButton cancel = KodeWindow.Button(buttons, "Cancel", () => IsOpen = false, true);
            KodeWindow.NameButton(cancel, "cancel");
            Tooltips.Add(cancel.gameObject, "Don't launch, back to Space Center Management");
        }

        // the vessels in the way are read when the window is built, and the next launch can be at another site
        protected override void OnHidden() => RequestRebuild();
    }
}
