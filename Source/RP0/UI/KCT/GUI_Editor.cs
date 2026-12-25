using System;
using System.Collections.Generic;
using UniLinq;
using UnityEngine;
using ROUtils;

namespace RP0
{
    public static partial class KCT_GUI
    {
        public static Rect EditorWindowPosition = new Rect(Screen.width / 3.5f, Screen.height / 3.5f, 275, 135);
        public static string BuildRateForDisplay;

        private static bool _isEditorLocked = false;
        private static bool _wasShowBuildList = false;
        private static readonly GUIContent _gcMaxBuildRate = new GUIContent("M", "Display integration rate for max engineers");
        private static readonly GUIContent _gcCurBuildRate = new GUIContent("C", "Display integration rate for current engineers");
        private static readonly GUIContent _gcSwitchToLC = new GUIContent("Switch to LC", "The Hangar is currently selected; this will switch to a launch complex, needed for rockets.");
        private static readonly GUIContent _gcNoLCAvailable = new GUIContent("No LC Available", "Build a new one.");
        private static readonly GUIContent _gcNoLCAvailableSomeConstructing = new GUIContent("No LC Available Now", "There is no operational launch complex. Build a new one or wait for an existing one to finish construction.");
        private static readonly GUIContent _gcNewLC = new GUIContent("New LC", "Build a new launch complex to support this vessel, with a margin of 10% to vessel mass and size upgrades.");
        private static readonly GUIContent _gcNoHangar = new GUIContent("Hangar Unavailable", "The Hangar is currently being modified.");
        private static readonly GUIContent _gcSwitchToHangar = new GUIContent("Switch to Hangar", "A Launch Complex is currently selected; this will switch to the Hangar, needed for planes.");
        private static readonly GUIContent _gcNonmatchingParts = new GUIContent("Toggle Non-Matching Part Highlights", "Red is differing cost. Yellow is differing mass. Blue is differing resources. Purple is no matching part name.");
        private static List<string> vesselFailedChecks = new List<string>();
        private static bool _highlightNonmatchingParts = false;
        private static readonly Dictionary<Part, KCTUtilities.PartCompareResult> _highlights = new Dictionary<Part, KCTUtilities.PartCompareResult>();

        // Rollout and refurbishment rate effects should not change when this window is open.
        private static double _cachedRolloutRateLeader = -1;
        private static double _cachedRefurbishmentRateLeader = -1;
        private static double CachedRolloutRateLeader
        {
            get
            {
                RefreshCachedRateLeaders();
                return _cachedRolloutRateLeader;
            }
        }

        private static void DrawAirlaunchCapabilityButton(VesselProject vessel)
        {
            if (vessel == null || Database.AirlaunchCarriers.Count == 0)
                return;

            if (GUILayout.Button("Airlaunch Capability"))
            {
                _airlaunchCapabilityWindowPosition.height = 1;
                GUIStates.ShowAirlaunchCapability = !GUIStates.ShowAirlaunchCapability;
            }
        }

        private static double CachedRefurbishmentRateLeader
        {
            get
            {
                RefreshCachedRateLeaders();
                return _cachedRefurbishmentRateLeader;
            }
        }

        private static void RefreshCachedRateLeaders()
        {
            if (_cachedRolloutRateLeader >= 0 && !_rolloutTimeNeedsUpdate)
                return;

            _cachedRolloutRateLeader = CurrencyUtils.Rate(TransactionReasonsRP0.RateRollout);
            _cachedRefurbishmentRateLeader = CurrencyUtils.Rate(TransactionReasonsRP0.RateRefurbishment);
            _rolloutTimeNeedsUpdate = false;
        }

        private static string RefurbishmentProjectionTooltip
        {
            get
            {
                RecoveryTechSettings rec = Database.SettingsRecovery;
                string tooltip = "Projected cost for a dry landing with your purchased refurbishment upgrades. " +
                    $"Splashing down multiplies time by {rec.SplashdownPenaltyMult:0.##}x and if you land at KSC by 0.8x.";
                if (EditorDriver.editorFacility == EditorFacility.VAB && rec.VABCostSurcharge > 0d)
                    tooltip += $" Includes a {1d + rec.VABCostSurcharge:0.##}x cost for rockets, which refurbishment upgrades lower.";
                return tooltip;
            }
        }

