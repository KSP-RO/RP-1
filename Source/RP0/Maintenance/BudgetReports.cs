using System;
using System.Collections.Generic;
using RP0.Programs;

namespace RP0
{
    // The figures the Budget window shows, computed over one period.
    // Costs are negative and income positive, all after currency modifiers.

    public class BudgetSummary
    {
        public double Facilities { get; private set; }
        public double IntegrationTeams { get; private set; }
        public double ResearchTeams { get; private set; }
        public double Astronauts { get; private set; }

        /// <summary>
        /// Average subsidy over the period. It only offsets the costs above, so it is no fund gain by itself.
        /// </summary>
        public double AverageSubsidy { get; private set; }

        /// <summary>
        /// The costs above after the subsidy. Never positive.
        /// </summary>
        public double NetAfterSubsidy { get; private set; }

        public double RolloutPrep { get; private set; }
        public double Constructions { get; private set; }
        public double ProgramFunding { get; private set; }
        public double Balance { get; private set; }
        public double UnlockCredit { get; private set; }

        public void Update(double days)
        {
            MaintenanceHandler mh = MaintenanceHandler.Instance;
            SpaceCenterManagement scm = SpaceCenterManagement.Instance;
            double time = days * 86400d;

            Facilities = CurrencyUtils.Funds(TransactionReasonsRP0.StructureRepair, -mh.FacilityUpkeepPerDay * days)
                + CurrencyUtils.Funds(TransactionReasonsRP0.StructureRepairLC, -mh.LCsCostPerDay * days);
            IntegrationTeams = CurrencyUtils.Funds(TransactionReasonsRP0.SalaryEngineers, -mh.IntegrationSalaryPerDay * days);
            ResearchTeams = CurrencyUtils.Funds(TransactionReasonsRP0.SalaryResearchers, -mh.ResearchSalaryPerDay * days);
            Astronauts = CurrencyUtils.Funds(TransactionReasonsRP0.SalaryCrew, -mh.NautBaseUpkeepPerDay * days)
                + CurrencyUtils.Funds(TransactionReasonsRP0.SalaryCrew, -mh.NautInFlightUpkeepPerDay * days)
                + CurrencyUtils.Funds(TransactionReasonsRP0.CrewTraining, -mh.TrainingUpkeepPerDay * days);

            AverageSubsidy = CurrencyUtils.Funds(TransactionReasonsRP0.Subsidy, MaintenanceHandler.GetAverageSubsidyForPeriod(time)) * (days / 365.25d);
            NetAfterSubsidy = Math.Min(0d, Facilities + IntegrationTeams + ResearchTeams + Astronauts + AverageSubsidy);

            RolloutPrep = scm.GetReconRolloutCostOverTime(time);
            Constructions = scm.GetConstructionCostOverTime(time);
            ProgramFunding = ProgramHandler.Instance.GetDisplayProgramFunding(time);
            Balance = ProgramFunding + NetAfterSubsidy + Constructions + RolloutPrep;

            UnlockCredit = CurrencyUtils.Rate(TransactionReasonsRP0.RateUnlockCreditIncrease) * UnlockCreditHandler.Instance.TotalCreditForTime(time);
        }
    }

    public enum LCUpkeepStatus { Operational, Constructing, Modifying }

    public struct LCUpkeepRow
    {
        public LaunchComplex LC;
        public LCUpkeepStatus Status;
        public double Cost;
    }

    public class SiteUpkeep
    {
        public LCSpaceCenter KSC;
        public readonly List<LCUpkeepRow> LaunchComplexes = new List<LCUpkeepRow>();
        public double Total;
    }

    public struct FacilityUpkeepRow
    {
        public SpaceCenterFacility Facility;
        public double Cost;
    }

    /// <summary>
    /// Upkeep of the launch complexes of each site, and of the other buildings that have upkeep.
    /// </summary>
    public class FacilityUpkeepReport
    {
        private readonly List<SiteUpkeep> _sites = new List<SiteUpkeep>();
        private readonly List<SiteUpkeep> _sitePool = new List<SiteUpkeep>();
        private readonly List<FacilityUpkeepRow> _facilities = new List<FacilityUpkeepRow>();

