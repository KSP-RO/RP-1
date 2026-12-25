using System;
using KodeKit;
using KodeUI;
using UnityEngine;
using Step = RP0.FirstRunChecklist.Step;

namespace RP0.Views
{
    /// <summary>
    /// Space Center Setup: the first steps of a new career, each with a button that takes the player there. Done steps
    /// leave the list.
    /// </summary>
    public class FirstRunView : RP1View
    {
        protected override string Title => "Space Center Setup";
        protected override float MinWidth => 520;
        protected override string AgentName => "RP0.FirstRun";
        protected override Vector2 DefaultPosition => new Vector2(Screen.width / 2f - 260, Screen.height / 5f);

        /// <summary>Open with the legacy window, while the new UI is on.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.GUIStates.ShowFirstRun;
            set
            {
                if (!value && IsOpen)
                    KCT_GUI.CloseFirstRun();
            }
        }

        public override bool AvailableInScene =>
            HighLogic.LoadedScene == GameScenes.SPACECENTER && SpaceCenterManagement.Instance != null &&
            SCMSaveSettings.Instance?.Enabled == true && !Milestones.NewspaperUI.IsOpen;

        protected override void BuildContents(KodeWindow w)
        {
            UIObject root = w.Root;
            KodeWindow.Label(root, "Follow the steps below to get set up.");

            AddStep(w, root, Step.Site, () => "If you want to play from a different site than Cape Canaveral, switch to the Tracking Station and select a new site.",
                null, "Go to Tracking Station", KCT_GUI.EnterTS, "goTrackingStation");
            AddStep(w, root, Step.Programs, () => "Choose your starting Programs.",
                "These provide you with funds over time, and allow you to select relevant contracts in Mission Control. Go to the Admin Building to select them. Note that if you're selecting a crewed program like X-Planes, you'll need to hire some nauts!",
                "Go to Administration", KCT_GUI.EnterAdmin, "goAdministration");
            AddStep(w, root, Step.Contract, () => "Accept a Contract.",
                "With a Program selected, you now have access to the Contracts associated with that Program. Programs have some number of optional and some number of required contracts. Optional contracts aren't necessary to complete the program, but award Confidence.",
                "Go to Mission Control", KCT_GUI.EnterMC, "goMissionControl");
            AddStep(w, root, Step.StarterLC, () => "Build a starting Launch Complex.",
                "With a contract accepted, now it's time to create and integrate a vessel to complete it. If it's a rocket, you'll need a launch complex to launch it. Go to the VAB and make your rocket, then click New in the Integration Info window. The LC properties will be set to support that vessel. Once you have LCs built you can also modify them the same way.",
                "Go to VAB", KCT_GUI.EnterVAB, "goVAB");
            AddStep(w, root, Step.Applicants, () => $"Assign your {SpaceCenterManagement.Instance.Applicants} starting Applicants.",
                "Hire and assign engineers in the Engineers tile of a launch complex, and researchers in the Research tab.",
                "Open Space Center Management", () => SpaceCenterView.Show(SpaceCenterManagement.Instance.ActiveSC.ActiveLC), "goSpaceCenter");

            Layout bottom = KodeWindow.Row(root);
            w.CheckBox(bottom, "Don't show again", () => KCT_GUI.DontShowFirstRunAgain, v => KCT_GUI.DontShowFirstRunAgain = v);
            KodeWindow.FlexibleSpace(bottom);
            UIButton ok = KodeWindow.Button(bottom, "Understood", KCT_GUI.CloseFirstRun, ButtonRole.Primary);
            KodeWindow.NameButton(ok, "understood");
        }

        private static void AddStep(KodeWindow w, UIObject root, Step step, Func<string> title, string text, string buttonText, Action go, string id)
        {
            LayoutPanel box = KodeWindow.Box(root);
            w.Visible(box.gameObject, () => FirstRunChecklist.IsOpen(step));
            w.Wrap(w.BoundLabel(box, () => $"<b>{FirstRunChecklist.Number(step)}) {title()}</b>", true));
            if (text != null)
                KodeWindow.Paragraph(box, text);
            UIButton b = KodeWindow.Button(box, buttonText, go);
            KodeWindow.NameButton(b, id);
        }

        protected override void BeforeSync() => KCT_GUI.CloseFirstRunIfDismissed();
    }
}
