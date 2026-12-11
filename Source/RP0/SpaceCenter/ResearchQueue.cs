using System.Collections.Generic;
using ROUtils;
using ROUtils.DataTypes;
using UnityEngine;

namespace RP0
{
    /// <summary>
    /// How a tech's year-based research rate compares to the time it is researched in.
    /// </summary>
    public enum ResearchRateBand { Speculative, BleedingEdge, StateOfTheArt, CatchingUp }

    /// <summary>
    /// Changes to the research queue. A tech can't move above a tech it depends on.
    /// </summary>
    public static class ResearchQueue
    {
        private static PersistentObservableList<ResearchProject> TechList => SpaceCenterManagement.Instance.TechList;

        /// <summary>
        /// Cancels the research of a tech and of the techs that depend on it, and refunds their science.
        /// </summary>
        public static void Cancel(ResearchProject project)
        {
            int index = TechList.FindIndex(t => t.techID == project.techID);
            if (index >= 0)
                Cancel(index);
        }

        /// <summary>
        /// Cancels the research of the tech at the index and of the techs that depend on it, and refunds their science.
        /// </summary>
        /// <param name="initialCancel">False for the dependent techs, which the first call cancels</param>
        public static void Cancel(int index, bool initialCancel = true)
        {
            if (initialCancel)
            {
                SpaceCenterManagement.TechListIgnoreUpdates = true;
                KCTUtilities.RemoveResearchedPartsFromExperimental();
            }

            if (SpaceCenterManagement.Instance.TechList.Count > index)
            {
                ResearchProject node = SpaceCenterManagement.Instance.TechList[index];
                RP0Debug.Log($"Cancelling tech: {node.techName}");

                // cancel children
                for (int i = 0; i < SpaceCenterManagement.Instance.TechList.Count; i++)
                {
                    List<string> parentList = Database.TechNameToParents[SpaceCenterManagement.Instance.TechList[i].techID];
                    if (parentList.Contains(node.techID))
                    {
                        Cancel(i, false);
                        // recheck list in case multiple levels of children were deleted.
                        i = -1;
                        index = SpaceCenterManagement.Instance.TechList.FindIndex(t => t.techID == node.techID);
                    }
                }

                if (KSPUtils.CurrentGameHasScience())
                {
                    bool valBef = SpaceCenterManagement.IsRefundingScience;
                    SpaceCenterManagement.IsRefundingScience = true;
                    try
                    {
                        ResearchAndDevelopment.Instance.AddScience(node.scienceCost, TransactionReasons.RnDTechResearch);
                    }
                    finally
                    {
                        SpaceCenterManagement.IsRefundingScience = valBef;
                    }
                }
                SpaceCenterManagement.Instance.TechList.RemoveAt(index);
                Crew.CrewHandler.Instance?.OnTechCanceled(node.techID);

                if (initialCancel) // do this only once
                {
                    // Research rate depends on the queue position, so refresh it for the techs that moved up.
                    SpaceCenterManagement.Instance.UpdateTechTimes();
                    SpaceCenterManagement.Instance.TechListUpdated();
                    SpaceCenterManagement.TechListIgnoreUpdates = false;
                    KCTUtilities.AddResearchedPartsToExperimental();
                }
            }
        }

        /// <summary>
        /// Can move up if the tech above is not a parent.
        /// </summary>
        public static bool CanMoveUp(int index)
        {
            List<string> parentList = Database.TechNameToParents[TechList[index].techID];
            return index > 0 && (parentList == null || !parentList.Contains(TechList[index - 1].techID));
        }

        /// <summary>
        /// Can move down if the tech below is not a child.
        /// </summary>
        public static bool CanMoveDown(int index)
        {
            List<string> nextParentList = index < TechList.Count - 1 ? Database.TechNameToParents[TechList[index + 1].techID] : null;
            return nextParentList == null || !nextParentList.Contains(TechList[index].techID);
        }

        /// <summary>
        /// Moves the tech up by one place, or as far as its parents allow. False when it isn't queued any more.
        /// </summary>
        public static bool MoveUp(string techID, bool asFarAsPossible)
        {
            int index = TechList.FindIndex(t => t.techID == techID);
            return index >= 0 && MoveUp(index, asFarAsPossible);
        }

