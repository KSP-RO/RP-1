using KodeKit;
using KodeUI;
using RP0.Crew;
using UnityEngine;

namespace RP0.Views
{
    /// <summary>The Crew window's Astronauts tab: the crew list, and a page per naut.</summary>
    public class AstronautsPanel : RP1Panel
    {
        private const float RefreshInterval = 0.5f;

        private readonly CrewList _crew = new CrewList();
        private ProtoCrewMember _naut;
        private ProtoCrewMember _builtNaut;
        private TrainingCourse _builtCourse;
        private float _nextRefresh;

        private string _retiresNet = "";
        private string _retiresNlt = "";
        private string _training = "";
        private string _history = "";

        private static bool Available => CrewHandler.Instance != null && HighLogic.CurrentGame != null;

        public override void Build(KodeWindow w, Layout page)
        {
            _builtNaut = _naut;
            if (!Available)
            {
                KodeWindow.Label(page, "The crew is not available in this scene.");
                return;
            }
            Refresh();
            if (_naut == null)
                _crew.Build(w, page, 420, Open, null);
            else
                BuildNaut(w, page);
        }

        private void Open(ProtoCrewMember pcm)
        {
            _naut = pcm;
            View.RequestRebuild();
        }

        private void BuildNaut(KodeWindow w, Layout page)
        {
            ProtoCrewMember pcm = _naut;
            Layout head = KodeWindow.Row(page);
            KodeWindow.NameButton(KodeWindow.Button(head, "Back", () => Open(null)), "back");
            KodeWindow.Header(head, pcm.name, true);

            Layout info = KodeWindow.Row(page);
            KodeWindow.Label(info, $"{pcm.trait} {pcm.experienceLevel}", true);
            Layout retire = KodeWindow.Panel(info);
            w.BoundLabel(retire, "Retires NET 0000-00-00 00:00", () => _retiresNet);
            w.BoundLabel(retire, "Retires NLT 0000-00-00 00:00", () => _retiresNlt);

            _builtCourse = CurrentCourse(pcm);
            if (_builtCourse != null)
            {
                Layout course = KodeWindow.Row(page);
                w.Wrap(w.BoundLabel(course, () => _training, true));
                CrewList.CancelButton(course, _builtCourse, pcm, false);
            }

            KodeWindow.Header(page, "Training history", true);
            KodeWindow.ScrollList(page, 300, out Layout list);
            w.Wrap(w.BoundLabel(list, () => _history, true));
        }

        private static TrainingCourse CurrentCourse(ProtoCrewMember pcm) =>
            CrewHandler.Instance.GetTrainingState(pcm, out TrainingCourse c) == CrewHandler.NautTrainingState.Training ? c : null;

        public override void OnSceneEnd() => _naut = null;

        public override void Update()
        {
            if (!Available || Time.unscaledTime < _nextRefresh)
                return;
            Refresh();
            if (_naut != _builtNaut)
                return;
            if (_naut == null ? _crew.ShapeChanged : CurrentCourse(_naut) != _builtCourse)
                View.RequestRebuild();
        }

        private void Refresh()
        {
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            if (_naut == null)
            {
                _crew.Refresh(true, null);
                return;
            }

            CrewHandler h = CrewHandler.Instance;
            double net = h.GetRetireTime(_naut.name);
            _retiresNet = h.RetirementEnabled && net > 0 ? $"Retires NET {RP0DTUtils.PrintDate(net, false)}" : "";
            double nlt = h.GetLatestRetireTime(_naut.name);
            _retiresNlt = nlt > 0 ? $"Retires NLT {RP0DTUtils.PrintDate(nlt, false)}" : "";

            TrainingCourse c = CurrentCourse(_naut);
            if (c == null)
                _training = "";
            else if (!c.HasTemplate)
                _training = "Training paused - purchase the required part to resume";
            else
                _training = $"Training for {c.GetItemName()} until {RP0DTUtils.PrintDate(Planetarium.GetUniversalTime() + c.GetTimeLeft(), false)}";
            _history = h.GetTrainingString(_naut);
        }
    }
}
