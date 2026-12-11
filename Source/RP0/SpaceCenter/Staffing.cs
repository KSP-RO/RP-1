using System;
using ROUtils;

namespace RP0
{
    /// <summary>
    /// Hiring, firing and assigning engineers and researchers. The player changes staff in steps, and MaxStep
    /// stands for as many as possible.
    /// </summary>
    public static class Staffing
    {
        public const int MaxStep = int.MaxValue;

        /// <summary>
        /// The steps the player can pick for hiring, firing and assigning, smallest first.
        /// </summary>
        public static readonly int[] Steps = { 1, 10, 100, MaxStep };

        /// <summary>
        /// Yearly salary and facility costs of all engineers, after currency modifiers.
        /// </summary>
        public static double EngineerSalaryPerYear => -CurrencyUtils.Funds(TransactionReasonsRP0.SalaryEngineers, -MaintenanceHandler.Instance.IntegrationSalaryPerDay * 365.25d);

        /// <summary>
        /// Yearly salary and facility costs of all researchers, after currency modifiers.
        /// </summary>
        public static double ResearcherSalaryPerYear => -CurrencyUtils.Funds(TransactionReasonsRP0.SalaryResearchers, -MaintenanceHandler.Instance.ResearchSalaryPerDay * 365.25d);

        /// <summary>
        /// Fires researchers, or unassigned engineers of the active space center.
        /// </summary>
        public static void Fire(bool isResearch, int amount)
        {
            if (isResearch)
            {
                KCTUtilities.ChangeResearchers(-amount);
                SpaceCenterManagement.Instance.UpdateTechTimes();
            }
            else
            {
                LCSpaceCenter ksc = SpaceCenterManagement.Instance.ActiveSC;
                KCTUtilities.ChangeEngineers(ksc, -amount);
                ksc.RecalculateBuildRates(false);
            }
        }

        /// <summary>
        /// Hires researchers, or engineers for the active space center. Applicants are taken first and cost nothing.
        /// </summary>
        public static void Hire(bool isResearch, int amount)
        {
            KCTUtilities.HireStaff(isResearch, amount);
        }

        /// <summary>
        /// How many engineers a step assigns to the LC. Limited by the free room at the LC and, in career games,
        /// by the unassigned engineers.
        /// </summary>
        public static int GetAssignAmount(LaunchComplex lc, int step)
        {
            int unassigned = KSPUtils.CurrentGameIsCareer() ? lc.KSC.UnassignedEngineers : int.MaxValue;
            int limit = Math.Min(unassigned, lc.MaxEngineers - lc.Engineers);
            return Math.Max(0, Math.Min(limit, step));
        }

        /// <summary>
        /// How many engineers a step takes off the LC.
        /// </summary>
        public static int GetUnassignAmount(LaunchComplex lc, int step)
        {
            return Math.Min(lc.Engineers, step);
        }

        /// <summary>
        /// Assigns engineers to the LC. Does nothing if the amount isn't above 0.
        /// </summary>
        public static void Assign(LaunchComplex lc, int amount)
        {
            if (amount > 0)
                KCTUtilities.ChangeEngineers(lc, amount);
        }

        /// <summary>
        /// Takes engineers off the LC. Does nothing if the amount isn't above 0.
        /// </summary>
        public static void Unassign(LaunchComplex lc, int amount)
        {
            if (amount > 0)
                KCTUtilities.ChangeEngineers(lc, -amount);
        }

        /// <summary>
        /// Assigns a step of engineers to the LC, as many as <see cref="GetAssignAmount"/> allows.
        /// </summary>
        public static void AssignStep(LaunchComplex lc, int step) => Assign(lc, GetAssignAmount(lc, step));

        /// <summary>
        /// Takes a step of engineers off the LC, as many as <see cref="GetUnassignAmount"/> allows.
        /// </summary>
        public static void UnassignStep(LaunchComplex lc, int step) => Unassign(lc, GetUnassignAmount(lc, step));

        /// <summary>
        /// Hires a step of staff, as <see cref="HireFireQuote"/> works it out. Does nothing if the funds don't cover it.
        /// </summary>
        public static bool HireStep(bool isResearch, int step)
        {
            HireFireQuote quote = HireFireQuote.Get(isResearch, step);
            if (!quote.CanHireStep)
                return false;
            Hire(isResearch, quote.HireAmount);
            return true;
        }

