using System;
using System.Collections.Generic;
using System.Text;
using KodeKit;
using KodeUI;
using ROUtils;
using TMPro;
using UnityEngine;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// Space Center Management: the project that finishes next, and the work of the active space center in four lists: its
    /// launch complexes, constructions, research, and every project together with the vessels in storage.
    /// </summary>
    public class SpaceCenterView : RP1View
    {
        private const float RefreshInterval = 0.5f;
        private const float Width = 540;
        private const float ListHeight = 350;
        private const float DotWidth = 16;
        private const float ProgressWidth = 70;
        private const float TimeWidth = 130;
        private const float ConstructionActions = 90;
        private const float ResearchActions = 130;
        private const float CombinedActions = 30;

        private enum Page { Integration, Construction, Research, Combined }

        private static readonly string[] PageTitles = { "Integration", "Construction", "Research", "Combined" };

        // the list shown, kept for the game session
        private static Page _page = Page.Integration;

        /// <summary>One launch complex of the Integration list.</summary>
        private class LCLine
        {
            public LaunchComplex LC;
            public readonly LaunchComplexReport Report = new LaunchComplexReport();
            public string Summary = "";
            public string Engineers = "";
        }

        /// <summary>A project row as shown.</summary>
        private class ProjectLine
        {
            public ISpaceCenterProject Project;
            public string Time = "";
            public double Fraction;
            public bool Running;
            public bool CanWarp;
            public bool CanMoveUp, CanMoveDown;
            public Tone RateTone;
            public string RateTip = "";
            public string WorkRate = "";
            public string Remaining = "";
        }

        private readonly List<Page> _pages = new List<Page>();
        private readonly List<LCLine> _lcs = new List<LCLine>();
        private readonly List<ProjectLine> _constructions = new List<ProjectLine>();
        private readonly List<ProjectLine> _research = new List<ProjectLine>();
        private readonly List<ProjectLine> _combined = new List<ProjectLine>();
        private readonly List<WarehouseVesselStatus> _stored = new List<WarehouseVesselStatus>();
        private readonly ConstructionListReport _constructionReport = new ConstructionListReport();
        private readonly ResearchQueueReport _researchReport = new ResearchQueueReport();
        private readonly CombinedProjectList _combinedList = new CombinedProjectList();
        private readonly List<ResearchQueueRow> _researchRows = new List<ResearchQueueRow>();

        private float _nextRefresh;
        private int _builtShape;
        private string _next = "", _nextTime = "", _costPerDay = "", _remainingCost = "", _researchRate = "";

        private static NextProjectInfo NextProject => KCT_GUI.NextProject;

        protected override string Title => "Space Center Management";
        protected override float MinWidth => Width;
        protected override string AgentName => "RP0.SpaceCenter";
        protected override Vector2 DefaultPosition => new Vector2(Screen.width - 800, 60);

        /// <summary>Open with the legacy Space Center Management window, while the new UI is on.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.GUIStates.ShowBuildList;
            set
            {
                KCT_GUI.GUIStates.ShowBuildList = value;
                if (!value)
                    KCT_GUI.GUIStates.ShowBLPlus = false;
            }
        }

        public override bool AvailableInScene =>
            SpaceCenterManagement.Instance?.ActiveSC != null && SCMSaveSettings.Instance?.Enabled == true && !Milestones.NewspaperUI.IsOpen &&
            (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedSceneIsEditor || HighLogic.LoadedSceneIsFlight ||
             HighLogic.LoadedScene == GameScenes.TRACKSTATION);

        protected override void BuildContents(KodeWindow w)
        {
            RefreshAll();
            _builtShape = Shape();
            UIObject root = w.Root;

            NextRow(w, root);
            Buttons(w, root);

            var titles = new string[_pages.Count];
            for (int i = 0; i < _pages.Count; i++)
                titles[i] = PageTitles[(int)_pages[i]];
            int shown = Math.Max(0, _pages.IndexOf(_page));
            Layout[] pages = w.Tabs(root, titles, () => Math.Max(0, _pages.IndexOf(_page)), i =>
            {
                if (_pages[i] == _page)
                    return;
                _page = _pages[i];
                RebuildRequested = true;
            }, "List");
            // only the shown page is built: a badge built in a hidden page keeps a wrong size when the page is shown
            switch (_pages[shown])
            {
                case Page.Integration: IntegrationPage(w, pages[shown]); break;
                case Page.Construction: ConstructionPage(w, pages[shown]); break;
                case Page.Research: ResearchPage(w, pages[shown]); break;
                case Page.Combined: CombinedPage(w, pages[shown]); break;
            }
        }

        // ---- header ----

        private void NextRow(KodeWindow w, UIObject parent)
        {
            Layout r = KodeWindow.Row(parent);
            KodeWindow.ToneText(KodeWindow.Label(r, "Next"), Tone.Dim);
            UIText next = w.BoundLabel(r, () => _next, true);
            next.tmpText.overflowMode = TextOverflowModes.Ellipsis;
            Tooltips.Add(next.gameObject, () => _next);
            UIText time = w.BoundLabel(r, "000d 00:00:00", () => _nextTime);
            time.tmpText.alignment = TextAlignmentOptions.Right;

            UIButton warp = KodeWindow.Button(r, "Warp to complete", KCTWarpController.WarpToNextOrStop);
            KodeWindow.NameButton(warp, "warp:next");
            BindText(w, warp, () => KCTWarpController.IsWarping ? "Stop warp" : "Warp to complete");
            Tooltips.Add(warp.gameObject, () => KCTWarpController.IsWarping ? "Stop the time warp"
                : double.IsNaN(NextProject.BudgetDelta) ? "Warp to the end of the next project"
                : $"Warp to the end of the next project. Funds gain/loss until then: {Funds}{NextProject.BudgetDelta:N0}");
            w.Visible(warp.gameObject, () => NextProject.CanWarp);
        }

        private void Buttons(KodeWindow w, UIObject parent)
        {
            Layout r = KodeWindow.Row(parent);
            LCSpaceCenter ksc = SpaceCenterManagement.Instance.ActiveSC;

            UIButton staff = KodeWindow.Button(r, "Staff", () => KCT_GUI.OpenStaffing());
            KodeWindow.NameButton(staff, "staff");
            w.ToneText(staff.ChildText.tmpText, () => ksc.HasIdleEngineers ? Tone.Caution : SpaceCenterManagement.Instance.Applicants > 0 ? Tone.Good : Tone.Normal, true);
            Tooltips.Add(staff.gameObject, () => ksc.HasIdleEngineers ? "Some engineers are idle!"
                : SpaceCenterManagement.Instance.Applicants > 0 ? "Applicants can be hired for free!" : "Hire, fire and reassign staff");

            UIButton plans = KodeWindow.Button(r, "Plans", () => KCT_GUI.GUIStates.ShowBuildPlansWindow = !KCT_GUI.GUIStates.ShowBuildPlansWindow);
            KodeWindow.NameButton(plans, "plans");
            Tooltips.Add(plans.gameObject, "Show or hide the Plans window");

            KodeWindow.FlexibleSpace(r);

            if (HighLogic.LoadedScene == GameScenes.SPACECENTER)
            {
                UIButton settings = KodeWindow.Button(r, "Settings", KCT_GUI.OpenSettingsFromBuildList);
                KodeWindow.NameButton(settings, "settings");
                Tooltips.Add(settings.gameObject, "Open the space center settings in place of this window");
            }
        }

        // ---- integration ----

        private void IntegrationPage(KodeWindow w, UIObject page)
        {
            if (HighLogic.LoadedSceneIsFlight)
            {
                UIButton recover = KodeWindow.Button(page, "Recover active vessel to storage", RecoverActiveVessel);
                KodeWindow.NameButton(recover, "recover");
                Tooltips.Add(recover.gameObject, "Recover the active vessel into the storage of its launch complex");
                w.Visible(recover.gameObject, () => KCTUtilities.TryGetActiveVesselStorageType(out _));
            }

            KodeWindow.ScrollList(page, ListHeight, out Layout list, 4);
            foreach (LCLine line in _lcs)
                LCRow(w, list, line);

            Layout bottom = KodeWindow.Row(page);
            UIButton newLC = KodeWindow.Button(bottom, "New LC", () => KCT_GUI.OpenNewLC());
            KodeWindow.NameButton(newLC, "newLC");
            Tooltips.Add(newLC.gameObject, "Design and build a new launch complex");
        }

        private void LCRow(KodeWindow w, UIObject parent, LCLine line)
        {
            LaunchComplex lc = line.LC;
            LayoutPanel box = KodeWindow.Box(parent);
            Layout r = KodeWindow.Row(box);
            UIText name = KodeWindow.Label(r, $"{lc.Name} ({lc.SupportedMassAsPrettyText})", true);
            name.tmpText.fontStyle = FontStyles.Bold;
            name.tmpText.overflowMode = TextOverflowModes.Ellipsis;
            Tooltips.Add(name.gameObject, $"Size limit: {lc.SupportedSizeAsPrettyText}\n{(lc.IsHumanRated ? "Human-rated" : "Not human-rated")}");
            if (lc.IsOperational)
            {
                UIText eng = w.BoundLabel(r, "0,000 / 0,000 eng", () => line.Engineers);
                eng.tmpText.alignment = TextAlignmentOptions.Right;
                Tooltips.Add(eng.gameObject, "Engineers assigned / max");
                w.Visible(w.Badge(r, "Rushing", Tone.Caution).gameObject, () => lc.IsRushing);
            }
            UIButton open = KodeWindow.Button(r, "Open", () => LaunchComplexView.Show(lc));
            KodeWindow.NameButton(open, "lc.open:" + lc.Name);
            Tooltips.Add(open.gameObject, "Open this launch complex: its vessels, pads, rush and launches");

            UIText summary = w.Wrap(w.BoundLabel(box, () => line.Summary, true));
            KodeWindow.ToneText(summary, Tone.Dim);
        }

        private static void RecoverActiveVessel()
        {
            if (!KCTUtilities.TryGetActiveVesselStorageType(out ProjectType listType))
                return;
            if (!KCTUtilities.RecoverActiveVesselToStorage(listType))
            {
                Dialogs.Message(KodeUIHost.Get<SpaceCenterView>().Window?.Root.gameObject, "Cannot recover",
                    "There was an error while recovering the vessel. Reloading the scene and trying again sometimes works. Some vessels can't be recovered this way: use the stock recovery.");
            }
        }

        // ---- constructions ----

        private void ConstructionPage(KodeWindow w, UIObject page)
        {
            HeaderRow(page, false, ConstructionActions);
            KodeWindow.ScrollList(page, ListHeight, out Layout list, 4);
            LCSpaceCenter ksc = SpaceCenterManagement.Instance.ActiveSC;
            for (int i = 0; i < _constructions.Count; i++)
                ConstructionRow(w, list, _constructions[i]);
            if (ksc.Constructions.Count == 0)
                Note(w, list, "No constructions under way: upgrade a facility or build a launch complex.");

            Layout totals = KodeWindow.Row(page);
            KodeWindow.Label(totals, "Cost per day", true);
            w.BoundLabel(totals, Funds + "000,000,000", () => _costPerDay).tmpText.alignment = TextAlignmentOptions.Right;
            Layout remaining = KodeWindow.Row(page);
            KodeWindow.Label(remaining, "Remaining cost of all constructions", true);
            w.BoundLabel(remaining, Funds + "000,000,000", () => _remainingCost).tmpText.alignment = TextAlignmentOptions.Right;
        }

        private void ConstructionRow(KodeWindow w, UIObject parent, ProjectLine line)
        {
            var c = (ConstructionProject)line.Project;
            string itemName = c.GetItemName();
            LayoutPanel box = KodeWindow.Box(parent);

            Layout r = KodeWindow.Row(box);
            UIText name = KodeWindow.Label(r, itemName, true);
            name.tmpText.overflowMode = TextOverflowModes.Ellipsis;
            Tooltips.Add(name.gameObject, () => KCTUtilities.GetConstructionSummary(c, Funds));
            ProgressCells(w, r, line);
            Layout act = Cell(r, ConstructionActions);
            WarpButton(w, act, line, "construction.warp:" + itemName);
            UIButton cancel = null;
            cancel = KodeWindow.IconButton(act, Sprites.Cross, () => Dialogs.Confirm(cancel.gameObject, "Stop construction",
                $"Stop building {itemName}? You have already spent {Funds}{c.spentRushCost:N0} on it ({c.SpentFraction:P0} of the total).",
                "Stop building", () =>
                {
                    c.CancelIfUnderWay();
                    RefreshSoon();
                }));
            KodeWindow.NameButton(cancel, "construction.cancel:" + itemName);
            Tooltips.Add(cancel.gameObject, "Cancel this construction");

            Layout rate = KodeWindow.Row(box);
            KodeWindow.Label(rate, "Work rate");
            UIText pct = w.BoundLabel(rate, "150 %", () => line.WorkRate);
            pct.tmpText.alignment = TextAlignmentOptions.Right;
            Tooltips.Add(pct.gameObject, () => $"Daily cost multiplier: {c.RushMultiplier:P0}");
            w.Slider(rate, () => (float)c.workRate, c.SetWorkRate, 0f, 1.5f, itemName + " work rate");
            KodeWindow.ToneText(KodeWindow.Label(rate, "Remaining"), Tone.Dim);
            w.BoundLabel(rate, Funds + "000,000,000", () => line.Remaining).tmpText.alignment = TextAlignmentOptions.Right;
        }

        // ---- research ----

        private void ResearchPage(KodeWindow w, UIObject page)
        {
            HeaderRow(page, true, ResearchActions);
            KodeWindow.ScrollList(page, ListHeight, out Layout list, 2);
            for (int i = 0; i < _research.Count; i++)
                ResearchRow(w, list, _researchRows[i], _research[i]);
            if (_research.Count == 0)
            {
                Note(w, list, "No techs being researched: unlock techs in the R&D building.");
                return;
            }

            Layout r = KodeWindow.Row(page);
            KodeWindow.Label(r, "Work rate");
            UIText pct = w.BoundLabel(r, "100 %", () => _researchRate);
            pct.tmpText.alignment = TextAlignmentOptions.Right;
            w.Slider(r, ResearchWorkRate, ResearchQueue.SetWorkRate, 0f, 1f, "Research work rate");
        }

        // the move buttons are always drawn, disabled where a move does nothing, so the rows' columns line up
        private void ResearchRow(KodeWindow w, UIObject parent, ResearchQueueRow row, ProjectLine line)
        {
            ResearchProject t = row.Tech;
            Layout r = KodeWindow.Row(parent);

            RateDot(w, r, line);
            UIText name = KodeWindow.Label(r, t.techName, true);
            name.tmpText.overflowMode = TextOverflowModes.Ellipsis;
            Tooltips.Add(name.gameObject, t.techName);
            ProgressCells(w, r, line);
            Layout act = Cell(r, ResearchActions);
            WarpButton(w, act, line, "tech.warp:" + t.techID);

            UIButton up = KodeWindow.IconButton(act, Sprites.ChevronUp, () =>
            {
                ResearchQueue.MoveUp(t.techID, false);
                RefreshSoon();
            });
            KodeWindow.NameButton(up, "tech.up:" + t.techID);
            Tooltips.Add(up.gameObject, "Research this tech earlier. It can't move above its parent techs.");
            BindEnabled(w, up, () => line.CanMoveUp);
            UIButton down = KodeWindow.IconButton(act, Sprites.ChevronDown, () =>
            {
                ResearchQueue.MoveDown(t.techID, false);
                RefreshSoon();
            });
            KodeWindow.NameButton(down, "tech.down:" + t.techID);
            Tooltips.Add(down.gameObject, "Research this tech later. It can't move below the techs that need it.");
            BindEnabled(w, down, () => line.CanMoveDown);

            UIButton cancel = null;
            cancel = KodeWindow.IconButton(act, Sprites.Cross, () => Dialogs.Confirm(cancel.gameObject, "Stop research",
                $"Stop researching {t.techName}? This also cancels the techs that depend on it." + (Crew.CrewHandler.Instance?.GetTrainingCoursesForTech(t.techID) ?? string.Empty),
                "Stop research", () =>
                {
                    ResearchQueue.Cancel(t);
                    RefreshSoon();
                }));
            KodeWindow.NameButton(cancel, "tech.cancel:" + t.techID);
            Tooltips.Add(cancel.gameObject, "Cancel the research of this tech");
        }

        private static float ResearchWorkRate()
        {
            var techs = SpaceCenterManagement.Instance.TechList;
            return techs.Count > 0 ? (float)techs[0].workRate : 0f;
        }

        // ---- combined ----

        private void CombinedPage(KodeWindow w, UIObject page)
        {
            HeaderRow(page, true, CombinedActions);
            KodeWindow.ScrollList(page, ListHeight - 110, out Layout list, 2);
            foreach (ProjectLine line in _combined)
                CombinedRow(w, list, line);
            if (_combined.Count == 0)
                Note(w, list, "No projects under way.");

            LayoutPanel storage = KodeWindow.Box(page);
            KodeWindow.Header(storage, $"Storage ({_stored.Count})", true);
            foreach (WarehouseVesselStatus s in _stored)
            {
                Layout r = KodeWindow.Row(storage);
                VesselProject vp = s.Vessel;
                LaunchComplex lc = s.LC;
                UIText name = KodeWindow.Label(r, $"{lc.Name}: {vp.shipName}", true);
                name.tmpText.overflowMode = TextOverflowModes.Ellipsis;
                LaunchComplexView.StateBadge(w, r, s);
                UIButton open = KodeWindow.Button(r, "Open", () => LaunchComplexView.Show(lc, vp.shipID));
                KodeWindow.NameButton(open, "stored.open:" + vp.shipName);
                Tooltips.Add(open.gameObject, "Open its launch complex with this vessel selected: its launch, rollout and options");
            }
            if (_stored.Count == 0)
                Note(w, storage, "No vessels in storage: finished vessels are stored at their launch complex.");
        }

        private void CombinedRow(KodeWindow w, UIObject parent, ProjectLine line)
        {
            ISpaceCenterProject t = line.Project;
            string itemName = CombinedProjectList.NameOf(t);
            Layout r = KodeWindow.Row(parent);

            if (t is ResearchProject)
                RateDot(w, r, line);
            else
                Cell(r, DotWidth);

            UIText name = KodeWindow.Label(r, itemName, true);
            name.tmpText.overflowMode = TextOverflowModes.Ellipsis;
            if (t is ConstructionProject c)
                Tooltips.Add(name.gameObject, () => KCTUtilities.GetConstructionSummary(c, Funds));
            else if (t is Crew.TrainingCourse course)
                Tooltips.Add(name.gameObject, () => Students(course));
            else
                Tooltips.Add(name.gameObject, itemName);
            ProgressCells(w, r, line);

            Layout act = Cell(r, CombinedActions);
            if (t is HireStaffProject || t is FundTargetProject)
            {
                UIButton clear = KodeWindow.IconButton(act, Sprites.Cross, () =>
                {
                    (t as HireStaffProject)?.Clear();
                    (t as FundTargetProject)?.Clear();
                    RefreshSoon();
                });
                KodeWindow.NameButton(clear, "clear:" + itemName);
                Tooltips.Add(clear.gameObject, "Clear this target");
            }
        }

        private static string Students(Crew.TrainingCourse course)
        {
            var sb = new StringBuilder("Astronauts:");
            foreach (ProtoCrewMember pcm in course.Students)
                sb.Append('\n').Append(pcm.displayName);
            return sb.ToString();
        }

        // ---- building blocks ----

        /// <summary>
        /// The column titles over a list of projects. <paramref name="actions"/>: the width of the rows' buttons after the
        /// time, 0 for none.
        /// </summary>
        private static void HeaderRow(UIObject parent, bool dot, float actions)
        {
            Layout r = KodeWindow.Row(parent);
            if (dot)
                Cell(r, DotWidth);
            KodeWindow.ToneText(KodeWindow.Label(r, "Name", true), Tone.Dim);
            KodeWindow.ToneText(KodeWindow.Label(Cell(r, ProgressWidth), "Progress"), Tone.Dim);
            UIText time = KodeWindow.Label(Cell(r, TimeWidth, true), KCTSettings.Instance.UseDates ? "Completes" : "Time left");
            time.tmpText.alignment = TextAlignmentOptions.Left;
            KodeWindow.ToneText(time, Tone.Dim);
            if (actions > 0)
                Cell(r, actions);
        }

        private static void ProgressCells(KodeWindow w, UIObject row, ProjectLine line)
        {
            Pill(w, Cell(row, ProgressWidth, true), () => line.Fraction, () => line.Running);
            UIText time = w.BoundLabel(Cell(row, TimeWidth, true), "est. 000d 00:00:00", () => line.Time);
            time.tmpText.alignment = TextAlignmentOptions.Left;
        }

        private static void WarpButton(KodeWindow w, UIObject row, ProjectLine line, string name)
        {
            UIButton warp = KodeWindow.Button(row, "Warp", () =>
            {
                if (KCTWarpController.CanWarpTo(line.Project))
                    KCTWarpController.Create(line.Project);
            });
            KodeWindow.NameButton(warp, name);
            Tooltips.Add(warp.gameObject, () => WarpTip(line.Project));
            w.Visible(warp.gameObject, () => line.CanWarp);
        }

        /// <summary>A dot in the colour of the tech's research rate band, with the band and the rate as its tooltip.</summary>
        private static void RateDot(KodeWindow w, UIObject row, ProjectLine line)
        {
            UIText dot = KodeWindow.Label(Cell(row, DotWidth), "•");
            w.ToneText(dot, () => line.RateTone);
            Tooltips.Add(dot.gameObject, () => line.RateTip);
        }

        private static void Note(KodeWindow w, UIObject parent, string text)
        {
            UIText t = w.Wrap(w.BoundLabel(parent, () => text, true));
            KodeWindow.ToneText(t, Tone.Dim);
        }

        // ---- refresh ----

        protected override void BeforeSync()
        {
            if (Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            RefreshNext();
            RefreshPage(_page);
            if (Shape() != _builtShape)
                RebuildRequested = true;
        }

        /// <summary>Refreshes at the next frame, after an action changed what the window shows.</summary>
        private void RefreshSoon() => _nextRefresh = 0;

        private void RefreshAll()
        {
            _pages.Clear();
            _pages.Add(Page.Integration);
            if (KSPUtils.CurrentGameIsCareer())
                _pages.Add(Page.Construction);
            if (KSPUtils.CurrentGameHasScience())
                _pages.Add(Page.Research);
            _pages.Add(Page.Combined);
            if (!_pages.Contains(_page))
                _page = Page.Integration;

            RefreshNext();
            RefreshPage(_page);
        }

        private void RefreshNext()
        {
            NextProject.Update();
            // the KAC alarm follows the next project while a Space Center Management window is open
            NextProject.UpdateAlarm();
            if (NextProject.Project == null)
            {
                _next = "No active projects";
                _nextTime = string.Empty;
                return;
            }
            _next = string.IsNullOrEmpty(NextProject.Location) ? NextProject.Name : $"{NextProject.Name} · {NextProject.Location}";
            _nextTime = RP0DTUtils.GetColonFormattedTime(NextProject.TimeLeft);
        }

        private void RefreshPage(Page page)
        {
            switch (page)
            {
                case Page.Integration: RefreshLCs(); break;
                case Page.Construction: RefreshConstructions(); break;
                case Page.Research: RefreshResearch(); break;
                case Page.Combined:
                    RefreshLCs();
                    RefreshCombined();
                    break;
            }
        }

        private void RefreshLCs()
        {
            LCSpaceCenter ksc = SpaceCenterManagement.Instance.ActiveSC;
            Fit(_lcs, ksc.LaunchComplexes.Count);
            _stored.Clear();
            for (int i = 0; i < ksc.LaunchComplexes.Count; i++)
            {
                LCLine line = _lcs[i];
                line.LC = ksc.LaunchComplexes[i];
                line.Report.Update(line.LC);
                line.Summary = LaunchComplexView.Summary(line.Report);
                line.Engineers = $"{line.LC.Engineers:N0} / {line.LC.MaxEngineers:N0} eng";
                _stored.AddRange(line.Report.Storage);
            }
        }

        private void RefreshConstructions()
        {
            LCSpaceCenter ksc = SpaceCenterManagement.Instance.ActiveSC;
            Fit(_constructions, ksc.Constructions.Count);
            for (int i = 0; i < ksc.Constructions.Count; i++)
            {
                ConstructionProject c = ksc.Constructions[i];
                ProjectLine line = _constructions[i];
                line.Project = c;
                line.Fraction = c.GetFractionComplete();
                line.Running = c.GetBuildRate() > 0d;
                line.Time = RP0DTUtils.GetColonFormattedTime(line.Running ? c.GetTimeLeft() : double.MaxValue);
                line.CanWarp = KCTWarpController.CanWarpTo(c);
                line.WorkRate = c.workRate.ToString("P0");
                line.Remaining = Funds + c.RemainingCost.ToString("N0");
            }
            _constructionReport.Update(ksc);
            _costPerDay = Funds + _constructionReport.CostPerDay.ToString("N0");
            _remainingCost = Funds + _constructionReport.RemainingCost.ToString("N0");
        }

        private void RefreshResearch()
        {
            _researchReport.Update();
            _researchRows.Clear();
            _researchRows.AddRange(_researchReport.Rows);
            Fit(_research, _researchRows.Count);
            for (int i = 0; i < _researchRows.Count; i++)
            {
                ResearchQueueRow row = _researchRows[i];
                ProjectLine line = _research[i];
                line.Project = row.Tech;
                line.Fraction = row.Tech.GetFractionComplete();
                line.Running = row.State == ResearchRowState.Researching;
                line.CanMoveUp = row.MoveUpAvailable;
                line.CanMoveDown = row.MoveDownAvailable;
                line.CanWarp = row.State == ResearchRowState.Researching && KCTWarpController.CanWarpTo(row.Tech);
                switch (row.State)
                {
                    case ResearchRowState.Researching: line.Time = RP0DTUtils.GetColonFormattedTime(row.TimeLeft); break;
                    case ResearchRowState.WaitingForPrereq: line.Time = "Waiting for prerequisite"; break;
                    default: line.Time = "est. " + RP0DTUtils.GetColonFormattedTime(row.TimeLeft, row.TimeBefore); break;
                }
                SetRate(line, row.RateMult);
            }
            _researchRate = ResearchWorkRate().ToString("P0");
        }

        private void RefreshCombined()
        {
            _combinedList.Update();
            int n = 0;
            foreach (CombinedProjectRow row in _combinedList.Rows)
            {
                if (row.IsComplete)
                    continue;
                if (_combined.Count == n)
                    _combined.Add(new ProjectLine());
                ProjectLine line = _combined[n++];
                ISpaceCenterProject t = row.Project;
                line.Project = t;
                line.Fraction = t.GetFractionComplete();
                line.Running = row.TimeState == CombinedRowTimeState.Running;
                switch (row.TimeState)
                {
                    case CombinedRowTimeState.Running: line.Time = RP0DTUtils.GetColonFormattedTime(row.TimeLeft); break;
                    case CombinedRowTimeState.WaitingForPrereq: line.Time = "Waiting for prerequisite"; break;
                    case CombinedRowTimeState.SiteReconstructing: line.Time = "Site reconstructing"; break;
                    case CombinedRowTimeState.PartNotPurchased: line.Time = "Part not purchased"; break;
                    default: line.Time = "est. " + RP0DTUtils.GetColonFormattedTime(row.TimeLeft, row.TimeBefore); break;
                }
                if (t is ResearchProject)
                    SetRate(line, row.RateMult);
            }
            if (_combined.Count > n)
                _combined.RemoveRange(n, _combined.Count - n);
        }

        private static void SetRate(ProjectLine line, double mult)
        {
            string band;
            switch (ResearchQueue.GetRateBand(mult))
            {
                case ResearchRateBand.Speculative:
                    line.RateTone = Tone.Bad;
                    band = "Speculative R&D";
                    break;
                case ResearchRateBand.BleedingEdge:
                    line.RateTone = Tone.Warn;
                    band = "Bleeding edge R&D";
                    break;
                case ResearchRateBand.CatchingUp:
                    line.RateTone = Tone.Good;
                    band = "Catching up with competition";
                    break;
                default:
                    line.RateTone = Tone.Caution;
                    band = "State-of-the-art R&D";
                    break;
            }
            line.RateTip = $"{band}\nResearch rate: {mult:F2}x";
        }

        private static void Fit<T>(List<T> lines, int count) where T : new()
        {
            while (lines.Count < count)
                lines.Add(new T());
            if (lines.Count > count)
                lines.RemoveRange(count, lines.Count - count);
        }

        /// <summary>
        /// A number for what the view builds: it changes when a list gains, loses or reorders a row, or a fixed text the view
        /// built changes, so the view is built again.
        /// </summary>
        private int Shape()
        {
            unchecked
            {
                int h = _pages.Count;
                foreach (LCLine l in _lcs)
                {
                    h = h * 31 + l.LC.ID.GetHashCode();
                    h = h * 31 + (l.LC.Name?.GetHashCode() ?? 0);
                    h = h * 31 + (l.LC.IsOperational ? 1 : 0);
                    h = h * 31 + (l.LC.SupportedMassAsPrettyText?.GetHashCode() ?? 0);
                }
                foreach (ProjectLine l in _constructions)
                    h = h * 31 + (l.Project?.GetHashCode() ?? 0);
                foreach (ResearchQueueRow row in _researchRows)
                    h = h * 31 + (row.Tech.techID?.GetHashCode() ?? 0);
                foreach (ProjectLine l in _combined)
                    h = h * 31 + (l.Project?.GetHashCode() ?? 0);
                foreach (WarehouseVesselStatus s in _stored)
                {
                    h = h * 31 + s.Vessel.shipID.GetHashCode();
                    h = h * 31 + (s.Vessel.shipName?.GetHashCode() ?? 0);
                    h = h * 31 + (int)s.State;
                    h = h * 31 + (s.LaunchSite?.GetHashCode() ?? 0);
                    h = h * 31 + (s.LC.IsOperational ? 1 : 0);
                }
                return h;
            }
        }
    }
}
