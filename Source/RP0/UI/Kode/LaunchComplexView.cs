using System;
using System.Collections.Generic;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using ROUtils;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// Launch Complex Management: the launch complexes of the active space center as an accordion on the left, with the
    /// open one's integration list, pad work and storage, and its properties, the selected vessel's options and its pads
    /// as tiles on the right.
    /// </summary>
    public class LaunchComplexView : RP1View
    {
        private const float RefreshInterval = 0.5f;
        private const float LeftWidth = 440;
        private const float RightWidth = 420;
        private const float ListHeight = 560;

        private const string RushTooltip = "Rush integration: {0:N1}x rate, {1:N1}x salary cost.";
        private const string NoEfficiencyGain = "\nThe LC does not gain efficiency while rushing.";
        private const string PadEfficiencyTooltip = "LC efficiency increases as the LC is used, proportional to the number of engineers vs the max, and lowers only if the complex is modified. Efficiency will not increase if the LC is rushing.";
        private const string HangarEfficiencyTooltip = "The hangar has no specific efficiency, and instead uses the maximum possible efficiency at your current tech level.";
        private const string InUseTooltip = "Currently in use! No projects can be underway or vessels at pads or airlaunching.";

        /// <summary>A button of a stored vessel's row: what it shows and does, set at each refresh.</summary>
        private class RowAction
        {
            public string Text = "";
            public string Tip = "";
            public bool Shown;
            public bool Enabled;
            public Tone Tone;
            public Action<GameObject> Run;

            public void Clear()
            {
                Shown = false;
                Run = null;
            }

            public void Set(string text, Tone tone, string tip, Action<GameObject> run, bool enabled = true)
            {
                Text = text;
                Tone = tone;
                Tip = tip;
                Run = run;
                Enabled = enabled;
                Shown = true;
            }
        }

        /// <summary>A vessel row as shown.</summary>
        private class VesselLine
        {
            public string Time = "";
            public double Fraction;
            public bool Running;
            public readonly RowAction Primary = new RowAction();
            public readonly RowAction Secondary = new RowAction();
        }

        /// <summary>A reconditioning or repair row as shown.</summary>
        private class WorkLine
        {
            public string Time = "";
            public double Fraction;
            public bool CanWarp;
        }

        /// <summary>A pad row as shown.</summary>
        private class PadLine
        {
            public string Status = "";
            public Tone Tone;
        }

        /// <summary>One launch complex of the list.</summary>
        private class Entry
        {
            public LaunchComplex LC;
            public readonly LaunchComplexReport Report = new LaunchComplexReport();
            public string Summary = "";
        }

        // the launch complex shown on the right and the vessel drawn in its size diagram, kept for the game session
        private static Guid _selectedId;
        private static Guid _vesselId;

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly List<VesselLine> _production = new List<VesselLine>();
        private readonly List<VesselLine> _storage = new List<VesselLine>();
        private readonly List<WorkLine> _reconditionings = new List<WorkLine>();
        private readonly List<WorkLine> _repairs = new List<WorkLine>();
        private readonly List<PadLine> _pads = new List<PadLine>();
        private Entry _selected;
        private int _builtShape;
        private float _nextRefresh;

        private VesselProject _vessel;
        private VesselOptionsStatus _options;
        private Vector2 _vesselSize = new Vector2(float.NaN, float.NaN);
        private double _vesselMass = double.NaN;

        private string _efficiency = "";
        private string _efficiencyLine = "";
        private string _range = "";
        private string _engineers = "";
        private string _unassigned = "";
        private string _applicants = "";
        private string _construction = "";
        private string _constructionTime = "";
        private double _constructionFraction;
        private readonly string[] _upkeep = { "", "", "" };
        private string _hire1 = "";
        private string _hire10 = "";
        private HireFireQuote _quote1, _quote10;

        protected override string Title => "Launch Complex Management";
        protected override float MinWidth => LeftWidth + RightWidth + 24;
        protected override string AgentName => "RP0.LaunchComplexes";
        protected override Vector2 DefaultPosition => new Vector2(200, 100);

        /// <summary>Open with the legacy Launch Complexes window, while the new UI is on.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.GUIStates.ShowLCManagement;
            set => KCT_GUI.GUIStates.ShowLCManagement = value;
        }

        /// <summary>Opens the window on <paramref name="lc"/>, with <paramref name="vesselId"/> selected when it is one of its vessels.</summary>
        public static void Show(LaunchComplex lc, Guid vesselId = default)
        {
            _selectedId = lc.ID;
            _vesselId = vesselId;
            LaunchComplexView view = KodeUIHost.Get<LaunchComplexView>();
            if (view.IsOpen && view.Window != null)
                view.RequestRebuild();
            view.IsOpen = true;
            view.Window?.Behaviour.BringToFront();
        }

        public override bool AvailableInScene =>
            SpaceCenterManagement.Instance?.ActiveSC != null && SCMSaveSettings.Instance?.Enabled == true && !Milestones.NewspaperUI.IsOpen &&
            (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedSceneIsEditor || HighLogic.LoadedSceneIsFlight ||
             HighLogic.LoadedScene == GameScenes.TRACKSTATION);

        private static bool IsCareer => KSPUtils.CurrentGameIsCareer();

        protected override void BuildContents(KodeWindow w)
        {
            Refresh();
            _builtShape = Shape();

            Layout columns = Columns(w.Root);
            Layout left = Column(columns, LeftWidth);
            Layout right = Column(columns, RightWidth);

            Layout head = KodeWindow.Row(left);
            KodeWindow.Header(head, "Launch complexes", true);
            KodeWindow.FlexibleSpace(head);
            UIButton newLC = KodeWindow.Button(head, "New LC", () =>
            {
                // this window gives the New Launch Complex window the screen and comes back when it closes
                KCT_GUI.OpenNewLC(true);
            });
            KodeWindow.NameButton(newLC, "newLC");
            Tooltips.Add(newLC.gameObject, "Design and build a new launch complex");

            KodeWindow.ScrollList(left, ListHeight, out Layout list, 4);
            KodeWindow.AccordionGroup accordion = w.Accordion(list, "Launch complexes", out AccordionModel model);
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry e = _entries[i];
                accordion.Section(e.LC.Name, "RP0.LC/" + e.LC.ID, e == _selected, body => LCBody(w, body, e), () => e.Summary);
            }
            // the selected complex is the open one, whatever the sections remember
            model.Open(_entries.IndexOf(_selected), ChangeSource.Program);
            model.ValueChanged += c =>
            {
                if (c.New >= 0 && c.New < _entries.Count)
                    Select(_entries[c.New]);
            };

            KodeWindow.Header(right, "Launch complex properties", true);
            if (_selected != null)
                Properties(w, right, _selected);
        }

        // ---- left: the open complex's lists ----

        private void LCBody(KodeWindow w, UIObject parent, Entry e)
        {
            // a section opened by the player is built before the window is built again for it: only the selected one has rows
            if (e != _selected)
                return;
            LaunchComplex lc = e.LC;
            LaunchComplexReport report = e.Report;

            if (!lc.IsOperational)
            {
                LayoutPanel box = KodeWindow.Box(parent);
                KodeWindow.Header(box, report.Construction != null ? "Under construction" : "Not operational", true);
                if (report.Construction != null)
                {
                    Layout r = KodeWindow.Row(box);
                    KodeWindow.Label(r, report.Construction.GetItemName(), true);
                    Pill(w, r, () => _constructionFraction, () => true);
                    KodeWindow.ToneText(w.BoundLabel(r, "000d 00:00:00", () => _constructionTime), Tone.Dim);
                    Note(w, box, "Work rate and cancel are in the Space Center Management window.");
                }
                return;
            }

            LayoutPanel production = KodeWindow.Box(parent);
            Layout head = KodeWindow.Row(production);
            KodeWindow.Header(head, $"Production ({report.Integration.Rows.Count})", true);
            KodeWindow.FlexibleSpace(head);
            if (lc.LCType == LaunchComplexType.Pad)
                KodeWindow.ToneText(w.BoundLabel(head, "100.0 % efficiency", () => _efficiencyLine), Tone.Dim);
            Toggle rush = w.Toggle(head, "Rush", () => lc.IsRushing, lc.SetRushing, () => lc.IsRushing ? Tone.Caution : Tone.Normal);
            Tooltips.Add(KodeWindow.RowOf(rush), string.Format(RushTooltip, Database.SettingsSC.RushRateMult, Database.SettingsSC.RushSalaryMult) +
                (lc.LCType == LaunchComplexType.Pad ? NoEfficiencyGain : string.Empty));

            IReadOnlyList<IntegrationRow> rows = report.Integration.Rows;
            for (int i = 0; i < rows.Count; i++)
                ProductionRow(w, production, lc, rows[i], _production[i]);
            if (rows.Count == 0)
                Note(w, production, $"No vessels integrating: go to the {(lc.LCType == LaunchComplexType.Hangar ? "SPH" : "VAB")} to add one.");

            if (report.Reconditionings.Count + report.Repairs.Count > 0)
            {
                LayoutPanel work = KodeWindow.Box(parent);
                KodeWindow.Header(work, $"Pad work ({report.Reconditionings.Count + report.Repairs.Count})", true);
                for (int i = 0; i < report.Reconditionings.Count; i++)
                {
                    ReconRolloutProject recon = report.Reconditionings[i];
                    WorkRow(w, work, recon, "Reconditioning: " + recon.launchPadID, "recon:" + recon.launchPadID, _reconditionings[i], null);
                }
                for (int i = 0; i < report.Repairs.Count; i++)
                {
                    VesselRepairProject repair = report.Repairs[i];
                    WorkRow(w, work, repair, "Repair: " + repair.shipName, "repair:" + repair.shipName, _repairs[i], owner =>
                        Dialogs.Confirm(owner, "Cancel repair", $"Cancel the repair of {repair.shipName}?", "Cancel repair", () =>
                        {
                            lc.CancelVesselRepair(repair);
                            RefreshSoon();
                        }));
                }
            }

            LayoutPanel storage = KodeWindow.Box(parent);
            KodeWindow.Header(storage, $"Storage ({report.Storage.Count})", true);
            for (int i = 0; i < report.Storage.Count; i++)
                StorageRow(w, storage, report.Storage[i], _storage[i]);
            if (report.Storage.Count == 0)
                Note(w, storage, "No vessels in storage: finished vessels are stored here.");
        }

        private void ProductionRow(KodeWindow w, UIObject parent, LaunchComplex lc, IntegrationRow row, VesselLine line)
        {
            Layout r = KodeWindow.Row(parent);
            int index = row.Index;
            VesselProject vessel = row.Vessel;
            UIButton up = KodeWindow.IconButton(r, Sprites.ChevronUp, () => lc.MoveUpInBuildList(vessel, false));
            KodeWindow.NameButton(up, $"up:{index}:{row.Vessel.shipName}");
            Tooltips.Add(up.gameObject, "Move up in the integration list");
            up.interactable = row.CanMoveUp;
            UIButton down = KodeWindow.IconButton(r, Sprites.ChevronDown, () => lc.MoveDownInBuildList(vessel, false));
            KodeWindow.NameButton(down, $"down:{index}:{row.Vessel.shipName}");
            Tooltips.Add(down.gameObject, "Move down in the integration list");
            down.interactable = row.CanMoveDown;
            VesselName(w, r, row.Vessel);
            Pill(w, r, () => line.Fraction, () => line.Running);
            UIText t = w.BoundLabel(r, "est. 000d 00:00:00", () => line.Time);
            t.tmpText.alignment = TextAlignmentOptions.Right;
        }

        private void WorkRow(KodeWindow w, UIObject parent, ISpaceCenterProject project, string text, string name, WorkLine line, Action<GameObject> cancel)
        {
            Layout r = KodeWindow.Row(parent);
            // when the row is short of room the text is cut with an ellipsis; the Warp to button keeps its width
            UIText label = KodeWindow.Label(r, text, true);
            label.tmpText.overflowMode = TextOverflowModes.Ellipsis;
            Tooltips.Add(label.gameObject, text);
            Pill(w, r, () => line.Fraction, () => true);
            UIText t = w.BoundLabel(r, "000d 00:00:00", () => line.Time);
            t.tmpText.alignment = TextAlignmentOptions.Right;

            UIButton warp = KodeWindow.Button(r, "Warp to", () =>
            {
                if (KCTWarpController.CanWarpTo(project))
                    KCTWarpController.Create(project);
            });
            KodeWindow.NameButton(warp, "warp:" + name);
            KeepWidth(warp);
            Tooltips.Add(warp.gameObject, () => WarpTip(project));
            w.Visible(warp.gameObject, () => line.CanWarp);

            if (cancel != null)
            {
                UIButton x = null;
                x = KodeWindow.IconButton(r, Sprites.Cross, () => cancel(x.gameObject));
                KodeWindow.NameButton(x, "cancel:" + name);
                Tooltips.Add(x.gameObject, "Cancel this repair");
            }
        }

        private void StorageRow(KodeWindow w, UIObject parent, WarehouseVesselStatus status, VesselLine line)
        {
            Layout r = KodeWindow.Row(parent);
            VesselName(w, r, status.Vessel);
            StateBadge(w, r, status);
            ActionButton(w, r, line.Primary, "act:" + status.Vessel.shipName);
            ActionButton(w, r, line.Secondary, "act2:" + status.Vessel.shipName);

            UIText info = w.BoundLabel(parent, "Rollout " + Funds + "000,000 · 000d 00:00:00", () => line.Time);
            info.tmpText.alignment = TextAlignmentOptions.Left;
            KodeWindow.ToneText(info, Tone.Dim);
            w.Visible(info, () => line.Time.Length > 0);
        }

        private static void ActionButton(KodeWindow w, UIObject parent, RowAction a, string name)
        {
            UIButton b = null;
            b = KodeWindow.Button(parent, a.Text, () => a.Run?.Invoke(b.gameObject));
            KodeWindow.NameButton(b, name);
            BindText(w, b, () => a.Text);
            BindEnabled(w, b, () => a.Enabled);
            w.Visible(b.gameObject, () => a.Shown);
            w.ToneText(b.ChildText.tmpText, () => a.Tone, true);
            Tooltips.Add(b.gameObject, () => a.Tip);
        }

        /// <summary>The vessel's name as a list row: a click selects it for the size diagram and the vessel options.</summary>
        private void VesselName(KodeWindow w, UIObject parent, VesselProject vp)
        {
            Guid id = vp.shipID;
            UIButton b = KodeWindow.ListRow(parent, vp.shipName, () => SelectVessel(id), out ButtonModel m);
            KodeWindow.NameButton(b, "vessel:" + vp.shipName);
            Tooltips.Add(b.gameObject, "Select this vessel: its size and options are on the right");
            m.SetSelected(id == _vesselId);
            w.AddSync(() => m.SetSelected(id == _vesselId));
        }

        internal static void StateBadge(KodeWindow w, UIObject parent, WarehouseVesselStatus status)
        {
            if (!status.LC.IsOperational)
            {
                w.Badge(parent, "Site reconstructing", Tone.Bad);
                return;
            }
            switch (status.State)
            {
                case WarehouseVesselState.InStorage: w.Badge(parent, "In storage", Tone.Caution); break;
                case WarehouseVesselState.RollingOut: w.Badge(parent, "Rolling out", Tone.Warn); break;
                case WarehouseVesselState.AtPad: w.Badge(parent, "At " + status.LaunchSite, Tone.Good); break;
                case WarehouseVesselState.RollingBack: w.Badge(parent, "Rolling back", Tone.Warn); break;
                case WarehouseVesselState.Recovering: w.Badge(parent, "Recovering", Tone.Bad); break;
                case WarehouseVesselState.AirlaunchPrep: w.Badge(parent, status.AirlaunchPrep.GetItemName(), Tone.Warn); break;
                case WarehouseVesselState.AirlaunchReady: w.Badge(parent, "Ready", Tone.Good); break;
            }
        }

        // ---- right: the tiles ----

        private void Properties(KodeWindow w, UIObject parent, Entry e)
        {
            LaunchComplex lc = e.LC;
            bool pad = lc.LCType == LaunchComplexType.Pad;

            Layout title = KodeWindow.Row(parent);
            UIText name = KodeWindow.Label(title, lc.Name);
            KodeWindow.Styled(name.gameObject, th => name.tmpText.fontSize = Mathf.Round(th.FontSize * 1.6f));
            if (pad)
            {
                w.Badge(title, lc.SupportedMassAsPrettyText, Tone.Normal);
                w.Badge(title, lc.IsHumanRated ? "Human-rated" : "Not human-rated", lc.IsHumanRated ? Tone.Good : Tone.Dim);
            }
            w.Visible(w.Badge(title, "Rushing", Tone.Caution).gameObject, () => lc.IsRushing);

            LCActionsRow(w, parent, lc);

            Layout tiles = KodeWindow.UniformGrid(parent, 2);
            SizeTile(w, tiles, lc);
            if (lc.IsOperational)
                EfficiencyTile(w, tiles, lc);
            else
                ConstructionTile(w, tiles, e);

            VesselTile(w, parent);
            if (lc.IsOperational)
                EngineersTile(w, parent, lc);
            UpkeepTile(w, parent, lc);
            if (pad)
                PadsTile(w, parent, e);
        }

        private void LCActionsRow(KodeWindow w, UIObject parent, LaunchComplex lc)
        {
            LCSpaceCenter ksc = lc.KSC;
            Layout r = KodeWindow.Row(parent);

            UIButton up = KodeWindow.IconButton(r, Sprites.ChevronUp, () => ksc.MoveLaunchComplex(lc, -1));
            KodeWindow.NameButton(up, "lc.up");
            Tooltips.Add(up.gameObject, "Move up in the list of launch complexes");
            BindEnabled(w, up, () => ksc.CanMoveLaunchComplexUp(lc));
            UIButton down = KodeWindow.IconButton(r, Sprites.ChevronDown, () => ksc.MoveLaunchComplex(lc, 1));
            KodeWindow.NameButton(down, "lc.down");
            Tooltips.Add(down.gameObject, "Move down in the list of launch complexes");
            BindEnabled(w, down, () => ksc.CanMoveLaunchComplexDown(lc));

            UIButton rename = null;
            rename = KodeWindow.Button(r, "Rename", () => Dialogs.Prompt(rename.gameObject, "Rename launch complex", null, lc.Name,
                LCActions.IsValidName, "Rename", lc.Rename));
            KodeWindow.NameButton(rename, "lc.rename");
            Tooltips.Add(rename.gameObject, "Rename this launch complex");

            if (LCActions.CanManagePads(lc))
            {
                UIButton newPad = null;
                newPad = KodeWindow.Button(r, "New pad", () => NewPadDialog(newPad.gameObject, lc));
                KodeWindow.NameButton(newPad, "lc.newPad");
                Tooltips.Add(newPad.gameObject, "Build an additional launch pad for this launch complex");
            }

            UIButton modify = KodeWindow.Button(r, "Modify", () =>
            {
                // this window gives the Modify Launch Complex window the screen and comes back when it closes. Without a
                // vessel in the editor it doesn't open, and a popup asks for one instead.
                KCT_GUI.OpenModifyLC(true);
            });
            KodeWindow.NameButton(modify, "lc.modify");
            Tooltips.Add(modify.gameObject, () => $"Modify the {(lc.LCType == LaunchComplexType.Pad ? "launch complex" : "hangar")} to support the vessel in the editor, keeping existing support where possible." +
                (lc.CanModifyButton ? string.Empty : "\n\nCurrently in use! Only modifications that leave any in-progress vessels capable of being serviced by this complex will be permitted."));
            w.Visible(modify.gameObject, () => EditorIntegration.CanModifyLC(lc));

            KodeWindow.FlexibleSpace(r);

            if (LCActions.CanManagePads(lc))
            {
                UIButton dismantle = null;
                dismantle = KodeWindow.Button(r, "Dismantle", () => Dialogs.Confirm(dismantle.gameObject, "Dismantle launch complex",
                    $"Dismantle {lc.Name} and its pads? This cannot be undone.", "Dismantle", () => DismantleLC(lc)), ButtonRole.Danger);
                KodeWindow.NameButton(dismantle, "lc.dismantle");
                Tooltips.Add(dismantle.gameObject, () => lc.CanDismantle ? "Dismantle this launch complex" : InUseTooltip);
                BindEnabled(w, dismantle, () => lc.CanDismantle);
            }
        }

        private void SizeTile(KodeWindow w, UIObject parent, LaunchComplex lc)
        {
            LayoutPanel tile = KodeWindow.Box(parent);
            KodeWindow.ToneText(KodeWindow.Label(tile, lc.LCType == LaunchComplexType.Hangar ? "Size (seen from above)" : "Size"), Tone.Dim);
            var model = new EnvelopeModel(() => lc.DiagramLimits.y, () => lc.DiagramLimits.x, () => lc.MassMax,
                () => _vesselSize.y, () => _vesselSize.x, () => _vesselMass) { Label = lc.Name };
            w.Envelope(tile, model, 150);
            w.AddSync(() => model.Label = _vessel != null ? _vessel.shipName : lc.Name);
            KodeWindow.ToneText(w.BoundLabel(tile, () => _vessel != null ? _vessel.shipName : "No vessel to show", true), Tone.Dim);
        }

        private void EfficiencyTile(KodeWindow w, UIObject parent, LaunchComplex lc)
        {
            bool pad = lc.LCType == LaunchComplexType.Pad;
            KodeWindow.StatTileHandle tile = w.StatTile(parent, "Efficiency", () => _efficiency, "100.0 %");
            tile.Value.raycastTarget = true;
            Tooltips.Add(tile.Value.gameObject, pad ? PadEfficiencyTooltip : HangarEfficiencyTooltip);
            if (pad)
            {
                var range = new GaugeModel(() => lc.Efficiency, () => 0d, () => 1d,
                    () => LCEfficiency.MinEfficiency, () => LCEfficiency.MaxEfficiency, null,
                    (b, v) => b.Append(v * 100, 1).Append(" %"));
                w.Meter(tile.Panel, "Range", range, "100.0 %");
                tile.Foot("Range (tech)", () => _range, "100 %–100 %");
                tile.Foot("Efficiency gain", () => lc.IsRushing ? "Frozen" : "Gaining", "Gaining",
                    () => lc.IsRushing ? Tone.Caution : Tone.Good);
            }
            else
            {
                Note(w, tile.Panel, "The hangar uses the maximum efficiency of your tech level.");
            }
        }

        private void ConstructionTile(KodeWindow w, UIObject parent, Entry e)
        {
            if (e.Report.Construction == null)
            {
                LayoutPanel box = KodeWindow.Box(parent);
                KodeWindow.ToneText(KodeWindow.Label(box, "Construction"), Tone.Dim);
                Note(w, box, "Not operational.");
                return;
            }
            KodeWindow.StatTileHandle tile = w.StatTile(parent, "Construction", () => _construction, "100.0 %", "Complete");
            tile.Foot(KCTSettings.Instance.UseDates ? "Completes" : "Time left", () => _constructionTime, "000d 00:00:00");
        }

        /// <summary>The options of the selected vessel, as the legacy Options window has them.</summary>
        private void VesselTile(KodeWindow w, UIObject parent)
        {
            LayoutPanel tile = KodeWindow.Box(parent);
            Layout head = KodeWindow.Row(tile);
            KodeWindow.ToneText(KodeWindow.Label(head, "Vessel"), Tone.Dim);
            w.BoundLabel(head, () => _vessel != null ? _vessel.shipName : "No vessel selected", true);

            Layout grid = KodeWindow.UniformGrid(tile, 4);
            VesselButton(w, grid, "Edit", "edit", "Open the vessel in its editor to change it", o => o.CanEdit, (vp, _) => KCTUtilities.StartVesselEdit(vp));
            VesselButton(w, grid, "Rename", "rename", "Rename the vessel", o => o.CanRename, (vp, owner) =>
                Dialogs.Prompt(owner, "Rename vessel", null, vp.shipName, LCActions.IsValidName, "Rename", s => LCActions.RenameVessel(vp.shipID, s)));
            VesselButton(w, grid, "Duplicate", "duplicate", "Add a copy of the vessel to the integration list", o => o.CanDuplicate, (vp, _) => KCTUtilities.DuplicateVessel(vp));
            VesselButton(w, grid, "Add to plans", "plans", "Add a copy of the vessel to the plans", o => o.CanAddToPlans, (vp, _) => VesselPlans.Add(vp.CreateCopy()));
            VesselButton(w, grid, "Move to top", "top", "Move the vessel to the top of the integration list", o => o.CanMoveToTop, (vp, _) => vp.LC.MoveToTopOfBuildList(vp));
            UIButton warp = VesselButton(w, grid, "Warp to", "warp", null, o => o.CanWarpTo, (vp, _) => KCTWarpController.Create(vp));
            Tooltips.Add(warp.gameObject, () => _options?.CanWarpTo == true ? WarpTip(_vessel) : "Warp to the end of the vessel's integration");
            VesselButton(w, grid, "Launch site", "site", "Choose the launch site of the plane", o => o.CanSelectLaunchSite, (vp, owner) =>
                PickLaunchSite(owner, KCTUtilities.GetLaunchSites(false), vp.launchSite, s => vp.launchSite = s));
            VesselButton(w, grid, "Scrap", "scrap", "Scrap the vessel and get its cost back", o => o.CanScrap, (vp, owner) =>
                Dialogs.Confirm(owner, "Scrap vessel",
                    $"Scrap {vp.shipName}? You will regain {KCTUtilities.GetScrapRefund(vp).GetCostLineOverride(false, false)}.", "Scrap", () =>
                    {
                        KCTUtilities.ScrapVessel(vp);
                        RefreshSoon();
                    }), ButtonRole.Danger);
        }

        private UIButton VesselButton(KodeWindow w, UIObject parent, string text, string name, string tip, Func<VesselOptionsStatus, bool> available,
            Action<VesselProject, GameObject> run, ButtonRole role = ButtonRole.Normal)
        {
            UIButton b = null;
            b = KodeWindow.Button(parent, text, () =>
            {
                VesselProject vp = _vessel;
                if (vp == null || _options == null || !available(_options))
                    return;
                run(vp, b.gameObject);
                RefreshSoon();
            }, role, true);
            KodeWindow.NameButton(b, "vessel." + name);
            if (tip != null)
                Tooltips.Add(b.gameObject, tip);
            BindEnabled(w, b, () => _options != null && available(_options));
            return b;
        }

        private void EngineersTile(KodeWindow w, UIObject parent, LaunchComplex lc)
        {
            KodeWindow.StatTileHandle tile = w.StatTile(parent, "Engineers", () => _engineers, "0,000 / 0,000", "engineers assigned", null, 2f);
            tile.Foot("Unassigned", () => _unassigned, "0,000");
            if (IsCareer)
                tile.Foot("Applicants (hired free)", () => _applicants, "0,000");

            Layout assign = KodeWindow.Row(tile.Panel);
            UIButton minus = KodeWindow.Button(assign, "-1", () => Staffing.UnassignStep(lc, 1));
            KodeWindow.NameButton(minus, "unassign1");
            Tooltips.Add(minus.gameObject, "Take one engineer off this LC");
            BindEnabled(w, minus, () => Staffing.GetUnassignAmount(lc, 1) > 0);
            w.Slider(assign, () => lc.Engineers, v => Staffing.SetAssigned(lc, Mathf.RoundToInt(v)), 0, lc.MaxEngineers, "Engineers assigned");
            UIButton plus = KodeWindow.Button(assign, "+1", () => Staffing.AssignStep(lc, 1));
            KodeWindow.NameButton(plus, "assign1");
            Tooltips.Add(plus.gameObject, "Assign one unassigned engineer to this LC");
            BindEnabled(w, plus, () => Staffing.GetAssignAmount(lc, 1) > 0);

            if (IsCareer)
            {
                Layout hire = KodeWindow.Row(tile.Panel);
                HireButton(w, hire, 1, () => _hire1, () => _quote1.CanAffordHire);
                HireButton(w, hire, 10, () => _hire10, () => _quote10.CanAffordHire);
                FireButton(w, hire, 1, () => _quote1.CanFire);
                FireButton(w, hire, 10, () => _quote10.CanFire);
            }
            Note(w, tile.Panel, "Vessels integrate faster with more engineers. Hired engineers join the unassigned pool, and only unassigned ones can be fired.");
            UIButton staffing = KodeWindow.Button(tile.Panel, "Staffing", () => KCT_GUI.OpenStaffing(lc));
            KodeWindow.NameButton(staffing, "staffing");
            Tooltips.Add(staffing.gameObject, "Hire, fire and assign in larger steps, see the rates and set up auto hire");
        }

        private void HireButton(KodeWindow w, UIObject parent, int amount, Func<string> text, Func<bool> enabled)
        {
            UIButton b = KodeWindow.Button(parent, text(), () => Staffing.HireStep(false, amount), true);
            KodeWindow.NameButton(b, "hire" + amount);
            Tooltips.Add(b.gameObject, "Applicants are hired first and cost nothing.");
            BindText(w, b, text);
            BindEnabled(w, b, enabled);
        }

        private void FireButton(KodeWindow w, UIObject parent, int amount, Func<bool> enabled)
        {
            UIButton b = KodeWindow.Button(parent, $"Fire {amount}", () => Staffing.FireStep(false, amount), ButtonRole.Danger, true);
            KodeWindow.NameButton(b, "fire" + amount);
            Tooltips.Add(b.gameObject, "Fires unassigned engineers of this space center.");
            BindEnabled(w, b, enabled);
        }

        private void UpkeepTile(KodeWindow w, UIObject parent, LaunchComplex lc)
        {
            KodeWindow.StatTileHandle tile = w.StatTile(parent, "Operating costs", () => _upkeep[0], "(000,000.0)", "per day", null, 2f);
            tile.Foot("per month", () => _upkeep[1], "(0,000,000)");
            tile.Foot("per year", () => _upkeep[2], "(00,000,000)");
            Note(w, tile.Panel, lc.IsOperational ? "LC upkeep, without salaries." : "Upkeep grows with the construction.");
        }

        private void PadsTile(KodeWindow w, UIObject parent, Entry e)
        {
            LaunchComplex lc = e.LC;
            LayoutPanel tile = KodeWindow.Box(parent);
            KodeWindow.ToneText(KodeWindow.Label(tile, $"Launch pads ({e.Report.Pads.Count})"), Tone.Dim);
            for (int i = 0; i < e.Report.Pads.Count; i++)
            {
                LCLaunchPad pad = e.Report.Pads[i].Pad;
                PadLine line = _pads[i];
                Layout r = KodeWindow.Row(tile);
                UIText name = KodeWindow.Label(r, pad.HasCustomLaunchSite ? $"{pad.name} ({pad.launchSiteName})" : pad.name, true);
                if (pad.HasCustomLaunchSite)
                    Tooltips.Add(name.gameObject, "Launch site " + pad.launchSiteName);
                UIText status = w.BoundLabel(r, "Building 100.0 % · 000d 00:00:00", () => line.Status);
                status.tmpText.alignment = TextAlignmentOptions.Right;
                w.ToneText(status, () => line.Tone);

                UIButton rename = null;
                rename = KodeWindow.IconButton(r, Sprites.Edit, () => Dialogs.Prompt(rename.gameObject, "Rename launch pad", null, pad.name,
                    s => LCActions.IsValidPadRename(lc, pad, s), "Rename", pad.Rename));
                KodeWindow.NameButton(rename, "pad.rename:" + pad.name);
                Tooltips.Add(rename.gameObject, "Rename this launch pad");

                if (LCActions.CanPickPadSite)
                {
                    UIButton site = null;
                    site = KodeWindow.Button(r, "Site", () =>
                        PickLaunchSite(site.gameObject, KCTUtilities.GetLaunchSites(true), pad.launchSiteName, s => pad.launchSiteName = s));
                    KodeWindow.NameButton(site, "pad.site:" + pad.name);
                    Tooltips.Add(site.gameObject, "Choose the launch site this pad stands for");
                }

                UIButton dismantle = null;
                dismantle = KodeWindow.IconButton(r, Sprites.Cross, () => Dialogs.Confirm(dismantle.gameObject, "Dismantle launch pad",
                    $"Dismantle {pad.name}? This cannot be undone.", "Dismantle", () => DismantlePad(lc, pad)));
                KodeWindow.NameButton(dismantle, "pad.dismantle:" + pad.name);
                Tooltips.Add(dismantle.gameObject, "Permanently dismantle this pad");
                w.Visible(dismantle.gameObject, () => lc.CanDismantlePad(pad));
            }
            if (e.Report.Pads.Count == 0)
                Note(w, tile, "The first pad is built with the complex.");
        }

        // ---- actions ----

        private void NewPadDialog(GameObject owner, LaunchComplex lc)
        {
            NewPadQuote q = LCActions.GetNewPadQuote(lc);
            LCData stats = q.Stats;
            string message = $"Tonnage: {stats.MassMin:N0}–{stats.massMax:N0} t\n" +
                             $"Size limits: {LaunchComplex.SupportedSizeAsPrettyTextCalc(stats.sizeMax)}\n" +
                             $"Human-rated: {(stats.isHumanRated ? "yes" : "no")}";
            if (q.Cost > 0)
                message += $"\nCost: {Funds}{q.ModifiedCost:N0}\nEst. construction time: {RP0DTUtils.PrintDateDelta(q.BuildTime, includeTime: false)}";
            Dialogs.Prompt(owner, "New launch pad", message, $"LaunchPad {lc.LaunchPads.Count + 1}", s => LCActions.IsValidNewPadName(lc, s), "Build", s =>
            {
                LCActions.BuildPad(lc, s);
                RefreshSoon();
            });
        }

        private void DismantleLC(LaunchComplex lc)
        {
            string msg = null;
            switch (LCActions.DismantleLC(lc, out LCLaunchPad failedPad, out string err))
            {
                case LCActions.DismantleResult.IsHangar: msg = "the hangar can't be dismantled."; break;
                case LCActions.DismantleResult.InUse: msg = "the launch complex is in use."; break;
                case LCActions.DismantleResult.VesselWaitingOnPad: msg = "a vessel is waiting on a launch pad."; break;
                case LCActions.DismantleResult.LCUnderConstruction: msg = "the launch complex is under construction. Cancel the construction first."; break;
                case LCActions.DismantleResult.PadUnderConstruction: msg = "a pad is under construction. Cancel its construction first."; break;
                case LCActions.DismantleResult.PadNotDismantled: msg = $"pad {failedPad.name} can't be dismantled: {err}."; break;
            }
            if (msg != null)
                Refuse("Cannot dismantle", msg);
            RefreshSoon();
        }

        private void DismantlePad(LaunchComplex lc, LCLaunchPad pad)
        {
            switch (LCActions.DismantlePad(lc, pad, out string err))
            {
                case LCActions.DismantleResult.LastPad: Refuse("Cannot dismantle", "the launch complex's last pad can't be dismantled."); break;
                case LCActions.DismantleResult.PadNotDismantled: Refuse("Cannot dismantle", $"{err}."); break;
            }
            RefreshSoon();
        }

        private void Rollout(GameObject owner, WarehouseVesselStatus s)
        {
            switch (s.StartRollout(out List<LCLaunchPad> freePads, out Vessel waiting))
            {
                case RolloutResult.ChoosePad:
                    var names = new List<string>(freePads.Count);
                    foreach (LCLaunchPad p in freePads)
                        names.Add(p.name);
                    Choose(owner, "Roll out", "Select a launch pad to roll out to:", names, 0, "Roll out", i =>
                    {
                        if (s.RolloutToPad(freePads[i], out Vessel padVessel) == RolloutResult.PadOccupied)
                            Refuse("Cannot roll out", $"{padVessel.vesselName} is already waiting on the launch pad.");
                        RefreshSoon();
                    });
                    break;
                case RolloutResult.PadOccupied: Refuse("Cannot roll out", $"{waiting.vesselName} is already waiting on the launch pad."); break;
                case RolloutResult.FailedFacilityChecks: Refuse("Cannot roll out", FailedChecks(s.FailedFacilityChecks, string.Empty)); break;
                case RolloutResult.PadDestroyed: Refuse("Cannot roll out", "repair the launch pad first."); break;
                case RolloutResult.PadReconditioning: Refuse("Cannot roll out", "finish reconditioning at least one pad first."); break;
                case RolloutResult.PadsBusy: Refuse("Cannot roll out", "all pads are in use by other vessels."); break;
            }
            RefreshSoon();
        }

        private void LaunchFromPad(WarehouseVesselStatus s)
        {
            if (!s.GetPadLaunchState(out LCLaunchPad pad).CanTryLaunch())
                return;
            switch (s.PrepareRocketLaunch(pad, out List<string> checks, out ReconRolloutProject recon))
            {
                case LaunchCheckResult.FailedFacilityChecks:
                    Refuse("Cannot launch", FailedChecks(checks, string.Empty));
                    return;
                case LaunchCheckResult.PadReconditioning:
                    Refuse("Cannot launch", $"the pad is being reconditioned. It will be finished in {RP0DTUtils.GetFormattedTime(recon.GetTimeLeft(), 0, false)}.");
                    return;
            }
            GameplayTips.Instance.ShowNoActiveContractWarning(pass =>
            {
                if (!pass)
                    return;
                switch (s.LaunchFromPad(pad))
                {
                    case LaunchResult.NeedsCrew:
                        // crew assignment is a legacy window: this window gives it the screen
                        IsOpen = false;
                        KCT_GUI.ShowCrewAssignment();
                        break;
                    case LaunchResult.SiteOccupied:
                        IsOpen = false;
                        KCT_GUI.ShowClearLaunchWindow(pad.launchSiteName);
                        break;
                }
            });
        }

        private void LaunchFromRunway(WarehouseVesselStatus s)
        {
            switch (s.CheckRunwayLaunch(out List<string> checks))
            {
                case LaunchCheckResult.FailedFacilityChecks:
                    Refuse("Cannot launch", FailedChecks(checks, " (the hangar)"));
                    return;
                case LaunchCheckResult.RunwayDestroyed:
                    Refuse("Cannot launch", "repair the runway first.");
                    return;
            }
            GameplayTips.Instance.ShowNoActiveContractWarning(pass =>
            {
                if (!pass)
                    return;
                switch (s.LaunchFromRunway())
                {
                    case LaunchResult.Airlaunch:
                        IsOpen = false;
                        KCT_GUI.ShowAirlaunchWindow();
                        break;
                    case LaunchResult.NeedsCrew:
                        IsOpen = false;
                        KCT_GUI.ShowCrewAssignment();
                        break;
                    case LaunchResult.SiteOccupied:
                        IsOpen = false;
                        KCT_GUI.ShowClearLaunchWindow("Runway");
                        KCT_GUI.GUIStates.ShowAirlaunch = s.AirlaunchPrep != null;
                        break;
                }
            });
        }

        private static string FailedChecks(List<string> checks, string lcText) =>
            $"the vessel did not pass the editor checks. Until you upgrade this launch complex{lcText} it cannot be launched. Failed checks:\n• " +
            string.Join("\n• ", checks);

        private static void PickLaunchSite(GameObject owner, List<string> sites, string current, Action<string> set)
        {
            if (sites == null || sites.Count == 0)
            {
                Refuse("No launch sites", "No launch sites available to choose from. Try visiting an editor first.");
                return;
            }
            Choose(owner, "Select site", null, sites, Math.Max(0, sites.IndexOf(current)), "Select", i => set(sites[i]));
        }

        /// <summary>A dialog that picks one of <paramref name="options"/>, from a list.</summary>
        private static void Choose(GameObject owner, string title, string message, IList<string> options, int selected, string confirmText, Action<int> onPick)
        {
            var d = new DialogModel(title, message)
            {
                ConfirmText = confirmText,
                CancelText = KodeKitHost.LocPrefix + "Cancel",
            };
            d.ConfirmWhen = () => selected >= 0 && selected < options.Count;
            d.Content = (Action<KodeWindow, UIObject>)((w, body) =>
            {
                KodeWindow.ScrollList(body, Mathf.Min(options.Count * 26 + 8, 320), out Layout list, 2);
                for (int i = 0; i < options.Count; i++)
                {
                    int index = i;
                    UIButton b = KodeWindow.ListRow(list, options[i], () =>
                    {
                        selected = index;
                        d.Refresh();
                    }, out ButtonModel m);
                    KodeWindow.NameButton(b, "option:" + options[i]);
                    m.SetSelected(selected == index);
                    w.AddSync(() => m.SetSelected(selected == index));
                }
            });
            d.OnConfirm = () => onPick(selected);
            Dialogs.Show(d, owner);
        }

        // an action refused and why: a message the player must close, not tied to this window
        private static void Refuse(string title, string reason) =>
            Dialogs.Message(KodeUIHost.Get<LaunchComplexView>().Window?.Root.gameObject, title, char.ToUpperInvariant(reason[0]) + reason.Substring(1));

        // ---- refresh ----

        protected override void BeforeSync()
        {
            if (Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            Refresh();
            if (Shape() != _builtShape)
                RebuildRequested = true;
        }

        /// <summary>Refreshes at the next frame, after an action changed what the window shows.</summary>
        private void RefreshSoon() => _nextRefresh = 0;

        private void Select(Entry e)
        {
            if (_selected == e)
                return;
            _selected = e;
            _selectedId = e.LC.ID;
            _vesselId = Guid.Empty;
            RefreshSelected(e);
            RebuildRequested = true;
        }

        private void SelectVessel(Guid id)
        {
            _vesselId = id;
            if (_selected != null)
                RefreshVessel(_selected);
        }

        private void Refresh()
        {
            LCSpaceCenter ksc = SpaceCenterManagement.Instance?.ActiveSC;
            if (ksc == null)
                return;

            while (_entries.Count < ksc.LaunchComplexes.Count)
                _entries.Add(new Entry());
            if (_entries.Count > ksc.LaunchComplexes.Count)
                _entries.RemoveRange(ksc.LaunchComplexes.Count, _entries.Count - ksc.LaunchComplexes.Count);

            _selected = null;
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry e = _entries[i];
                e.LC = ksc.LaunchComplexes[i];
                e.Report.Update(e.LC);
                e.Summary = Summary(e.Report);
                if (e.LC.ID == _selectedId)
                    _selected = e;
            }
            if (_selected == null)
            {
                _selected = _entries.Find(e => e.LC == ksc.ActiveLC) ?? (_entries.Count > 0 ? _entries[0] : null);
                if (_selected != null)
                    _selectedId = _selected.LC.ID;
            }
            if (_selected != null)
                RefreshSelected(_selected);
        }

        private void RefreshSelected(Entry e)
        {
            LaunchComplex lc = e.LC;
            LaunchComplexReport report = e.Report;

            IReadOnlyList<IntegrationRow> rows = report.Integration.Rows;
            Fit(_production, rows.Count);
            for (int i = 0; i < rows.Count; i++)
            {
                IntegrationRow row = rows[i];
                VesselLine line = _production[i];
                line.Fraction = row.Vessel.GetFractionComplete();
                line.Running = !row.IsEstimate;
                line.Time = row.IsEstimate
                    ? "est. " + RP0DTUtils.GetColonFormattedTime(row.TimeLeft, row.TimeBefore)
                    : RP0DTUtils.GetColonFormattedTime(row.TimeLeft);
            }

            Fit(_storage, report.Storage.Count);
            for (int i = 0; i < report.Storage.Count; i++)
            {
                WarehouseVesselStatus s = report.Storage[i];
                _storage[i].Time = StorageInfo(s);
                StorageActions(_storage[i], s);
            }

            Fit(_reconditionings, report.Reconditionings.Count);
            for (int i = 0; i < report.Reconditionings.Count; i++)
                Work(_reconditionings[i], report.Reconditionings[i]);
            Fit(_repairs, report.Repairs.Count);
            for (int i = 0; i < report.Repairs.Count; i++)
                Work(_repairs[i], report.Repairs[i]);

            Fit(_pads, report.Pads.Count);
            for (int i = 0; i < report.Pads.Count; i++)
                PadStatus(report.Pads[i], _pads[i]);

            RefreshVessel(e);

            _efficiency = lc.Efficiency.ToString("P1");
            _efficiencyLine = _efficiency + " efficiency";
            _range = $"{LCEfficiency.MinEfficiency:P0}–{LCEfficiency.MaxEfficiency:P0}";
            _engineers = $"{lc.Engineers:N0} / {lc.MaxEngineers:N0}";
            _unassigned = lc.KSC.UnassignedEngineers.ToString("N0");
            _applicants = SpaceCenterManagement.Instance.Applicants.ToString("N0");

            ConstructionProject c = report.Construction;
            _constructionFraction = c?.GetFractionComplete() ?? 0d;
            _construction = c == null ? string.Empty : _constructionFraction.ToString("P1");
            _constructionTime = c == null ? string.Empty : RP0DTUtils.GetColonFormattedTime(c.GetTimeLeft());

            MaintenanceHandler mh = MaintenanceHandler.Instance;
            _upkeep[0] = mh == null ? "-" : Money(mh.LCUpkeepFunds(lc, MaintenancePeriod.Day.Days()), "N1");
            _upkeep[1] = mh == null ? "-" : Money(mh.LCUpkeepFunds(lc, MaintenancePeriod.Month.Days()), "N0");
            _upkeep[2] = mh == null ? "-" : Money(mh.LCUpkeepFunds(lc, MaintenancePeriod.Year.Days()), "N0");

            if (IsCareer)
            {
                _quote1 = HireFireQuote.Get(false, 1);
                _quote10 = HireFireQuote.Get(false, 10);
                _hire1 = HireText(_quote1);
                _hire10 = HireText(_quote10);
            }
        }

        /// <summary>The vessel the size diagram draws and the options act on: the one picked, else the first integrating, else the first stored.</summary>
        private void RefreshVessel(Entry e)
        {
            LaunchComplexReport report = e.Report;
            VesselProject vp = null;
            foreach (IntegrationRow row in report.Integration.Rows)
            {
                if (row.Vessel.shipID == _vesselId)
                    vp = row.Vessel;
            }
            foreach (WarehouseVesselStatus s in report.Storage)
            {
                if (s.Vessel.shipID == _vesselId)
                    vp = s.Vessel;
            }
            if (vp == null)
                vp = report.Integration.Rows.Count > 0 ? report.Integration.Rows[0].Vessel : report.Storage.Count > 0 ? report.Storage[0].Vessel : null;
            _vessel = vp;
            _vesselId = vp?.shipID ?? Guid.Empty;
            _options = vp != null ? new VesselOptionsStatus(vp) : null;
            _vesselSize = vp != null ? e.LC.DiagramSize(vp) : new Vector2(float.NaN, float.NaN);
            _vesselMass = vp?.GetTotalMass() ?? double.NaN;
        }

        /// <summary>The buttons of a stored vessel's row, from what its status offers.</summary>
        private void StorageActions(VesselLine line, WarehouseVesselStatus s)
        {
            line.Primary.Clear();
            line.Secondary.Clear();

            if (s.OffersRollout)
            {
                Tone tone = s.RolloutReady ? Tone.Normal : s.PadState == LaunchPadState.Destroyed ? Tone.Bad : Tone.Caution;
                string tip = s.RolloutReady ? "Roll the vessel out to a free pad" : "No pad is free, or the vessel fails this LC's checks: press to see why.";
                line.Primary.Set("Roll out", tone, tip, owner => Rollout(owner, s));
            }
            else if (s.OffersRolloutReversal)
                line.Primary.Set("Roll back", Tone.Normal, "Turn the rollout around", _ => s.Rollout.SwitchDirection());
            else if (s.OffersRollbackReversal)
                line.Primary.Set("Roll out", Tone.Normal, "Turn the rollback around", _ => s.Rollback.SwitchDirection());
            else if (s.OffersPadLaunch)
            {
                PadLaunchState st = s.GetPadLaunchState(out _);
                switch (st)
                {
                    case PadLaunchState.Ready: line.Primary.Set("Launch", Tone.Good, "Launch the vessel", _ => LaunchFromPad(s)); break;
                    case PadLaunchState.NoPad: line.Primary.Set("No pad", Tone.Bad, "The pad the vessel was rolled out to is gone", null, false); break;
                    case PadLaunchState.RepairsRequired: line.Primary.Set("Repairs required", Tone.Bad, "The pad must be repaired first", null, false); break;
                    case PadLaunchState.Reconditioning: line.Primary.Set("Reconditioning", Tone.Caution, "The pad is being reconditioned", _ => LaunchFromPad(s)); break;
                }
            }
            if (s.OffersRollbackFromPad)
                line.Secondary.Set("Roll back", Tone.Normal, "Roll the vessel back into storage", _ => s.Rollout.SwitchDirection());

            if (s.OffersAirlaunchPrep)
            {
                string tip;
                if (s.CheapestCarrier != null)
                    tip = "Mount the vessel on a carrier aircraft";
                else if (s.CanBuyFittingCarrier)
                    tip = "No purchased carrier can lift this vessel: buy one in the prep window.";
                else
                    tip = s.NeededCarrier != null ? $"No current carrier aircraft can lift this vessel. Needs {s.NeededCarrier.UnlockHint}." : "No carrier aircraft can lift this vessel.";
                line.Primary.Set("Prep airlaunch", Tone.Normal, tip, _ => KCT_GUI.OpenAirlaunchPrepWindow(s.Vessel), s.CanOpenAirlaunchPrep);
            }
            else if (s.OffersAirlaunchPrepReversal)
            {
                bool mounted = s.AirlaunchPrep.IsComplete();
                line.Primary.Set(mounted ? "Unmount" : "Reverse", Tone.Normal, mounted ? "Take the vessel off the carrier" : "Turn the operation around",
                    _ => s.AirlaunchPrep.SwitchDirection());
            }
            if (s.OffersRunwayLaunch)
                line.Secondary.Set(s.AirlaunchPrep != null ? "Airlaunch" : "Launch", Tone.Good, "Launch the vessel", _ => LaunchFromRunway(s));
        }

        private static void Work(WorkLine line, ISpaceCenterProject p)
        {
            line.Fraction = p.GetFractionComplete();
            line.Time = RP0DTUtils.GetColonFormattedTime(p.GetTimeLeft());
            line.CanWarp = KCTWarpController.CanWarpTo(p);
        }

        /// <summary>A launch complex in one line: its construction, or its first vessel in line and its counts.</summary>
        internal static string Summary(LaunchComplexReport report)
        {
            LaunchComplex lc = report.LC;
            if (!lc.IsOperational)
            {
                ConstructionProject c = report.Construction;
                return c == null ? "Not operational" : $"Under construction {c.GetFractionComplete():P1} · {RP0DTUtils.GetColonFormattedTime(c.GetTimeLeft())}";
            }

            int prod = report.Integration.Rows.Count;
            int stored = report.Storage.Count;
            if (prod == 0 && stored == 0)
                return "idle";

            IntegrationRow? first = report.FirstInLine;
            string next = first.HasValue ? $"\"{first.Value.Vessel.shipName}\" in {RP0DTUtils.GetColonFormattedTime(first.Value.TimeLeft)}, " : string.Empty;
            return $"{next}Prod ({prod}), Storage ({stored})";
        }

        private static string StorageInfo(WarehouseVesselStatus s)
        {
            switch (s.State)
            {
                case WarehouseVesselState.RollingOut: return "Rollout " + RP0DTUtils.GetColonFormattedTime(s.Rollout.GetTimeLeft());
                case WarehouseVesselState.RollingBack: return "Rollback " + RP0DTUtils.GetColonFormattedTime(s.Rollback.GetTimeLeft());
                case WarehouseVesselState.Recovering: return "Recovery " + RP0DTUtils.GetColonFormattedTime(s.Recovery.GetTimeLeft());
                case WarehouseVesselState.AirlaunchPrep: return RP0DTUtils.GetColonFormattedTime(s.AirlaunchPrep.GetTimeLeft());
                case WarehouseVesselState.InStorage:
                    if (s.OffersRollout)
                    {
                        string cost = s.RolloutPreview.cost > 0d ? $"{Funds}{s.RolloutCost:N0} · " : string.Empty;
                        return $"Rollout {cost}{RP0DTUtils.GetColonFormattedTime(s.RolloutPreview.GetTimeLeft())}";
                    }
                    if (s.OffersAirlaunchPrep && s.CheapestCarrier != null)
                    {
                        string cost = s.AirlaunchPrepPreview.cost > 0d ? $"{Funds}{s.AirlaunchPrepCost:N0} · " : string.Empty;
                        return $"Airlaunch prep {cost}{RP0DTUtils.GetColonFormattedTime(s.AirlaunchPrepPreview.GetTimeLeft())}";
                    }
                    return string.Empty;
                default: return string.Empty;
            }
        }

        private static void PadStatus(PadRow pad, PadLine line)
        {
            switch (pad.State)
            {
                case LaunchPadState.Free:
                    line.Status = "Ready";
                    line.Tone = Tone.Good;
                    break;
                case LaunchPadState.Rollout:
                    line.Status = pad.Occupant != null ? pad.Occupant.shipName : "Rollout";
                    line.Tone = Tone.Good;
                    break;
                case LaunchPadState.Rollback:
                    line.Status = "Rolling back";
                    line.Tone = Tone.Warn;
                    break;
                case LaunchPadState.Reconditioning:
                    line.Status = "Reconditioning";
                    line.Tone = Tone.Warn;
                    break;
                case LaunchPadState.Destroyed:
                    line.Status = "Destroyed";
                    line.Tone = Tone.Bad;
                    break;
                default:
                    line.Status = pad.Construction != null
                        ? $"Building {pad.Construction.GetFractionComplete():P1} · {RP0DTUtils.GetColonFormattedTime(pad.Construction.GetTimeLeft())}"
                        : "Not operational";
                    line.Tone = Tone.Caution;
                    break;
            }
        }

        private static string HireText(HireFireQuote q) => q.HireCost > 0 ? $"Hire {q.HireAmount} · {Funds}{q.HireCost:N0}" : $"Hire {q.HireAmount} · free";

        private static string Money(double v, string format) => v < 0 ? $"({(-v).ToString(format)})" : v.ToString(format);

        /// <summary>
        /// A number for what the view builds: it changes when a launch complex, a row or a fixed text the view built
        /// changes, so the view is built again.
        /// </summary>
        private int Shape()
        {
            unchecked
            {
                int h = _entries.Count;
                foreach (Entry e in _entries)
                {
                    LaunchComplex lc = e.LC;
                    h = h * 31 + lc.ID.GetHashCode();
                    h = h * 31 + lc.ModID.GetHashCode();
                    h = h * 31 + (lc.Name?.GetHashCode() ?? 0);
                    h = h * 31 + (lc.IsOperational ? 1 : 0);
                }
                if (_selected == null)
                    return h;

                LaunchComplexReport r = _selected.Report;
                h = h * 31 + _selected.LC.ID.GetHashCode();
                h = h * 31 + _selected.LC.MaxEngineers;
                h = h * 31 + (r.Construction != null ? 1 : 0);
                foreach (IntegrationRow row in r.Integration.Rows)
                {
                    h = h * 31 + row.Vessel.shipID.GetHashCode();
                    h = h * 31 + (row.Vessel.shipName?.GetHashCode() ?? 0);
                    h = h * 31 + row.Index;
                }
                foreach (WarehouseVesselStatus s in r.Storage)
                {
                    h = h * 31 + s.Vessel.shipID.GetHashCode();
                    h = h * 31 + (s.Vessel.shipName?.GetHashCode() ?? 0);
                    h = h * 31 + (int)s.State;
                    h = h * 31 + (s.LaunchSite?.GetHashCode() ?? 0);
                }
                foreach (ReconRolloutProject recon in r.Reconditionings)
                    h = h * 31 + (recon.launchPadID?.GetHashCode() ?? 0);
                foreach (VesselRepairProject repair in r.Repairs)
                    h = h * 31 + (repair.associatedID?.GetHashCode() ?? 0);
                foreach (PadRow p in r.Pads)
                {
                    h = h * 31 + (p.Pad.name?.GetHashCode() ?? 0);
                    h = h * 31 + (p.Pad.launchSiteName?.GetHashCode() ?? 0);
                }
                return h;
            }
        }

        // ---- building blocks ----

        private static void Fit<T>(List<T> lines, int count) where T : new()
        {
            while (lines.Count < count)
                lines.Add(new T());
        }

        private static void Note(KodeWindow w, UIObject parent, string text)
        {
            UIText t = w.Wrap(w.BoundLabel(parent, () => text, true));
            KodeWindow.ToneText(t, Tone.Dim);
        }

        /// <summary>Keeps the button on one line at its full width when its row is short of room.</summary>
        private static void KeepWidth(UIButton b)
        {
            TMP_Text label = b.ChildText.tmpText;
            label.enableWordWrapping = false;
            LayoutElement le = b.gameObject.GetComponent<LayoutElement>() ?? b.gameObject.AddComponent<LayoutElement>();
            RectOffset pad = b.Content.GetComponent<LayoutGroup>()?.padding;
            // after the theme set the font, so the width is the styled text's
            KodeWindow.Styled(b.gameObject, _ => le.minWidth = label.GetPreferredValues(label.text).x + (pad?.horizontal ?? 0));
        }
    }
}