        /// <summary>
        /// Fires a step of staff, as <see cref="HireFireQuote"/> works it out. Does nothing if there aren't that many to fire.
        /// </summary>
        public static bool FireStep(bool isResearch, int step)
        {
            HireFireQuote quote = HireFireQuote.Get(isResearch, step);
            if (!quote.CanFireStep)
                return false;
            Fire(isResearch, quote.FireAmount);
            return true;
        }

        /// <summary>
        /// Assigns or takes off engineers so the LC gets as close to <paramref name="target"/> as the free room and
        /// the unassigned engineers allow.
        /// </summary>
        public static void SetAssigned(LaunchComplex lc, int target)
        {
            int delta = target - lc.Engineers;
            if (delta > 0)
                Assign(lc, GetAssignAmount(lc, delta));
            else if (delta < 0)
                Unassign(lc, GetUnassignAmount(lc, -delta));
        }

        /// <summary>
        /// LCs can be removed, reordered or taken offline for modification, so this falls back to the active LC
        /// when the index is no longer usable.
        /// </summary>
        public static int GetValidLCIndex(LCSpaceCenter ksc, int index)
        {
            if (index >= 0 && index < ksc.LaunchComplexes.Count && ksc.LaunchComplexes[index].IsOperational)
                return index;

            return ksc.LCIndex;
        }

        /// <summary>
        /// Staff can't be hired automatically while a fund target is set.
        /// </summary>
        public static bool CanAutoHire => !SpaceCenterManagement.Instance.fundTarget.IsValid;

        /// <summary>
        /// Engineers at the LC, or all researchers if the LC is null.
        /// </summary>
        public static int GetStaffCount(LaunchComplex lc) => lc == null ? SpaceCenterManagement.Instance.Researchers : lc.Engineers;

        /// <summary>
        /// The count to reach by automatic hiring must be above the current count.
        /// </summary>
        public static bool IsAutoHireTargetValid(int targetCount, LaunchComplex lc) => targetCount > GetStaffCount(lc);

        /// <summary>
        /// Whether automatic hiring up to the count can start for the LC, or for researchers if the LC is null.
        /// </summary>
        public static AutoHireCheck CheckAutoHire(int targetCount, LaunchComplex lc)
        {
            if (!CanAutoHire)
                return AutoHireCheck.FundTargetActive;
            if (!IsAutoHireTargetValid(targetCount, lc))
                return AutoHireCheck.NotAboveCurrent;
            return AutoHireCheck.OK;
        }

        /// <summary>
        /// Starts automatic hiring as <see cref="StartAutoHire"/> does, if <see cref="CheckAutoHire"/> allows it.
        /// </summary>
        public static AutoHireCheck TryStartAutoHire(int targetCount, double reserveFunds, LaunchComplex lc)
        {
            AutoHireCheck check = CheckAutoHire(targetCount, lc);
            if (check == AutoHireCheck.OK)
                StartAutoHire(targetCount, reserveFunds, lc);
            return check;
        }

        /// <summary>
        /// Hires staff over time until the count is reached, keeping the reserve funds. Engineers are hired for
        /// the LC and stop at its maximum; researchers are hired if the LC is null.
        /// </summary>
        public static void StartAutoHire(int targetCount, double reserveFunds, LaunchComplex lc)
        {
            int startCount = GetStaffCount(lc);
            int endCount;
            if (lc == null)
            {
                endCount = Math.Max(targetCount, startCount);
            }
            else
            {
                endCount = Math.Min(targetCount, lc.MaxEngineers);
                endCount = Math.Max(endCount, startCount);
            }

            var target = new HireStaffProject(startCount, endCount, reserveFunds, lc);
            SpaceCenterManagement.Instance.staffTarget = target;
        }
    }

    public enum AutoHireCheck { OK, FundTargetActive, NotAboveCurrent }

    /// <summary>
    /// What a step of hiring or firing does and costs.
    /// </summary>
    public struct HireFireQuote
    {
        /// <summary>
        /// Staff that can be fired: all researchers, or the unassigned engineers of the active space center.
        /// </summary>
        public int Fireable;

