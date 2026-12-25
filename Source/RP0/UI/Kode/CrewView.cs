using UnityEngine;
using UITab = RP0.UIBase.UITab;

namespace RP0.Views
{
    /// <summary>Crew: the astronauts, and the training courses they can take.</summary>
    public class CrewView : DetailView
    {
        public CrewView()
        {
            var astronauts = new AstronautsPanel();
            Add("Astronauts", astronauts, () => UIBase.IsTabAvailable(UITab.Astronauts));
            Add("Training", new TrainingPanel(() => Select(astronauts)), () => UIBase.IsTabAvailable(UITab.Training));
        }

        protected override string Title => "Crew";
        protected override float MinWidth => 600;
        protected override string AgentName => "RP0.Crew";
        protected override int CascadeIndex => 1;
        protected override DetailWindows Id => DetailWindows.Crew;
        public override Sprite LinkIcon => WindowIcons.Crew;
        public override string LinkTip => "Crew: astronauts and training";
    }
}
