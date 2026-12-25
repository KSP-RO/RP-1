using System;
using System.Collections.Generic;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using TMPro;
using UnityEngine;

namespace RP0.Views
{
    /// <summary>
    /// The contents of the Budget window: the summary and its five detail views, as pages.
    /// </summary>
    public class BudgetPanel : RP1Panel
    {
        private const float RefreshInterval = 0.5f;
        private const string CostTemplate = "(000,000,000.0)";

        private enum Page { Summary, Facilities, Integration, Construction, Programs, Astronauts }

        private static readonly string[] _pageTitles = { "Summary", "Facilities", "Integration", "Construction", "Programs", "Astronauts" };
        private static readonly string[] _periodTitles = { "Day", "Month", "Year" };

        private enum Row
        {
            Facilities, IntegrationTeams, ResearchTeams, Astronauts, AverageSubsidy, NetAfterSubsidy,
            RolloutPrep, Constructions, ProgramFunding, Balance, UnlockCredit,
            AstronautBase, AstronautOperational, AstronautTraining, AstronautTotal, CorpsSize,
            Count
        }

        /// <summary>One line of a table, as shown.</summary>
        private class Line
        {
            public string[] Cells;
            /// <summary>A heading or a total, drawn bold.</summary>
            public bool Emphasis;
            public ConstructionProject Project;
            public int ProjectIndex;
        }

        private readonly BudgetSummary _summary = new BudgetSummary();
        private readonly FacilityUpkeepReport _facilities = new FacilityUpkeepReport();
        private readonly IntegrationSalaryReport _integration = new IntegrationSalaryReport();
        private readonly ConstructionCostReport _construction = new ConstructionCostReport();
        private readonly ProgramFundingReport _programs = new ProgramFundingReport();
        private readonly AstronautUpkeepReport _astronauts = new AstronautUpkeepReport();

        private readonly string[] _values = new string[(int)Row.Count];
        private readonly List<Line> _facilityLines = new List<Line>();
        private readonly List<Line> _integrationLines = new List<Line>();
        private readonly List<Line> _constructionLines = new List<Line>();
        private readonly List<Line> _programLines = new List<Line>();
        private readonly List<Line> _astronautLines = new List<Line>();
        private readonly HashSet<string> _failedReports = new HashSet<string>();

        private int _page;
        private float _nextRefresh;
        private long _version;
        private MaintenancePeriod _shownPeriod;
        private string _format = "N1";
        private readonly WarpToFundsDialog _warpToFunds = new WarpToFundsDialog();

        public BudgetPanel()
        {
            for (int i = 0; i < _values.Length; i++)
                _values[i] = "";
        }

        private static bool Available => MaintenanceHandler.Instance != null && SpaceCenterManagement.Instance != null;

        private static MaintenancePeriod Period => MaintenanceHandler.Instance?.guiSelectedPeriod ?? MaintenancePeriod.Day;

        public override void Build(KodeWindow w, Layout root)
        {
            if (!Available)
            {
                KodeWindow.Label(root, "The budget is not available in this scene.");
                return;
            }

            Layout periodRow = KodeWindow.Row(root);
            KodeWindow.Label(periodRow, "Per");
            w.Segmented(periodRow, _periodTitles, () => (int)Period, SetPeriod, ChoiceStyle.Joined, "Period");

            Layout[] pages = w.Tabs(root, _pageTitles, () => _page, p => _page = p, "Page");
            BuildSummary(w, pages[(int)Page.Summary]);
            Table(w, pages[(int)Page.Facilities], "Facilities costs", _facilityLines, "Facility", "Cost");
            Table(w, pages[(int)Page.Integration], "Integration teams costs", _integrationLines, "Site", "Cost");
            TableGrid constructions = Table(w, pages[(int)Page.Construction], "Construction costs", _constructionLines, "Construction", "Cost");
            constructions.RowCards(ConstructionCard);
            Table(w, pages[(int)Page.Programs], "Active programs", _programLines, "Program", "Nominal deadline", "Funding");
            BuildAstronauts(w, pages[(int)Page.Astronauts]);
        }

        private static void SetPeriod(int i)
        {
            if (MaintenanceHandler.Instance != null)
                MaintenanceHandler.Instance.guiSelectedPeriod = (MaintenancePeriod)i;
        }