        /// <summary>
        /// Moves the tech down by one place, or as far as its children allow. False when it isn't queued any more.
        /// </summary>
        public static bool MoveDown(string techID, bool asFarAsPossible)
        {
            int index = TechList.FindIndex(t => t.techID == techID);
            return index >= 0 && MoveDown(index, asFarAsPossible);
        }

        /// <summary>
        /// Moves the tech up by one place, or as far as its parents allow.
        /// </summary>
        public static bool MoveUp(int index, bool asFarAsPossible)
        {
            if (!CanMoveUp(index))
                return false;

            var techList = TechList;
            ResearchProject t = techList[index];
            List<string> parentList = Database.TechNameToParents[t.techID];
            techList.RemoveAt(index);
            if (asFarAsPossible)
            {
                // Find furthest postion tech can be moved to.
                int newLocation = index - 1;
                while (newLocation >= 0)
                {
                    if (parentList != null && parentList.Contains(techList[newLocation].techID))
                        break;
                    --newLocation;
                }
                ++newLocation;

                techList.Insert(newLocation, t);
            }
            else
            {
                techList.Insert(index - 1, t);
            }

            SpaceCenterManagement.Instance.UpdateTechTimes();
            return true;
        }

        /// <summary>
        /// Moves the tech down by one place, or as far as its children allow.
        /// </summary>
        public static bool MoveDown(int index, bool asFarAsPossible)
        {
            if (index >= TechList.Count - 1 || !CanMoveDown(index))
                return false;

            var techList = TechList;
            ResearchProject t = techList[index];
            techList.RemoveAt(index);
            if (asFarAsPossible)
            {
                // Find furthest postion tech can be moved to.
                int newLocation = index + 1;
                while (newLocation < techList.Count)
                {
                    List<string> nextParentList = Database.TechNameToParents[techList[newLocation].techID];
                    if (nextParentList != null && nextParentList.Contains(t.techID))
                        break;
                    ++newLocation;
                }

                techList.Insert(newLocation, t);
            }
            else
            {
                techList.Insert(index + 1, t);
            }

            SpaceCenterManagement.Instance.UpdateTechTimes();
            return true;
        }

        /// <summary>
        /// Moves the tech towards place <paramref name="to"/> of the queue, counted after it is taken out. It stops below its
        /// nearest parent or above its nearest child on the way. False when it isn't queued or can't move that way.
        /// </summary>
        public static bool MoveTo(string techID, int to)
        {
            var techList = TechList;
            int from = techList.FindIndex(t => t.techID == techID);
            if (from < 0 || to < 0 || to >= techList.Count || to == from)
                return false;

            ResearchProject t = techList[from];
            int target = from;
            if (to < from)
            {
                List<string> parentList = Database.TechNameToParents[t.techID];
                while (target > to && (parentList == null || !parentList.Contains(techList[target - 1].techID)))
                    --target;
            }
            else
            {
                while (target < to)
                {
                    List<string> nextParentList = Database.TechNameToParents[techList[target + 1].techID];
                    if (nextParentList != null && nextParentList.Contains(t.techID))
                        break;
                    ++target;
                }
            }
            if (target == from)
                return false;

            techList.RemoveAt(from);
            techList.Insert(target, t);
            SpaceCenterManagement.Instance.UpdateTechTimes();
            return true;
        }

        /// <summary>
        /// Sets the work rate of all queued techs, in steps of 5%.
        /// </summary>
        /// <param name="rate">0 to 1</param>
        public static void SetWorkRate(float rate)
        {
            var techList = TechList;
            if (techList.Count == 0)
                return;

            double newWorkRateQuantized = Mathf.RoundToInt(rate * 20f) * 0.05d;
            if (newWorkRateQuantized != techList[0].workRate)
            {
                foreach (var tech in techList)
                    tech.workRate = newWorkRateQuantized;
                MaintenanceHandler.Instance?.ScheduleMaintenanceUpdate();
            }
        }