        /// <summary>
        /// How many the step fires. Can be more than can be fired.
        /// </summary>
        public int FireAmount;
        public bool CanFire;

        /// <summary>
        /// How many the step hires, even if that can't be afforded.
        /// </summary>
        public int HireAmount;

        /// <summary>
        /// Cost of the hire after currency modifiers. Applicants cost nothing.
        /// </summary>
        public double HireCost;
        public bool CanAffordHire;

        /// <summary>
        /// The change firing makes to the staff count, for previews.
        /// </summary>
        public int FireDelta => Math.Min(FireAmount, Fireable);

        /// <summary>
        /// The step hires someone and the funds cover it.
        /// </summary>
        public bool CanHireStep => CanAffordHire && HireAmount > 0;

        /// <summary>
        /// The step fires someone and there are that many to fire.
        /// </summary>
        public bool CanFireStep => CanFire && FireAmount > 0;

        public static HireFireQuote Get(bool isResearch, int step)
        {
            var quote = new HireFireQuote();
            quote.Fireable = isResearch ? SpaceCenterManagement.Instance.Researchers : SpaceCenterManagement.Instance.ActiveSC.UnassignedEngineers;
            quote.FireAmount = step == Staffing.MaxStep ? quote.Fireable : step;
            quote.CanFire = quote.FireAmount <= quote.Fireable;

            double modifiedHireCost = -CurrencyUtils.Funds(isResearch ? TransactionReasonsRP0.HiringResearchers : TransactionReasonsRP0.HiringEngineers, -Database.SettingsSC.HireCost);
            int workers = step;
            // As many as the applicants and funds allow, at least one
            if (workers == Staffing.MaxStep)
                workers = Math.Max(1, SpaceCenterManagement.Instance.Applicants + (int)(Funding.Instance.Funds / modifiedHireCost));

            if (isResearch)
            {
                workers = Math.Max(0, workers);
            }

            int workersToHire = Math.Max(0, workers - SpaceCenterManagement.Instance.Applicants);
            quote.HireCost = modifiedHireCost * workersToHire;
            quote.HireAmount = workers;
            quote.CanAffordHire = Funding.Instance.Funds >= quote.HireCost;
            return quote;
        }
    }

    public enum StaffedWorkKind { None, Vessel, LCProject }

    /// <summary>
    /// An LC's integration rate and the time left on its current work, as they would be with some engineers more
    /// or fewer.
    /// </summary>
    public class IntegrationRatePreview
    {
        public double Efficiency { get; private set; }

        /// <summary>
        /// Rate before efficiency, in BP per second.
        /// </summary>
        public double BaseRate { get; private set; }

        /// <summary>
        /// Rate with efficiency, in BP per second.
        /// </summary>
        public double Rate { get; private set; }

        /// <summary>
        /// Rate multiplier from strategies and leaders for the current vessel. 1 without a vessel.
        /// </summary>
        public double LeaderMultiplier { get; private set; }

        public bool HasLeaderEffect => WorkKind == StaffedWorkKind.Vessel && Math.Abs(LeaderMultiplier - 1) > 0.001;

        /// <summary>
        /// Rate with efficiency and the leader multiplier, in BP per second.
        /// </summary>
        public double RateWithLeaders => Rate * LeaderMultiplier;

        public StaffedWorkKind WorkKind { get; private set; }

        /// <summary>
        /// The vessel being integrated, with StaffedWorkKind.Vessel.
        /// </summary>
        public VesselProject Vessel { get; private set; }

        /// <summary>
        /// The LC project that completes first, with StaffedWorkKind.LCProject.
        /// </summary>
        public LCOpsProject Project { get; private set; }

        /// <summary>
        /// Most engineers that can work on the vessel or project, when that differs from the LC's maximum.
        /// </summary>
        public int EngineerCap { get; private set; }
        public bool HasEngineerCap { get; private set; }

        public double TimeLeft { get; private set; }

