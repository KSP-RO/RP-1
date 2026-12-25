using ROUtils.DataTypes;
using ROUtils;

namespace RP0
{
    public abstract class ConstructionProject : ConfigNodePersistenceBase, ISpaceCenterProject, IConfigNode
    {
        [Persistent]
        public double progress = 0;
        [Persistent]
        public double BP = 0;
        [Persistent]
        public double cost = 0;
        [Persistent]
        public double spentCost = 0;
        [Persistent]
        public double spentRushCost = 0;
        [Persistent]
        public string name;
        [Persistent]
        public bool upgradeProcessed = false;
        [Persistent]
        public double workRate = 1d;

        private double _buildRate = -1d;

        public double RushMultiplier => workRate > 1d ? Database.SettingsSC.ConstructionRushCost.Evaluate(workRate) : 1d;

        public TransactionReasonsRP0 TransactionReason => FacilityType == SpaceCenterFacility.LaunchPad
            ? TransactionReasonsRP0.StructureConstructionLC
            : TransactionReasonsRP0.StructureConstruction;

        public double RemainingCost => -CurrencyUtils.Funds(TransactionReason, -(cost - spentCost) * RushMultiplier);

        /// <summary>The share of the cost spent so far, 0 to 1.</summary>
        public double SpentFraction => cost > 0d ? spentCost / cost : 0d;

        public virtual SpaceCenterFacility FacilityType
        {
            get { return SpaceCenterFacility.LaunchPad; }
            set { }
        }


        public double EstimatedTimeLeft => GetTimeLeft();

        private LCSpaceCenter _ksc = null;

        public LCSpaceCenter KSC
        {
            get
            {
                if (_ksc == null)
                {
                    _ksc = SpaceCenterManagement.Instance.KSCs.Find(ksc => ksc.Constructions.Contains(this));
                }
                return _ksc;
            }
        }

        public override string ToString() => name;

        public virtual string GetItemName() => name;
        public double GetFractionComplete() => progress / BP;

        public double GetTimeLeft()
        {
            double br = GetBuildRate();
            return br > 0 ? (BP - progress) / br : double.PositiveInfinity;
        }

        public double GetTimeLeftEst(double offset) => GetTimeLeft();
        public ProjectType GetProjectType() => ProjectType.KSC;
        public bool IsComplete() => progress >= BP;
        public virtual double IncrementProgress(double UTDiff)
        {
            double excessTime = 0d;
            if (!IsComplete())
            {
                double bR = GetBuildRate();
                excessTime = AddProgress(bR * UTDiff) / bR;
            }

            if (IsComplete() || !SCMSaveSettings.Instance.KSCUpgradeTimes)
            {
                ProcessComplete();
            }

            return excessTime;
        }

        protected abstract void ProcessComplete();

        public double GetConstructionCostOverTime(double time)
        {
            double left = GetTimeLeft();
            if (GetBuildRate() == 0d)
                return 0d;

            double val = -RemainingCost;
            if (left > time)
                val *= (time / left);

            return val;
        }

        public double GetBuildRate()
        {
            if (_buildRate < 0)
                UpdateBuildRate(KSC.Constructions.IndexOf(this));
            return _buildRate * workRate;
        }

        public double UpdateBuildRate(int index)
        {
            double rate = KCTUtilities.GetConstructionRate(index, KSC, FacilityType);
            if (rate < 0)
                rate = 0;

            _buildRate = rate;
            return _buildRate;
        }

        public virtual void Cancel()
        {
            if (KSPUtils.CurrentGameIsCareer())
            {
                // Nothing to reimburse - you don't get back what you've already paid.

                //if (SpentCost > 0d)
                //    Utilities.AddFunds(SpentCost, TransactionReasons.StructureConstruction);
            }

            ProcessCancel();
        }
        protected abstract void ProcessCancel();

        /// <summary>
        /// Cancels the construction if it is still under way at some site.
        /// </summary>
        public void CancelIfUnderWay()
        {
            if (SpaceCenterManagement.Instance.KSCs.Exists(ksc => ksc.Constructions.Contains(this)))
            {
                RP0Debug.Log($"Cancelling construction: {GetItemName()}");
                Cancel();
            }
        }

        /// <summary>
        /// Sets the work rate in steps of 5%. Above 100% the construction is rushed and costs more.
        /// </summary>
        /// <param name="rate">0 to 1.5</param>
        public void SetWorkRate(float rate)
        {
            workRate = UnityEngine.Mathf.RoundToInt(rate * 20f) * 0.05f;
        }

        public void SetBP(double cost, double oldCost)
        {
            BP = Formula.GetConstructionBP(cost, oldCost, FacilityType);
        }

        public static double CalculateBuildTime(double cost, double oldCost, SpaceCenterFacility facilityType, LCSpaceCenter KSC = null)
        {
            double bp = Formula.GetConstructionBP(cost, oldCost, facilityType);
            double rateTotal = KCTUtilities.GetConstructionRate(0, KSC, facilityType);

            return bp / rateTotal;
        }


        private double AddProgress(double amt)
        {
            if (amt == 0d)
                return 0d;
            double newProgress = progress + amt;
            double extraProgress = 0d;
            if (newProgress > BP)
            {
                extraProgress = newProgress - BP;
                newProgress = BP;
            }
            double costDelta = newProgress / BP * cost - spentCost;
            if (costDelta > 1d)
            {
                double rushCostDelta = costDelta * RushMultiplier;

                TransactionReasonsRP0 reason = TransactionReason;
                CurrencyModifierQueryRP0 q = CurrencyModifierQueryRP0.RunQuery(reason, -rushCostDelta, 0d, 0d);
                if (KSPUtils.CurrentGameIsCareer() && !q.CanAfford())
                {
                    // Rather than halting the whole step (which throws away up to a full day of
                    // affordable progress at high warp and makes the ETA lurch), advance only as far
                    // as the current funds allow and spend down to ~0. This keeps progress smooth and
                    // independent of the timewarp rate while still never letting the player go into debt.
                    double affordFraction = CurrencyUtils.GetAffordableFundsFraction(q);
                    double rushSpend = rushCostDelta * affordFraction;
                    if (rushSpend > 0d)
                    {
                        KCTUtilities.SpendFunds(rushSpend, reason);
                        spentCost += costDelta * affordFraction;
                        spentRushCost += rushSpend;
                    }
                    progress += (newProgress - progress) * affordFraction;

                    if (TimeWarp.CurrentRate > 1f && KCTWarpController.Instance is KCTWarpController)
                    {
                        ScreenMessages.PostScreenMessage("Timewarp was stopped because there's insufficient funds to continue the construction");
                        KCTWarpController.Instance.StopWarp();
                    }
                    return 0d;
                }

                KCTUtilities.SpendFunds(rushCostDelta, reason);
                spentCost += costDelta;
                spentRushCost += rushCostDelta;
            }
            progress = newProgress;
            return extraProgress;
        }
    }
}

/*
    KerbalConstructionTime (c) by Michael Marvin, Zachary Eck

    KerbalConstructionTime is licensed under a
    Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International License.

    You should have received a copy of the license along with this
    work. If not, see <http://creativecommons.org/licenses/by-nc-sa/4.0/>.
*/
