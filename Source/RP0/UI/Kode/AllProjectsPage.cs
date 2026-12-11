using System.Collections.Generic;
using System.Text;
using KodeKit;
using KodeUI;
using ROUtils;
using TMPro;
using static RP0.Views.RP1View;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// The All projects tab of Space Center Management: every project of every space center sorted by when it finishes, and
    /// the vessels in storage at the active one.
    /// </summary>
    public class AllProjectsPage : SpaceCenterPage
    {
        private const float ListHeight = 300;
        private const float DotWidth = 20;
        private const float ProgressWidth = 90;
        private const float TimeWidth = 150;
        private const float ActionWidth = 30;

        /// <summary>A project row as shown.</summary>
        private class Line
        {
            public ISpaceCenterProject Project;
            public string Time = "";
            public double Fraction;
            public bool Running;
            public Tone RateTone;
            public string RateTip = "";
        }

        private readonly List<Line> _lines = new List<Line>();
        private readonly List<WarehouseVesselStatus> _stored = new List<WarehouseVesselStatus>();
        private readonly LaunchComplexReport _lcReport = new LaunchComplexReport();
        private readonly CombinedProjectList _list = new CombinedProjectList();

        public override string Title => "All projects";

        public override void Build(KodeWindow w, Layout page)
        {
            HeaderRow(page);
            KodeWindow.ScrollList(page, ListHeight, out Layout list, 2);
            foreach (Line line in _lines)
                ProjectRow(w, list, line);
            if (_lines.Count == 0)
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
                LaunchComplexesPage.StateBadge(w, r, s);
                UIButton open = KodeWindow.Button(r, "Show", () => SpaceCenterView.Show(lc, vp.shipID));
                KodeWindow.NameButton(open, "stored.show:" + vp.shipName);
                Tooltips.Add(open.gameObject, "Open its launch complex with this vessel selected: its launch, rollout and options");
            }
            if (_stored.Count == 0)
                Note(w, storage, "No vessels in storage: finished vessels are stored at their launch complex.");
        }

        private void ProjectRow(KodeWindow w, UIObject parent, Line line)
        {
            ISpaceCenterProject t = line.Project;
            string itemName = CombinedProjectList.NameOf(t);
            Layout r = KodeWindow.Row(parent);

            Layout markCell = Cell(r, DotWidth);
            if (t is ResearchProject)
                Tooltips.Add(new RateMark(markCell, line.RateTone).Root.gameObject, () => line.RateTip);

            UIText name = KodeWindow.Label(r, itemName, true);
            name.tmpText.overflowMode = TextOverflowModes.Ellipsis;
            FillLeftover(name.gameObject);
            if (t is ConstructionProject c)
                Tooltips.Add(name.gameObject, () => KCTUtilities.GetConstructionSummary(c, Funds));
            else if (t is Crew.TrainingCourse course)
                Tooltips.Add(name.gameObject, () => Students(course));
            else
                Tooltips.Add(name.gameObject, itemName);

            Pill(w, Cell(r, ProgressWidth, true), () => line.Fraction, () => line.Running);
            UIText time = w.BoundLabel(Cell(r, TimeWidth, true), "est. 000d 00:00:00", () => line.Time);
            time.tmpText.alignment = TextAlignmentOptions.Left;

            Layout act = Cell(r, ActionWidth);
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

        private static void HeaderRow(UIObject parent)
        {
            Layout r = KodeWindow.Row(parent);
            Cell(r, DotWidth);
            KodeWindow.ToneText(KodeWindow.Label(r, "Name", true), Tone.Dim);
            KodeWindow.ToneText(KodeWindow.Label(Cell(r, ProgressWidth), "Progress"), Tone.Dim);
            UIText time = KodeWindow.Label(Cell(r, TimeWidth, true), KCTSettings.Instance.UseDates ? "Completes" : "Time left");
            time.tmpText.alignment = TextAlignmentOptions.Left;
            KodeWindow.ToneText(time, Tone.Dim);
            Cell(r, ActionWidth);
        }

        private static string Students(Crew.TrainingCourse course)
        {
            var sb = new StringBuilder("Astronauts:");
            foreach (ProtoCrewMember pcm in course.Students)
                sb.Append('\n').Append(pcm.displayName);
            return sb.ToString();
        }

        public override void Refresh()
        {
            _list.Update();
            int n = 0;
            foreach (CombinedProjectRow row in _list.Rows)
            {
                if (row.IsComplete)
                    continue;
                if (_lines.Count == n)
                    _lines.Add(new Line());
                Line line = _lines[n++];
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
                    RateMark.Band(row.RateMult, out line.RateTone, out line.RateTip);
            }
            if (_lines.Count > n)
                _lines.RemoveRange(n, _lines.Count - n);

            _stored.Clear();
            foreach (LaunchComplex lc in SpaceCenterManagement.Instance.ActiveSC.LaunchComplexes)
            {
                _lcReport.Update(lc);
                _stored.AddRange(_lcReport.Storage);
            }
        }

        public override int Shape()
        {
            unchecked
            {
                int h = _lines.Count;
                foreach (Line l in _lines)
                    h = h * 31 + (l.Project?.GetHashCode() ?? 0) + (int)l.RateTone;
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