        private void BuildSummary(KodeWindow w, Layout page)
        {
            KodeWindow.PropertyGrid g = w.Properties(page);
            CostRow(w, g, "Facilities", Row.Facilities, Page.Facilities);
            CostRow(w, g, "Integration teams", Row.IntegrationTeams, Page.Integration);
            CostRow(w, g, "Research teams", Row.ResearchTeams);
            CostRow(w, g, "Astronauts", Row.Astronauts, Page.Astronauts);
            CostRow(w, g, "Avg. subsidy", Row.AverageSubsidy);
            CostRow(w, g, "<b>Net (after subsidy)</b>", Row.NetAfterSubsidy);
            CostRow(w, g, "Rollout/airlaunch prep", Row.RolloutPrep);
            CostRow(w, g, "Constructions", Row.Constructions, Page.Construction);
            CostRow(w, g, "Program budget", Row.ProgramFunding, Page.Programs);
            CostRow(w, g, "<b>Balance</b>", Row.Balance);
            CostRow(w, g, "Unlock credit", Row.UnlockCredit);

            if (HighLogic.LoadedScene == GameScenes.SPACECENTER)
            {
                UIButton warp = KodeWindow.Button(page, "Warp to fund target", () => _warpToFunds.Show(() => View.Suspended = true, () => View.Suspended = false));
                KodeWindow.NameButton(warp, "warpToFunds");
                Tooltips.Add(warp.gameObject, "Warps to the fund target you specify in the resulting dialog");
            }
        }

        private void CostRow(KodeWindow w, KodeWindow.PropertyGrid g, string label, Row value, Page? details = null)
        {
            Layout row = g.Row();
            KodeWindow.Space(row, 0);
            KodeWindow.Label(row, label);
            UIText v = w.BoundLabel(row, CostTemplate, () => _values[(int)value]);
            v.tmpText.alignment = TextAlignmentOptions.Right;
            if (details.HasValue)
            {
                Page p = details.Value;
                UIButton b = KodeWindow.Button(row, "Details", () => _page = (int)p);
                KodeWindow.NameButton(b, "details:" + p);
                Tooltips.Add(b.gameObject, "View details");
            }
        }

        private void BuildAstronauts(KodeWindow w, Layout page)
        {
            w.BoundLabel(page, "Corps: 0000 astronauts", () => _values[(int)Row.CorpsSize]);
            KodeWindow.ScrollList(page, 280, out Layout content);
            Table(w, content, "Astronauts", _astronautLines, "Name", "Retires NET", "Upkeep");

            KodeWindow.PropertyGrid g = w.Properties(page);
            CostRow(w, g, "Astronaut base cost", Row.AstronautBase);
            CostRow(w, g, "Astronaut operational cost", Row.AstronautOperational);
            CostRow(w, g, "Astronaut training cost", Row.AstronautTraining);
            CostRow(w, g, "<b>Total</b>", Row.AstronautTotal);
        }

        private TableGrid Table(KodeWindow w, UIObject parent, string label, List<Line> lines, params string[] headers)
        {
            var model = new TableModel(() => lines.Count, (int row, int key, CharBuffer into, ref string unit) =>
            {
                if (row < lines.Count && key < lines[row].Cells.Length)
                    into.Append(lines[row].Cells[key]);
            }) { Label = label }.WithVersion(() => _version).WithEmphasis(row => row < lines.Count && lines[row].Emphasis);
            for (int i = 0; i < headers.Length; i++)
            {
                TableColumn c = model.AddColumn(i, headers[i]);
                c.Hideable = false;
                if (i == 0)
                    c.Alignment = TableAlignment.Left;
            }
            var grid = new TableGrid(parent, model);
            w.AddSync(() =>
            {
                model.Sync();
                grid.Draw();
            });
            return grid;
        }

        private void ConstructionCard(int row, HoverCard card)
        {
            if (row >= _constructionLines.Count || _constructionLines[row].Project == null)
                return;
            Line l = _constructionLines[row];
            KCTUtilities.GetConstructionTooltip(l.Project, l.ProjectIndex, out string tooltip, out _);
            card.Text(tooltip);
        }

        // ---- the figures, refreshed twice a second and at once when the period changes ----

        public override void Update()
        {
            if (!Available)
                return;
            MaintenancePeriod period = Period;
            if (Time.unscaledTime < _nextRefresh && period == _shownPeriod)
                return;
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            _shownPeriod = period;
            _format = period == MaintenancePeriod.Day ? "N1" : "N0";
            Refresh(period.Days());
            _version++;
        }

        private bool TryUpdate(string name, Action<double> update, double days)
        {
            try
            {
                update(days);
                return true;
            }
            catch (Exception ex)
            {
                if (_failedReports.Add(name))
                {
                    RP0Debug.LogError($"Budget report {name} failed (logged once):");
                    Debug.LogException(ex);
                }
                return false;
            }
        }

