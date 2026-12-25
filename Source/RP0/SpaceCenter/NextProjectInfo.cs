using UniLinq;
using RP0.ModIntegrations;

namespace RP0
{
    /// <summary>
    /// The project that finishes next, with the name and location the Space Center Management window shows for it.
    /// The KAC alarm for the next project uses the same name.
    /// </summary>
    public class NextProjectInfo
    {
        public ISpaceCenterProject Project { get; private set; }

        /// <summary>
        /// Empty when there is no project.
        /// </summary>
        public string Name { get; private set; } = string.Empty;

        /// <summary>
        /// Where the project runs: the launch complex, pad, "Tech", "KSC" and so on. Can be empty.
        /// </summary>
        public string Location { get; private set; } = string.Empty;

        public double TimeLeft { get; private set; }

        /// <summary>
        /// Funds gained (or lost, below 0) by the budget until the project is done. NaN without a project, or when it is
        /// more than five years away.
        /// </summary>
        public double BudgetDelta { get; private set; } = double.NaN;

        /// <summary>Time can be warped to the project's end: there is one, and the scene isn't the editor.</summary>
        public bool CanWarp => Project != null && !HighLogic.LoadedSceneIsEditor;

        private ISpaceCenterProject _alarmProject;
        private string _alarmName;

        public void Update()
        {
            ISpaceCenterProject nextThing = KCTUtilities.GetNextThingToFinish();
            string txt = "";
            string locTxt = string.Empty;
            double timeLeft = nextThing?.GetTimeLeft() ?? 0d;
            if (nextThing != null)
            {
                txt = nextThing.GetItemName();
                locTxt = "VAB";
                switch (nextThing.GetProjectType())
                {
                    case ProjectType.None:
                        locTxt = string.Empty;
                        break;
                    case ProjectType.Reconditioning:
                        if (nextThing is ReconRolloutProject reconRoll)
                        {
                            switch (reconRoll.RRType)
                            {
                                case ReconRolloutProject.RolloutReconType.Reconditioning:
                                    locTxt = reconRoll.launchPadID;
                                    break;
                                case ReconRolloutProject.RolloutReconType.Rollout:
                                {
                                    VesselProject associated = reconRoll.LC.Warehouse.FirstOrDefault(vp => vp.shipID == reconRoll.AssociatedIdAsGuid);
                                    txt = $"{associated.shipName} Rollout at {reconRoll.launchPadID}";
                                    locTxt = "";
                                    break;
                                }
                                case ReconRolloutProject.RolloutReconType.Rollback:
                                {
                                    VesselProject associated = reconRoll.LC.Warehouse.FirstOrDefault(vp => vp.shipID == reconRoll.AssociatedIdAsGuid);
                                    txt = $"{associated.shipName} Rollback at {reconRoll.launchPadID}";
                                    locTxt = "";
                                    break;
                                }
                                case ReconRolloutProject.RolloutReconType.Recovery:
                                {
                                    VesselProject associated = reconRoll.LC.Warehouse.FirstOrDefault(vp => vp.shipID == reconRoll.AssociatedIdAsGuid);
                                    txt = $"{associated.shipName} Recovery";
                                    locTxt = associated.LC.Name;
                                    break;
                                }
                                default:
                                    locTxt = "Storage";
                                    break;
                            }
                        }
                        break;
                    case ProjectType.AirLaunch:
                        if (nextThing is ReconRolloutProject ar)
                        {
                            VesselProject associated = ar.AssociatedVP;
                            if (associated != null)
                            {
                                if (ar.RRType == ReconRolloutProject.RolloutReconType.AirlaunchMount)
                                    txt = $"{associated.shipName} Mounting";
                                else
                                    txt = $"{associated.shipName} Unmounting";
                            }
                            else
                                txt = "Airlaunch Operations";

                            locTxt = ar.LC.Name;
                        }
                        break;
                    case ProjectType.VAB:
                    case ProjectType.SPH:
                        if (nextThing is VesselProject vp)
                        {
                            locTxt = vp.LC == null ? "Vessel" : vp.LC.Name;
                        }
                        break;
                    case ProjectType.TechNode:
                        locTxt = "Tech";
                        break;
                    case ProjectType.KSC:
                        locTxt = "KSC";
                        break;
                    case ProjectType.Crew:
                        locTxt = txt;
                        txt = "Training";
                        break;
                    case ProjectType.CrewRnR:
                        locTxt = string.Empty;
                        break;
                }
            }

            Project = nextThing;
            Name = txt;
            Location = locTxt;
            TimeLeft = timeLeft;
            BudgetDelta = nextThing == null || timeLeft > 86400d * 365.25 * 5 ? double.NaN : SpaceCenterManagement.Instance.GetBudgetDelta(timeLeft);
        }

        /// <summary>
        /// Creates, moves or deletes the KAC alarm for the next project when automatic alarms are on.
        /// Compares with the project of the previous call, and does nothing when that call had no project.
        /// Call <see cref="Update"/> first.
        /// </summary>
        public void UpdateAlarm()
        {
            ISpaceCenterProject nextThing = Project;
            string txt = Name;
            double timeLeft = TimeLeft;

            double UT = Planetarium.GetUniversalTime();
            bool staleAlarm = _alarmProject != nextThing || _alarmName != txt || (timeLeft > 100 && !KCTUtilities.IsApproximatelyEqual(SpaceCenterManagement.Instance.AlarmUT - UT, timeLeft));
            // if the timeLeft is less than 100, the difference might be less than a second due to frame times, so we don't care about it
            if (KCTSettings.Instance.AutoAlarms && _alarmProject != null && (staleAlarm || !AlarmHelper.AlarmExistsID(SpaceCenterManagement.Instance.AlarmId)))
            {
                SpaceCenterManagement.Instance.AlarmUT = timeLeft + UT;
                if (nextThing == null)
                {
                    if (string.IsNullOrEmpty(SpaceCenterManagement.Instance.AlarmId) || (!AlarmHelper.DeleteAlarmWithID(SpaceCenterManagement.Instance.AlarmId)))
                    {
                        RP0Debug.Log("No old alarm found");
                    }
                    else
                    {
                        RP0Debug.Log("Old alarm deleted");
                    }
                    SpaceCenterManagement.Instance.AlarmId = "";
                }
                else if (!AlarmHelper.AlarmExistsID(SpaceCenterManagement.Instance.AlarmId))
                {
                    RP0Debug.Log($"Creating new alarm");
                    KACWrapper.KACAPI.AlarmTypeEnum alarmType = KACWrapper.KACAPI.AlarmTypeEnum.Raw;
                    if (nextThing.GetProjectType() == ProjectType.Crew || nextThing.GetProjectType() == ProjectType.CrewRnR) alarmType = KACWrapper.KACAPI.AlarmTypeEnum.Crew; // TODO, get the specific crew member(s) being trained?
                    else if (nextThing.GetProjectType() == ProjectType.TechNode) alarmType = KACWrapper.KACAPI.AlarmTypeEnum.ScienceLab;
                    SpaceCenterManagement.Instance.AlarmId = AlarmHelper.CreateAlarm($"RP-1: {txt}", "", SpaceCenterManagement.Instance.AlarmUT, alarmType);
                }
                else
                {
                    RP0Debug.Log($"Changing existing alarm");
                    AlarmHelper.ChangeAlarm(SpaceCenterManagement.Instance.AlarmId, $"RP-1: {txt}", "", SpaceCenterManagement.Instance.AlarmUT);
                }
            }
            _alarmProject = nextThing;
            _alarmName = txt;
        }
    }
}
