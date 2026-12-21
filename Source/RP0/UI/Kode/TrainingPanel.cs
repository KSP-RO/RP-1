using System;
using System.Collections.Generic;
using KodeKit;
using KodeUI;
using RP0.Crew;
using UnityEngine;

namespace RP0.Views
{
    /// <summary>The RP-1 window's Training tab: the courses the player can start, and the page that sets up a new course.</summary>
    public class TrainingPanel : RP1Panel
    {
        private const float RefreshInterval = 0.5f;
        private const string LockedColor = "#FFB099";
        private const string ProficiencyTip = "Time for Proficiency training varies\nbased on nauts' prior proficiencies";
        private const string MissionTip = "Time for Mission training varies\nbased on nauts' stupidity";

        private readonly Action _showAstronauts;
        private readonly CrewList _crew = new CrewList();
        private readonly List<TrainingTemplate> _templates = new List<TrainingTemplate>();
        private readonly Dictionary<UIButton, int> _rowIndex = new Dictionary<UIButton, int>();
        private VirtualList<UIButton> _list;
        private bool _showAll;
        private TrainingCourse _course;
        private TrainingCourse _builtCourse;
        private float _nextRefresh;

        private string _seats = "";
        private string _missing = "";
        private string _takes = "";
        private string _onLeave = "";
        private string _finishes = "";
        private string _retirement = "";
        private string _startText = "Start Training";

        /// <param name="showAstronauts">Switches the window to the Astronauts tab once a course started.</param>
        public TrainingPanel(Action showAstronauts)
        {
            _showAstronauts = showAstronauts;
        }

        private static bool Available => CrewHandler.Instance != null && HighLogic.CurrentGame != null;

        public override void Build(KodeWindow w, Layout page)
        {
            _builtCourse = _course;
            _list = null;
            _rowIndex.Clear();
            if (!Available)
            {
                KodeWindow.Label(page, "Training is not available in this scene.");
                return;
            }
            if (_course == null)
                BuildTemplates(w, page);
            else
                BuildCourse(w, page);
        }

        // ---- the courses to pick from ----

        private void BuildTemplates(KodeWindow w, Layout page)
        {
            LoadTemplates();
            _list = VirtualList.ListRows(w, page, 430, _templates.Count, TemplateText, i =>
            {
                if (i < _templates.Count)
                    Pick(_templates[i]);
            }, (b, i) =>
            {
                if (!_rowIndex.ContainsKey(b))
                    Tooltips.Add(b.gameObject, () => TemplateTip(b));
                _rowIndex[b] = i;
                if (i < _templates.Count)
                    KodeWindow.NameButton(b, "course:" + _templates[i].name);
            });
            w.SwitchRow(page, "Show all possible trainings", () => _showAll, v =>
            {
                _showAll = v;
                ReloadTemplates();
            });
        }

        private void LoadTemplates()
        {
            _templates.Clear();
            _templates.AddRange(CrewHandler.Instance.GetSelectableTemplates(_showAll));
        }

        private void ReloadTemplates()
        {
            LoadTemplates();
            if (_list == null)
                return;
            _list.SetCount(_templates.Count);
            _list.Rebind();
        }

        private string TemplateText(int i)
        {
            if (i >= _templates.Count)
                return "";
            TrainingTemplate t = _templates[i];
            if (t.IsLockedByAC)
                return $"<color={LockedColor}>{t.name}</color>";
            return t.isTemporary ? $"<color=yellow>{t.name}</color>" : t.name;
        }

        private string TemplateTip(UIButton b)
        {
            if (!_rowIndex.TryGetValue(b, out int i) || i >= _templates.Count)
                return null;
            TrainingTemplate t = _templates[i];
            return t.IsLockedByAC ? $"Requires level {t.ACLevelRequirement + 1} AC.\n{t.PartsTooltip}" : t.PartsTooltip;
        }

        private void Pick(TrainingTemplate template)
        {
            _course = new TrainingCourse(template);
            View.RequestRebuild();
        }

        // ---- a new course ----

