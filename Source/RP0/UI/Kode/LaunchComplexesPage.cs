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
    /// The Launch complexes tab of Space Center Management: the launch complexes of the active space center as an accordion
    /// on the left, with the open one's integration list, pad work and storage, and its properties and its pads as tiles on
    /// the right. Each vessel row has its options in a menu.
    /// </summary>
    public class LaunchComplexesPage : SpaceCenterPage
    {
        // full: as high as the properties beside it; compact: as high as the lists of the other tabs
        private const float ListHeight = 520;
        private const float CompactListHeight = 300;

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

            public void Set(RowAction a) => Set(a.Text, a.Tone, a.Tip, a.Run, a.Enabled);
        }

        /// <summary>A vessel row as shown.</summary>
        private class VesselLine
        {
            public VesselProject Vessel;
            public VesselOptionsStatus Options;
            public string Time = "";
            public double Fraction;
            public bool Running;
            /// <summary>The row's button.</summary>
            public readonly RowAction Primary = new RowAction();
            /// <summary>The first entry of the row's menu.</summary>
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

        private VesselProject _vessel;
        private Vector2 _vesselSize = new Vector2(float.NaN, float.NaN);
        private double _vesselMass = double.NaN;

        private string _efficiency = "";
        private string _efficiencyLine = "";
        private string _effMin = "", _effMax = "", _effYear = "", _gainNote = "";
        private LaunchComplex.EfficiencyGainState _gainState;
        private string _engineers = "";
        private string _unassigned = "";
        private string _applicants = "";
        private string _construction = "";
        private string _constructionTime = "";
        private double _constructionFraction;
        private readonly string[] _upkeep = { "", "", "" };
        private readonly string[] _lcSalaries = { "", "", "" };
        private readonly string[] _lcCosts = { "", "", "" };
        private string _hire = "", _fire = "", _assign = "", _unassign = "";
        private HireFireQuote _quote;
        private int _assignAmount, _unassignAmount;
        private string _salaries = "";
        private readonly AutoHireForm _autoHire = new AutoHireForm(false);

        public override string Title => "Launch complexes";

        public override int Count => SpaceCenterManagement.Instance.ActiveSC.LaunchComplexes.Count;

        /// <summary>Shows <paramref name="lcId"/>, with <paramref name="vesselId"/> selected when it is one of its vessels.</summary>
        internal void Show(Guid lcId, Guid vesselId)
        {
            _selectedId = lcId;
            _vesselId = vesselId;
        }

        private static bool IsCareer => KSPUtils.CurrentGameIsCareer();

        public override void Build(KodeWindow w, Layout page)
        {
            if (HighLogic.LoadedSceneIsFlight)
            {
                UIButton recover = KodeWindow.Button(page, "Recover active vessel to storage", RecoverActiveVessel);
                KodeWindow.NameButton(recover, "recover");
                Tooltips.Add(recover.gameObject, "Recover the active vessel into the storage of its launch complex");
                w.Visible(recover.gameObject, () => KCTUtilities.TryGetActiveVesselStorageType(out _));
            }

            Layout left = SplitColumns(page, out Layout right);

            Layout head = KodeWindow.Row(left);
            KodeWindow.Header(head, "Launch complexes available", true);
            KodeWindow.FlexibleSpace(head);
            KodeWindow.ToneText(KodeWindow.Label(head, "drag a vessel to reorder"), Tone.Dim);

            KodeWindow.ScrollList(left, right == null ? CompactListHeight : ListHeight, out Layout list, 4);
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

            BottomRow(w, left);

            if (right == null)
                return;
            KodeWindow.Header(right, "Launch complex properties", true);
            if (_selected != null)
                Properties(w, right, _selected);
        }

        private void BottomRow(KodeWindow w, UIObject parent)
        {
            Layout r = KodeWindow.Row(parent);
            UIButton newLC = KodeWindow.Button(r, "New LC", () => KCT_GUI.OpenNewLC());
            KodeWindow.NameButton(newLC, "newLC");
            Tooltips.Add(newLC.gameObject, "Design and build a new launch complex");

            UIButton plans = KodeWindow.Button(r, "Plans", () => KCT_GUI.GUIStates.ShowBuildPlansWindow = !KCT_GUI.GUIStates.ShowBuildPlansWindow);
            KodeWindow.NameButton(plans, "plans");
            Tooltips.Add(plans.gameObject, "Show or hide the Plans window");
        }

        private static void RecoverActiveVessel()
        {
            if (!KCTUtilities.TryGetActiveVesselStorageType(out ProjectType listType))
                return;
            if (!KCTUtilities.RecoverActiveVesselToStorage(listType))
            {
                Refuse("Cannot recover",
                    "there was an error while recovering the vessel. Reloading the scene and trying again sometimes works. Some vessels can't be recovered this way: use the stock recovery.");
            }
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
                    ConstructionLink(box, report.Construction);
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

            if (report.Integration.Rows.Count > 0)
                ProductionList(w, production, lc, report);
            else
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

        /// <summary>A row of the integration list, which the list binds to one vessel after another.</summary>
        private class ProductionSlot
        {
            public Layout Root;
            public VesselLine Line;
            public UIButton Name, Options, Scrap;
            public UIText Grip;
        }

        /// <summary>
        /// The integration list: drag a row to change the order. It is as high as its rows, so the list of launch complexes around
        /// it scrolls and this one doesn't.
        /// </summary>
        private void ProductionList(KodeWindow w, UIObject parent, LaunchComplex lc, LaunchComplexReport report)
        {
            int count = report.Integration.Rows.Count;
            var list = new VirtualList<ProductionSlot>(w, parent, count * 26, count, content => ProductionRow(w, content), s => s.Root.rectTransform,
                BindProductionRow, 2);
            // the list is as high as its rows and never scrolls: no room is kept for a scrollbar
            list.View.Viewport.rectTransform.offsetMax = Vector2.zero;
            LayoutElement le = list.View.LayoutElement;
            w.AddSync(() =>
            {
                float h = list.Model.ContentHeight;
                if (h > 0 && Mathf.Abs(le.preferredHeight - h) > 0.5f)
                    le.preferredHeight = le.minHeight = h;
            });

            var reorder = new ReorderModel(() => report.Integration.Rows.Count, (from, to) => MoveVessel(lc, report, from, to));
            Func<int, string> label = i => i < report.Integration.Rows.Count ? report.Integration.Rows[i].Vessel.shipName : string.Empty;
            // for the agent bridge: "move <vessel> <place>"
            CommitTarget<int> target = w.Target("Production", () => report.Integration.Rows.Count, _ => { }, "Production", false);
            target.Control = list.View;
            target.Model = new ListEdits { Reorder = reorder, Count = () => report.Integration.Rows.Count, Label = label };
            ListDrag.ForReorder(w, list, reorder, label);
        }

        private void MoveVessel(LaunchComplex lc, LaunchComplexReport report, int from, int to)
        {
            IReadOnlyList<IntegrationRow> rows = report.Integration.Rows;
            if (from < 0 || from >= rows.Count || to < 0 || to >= rows.Count)
                return;
            // the row it lands on gives its place in the whole list, which also holds vessels that aren't shown
            lc.MoveInBuildList(rows[from].Vessel, rows[to].Index);
            RefreshSoon();
        }

        private ProductionSlot ProductionRow(KodeWindow w, UIObject parent)
        {
            var slot = new ProductionSlot();
            Layout r = slot.Root = KodeWindow.Row(parent);
            slot.Grip = KodeWindow.Label(r, "⁞⁞");
            KodeWindow.ToneText(slot.Grip, Tone.Dim);
            Tooltips.Add(slot.Grip.gameObject, "Drag the row to change the order of integration");
            slot.Grip.tmpText.raycastTarget = true;
            Func<VesselLine> line = () => slot.Line;
            slot.Name = VesselName(w, r, line, true);
            FixedPill(w, r, () => slot.Line?.Fraction ?? 0d, () => slot.Line?.Running == true);
            UIText t = w.BoundLabel(r, TimeTemplate(), () => slot.Line?.Time ?? string.Empty);
            t.tmpText.alignment = TextAlignmentOptions.Right;
            // an estimate (a vessel waiting behind the one being integrated) is dim
            w.ToneText(t, () => slot.Line?.Running == false ? Tone.Dim : Tone.Normal);
            Tooltips.Add(t.gameObject, () => slot.Line?.Running == false
                ? "Estimated time left, after the vessels ahead of it in the list"
                : "Time left");
            slot.Options = VesselMenu(w, r, line, true);
            slot.Scrap = ScrapButton(w, r, line);
            return slot;
        }

        private void BindProductionRow(ProductionSlot slot, int i)
        {
            slot.Line = i >= 0 && i < _production.Count ? _production[i] : null;
            string name = slot.Line?.Vessel?.shipName ?? string.Empty;
            slot.Name.ChildText.tmpText.text = name;
            KodeWindow.NameButton(slot.Name, "vessel:" + name);
            KodeWindow.NameButton(slot.Options, "options:" + name);
            KodeWindow.NameButton(slot.Scrap, "scrap:" + name);
        }

        private void WorkRow(KodeWindow w, UIObject parent, ISpaceCenterProject project, string text, string name, WorkLine line, Action<GameObject> cancel)
        {
            Layout r = KodeWindow.Row(parent);
            // when the row is short of room the text is cut with an ellipsis; the Warp to button keeps its width
            UIText label = KodeWindow.Label(r, text, true);
            label.tmpText.overflowMode = TextOverflowModes.Ellipsis;
            FillLeftover(label.gameObject);
            Tooltips.Add(label.gameObject, text);
            FixedPill(w, r, () => line.Fraction, () => true);
            UIText t = w.BoundLabel(r, TimeTemplate(), () => line.Time);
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
            Func<VesselLine> get = () => line;
            KodeWindow.NameButton(VesselName(w, r, get, false), "vessel:" + status.Vessel.shipName);
            KodeWindow.NameButton(RenameButton(w, r, get), "rename:" + status.Vessel.shipName);
            StateBadge(w, r, status);
            ActionButton(w, r, line.Primary, "act:" + status.Vessel.shipName);
            KodeWindow.NameButton(VesselMenu(w, r, get, false), "options:" + status.Vessel.shipName);
            KodeWindow.NameButton(ScrapButton(w, r, get), "scrap:" + status.Vessel.shipName);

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

        /// <summary>
        /// The vessel's name as a list row: a click selects it for the size diagram, and a right-click opens the same menu as its
        /// row's "…" button.
        /// </summary>
        private UIButton VesselName(KodeWindow w, UIObject parent, Func<VesselLine> line, bool integrating)
        {
            UIButton b = KodeWindow.ListRow(parent, line()?.Vessel?.shipName ?? string.Empty, () =>
            {
                if (line()?.Vessel != null)
                    SelectVessel(line().Vessel.shipID);
            }, out ButtonModel m);
            // when the row is short of room the name is cut with an ellipsis, and the tooltip has it whole
            TMP_Text label = b.ChildText.tmpText;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            FillLeftover(b.gameObject);
            Tooltips.Add(b.gameObject, () => line()?.Vessel?.shipName + "\nClick to show it in the size diagram.");
            bool Selected() => line()?.Vessel != null && line().Vessel.shipID == _vesselId;
            m.SetSelected(Selected());
            w.AddSync(() => m.SetSelected(Selected()));
            KodeWindow.ContextMenu(b.gameObject, () => line()?.Vessel?.shipName, () => VesselMenuEntries(line(), integrating, b.gameObject));
            return b;
        }

        private UIButton RenameButton(KodeWindow w, UIObject parent, Func<VesselLine> line)
        {
            UIButton b = null;
            b = KodeWindow.IconButton(parent, Sprites.Edit, () => PromptRename(line(), b.gameObject));
            Tooltips.Add(b.gameObject, "Rename the vessel");
            BindEnabled(w, b, () => line()?.Options?.CanRename == true);
            return b;
        }

        private void PromptRename(VesselLine line, GameObject owner)
        {
            VesselProject vp = line?.Vessel;
            if (vp == null || line.Options?.CanRename != true)
                return;
            Dialogs.Prompt(owner, "Rename vessel", null, vp.shipName, LCActions.IsValidName, "Rename", s =>
            {
                LCActions.RenameVessel(vp.shipID, s);
                RefreshSoon();
            });
        }

        private UIButton ScrapButton(KodeWindow w, UIObject parent, Func<VesselLine> line)
        {
            UIButton b = null;
            b = KodeWindow.IconButton(parent, Sprites.Cross, () =>
            {
                VesselProject vp = line()?.Vessel;
                if (vp == null || line().Options?.CanScrap != true)
                    return;
                Dialogs.Confirm(b.gameObject, "Scrap vessel",
                    $"Scrap {vp.shipName}? You will regain {KCTUtilities.GetScrapRefund(vp).GetCostLineOverride(false, false)}.", "Scrap", () =>
                    {
                        KCTUtilities.ScrapVessel(vp);
                        RefreshSoon();
                    });
            });
            Tooltips.Add(b.gameObject, "Scrap the vessel and get its cost back");
            BindEnabled(w, b, () => line()?.Options?.CanScrap == true);
            return b;
        }

        /// <summary>The "…" button of a vessel's row: a menu of the vessel's other options.</summary>
        private UIButton VesselMenu(KodeWindow w, UIObject parent, Func<VesselLine> line, bool integrating)
        {
            MenubarView bar = w.Menubar(parent, out _, "Vessel options");
            KeepMenuWidth(bar);
            UIButton trigger = null;
            bar.Add("…", () => VesselMenuEntries(line(), integrating, trigger.gameObject));
            trigger = bar.Triggers[0];
            Tooltips.Add(trigger.gameObject, "More options");
            return trigger;
        }

        private List<MenuEntry> VesselMenuEntries(VesselLine line, bool integrating, GameObject owner)
        {
            var entries = new List<MenuEntry>();
            VesselProject vp = line?.Vessel;
            if (vp == null)
                return entries;

            RowAction other = line.Secondary;
            if (other.Shown)
            {
                entries.Add(MenuEntry.Item(other.Text, _ =>
                {
                    if (!other.Enabled)
                        return;
                    other.Run?.Invoke(owner);
                    RefreshSoon();
                }, () => other.Enabled));
                entries.Add(MenuEntry.Separator());
            }

            if (integrating)
            {
                entries.Add(Option(line, "Move to top", o => o.CanMoveToTop, v => v.LC.MoveToTopOfBuildList(v)));
                entries.Add(Option(line, "Warp to", o => o.CanWarpTo, v => KCTWarpController.Create(v)));
                entries.Add(MenuEntry.Separator());
            }
            bool plane = vp.Type == ProjectType.SPH;
            if (integrating)
            {
                entries.Add(MenuEntry.Item("Rename", _ => PromptRename(line, owner), () => line.Options?.CanRename == true));
            }
            entries.Add(Option(line, plane ? "Edit in the SPH" : "Edit in the VAB", o => o.CanEdit, KCTUtilities.StartVesselEdit));
            entries.Add(Option(line, "Duplicate", o => o.CanDuplicate, KCTUtilities.DuplicateVessel));
            entries.Add(Option(line, "Add to plans", o => o.CanAddToPlans, v => VesselPlans.Add(v.CreateCopy())));
            if (plane)
            {
                entries.Add(Option(line, "Launch site", o => o.CanSelectLaunchSite, v =>
                    PickLaunchSite(owner, KCTUtilities.GetLaunchSites(false), v.launchSite, s => v.launchSite = s)));
            }
            return entries;
        }

        /// <summary>A menu entry for one of the vessel's options: greyed while the option isn't available.</summary>
        private MenuEntry Option(VesselLine line, string label, Func<VesselOptionsStatus, bool> available, Action<VesselProject> run) =>
            MenuEntry.Item(label, _ =>
            {
                VesselProject vp = line.Vessel;
                if (vp == null || line.Options == null || !available(line.Options))
                    return;
                run(vp);
                RefreshSoon();
            }, () => line.Options != null && available(line.Options));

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
            BigTitle(title, lc.Name);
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
                KCT_GUI.OpenModifyLC();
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
                var towardMax = new GaugeModel(() => lc.EfficiencyTowardMax, format: (b, v) => b.Append(v * 100, 0).Append(" %"));
                w.Meter(tile.Panel, "Toward max", towardMax, "100 %");
                UIText gain = w.Wrap(w.BoundLabel(tile.Panel, () => _gainNote, true));
                w.ToneText(gain, () => _gainState == LaunchComplex.EfficiencyGainState.AtMax ? Tone.Good : Tone.Caution);
                w.Visible(gain.gameObject, () => _gainState != LaunchComplex.EfficiencyGainState.Gaining);
                UIText min = tile.Foot("Min", () => _effMin, "000 %");
                min.tmpText.raycastTarget = true;
                Tooltips.Add(min.gameObject, "Lowest efficiency at your tech level");
                UIText max = tile.Foot("Max", () => _effMax, "000 %");
                max.tmpText.raycastTarget = true;
                Tooltips.Add(max.gameObject, "Highest efficiency at your tech level");
                UIText year = tile.Foot("In 1 year", () => _effYear, "000.0 %");
                year.tmpText.raycastTarget = true;
                Tooltips.Add(year.gameObject, "Efficiency after a year of work at the current engineer count, without rushing. Gain shared from other complexes is not counted.");
            }
            else
            {
                Note(w, tile.Panel, "The hangar uses the maximum efficiency of your tech level.");
            }
        }

        private static string GainNote(LaunchComplex.EfficiencyGainState state)
        {
            switch (state)
            {
                case LaunchComplex.EfficiencyGainState.NotOperational: return "Not gaining: not operational";
                case LaunchComplex.EfficiencyGainState.AtMax: return "At maximum efficiency";
                case LaunchComplex.EfficiencyGainState.NoEngineers: return "Not gaining: no engineers";
                case LaunchComplex.EfficiencyGainState.Idle: return "Not gaining: nothing in progress";
                case LaunchComplex.EfficiencyGainState.Rushing: return "Not gaining: rushing";
                default: return string.Empty;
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
            ConstructionLink(tile.Panel, e.Report.Construction);
        }

        /// <summary>A button that shows the construction in the Constructions tab, where its work rate and cancel are.</summary>
        private void ConstructionLink(UIObject parent, ConstructionProject c)
        {
            if (!IsCareer)
                return;
            UIButton b = KodeWindow.Button(parent, "Show construction", () => View.ShowConstruction(c));
            KodeWindow.NameButton(b, "construction");
            Tooltips.Add(b.gameObject, "Open the Constructions tab on this construction: its work rate and cancel are there");
        }

        private void EngineersTile(KodeWindow w, UIObject parent, LaunchComplex lc)
        {
            KodeWindow.StatTileHandle tile = w.StatTile(parent, "Engineers", () => _engineers, "0,000 / 0,000", "engineers assigned", null, 2f);
            LCSpaceCenter ksc = lc.KSC;
            UIText unassigned = tile.Foot("Unassigned", () => _unassigned, "0,000", () => ksc.HasIdleEngineers ? Tone.Caution : Tone.Normal);
            unassigned.tmpText.raycastTarget = true;
            Tooltips.Add(unassigned.gameObject, () => ksc.HasIdleEngineers ? "Some engineers are idle: assign them to a launch complex." : "Engineers of this space center that no launch complex has");
            if (IsCareer)
                tile.Foot("Applicants (hired free)", () => _applicants, "0,000", () => SpaceCenterManagement.Instance.Applicants > 0 ? Tone.Good : Tone.Normal);
            UIText salaries = tile.Foot("Costs per year", () => _salaries, Funds + "000,000,000");
            salaries.tmpText.raycastTarget = true;
            Tooltips.Add(salaries.gameObject, "Salaries and facilities of all engineers");

            StaffStepPicker(w, tile.Panel);

            Layout assign = KodeWindow.Row(tile.Panel);
            UIButton minus = KodeWindow.Button(assign, _unassign, () =>
            {
                Staffing.UnassignStep(lc, StaffStep);
                RefreshSoon();
            });
            KodeWindow.NameButton(minus, "unassign");
            Tooltips.Add(minus.gameObject, "Take engineers off this LC, as many as the step");
            BindText(w, minus, () => _unassign);
            BindEnabled(w, minus, () => _unassignAmount > 0);
            w.Slider(assign, () => lc.Engineers, v => Staffing.SetAssigned(lc, Mathf.RoundToInt(v)), 0, lc.MaxEngineers, "Engineers assigned");
            UIButton plus = KodeWindow.Button(assign, _assign, () =>
            {
                Staffing.AssignStep(lc, StaffStep);
                RefreshSoon();
            });
            KodeWindow.NameButton(plus, "assign");
            Tooltips.Add(plus.gameObject, "Assign unassigned engineers to this LC, as many as the step and the free room allow");
            BindText(w, plus, () => _assign);
            BindEnabled(w, plus, () => _assignAmount > 0);

            if (IsCareer)
            {
                Layout hire = KodeWindow.Row(tile.Panel);
                UIButton hireButton = KodeWindow.Button(hire, _hire, () =>
                {
                    Staffing.HireStep(false, StaffStep);
                    RefreshSoon();
                }, true);
                KodeWindow.NameButton(hireButton, "hire");
                Tooltips.Add(hireButton.gameObject, "Applicants are hired first and cost nothing. Max hires as many as the funds allow.");
                BindText(w, hireButton, () => _hire);
                BindEnabled(w, hireButton, () => _quote.CanHireStep);

                UIButton fireButton = KodeWindow.Button(hire, _fire, () =>
                {
                    Staffing.FireStep(false, StaffStep);
                    RefreshSoon();
                }, ButtonRole.Danger, true);
                KodeWindow.NameButton(fireButton, "fire");
                Tooltips.Add(fireButton.gameObject, "Fires unassigned engineers of this space center. Max fires all of them.");
                BindText(w, fireButton, () => _fire);
                BindEnabled(w, fireButton, () => _quote.CanFireStep);
            }
            Note(w, tile.Panel, "Vessels integrate faster with more engineers. Hired engineers join the unassigned pool, and only unassigned ones can be fired.");
            if (IsCareer)
                _autoHire.Build(w, tile.Panel, "RP0.SpaceCenter.AutoHireEngineers", RefreshSoon);
        }

        private void UpkeepTile(KodeWindow w, UIObject parent, LaunchComplex lc)
        {
            LayoutPanel tile = KodeWindow.Box(parent);
            KodeWindow.ToneText(KodeWindow.Label(tile, "Operating costs"), Tone.Dim);
            KodeWindow.PropertyGrid g = w.Properties(tile);
            g.FlexibleColumn = 0;
            Layout head = g.Row();
            KodeWindow.Label(head, "");
            foreach (string period in new[] { "per day", "per month", "per year" })
            {
                UIText t = KodeWindow.Label(head, period);
                t.tmpText.alignment = TextAlignmentOptions.Right;
                KodeWindow.ToneText(t, Tone.Dim);
            }
            CostRow(w, g, "Upkeep", _upkeep, "Upkeep of the launch complex and its pads, without salaries");
            if (lc.IsOperational)
            {
                CostRow(w, g, "Engineer salaries", _lcSalaries, "Salaries of the engineers assigned to this launch complex. Idle engineers cost less, rushing costs more.");
                CostRow(w, g, "Total", _lcCosts, "Upkeep and engineer salaries together");
            }
            else
            {
                Note(w, tile, "Upkeep grows with the construction.");
            }
        }

        private static readonly MaintenancePeriod[] CostPeriods = { MaintenancePeriod.Day, MaintenancePeriod.Month, MaintenancePeriod.Year };
        private static readonly string[] CostTemplates ={ "(000,000.0)", "(0,000,000)", "(00,000,000)" };

        private static void CostRow(KodeWindow w, KodeWindow.PropertyGrid g, string label, string[] values, string tooltip)
        {
            Layout row = g.Row();
            UIText l = KodeWindow.Label(row, label);
            l.tmpText.raycastTarget = true;
            Tooltips.Add(l.gameObject, tooltip);
            for (int i = 0; i < values.Length; i++)
            {
                int k = i;
                UIText v = w.BoundLabel(row, CostTemplates[k], () => values[k]);
                v.tmpText.alignment = TextAlignmentOptions.Right;
            }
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
                        View.IsOpen = false;
                        KCT_GUI.ShowCrewAssignment();
                        break;
                    case LaunchResult.SiteOccupied:
                        View.IsOpen = false;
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
                        View.IsOpen = false;
                        KCT_GUI.ShowAirlaunchWindow();
                        break;
                    case LaunchResult.NeedsCrew:
                        View.IsOpen = false;
                        KCT_GUI.ShowCrewAssignment();
                        break;
                    case LaunchResult.SiteOccupied:
                        View.IsOpen = false;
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
            Dialogs.Message(KodeUIHost.Get<SpaceCenterView>().Window?.Root.gameObject, title, char.ToUpperInvariant(reason[0]) + reason.Substring(1));

        // ---- refresh ----

        private void Select(Entry e)
        {
            if (_selected == e)
                return;
            _selected = e;
            _selectedId = e.LC.ID;
            _vesselId = Guid.Empty;
            RefreshSelected(e);
            View.RequestRebuild();
        }

        private void SelectVessel(Guid id)
        {
            _vesselId = id;
            if (_selected != null)
                RefreshVessel(_selected);
        }

        public override void OnSceneEnd() => _autoHire.Reset();

        public override void Refresh()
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
                line.Vessel = row.Vessel;
                line.Options = new VesselOptionsStatus(row.Vessel);
                line.Fraction = row.Vessel.GetFractionComplete();
                line.Running = !row.IsEstimate;
                line.Time = RP0DTUtils.GetColonFormattedTime(row.TimeLeft, row.IsEstimate ? row.TimeBefore : 0d);
            }

            Fit(_storage, report.Storage.Count);
            for (int i = 0; i < report.Storage.Count; i++)
            {
                WarehouseVesselStatus s = report.Storage[i];
                _storage[i].Vessel = s.Vessel;
                _storage[i].Options = new VesselOptionsStatus(s.Vessel);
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
            _effMin = LCEfficiency.MinEfficiency.ToString("P0");
            _effMax = LCEfficiency.MaxEfficiency.ToString("P0");
            _effYear = lc.PredictEfficiencyAfterWork(365.25d * 86400d).ToString("P1");
            _gainState = lc.EfficiencyGain;
            _gainNote = GainNote(_gainState);
            _engineers = $"{lc.Engineers:N0} / {lc.MaxEngineers:N0}";
            _unassigned = lc.KSC.UnassignedEngineers.ToString("N0");
            _applicants = SpaceCenterManagement.Instance.Applicants.ToString("N0");
            _salaries = MaintenanceHandler.Instance == null ? "-" : Funds + Staffing.EngineerSalaryPerYear.ToString("N0");
            if (IsCareer && lc.IsOperational)
                _autoHire.Refresh(lc);
            _assignAmount = Staffing.GetAssignAmount(lc, StaffStep);
            _unassignAmount = Staffing.GetUnassignAmount(lc, StaffStep);
            _assign = $"+{_assignAmount:N0}";
            _unassign = $"-{_unassignAmount:N0}";

            ConstructionProject c = report.Construction;
            _constructionFraction = c?.GetFractionComplete() ?? 0d;
            _construction = c == null ? string.Empty : _constructionFraction.ToString("P1");
            _constructionTime = c == null ? string.Empty : RP0DTUtils.GetColonFormattedTime(c.GetTimeLeft());

            MaintenanceHandler mh = MaintenanceHandler.Instance;
            MaintenancePeriod[] periods = CostPeriods;
            for (int i = 0; i < periods.Length; i++)
            {
                if (mh == null)
                {
                    _upkeep[i] = _lcSalaries[i] = _lcCosts[i] = "-";
                    continue;
                }
                string format = i == 0 ? "N1" : "N0";
                double days = periods[i].Days();
                double upkeep = mh.LCUpkeepFunds(lc, days);
                double salaries = mh.LCEngineerSalaryFunds(lc, days);
                _upkeep[i] = Money(upkeep, format);
                _lcSalaries[i] = Money(salaries, format);
                _lcCosts[i] = Money(upkeep + salaries, format);
            }

            if (IsCareer)
            {
                _quote = HireFireQuote.Get(false, StaffStep);
                _hire = HireText(_quote);
                _fire = FireText(_quote);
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
                line.Secondary.Set("Roll back to storage", Tone.Normal, "Roll the vessel back into storage", _ => s.Rollout.SwitchDirection());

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
            {
                // the launch is the row's button, and the airlaunch prep action moves to the menu
                if (line.Primary.Shown)
                    line.Secondary.Set(line.Primary);
                line.Primary.Set(s.AirlaunchPrep != null ? "Airlaunch" : "Launch", Tone.Good, "Launch the vessel", _ => LaunchFromRunway(s));
            }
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

        /// <summary>
        /// A number for what the view builds: it changes when a launch complex, a row or a fixed text the view built
        /// changes, so the view is built again.
        /// </summary>
        public override int Shape()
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

        /// <summary>
        /// The widest text a time column shows: a duration, or with dates on, the completion date of a long project.
        /// </summary>
        private static string TimeTemplate()
        {
            const string clock = "00:00:00";
            if (!KCTSettings.Instance.UseDates)
                return "000d " + clock;
            IDateTimeFormatter f = KSPUtil.dateTimeFormatter;
            string date = f.PrintDateCompact(99d * f.Year + 364d * f.Day, false, true);
            return date.Length > clock.Length ? date : clock;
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
