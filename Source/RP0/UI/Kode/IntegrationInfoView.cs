using System.Collections.Generic;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using KSP.Localization;
using ROUtils;
using TMPro;
using UnityEngine;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// Integration Info, in the editor: the integration time and costs of the vessel at the active launch complex, and the
    /// controls to pick, build or modify that complex. While a vessel of an integration list is edited it shows the edit's
    /// progress and saves or cancels the edits.
    /// </summary>
    public class IntegrationInfoView : RP1View
    {
        private const float RefreshInterval = 0.1f;
        private const float AvionicsRefreshInterval = 0.25f;
        private const float Width = 320;
        private const string TimeTemplate = "000y 000d 00h at 100 %";
        private const string FundsTemplate = Funds + "000,000,000.0";
        private const string AvionicsTemplate = "Insufficient: 0,000.0 / 0,000.0 t";
        private const int MaxFailedChecks = 5;

        private readonly EditorBuildReport _build = new EditorBuildReport();
        private readonly EditorEditReport _edit = new EditorEditReport();
        private readonly EditorAvionicsReport _avionics = new EditorAvionicsReport();
        private readonly List<string> _checks = new List<string>();

        private bool _builtEditMode;
        private float _nextRefresh;
        private float _nextAvionicsRefresh;
        private EditorLCState _lcState;
        private bool _canModify = true;
        private bool _canFillTanks;

        // texts shown, refreshed by Refresh
        private string _integrationTime = "", _rolloutTime = "", _leader = "", _engineerCap = "", _salary = "", _launchCost = "";
        private string _unlockCost = "", _toolingCost = "", _unlockCredit = "", _bp = "", _ec = "", _techs = "", _warning = "";
        private string _lcName = "", _lcTip = "", _lcProblem = "", _lcProblemTip = "", _lcSummary = "", _modifyTip = "";
        private string _original = "", _edited = "", _remaining = "", _remainingTip = "";
        private string _avionicsText = "";

        protected override string Title => "Integration Info";
        protected override float MinWidth => Width;
        protected override string AgentName => "RP0.IntegrationInfo";
        protected override Vector2 DefaultPosition => new Vector2(Screen.width / 3.5f, Screen.height / 3.5f);

        /// <summary>Open with the legacy Integration Info window, while the new UI is on.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.GUIStates.ShowEditorGUI;
            set
            {
                KCT_GUI.GUIStates.ShowEditorGUI = value;
                KCT_GUI.OnMainGuiVisibilityChanged();
            }
        }

        public override bool AvailableInScene =>
            HighLogic.LoadedSceneIsEditor && EditorLogic.fetch?.ship != null && SpaceCenterManagement.Instance?.ActiveSC != null &&
            SCMSaveSettings.Instance?.Enabled == true && !Milestones.NewspaperUI.IsOpen;

        private static bool Editing => SpaceCenterManagement.EditorShipEditingMode;

        protected override void BuildContents(KodeWindow w)
        {
            _builtEditMode = Editing;
            Refresh();
            WindowLinks.Detail<VesselView>(w);
            WindowLinks.Window(w, WindowIcons.SpaceCenter, "management", "Space Center Management", () => KCT_GUI.GUIStates.ShowBuildList, KCT_GUI.ToggleBuildListFromEditor);
            if (_builtEditMode)
                EditMode(w, w.Root);
            else
                BuildMode(w, w.Root);
        }

        // the leader effect on the rollout rate is read again the next time the window opens
        protected override void OnHidden() => EditorIntegration.ResetRolloutRateLeader();

        // ---- build mode ----

        private void BuildMode(KodeWindow w, UIObject root)
        {
            KodeWindow.PropertyGrid g = RateField(w, root, () => _build.BuildPoints);
            Layout time = g.Value("Integration time", () => _integrationTime, null, TimeTemplate);
            Tooltips.Add(time.gameObject, "Time to integrate the vessel at the rate above, and the efficiency of the LC now");
            Layout rollout = g.Value("Rollout time", () => _rolloutTime, null, TimeTemplate);
            Tooltips.Add(rollout.gameObject, "Uses the predicted efficiency after integration is complete.");
            w.Visible(rollout.gameObject, () => _build.HasRollout);
            Layout leader = g.Value("Leader effect on integration", () => _leader, null, "+000 %");
            w.Visible(leader.gameObject, () => _build.HasLeaderEffect);
            Layout cap = g.Value("Engineer cap", () => _engineerCap, null, "00,000");
            Tooltips.Add(cap.gameObject, "The most engineers that can work on this vessel");
            w.Visible(cap.gameObject, () => _build.ShowEngineerCap);
            Layout salary = g.Value("Net salary", () => _salary, null, FundsTemplate);
            Tooltips.Add(salary.gameObject, "The extra salary paid above the idle rate for these engineers");
            w.Visible(salary.gameObject, () => _build.HasNetSalary);
            Layout launch = g.Value("Launch cost", () => _launchCost, null, FundsTemplate + " + " + FundsTemplate);
            Tooltips.Add(launch.gameObject, "Launch costs consist of rollout + pad reconditioning");
            w.Visible(launch.gameObject, () => _build.HasLaunchCost);
            Layout unlock = g.Value("Unlock cost", () => _unlockCost, null, FundsTemplate);
            w.Visible(unlock.gameObject, () => _build.HasUnlockCost);
            Layout tooling = g.Value("Tooling cost", () => _toolingCost, null, FundsTemplate);
            w.Visible(tooling.gameObject, () => _build.HasToolingCost);
            Layout credit = g.Value("Unlock credit", () => _unlockCredit, null, FundsTemplate);
            w.Visible(credit.gameObject, () => _build.ShowUnlockCredit);
            Layout bp = g.Value("BP cost", () => _bp, null, "000,000,000");
            w.Visible(bp.gameObject, () => EditorIntegration.ShowDebugFigures);
            Layout ec = g.Value("Effective cost", () => _ec, null, "000,000,000");
            w.Visible(ec.gameObject, () => EditorIntegration.ShowDebugFigures);
            AvionicsRow(w, g);

            UIText techs = Note(w, root, () => _techs);
            w.Visible(KodeWindow.CellOf(techs), () => _build.RequiredTechTitles.Count > 0);
            UIText warning = w.Wrap(w.BoundLabel(root, () => _warning, true));
            KodeWindow.ToneText(warning, Tone.Caution);
            w.Visible(KodeWindow.CellOf(warning), () => _warning.Length > 0);

            UIButton airlaunch = KodeWindow.Button(root, "Airlaunch Capability", KCT_GUI.ToggleAirlaunchCapability, true);
            KodeWindow.NameButton(airlaunch, "airlaunch");
            Tooltips.Add(airlaunch.gameObject, "Show or hide which carrier aircraft can airlaunch this vessel");
            w.Visible(airlaunch.gameObject, () => _build.ShowAirlaunchCapability);

            Layout actions = KodeWindow.Row(root);
            UIButton simulate = KodeWindow.Button(actions, "Simulate", () => KCT_GUI.OpenSimulationConfig(), true);
            KodeWindow.NameButton(simulate, "simulate");
            Tooltips.Add(simulate.gameObject, "Set up a simulation of this vessel");
            UIButton integrate = KodeWindow.Button(actions, "Integrate", () =>
            {
                EditorIntegration.Integrate();
                RefreshSoon();
            }, ButtonRole.Primary, true);
            KodeWindow.NameButton(integrate, "integrate");
            Tooltips.Add(integrate.gameObject, "Add this vessel to the integration list of the active launch complex");
            w.Visible(integrate.gameObject, () => EditorIntegration.ShowIntegrate);

            Layout lc = w.Section(root, "Launch complex", true, box => LCControls(w, box), "RP0.IntegrationInfo/LC", () => _lcSummary);
            ShowSummary(lc);
        }

        /// <summary>
        /// Makes the line at the end of a section's header visible. It has the title's margins, which leave too little height
        /// for its bigger font, so the text is cut away as a whole.
        /// </summary>
        private static void ShowSummary(Layout section)
        {
            Transform header = section.transform.parent.GetChild(section.transform.GetSiblingIndex() - 1);
            TMP_Text[] texts = header.GetComponentsInChildren<TMP_Text>(true);
            texts[texts.Length - 1].margin = Vector4.zero;
        }

        private void LCControls(KodeWindow w, UIObject box)
        {
            Layout r = KodeWindow.Row(box);
            UIButton prev = KodeWindow.Button(r, "<", () => Cycle(false));
            KodeWindow.NameButton(prev, "lc.prev");
            Tooltips.Add(prev.gameObject, "Select the previous launch complex");
            w.Visible(prev.gameObject, () => _lcState == EditorLCState.RightType && EditorIntegration.CanCycleLCsNow);
            UIText name = w.BoundLabel(r, () => _lcName, true);
            name.tmpText.alignment = TextAlignmentOptions.Center;
            Tooltips.Add(name.gameObject, () => _lcTip);
            w.Visible(KodeWindow.CellOf(name), () => _lcState == EditorLCState.RightType);
            UIButton next = KodeWindow.Button(r, ">", () => Cycle(true));
            KodeWindow.NameButton(next, "lc.next");
            Tooltips.Add(next.gameObject, "Select the next launch complex");
            w.Visible(next.gameObject, () => _lcState == EditorLCState.RightType && EditorIntegration.CanCycleLCsNow);

            UIButton toLC = KodeWindow.Button(r, "Switch to LC", () =>
            {
                EditorIntegration.SwitchToLC();
                RefreshSoon();
            }, true);
            KodeWindow.NameButton(toLC, "lc.switchToLC");
            Tooltips.Add(toLC.gameObject, "The Hangar is currently selected; this will switch to a launch complex, needed for rockets.");
            w.Visible(toLC.gameObject, () => _lcState == EditorLCState.CanSwitchToLC);
            UIButton toHangar = KodeWindow.Button(r, "Switch to Hangar", () =>
            {
                EditorIntegration.SwitchToHangar();
                RefreshSoon();
            }, true);
            KodeWindow.NameButton(toHangar, "lc.switchToHangar");
            Tooltips.Add(toHangar.gameObject, "A launch complex is currently selected; this will switch to the Hangar, needed for planes.");
            w.Visible(toHangar.gameObject, () => _lcState == EditorLCState.CanSwitchToHangar);
            UIText problem = w.BoundLabel(r, () => _lcProblem, true);
            problem.tmpText.alignment = TextAlignmentOptions.Center;
            KodeWindow.ToneText(problem, Tone.Caution);
            Tooltips.Add(problem.gameObject, () => _lcProblemTip);
            w.Visible(KodeWindow.CellOf(problem), () => _lcProblem.Length > 0);

            Layout r2 = KodeWindow.Row(box);
            UIButton newLC = KodeWindow.Button(r2, "New LC", () =>
            {
                if (!KCT_GUI.TryOpenNewLCForEditorVessel())
                    BuildVesselFirst();
            }, true);
            KodeWindow.NameButton(newLC, "lc.new");
            Tooltips.Add(newLC.gameObject, "Build a new launch complex to support this vessel, with a margin of 10% to vessel mass and size upgrades.");
            w.Visible(newLC.gameObject, () => EditorIntegration.CanBuildNewLC);
            UIButton modify = KodeWindow.Button(r2, "Modify", () =>
            {
                if (!KCT_GUI.TryOpenModifyLC())
                    BuildVesselFirst();
            }, true);
            KodeWindow.NameButton(modify, "lc.modify");
            Tooltips.Add(modify.gameObject, () => _modifyTip);
            w.ToneText(modify.ChildText.tmpText, () => _canModify ? Tone.Normal : Tone.Caution, true);
            w.Visible(modify.gameObject, () => _lcState == EditorLCState.RightType);
        }

        private void Cycle(bool next)
        {
            EditorIntegration.CycleLC(next);
            RefreshSoon();
        }

        private void BuildVesselFirst() =>
            Dialogs.Message(Window.Root.gameObject, Localizer.Format("#rp0_Editor_LC_BuildVesselFirst_Title"),
                Localizer.Format("#rp0_Editor_LC_BuildVesselFirst_Text"));

        // ---- edit mode ----

        private void EditMode(KodeWindow w, UIObject root)
        {
            KodeWindow.PropertyGrid g = w.Properties(root);
            Layout original = g.Value("Integrated before the edits", () => _original, null, "100.00 %");
            Tooltips.Add(original.gameObject, "How much of the vessel was integrated before it was edited");
            Layout edited = g.Value("Integrated after the edits", () => _edited, null, "100.00 %");
            Tooltips.Add(edited.gameObject, "How much of the edited vessel counts as integrated");

            KodeWindow.PropertyGrid rate = RateField(w, root, () => _edit.BuildPoints);
            Layout remaining = rate.Value("Remaining", () => _remaining, null, TimeTemplate);
            Tooltips.Add(remaining.gameObject, () => _remainingTip);
            Layout rollout = rate.Value("Rollout time", () => _rolloutTime, null, TimeTemplate);
            w.Visible(rollout.gameObject, () => _edit.HasRollout);
            Layout cap = rate.Value("Engineer cap", () => _engineerCap, null, "00,000");
            Tooltips.Add(cap.gameObject, "The most engineers that can work on this vessel");
            w.Visible(cap.gameObject, () => _edit.ShowEngineerCap);
            AvionicsRow(w, rate);

            Layout actions = KodeWindow.Row(root);
            UIButton save = KodeWindow.Button(actions, "Save edits", () => KCTUtilities.TrySaveShipEdits(SpaceCenterManagement.Instance.EditedVessel), ButtonRole.Primary, true);
            KodeWindow.NameButton(save, "save");
            Tooltips.Add(save.gameObject, "Save the edits to the vessel and go back to the Space Center");
            UIButton cancel = null;
            cancel = KodeWindow.Button(actions, "Cancel edits", () => Dialogs.Confirm(cancel.gameObject, "Throw away edits",
                "Throw away the edits to this vessel and go back to the Space Center?", "Throw away", EditorIntegration.CancelEdits), true);
            KodeWindow.NameButton(cancel, "cancel");
            Tooltips.Add(cancel.gameObject, "Throw away the edits and go back to the Space Center");

            Layout more = KodeWindow.Row(root);
            UIButton simulate = KodeWindow.Button(more, "Simulate", () => KCT_GUI.OpenSimulationConfig(SpaceCenterManagement.Instance.EditedVessel), true);
            KodeWindow.NameButton(simulate, "simulate");
            Tooltips.Add(simulate.gameObject, "Set up a simulation of the vessel as it is in the editor");
            UIButton fill = KodeWindow.Button(more, "Fill tanks", () =>
            {
                EditorIntegration.FillTanks();
                RefreshSoon();
            }, true);
            KodeWindow.NameButton(fill, "fillTanks");
            Tooltips.Add(fill.gameObject, "Fill the fuel tanks of the vessel");
            w.Visible(fill.gameObject, () => _canFillTanks);
        }

        // ---- building blocks ----

        /// <summary>
        /// The integration rate field and the buttons that set it, in a grid that the caller adds the times to.
        /// </summary>
        private KodeWindow.PropertyGrid RateField(KodeWindow w, UIObject root, System.Func<double> buildPoints)
        {
            KodeWindow.PropertyGrid g = w.Properties(root);
            g.Field("Integration rate", () => EditorIntegration.RateText ?? "", s =>
            {
                EditorIntegration.RateText = s;
                RefreshSoon();
            }, 90, "BP/s", null, FieldKind.Number, new NumberRange { Min = 0 });

            Layout r = KodeWindow.Row(root);
            KodeWindow.ToneText(KodeWindow.Label(r, "Rate with"), Tone.Dim);
            UIButton current = KodeWindow.Button(r, "Current engineers", () =>
            {
                EditorIntegration.ResetRate();
                RefreshSoon();
            }, true);
            KodeWindow.NameButton(current, "rate.current");
            Tooltips.Add(current.gameObject, "Show the times for the engineers the launch complex has now");
            UIButton max = KodeWindow.Button(r, "Max engineers", () =>
            {
                EditorIntegration.UseMaxEngineersRate(buildPoints());
                RefreshSoon();
            }, true);
            KodeWindow.NameButton(max, "rate.max");
            Tooltips.Add(max.gameObject, "Show the times for as many engineers as the vessel can use");

            return w.Properties(root);
        }

        /// <summary>The mass the avionics can control next to the mass of the vessel, red while the avionics aren't enough.</summary>
        private void AvionicsRow(KodeWindow w, KodeWindow.PropertyGrid g)
        {
            Layout row = g.Row();
            KodeWindow.Space(row, 0);
            KodeWindow.Label(row, "Avionics");
            UIText value = w.BoundLabel(row, AvionicsTemplate, () => _avionicsText);
            value.tmpText.alignment = TextAlignmentOptions.Right;
            w.ToneText(value, () => _avionics.Sufficient ? Tone.Normal : Tone.Bad);
            Tooltips.Add(row.gameObject, "The mass the avionics can control / the mass of the vessel");
            w.Visible(row.gameObject, () => _avionics.HasParts);
        }

        private static UIText Note(KodeWindow w, UIObject parent, System.Func<string> text)
        {
            UIText t = w.Wrap(w.BoundLabel(parent, text, true));
            KodeWindow.ToneText(t, Tone.Dim);
            return t;
        }

        // ---- refresh ----

        protected override void BeforeSync()
        {
            if (Editing != _builtEditMode)
            {
                RebuildRequested = true;
                return;
            }
            if (Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            Refresh();
        }

        /// <summary>Refreshes at the next frame, after an action changed what the window shows.</summary>
        private void RefreshSoon() => _nextRefresh = 0;

        private void Refresh()
        {
            RefreshAvionics();
            if (Editing)
                RefreshEdit();
            else
                RefreshBuild();
        }

        private void RefreshAvionics()
        {
            if (Time.unscaledTime < _nextAvionicsRefresh)
                return;
            _nextAvionicsRefresh = Time.unscaledTime + AvionicsRefreshInterval;
            _avionics.Update();
            string masses = $"{Tonnes(_avionics.SupportedMass)} / {Tonnes(_avionics.VesselMass)} t";
            _avionicsText = _avionics.Sufficient ? masses : "Insufficient: " + masses;
        }

        private static string Tonnes(float mass) => mass.ToString(mass < 100 ? "N2" : "N1");

        private void RefreshBuild()
        {
            EditorBuildReport r = _build;
            r.Update();
            r.UpdateRate(EditorIntegration.ParseRate(r.RateWithCurrentEngineers));

            _integrationTime = $"{(r.HasPositiveRate ? RP0DTUtils.PrintDateDeltaCompact(r.IntegrationTime, true, false) : "never")} at {r.Efficiency:P0}";
            _rolloutTime = $"{(r.HasPositiveRate ? RP0DTUtils.PrintDateDeltaCompact(r.RolloutTime, true, false) : "never")} at {r.EfficiencyAfterIntegration:P0}";
            _leader = LocalizationHandler.FormatRatioAsPercent(r.LeaderEffect);
            _engineerCap = r.EngineerCap.ToString("N0");
            _salary = Funds + r.NetSalary.ToString("N1");
            _launchCost = $"{Funds}{r.RolloutCost:N1} + {Funds}{r.ReconditionCost:N1}";
            _unlockCost = Funds + r.UnlockCost.ToString("N1");
            _toolingCost = Funds + r.ToolingCost.ToString("N1");
            _unlockCredit = Funds + r.UnlockCredit.ToString("N1");
            _bp = r.BuildPoints.ToString("N0");
            _ec = r.EffectiveCost.ToString("N0");
            _techs = r.RequiredTechTitles.Count > 0 ? "Needs: " + string.Join(", ", r.RequiredTechTitles) : "";
            _warning = Warning(r);

            LaunchComplex lc = SpaceCenterManagement.Instance.ActiveSC.ActiveLC;
            _lcState = EditorIntegration.GetLCState();
            _lcName = $"{lc.Name} ({lc.SupportedMassAsPrettyText})";
            _lcTip = $"Size limit: {lc.SupportedSizeAsPrettyText}\nHuman-rated: {(lc.IsHumanRated ? "Yes" : "No")}";
            _canModify = lc.CanModifyButton;
            string kind = lc.LCType == LaunchComplexType.Pad ? "launch complex" : "hangar";
            _modifyTip = $"Modify the {kind} to support the current vessel, keeping existing support where possible." +
                (_canModify ? "" : "\n\nCurrently in use! Only modifications that leave any in-progress vessels capable of being serviced by this complex will be permitted.");
            switch (_lcState)
            {
                case EditorLCState.NoLC:
                    _lcProblem = "No LC available";
                    _lcProblemTip = "Build a new one.";
                    break;
                case EditorLCState.NoLCSomeConstructing:
                    _lcProblem = "No LC available now";
                    _lcProblemTip = "There is no operational launch complex. Build a new one or wait for an existing one to finish construction.";
                    break;
                case EditorLCState.HangarUnavailable:
                    _lcProblem = "Hangar unavailable";
                    _lcProblemTip = "The Hangar is currently being modified.";
                    break;
                default:
                    _lcProblem = _lcProblemTip = "";
                    break;
            }
            _lcSummary = _lcProblem.Length > 0 ? _lcProblem : lc.Name;
        }

        private string Warning(EditorBuildReport r)
        {
            switch (r.LCCheck)
            {
                case EditorBuildReport.LCCheckResult.WrongLCType:
                    return "Wrong LC type: switch to " + (r.IsHangar ? "the Hangar." : "a rocket LC.");
                case EditorBuildReport.LCCheckResult.RequirementsNotMet:
                    _checks.Clear();
                    _checks.AddRange(r.FailedChecks);
                    if (_checks.Count > MaxFailedChecks)
                    {
                        int more = _checks.Count - (MaxFailedChecks - 1);
                        _checks.RemoveRange(MaxFailedChecks - 1, more);
                        _checks.Add($"... and {more} more errors");
                    }
                    return $"Cannot integrate at {(r.IsHangar ? "the Hangar" : "this LC")}:\n- {string.Join("\n- ", _checks)}\n" +
                        (r.IsHangar ? "Modify the Hangar." : "Modify the LC or select another LC.");
                default:
                    return "";
            }
        }

        private void RefreshEdit()
        {
            EditorEditReport r = _edit;
            r.Update();
            r.UpdateRate(EditorIntegration.ParseRate(r.RateWithCurrentEngineers));

            _original = r.OriginalCompletion.ToString("P2");
            _edited = r.NewCompletion.ToString("P2");
            _remaining = double.IsNaN(r.RemainingTime) ? "never" : RP0DTUtils.GetFormattedTime(r.RemainingTime, 0, false);
            _remainingTip = r.IsInIntegrationList
                ? "Time left takes efficiency increase into account based on vessel's current place in the integration list"
                : "Time left takes efficiency increase into account based on assuming vessel will be placed at head of integration list";
            _rolloutTime = $"{RP0DTUtils.GetFormattedTime(r.RolloutTime, 0, false)} at {r.RolloutEfficiency:P0}";
            _engineerCap = r.EngineerCap.ToString("N0");
            _canFillTanks = EditorIntegration.CanFillTanks;
        }
    }
}