        private void BuildCourse(KodeWindow w, Layout page)
        {
            TrainingCourse course = _course;
            Refresh();

            Layout head = KodeWindow.Row(page);
            KodeWindow.NameButton(KodeWindow.Button(head, "Back", Back), "back");
            KodeWindow.Header(head, course.GetItemName(), true);
            if (!string.IsNullOrEmpty(course.Description))
                KodeWindow.Paragraph(page, course.Description);
            if (course.IsLockedByAC)
            {
                UIText locked = KodeWindow.Paragraph(page, $"This training requires an Astronaut Complex of level {course.ACLevelRequirement + 1} or higher. Upgrade the Astronaut Complex.");
                KodeWindow.ToneText(locked, KodeWindow.Tone.Bad);
            }
            if (course.IsTemporary)
                KodeWindow.ToneText(KodeWindow.Label(page, "Tech for this part is still being researched"), KodeWindow.Tone.Warn);

            _crew.Build(w, page, 305, null, course);

            Bound(w, page, () => _seats);
            Bound(w, page, () => _missing);
            string tip = course.Type == TrainingTemplate.TrainingType.Proficiency ? ProficiencyTip : MissionTip;
            Tooltips.Add(Bound(w, page, () => _takes).gameObject, tip);
            Bound(w, page, () => _onLeave);
            Tooltips.Add(Bound(w, page, () => _finishes).gameObject, tip);
            Bound(w, page, () => _retirement);

            KodeWindow.ActionBarRow bar = KodeWindow.ActionBar(page);
            UIButton start = bar.Primary(_startText, Start);
            KodeWindow.NameButton(start, "start");
            string shown = _startText;
            w.AddSync(() =>
            {
                if (shown == _startText)
                    return;
                shown = _startText;
                start.Text(shown);
            });
            RP1View.BindEnabled(w, start, () => course.CanStart);
        }

        private static UIText Bound(KodeWindow w, UIObject parent, Func<string> text)
        {
            UIText t = w.BoundLabel(parent, text, true);
            t.tmpText.raycastTarget = true;
            w.Visible(t, () => text().Length > 0);
            return t;
        }

        private void Back()
        {
            _course = null;
            View.RequestRebuild();
        }

        private void Start()
        {
            if (_course == null || !_course.CanStart)
                return;
            if (CrewHandler.Instance.StartOrQueueCourse(_course) == CrewHandler.StartCourseResult.Failed)
                return;
            _course = null;
            View.RequestRebuild();
            _showAstronauts();
        }

        public override void OnSceneEnd() => _course = null;

        // ---- per frame ----

        public override void Update()
        {
            if (!Available || Time.unscaledTime < _nextRefresh)
                return;
            Refresh();
            if (_course != _builtCourse)
                return;
            if (_course != null && _crew.ShapeChanged)
                View.RequestRebuild();
        }

        private void Refresh()
        {
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            if (_course == null)
            {
                if (_list != null && CountChanged())
                    ReloadTemplates();
                return;
            }

            TrainingCourse c = _course;
            c.RecalculateBuildRate();
            _crew.Refresh(false, c);
            _seats = c.SeatMax > 0 ? $"{c.SeatsRemaining} remaining seat(s)." : "";
            _missing = c.StudentsMissing > 0 ? $"{c.StudentsMissing} more naut(s) required." : "";
            bool onLeave = c.AnyStudentOnLeave;
            double timeLeft = c.GetTimeLeft();
            double startUT = c.GetProjectedStartUT();
            _takes = $"Will take {RP0DTUtils.PrintDateDeltaCompact(timeLeft, true, false)}";
            _onLeave = onLeave ? $"Some crew are on leave. Training will start when all have returned, around {RP0DTUtils.PrintDate(startUT, false)}." : "";
            _finishes = $"and finish on {RP0DTUtils.PrintDate(startUT + timeLeft, false)}";
            _retirement = CrewHandler.Instance.RetirementEnabled && c.Students.Count > 0
                ? $"Retirement increase (avg): {RP0DTUtils.PrintDateDeltaCompact(c.AverageRetireExtension(), true, false)}"
                : "";
            _startText = onLeave ? "Queue Training" : "Start Training";
        }

        private bool CountChanged()
        {
            int n = 0;
            foreach (TrainingTemplate _ in CrewHandler.Instance.GetSelectableTemplates(_showAll))
                n++;
            return n != _templates.Count;
        }
    }
}
