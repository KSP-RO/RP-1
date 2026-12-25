using KodeKit;
using KodeUI;
using UnityEngine;

namespace RP0.Views
{
    /// <summary>
    /// Simulation, in flight during a simulation: says that nothing is kept, and restarts the simulation or goes back to
    /// the editor.
    /// </summary>
    public class SimulationView : RP1View
    {
        protected override string Title => "Simulation";
        protected override float MinWidth => 280;
        protected override string AgentName => "RP0.Simulation";
        protected override Vector2 DefaultPosition => new Vector2(Screen.width / 2f - 140, Screen.height / 3f);

        /// <summary>Open with the legacy window, while the new UI is on.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.GUIStates.ShowSimulationGUI;
            set
            {
                KCT_GUI.GUIStates.ShowSimulationGUI = value;
                KCT_GUI.OnMainGuiVisibilityChanged();
            }
        }

        public override bool AvailableInScene =>
            HighLogic.LoadedSceneIsFlight && SpaceCenterManagement.Instance != null && SCMSaveSettings.Instance?.Enabled == true &&
            !Milestones.NewspaperUI.IsOpen;

        protected override void BuildContents(KodeWindow w)
        {
            UIObject root = w.Root;
            KodeWindow.Paragraph(root, "This is a simulation. All progress will be lost after leaving the flight scene.");

            Layout r = KodeWindow.Row(root);
            UIButton restart = KodeWindow.Button(r, "Restart simulation", KCT_GUI.RestartSimulation, true);
            KodeWindow.NameButton(restart, "restart");
            Tooltips.Add(restart.gameObject, "Start the simulation again from its beginning");
            w.Visible(restart.gameObject, () => SimulationSetup.CanRestart);
            UIButton revert = KodeWindow.Button(r, "Revert to editor", KCT_GUI.RevertSimulationToEditor, true);
            KodeWindow.NameButton(revert, "revert");
            Tooltips.Add(revert.gameObject, "End the simulation and go back to the editor");
            w.Visible(revert.gameObject, () => SimulationSetup.CanRevertToEditor);
        }
    }
}
