using System.Collections.Generic;
using ROUtils;

namespace RP0
{
    // The rows and figures of the project lists in the Space Center Management window.

    public struct IntegrationRow
    {
        /// <summary>
        /// Position in the launch complex's integration list.
        /// </summary>
        public int Index;
        public VesselProject Vessel;

        public bool CanMoveUp;
        public bool CanMoveDown;

        /// <summary>
        /// The vessel isn't integrating yet, so TimeLeft is an estimate that starts after TimeBefore.
        /// </summary>
        public bool IsEstimate;
        public double TimeLeft;
        public double TimeBefore;
    }

    /// <summary>
    /// The integration list of one launch complex, with the time left for each vessel.
    /// The estimates count in the efficiency the launch complex gains on the vessels before.
    /// Vessels with invalid parts are left out.
    /// </summary>
    public class IntegrationListReport
    {
        private readonly List<IntegrationRow> _rows = new List<IntegrationRow>();

        public IReadOnlyList<IntegrationRow> Rows => _rows;

        public void Update(LaunchComplex lc)
        {
            _rows.Clear();
            double accumulatedTimeBefore = 0d;
            double accumEffic = lc.Efficiency;
            for (int i = 0; i < lc.BuildList.Count; i++)
            {
                VesselProject b = lc.BuildList[i];
                if (!b.AllPartsValid)
                    continue;

                var row = new IntegrationRow
                {
                    Index = i,
                    Vessel = b,
                    CanMoveUp = i > 0,
                    CanMoveDown = i < lc.BuildList.Count - 1
                };

                if (b.BuildRate > 0)
                {
                    row.TimeLeft = b.GetTimeLeft(out accumEffic);
                    accumulatedTimeBefore += row.TimeLeft;
                }
                else
                {
                    if (accumulatedTimeBefore == 0d)
                        accumulatedTimeBefore = lc.GetBlockingProjectTimeLeft();
                    row.IsEstimate = true;
                    row.TimeBefore = accumulatedTimeBefore;
                    row.TimeLeft = b.GetTimeLeftEst(accumulatedTimeBefore, accumEffic, out accumEffic);
                    accumulatedTimeBefore += row.TimeLeft;
                }

                _rows.Add(row);
            }
        }
    }

    /// <summary>
    /// Totals of the constructions under way at one site.
    /// </summary>
    public class ConstructionListReport
    {
        /// <summary>
        /// What the constructions with progress cost per day at their current work rates.
        /// </summary>
        public double CostPerDay { get; private set; }

        public double RemainingCost { get; private set; }

        public void Update(LCSpaceCenter ksc)
        {
            double totalCost = 0d;
            double costday = 0d;
            foreach (ConstructionProject c in ksc.Constructions)
            {
                totalCost += c.RemainingCost;
                double br = c.GetBuildRate();
                if (br > 0d)
                {
                    costday += br * 86400d / c.BP * -CurrencyUtils.Funds(c.TransactionReason, -c.cost * c.RushMultiplier);
                }
            }

            CostPerDay = costday;
            RemainingCost = totalCost;
        }
    }

    public enum CombinedRowTimeState
    {
        /// <summary>
        /// Has progress rate. TimeLeft is the time left.
        /// </summary>
        Running,

        /// <summary>
        /// A tech that has research rate, but a parent tech above it in the queue isn't done yet.
        /// </summary>
        WaitingForPrereq,

        /// <summary>
        /// A vessel whose launch complex is being built or modified.
        /// </summary>
        SiteReconstructing,

        /// <summary>
        /// A training course whose part isn't purchased.
        /// </summary>
        PartNotPurchased,

        /// <summary>
        /// No progress rate yet. TimeLeft is an estimate that starts after TimeBefore.
        /// </summary>
        Estimated
    }

    public struct CombinedProjectRow
    {
        public ISpaceCenterProject Project;

        /// <summary>
        /// The project is done but not yet removed from its list. Such rows have no time state.
        /// </summary>
        public bool IsComplete;

        /// <summary>
        /// For vessels and techs, the time of the projects before it in its queue.
        /// </summary>
        public double TimeBefore;

        /// <summary>
        /// The estimate the list is sorted by, together with TimeBefore.
        /// </summary>
        public double EstimatedTime;

        public CombinedRowTimeState TimeState;
        public double TimeLeft;

        /// <summary>
        /// Year-based research rate multiplier. Techs only.
        /// </summary>
        public double RateMult;
    }

    /// <summary>
    /// All projects of all sites in one list, sorted by when they are estimated to finish: integration, LC operations,
    /// repairs, constructions, research, training, fund and staff targets, and astronauts on R&amp;R.
    /// </summary>
    public class CombinedProjectList
    {
        private readonly List<ISpaceCenterProject> _allItems = new List<ISpaceCenterProject>();
        private readonly Dictionary<ISpaceCenterProject, double> _timeBeforeItem = new Dictionary<ISpaceCenterProject, double>();
        private readonly Dictionary<ISpaceCenterProject, double> _estTimeForItem = new Dictionary<ISpaceCenterProject, double>();
        private readonly List<CombinedProjectRow> _rows = new List<CombinedProjectRow>();

        public IReadOnlyList<CombinedProjectRow> Rows => _rows;

