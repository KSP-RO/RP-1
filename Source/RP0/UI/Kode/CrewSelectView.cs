using System;
using System.Collections.Generic;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using UnityEngine;
using UnityEngine.UI;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// The crew of a crewed vessel about to launch: who takes each seat, with what EVA gear, and the launch itself. A seat's
    /// Add button switches the window to a crew picker for that seat.
    /// </summary>
    public class CrewSelectView : RP1View
    {
        private const float RefreshInterval = 0.25f;
        private const float MaxListHeight = 360;
        private const float StatsWidth = 260;
        private const string SeatTemplate = "Firstname Lastname Kerman, Scientist 5";
        private const float GearWidth = 44;
        private const float ActionWidth = 80;

        private static readonly string[] SortLabels = { "Name", "Type", "Level" };

        private float _nextRefresh;
        private int _builtShape;
        private VesselProject _vessel;
        private readonly List<string[]> _seatTexts = new List<string[]>();
        private bool _canFillTanks, _hasAssignableCrew;

        // the seat the crew picker fills; _pickPart is -1 while the seat list shows
        private int _pickPart = -1, _pickSeat;
        private List<ProtoCrewMember> _pickCrew;

        protected override string Title => Picking ? "Pick Crew" : "Select Crew";
        protected override float MinWidth => 460;
        protected override string AgentName => "RP0.CrewSelect";
        protected override Vector2 DefaultPosition => new Vector2(Screen.width / 2f - 230, Screen.height / 4f);

        /// <summary>Open with the legacy crew windows, while the new UI is on. Closing it cancels the launch.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && (KCT_GUI.GUIStates.ShowShipRoster || KCT_GUI.GUIStates.ShowCrewSelect);
            set
            {
                if (value || !IsOpen)
                    return;
                ClosePicker();
                KCT_GUI.CancelCrewSelect();
            }
        }

        public override bool AvailableInScene =>
            SpaceCenterManagement.Instance != null && SCMSaveSettings.Instance?.Enabled == true && !Milestones.NewspaperUI.IsOpen &&
            SpaceCenterManagement.Instance.LaunchedVessel.IsValid &&
            (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedSceneIsEditor);

        private static LaunchCrewSelection Selection => KCT_GUI.CrewSelection;
        private bool Picking => _pickPart >= 0;

        protected override void BuildContents(KodeWindow w)
        {
            Refresh();
            _builtShape = Shape();
            if (Picking)
                BuildPicker(w, w.Root);
            else
                BuildSeats(w, w.Root);
        }

        // ---- seat list ----

        private void BuildSeats(KodeWindow w, UIObject root)
        {
            Layout top = KodeWindow.Row(root);
            Toggle random = w.CheckBox(top, "Randomize filling", () => KCT_GUI.AssignRandomCrew, v => KCT_GUI.AssignRandomCrew = v, null, "randomize");
            Tooltips.Add(KodeWindow.RowOf(random), "Fill seats with random crew instead of the first ones in the roster");
            KodeWindow.FlexibleSpace(top);
            UIButton fillAll = KodeWindow.Button(top, "Fill all", () => Act(() => Selection.FillAllPods(KCT_GUI.AssignRandomCrew)));
            KodeWindow.NameButton(fillAll, "fillAll");
            UIButton clearAll = KodeWindow.Button(top, "Clear all", () => Act(Selection.RemoveAllCrewFromPods));
            KodeWindow.NameButton(clearAll, "clearAll");

            IReadOnlyList<CrewedPartRow> rows = Selection.Rows;
            ScrollView scroll = KodeWindow.ScrollList(root, MaxListHeight, out Layout list, 2);
            if (rows.Count == 0)
                KodeWindow.Label(list, "This vessel has no seats.");
            else if (Selection.ChutePartAvailable || Selection.JetpackPartAvailable)
                GearHeader(list);
            for (int r = 0; r < rows.Count; r++)
                PartRows(w, list, r);
            FitHeight(scroll, list);

            UIText none = w.Wrap(KodeWindow.Label(root, "No trained crew found for this vessel. Check proficiency and mission training status of your astronauts.", true));
            KodeWindow.ToneText(none, Tone.Warn);
            w.Visible(none, () => !_hasAssignableCrew);

            Layout bottom = KodeWindow.Row(root);
            UIButton launch = KodeWindow.Button(bottom, "Launch", () => Launch(false), ButtonRole.Primary, true);
            KodeWindow.NameButton(launch, "launch");
            UIButton fillLaunch = KodeWindow.Button(bottom, "Fill tanks & launch", () => Launch(true), ButtonRole.Primary, true);
            KodeWindow.NameButton(fillLaunch, "fillTanksAndLaunch");
            w.Visible(fillLaunch.gameObject, () => _canFillTanks);
            UIButton cancel = KodeWindow.Button(bottom, "Cancel", () => IsOpen = false, true);
            KodeWindow.NameButton(cancel, "cancel");
            Tooltips.Add(cancel.gameObject, "Don't launch, back to Space Center Management");
        }

        private void PartRows(KodeWindow w, UIObject list, int r)
        {
            CrewedPartRow row = Selection.Rows[r];
            string id = (r + 1).ToString();

            Layout head = KodeWindow.Row(list);
            KodeWindow.Label(head, $"<b>{row.Part.partInfo.title}</b>", true);
            UIButton fill = KodeWindow.Button(head, "Fill", () => Act(() => Selection.FillPart(RowAt(r), KCT_GUI.AssignRandomCrew)));
            KodeWindow.NameButton(fill, "fill:" + id);
            BindEnabled(w, fill, () => RowAt(r)?.CanFill == true);
            UIButton clear = KodeWindow.Button(head, "Clear", () => Act(() => Selection.ClearPart(RowAt(r))));
            KodeWindow.NameButton(clear, "clear:" + id);

            for (int s = 0; s < row.Part.CrewCapacity; s++)
                Seat(w, list, r, s, $"{id}.{s + 1}");
        }

        private void Seat(KodeWindow w, UIObject list, int r, int s, string id)
        {
            Layout line = KodeWindow.Row(list);
            KodeWindow.ToneText(KodeWindow.Label(line, $"  Seat {s + 1}"), Tone.Dim);
            w.BoundLabel(line, SeatTemplate, () => SeatText(r, s), true);

            if (Selection.ChutePartAvailable)
            {
                Toggle chute = w.SelectBox(Cell(line, GearWidth), () => SeatAt(r, s)?.HasChute == true, v => SetGear(r, s, v, false), "chute:" + id);
                Tooltips.Add(KodeWindow.RowOf(chute), "Include parachute");
                w.Visible(chute, () => SeatAt(r, s) != null);
            }
            if (Selection.JetpackPartAvailable)
            {
                Toggle eva = w.SelectBox(Cell(line, GearWidth), () => SeatAt(r, s)?.HasJetpack == true, v => SetGear(r, s, v, true), "eva:" + id);
                Tooltips.Add(KodeWindow.RowOf(eva), "Include EVA pack");
                w.Visible(eva, () => SeatAt(r, s) != null);
            }

            Layout actions = Cell(line, ActionWidth, true);
            UIButton remove = KodeWindow.Button(actions, "Remove", () => Act(() => Selection.RemoveFromSeat(RowAt(r), s)));
            KodeWindow.NameButton(remove, "remove:" + id);
            w.Visible(remove.gameObject, () => SeatAt(r, s) != null);

            UIButton add = KodeWindow.Button(actions, "Add", () => OpenPicker(r, s));
            KodeWindow.NameButton(add, "add:" + id);
            Tooltips.Add(add.gameObject, "Pick the crew member for this seat");
            w.Visible(add.gameObject, () => RowAt(r)?.CanAdd(s) == true);
        }

        // names the gear columns of the seat rows
        private static void GearHeader(UIObject list)
        {
            Layout head = KodeWindow.Row(list);
            KodeWindow.FlexibleSpace(head);
            if (Selection.ChutePartAvailable)
                KodeWindow.ToneText(KodeWindow.Label(Cell(head, GearWidth), "Chute"), Tone.Dim);
            if (Selection.JetpackPartAvailable)
                KodeWindow.ToneText(KodeWindow.Label(Cell(head, GearWidth), "EVA"), Tone.Dim);
            Cell(head, ActionWidth);
        }

        // shrinks a scroll list to its rows, up to MaxListHeight
        private static void FitHeight(ScrollView scroll, Layout content)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(content.rectTransform);
            scroll.PreferredHeight(Mathf.Min(LayoutUtility.GetPreferredHeight(content.rectTransform) + 2, MaxListHeight));
        }

        private void SetGear(int r, int s, bool on, bool jetpack)
        {
            CrewMemberAssignment seat = SeatAt(r, s);
            if (seat == null)
                return;
            if (jetpack)
                seat.HasJetpack = on;
            else
                seat.HasChute = on;
        }

        private void Launch(bool fillTanks)
        {
            if (KCT_GUI.LaunchWithCrew(fillTanks, out ProtoCrewMember crewInTraining) == LaunchCrewSelection.LaunchResult.CrewInTraining)
            {
                Dialogs.Message(Window?.Root.gameObject, "Cannot launch", $"{crewInTraining.name} is in training and cannot be launched. Remove them from the crew.");
                RefreshSoon();
            }
        }

        // ---- crew picker ----

        private void OpenPicker(int r, int s)
        {
            CrewedPartRow row = RowAt(r);
            if (row == null)
                return;
            _pickCrew = Selection.GetCrewForSeat(row);
            KCT_GUI.CrewSortOrder.Sort(_pickCrew);
            _pickPart = row.PartIndex;
            _pickSeat = s;
            _vessel = SpaceCenterManagement.Instance.LaunchedVessel;
            RequestRebuild();
        }

        private void ClosePicker()
        {
            if (!Picking)
                return;
            _pickPart = -1;
            _pickCrew = null;
            RequestRebuild();
        }

        private void BuildPicker(KodeWindow w, UIObject root)
        {
            CrewedPartRow row = Selection.RowOf(_pickPart);
            KodeWindow.Label(root, $"Seat {_pickSeat + 1} of <b>{row?.Part.partInfo.title}</b>");

            Layout sort = KodeWindow.Row(root);
            KodeWindow.Label(sort, "Sort by");
            w.Segmented(sort, SortLabels, () => (int)KCT_GUI.CrewSortOrder.First, i => Resort(() => KCT_GUI.CrewSortOrder.SetFirst((CrewSortOrder.Key)i)),
                ChoiceStyle.Joined, "Sort by");
            KodeWindow.Label(sort, "then");
            w.Segmented(sort, SortLabels, () => (int)KCT_GUI.CrewSortOrder.Second, i => Resort(() => KCT_GUI.CrewSortOrder.SetSecond((CrewSortOrder.Key)i)),
                ChoiceStyle.Joined, "Then by");

            ScrollView scroll = KodeWindow.ScrollList(root, MaxListHeight, out Layout list, 2);
            if (_pickCrew.Count == 0)
                KodeWindow.Label(list, "No crew can take this seat.");
            foreach (ProtoCrewMember pcm in _pickCrew)
                Naut(w, list, pcm);
            FitHeight(scroll, list);

            Layout bottom = KodeWindow.Row(root);
            KodeWindow.FlexibleSpace(bottom);
            UIButton back = KodeWindow.Button(bottom, "Back", ClosePicker);
            KodeWindow.NameButton(back, "back");
            Tooltips.Add(back.gameObject, "Back to the seats, leave this one empty");
        }

        private void Naut(KodeWindow w, UIObject list, ProtoCrewMember pcm)
        {
            Layout line = KodeWindow.Row(list);
            string text = $"<b>{pcm.name}</b>\n{pcm.experienceTrait.Title}, level {pcm.experienceLevel}";
            UIButton pick = KodeWindow.ListRow(line, text, () => Pick(pcm));
            KodeWindow.NameButton(pick, "naut:" + pcm.name);
            BindEnabled(w, pick, () => Selection.CanAssign(_pickPart, pcm));

            Layout stats = line.Add<Layout>("Stats");
            stats.Vertical().ControlChildSize(true, true).ChildForceExpand(true, false).Spacing(0);
            stats.PreferredWidth(StatsWidth);
            stats.FlexibleLayout(0, -1);
            stats.Finish();
            KodeWindow.PropertyGrid g = w.Properties(stats);
            g.Meter("Courage", new GaugeModel(() => pcm.courage, format: Percent), "100 %");
            g.Meter("Stupidity", new GaugeModel(() => pcm.stupidity, format: Percent), "100 %");
        }

        private static void Percent(CharBuffer b, double v) => b.Append(v * 100, 0).Append(" %");

        private void Resort(Action change)
        {
            change();
            KCT_GUI.CrewSortOrder.Sort(_pickCrew);
            RequestRebuild();
        }

        private void Pick(ProtoCrewMember pcm)
        {
            if (!Selection.CanAssign(_pickPart, pcm))
                return;
            Selection.AssignToSeat(_pickPart, _pickSeat, pcm);
            ClosePicker();
            RefreshSoon();
        }

        // ---- refresh ----

        protected override void BeforeSync()
        {
            if (Time.unscaledTime < _nextRefresh)
                return;
            Refresh();
            if (Picking && (_vessel != SpaceCenterManagement.Instance.LaunchedVessel || Selection.RowOf(_pickPart) == null))
                ClosePicker();
            if (Shape() != _builtShape)
                RequestRebuild();
        }

        private void RefreshSoon() => _nextRefresh = 0;

        private void Act(Action action)
        {
            action();
            RefreshSoon();
        }

        private void Refresh()
        {
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            Selection.Update();
            _canFillTanks = Selection.CanFillTanks;
            _hasAssignableCrew = Selection.HasAssignableCrew;

            IReadOnlyList<CrewedPartRow> rows = Selection.Rows;
            while (_seatTexts.Count < rows.Count)
                _seatTexts.Add(null);
            for (int r = 0; r < rows.Count; r++)
            {
                CrewedPartRow row = rows[r];
                string[] texts = _seatTexts[r];
                if (texts == null || texts.Length != row.Part.CrewCapacity)
                    _seatTexts[r] = texts = new string[row.Part.CrewCapacity];
                for (int s = 0; s < texts.Length; s++)
                {
                    ProtoCrewMember pcm = row.SeatAt(s)?.PCM;
                    texts[s] = pcm == null ? "Empty" : $"{pcm.name}, {pcm.experienceTrait.Title} {pcm.experienceLevel}";
                }
            }
        }

        // the vessel and its crewable parts: a change needs a rebuild
        private int Shape()
        {
            int h = SpaceCenterManagement.Instance.LaunchedVessel?.GetHashCode() ?? 0;
            foreach (CrewedPartRow row in Selection.Rows)
                h = h * 31 + row.PartIndex * 17 + row.Part.CrewCapacity;
            return h;
        }

        private static CrewedPartRow RowAt(int r) => r < Selection.Rows.Count ? Selection.Rows[r] : null;

        private static CrewMemberAssignment SeatAt(int r, int s) => RowAt(r)?.SeatAt(s);

        private string SeatText(int r, int s) => r < _seatTexts.Count && _seatTexts[r] != null && s < _seatTexts[r].Length ? _seatTexts[r][s] : "";
    }
}
