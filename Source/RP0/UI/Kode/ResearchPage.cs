using System;
using System.Collections.Generic;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using ROUtils;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static RP0.Views.RP1View;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// The Research tab of Space Center Management: the research queue on the left, drag to reorder, and the selected tech's
    /// progress and the researchers as tiles on the right.
    /// </summary>
    public class ResearchPage : SpaceCenterPage
    {
        private const float ListHeight = 300;
        private const float RowHeight = 26;

        /// <summary>A tech row as shown.</summary>
        private class Line
        {
            public ResearchProject Tech;
            public ResearchRowState State;
            public string Time = "";
            public double Fraction;
            public bool CanWarp, CanMoveUp, CanMoveDown;
            public Tone RateTone;
            public string RateTip = "";
            public string Band = "";
        }

        /// <summary>A row of the queue, which the list binds to one tech after another.</summary>
        private class Slot
        {
            public Layout Root;
            public Line Line;
            public RateMark Mark;
            public UIButton Name, Options, Cancel;
        }

        // the tech shown on the right, kept for the game session
        private static string _selectedId;

        private readonly List<Line> _lines = new List<Line>();
        private readonly ResearchQueueReport _report = new ResearchQueueReport();
        private readonly ResearchRatePreview _rate = new ResearchRatePreview();
        private readonly ResearchRatePreview _hover = new ResearchRatePreview();
        private readonly AutoHireForm _autoHire = new AutoHireForm(true);
        private Line _selected;
        private HireFireQuote _quote;
        private string _progress = "", _timeLeft = "", _completes = "";
        private string _researchers = "", _efficiency = "", _sciRate = "", _hire = "", _fire = "", _workRate = "", _salaries = "";

        public override string Title => "Research";

        public override int Count => SpaceCenterManagement.Instance.TechList.Count;

        private static bool IsCareer => KSPUtils.CurrentGameIsCareer();

        public override void Build(KodeWindow w, Layout page)
        {
            Layout left = SplitColumns(page, out Layout right);

            Layout head = KodeWindow.Row(left);
            KodeWindow.Header(head, "Research queue", true);
            KodeWindow.FlexibleSpace(head);
            KodeWindow.ToneText(KodeWindow.Label(head, "drag to reorder"), Tone.Dim);

            if (_lines.Count > 0)
                Queue(w, left);
            else
                Note(w, left, "No techs being researched: unlock techs in the R&D building.");
            Legend(w, left);

            if (right == null)
                return;
            KodeWindow.Header(right, "Research properties", true);
            if (_selected != null)
                Properties(w, right, _selected);
            ResearchersTile(w, right);
        }

        // ---- left: the queue ----

        private void Queue(KodeWindow w, UIObject parent)
        {
            var list = new VirtualList<Slot>(w, parent, ListHeight, _lines.Count, content => Row(w, content), s => s.Root.rectTransform, Bind, 2);
            var reorder = new ReorderModel(() => _lines.Count, Move);
            Func<int, string> label = i => i < _lines.Count ? _lines[i].Tech.techName : string.Empty;
            // for the agent bridge: "move <tech> <place>"
            CommitTarget<int> target = w.Target("Research queue", () => _lines.Count, _ => { }, "Research queue", false);
            target.Control = list.View;
            target.Model = new ListEdits { Reorder = reorder, Count = () => _lines.Count, Label = label };
            ListDrag.ForReorder(w, list, reorder, label);
        }

        // a tech stops below its parents and above the techs that need it, so a drop past one moves it only that far
        private void Move(int from, int to)
        {
            if (from < 0 || from >= _lines.Count)
                return;
            ResearchQueue.MoveTo(_lines[from].Tech.techID, to);
            RefreshSoon();
        }

        private Slot Row(KodeWindow w, UIObject parent)
        {
            var slot = new Slot();
            Layout r = slot.Root = KodeWindow.Row(parent);
            LayoutElement le = r.gameObject.GetComponent<LayoutElement>() ?? r.gameObject.AddComponent<LayoutElement>();
            le.minHeight = RowHeight;

            UIText grip = KodeWindow.Label(r, "⁞⁞");
            KodeWindow.ToneText(grip, Tone.Dim);
            Tooltips.Add(grip.gameObject, "Drag the row to change the order of research. A tech can't move above the techs it needs.");
            grip.tmpText.raycastTarget = true;

            slot.Mark = new RateMark(Cell(r, 20), Tone.Warn);
            Tooltips.Add(slot.Mark.Root.gameObject, () => slot.Line?.RateTip ?? string.Empty);

            slot.Name = KodeWindow.ListRow(r, string.Empty, () =>
            {
                if (slot.Line != null)
                    Select(slot.Line.Tech.techID);
            }, out ButtonModel m);
            TMP_Text label = slot.Name.ChildText.tmpText;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            FillLeftover(slot.Name.gameObject);
            Tooltips.Add(slot.Name.gameObject, () => slot.Line?.Tech.techName);
            bool Selected() => slot.Line != null && slot.Line == _selected;
            m.SetSelected(Selected());
            w.AddSync(() => m.SetSelected(Selected()));
            KodeWindow.ContextMenu(slot.Name.gameObject, () => slot.Line?.Tech.techName, () => MenuEntries(slot.Line));

            Pill(w, Cell(r, 90, true), () => slot.Line?.Fraction ?? 0d, () => slot.Line?.State == ResearchRowState.Researching);
            UIText time = w.BoundLabel(Cell(r, 110, true), "Waiting for prereq", () => slot.Line?.Time ?? string.Empty);
            time.tmpText.alignment = TextAlignmentOptions.Right;
            w.ToneText(time, () => slot.Line?.State == ResearchRowState.WaitingForPrereq ? Tone.Warn : Tone.Normal);

            MenubarView bar = w.Menubar(r, out _, "Tech options");
            KeepMenuWidth(bar);
            bar.Add("…", () => MenuEntries(slot.Line));
            slot.Options = bar.Triggers[0];
            Tooltips.Add(slot.Options.gameObject, "More options");

            slot.Cancel = KodeWindow.IconButton(r, Sprites.Cross, () =>
            {
                if (slot.Line != null)
                    AskCancel(slot.Cancel.gameObject, slot.Line.Tech);
            });
            Tooltips.Add(slot.Cancel.gameObject, "Cancel the research of this tech");
            return slot;
        }

        private void Bind(Slot slot, int i)
        {
            slot.Line = i >= 0 && i < _lines.Count ? _lines[i] : null;
            string id = slot.Line?.Tech.techID ?? string.Empty;
            slot.Name.ChildText.tmpText.text = slot.Line?.Tech.techName ?? string.Empty;
            slot.Mark.Set(slot.Line?.RateTone ?? Tone.Warn);
            KodeWindow.NameButton(slot.Name, "tech:" + id);
            KodeWindow.NameButton(slot.Options, "tech.options:" + id);
            KodeWindow.NameButton(slot.Cancel, "tech.cancel:" + id);
        }

        private List<MenuEntry> MenuEntries(Line line)
        {
            var entries = new List<MenuEntry>();
            if (line == null)
                return entries;
            string id = line.Tech.techID;
            entries.Add(Item("Move up", () => line.CanMoveUp, () => ResearchQueue.MoveUp(id, false)));
            entries.Add(Item("Move up as far as possible", () => line.CanMoveUp, () => ResearchQueue.MoveUp(id, true)));
            entries.Add(Item("Move down", () => line.CanMoveDown, () => ResearchQueue.MoveDown(id, false)));
            entries.Add(Item("Move down as far as possible", () => line.CanMoveDown, () => ResearchQueue.MoveDown(id, true)));
            entries.Add(MenuEntry.Separator());
            entries.Add(Item("Warp to", () => line.CanWarp, () => KCTWarpController.Create(line.Tech)));
            return entries;
        }

        private MenuEntry Item(string text, Func<bool> enabled, Action run) =>
            MenuEntry.Item(text, _ =>
            {
                if (!enabled())
                    return;
                run();
                RefreshSoon();
            }, enabled);

        private void AskCancel(GameObject owner, ResearchProject t) =>
            Dialogs.Confirm(owner, "Stop research",
                $"Stop researching {t.techName}? This also cancels the techs that depend on it." + (Crew.CrewHandler.Instance?.GetTrainingCoursesForTech(t.techID) ?? string.Empty),
                "Stop research", () =>
                {
                    ResearchQueue.Cancel(t);
                    RefreshSoon();
                });

        private static void Legend(KodeWindow w, UIObject parent)
        {
            Layout r = KodeWindow.Row(parent);
            LegendItem(r, Tone.Good, "Catching up");
            LegendItem(r, Tone.Warn, "State-of-the-art");
            LegendItem(r, Tone.Caution, "Bleeding edge");
            LegendItem(r, Tone.Bad, "Speculative");
            KodeWindow.FlexibleSpace(r);
        }

        private static void LegendItem(UIObject parent, Tone tone, string text)
        {
            new RateMark(parent, tone);
            KodeWindow.ToneText(KodeWindow.Label(parent, text), Tone.Dim);
        }

        private void Select(string techID)
        {
            if (_selectedId == techID)
                return;
            _selectedId = techID;
            View.RequestRebuild();
        }

        // ---- right: the tiles ----

        private void Properties(KodeWindow w, UIObject parent, Line line)
        {
            ResearchProject t = line.Tech;
            Layout title = KodeWindow.Row(parent);
            BigTitle(title, t.techName);
            Tooltips.Add(new RateMark(title, line.RateTone).Root.gameObject, () => line.RateTip);
            LayoutPanel band = w.Badge(title, line.Band, line.RateTone);
            Tooltips.Add(band.gameObject, () => line.RateTip);

            Layout tiles = KodeWindow.UniformGrid(parent, 2);
            KodeWindow.StatTileHandle progress = w.StatTile(tiles, "Progress", () => _progress, "100.0 %", "Researched");
            Pill(w, progress.Panel, () => line.Fraction, () => line.State == ResearchRowState.Researching);

            KodeWindow.StatTileHandle time = w.StatTile(tiles, "Time left", () => _timeLeft, "est. 000d 00:00:00", null, null, 1.6f);
            KodeWindow.ToneText(w.BoundLabel(time.Panel, () => _completes, true), Tone.Dim);
            UIButton warp = KodeWindow.Button(time.Panel, "Warp to complete", () =>
            {
                if (KCTWarpController.CanWarpTo(t))
                    KCTWarpController.Create(t);
            });
            KodeWindow.NameButton(warp, "tech.warp");
            Tooltips.Add(warp.gameObject, () => WarpTip(t));
            w.Visible(warp.gameObject, () => line.CanWarp);

            UIButton cancel = null;
            cancel = KodeWindow.Button(parent, "Stop research", () => AskCancel(cancel.gameObject, t), ButtonRole.Danger);
            KodeWindow.NameButton(cancel, "tech.stop");
            Tooltips.Add(cancel.gameObject, "Cancel the research of this tech and of the techs that need it, and get their science back");
        }

        private void ResearchersTile(KodeWindow w, UIObject parent)
        {
            KodeWindow.StatTileHandle tile = w.StatTile(parent, "Researchers", () => _researchers, "0,000", "researchers", null, 2f);
            tile.Foot("Efficiency", () => _efficiency, "100.0 %");
            tile.Foot("Research rate", () => _sciRate, "0,000.000 sci/day");
            UIText salaries = tile.Foot("Costs per year", () => _salaries, Funds + "000,000,000");
            salaries.tmpText.raycastTarget = true;
            Tooltips.Add(salaries.gameObject, "Researcher salaries and facilities");

            if (IsCareer)
            {
                StaffStepPicker(w, tile.Panel);

                Layout buttons = KodeWindow.Row(tile.Panel);
                UIButton hire = KodeWindow.Button(buttons, _hire, () =>
                {
                    Staffing.HireStep(true, StaffStep);
                    RefreshSoon();
                }, true);
                KodeWindow.NameButton(hire, "researchers.hire");
                Tooltips.Add(hire.gameObject, () => "Applicants are hired first and cost nothing. Max hires as many as the funds allow.\n" + PreviewTip(_quote.HireAmount));
                BindText(w, hire, () => _hire);
                BindEnabled(w, hire, () => _quote.CanHireStep);

                UIButton fire = KodeWindow.Button(buttons, _fire, () =>
                {
                    Staffing.FireStep(true, StaffStep);
                    RefreshSoon();
                }, ButtonRole.Danger, true);
                KodeWindow.NameButton(fire, "researchers.fire");
                Tooltips.Add(fire.gameObject, () => _quote.CanFireStep ? "Max fires all researchers.\n" + PreviewTip(-_quote.FireDelta) : "Not that many to fire.");
                BindText(w, fire, () => _fire);
                BindEnabled(w, fire, () => _quote.CanFireStep);
            }

            if (_lines.Count > 0)
            {
                Layout rate = KodeWindow.Row(tile.Panel);
                KodeWindow.Label(rate, "Work rate");
                w.Slider(rate, ResearchWorkRate, v =>
                {
                    ResearchQueue.SetWorkRate(v);
                    RefreshSoon();
                }, 0f, 1f, "Research work rate");
                UIText pct = w.BoundLabel(rate, "100 %", () => _workRate);
                pct.tmpText.alignment = TextAlignmentOptions.Right;
            }

            if (IsCareer)
                _autoHire.Build(w, tile.Panel, "RP0.SpaceCenter.AutoHireResearchers", RefreshSoon);
        }

        /// <summary>The research rate and the time left with <paramref name="delta"/> researchers more (or fewer).</summary>
        private string PreviewTip(int delta)
        {
            if (delta == 0)
                return string.Empty;
            _hover.Update(delta);
            string text = $"With {Math.Abs(delta):N0} {(delta > 0 ? "more" : "fewer")}: research rate {ScienceRate(_hover)}";
            if (_hover.CurrentResearch != null)
                text += $"\nTime left {RP0DTUtils.GetColonFormattedTime(_hover.TimeLeft)}";
            return text;
        }

        private static string ScienceRate(ResearchRatePreview p) => p.IsLowRate
            ? $"{p.SciencePerDayWithEfficiency * ResearchRatePreview.DaysPerYear:N3} sci/yr"
            : $"{p.SciencePerDayWithEfficiency:N3} sci/day";

        private static float ResearchWorkRate()
        {
            var techs = SpaceCenterManagement.Instance.TechList;
            return techs.Count > 0 ? (float)techs[0].workRate : 0f;
        }

        // ---- refresh ----

        public override void OnSceneEnd() => _autoHire.Reset();

        public override void Refresh()
        {
            _report.Update();
            IReadOnlyList<ResearchQueueRow> rows = _report.Rows;
            Fit(_lines, rows.Count);
            _selected = null;
            for (int i = 0; i < rows.Count; i++)
            {
                ResearchQueueRow row = rows[i];
                Line line = _lines[i];
                line.Tech = row.Tech;
                line.State = row.State;
                line.Fraction = row.Tech.GetFractionComplete();
                line.CanMoveUp = row.MoveUpAvailable;
                line.CanMoveDown = row.MoveDownAvailable;
                line.CanWarp = row.State == ResearchRowState.Researching && KCTWarpController.CanWarpTo(row.Tech);
                switch (row.State)
                {
                    case ResearchRowState.Researching: line.Time = RP0DTUtils.GetColonFormattedTime(row.TimeLeft); break;
                    case ResearchRowState.WaitingForPrereq: line.Time = "Waiting for prereq"; break;
                    default: line.Time = "est. " + RP0DTUtils.GetColonFormattedTime(row.TimeLeft, row.TimeBefore); break;
                }
                line.Band = RateMark.Band(row.RateMult, out line.RateTone, out line.RateTip);
                if (row.Tech.techID == _selectedId)
                    _selected = line;
            }
            if (_selected == null && _lines.Count > 0)
            {
                _selected = _lines[0];
                _selectedId = _selected.Tech.techID;
            }
            if (_selected != null)
                RefreshSelected(_selected, rows[_lines.IndexOf(_selected)]);

            _rate.Update(0);
            _researchers = SpaceCenterManagement.Instance.Researchers.ToString("N0");
            _efficiency = _rate.Efficiency.ToString("P1");
            _sciRate = ScienceRate(_rate);
            _workRate = ResearchWorkRate().ToString("P0");
            _salaries = MaintenanceHandler.Instance == null ? "-" : Funds + Staffing.ResearcherSalaryPerYear.ToString("N0");
            if (IsCareer)
            {
                _quote = HireFireQuote.Get(true, StaffStep);
                _hire = HireText(_quote);
                _fire = FireText(_quote);
                _autoHire.Refresh(null);
            }
        }

        private void RefreshSelected(Line line, ResearchQueueRow row)
        {
            _progress = line.Fraction.ToString("P1");
            switch (row.State)
            {
                case ResearchRowState.Researching:
                    _timeLeft = DTUtils.GetColonFormattedTime(row.TimeLeft, false, 0d, false, true);
                    _completes = "Completes " + RP0DTUtils.PrintDate(Planetarium.GetUniversalTime() + row.TimeLeft, false);
                    break;
                case ResearchRowState.WaitingForPrereq:
                    _timeLeft = "Waiting";
                    _completes = $"Waiting for {row.Tech.GetBlockingTech()} to be researched";
                    break;
                default:
                    _timeLeft = "est. " + DTUtils.GetColonFormattedTime(row.TimeLeft, false, row.TimeBefore, false, true);
                    _completes = "Estimated, after the techs before it: completes " +
                                 RP0DTUtils.PrintDate(Planetarium.GetUniversalTime() + row.TimeBefore + row.TimeLeft, false);
                    break;
            }
        }

        public override int Shape()
        {
            unchecked
            {
                int h = _lines.Count;
                foreach (Line l in _lines)
                    h = h * 31 + (l.Tech.techID?.GetHashCode() ?? 0);
                h = h * 31 + (_selectedId?.GetHashCode() ?? 0);
                // the band badge and the shapes are built once
                foreach (Line l in _lines)
                    h = h * 31 + (int)l.RateTone;
                return h;
            }
        }
    }
}
