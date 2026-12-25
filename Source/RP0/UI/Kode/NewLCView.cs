using System;
using System.Collections.Generic;
using System.Globalization;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using ROUtils;
using TMPro;
using UnityEngine;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// The New and Modify Launch Complex window: the stats of the design in <see cref="LCDesignSession"/>, what building it costs
    /// and the efficiency it would start with.
    /// </summary>
    public class NewLCView : RP1View
    {
        private const float FieldWidth = 70;
        private const float ResourceListHeight = 220;
        private const string ValueTemplate = "0,000,000,000";

        private static readonly NumberRange TonnageRange = WholeRange(1, LCDesign.MaxTonnageChars);
        private static readonly NumberRange SizeRange = WholeRange(1, LCDesign.MaxSizeChars);
        private static readonly NumberRange ResourceRange = WholeRange(0, LCDesign.MaxResourceChars);

        private static LCDesign Design => LCDesignSession.Design;

        private int _builtShape;

        // what the read-outs show, made again only when their values change
        private readonly NumText _massText = new NumText(), _lengthText = new NumText(), _widthText = new NumText(), _heightText = new NumText();
        private readonly List<NumText> _resourceTexts = new List<NumText>();
        private double _shownMin = double.NaN, _shownUp, _shownDown, _shownEngineers, _shownCost, _shownTime, _shownUpkeep, _shownCloseness, _shownStart;
        private string _closestName;
        private string _minTonnage = "", _upgradeLimit = "", _downgradeLimit = "", _maxEngineers = "", _buildCost = "", _buildCostTip = "",
            _extraPadCost = "", _buildTime = "", _upkeep = "", _upkeepTip = "", _closest = "", _commonality = "", _startEffLabel = "",
            _startEff = "", _startEffTip = "";
        private LCEfficiencyPreview _preview;

        protected override string Title => LCDesignSession.IsModify ? "Modify Launch Complex" : "New Launch Complex";
        protected override float MinWidth => 330;
        protected override string AgentName => "RP0.NewLC";
        protected override Vector2 DefaultPosition => new Vector2(Screen.width / 2f - 165, 120);

        /// <summary>Open with the legacy New or Modify Launch Complex window, while the new UI is on.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && LCDesignSession.IsOpen;
            set
            {
                if (!value && LCDesignSession.IsOpen)
                    KCT_GUI.CloseNewLC();
            }
        }

        /// <summary>The legacy window isn't drawn while the new UI is on.</summary>
        public override bool HasLegacyWindow => false;

        public override bool AvailableInScene =>
            SpaceCenterManagement.Instance?.ActiveSC != null && SCMSaveSettings.Instance?.Enabled == true && !Milestones.NewspaperUI.IsOpen &&
            (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedSceneIsEditor || HighLogic.LoadedSceneIsFlight ||
             HighLogic.LoadedScene == GameScenes.TRACKSTATION);

        protected override void BuildContents(KodeWindow w)
        {
            LCDesignSession.Refresh();
            _builtShape = Shape();
            UpdateTexts();

            LCData data = Design.Data;
            LaunchComplex lc = LCDesignSession.ExistingLC;
            bool isHangar = LCDesignSession.IsHangar;
            UIObject root = w.Root;

            if (lc != null)
                CurrentStats(w, root, lc);
            else
            {
                KodeWindow.PropertyGrid name = w.Properties(root);
                name.FlexibleColumn = 2;
                Layout row = name.Field("Name", () => data.Name ?? "", s => data.Name = s, 200, kind: FieldKind.Text,
                    valid: () => LCActions.IsValidName(data.Name));
                TMP_InputField field = row.GetComponentInChildren<TMP_InputField>();
                field.characterLimit = LCActions.MaxNameChars;
            }

            KodeWindow.Header(root, lc != null ? "New limits" : "Limits", true);
            KodeWindow.PropertyGrid g = w.Properties(root);
            if (!isHangar)
            {
                g.Field("Maximum tonnage", () => _massText.Of(data.massMax), s => data.massMax = (float)Whole(s), FieldWidth, "t", range: TonnageRange);
                Layout min = g.Value("Minimum tonnage", () => _minTonnage, "t", ValueTemplate);
                ToneRow(w, min, () => Design.IsEditorVesselBelowMinTonnage ? Tone.Warn : Tone.Normal);
                Tooltips.Add(min.gameObject, () => Design.IsEditorVesselBelowMinTonnage ? "The vessel in the editor is lighter than this." : null);
                Layout up = g.Value("Upgrade limit", () => _upgradeLimit, "t", ValueTemplate);
                ToneRow(w, up, () => Design.IsAboveUpgradeLimit ? Tone.Warn : Tone.Normal);
                Tooltips.Add(up.gameObject, "The highest maximum tonnage this launch complex can be changed to");
                Layout down = g.Value("Downgrade limit", () => _downgradeLimit, "t", ValueTemplate);
                ToneRow(w, down, () => Design.IsBelowDowngradeLimit ? Tone.Warn : Tone.Normal);
                Tooltips.Add(down.gameObject, "The lowest maximum tonnage this launch complex can be changed to");
            }
            g.Field("Length", () => _lengthText.Of(data.sizeMax.z), s => data.sizeMax.z = (float)Whole(s), FieldWidth, "m", range: SizeRange);
            g.Field("Width", () => _widthText.Of(data.sizeMax.x), s => data.sizeMax.x = (float)Whole(s), FieldWidth, "m", range: SizeRange);
            g.Field("Height", () => _heightText.Of(data.sizeMax.y), s => data.sizeMax.y = (float)Whole(s), FieldWidth, "m", range: SizeRange);
            if (LCDesignSession.CanSetHumanRated)
                g.Switch("Human-rated", () => data.isHumanRated, v => data.isHumanRated = v);

            w.Section(root, "Resources", false, body => Resources(w, body), "RP0.NewLC.Resources");

            Costs(w, root, lc != null);
            if (!isHangar)
                Efficiency(w, root);

            UnityEngine.UI.Toggle assign = w.SwitchRow(root, lc != null ? "Reassign free engineers on completion" : "Assign free engineers on completion",
                () => Design.AssignEngineersOnComplete, v => Design.AssignEngineersOnComplete = v);
            Tooltips.Add(assign.gameObject, lc != null
                ? $"Unassigned engineers are assigned to this launch complex again when its renovation completes, up to {lc.Engineers:N0}"
                : "Unassigned engineers are assigned to this launch complex when its construction completes, up to its maximum");

            KodeWindow.ActionBarRow bar = KodeWindow.ActionBar(root, w);
            UIButton cancel = bar.Normal("Cancel", () => IsOpen = false);
            KodeWindow.NameButton(cancel, "cancel");
            if (lc != null)
            {
                UIButton existing = bar.Normal("Existing", LCDesignSession.ResetToExisting);
                KodeWindow.NameButton(existing, "existing");
                Tooltips.Add(existing.gameObject, "Set the stats back to those of the launch complex");
            }
            if (LCDesignSession.CanClean)
            {
                UIButton clean = bar.Normal("Clean", LCDesignSession.Clean);
                KodeWindow.NameButton(clean, "clean");
                Tooltips.Add(clean.gameObject, "Set the stats to support only the vessel in the editor, removing support for other vessels. " +
                    "Lowers the upkeep, for a longer renovation.");
            }
            UIButton build = null;
            build = bar.Primary(lc != null ? "Modify" : "Build", () => Build(build.gameObject));
            KodeWindow.NameButton(build, "build");
        }

        private void CurrentStats(KodeWindow w, UIObject root, LaunchComplex lc)
        {
            KodeWindow.Header(root, lc.Name, true);
            KodeWindow.PropertyGrid g = w.Properties(root);
            string mass = lc.SupportedMassAsPrettyText;
            string size = lc.SupportedSizeAsPrettyText;
            string human = lc.IsHumanRated ? "Yes" : "No";
            string engineers = lc.MaxEngineers.ToString("N0");
            double daily = LCDesign.GetDailyUpkeep(lc);
            string upkeep = Funds + (daily * 365.25d).ToString("N0");
            if (lc.LCType != LaunchComplexType.Hangar)
                g.Value("Tonnage limits", () => mass);
            g.Value("Size limits", () => size);
            g.Value("Human-rated", () => human);
            g.Value("Max engineers", () => engineers);
            Layout up = g.Value("Yearly upkeep", () => upkeep);
            string tip = $"Daily: {Funds}{daily:N1}";
            Tooltips.Add(up.gameObject, tip);
        }

        private void Resources(KodeWindow w, Layout body)
        {
            IReadOnlyList<string> names = Design.ResourceNames;
            if (names.Count == 0)
            {
                Note(w, body, "No resource can be supported.");
                return;
            }
            Note(w, body, "The amount of each resource that vessels built here can hold. 0: none.");
            KodeWindow.ScrollList(body, ResourceListHeight, out Layout list);
            KodeWindow.PropertyGrid g = w.Properties(list);
            _resourceTexts.Clear();
            for (int i = 0; i < names.Count; i++)
            {
                string name = names[i];
                var text = new NumText();
                _resourceTexts.Add(text);
                g.Field(name, () => text.Of(ResourceAmount(name)), s => Design.SetResourceAmount(name, Whole(s)), FieldWidth + 20, null,
                    range: ResourceRange);
            }
            if (LCDesignSession.CanClearResources)
            {
                UIButton clear = KodeWindow.Button(body, "Clear resources", LCDesignSession.ClearResources);
                KodeWindow.NameButton(clear, "clearResources");
                Tooltips.Add(clear.gameObject, "Remove the support of every resource");
            }
        }

        private void Costs(KodeWindow w, UIObject root, bool isModify)
        {
            LayoutPanel costs = KodeWindow.Box(root);
            w.Visible(costs.gameObject, () => Design.TotalCost > 0);
            KodeWindow.Header(costs, isModify ? "Renovation" : "Construction", true);
            KodeWindow.PropertyGrid g = w.Properties(costs);
            g.Value("Max engineers", () => _maxEngineers, null, ValueTemplate);
            Layout cost = g.Value(isModify ? "Modify cost" : "Build cost", () => _buildCost, null, ValueTemplate);
            Tooltips.Add(cost.gameObject, () => _buildCostTip);
            if (LCDesignSession.HasPads)
            {
                Layout pad = g.Value("Extra pad cost", () => _extraPadCost, null, ValueTemplate);
                Tooltips.Add(pad.gameObject, "Cost of each pad past the first, built once the launch complex is done");
            }
            Layout time = g.Value("Est. construction time", () => _buildTime, null, ValueTemplate);
            Tooltips.Add(time.gameObject, "At 100% work rate");
            Layout upkeep = g.Value("Est. yearly upkeep", () => _upkeep, null, ValueTemplate);
            Tooltips.Add(upkeep.gameObject, () => _upkeepTip);
            w.Visible(upkeep.gameObject, () => Design.HasUpkeep);
        }

        private void Efficiency(KodeWindow w, UIObject root)
        {
            LayoutPanel box = KodeWindow.Box(root);
            KodeWindow.Header(box, "Efficiency", true);
            KodeWindow.PropertyGrid g = w.Properties(box);
            g.Value("Closest existing LC", () => _closest, null, "Launch Complex 00");
            g.Value("Commonality", () => _commonality, null, "100 %");
            Layout row = g.Row();
            KodeWindow.Space(row, 0);
            w.BoundLabel(row, "Uses shared efficiency", () => _startEffLabel);
            UIText v = w.BoundLabel(row, "100.0 %", () => _startEff);
            v.tmpText.alignment = TextAlignmentOptions.Right;
            Tooltips.Add(row.gameObject, () => _startEffTip);
        }

        private void Build(GameObject owner)
        {
            switch (LCDesignSession.Validate())
            {
                case LCDesign.ValidationResult.NoSize: Warn("Enter a valid size."); return;
                case LCDesign.ValidationResult.InvalidTonnage: Warn("Enter a valid tonnage limit."); return;
                case LCDesign.ValidationResult.AboveUpgradeLimit: Warn($"The tonnage can't be upgraded above {_upgradeLimit} t."); return;
                case LCDesign.ValidationResult.BelowDowngradeLimit: Warn($"The tonnage can't be downgraded below {_downgradeLimit} t."); return;
                case LCDesign.ValidationResult.LCBusy: Warn("Wait for every rollout, rollback and recovery at this launch complex to finish."); return;
                case LCDesign.ValidationResult.NoName: Warn("Enter a name for the new launch complex."); return;
                case LCDesign.ValidationResult.NameTaken: Warn("Another launch complex has this name."); return;
            }
            string verb = LCDesignSession.IsModify ? "Modify" : "Build";
            if (LCDesignSession.IsIncompatibleWithEditorVessel)
                Dialogs.Confirm(owner, "Vessel won't fit",
                    "The vessel in the editor doesn't fit these limits or supported resources. Start the construction anyway?",
                    verb, Commit, false);
            else
                Commit();
        }

        private static void Commit()
        {
            string name = Design.Data.Name;
            bool reassign = Design.AssignEngineersOnComplete;
            switch (LCDesignSession.Commit(out List<VesselProject> unsupported))
            {
                case LCDesign.CommitResult.VesselsUnsupported:
                    var names = new List<string>();
                    foreach (VesselProject vp in unsupported)
                        names.Add(vp.shipName);
                    Warn("These limits and resources don't support these vessels of the launch complex:\n• " + string.Join("\n• ", names) +
                        "\nScrap them, or choose limits that still support them.");
                    break;
                case LCDesign.CommitResult.RenovationStarted:
                    Toasts.Show($"Renovation of {name} begun. Its engineers were unassigned. " +
                        (reassign ? "They come back, if free, when it is done." : $"Assign engineers to {name} again when it is done."),
                        ToastSeverity.Info);
                    break;
            }
        }

        protected override void BeforeSync()
        {
            if (!LCDesignSession.IsOpen)
                return;
            LCDesignSession.Refresh();
            if (Shape() != _builtShape)
            {
                RequestRebuild();
                return;
            }
            UpdateTexts();
        }

        // what the window's rows depend on: a change builds it again
        private static int Shape()
        {
            LaunchComplex lc = LCDesignSession.ExistingLC;
            int hash = LCDesignSession.IsModify ? 1 : 0;
            hash = hash * 31 + (lc?.ID.GetHashCode() ?? 0);
            hash = hash * 31 + (lc?.Name?.GetHashCode() ?? 0);
            hash = hash * 31 + Design.ResourceNames.Count;
            hash = hash * 31 + (HighLogic.LoadedSceneIsEditor ? 1 : 0);
            return hash;
        }

        private void UpdateTexts()
        {
            LCData data = Design.Data;
            if (Design.MinTonnage != _shownMin || data.MaxPossibleMass != _shownUp || data.MinPossibleMass != _shownDown)
            {
                _shownMin = Design.MinTonnage;
                _shownUp = data.MaxPossibleMass;
                _shownDown = data.MinPossibleMass;
                _minTonnage = _shownMin.ToString("N0");
                _upgradeLimit = ((int)_shownUp).ToString("N0");
                _downgradeLimit = ((int)_shownDown).ToString("N0");
            }

            double engineers = Design.MaxEngineers;
            if (engineers != _shownEngineers || Design.BuildCost != _shownCost || Design.BuildTime != _shownTime || Design.DailyUpkeep != _shownUpkeep)
            {
                _shownEngineers = engineers;
                _shownCost = Design.BuildCost;
                _shownTime = Design.BuildTime;
                _shownUpkeep = Design.DailyUpkeep;
                _maxEngineers = engineers.ToString("N0");
                _buildCost = Funds + _shownCost.ToString("N0");
                _buildCostTip = $"Daily: {Funds}{Design.BuildCostPerDay:N1}";
                _extraPadCost = Funds + Design.AdditionalPadBuildCost.ToString("N0");
                _buildTime = RP0DTUtils.PrintDateDelta(_shownTime, includeTime: false);
                _upkeep = Funds + (_shownUpkeep * 365.25d).ToString("N0");
                _upkeepTip = $"Daily: {Funds}{_shownUpkeep:N1}";
            }

            if (LCDesignSession.IsHangar)
                return;
            _preview = Design.GetEfficiencyPreview();
            string closest = _preview.Closeness > 0 ? _preview.Closest.FirstLCName() : null;
            if (_preview.Closeness != _shownCloseness || _preview.StartingEfficiency != _shownStart || closest != _closestName)
            {
                _shownCloseness = _preview.Closeness;
                _shownStart = _preview.StartingEfficiency;
                _closestName = closest;
                _closest = closest ?? "None";
                _commonality = _shownCloseness.ToString("P0");
                _startEff = _shownStart.ToString("P1");
                if (_preview.IsShared)
                {
                    _startEffLabel = "Uses shared efficiency";
                    _startEffTip = "Gains in efficiency are fully shared between these two launch complexes.";
                }
                else
                {
                    _startEffLabel = "Starting efficiency";
                    _startEffTip = "From the efficiency of the closest launch complex, if any, and the tech level. Worked out again when this launch complex becomes operational.";
                }
            }
        }

        private static double ResourceAmount(string name) =>
            Design.Data.resourcesHandled.TryGetValue(name, out double amount) ? Math.Ceiling(amount) : 0d;

        private static void ToneRow(KodeWindow w, Layout row, Func<Tone> tone)
        {
            foreach (TMP_Text t in row.GetComponentsInChildren<TMP_Text>())
                w.ToneText(t, tone);
        }

        // the design refused and why: a message the player must close, not tied to this window
        private static void Warn(string text) =>
            Dialogs.Message(KodeUIHost.Get<NewLCView>().Window?.Root.gameObject, LCDesignSession.IsModify ? "Cannot modify" : "Cannot build", text);

        private static void Note(KodeWindow w, UIObject parent, string text)
        {
            UIText t = w.Wrap(w.BoundLabel(parent, () => text, true));
            KodeWindow.ToneText(t, Tone.Dim);
        }

        /// <summary>Whole numbers from <paramref name="min"/> up to <paramref name="digits"/> digits.</summary>
        private static NumberRange WholeRange(double min, int digits) =>
            new NumberRange { Min = min, Max = Math.Pow(10, digits) - 1, Parser = ParseWhole };

        private static bool ParseWhole(string text, out double value)
        {
            bool ok = long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long v);
            value = v;
            return ok;
        }

        private static double Whole(string text) => ParseWhole(text, out double v) ? v : 0d;

        /// <summary>A number's text for a field, made again only when the number changes.</summary>
        private sealed class NumText
        {
            private double _value = double.NaN;
            private string _text = "";

            public string Of(double value)
            {
                if (value != _value)
                {
                    _value = value;
                    _text = value.ToString("F0", CultureInfo.InvariantCulture);
                }
                return _text;
            }
        }
    }
}