        public void Update(LaunchComplex lc, int engineerDelta)
        {
            Efficiency = lc.Efficiency;
            double stratMult = lc.StrategyRateMultiplier;
            ProjectType type = lc.LCType == LaunchComplexType.Pad ? ProjectType.VAB : ProjectType.SPH;

            bool hasVessel = lc.CanIntegrate && lc.BuildList.Count > 0;
            VesselProject b = hasVessel ? lc.BuildList[0] : null;
            BaseRate = KCTUtilities.GetBuildRate(0, type, lc, hasVessel ? b.humanRated : lc.IsHumanRated, engineerDelta);
            Rate = BaseRate * Efficiency;
            LeaderMultiplier = b == null ? 1 : (stratMult * b.LeaderEffect);

            Vessel = b;
            Project = null;
            EngineerCap = 0;
            HasEngineerCap = false;
            TimeLeft = 0d;
            if (hasVessel)
            {
                WorkKind = StaffedWorkKind.Vessel;
                EngineerCap = lc.MaxEngineersFor(b);
                HasEngineerCap = EngineerCap != lc.MaxEngineers;

                double buildRate = KCTUtilities.GetBuildRate(0, b.Type, lc, b.humanRated, engineerDelta) * LeaderMultiplier;
                double bpLeft = b.buildPoints - b.progress;
                TimeLeft = b.CalculateTimeLeftForBuildRate(bpLeft, buildRate, Efficiency, out _);
                return;
            }

            LCOpsProject lcp = LCOpsProject.GetFirstCompleting(lc);
            if (lcp == null)
            {
                WorkKind = StaffedWorkKind.None;
                return;
            }

            WorkKind = StaffedWorkKind.LCProject;
            Project = lcp;
            EngineerCap = lcp.IsCapped ? lc.MaxEngineersFor(lcp.mass, lcp.vesselBP, lcp.isHumanRated) : int.MaxValue;
            HasEngineerCap = EngineerCap < int.MaxValue && EngineerCap != lc.MaxEngineers;

            double projectRate = lcp.GetBuildRate(engineerDelta);
            double projectBPLeft = (lcp.IsReversed ? 0 : lcp.BP) - lcp.progress;
            TimeLeft = projectBPLeft / projectRate;
        }
    }

    /// <summary>
    /// The research rate and the time left on the current research, as they would be with some researchers more
    /// or fewer.
    /// </summary>
    public class ResearchRatePreview
    {
        public double Efficiency { get; private set; }

        /// <summary>
        /// Science per day before efficiency. A day is a Kerbin day when the game uses Kerbin time.
        /// </summary>
        public double SciencePerDay { get; private set; }

        /// <summary>
        /// Science per day with efficiency.
        /// </summary>
        public double SciencePerDayWithEfficiency { get; private set; }

        /// <summary>
        /// The node being researched, null if none.
        /// </summary>
        public ResearchProject CurrentResearch { get; private set; }

        public double TimeLeft { get; private set; }

        /// <summary>
        /// Rates of 0.1 a day or less read better per year.
        /// </summary>
        public bool IsLowRate => SciencePerDay <= 0.1 || SciencePerDayWithEfficiency <= 0.1;

        /// <summary>
        /// Days in a year of the game's calendar.
        /// </summary>
        public static int DaysPerYear => KSPUtil.dateTimeFormatter.Year / KSPUtil.dateTimeFormatter.Day;

        public void Update(int researcherDelta)
        {
            Efficiency = Database.SettingsSC.ResearcherEfficiency;
            double days = GameSettings.KERBIN_TIME ? 4 : 1;

            double nodeRate = Formula.GetResearchRate(0, 0, researcherDelta);
            double sci = 86400 * nodeRate;
            SciencePerDay = sci / days;
            SciencePerDayWithEfficiency = SciencePerDay * Efficiency;

            CurrentResearch = null;
            TimeLeft = 0d;
            if (SpaceCenterManagement.Instance.TechList.Count > 0)
            {
                ResearchProject t = SpaceCenterManagement.Instance.TechList[0];
                CurrentResearch = t;
                double techRate = Formula.GetResearchRate(t.scienceCost, 0, researcherDelta) * Efficiency * t.YearBasedRateMult;
                TimeLeft = (t.scienceCost - t.progress) / techRate;
            }
        }
    }
}