        /// <summary>
        /// The year-based research rate multiplier of a tech whose research starts the given time from now.
        /// </summary>
        public static double GetYearBasedRateMult(ResearchProject t, double offset)
        {
            return offset == 0 ? t.YearBasedRateMult : t.CalculateYearBasedRateMult(offset);
        }

        public static ResearchRateBand GetRateBand(double mult)
        {
            if (mult < 0.5)
                return ResearchRateBand.Speculative;
            if (mult < 0.85)
                return ResearchRateBand.BleedingEdge;
            if (mult > 1.15)
                return ResearchRateBand.CatchingUp;
            return ResearchRateBand.StateOfTheArt;
        }
    }

    public enum ResearchRowState
    {
        Researching,

        /// <summary>
        /// Has research rate, but a parent tech above it in the queue isn't done yet.
        /// </summary>
        WaitingForPrereq,

        /// <summary>
        /// No research rate yet. The time left is an estimate that starts after the techs above it.
        /// </summary>
        Queued
    }

    public struct ResearchQueueRow
    {
        public ResearchProject Tech;
        public ResearchRowState State;

        /// <summary>
        /// The move buttons only show for techs whose research rate differs from the first (up) or last (down) tech's.
        /// </summary>
        public bool ShowMoveUp;
        public bool CanMoveUp;
        public bool ShowMoveDown;
        public bool CanMoveDown;

        /// <summary>A move up is shown and allowed.</summary>
        public bool MoveUpAvailable => ShowMoveUp && CanMoveUp;

        /// <summary>A move down is shown and allowed.</summary>
        public bool MoveDownAvailable => ShowMoveDown && CanMoveDown;

        /// <summary>
        /// Time left for a tech being researched, the estimate for a queued one. Not set while waiting for a prerequisite.
        /// </summary>
        public double TimeLeft;

        /// <summary>
        /// For a queued tech, the research time of the techs before it.
        /// </summary>
        public double TimeBefore;

        public double RateMult;
        public ResearchRateBand RateBand => ResearchQueue.GetRateBand(RateMult);
    }

    /// <summary>
    /// The research queue with the time left for each tech.
    /// </summary>
    public class ResearchQueueReport
    {
        private readonly List<ResearchQueueRow> _rows = new List<ResearchQueueRow>();

        public IReadOnlyList<ResearchQueueRow> Rows => _rows;

        public void Update()
        {
            _rows.Clear();
            PersistentObservableList<ResearchProject> techList = SpaceCenterManagement.Instance.TechList;
            double accumulatedTimeBefore = 0d;
            for (int i = 0; i < techList.Count; i++)
            {
                ResearchProject t = techList[i];
                var row = new ResearchQueueRow
                {
                    Tech = t,
                    CanMoveUp = ResearchQueue.CanMoveUp(i),
                    CanMoveDown = ResearchQueue.CanMoveDown(i),
                    ShowMoveUp = i > 0 && t.BuildRate != techList[0].BuildRate,
                    ShowMoveDown = t.BuildRate != techList[techList.Count - 1].BuildRate && i < techList.Count - 1
                };

                string blockingPrereq = t.GetBlockingTech();
                if (t.BuildRate > 0)
                {
                    row.RateMult = ResearchQueue.GetYearBasedRateMult(t, 0);
                    if (blockingPrereq == null)
                    {
                        row.State = ResearchRowState.Researching;
                        row.TimeLeft = t.TimeLeft;
                        accumulatedTimeBefore += row.TimeLeft;
                    }
                    else
                    {
                        row.State = ResearchRowState.WaitingForPrereq;
                    }
                }
                else
                {
                    row.State = ResearchRowState.Queued;
                    row.RateMult = ResearchQueue.GetYearBasedRateMult(t, accumulatedTimeBefore);
                    row.TimeBefore = accumulatedTimeBefore;
                    row.TimeLeft = t.GetTimeLeftEst(accumulatedTimeBefore);
                    accumulatedTimeBefore += row.TimeLeft;
                }

                _rows.Add(row);
            }
        }
    }
}