        /// <summary>
        /// Forgets the highlights and merge list of the last edited vessel
        /// </summary>
        public static void ResetEditMode()
        {
            _highlightNonmatchingParts = false;
            _highlights.Clear();
            _showMergeSelectionList = false;
        }

        public static void DrawEditorGUI(int windowID)
        {
            if (EditorLogic.fetch == null)
            {
                return;
            }
            if (EditorWindowPosition.width < 275)    // the size keeps getting changed for some reason, so this will avoid that
            {
                EditorWindowPosition.width = 275;
                EditorWindowPosition.height = 1;
            }
            GUILayout.BeginVertical();
            if (!SpaceCenterManagement.EditorShipEditingMode)
            {
                RenderBuildMode();
            }
            else
            {
                RenderEditMode();
            }

            GUILayout.EndVertical();
            if (!Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
                GUI.DragWindow();

            CheckEditorLock();
            ClampWindow(ref EditorWindowPosition, strict: false);
        }

        private static void RenderBuildMode()
        {
            double buildPoints = SpaceCenterManagement.Instance.EditorVessel.buildPoints;
            double bpLeaderEffect = SpaceCenterManagement.Instance.EditorVessel.LeaderEffect
                * SpaceCenterManagement.Instance.ActiveSC.ActiveLC.StrategyRateMultiplier;
            double effic = SpaceCenterManagement.Instance.ActiveSC.ActiveLC.Efficiency;
            double rateWithCurEngis = KCTUtilities.GetBuildRate(SpaceCenterManagement.Instance.ActiveSC.ActiveLC, SpaceCenterManagement.Instance.EditorVessel.mass, SpaceCenterManagement.Instance.EditorVessel.buildPoints, SpaceCenterManagement.Instance.EditorVessel.humanRated, 0)
                * effic;
            int engineersUsed = Math.Min(
                SpaceCenterManagement.Instance.ActiveSC.ActiveLC.MaxEngineersFor(SpaceCenterManagement.Instance.EditorVessel.mass, SpaceCenterManagement.Instance.EditorVessel.buildPoints, SpaceCenterManagement.Instance.EditorVessel.humanRated),
                SpaceCenterManagement.Instance.ActiveSC.ActiveLC.Engineers
            );

            RenderBuildRateInputRow(buildPoints, rateWithCurEngis);

            if (KSP.UI.Screens.DebugToolbar.DebugScreenSpawner.Instance?.screen?.isShown ?? false)
            {
                GUILayout.Label($"BP Cost: {buildPoints:N0}");
                GUILayout.Label($"EC: {SpaceCenterManagement.Instance.EditorVessel.effectiveCost:N0}");
            }

            if (Math.Abs(bpLeaderEffect - 1) > 0.001d)
                GUILayout.Label($"Leader Effect on Integration Rate: {LocalizationHandler.FormatRatioAsPercent(bpLeaderEffect)}");

            if (double.TryParse(BuildRateForDisplay, out double bR))
            {
                double postEffic = effic;
                double buildTime = bR > 0d
                    ? (effic >= LCEfficiency.MaxEfficiency
                        ? buildPoints / (bR * bpLeaderEffect)
                        : SpaceCenterManagement.Instance.EditorVessel.CalculateTimeLeftForBuildRate(buildPoints, bR / effic * bpLeaderEffect, effic, out postEffic))
                    : 0d;
                GUILayout.Label($"Integration Time: {(bR > 0 ? RP0DTUtils.PrintDateDeltaCompact(buildTime, true, false) : "infinity")} at {effic:P0}");

                if (SpaceCenterManagement.EditorRolloutBP > 0)
                {
                    double rolloutBR = bR * CachedRolloutRateLeader / effic * postEffic;
                    GUILayout.Label(new GUIContent($"Rollout Time: {(bR > 0 ? RP0DTUtils.PrintDateDeltaCompact(SpaceCenterManagement.EditorRolloutBP / rolloutBR, true, false) : "infinity")} at {postEffic:P0}",
                        "Uses the predicted efficiency after integration is complete."));
                }

                if (SpaceCenterManagement.EditorRefurbishmentBP > 0)
                {
                    double refurbBR = bR * CachedRefurbishmentRateLeader / effic * postEffic;
                    GUILayout.Label(new GUIContent($"Refurbishment Time: {(bR > 0 ? RP0DTUtils.PrintDateDeltaCompact(SpaceCenterManagement.EditorRefurbishmentBP / refurbBR, true, false) : "infinity")} at {postEffic:P0}",
                        RefurbishmentProjectionTooltip));
                }
            }
            else
            {
                GUILayout.Label("Invalid Integration Rate");
            }

            if (EditorDriver.editorFacility == EditorFacility.SPH || (SpaceCenterManagement.Instance.ActiveSC.ActiveLC.LCType == LaunchComplexType.Pad && SpaceCenterManagement.Instance.ActiveSC.ActiveLC.IsHumanRated && !SpaceCenterManagement.Instance.EditorVessel.humanRated))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Engineer Cap:");
                GUILayout.Label((EditorDriver.editorFacility == EditorFacility.SPH ? SpaceCenterManagement.Instance.ActiveSC.Hangar : SpaceCenterManagement.Instance.ActiveSC.ActiveLC).MaxEngineersFor(SpaceCenterManagement.Instance.EditorVessel).ToString(), GetLabelRightAlignStyle());
                GUILayout.EndHorizontal();
            }

            RenderNetSalary(buildPoints, bR, rateWithCurEngis, engineersUsed, bpLeaderEffect);

            if (SpaceCenterManagement.EditorRolloutCost > 0)
            {
                double rolloutCost = -CurrencyUtils.Funds(TransactionReasonsRP0.RocketRollout, -SpaceCenterManagement.EditorRolloutCost);
                double recondCost = -CurrencyUtils.Funds(TransactionReasonsRP0.StructureRepair, -SpaceCenterManagement.EditorReconditionCost);
                GUILayout.Label(new GUIContent($"Launch Cost: √{rolloutCost:N1} + √{recondCost:N1}", "Launch costs consist of rollout + pad reconditioning"));
            }

            if (SpaceCenterManagement.EditorRefurbishmentCost > 0)
            {
                double refurbCost = -CurrencyUtils.Funds(TransactionReasonsRP0.VesselRefurbishment, -SpaceCenterManagement.EditorRefurbishmentCost);
                GUILayout.Label(new GUIContent($"Refurbishment Cost: √{refurbCost:N1}", RefurbishmentProjectionTooltip));
            }

            RenderUnlockAndToolingCosts();

            if (SpaceCenterManagement.EditorRequiredTechs.Count > 0)
            {
                string techLabel = string.Empty;
                foreach (string techId in SpaceCenterManagement.EditorRequiredTechs)
                {
                    string techName = ResearchAndDevelopment.GetTechnologyTitle(techId);

                    if (string.IsNullOrEmpty(techLabel))
                        techLabel = $"Needs: {techName}";
                    else
                        techLabel += $"\n       {techName}";
                }
                GUILayout.Label(techLabel);
            }

            // Check that the vessel can be built at the current LC. If it can't
            // show a warning with failure reasons.
            vesselFailedChecks.Clear();
            if (EditorLogic.fetch.ship.Parts.Count > 0)
            {
                bool isHangar = EditorDriver.editorFacility == EditorFacility.SPH;
                if (isHangar != (SpaceCenterManagement.Instance.ActiveSC.ActiveLC.LCType == LaunchComplexType.Hangar))
                {
                    GUILayout.Label("Warning: wrong LC type, switch to " + (isHangar ? "hangar" : "a rocket LC"), _yellowText);
                }
                else if (!SpaceCenterManagement.Instance.EditorVessel.MeetsFacilityRequirements(SpaceCenterManagement.Instance.ActiveSC.ActiveLC.Stats, vesselFailedChecks, true))
                {
                    int count = vesselFailedChecks.Count;
                    if (count > 5)
                    {
                        vesselFailedChecks.RemoveRange(4, count - 4);
                        vesselFailedChecks.Add($"... and {count - 4} more errors");
                    }
                    GUILayout.Label($"Warning: cannot integrate at "
                        + (isHangar ? "Hangar" : "this LC")
                        + ":\n- "
                        + String.Join("\n- ", vesselFailedChecks)
                        + (isHangar ? "\nModify Hangar" : "\nModify LC or select another LC"),
                        _yellowText);
                }

                if (isHangar)
                    DrawAirlaunchCapabilityButton(SpaceCenterManagement.Instance.EditorVessel);
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Simulate"))
            {
                _simulationConfigPosition.height = 1;
                EditorLogic.fetch.Lock(true, true, true, "KCTGUILock");
                GUIStates.ShowSimConfig = true;
                GameplayTips.Instance.CheckAndShowExcessECTip(EditorLogic.fetch.ship);
            }
            if (!KCTSettings.Instance.OverrideLaunchButton && GUILayout.Button("Integrate"))
            {
                KCTUtilities.TryAddVesselToBuildList();
                SpaceCenterManagement.Instance.IsEditorRecalcuationRequired = true;
            }
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Show/Hide Management"))
            {
                if (!GUIStates.ShowNewLC && !GUIStates.ShowModifyLC)
                    GUIStates.ShowBuildList = !GUIStates.ShowBuildList;
            }

            RenderEditorLaunchComplexControls();
        }

        private static void ShowBuildVesselFirstDialog()
        {
            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f),
                                         new Vector2(0.5f, 0.5f),
                                         "ShowBuildLVFirstDialog",
                                         "#rp0_Editor_LC_BuildVesselFirst_Title",
                                         "#rp0_Editor_LC_BuildVesselFirst_Text",
                                         "#autoLOC_190905",
                                         false,
                                         HighLogic.UISkin).HideGUIsWhilePopup();
        }