        private void Refresh(double days)
        {
            if (TryUpdate("summary", _summary.Update, days))
            {
                Set(Row.Facilities, Cost(_summary.Facilities));
                Set(Row.IntegrationTeams, Cost(_summary.IntegrationTeams));
                Set(Row.ResearchTeams, Cost(_summary.ResearchTeams));
                Set(Row.Astronauts, Cost(_summary.Astronauts));
                // not a fund gain, so no sign
                Set(Row.AverageSubsidy, _summary.AverageSubsidy.ToString(_format));
                Set(Row.NetAfterSubsidy, Bold(Cost(_summary.NetAfterSubsidy)));
                Set(Row.RolloutPrep, Cost(_summary.RolloutPrep));
                Set(Row.Constructions, Cost(_summary.Constructions));
                Set(Row.ProgramFunding, Cost(_summary.ProgramFunding));
                Set(Row.Balance, Bold(Cost(_summary.Balance)));
                Set(Row.UnlockCredit, Cost(_summary.UnlockCredit));
            }

            _facilityLines.Clear();
            if (TryUpdate("facilities", _facilities.Update, days))
            {
                foreach (SiteUpkeep site in _facilities.Sites)
                {
                    AddTotal(_facilityLines, KSCSwitcherInterop.GetSiteDisplayName(site.KSC.KSCName), "");
                    foreach (LCUpkeepRow row in site.LaunchComplexes)
                        Add(_facilityLines, $"   {row.LC.Name}{StatusSuffix(row.Status)}", Cost(row.Cost));
                    AddTotal(_facilityLines, "   Total", Cost(site.Total));
                }
                foreach (FacilityUpkeepRow row in _facilities.Facilities)
                    Add(_facilityLines, ScenarioUpgradeableFacilities.GetFacilityName(row.Facility), Cost(row.Cost));
                AddTotal(_facilityLines, "Grand total", Cost(_facilities.GrandTotal));
            }

            _integrationLines.Clear();
            if (TryUpdate("integration", _integration.Update, days))
            {
                foreach (SiteSalaryRow row in _integration.Sites)
                    Add(_integrationLines, KSCSwitcherInterop.GetSiteDisplayName(row.KSCName), Cost(row.Cost));
                AddTotal(_integrationLines, "Total", Cost(_integration.Total));
            }

            _constructionLines.Clear();
            if (TryUpdate("construction", _construction.Update, days))
            {
                foreach (SiteConstructionCost site in _construction.Sites)
                {
                    Add(_constructionLines, KSCSwitcherInterop.GetSiteDisplayName(site.KSC.KSCName), Cost(site.Total));
                    for (int i = 0; i < site.Constructions.Count; ++i)
                    {
                        ConstructionCostRow row = site.Constructions[i];
                        Line l = Add(_constructionLines, $"   {row.Project.GetItemName()}", Cost(row.Cost));
                        l.Project = row.Project;
                        l.ProjectIndex = i;
                    }
                }
                AddTotal(_constructionLines, "Total", Cost(_construction.Total));
            }

            _programLines.Clear();
            if (Programs.ProgramHandler.Instance != null && TryUpdate("programs", _programs.Update, days))
            {
                foreach (ProgramFundingRow row in _programs.Programs)
                    Add(_programLines, row.Program.title, RP0DTUtils.PrintDate(row.Program.deadlineUT, false), Cost(row.Funding));
                AddTotal(_programLines, "Total", "", Cost(_programs.Total));
            }

            _astronautLines.Clear();
            if (TryUpdate("astronauts", _astronauts.Update, days))
            {
                bool retirementEnabled = Crew.CrewHandler.Instance?.RetirementEnabled ?? false;
                foreach (AstronautUpkeepRow row in _astronauts.Astronauts)
                    Add(_astronautLines, row.Kerbal.displayName, retirementEnabled ? RP0DTUtils.PrintDate(row.RetireTime, false) : "(n/a)", Cost(row.Upkeep));
                Set(Row.CorpsSize, $"Corps: {_astronauts.CorpsSize:N0} astronauts");
                Set(Row.AstronautBase, Cost(_astronauts.BaseUpkeep));
                Set(Row.AstronautOperational, Cost(_astronauts.OperationalUpkeep));
                Set(Row.AstronautTraining, Cost(_astronauts.TrainingUpkeep));
                Set(Row.AstronautTotal, Bold(Cost(_astronauts.Total)));
            }
        }

        private void Set(Row row, string text) => _values[(int)row] = text;

        private static Line Add(List<Line> lines, params string[] cells)
        {
            var l = new Line { Cells = cells };
            lines.Add(l);
            return l;
        }

        /// <summary>A heading or total row, drawn bold.</summary>
        private static void AddTotal(List<Line> lines, params string[] cells) => lines.Add(new Line { Cells = cells, Emphasis = true });

        private static string Bold(string s) => $"<b>{s}</b>";

        private static string StatusSuffix(LCUpkeepStatus status)
        {
            return status switch
            {
                LCUpkeepStatus.Constructing => " (constructing)",
                LCUpkeepStatus.Modifying => " (modifying)",
                _ => string.Empty,
            };
        }

        /// <summary>Costs in brackets, income with a plus sign.</summary>
        private string Cost(double cost)
        {
            if (cost < 0)
                return $"({(-cost).ToString(_format)})";
            if (cost > 0)
                return $"+{cost.ToString(_format)}";
            return cost.ToString(_format);
        }
    }
}