        /// <summary>
        /// A project's name in the list, with its launch complex, pad or vessel where the project's own name doesn't say.
        /// </summary>
        public static string NameOf(ISpaceCenterProject t)
        {
            if (t is ReconRolloutProject r)
            {
                if (r.RRType == ReconRolloutProject.RolloutReconType.Reconditioning)
                    return $"{r.LC.Name}: {r.GetItemName()} {r.launchPadID}";
                VesselProject vp = r.AssociatedVP;
                if (vp == null)
                    return r.GetItemName();
                if (r.RRType == ReconRolloutProject.RolloutReconType.Rollout)
                    return $"{vp.LC.Name}: Rollout {vp.shipName} to {r.launchPadID}";
                if (r.RRType == ReconRolloutProject.RolloutReconType.AirlaunchMount || r.RRType == ReconRolloutProject.RolloutReconType.AirlaunchUnmount)
                    return $"{r.GetItemName()}: {vp.shipName}";
                return $"{vp.LC.Name}: {r.GetItemName()} {vp.shipName}";
            }
            if (t is VesselProject b)
                return $"{b.LC.Name}: {b.GetItemName()}";
            return t.GetItemName();
        }

        private int CompareBuildItems(ISpaceCenterProject a, ISpaceCenterProject b)
        {
            return (_timeBeforeItem.ValueOrDefault(a) + _estTimeForItem[a]).CompareTo(_timeBeforeItem.ValueOrDefault(b) + _estTimeForItem[b]);
        }

        public void Update()
        {
            _rows.Clear();
            double accTime;
            foreach (var k in SpaceCenterManagement.Instance.KSCs)
            {
                foreach (var l in k.LaunchComplexes)
                {
                    accTime = l.GetBlockingProjectTimeLeft();
                    double accumEffic = l.Efficiency;
                    foreach (var b in l.BuildList)
                    {
                        // FIXME handle multiple rates
                        _timeBeforeItem[b] = accTime;
                        accTime += b.GetTimeLeftEst(accTime, accumEffic, out accumEffic);
                        _allItems.Add(b);
                    }
                    _allItems.AddRange(l.Recon_Rollout);
                    _allItems.AddRange(l.VesselRepairs);
                }
                accTime = 0d;
                foreach (var c in k.Constructions)
                {
                    _timeBeforeItem[c] = accTime;
                    _allItems.Add(c);
                }
            }
            accTime = 0d;
            foreach (var t in SpaceCenterManagement.Instance.TechList)
            {
                _timeBeforeItem[t] = accTime;
                accTime += t.GetTimeLeftEst(accTime);
                _allItems.Add(t);
            }
            _allItems.AddRange(Crew.CrewHandler.Instance.TrainingCourses);

            if (SpaceCenterManagement.Instance.fundTarget.IsValid)
                _allItems.Add(SpaceCenterManagement.Instance.fundTarget);

            if (SpaceCenterManagement.Instance.staffTarget.IsValid)
                _allItems.Add(SpaceCenterManagement.Instance.staffTarget);

            // Astronauts on R&R aren't queued projects, but we surface them here so they slot in
            // by return-to-duty time. _timeBeforeItem is left at 0 because R&R runs on wall-clock,
            // independent of the build queue, so its finish time is purely GetTimeLeftEst.
            // The list is cached in CrewHandler and only rebuilt when nauts change R&R state.
            _allItems.AddRange(Crew.CrewHandler.Instance.RnRProjects);

            // Precalc times and then sort
            foreach (var b in _allItems)
                _estTimeForItem[b] = b.GetTimeLeftEst(_timeBeforeItem.ValueOrDefault(b));
            _allItems.Sort(CompareBuildItems);

            foreach (ISpaceCenterProject t in _allItems)
            {
                var row = new CombinedProjectRow
                {
                    Project = t,
                    IsComplete = t.IsComplete(),
                    TimeBefore = _timeBeforeItem.ValueOrDefault(t),
                    EstimatedTime = _estTimeForItem[t]
                };

                if (row.IsComplete)
                {
                    _rows.Add(row);
                    continue;
                }

                if (t is ResearchProject tech)
                    row.RateMult = ResearchQueue.GetYearBasedRateMult(tech, row.TimeBefore);

                if (t.GetBuildRate() > 0d)
                {
                    if (t is ResearchProject rp && rp.GetBlockingTech() != null)
                    {
                        row.TimeState = CombinedRowTimeState.WaitingForPrereq;
                    }
                    else
                    {
                        row.TimeState = CombinedRowTimeState.Running;
                        row.TimeLeft = t.GetTimeLeft();
                    }
                }
                else if (t is VesselProject b && !b.LC.IsOperational)
                    row.TimeState = CombinedRowTimeState.SiteReconstructing;
                else if (t is Crew.TrainingCourse tc && !tc.HasTemplate)
                    row.TimeState = CombinedRowTimeState.PartNotPurchased;
                else
                {
                    row.TimeState = CombinedRowTimeState.Estimated;
                    row.TimeLeft = row.EstimatedTime;
                }

                _rows.Add(row);
            }

            _allItems.Clear();
            _timeBeforeItem.Clear();
            _estTimeForItem.Clear();
        }
    }
}
