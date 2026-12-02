using System;
using System.Text;
using UnityEngine;

namespace RP0.Crew
{
    public class TrainingGUI : UIBase
    {
        private TrainingCourse _selectedCourse = null;
        private ProtoCrewMember _selectedNaut = null;
        private Vector2 _nautListScroll = new Vector2();
        private Vector2 _courseSelectorScroll = new Vector2();
        private GUIStyle _courseBtnStyle = null;
        private GUIStyle _courseBtnUnavailStyle = null;
        private GUIStyle _tempCourseLblStyle = null;
        private GUIStyle _lockedCourseLblStyle = null;
        private readonly GUIContent _nautRowAlarmBtnContent = new GUIContent(GameDatabase.Instance.GetTexture("RP-1/KACIcon15", false), "Add alarm");
        private bool _showAllTrainings = false;
        private static readonly Color _colorUnavailable = new Color(1f, 176f / 255f, 153f / 255f);

        protected override void OnStart()
        {
            var evt = GameEvents.FindEvent<EventVoid>("OnKctRecalculateBuildRates");
            if (evt != null)
            {
                evt.Add(OnRecalcBuildRates);
            }
        }

        protected override void OnDestroy()
        {
            var evt = GameEvents.FindEvent<EventVoid>("OnKctRecalculateBuildRates");
            if (evt != null)
            {
                evt.Remove(OnRecalcBuildRates);
            }
        }

        private void OnRecalcBuildRates()
        {
            if (_selectedCourse != null)
                _selectedCourse.RecalculateBuildRate();
        }

        protected void RenderNautListHeading()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("", GUILayout.Width(24));
            GUILayout.Label("Name", BoldLabel, GUILayout.Width(144));
            GUILayout.Label("Training", BoldLabel, GUILayout.Width(96));
            GUILayout.Label("Completes", BoldLabel, GUILayout.Width(80));
            GUILayout.Label("Retires NET", BoldLabel, GUILayout.Width(80));
            GUILayout.EndHorizontal();
        }

