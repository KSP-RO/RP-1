using UnityEngine;
using UITab = RP0.UIBase.UITab;

namespace RP0.Views
{
    /// <summary>Budget: the income and the costs of the space program over a day, a month or a year.</summary>
    public class BudgetView : DetailView
    {
        public BudgetView()
        {
            Add("Budget", new BudgetPanel(), () => UIBase.IsTabAvailable(UITab.Budget));
        }

        protected override string Title => "Budget";
        protected override float MinWidth => 480;
        protected override string AgentName => "RP0.Budget";
        protected override int CascadeIndex => 2;
        protected override DetailWindows Id => DetailWindows.Budget;
        public override Sprite LinkIcon => WindowIcons.Budget;
        public override string LinkTip => "Budget: income and costs";
    }
}
