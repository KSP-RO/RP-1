namespace RP0
{
    /// <summary>
    /// The setup steps of a new career, shown in the Space Center Setup window until they are done.
    /// </summary>
    public static class FirstRunChecklist
    {
        public enum Step { Site, Programs, Contract, StarterLC, Applicants }

        /// <summary>
        /// Whether the step still has to be done. Picking a site is never marked done.
        /// </summary>
        public static bool IsOpen(Step step)
        {
            SpaceCenterManagement scm = SpaceCenterManagement.Instance;
            switch (step)
            {
                case Step.Programs: return !scm.StartedProgram;
                case Step.Contract: return !scm.AcceptedContract;
                case Step.StarterLC: return !scm.StarterLCBuilding;
                case Step.Applicants: return !scm.HiredStarterApplicants;
                default: return true;
            }
        }

        /// <summary>
        /// The step's number among the open steps, counting from 1.
        /// </summary>
        public static int Number(Step step)
        {
            int n = 0;
            for (Step s = Step.Site; s <= step; s++)
                if (IsOpen(s))
                    n++;
            return n;
        }

        /// <summary>
        /// The setup window should close for good: Space Center Management is off, or the player chose not to see it again.
        /// </summary>
        public static bool Dismissed => SCMSaveSettings.IsPrimarilyDisabled || SpaceCenterManagement.Instance.DontShowFirstRunAgain;
    }
}