        protected void RenderNautListRow(UITab currentTab, ProtoCrewMember student)
        {
            CrewHandler.NautTrainingState state = CrewHandler.Instance.GetTrainingState(student, out TrainingCourse course);
            GUILayout.BeginHorizontal();
            try
            {
                GUILayout.Label($"{student.trait.Substring(0, 1)} {student.experienceLevel}", GUILayout.Width(24));
                if (_selectedCourse != null && CrewHandler.Instance.CanChooseForCourse(_selectedCourse, student))
                {
                    bool selectedForCourse = _selectedCourse.Students.Contains(student);
                    var c = new GUIContent(student.name, "Select for training");
                    if (RenderToggleButton(c, selectedForCourse, GUILayout.Width(144)))
                    {
                        if (selectedForCourse)
                            _selectedCourse.RemoveStudent(student);
                        else
                            _selectedCourse.AddStudent(student);
                    }
                }
                else if (currentTab == UITab.Astronauts)
                {
                    if (GUILayout.Button(student.name, HighLogic.Skin.button, GUILayout.Width(144)))
                    {
                        _selectedNaut = student;
                    }
                }
                else
                {
                    GUILayout.Label(student.name, GUILayout.Width(144));
                }

                string courseText, complete, retires;
                switch (state)
                {
                    case CrewHandler.NautTrainingState.Training:
                        courseText = course.GetItemName();
                        complete = RP0DTUtils.PrintDate(Planetarium.GetUniversalTime() + course.GetTimeLeft(), false);
                        break;
                    case CrewHandler.NautTrainingState.Queued:
                        courseText = "(queued)";
                        complete = RP0DTUtils.PrintDate(course.GetProjectedStartUT(), false);
                        break;
                    case CrewHandler.NautTrainingState.InFlight:
                        courseText = "(in-flight)";
                        complete = "(n/a)";
                        break;
                    case CrewHandler.NautTrainingState.Inactive:
                        courseText = "(inactive)";
                        complete = RP0DTUtils.PrintDate(student.inactiveTimeEnd, false);
                        break;
                    default:
                        courseText = "(free)";
                        complete = "(n/a)";
                        break;
                }
                GUILayout.Label(courseText, GUILayout.Width(96));
                GUILayout.Label(complete, GUILayout.Width(80));

                double retireTime = CrewHandler.Instance.GetRetireTime(student.name);
                if (retireTime > 0d)
                {
                    retires = CrewHandler.Instance.RetirementEnabled ? RP0DTUtils.PrintDate(retireTime, false) : "(n/a)";
                }
                else
                {
                    retires = "(unknown)";
                }
                GUILayout.Label(retires, GUILayout.Width(80));

                switch (state)
                {
                    case CrewHandler.NautTrainingState.Training:
                        if (course.CancelsWhenStudentLeaves)
                        {
                            if (GUILayout.Button(new GUIContent("X", "Cancel training"), HighLogic.Skin.button, GUILayout.ExpandWidth(false)))
                                ConfirmCancelCourse(course);
                        }
                        else
                        {
                            if (GUILayout.Button(new GUIContent("X", "Remove from training"), HighLogic.Skin.button, GUILayout.ExpandWidth(false)))
                                ConfirmLeaveCourse(course, student);
                        }

                        if (GUILayout.Button(_nautRowAlarmBtnContent, HighLogic.Skin.button, GUILayout.ExpandWidth(false)))
                            CrewHandler.Instance.CreateCourseFinishAlarm(student, course);
                        break;
                    case CrewHandler.NautTrainingState.Queued:
                        if (GUILayout.Button(new GUIContent("X", "Cancel queued training"), HighLogic.Skin.button, GUILayout.ExpandWidth(false)))
                            ConfirmCancelQueuedCourse(course);
                        break;
                    case CrewHandler.NautTrainingState.Inactive:
                        if (GUILayout.Button(_nautRowAlarmBtnContent, HighLogic.Skin.button, GUILayout.ExpandWidth(false)))
                            CrewHandler.Instance.CreateReturnToDutyAlarm(student);
                        break;
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
            GUILayout.EndHorizontal();
        }

        private void RenderSummaryBody(UITab currentTab)
        {
            float scrollHeight = currentTab == UITab.Astronauts ? 420 : 305;
            _nautListScroll = GUILayout.BeginScrollView(_nautListScroll, GUILayout.Width(505), GUILayout.Height(scrollHeight));
            try
            {
                RenderNautListHeading();
                for (int i = 0; i < HighLogic.CurrentGame.CrewRoster.Count; i++)
                {
                    ProtoCrewMember student = HighLogic.CurrentGame.CrewRoster[i];
                    if (student.type == ProtoCrewMember.KerbalType.Crew &&
                        (student.rosterStatus == ProtoCrewMember.RosterStatus.Available ||
                         (currentTab == UITab.Astronauts && student.rosterStatus == ProtoCrewMember.RosterStatus.Assigned)))
                    {
                        RenderNautListRow(currentTab, student);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
            GUILayout.EndScrollView();
        }

        public UITab RenderSummaryTab()
        {
            _selectedCourse = null;
            _selectedNaut = null;
            RenderSummaryBody(UITab.Astronauts);
            return _selectedNaut == null ? UITab.Astronauts : UITab.Naut;
        }

        protected void RenderCourseSelector()
        {
            if (_courseBtnStyle == null)
            {
                _courseBtnStyle = new GUIStyle(HighLogic.Skin.button);
                _courseBtnStyle.normal.textColor = Color.yellow;
            }

            if (_courseBtnUnavailStyle == null)
            {
                _courseBtnUnavailStyle = new GUIStyle(HighLogic.Skin.button);
                _courseBtnUnavailStyle.normal.textColor = _colorUnavailable;
            }

            _courseSelectorScroll = GUILayout.BeginScrollView(_courseSelectorScroll, GUILayout.Width(505), GUILayout.Height(430));
            try
            {
                foreach (TrainingTemplate course in CrewHandler.Instance.GetSelectableTemplates(_showAllTrainings))
                {
                    bool isLocked = course.IsLockedByAC;
                    var style = isLocked ? _courseBtnUnavailStyle : (course.isTemporary ? _courseBtnStyle : HighLogic.Skin.button);
                    var c = new GUIContent(course.name, isLocked ? $"Requires level {course.ACLevelRequirement + 1} AC.\n{course.PartsTooltip}" : course.PartsTooltip);
                    if (GUILayout.Button(c, style))
                    {
                        _selectedCourse = new TrainingCourse(course);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
            GUILayout.EndScrollView();
        }

        public UITab RenderCoursesTab()
        {
            _selectedCourse = null;
            RenderCourseSelector();
            GUILayout.BeginHorizontal();
            _showAllTrainings = GUILayout.Toggle(_showAllTrainings, "Show all possible trainings");
            GUILayout.EndHorizontal();
            return _selectedCourse == null ? UITab.Training : UITab.NewCourse;
        }

        public UITab RenderNewCourseTab()
        {
            if (_tempCourseLblStyle == null)
            {
                _tempCourseLblStyle = new GUIStyle(GUI.skin.label);
                _tempCourseLblStyle.normal.textColor = Color.yellow;
            }

            if (_lockedCourseLblStyle == null)
            {
                _lockedCourseLblStyle = new GUIStyle(GUI.skin.label);
                _lockedCourseLblStyle.normal.textColor = _colorUnavailable;
            }

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label(_selectedCourse.GetItemName());
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_selectedCourse.Description))
                GUILayout.Label(_selectedCourse.Description);

            if (_selectedCourse.IsLockedByAC)
                GUILayout.Label($"This training requires an Astronaut Complex of level {_selectedCourse.ACLevelRequirement + 1} or higher. Upgrade the Astronaut Complex.", _lockedCourseLblStyle);

            if (_selectedCourse.IsTemporary)
                GUILayout.Label("Tech for this part is still being researched", _tempCourseLblStyle);

            RenderSummaryBody(UITab.NewCourse);
            if (_selectedCourse.SeatMax > 0)
                GUILayout.Label($"{_selectedCourse.SeatsRemaining} remaining seat(s).");
            if (_selectedCourse.StudentsMissing > 0)
                GUILayout.Label($"{_selectedCourse.StudentsMissing} more naut(s) required.");
            const string tooltipProf = "Time for Proficiency training varies\nbased on nauts' prior proficiencies";
            const string tooltipMission = "Time for Mission training varies\nbased on nauts' stupidity";
            string typeTooltip = _selectedCourse.Type == TrainingTemplate.TrainingType.Proficiency ? tooltipProf : tooltipMission;

            // A course with crew on R&R is queued and starts once all of them are back, so its finish
            // date counts from that start rather than from now.
            bool anyOnLeave = _selectedCourse.AnyStudentOnLeave;
            double timeLeft = _selectedCourse.GetTimeLeft();
            double startUT = _selectedCourse.GetProjectedStartUT();
            GUILayout.Label(new GUIContent($"Will take {RP0DTUtils.PrintDateDeltaCompact(timeLeft, true, false)}", typeTooltip));
            if (anyOnLeave)
                GUILayout.Label($"Some crew are on leave. Training will start when all have returned, around {RP0DTUtils.PrintDate(startUT, false)}.");
            GUILayout.Label(new GUIContent($"and finish on {RP0DTUtils.PrintDate(startUT + timeLeft, false)}", typeTooltip));
            if (CrewHandler.Instance.RetirementEnabled && _selectedCourse.Students.Count > 0)
            {
                GUILayout.Label($"Retirement increase (avg): {RP0DTUtils.PrintDateDeltaCompact(_selectedCourse.AverageRetireExtension(), true, false)}");
            }

            if (_selectedCourse.CanStart &&
                GUILayout.Button(anyOnLeave ? "Queue Training" : "Start Training", HighLogic.Skin.button, GUILayout.ExpandWidth(false)) &&
                CrewHandler.Instance.StartOrQueueCourse(_selectedCourse) != CrewHandler.StartCourseResult.Failed)
            {
                _selectedCourse = null;
            }
            return _selectedCourse == null ? UITab.Astronauts : UITab.NewCourse;
        }

        public void RenderNautTab()
        {
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label(_selectedNaut.name);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            try
            {
                GUILayout.Label($"{_selectedNaut.trait} {_selectedNaut.experienceLevel.ToString():D}");
                double retireTime = CrewHandler.Instance.GetRetireTime(_selectedNaut.name);
                if (CrewHandler.Instance.RetirementEnabled && retireTime > 0d)
                {
                    GUILayout.Space(8);
                    GUILayout.Label($"Retires NET {RP0DTUtils.PrintDate(retireTime, false)}", RightLabel);
                }
            }
            catch(Exception ex)
            {
                Debug.LogException(ex);
            }
            GUILayout.EndHorizontal();

            double nlt = CrewHandler.Instance.GetLatestRetireTime(_selectedNaut.name);
            if (nlt > 0)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(string.Empty, GUILayout.ExpandWidth(true));
                GUILayout.Label($"Retires NLT {RP0DTUtils.PrintDate(nlt, false)}", RightLabel);
                GUILayout.EndHorizontal();
            }

            if (CrewHandler.Instance.GetTrainingState(_selectedNaut, out TrainingCourse currentCourse) == CrewHandler.NautTrainingState.Training)
            {
                GUILayout.BeginHorizontal();
                try
                {
                    if (!currentCourse.HasTemplate)
                        GUILayout.Label("Training paused - purchase the required part to resume");
                    else
                        GUILayout.Label($"Training for {currentCourse.GetItemName()} until {RP0DTUtils.PrintDate(Planetarium.GetUniversalTime() + currentCourse.GetTimeLeft(), false)}");
                    if (currentCourse.CancelsWhenStudentLeaves)
                    {
                        if (GUILayout.Button("Cancel", HighLogic.Skin.button, GUILayout.ExpandWidth(false)))
                            ConfirmCancelCourse(currentCourse);
                    }
                    else
                    {
                        if (GUILayout.Button("Remove", HighLogic.Skin.button, GUILayout.ExpandWidth(false)))
                            ConfirmLeaveCourse(currentCourse, _selectedNaut);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Label(CrewHandler.Instance.GetTrainingString(_selectedNaut));
        }

        private void ConfirmLeaveCourse(TrainingCourse course, ProtoCrewMember student)
        {
            DialogGUIBase[] options = new DialogGUIBase[3];
            options[0] = new DialogGUIFlexibleSpace();
            options[1] = new DialogGUIButton("Yes", () => CrewHandler.Instance.RemoveStudentFromCourse(course, student));
            options[2] = new DialogGUIButton("No", () => { });

            var diag = new MultiOptionDialog("ConfirmStudentDropCourse", $"Are you sure you want to remove {student.name} from training? They will lose any retirement benefit of the training as well.", "Remove from Training?",
                HighLogic.UISkin,
                new Rect(0.5f, 0.5f, 150f, 60f),
                new DialogGUIFlexibleSpace(),
                new DialogGUIHorizontalLayout(options));
            PopupDialog.SpawnPopupDialog(diag, false, HighLogic.UISkin).HideGUIsWhilePopup();
        }

        private void ConfirmCancelCourse(TrainingCourse course)
        {
            DialogGUIBase[] options = new DialogGUIBase[3];
            options[0] = new DialogGUIFlexibleSpace();
            options[1] = new DialogGUIButton("Yes", () => CrewHandler.Instance.CancelCourse(course));
            options[2] = new DialogGUIButton("No", () => { });
            var sb = new StringBuilder("Are you sure you want to cancel this training? The following students will be removed (losing all retirement benefit from the training):");
            foreach (ProtoCrewMember stud in course.Students)
            {
                sb.AppendLine();
                sb.Append(stud.name);
            }
            var diag = new MultiOptionDialog("ConfirmCancelCourse", sb.ToStringAndRelease(), "Cancel Training?",
                HighLogic.UISkin,
                new Rect(0.5f, 0.5f, 150f, 60f),
                new DialogGUIFlexibleSpace(),
                new DialogGUIHorizontalLayout(options));
            PopupDialog.SpawnPopupDialog(diag, false, HighLogic.UISkin).HideGUIsWhilePopup();
        }

        private void ConfirmCancelQueuedCourse(TrainingCourse course)
        {
            DialogGUIBase[] options = new DialogGUIBase[3];
            options[0] = new DialogGUIFlexibleSpace();
            options[1] = new DialogGUIButton("Yes", () => CrewHandler.Instance.CancelQueuedCourse(course));
            options[2] = new DialogGUIButton("No", () => { });
            var sb = new StringBuilder("Are you sure you want to cancel this queued training? It will no longer start when the following crew return to duty:");
            foreach (ProtoCrewMember stud in course.Students)
            {
                sb.AppendLine();
                sb.Append(stud.name);
            }
            var diag = new MultiOptionDialog("ConfirmCancelPendingCourse", sb.ToStringAndRelease(), "Cancel Queued Training?",
                HighLogic.UISkin,
                new Rect(0.5f, 0.5f, 150f, 60f),
                new DialogGUIFlexibleSpace(),
                new DialogGUIHorizontalLayout(options));
            PopupDialog.SpawnPopupDialog(diag, false, HighLogic.UISkin).HideGUIsWhilePopup();
        }
    }
}
