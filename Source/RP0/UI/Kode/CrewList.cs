using System;
using System.Collections.Generic;
using System.Text;
using KodeKit;
using KodeUI;
using RP0.Crew;
using UnityEngine;
using UnityEngine.UI;

namespace RP0.Views
{
    /// <summary>
    /// The crew list of the Astronauts tab and of a new course: what each naut trains for and until when, with buttons to
    /// cancel a course or add an alarm.
    /// </summary>
    internal sealed class CrewList
    {
        private const string DateTemplate = "0000-00-00 00:00";
        private const string CourseTemplate = "Some long course name";
        private const float ActionsWidth = 110;
        private const float NameColumnWidth = 170;

        private class Line
        {
            public string Training = "";
            public string Completes = "";
            public string Retires = "";
            public bool Choosable;
        }

        private readonly CrewRosterReport _report = new CrewRosterReport();
        private readonly List<Line> _lines = new List<Line>();
        private int _builtShape;

        public IReadOnlyList<CrewRosterRow> Rows => _report.Rows;

        /// <summary>Whether the rows, their states or their courses changed since the list was built.</summary>
        public bool ShapeChanged => Shape() != _builtShape;

        /// <param name="course">The new course the list picks students for, or null.</param>
        public void Refresh(bool includeInFlight, TrainingCourse course)
        {
            _report.Update(includeInFlight);
            while (_lines.Count < _report.Rows.Count)
                _lines.Add(new Line());
            for (int i = 0; i < _report.Rows.Count; i++)
            {
                CrewRosterRow row = _report.Rows[i];
                Line l = _lines[i];
                l.Training = TrainingText(row);
                l.Completes = double.IsNaN(row.CompletesUT) ? "(n/a)" : RP0DTUtils.PrintDate(row.CompletesUT, false);
                l.Retires = row.RetireUT > 0 ? (_report.RetirementEnabled ? RP0DTUtils.PrintDate(row.RetireUT, false) : "(n/a)") : "(unknown)";
                l.Choosable = course != null && CrewHandler.Instance.CanChooseForCourse(course, row.Naut);
            }
        }

        private static string TrainingText(CrewRosterRow row)
        {
            switch (row.State)
            {
                case CrewHandler.NautTrainingState.Training: return row.Course.GetItemName();
                case CrewHandler.NautTrainingState.Queued: return "(queued)";
                case CrewHandler.NautTrainingState.InFlight: return "(in-flight)";
                case CrewHandler.NautTrainingState.Inactive: return "(inactive)";
                default: return "(free)";
            }
        }

        private int Shape()
        {
            int h = _report.Rows.Count;
            foreach (CrewRosterRow row in _report.Rows)
            {
                h = h * 31 + (row.Naut.name.GetHashCode() ^ ((int)row.State + 1) * 7919);
                // the row's buttons act on the course it was built with
                h = h * 31 + (row.Course?.GetHashCode() ?? 0);
            }
            return h;
        }

        /// <param name="open">Opens a naut's page (the Astronauts tab), or null.</param>
        /// <param name="course">The new course the names add to or take out of, or null.</param>
        public void Build(KodeWindow w, UIObject parent, float height, Action<ProtoCrewMember> open, TrainingCourse course)
        {
            _builtShape = Shape();

            Layout head = KodeWindow.Row(parent);
            KodeWindow.LiveLabel(head, "X 0", false).Text("");
            NameWidth(KodeWindow.Label(head, "<b>Name</b>").gameObject);
            KodeWindow.LiveLabel(head, CourseTemplate, false).Text("<b>Training</b>");
            KodeWindow.LiveLabel(head, DateTemplate, false).Text("<b>Completes</b>");
            KodeWindow.LiveLabel(head, DateTemplate, false).Text("<b>Retires NET</b>");
            Actions(head);

            KodeWindow.ScrollList(parent, height, out Layout list, 2);
            if (_report.Rows.Count == 0)
                KodeWindow.Label(list, "No crew.");
            for (int i = 0; i < _report.Rows.Count; i++)
                Row(w, list, i, open, course);
        }

