using System.Collections.Generic;

namespace RP0.Crew
{
    /// <summary>One naut of the training lists, with what they are doing.</summary>
    public class CrewRosterRow
    {
        public ProtoCrewMember Naut;
        public CrewHandler.NautTrainingState State;

        /// <summary>The running or queued course, or null.</summary>
        public TrainingCourse Course;

        /// <summary>
        /// When the state ends: the course's end while training, its expected start while queued, the return to duty while
        /// inactive. NaN in the other states.
        /// </summary>
        public double CompletesUT;

        /// <summary>The earliest retirement, or 0 when unknown.</summary>
        public double RetireUT;
    }

    /// <summary>
    /// The crew listed on the Astronauts tab and in a new course: available crew, and on the Astronauts tab crew in flight too.
    /// </summary>
    public class CrewRosterReport
    {
        private readonly List<CrewRosterRow> _rows = new List<CrewRosterRow>();

        public IReadOnlyList<CrewRosterRow> Rows => _rows;

        public bool RetirementEnabled { get; private set; }

        public void Update(bool includeInFlight)
        {
            _rows.Clear();
            CrewHandler handler = CrewHandler.Instance;
            if (handler == null || HighLogic.CurrentGame == null)
                return;

            RetirementEnabled = handler.RetirementEnabled;
            double now = Planetarium.GetUniversalTime();
            KerbalRoster roster = HighLogic.CurrentGame.CrewRoster;
            for (int i = 0; i < roster.Count; i++)
            {
                ProtoCrewMember pcm = roster[i];
                if (pcm.type != ProtoCrewMember.KerbalType.Crew)
                    continue;
                if (pcm.rosterStatus != ProtoCrewMember.RosterStatus.Available &&
                    !(includeInFlight && pcm.rosterStatus == ProtoCrewMember.RosterStatus.Assigned))
                    continue;

                CrewHandler.NautTrainingState state = handler.GetTrainingState(pcm, out TrainingCourse course);
                double completes;
                switch (state)
                {
                    case CrewHandler.NautTrainingState.Training:
                        completes = now + course.GetTimeLeft();
                        break;
                    case CrewHandler.NautTrainingState.Queued:
                        completes = course.GetProjectedStartUT();
                        break;
                    case CrewHandler.NautTrainingState.Inactive:
                        completes = pcm.inactiveTimeEnd;
                        break;
                    default:
                        completes = double.NaN;
                        break;
                }

                _rows.Add(new CrewRosterRow
                {
                    Naut = pcm,
                    State = state,
                    Course = course,
                    CompletesUT = completes,
                    RetireUT = handler.GetRetireTime(pcm.name),
                });
            }
        }
    }
}