        public IReadOnlyList<SiteUpkeep> Sites => _sites;
        public IReadOnlyList<FacilityUpkeepRow> Facilities => _facilities;
        public double GrandTotal { get; private set; }

        public void Update(double days)
        {
            MaintenanceHandler mh = MaintenanceHandler.Instance;
            _sites.Clear();
            _facilities.Clear();
            GrandTotal = 0d;

            foreach (LCSpaceCenter ksc in SpaceCenterManagement.Instance.KSCs)
            {
                SiteUpkeep site = NextSite();
                site.KSC = ksc;
                foreach (LaunchComplex lc in ksc.LaunchComplexes)
                {
                    double cost = mh.LCUpkeep(lc) * days;
                    if (!lc.IsOperational && cost == 0d)
                        continue;

                    cost = CurrencyUtils.Funds(TransactionReasonsRP0.StructureRepairLC, -cost);
                    site.LaunchComplexes.Add(new LCUpkeepRow { LC = lc, Status = GetStatus(ksc, lc), Cost = cost });
                    site.Total += cost;
                }
                GrandTotal += site.Total;
            }

            foreach (SpaceCenterFacility facility in mh.FacilitiesForMaintenance)
            {
                if (!mh.FacilityMaintenanceCosts.TryGetValue(facility, out double cost))
                    continue;

                cost = CurrencyUtils.Funds(TransactionReasonsRP0.StructureRepair, -cost * days);
                _facilities.Add(new FacilityUpkeepRow { Facility = facility, Cost = cost });
                GrandTotal += cost;
            }
        }

        private SiteUpkeep NextSite()
        {
            if (_sitePool.Count == _sites.Count)
                _sitePool.Add(new SiteUpkeep());

            SiteUpkeep site = _sitePool[_sites.Count];
            site.LaunchComplexes.Clear();
            site.Total = 0d;
            _sites.Add(site);
            return site;
        }

        private static LCUpkeepStatus GetStatus(LCSpaceCenter ksc, LaunchComplex lc)
        {
            if (!lc.IsOperational)
            {
                foreach (LCConstructionProject lcc in ksc.LCConstructions)
                {
                    if (lcc.lcID == lc.ID)
                        return lcc.isModify ? LCUpkeepStatus.Modifying : LCUpkeepStatus.Constructing;
                }
            }

            return LCUpkeepStatus.Operational;
        }
    }

    public struct SiteSalaryRow
    {
        public string KSCName;
        public double Cost;
    }

    /// <summary>
    /// Integration engineer salaries of each site that has engineers.
    /// </summary>
    public class IntegrationSalaryReport
    {
        private readonly List<SiteSalaryRow> _sites = new List<SiteSalaryRow>();

        public IReadOnlyList<SiteSalaryRow> Sites => _sites;
        public double Total { get; private set; }

        public void Update(double days)
        {
            _sites.Clear();
            Total = 0d;

            foreach (KeyValuePair<string, double> kvp in MaintenanceHandler.Instance.IntegrationSalaries)
            {
                double engineers = kvp.Value;
                if (engineers == 0d)
                    continue;

                double cost = CurrencyUtils.Funds(TransactionReasonsRP0.SalaryEngineers, -MaintenanceHandler.GetIntegrationSalaryPerDay(engineers) * days);
                _sites.Add(new SiteSalaryRow { KSCName = kvp.Key, Cost = cost });
                Total += cost;
            }
        }
    }

    public struct ConstructionCostRow
    {
        public ConstructionProject Project;
        public double Cost;
    }

    public class SiteConstructionCost
    {
        public LCSpaceCenter KSC;

        /// <summary>
        /// One row per item of KSC.Constructions, in the same order.
        /// </summary>
        public readonly List<ConstructionCostRow> Constructions = new List<ConstructionCostRow>();
        public double Total;
    }

    /// <summary>
    /// Construction costs of each site that has constructions under way.
    /// </summary>
    public class ConstructionCostReport
    {
        private readonly List<SiteConstructionCost> _sites = new List<SiteConstructionCost>();
        private readonly List<SiteConstructionCost> _sitePool = new List<SiteConstructionCost>();

        public IReadOnlyList<SiteConstructionCost> Sites => _sites;
        public double Total { get; private set; }