        private void Row(KodeWindow w, UIObject parent, int index, Action<ProtoCrewMember> open, TrainingCourse course)
        {
            CrewRosterRow row = _report.Rows[index];
            ProtoCrewMember pcm = row.Naut;
            Layout r = KodeWindow.Row(parent);
            KodeWindow.LiveLabel(r, "X 0", false).Text($"{pcm.trait.Substring(0, 1)} {pcm.experienceLevel}");

            if (course != null)
            {
                Toggle t = w.CheckBox(r, pcm.name, () => course.Students.Contains(pcm), on =>
                {
                    if (on)
                        course.AddStudent(pcm);
                    else
                        course.RemoveStudent(pcm);
                }, null, "student:" + pcm.name);
                NameWidth(KodeWindow.RowOf(t));
                Tooltips.Add(KodeWindow.RowOf(t), "Select for training");
                t.interactable = LineAt(index).Choosable;
                w.AddSync(() =>
                {
                    bool c = LineAt(index).Choosable;
                    if (t.interactable != c)
                        t.interactable = c;
                });
            }
            else if (open != null)
            {
                UIButton b = KodeWindow.ListRow(r, pcm.name, () => open(pcm));
                NameWidth(b.gameObject);
                KodeWindow.NameButton(b, "naut:" + pcm.name);
            }
            else
            {
                NameWidth(KodeWindow.Label(r, pcm.name).gameObject);
            }

            w.BoundLabel(r, CourseTemplate, () => LineAt(index).Training);
            w.BoundLabel(r, DateTemplate, () => LineAt(index).Completes);
            w.BoundLabel(r, DateTemplate, () => LineAt(index).Retires);

            Layout actions = Actions(r);
            switch (row.State)
            {
                case CrewHandler.NautTrainingState.Training:
                    CancelButton(actions, row.Course, pcm);
                    AlarmButton(actions, pcm, () => CrewHandler.Instance.CreateCourseFinishAlarm(pcm, row.Course));
                    break;
                case CrewHandler.NautTrainingState.Queued:
                    UIButton q = null;
                    q = KodeWindow.Button(actions, "X", () => ConfirmCancelQueued(q.gameObject, row.Course), ButtonRole.Danger);
                    KodeWindow.NameButton(q, "cancelQueued:" + pcm.name);
                    Tooltips.Add(q.gameObject, "Cancel queued training");
                    break;
                case CrewHandler.NautTrainingState.Inactive:
                    AlarmButton(actions, pcm, () => CrewHandler.Instance.CreateReturnToDutyAlarm(pcm));
                    break;
            }
        }

        private Line LineAt(int index) => index < _lines.Count ? _lines[index] : _empty;

        private static readonly Line _empty = new Line();

        private static Layout Actions(UIObject row)
        {
            Layout a = row.Add<Layout>("Actions");
            a.Horizontal().ControlChildSize(true, true).ChildForceExpand(false, false).Spacing(2);
            a.PreferredWidth(ActionsWidth);
            a.Finish();
            return a;
        }

        /// <summary>Gives the name column the same width in the heading and every row, whatever widget holds the name.</summary>
        private static void NameWidth(GameObject go)
        {
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le == null)
                le = go.AddComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = NameColumnWidth;
            le.flexibleWidth = 0;
        }

        private static void AlarmButton(UIObject parent, ProtoCrewMember pcm, Action create)
        {
            UIButton b = KodeWindow.Button(parent, "Alarm", create);
            KodeWindow.NameButton(b, "alarm:" + pcm.name);
            Tooltips.Add(b.gameObject, "Add alarm");
        }

        /// <summary>
        /// A button that cancels the course, or takes only this naut out when the course doesn't need them. Short: "X",
        /// otherwise "Cancel" or "Remove".
        /// </summary>
        public static void CancelButton(UIObject parent, TrainingCourse course, ProtoCrewMember pcm, bool shortText = true)
        {
            UIButton b = null;
            if (course.CancelsWhenStudentLeaves)
            {
                b = KodeWindow.Button(parent, shortText ? "X" : "Cancel", () => ConfirmCancel(b.gameObject, course), ButtonRole.Danger);
                KodeWindow.NameButton(b, "cancel:" + pcm.name);
                Tooltips.Add(b.gameObject, "Cancel training");
            }
            else
            {
                b = KodeWindow.Button(parent, shortText ? "X" : "Remove", () => ConfirmLeave(b.gameObject, course, pcm), ButtonRole.Danger);
                KodeWindow.NameButton(b, "remove:" + pcm.name);
                Tooltips.Add(b.gameObject, "Remove from training");
            }
        }

        private static void ConfirmLeave(GameObject owner, TrainingCourse course, ProtoCrewMember pcm)
        {
            Dialogs.Confirm(owner, "Remove from Training?",
                $"Are you sure you want to remove {pcm.name} from training? They will lose any retirement benefit of the training as well.",
                "Remove", () => CrewHandler.Instance.RemoveStudentFromCourse(course, pcm));
        }

        private static void ConfirmCancel(GameObject owner, TrainingCourse course)
        {
            var sb = new StringBuilder("Are you sure you want to cancel this training? The following students will be removed (losing all retirement benefit from the training):");
            foreach (ProtoCrewMember s in course.Students)
                sb.Append('\n').Append(s.name);
            Dialogs.Confirm(owner, "Cancel Training?", sb.ToString(), "Cancel training", () => CrewHandler.Instance.CancelCourse(course));
        }

        private static void ConfirmCancelQueued(GameObject owner, TrainingCourse course)
        {
            var sb = new StringBuilder("Are you sure you want to cancel this queued training? It will no longer start when the following crew return to duty:");
            foreach (ProtoCrewMember s in course.Students)
                sb.Append('\n').Append(s.name);
            Dialogs.Confirm(owner, "Cancel Queued Training?", sb.ToString(), "Cancel training", () => CrewHandler.Instance.CancelQueuedCourse(course));
        }
    }
}
