using UnityEngine;
using UITab = RP0.UIBase.UITab;

namespace RP0.Views
{
    /// <summary>Vessel, in the editor: the tooling of the vessel's parts and what each part adds to its cost.</summary>
    public class VesselView : DetailView
    {
        public VesselView()
        {
            // Integration Info shows the avionics, in the saves that have it
            Add("Avionics", new AvionicsPanel(), () => SCMSaveSettings.IsPrimarilyDisabled && UIBase.IsTabAvailable(UITab.Avionics));
            Add("Tooling", new ToolingPanel(), () => UIBase.IsTabAvailable(UITab.Tooling));
            Add("Cost Breakdown", new CostBreakdownPanel(), () => UIBase.IsTabAvailable(UITab.CostBreakdown));
        }

        protected override string Title => "Vessel";
        protected override float MinWidth => 600;
        protected override string AgentName => "RP0.Vessel";
        protected override int CascadeIndex => 0;
        protected override DetailWindows Id => DetailWindows.Vessel;
        public override Sprite LinkIcon => WindowIcons.Vessel;
        public override string LinkTip => "Vessel: tooling and part costs";

        public override bool AvailableInScene => HighLogic.LoadedSceneIsEditor && base.AvailableInScene;
    }
}