        public void Update(double days)
        {
            SpaceCenterManagement scm = SpaceCenterManagement.Instance;
            double time = days * 86400d;
            _sites.Clear();
            Total = 0d;

            foreach (LCSpaceCenter ksc in scm.KSCs)
            {
                if (ksc.Constructions.Count == 0)
                    continue;

                SiteConstructionCost site = NextSite();
                site.KSC = ksc;
                site.Total = scm.GetConstructionCostOverTime(time, ksc);
                Total += site.Total;

                foreach (ConstructionProject c in ksc.Constructions)
                    site.Constructions.Add(new ConstructionCostRow { Project = c, Cost = c.GetConstructionCostOverTime(time) });
            }
        }

        private SiteConstructionCost NextSite()
        {
            if (_sitePool.Count == _sites.Count)
                _sitePool.Add(new SiteConstructionCost());

            SiteConstructionCost site = _sitePool[_sites.Count];
            site.Constructions.Clear();
            site.Total = 0d;
            _sites.Add(site);
            return site;
        }
    }

    public struct ProgramFundingRow
    {
        public Program Program;
        public double Funding;
    }

    /// <summary>
    /// Funding paid out by each active program.
    /// </summary>
    public class ProgramFundingReport
    {
        private readonly List<ProgramFundingRow> _programs = new List<ProgramFundingRow>();

        public IReadOnlyList<ProgramFundingRow> Programs => _programs;
        public double Total { get; private set; }

        public void Update(double days)
        {
            double time = days * 86400d;
            _programs.Clear();
            Total = 0d;

            foreach (Program p in ProgramHandler.Instance.ActivePrograms)
            {
                double funding = CurrencyUtils.Funds(TransactionReasonsRP0.ProgramFunding, p.GetFundsOverTime(time));
                _programs.Add(new ProgramFundingRow { Program = p, Funding = funding });
                Total += funding;
            }
        }
    }

    public struct AstronautUpkeepRow
    {
        public ProtoCrewMember Kerbal;
        public double RetireTime;
        public double Upkeep;
    }

    /// <summary>
    /// Upkeep of each astronaut with a retirement time, and the upkeep of the whole corps by kind.
    /// </summary>
    public class AstronautUpkeepReport
    {
        private readonly List<AstronautUpkeepRow> _astronauts = new List<AstronautUpkeepRow>();

        public IReadOnlyList<AstronautUpkeepRow> Astronauts => _astronauts;
        public int CorpsSize { get; private set; }
        public double BaseUpkeep { get; private set; }
        public double OperationalUpkeep { get; private set; }
        public double TrainingUpkeep { get; private set; }
        public double Total { get; private set; }

        public void Update(double days)
        {
            MaintenanceHandler mh = MaintenanceHandler.Instance;
            KerbalRoster roster = HighLogic.CurrentGame.CrewRoster;
            _astronauts.Clear();

            CorpsSize = roster.GetActiveCrewCount();
            for (int i = 0; i < roster.Count; ++i)
            {
                ProtoCrewMember k = roster[i];
                if (k.rosterStatus == ProtoCrewMember.RosterStatus.Dead || k.rosterStatus == ProtoCrewMember.RosterStatus.Missing ||
                    k.type != ProtoCrewMember.KerbalType.Crew)
                    continue;

                double retireTime = Crew.CrewHandler.Instance.GetRetireTime(k.name);
                if (retireTime == 0d)
                    continue;

                mh.GetNautCost(k, out double baseCost, out double flightCost);
                double upkeep = CurrencyUtils.Funds(TransactionReasonsRP0.SalaryCrew, -(baseCost + flightCost) * days);
                _astronauts.Add(new AstronautUpkeepRow { Kerbal = k, RetireTime = retireTime, Upkeep = upkeep });
            }

            BaseUpkeep = CurrencyUtils.Funds(TransactionReasonsRP0.SalaryCrew, -mh.NautBaseUpkeepPerDay * days);
            OperationalUpkeep = CurrencyUtils.Funds(TransactionReasonsRP0.SalaryCrew, -mh.NautInFlightUpkeepPerDay * days);
            TrainingUpkeep = CurrencyUtils.Funds(TransactionReasonsRP0.CrewTraining, -mh.TrainingUpkeepPerDay * days);
            Total = BaseUpkeep + OperationalUpkeep + TrainingUpkeep;
        }
    }
}