        private static void RenderEditorLaunchComplexControls()
        {
            LaunchComplex activeLC = SpaceCenterManagement.Instance.ActiveSC.ActiveLC;
            bool rightLC = (EditorDriver.editorFacility == EditorFacility.SPH) == (activeLC.LCType == LaunchComplexType.Hangar);
            int lcCount = SpaceCenterManagement.Instance.ActiveSC.LaunchComplexCountPad;

            GUILayout.BeginHorizontal();
            if (rightLC)
            {
                if (EditorDriver.editorFacility == EditorFacility.VAB)
                {
                    if (lcCount > 1 && !GUIStates.ShowModifyLC && GUILayout.Button("<<", GUILayout.ExpandWidth(false)))
                    {
                        SpaceCenterManagement.Instance.ActiveSC.SwitchToPrevLaunchComplex();
                        BuildRateForDisplay = null;
                    }
                }
                GUILayout.FlexibleSpace();
                string lcText = $"{activeLC.Name} ({activeLC.SupportedMassAsPrettyText})";
                string lcTooltip = $"Size limit: {activeLC.SupportedSizeAsPrettyText}\nHuman-Rated: {(activeLC.IsHumanRated ? "Yes" : "No")}";
                GUILayout.Label(new GUIContent(lcText, lcTooltip));
                GUILayout.FlexibleSpace();
                if (EditorDriver.editorFacility == EditorFacility.VAB)
                {
                    if (lcCount > 1 && !GUIStates.ShowModifyLC && GUILayout.Button(">>", GUILayout.ExpandWidth(false)))
                    {
                        SpaceCenterManagement.Instance.ActiveSC.SwitchToNextLaunchComplex();
                        BuildRateForDisplay = null;
                    }
                }
            }
            else
            {
                if (EditorDriver.editorFacility == EditorFacility.VAB)
                {
                    if (lcCount > 0)
                    {
                        if (GUILayout.Button(_gcSwitchToLC))
                            SpaceCenterManagement.Instance.ActiveSC.SwitchToNextLaunchComplex();
                    }
                    else
                    {
                        GUILayout.Label(SpaceCenterManagement.Instance.ActiveSC.LaunchComplexes.Count > 1 ? _gcNoLCAvailableSomeConstructing : _gcNoLCAvailable, GetLabelCenterAlignStyle());
                    }
                }
                else
                {
                    if (SpaceCenterManagement.Instance.ActiveSC.Hangar.IsOperational)
                    {
                        if (GUILayout.Button(_gcSwitchToHangar))
                            SpaceCenterManagement.Instance.ActiveSC.SwitchLaunchComplex(SpaceCenterManagement.Instance.ActiveSC.LaunchComplexes.IndexOf(SpaceCenterManagement.Instance.ActiveSC.Hangar));
                    }
                    else
                    {
                        GUILayout.Label(_gcNoHangar, GetLabelCenterAlignStyle());
                    }
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (EditorLogic.fetch.ship.shipFacility == EditorFacility.VAB && GUILayout.Button(_gcNewLC))
            {
                // The window is filled from EditorVessel, which can lag behind a ship that was just loaded.
                SpaceCenterManagement.Instance.EditorRecalculation();
                if (EditorLogic.fetch.ship.parts.Count == 0)
                {
                    ShowBuildVesselFirstDialog();
                }
                else
                {
                    SetFieldsFromVessel(SpaceCenterManagement.Instance.EditorVessel);

                    _wasShowBuildList = GUIStates.ShowBuildList;
                    GUIStates.ShowNewLC = true;
                    GUIStates.ShowLCResources = false;
                    GUIStates.ShowModifyLC = false;
                    GUIStates.ShowBuildList = false;
                    GUIStates.ShowBLPlus = false;
                    _centralWindowPosition.width = 300;
                    _centralWindowPosition.height = 1;
                }
            }
            if (rightLC)
            {
                bool canModify = activeLC.CanModifyButton;

                const string modifyFailTooltip = "\n\nCurrently in use! Only modifications that leave any in-progress vessels capable of being serviced by this complex will be permitted.";
                //if (GUILayout.Button(new GUIContent("Reconstruct",
                //    $"Perform a large reconstruction of the {(activeLC.LCType == LaunchComplexType.Pad ? "launch complex" : "hangar")} to best support the current vessel, removing support for any other variants.{(canModify ? string.Empty : modifyFailTooltip)}"),
                //    canModify ? GUI.skin.button : _yellowButton))
                //{
                //    if (EditorLogic.fetch.ship.parts.Count == 0)
                //    {
                //        ShowBuildVesselFirstDialog();
                //    }
                //    else
                //    {
                //        SetFieldsFromVessel(KerbalConstructionTimeData.Instance.EditorVessel, activeLC);

                //        _wasShowBuildList = GUIStates.ShowBuildList;
                //        GUIStates.ShowModifyLC = true;
                //        GUIStates.ShowBuildList = false;
                //        GUIStates.ShowBLPlus = false;
                //        GUIStates.ShowNewLC = false;
                //        GUIStates.ShowLCResources = false;
                //        _centralWindowPosition.width = 300;
                //    }
                //}
                if (GUILayout.Button(new GUIContent("Modify",
                    $"Modify the {(activeLC.LCType == LaunchComplexType.Pad ? "launch complex" : "hangar")} to support the current vessel, keeping existing support where possible.{(canModify ? string.Empty : modifyFailTooltip)}"),
                    canModify ? GUI.skin.button : _yellowButton))
                {
                    SpaceCenterManagement.Instance.EditorRecalculation();
                    if (EditorLogic.fetch.ship.parts.Count == 0)
                    {
                        ShowBuildVesselFirstDialog();
                    }
                    else
                    {
                        SetFieldsFromVesselKeepOld(SpaceCenterManagement.Instance.EditorVessel, activeLC);

                        _wasShowBuildList = GUIStates.ShowBuildList;
                        GUIStates.ShowModifyLC = true;
                        GUIStates.ShowBuildList = false;
                        GUIStates.ShowBLPlus = false;
                        GUIStates.ShowNewLC = false;
                        GUIStates.ShowLCResources = false;
                        _centralWindowPosition.width = 300;
                    }
                }
            }
            GUILayout.EndHorizontal();
        }

        private static void RenderNetSalary(double buildPoints, double bR, double rateWithCurEngis, int engineersUsed, double bpLeaderEffect)
        {
            if (bR <= 0d || rateWithCurEngis <= 0d)
                return;

            double effectiveEngCount = bR / rateWithCurEngis * engineersUsed;
            double salaryPerDayAboveIdle = Database.SettingsSC.salaryEngineers * (1d / 365.25d) * (1d - Database.SettingsSC.EngineerIdleSalaryMult);
            double cost = buildPoints / (bR * bpLeaderEffect) / 86400d * effectiveEngCount * salaryPerDayAboveIdle;
            GUILayout.Label(new GUIContent($"Net Salary: √{-CurrencyUtils.Funds(TransactionReasonsRP0.SalaryEngineers, -cost):N1}", "The extra salary paid above the idle rate for these engineers"));
        }

        private static void RenderUnlockAndToolingCosts()
        {
            bool showCredit = false;
            if (SpaceCenterManagement.EditorUnlockCosts > 0)
            {
                showCredit = true;
                GUILayout.Label($"Unlock Cost: √{SpaceCenterManagement.EditorUnlockCosts:N1}");
            }

            if (SpaceCenterManagement.EditorToolingCosts > 0)
            {
                showCredit = true;
                GUILayout.Label($"Tooling Cost: √{-CurrencyUtils.Funds(TransactionReasonsRP0.ToolingPurchase, -SpaceCenterManagement.EditorToolingCosts):N1}");
            }

            if (showCredit)
                GUILayout.Label($"Unlock Credit: √{UnlockCreditHandler.Instance.TotalCredit:N1}");
        }

        private static void RenderEditMode()
        {
            VesselProject editedVessel = SpaceCenterManagement.Instance.EditedVessel;
            double fullVesselBP = SpaceCenterManagement.Instance.EditorVessel.buildPoints;
            double bpLeaderEffect = SpaceCenterManagement.Instance.EditorVessel.LeaderEffect * editedVessel.LC.StrategyRateMultiplier;
            double effic = editedVessel.LC.Efficiency;
            GUILayout.Label($"Original: {Math.Max(0, SpaceCenterManagement.Instance.oldEditProgressPercentage):P2}");
            GUILayout.Label($"Edited: {SpaceCenterManagement.Instance.newEditProgressPercentage:P2}");
            double newProgressBP = SpaceCenterManagement.Instance.editProgressBP;
            
            double rateWithCurEngis = KCTUtilities.GetBuildRate(editedVessel.LC, SpaceCenterManagement.Instance.EditorVessel.mass, SpaceCenterManagement.Instance.EditorVessel.buildPoints, SpaceCenterManagement.Instance.EditorVessel.humanRated, 0)
                * effic;

            RenderBuildRateInputRow(fullVesselBP, rateWithCurEngis);

            if (Math.Abs(bpLeaderEffect - 1) > 0.001d)
                GUILayout.Label($"Leader Effect on Integration Rate: {LocalizationHandler.FormatRatioAsPercent(bpLeaderEffect)}");

            if (double.TryParse(BuildRateForDisplay, out double bR))
            {
                double startingEff = effic;
                double rolloutEff = effic;
                int idx = editedVessel.LC.BuildList.IndexOf(editedVessel);
                if (idx != -1 && bR > 0d && effic < LCEfficiency.MaxEfficiency)
                {
                    double brTrue = bR / effic * editedVessel.LC.StrategyRateMultiplier;
                    for (int i = 0; i < idx; ++i)
                    {
                        VesselProject ship = editedVessel.LC.BuildList[i];
                        ship.CalculateTimeLeftForBuildRate(ship.buildPoints - ship.progress, brTrue * ship.LeaderEffect, startingEff, out startingEff);
                    }
                }

                double buildPoints = Math.Abs(fullVesselBP - newProgressBP);
                double buildTime = bR > 0d
                    ? (effic >= LCEfficiency.MaxEfficiency
                        ? buildPoints / (bR * bpLeaderEffect)
                        : editedVessel.CalculateTimeLeftForBuildRate(buildPoints, bR / effic * bpLeaderEffect, startingEff, out rolloutEff))
                    : double.NaN;
                GUILayout.Label(new GUIContent($"Remaining: {RP0DTUtils.GetFormattedTime(buildTime, 0, false)}", 
                    idx == -1 ? "Time left takes efficiency increase into account based on assuming vessel will be placed at head of integration list" :
                    "Time left takes efficiency increase into account based on vessel's current place in the integration list"));

                if (SpaceCenterManagement.EditorRolloutBP > 0)
                {
                    double rolloutBR = bR * CachedRolloutRateLeader;
                    GUILayout.Label($"Rollout Time: {RP0DTUtils.GetFormattedTime(SpaceCenterManagement.EditorRolloutBP / (rolloutBR / effic * rolloutEff) , 0, false)} at {rolloutEff:P0}");
                }

                VesselProject editorVessel = SpaceCenterManagement.Instance.EditorVessel;
                int engineersUsed = Math.Min(
                    editedVessel.LC.MaxEngineersFor(editorVessel.mass, editorVessel.buildPoints, editorVessel.humanRated),
                    editedVessel.LC.Engineers);
                RenderNetSalary(buildPoints, bR, rateWithCurEngis, engineersUsed, bpLeaderEffect);
            }
            else
            {
                GUILayout.Label("Invalid Integration Rate");
            }

            double partCostDelta = SpaceCenterManagement.EditorPartCostDelta;
            if (Math.Abs(partCostDelta) >= 0.05d)
            {
                GUILayout.Label(new GUIContent(partCostDelta > 0d ? $"Parts Cost: √{partCostDelta:N1}" : $"Parts Refund: √{-partCostDelta:N1}",
                    "Charged when the edits are saved: the new vessel's part cost minus that of the vessel being edited and any merged vessels"));
            }

            RenderUnlockAndToolingCosts();

            GUILayout.BeginHorizontal();
            VesselProject curVessel = SpaceCenterManagement.Instance.EditorVessel;
            if (curVessel.LC != null && (EditorDriver.editorFacility == EditorFacility.SPH || (curVessel.LC.IsHumanRated && !curVessel.humanRated)))
            {
                GUILayout.Label("Engineer Cap:");
                GUILayout.Label(curVessel.LC.MaxEngineersFor(curVessel).ToString(), GetLabelRightAlignStyle());
            }
            else
            {
                GUILayout.Label(string.Empty);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save Edits"))
            {
                KCTUtilities.TrySaveShipEdits(editedVessel);
            }
            if (GUILayout.Button("Cancel Edits"))
            {
                RP0Debug.Log("Edits cancelled.");
                SpaceCenterManagement.ClearVesselEditMode();

                HighLogic.LoadScene(GameScenes.SPACECENTER);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Simulate"))
            {
                _simulationConfigPosition.height = 1;
                EditorLogic.fetch.Lock(true, true, true, "KCTGUILock");
                GUIStates.ShowSimConfig = true;

                SpaceCenterManagement.Instance.LaunchedVessel = new VesselProject(EditorLogic.fetch.ship, EditorLogic.fetch.launchSiteName, EditorLogic.FlagURL, true);
                SpaceCenterManagement.Instance.LaunchedVessel.LCID = editedVessel.LC.ID; // should already be correct, but just in case.
            }
            GUILayout.EndHorizontal();

            if (!SpaceCenterManagement.Instance.EditorVessel.AreTanksFull() &&
                GUILayout.Button("Fill Tanks"))
            {
                foreach (Part p in EditorLogic.fetch.ship.parts)
                {
                    //fill as part prefab would be filled?
                    if (KCTUtilities.PartIsProcedural(p))
                    {
                        foreach (PartResource rsc in p.Resources)
                        {
                            if ((Database.ResourceInfo.LCResourceTypes.ValueOrDefault(rsc.resourceName) & LCResourceType.Fuel) != 0 && rsc.flowState)
                            {
                                rsc.amount = rsc.maxAmount;
                            }
                        }
                    }
                    else
                    {
                        foreach (PartResource rsc in p.Resources)
                        {
                            if ((Database.ResourceInfo.LCResourceTypes.ValueOrDefault(rsc.resourceName) & LCResourceType.Fuel) != 0 && rsc.flowState)
                            {
                                PartResource templateRsc = p.partInfo.partPrefab.Resources.FirstOrDefault(r => r.resourceName == rsc.resourceName);
                                if (templateRsc != null)
                                    rsc.amount = templateRsc.amount;
                            }
                        }
                    }
                }
                GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
            }

            if (SpaceCenterManagement.Instance.nonmatchingParts.Count() > 0
                && GUILayout.Button(_gcNonmatchingParts, _highlightNonmatchingParts ? _greenButton : GUI.skin.button))
            {
                _highlightNonmatchingParts = !_highlightNonmatchingParts;
            }
            foreach (var kvp in _highlights)
            {
                // Unity's == null, not ?., so parts deleted since last frame are skipped
                if (kvp.Key != null)
                    kvp.Key.SetHighlightDefault();
            }
            _highlights.Clear();
            if (_highlightNonmatchingParts)
            {
                foreach (var kvp in SpaceCenterManagement.Instance.nonmatchingParts)
                {
                    Part p = kvp.Key;
                    if (p == null)
                        continue;
                    KCTUtilities.PartCompareResult result = kvp.Value;
                    p.SetHighlightType(Part.HighlightType.AlwaysOn);
                    switch (result)
                    {
                        case KCTUtilities.PartCompareResult.NAME_DIFF:
                            p.SetHighlightColor(Color.magenta);
                            break;
                        case KCTUtilities.PartCompareResult.COST_DIFF:
                            p.SetHighlightColor(Color.red);
                            break;
                        case KCTUtilities.PartCompareResult.MASS_DIFF:
                            p.SetHighlightColor(Color.yellow);
                            break;
                        case KCTUtilities.PartCompareResult.RESOURCES_DIFF:
                            p.SetHighlightColor(Color.blue);
                            break;
                        case KCTUtilities.PartCompareResult.NOT_PRESENT:
                            p.SetHighlightColor(Color.magenta); // "Purple is no matching part name"
                            break;
                    }
                    _highlights[p] = result;
                }
            }

            RenderMergeSection(editedVessel);
        }

        private static void RenderBuildRateInputRow(double buildPoints, double rateWithCurEngis)
        {
            if (BuildRateForDisplay == null)
                BuildRateForDisplay = rateWithCurEngis.ToString();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Integration at");

            BuildRateForDisplay = GUILayout.TextField(BuildRateForDisplay, GUILayout.Width(75));
            GUILayout.Label(" BP/s:");

            double bR;
            if (GUILayout.Button(_gcCurBuildRate, GUILayout.ExpandWidth(false)))
            {
                bR = rateWithCurEngis;
                BuildRateForDisplay = bR.ToString();
            }

            if (GUILayout.Button(_gcMaxBuildRate, GUILayout.ExpandWidth(false)))
            {
                var ship = SpaceCenterManagement.Instance.EditorVessel;
                var deltaToMaxEngineers = int.MaxValue - SpaceCenterManagement.Instance.ActiveSC.ActiveLC.Engineers;
                bR = KCTUtilities.GetBuildRate(SpaceCenterManagement.Instance.ActiveSC.ActiveLC, ship.mass, buildPoints, ship.humanRated, deltaToMaxEngineers)
                    * SpaceCenterManagement.Instance.ActiveSC.ActiveLC.Efficiency;
                BuildRateForDisplay = bR.ToString();
            }

            GUILayout.EndHorizontal();
        }

        private static void CheckEditorLock()
        {
            //On mouseover code for editor inspired by Engineer's editor mousover code
            Vector2 mousePos = Input.mousePosition;
            mousePos.y = Screen.height - mousePos.y;
            if (GUIStates.ShowEditorGUI && EditorWindowPosition.Contains(mousePos) && !_isEditorLocked)
            {
                EditorLogic.fetch.Lock(true, false, true, "KCTEditorMouseLock");
                _isEditorLocked = true;
            }
            else if (!(GUIStates.ShowEditorGUI && EditorWindowPosition.Contains(mousePos)) && _isEditorLocked)
            {
                EditorLogic.fetch.Unlock("KCTEditorMouseLock");
                _isEditorLocked = false;
            }
        }
    }
}

/*
    KerbalConstructionTime (c) by Michael Marvin, Zachary Eck

    KerbalConstructionTime is licensed under a
    Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International License.

    You should have received a copy of the license along with this
    work. If not, see <http://creativecommons.org/licenses/by-nc-sa/4.0/>.
*/
