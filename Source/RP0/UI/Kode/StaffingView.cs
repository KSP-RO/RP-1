using System;
using System.Globalization;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using ROUtils;
using UnityEngine;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// Staffing: hiring and firing engineers and researchers, assigning engineers to launch complexes, the rates they give and
    /// automatic hiring.
    /// </summary>
    public class StaffingView : RP1View
    {
        private const float RefreshInterval = 0.25f;
        private const float CountWidth = 80;
        private const float FundsWidth = 110;

        private const string HangarEfficiencyTooltip = "The hangar has no specific efficiency, and instead uses the maximum possible efficiency at your current tech level.";
        private const string PadEfficiencyTooltip = "LC efficiency increases as the LC is used, proportional to the number of engineers vs the max, and lowers only if the complex is modified. Efficiency will not increase if the LC is rushing.";
        private const string ResearchEfficiencyTooltip = "Researching new Electronics Research nodes and gathering more science will increase this";

        private static readonly int[] Steps = { 1, 10, 100, Staffing.MaxStep };
        private static readonly string[] StepLabels = { "1", "10", "100", "Max" };
        private static readonly NumberRange CountRange = WholeRange(7);
        private static readonly NumberRange FundsRange = WholeRange(12);

        // the step and the tab, kept for the game session
        private static int _stepIndex;
        private static int _tab;

        /// <summary>What the auto hire fields of a tab hold until the player starts it.</summary>
        private class AutoHireDraft
        {
            public string Count = "";
            public string Reserve = "";
            public AutoHireCheck Check;
            public string Problem = "";
        }

        private readonly IntegrationRatePreview _integration = new IntegrationRatePreview();
        private readonly IntegrationRatePreview _integrationHover = new IntegrationRatePreview();
        private readonly ResearchRatePreview _research = new ResearchRatePreview();
        private readonly ResearchRatePreview _researchHover = new ResearchRatePreview();
        private readonly AutoHireDraft _engineerDraft = new AutoHireDraft();
        private readonly AutoHireDraft _researcherDraft = new AutoHireDraft();

        private float _nextRefresh;
        private LaunchComplex _lc;
        private LaunchComplex _draftLC;
        private HireFireQuote _engineerQuote, _researcherQuote;
        private int _assignAmount, _unassignAmount;

        private string _applicants = "", _totalEngineers = "", _engineerCosts = "", _totalResearchers = "", _researcherCosts = "";
        private string _siteEngineers = "", _unassigned = "", _lcName = "", _prevLC = "", _nextLC = "", _assigned = "", _assignText = "", _unassignText = "";
        private string _efficiency = "", _efficiencyTip = "", _vesselRate = "", _work = "", _workTime = "";
        private string _researchers = "", _researchRate = "", _researchEfficiency = "", _researchNode = "", _researchTime = "";
        private string _engineerFire = "", _engineerHire = "", _researcherFire = "", _researcherHire = "";
        private string _engineerLimit = "";

        protected override string Title => "Staffing";
        protected override float MinWidth => 420;
        protected override string AgentName => "RP0.Staffing";
        protected override Vector2 DefaultPosition => new Vector2(Screen.width / 2f - 210, Screen.height / 4f);

        /// <summary>Open with the legacy Staffing window, while the new UI is on.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.GUIStates.ShowPersonnelWindow;
            set
            {
                if (value)
                    KCT_GUI.GUIStates.ShowPersonnelWindow = true;
                else if (KCT_GUI.GUIStates.ShowPersonnelWindow)
                    KCT_GUI.CloseStaffing();
            }
        }

        public override bool AvailableInScene =>
            SpaceCenterManagement.Instance?.ActiveSC != null && SCMSaveSettings.Instance?.Enabled == true && !Milestones.NewspaperUI.IsOpen &&
            (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedSceneIsEditor || HighLogic.LoadedSceneIsFlight ||
             HighLogic.LoadedScene == GameScenes.TRACKSTATION);

        private static int Step => Steps[_stepIndex];
        private static bool IsCareer => KSPUtils.CurrentGameIsCareer();
        private static LCSpaceCenter KSC => SpaceCenterManagement.Instance.ActiveSC;

        protected override void BuildContents(KodeWindow w)
        {
            Refresh();
            ResetDraft(_researcherDraft, null);
            UIObject root = w.Root;

            KodeWindow.PropertyGrid g = w.Properties(root);
            g.Value("Applicants", () => _applicants, null, "0,000,000");
            g.Value("Total engineers", () => _totalEngineers, null, "0,000,000");
            bool hasCosts = MaintenanceHandler.Instance != null;
            if (hasCosts)
            {
                Layout costs = g.Value("Engineer costs", () => _engineerCosts, "per year", "000,000,000,000");
                Tooltips.Add(costs.gameObject, "Salaries and facilities");
            }
            g.Value("Total researchers", () => _totalResearchers, null, "0,000,000");
            if (hasCosts)
            {
                Layout costs = g.Value("Researcher costs", () => _researcherCosts, "per year", "000,000,000,000");
                Tooltips.Add(costs.gameObject, "Salaries and facilities");
            }

            Layout stepRow = KodeWindow.Row(root);
            KodeWindow.Label(stepRow, "Step", true);
            w.Segmented(stepRow, StepLabels, () => _stepIndex, i =>
            {
                _stepIndex = i;
                RefreshSoon();
            }, ChoiceStyle.Joined, "Step");
            Tooltips.Add(stepRow.gameObject, "How many staff each button below hires, fires or moves. Max: as many as possible.");

            if (KSPUtils.CurrentGameHasScience())
            {
                Layout[] pages = w.Tabs(root, new[] { "Engineers", "Researchers" }, () => _tab, i => _tab = i, "Staff");
                Engineers(w, pages[0]);
                Researchers(w, pages[1]);
            }
            else
            {
                Engineers(w, KodeWindow.Box(root));
            }
        }

        // ---- engineers ----

        private void Engineers(KodeWindow w, UIObject page)
        {
            KodeWindow.PropertyGrid g = w.Properties(page);
            g.Value("Engineers at this site", () => _siteEngineers, null, "0,000,000");
            g.Value("Unassigned", () => _unassigned, null, "0,000,000");
            if (IsCareer)
                HireFireRow(w, page, false);

            Layout lcRow = KodeWindow.Row(page);
            KodeWindow.Label(lcRow, "Launch complex", true);
            UIButton prev = KodeWindow.Button(lcRow, "<", () => SwitchLC(false));
            KodeWindow.NameButton(prev, "prevLC");
            Tooltips.Add(prev.gameObject, () => _prevLC);
            w.Visible(prev.gameObject, () => KSC.LaunchComplexCount > 1);
            w.BoundLabel(lcRow, "Launch Complex 00 (rushing)", () => _lcName).tmpText.alignment = TMPro.TextAlignmentOptions.Center;
            UIButton next = KodeWindow.Button(lcRow, ">", () => SwitchLC(true));
            KodeWindow.NameButton(next, "nextLC");
            Tooltips.Add(next.gameObject, () => _nextLC);
            w.Visible(next.gameObject, () => KSC.LaunchComplexCount > 1);

            Layout assignRow = KodeWindow.Row(page);
            KodeWindow.Label(assignRow, "Assigned", true);
            UIButton minus = KodeWindow.Button(assignRow, "-0", () => Act(() => Staffing.UnassignStep(_lc, Step)));
            KodeWindow.NameButton(minus, "unassign");
            BindText(w, minus, () => _unassignText);
            BindEnabled(w, minus, () => _unassignAmount > 0);
            Tooltips.Add(minus.gameObject, () => EngineerPreviewTip(-_unassignAmount));
            w.BoundLabel(assignRow, "0,000 / 0,000", () => _assigned).tmpText.alignment = TMPro.TextAlignmentOptions.Center;
            UIButton plus = KodeWindow.Button(assignRow, "+0", () => Act(() => Staffing.AssignStep(_lc, Step)));
            KodeWindow.NameButton(plus, "assign");
            BindText(w, plus, () => _assignText);
            BindEnabled(w, plus, () => _assignAmount > 0);
            Tooltips.Add(plus.gameObject, () => EngineerPreviewTip(_assignAmount));

            KodeWindow.PropertyGrid rates = w.Properties(page);
            Layout eff = rates.Value("Efficiency", () => _efficiency, null, "100.0 %");
            Tooltips.Add(eff.gameObject, () => _efficiencyTip);
            Layout rate = rates.Value("Integration rate", () => _vesselRate, null, "0,000.000 BP/s");
            Tooltips.Add(rate.gameObject, () => IntegrationRateTip(_integration));
            rates.Value("Current work", () => _work, null, "Some Long Vessel Name (max 000 eng.)");
            Layout time = rates.Value("Time left", () => _workTime, null, "000d 00:00:00");
            w.Visible(time.gameObject, () => _integration.WorkKind != StaffedWorkKind.None);

            if (IsCareer)
            {
                w.Section(page, "Auto hire", false, body =>
                {
                    Note(w, body, () => _engineerLimit);
                    AutoHire(w, body, false, _engineerDraft);
                }, "RP0.Staffing.AutoHireEngineers");
            }
        }

        private void SwitchLC(bool forward)
        {
            KCT_GUI._LCIndex = KSC.GetLaunchComplexIdxToSwitchTo(forward, false, KCT_GUI._LCIndex);
            RefreshSoon();
        }

        private string EngineerPreviewTip(int delta)
        {
            if (_lc == null || delta == 0)
                return null;
            _integrationHover.Update(_lc, delta);
            string text = $"With {Math.Abs(delta):N0} {(delta > 0 ? "more" : "fewer")} at {_lc.Name}:\nIntegration rate {RateText(_integrationHover)}";
            if (_integrationHover.WorkKind != StaffedWorkKind.None)
                text += $"\nTime left {RP0DTUtils.GetColonFormattedTime(_integrationHover.TimeLeft)}";
            return text;
        }

        private static string RateText(IntegrationRatePreview p) => $"{p.RateWithLeaders:N3} BP/s";

        private static string IntegrationRateTip(IntegrationRatePreview p)
        {
            string text = $"Before efficiency: {p.BaseRate:N3} BP/s\nWith efficiency: {p.Rate:N3} BP/s";
            if (p.HasLeaderEffect)
                text += $"\nWith leaders (x{p.LeaderMultiplier:N2}): {p.RateWithLeaders:N3} BP/s";
            return text;
        }

        // ---- researchers ----

        private void Researchers(KodeWindow w, UIObject page)
        {
            KodeWindow.PropertyGrid g = w.Properties(page);
            g.Value("Researchers", () => _researchers, null, "0,000,000");
            if (IsCareer)
                HireFireRow(w, page, true);

            KodeWindow.PropertyGrid rates = w.Properties(page);
            Layout rate = rates.Value("Research rate", () => _researchRate, null, "0,000.000 sci/day");
            Tooltips.Add(rate.gameObject, () => $"Before efficiency: {ScienceRate(_research, false)}");
            Layout eff = rates.Value("Efficiency", () => _researchEfficiency, null, "100.0 %");
            Tooltips.Add(eff.gameObject, ResearchEfficiencyTooltip);
            rates.Value("Current research", () => _researchNode, null, "Some Long Tech Node Name");
            Layout time = rates.Value("Time left", () => _researchTime, null, "000d 00:00:00");
            w.Visible(time.gameObject, () => _research.CurrentResearch != null);

            if (IsCareer)
                w.Section(page, "Auto hire", false, body => AutoHire(w, body, true, _researcherDraft), "RP0.Staffing.AutoHireResearchers");
        }

        private string ResearcherPreviewTip(int delta)
        {
            if (delta == 0)
                return null;
            _researchHover.Update(delta);
            string text = $"With {Math.Abs(delta):N0} {(delta > 0 ? "more" : "fewer")}:\nResearch rate {ScienceRate(_researchHover, true)}";
            if (_researchHover.CurrentResearch != null)
                text += $"\nTime left {RP0DTUtils.GetColonFormattedTime(_researchHover.TimeLeft)}";
            return text;
        }

        private static string ScienceRate(ResearchRatePreview p, bool withEfficiency)
        {
            double perDay = withEfficiency ? p.SciencePerDayWithEfficiency : p.SciencePerDay;
            return p.IsLowRate ? $"{perDay * ResearchRatePreview.DaysPerYear:N3} sci/yr" : $"{perDay:N3} sci/day";
        }

        // ---- shared rows ----

        private void HireFireRow(KodeWindow w, UIObject parent, bool research)
        {
            string staff = research ? "Researchers" : "Engineers";
            Layout row = KodeWindow.Row(parent);
            UIButton fire = KodeWindow.Button(row, "Fire 0", () => Act(() => Staffing.FireStep(research, Step)), ButtonRole.Danger, true);
            KodeWindow.NameButton(fire, "fire" + staff);
            BindText(w, fire, () => research ? _researcherFire : _engineerFire);
            BindEnabled(w, fire, () => Quote(research).CanFireStep);
            Tooltips.Add(fire.gameObject, () =>
            {
                HireFireQuote q = Quote(research);
                if (!q.CanFireStep)
                    return q.Fireable > 0 ? $"Only {q.Fireable:N0} can be fired." : "Nobody to fire.";
                string tip = research ? "Fires researchers." : "Fires unassigned engineers of this space center.";
                return research ? tip + "\n" + ResearcherPreviewTip(-q.FireDelta) : tip;
            });

            UIButton hire = KodeWindow.Button(row, "Hire 0", () => Act(() => Staffing.HireStep(research, Step)), true);
            KodeWindow.NameButton(hire, "hire" + staff);
            BindText(w, hire, () => research ? _researcherHire : _engineerHire);
            BindEnabled(w, hire, () => Quote(research).CanHireStep);
            Tooltips.Add(hire.gameObject, () =>
            {
                HireFireQuote q = Quote(research);
                if (!q.CanHireStep)
                    return "Not enough funds.";
                string tip = research ? "Applicants are hired first and cost nothing." : "Applicants are hired first and cost nothing. Hired engineers are unassigned.";
                return research ? tip + "\n" + ResearcherPreviewTip(q.HireAmount) : tip;
            });
        }

        private void AutoHire(KodeWindow w, UIObject body, bool research, AutoHireDraft d)
        {
            Note(w, body, () => "Hires staff over time, whenever the funds are above the reserve.");
            KodeWindow.PropertyGrid g = w.Properties(body);
            g.Field("Final count", () => d.Count, s => d.Count = s, CountWidth, null, range: CountRange);
            g.Field("Reserve funds", () => d.Reserve, s => d.Reserve = s, FundsWidth, null, range: FundsRange);
            UIText problem = w.Wrap(w.BoundLabel(body, () => d.Problem, true));
            KodeWindow.ToneText(problem, Tone.Warn);
            w.Visible(problem, () => d.Check != AutoHireCheck.OK);
            UIButton start = KodeWindow.Button(body, "Start auto hire", () => StartAutoHire(research, d));
            KodeWindow.NameButton(start, research ? "startAutoHireResearchers" : "startAutoHireEngineers");
            BindEnabled(w, start, () => d.Check == AutoHireCheck.OK);
        }

        private void StartAutoHire(bool research, AutoHireDraft d)
        {
            LaunchComplex lc = research ? null : _lc;
            if (Staffing.TryStartAutoHire((int)Whole(d.Count), Whole(d.Reserve), lc) != AutoHireCheck.OK)
                return;
            HireStaffProject target = SpaceCenterManagement.Instance.staffTarget;
            Toasts.Show($"Auto hire started: {target.GetItemName()}" + (lc != null ? $" at {lc.Name}." : "."), ToastSeverity.Info);
            RefreshSoon();
        }

        private void Act(Action action)
        {
            action();
            RefreshSoon();
        }

        private HireFireQuote Quote(bool research) => research ? _researcherQuote : _engineerQuote;

        // ---- refresh ----

        protected override void BeforeSync()
        {
            if (Time.unscaledTime < _nextRefresh)
                return;
            Refresh();
        }

        private void RefreshSoon() => _nextRefresh = 0;

        private void Refresh()
        {
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            SpaceCenterManagement scm = SpaceCenterManagement.Instance;
            LCSpaceCenter ksc = KSC;
            KCT_GUI._LCIndex = Staffing.GetValidLCIndex(ksc, KCT_GUI._LCIndex);
            _lc = ksc.LaunchComplexes[KCT_GUI._LCIndex];
            if (_lc != _draftLC)
                ResetDraft(_engineerDraft, _lc);

            _applicants = scm.Applicants.ToString("N0");
            _totalEngineers = scm.TotalEngineers.ToString("N0");
            _totalResearchers = scm.Researchers.ToString("N0");
            if (MaintenanceHandler.Instance != null)
            {
                _engineerCosts = Funds + Staffing.EngineerSalaryPerYear.ToString("N0");
                _researcherCosts = Funds + Staffing.ResearcherSalaryPerYear.ToString("N0");
            }

            _engineerQuote = HireFireQuote.Get(false, Step);
            _researcherQuote = HireFireQuote.Get(true, Step);
            _engineerFire = $"Fire {_engineerQuote.FireAmount:N0}";
            _engineerHire = HireText(_engineerQuote);
            _researcherFire = $"Fire {_researcherQuote.FireAmount:N0}";
            _researcherHire = HireText(_researcherQuote);

            RefreshEngineers(ksc);
            RefreshResearchers();
            RefreshDraft(_engineerDraft, _lc);
            RefreshDraft(_researcherDraft, null);
        }

        private void RefreshEngineers(LCSpaceCenter ksc)
        {
            LaunchComplex lc = _lc;
            _siteEngineers = ksc.Engineers.ToString("N0");
            _unassigned = ksc.UnassignedEngineers.ToString("N0");
            _lcName = lc.IsRushing ? $"{lc.Name} (rushing)" : lc.Name;
            if (ksc.LaunchComplexCount > 1)
            {
                _prevLC = "Previous: " + ksc.LaunchComplexes[ksc.GetLaunchComplexIdxToSwitchTo(false, false, KCT_GUI._LCIndex)].Name;
                _nextLC = "Next: " + ksc.LaunchComplexes[ksc.GetLaunchComplexIdxToSwitchTo(true, false, KCT_GUI._LCIndex)].Name;
            }
            _assignAmount = Staffing.GetAssignAmount(lc, Step);
            _unassignAmount = Staffing.GetUnassignAmount(lc, Step);
            _assignText = $"+{_assignAmount:N0}";
            _unassignText = $"-{_unassignAmount:N0}";
            _assigned = $"{lc.Engineers:N0} / {lc.MaxEngineers:N0}";
            _engineerLimit = $"Engineers for {lc.Name}, up to its maximum of {lc.MaxEngineers:N0}.";

            IntegrationRatePreview p = _integration;
            p.Update(lc, 0);
            if (lc.LCType == LaunchComplexType.Hangar)
            {
                _efficiency = LCEfficiency.MaxEfficiency.ToString("P1");
                _efficiencyTip = HangarEfficiencyTooltip;
            }
            else
            {
                _efficiency = p.Efficiency.ToString("P1");
                _efficiencyTip = $"Range: {LCEfficiency.MinEfficiency:P0} - {LCEfficiency.MaxEfficiency:P0}.\n{PadEfficiencyTooltip}";
            }
            _vesselRate = RateText(p);
            string cap = p.HasEngineerCap ? $" (max {p.EngineerCap:N0} eng.)" : string.Empty;
            switch (p.WorkKind)
            {
                case StaffedWorkKind.Vessel:
                    _work = p.Vessel.shipName + cap;
                    break;
                case StaffedWorkKind.LCProject:
                    _work = p.Project.Name + (p.Project.AssociatedVP == null ? string.Empty : " " + p.Project.AssociatedVP.shipName) + cap;
                    break;
                default:
                    _work = "None";
                    break;
            }
            _workTime = p.WorkKind == StaffedWorkKind.None ? string.Empty : RP0DTUtils.GetColonFormattedTime(p.TimeLeft);
        }

        private void RefreshResearchers()
        {
            ResearchRatePreview p = _research;
            p.Update(0);
            _researchers = SpaceCenterManagement.Instance.Researchers.ToString("N0");
            _researchRate = ScienceRate(p, true);
            _researchEfficiency = p.Efficiency.ToString("P1");
            if (p.CurrentResearch != null)
            {
                _researchNode = p.CurrentResearch.techName;
                _researchTime = RP0DTUtils.GetColonFormattedTime(p.TimeLeft);
            }
            else
            {
                _researchNode = "None";
                _researchTime = string.Empty;
            }
        }

        private void ResetDraft(AutoHireDraft d, LaunchComplex lc)
        {
            d.Count = Staffing.GetStaffCount(lc).ToString(CultureInfo.InvariantCulture);
            d.Reserve = Math.Floor(Funding.Instance?.Funds ?? 0).ToString("F0", CultureInfo.InvariantCulture);
            if (lc != null)
                _draftLC = lc;
        }

        private static void RefreshDraft(AutoHireDraft d, LaunchComplex lc)
        {
            d.Check = Staffing.CheckAutoHire((int)Whole(d.Count), lc);
            switch (d.Check)
            {
                case AutoHireCheck.FundTargetActive:
                    d.Problem = "Auto hire can't be used while Warp To Fund Target is in progress.";
                    break;
                case AutoHireCheck.NotAboveCurrent:
                    d.Problem = $"The final count must be above the current {Staffing.GetStaffCount(lc):N0}.";
                    break;
                default:
                    d.Problem = string.Empty;
                    break;
            }
        }

        private static string HireText(HireFireQuote q) =>
            q.HireCost > 0 ? $"Hire {q.HireAmount:N0} · {Funds}{q.HireCost:N0}" : $"Hire {q.HireAmount:N0} · free";

        private static void Note(KodeWindow w, UIObject parent, Func<string> text)
        {
            UIText t = w.Wrap(w.BoundLabel(parent, text, true));
            KodeWindow.ToneText(t, Tone.Dim);
        }

        /// <summary>Whole numbers from 0 up to <paramref name="digits"/> digits; thousands separators are taken.</summary>
        private static NumberRange WholeRange(int digits) =>
            new NumberRange { Min = 0, Max = Math.Pow(10, digits) - 1, Parser = ParseWhole };

        private static bool ParseWhole(string text, out double value)
        {
            bool ok = long.TryParse(text, NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out long v);
            value = v;
            return ok;
        }

        private static double Whole(string text) => ParseWhole(text, out double v) ? v : 0d;
    }
}
