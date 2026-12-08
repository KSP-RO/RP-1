using System;
using System.Collections.Generic;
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
        private static readonly EditorBuildReport _editorBuildReport = new EditorBuildReport();
        private static readonly EditorEditReport _editorEditReport = new EditorEditReport();

        private static void DrawAirlaunchCapabilityButton()
        {
            if (GUILayout.Button("Airlaunch Capability"))
            {
                _airlaunchCapabilityWindowPosition.height = 1;
                GUIStates.ShowAirlaunchCapability = !GUIStates.ShowAirlaunchCapability;
            }
        }

        public static void DrawEditorGUI(int windowID)
        {
            if (EditorLogic.fetch == null)
            {
                return;
            }
            // Rollout Rate effects should not change when this window is open.
            if (_rolloutTimeNeedsUpdate)
            {
                EditorIntegration.ResetRolloutRateLeader();
                _rolloutTimeNeedsUpdate = false;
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
            EditorBuildReport report = _editorBuildReport;
            report.Update();

            RenderBuildRateInputRow(report.BuildPoints, report.RateWithCurrentEngineers);

            if (KSP.UI.Screens.DebugToolbar.DebugScreenSpawner.Instance?.screen?.isShown ?? false)
            {
                GUILayout.Label($"BP Cost: {report.BuildPoints:N0}");
                GUILayout.Label($"EC: {report.EffectiveCost:N0}");
            }

            if (report.HasLeaderEffect)
                GUILayout.Label($"Leader Effect on Integration Rate: {LocalizationHandler.FormatRatioAsPercent(report.LeaderEffect)}");

            report.UpdateRate(double.TryParse(BuildRateForDisplay, out double bR) ? bR : (double?)null);
            if (report.HasRate)
            {
                GUILayout.Label($"Integration Time: {(report.HasPositiveRate ? RP0DTUtils.PrintDateDeltaCompact(report.IntegrationTime, true, false) : "infinity")} at {report.Efficiency:P0}");

                if (report.HasRollout)
                {
                    GUILayout.Label(new GUIContent($"Rollout Time: {(report.HasPositiveRate ? RP0DTUtils.PrintDateDeltaCompact(report.RolloutTime, true, false) : "infinity")} at {report.EfficiencyAfterIntegration:P0}",
                        "Uses the predicted efficiency after integration is complete."));
                }
            }
            else
            {
                GUILayout.Label("Invalid Integration Rate");
            }

            if (report.ShowEngineerCap)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Engineer Cap:");
                GUILayout.Label(report.EngineerCap.ToString(), GetLabelRightAlignStyle());
                GUILayout.EndHorizontal();
            }

            if (report.HasNetSalary)
            {
                GUILayout.Label(new GUIContent($"Net Salary: √{report.NetSalary:N1}", "The extra salary paid above the idle rate for these engineers"));
            }

            if (report.HasLaunchCost)
            {
                GUILayout.Label(new GUIContent($"Launch Cost: √{report.RolloutCost:N1} + √{report.ReconditionCost:N1}", "Launch costs consist of rollout + pad reconditioning"));
            }

            if (report.HasUnlockCost)
                GUILayout.Label($"Unlock Cost: √{report.UnlockCost:N1}");

            if (report.HasToolingCost)
                GUILayout.Label($"Tooling Cost: √{report.ToolingCost:N1}");

            if (report.ShowUnlockCredit)
                GUILayout.Label($"Unlock Credit: √{report.UnlockCredit:N1}");

            if (report.RequiredTechTitles.Count > 0)
            {
                string techLabel = string.Empty;
                foreach (string techName in report.RequiredTechTitles)
                {
                    if (string.IsNullOrEmpty(techLabel))
                        techLabel = $"Needs: {techName}";
                    else
                        techLabel += $"\n       {techName}";
                }
                GUILayout.Label(techLabel);
            }

            // If the vessel can't be built at the current LC, show a warning with failure reasons.
            bool isHangar = report.IsHangar;
            if (report.LCCheck == EditorBuildReport.LCCheckResult.WrongLCType)
            {
                GUILayout.Label("Warning: wrong LC type, switch to " + (isHangar ? "hangar" : "a rocket LC"), _yellowText);
            }
            else if (report.LCCheck == EditorBuildReport.LCCheckResult.RequirementsNotMet)
            {
                var vesselFailedChecks = new List<string>(report.FailedChecks);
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

            if (report.ShowAirlaunchCapability)
                DrawAirlaunchCapabilityButton();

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
                EditorIntegration.Integrate();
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
            EditorLCState lcState = EditorIntegration.GetLCState();
            bool rightLC = lcState == EditorLCState.RightType;

            GUILayout.BeginHorizontal();
            if (rightLC)
            {
                bool canCycle = EditorIntegration.CanCycleLCs();
                if (canCycle && !GUIStates.ShowModifyLC && GUILayout.Button("<<", GUILayout.ExpandWidth(false)))
                {
                    SpaceCenterManagement.Instance.ActiveSC.SwitchToPrevLaunchComplex();
                    BuildRateForDisplay = null;
                }
                GUILayout.FlexibleSpace();
                string lcText = $"{activeLC.Name} ({activeLC.SupportedMassAsPrettyText})";
                string lcTooltip = $"Size limit: {activeLC.SupportedSizeAsPrettyText}\nHuman-Rated: {(activeLC.IsHumanRated ? "Yes" : "No")}";
                GUILayout.Label(new GUIContent(lcText, lcTooltip));
                GUILayout.FlexibleSpace();
                if (canCycle && !GUIStates.ShowModifyLC && GUILayout.Button(">>", GUILayout.ExpandWidth(false)))
                {
                    SpaceCenterManagement.Instance.ActiveSC.SwitchToNextLaunchComplex();
                    BuildRateForDisplay = null;
                }
            }
            else
            {
                switch (lcState)
                {
                    case EditorLCState.CanSwitchToLC:
                        if (GUILayout.Button(_gcSwitchToLC))
                            SpaceCenterManagement.Instance.ActiveSC.SwitchToNextLaunchComplex();
                        break;
                    case EditorLCState.NoLC:
                        GUILayout.Label(_gcNoLCAvailable, GetLabelCenterAlignStyle());
                        break;
                    case EditorLCState.NoLCSomeConstructing:
                        GUILayout.Label(_gcNoLCAvailableSomeConstructing, GetLabelCenterAlignStyle());
                        break;
                    case EditorLCState.CanSwitchToHangar:
                        if (GUILayout.Button(_gcSwitchToHangar))
                            EditorIntegration.SwitchToHangar();
                        break;
                    case EditorLCState.HangarUnavailable:
                        GUILayout.Label(_gcNoHangar, GetLabelCenterAlignStyle());
                        break;
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (EditorLogic.fetch.ship.shipFacility == EditorFacility.VAB && GUILayout.Button(_gcNewLC))
            {
                // The window is filled from EditorVessel, which can lag behind a ship that was just loaded.
                if (!EditorIntegration.UpdateVesselForLC())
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
                    OpenModifyLC();
                }
            }
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// Opens the Modify Launch Complex window for the active LC, sized for the vessel in the editor.
        /// Asks for a vessel first when the editor has none.
        /// </summary>
        public static void OpenModifyLC()
        {
            if (!EditorIntegration.UpdateVesselForLC())
            {
                ShowBuildVesselFirstDialog();
                return;
            }

            SetFieldsFromVesselKeepOld(SpaceCenterManagement.Instance.EditorVessel, SpaceCenterManagement.Instance.ActiveSC.ActiveLC);

            _wasShowBuildList = GUIStates.ShowBuildList;
            GUIStates.ShowModifyLC = true;
            GUIStates.ShowBuildList = false;
            GUIStates.ShowBLPlus = false;
            GUIStates.ShowNewLC = false;
            GUIStates.ShowLCResources = false;
            _centralWindowPosition.width = 300;
        }

        private static void RenderEditMode()
        {
            EditorEditReport report = _editorEditReport;
            report.Update();
            VesselProject editedVessel = SpaceCenterManagement.Instance.EditedVessel;
            GUILayout.Label($"Original: {report.OriginalCompletion:P2}");
            GUILayout.Label($"Edited: {report.NewCompletion:P2}");

            RenderBuildRateInputRow(report.BuildPoints, report.RateWithCurrentEngineers);

            report.UpdateRate(double.TryParse(BuildRateForDisplay, out double bR) ? bR : (double?)null);
            if (report.HasRate)
            {
                GUILayout.Label(new GUIContent($"Remaining: {RP0DTUtils.GetFormattedTime(report.RemainingTime, 0, false)}",
                    !report.IsInIntegrationList ? "Time left takes efficiency increase into account based on assuming vessel will be placed at head of integration list" :
                    "Time left takes efficiency increase into account based on vessel's current place in the integration list"));

                if (report.HasRollout)
                {
                    GUILayout.Label($"Rollout Time: {RP0DTUtils.GetFormattedTime(report.RolloutTime, 0, false)} at {report.RolloutEfficiency:P0}");
                }
            }
            else
            {
                GUILayout.Label("Invalid Integration Rate");
            }

            GUILayout.BeginHorizontal();
            if (report.ShowEngineerCap)
            {
                GUILayout.Label("Engineer Cap:");
                GUILayout.Label(report.EngineerCap.ToString(), GetLabelRightAlignStyle());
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
                EditorIntegration.CancelEdits();

                HighLogic.LoadScene(GameScenes.SPACECENTER);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Simulate"))
            {
                _simulationConfigPosition.height = 1;
                EditorLogic.fetch.Lock(true, true, true, "KCTGUILock");
                GUIStates.ShowSimConfig = true;

                EditorIntegration.SetLaunchedVesselFromEdit(editedVessel);
            }
            GUILayout.EndHorizontal();

            if (!SpaceCenterManagement.Instance.EditorVessel.AreTanksFull() &&
                GUILayout.Button("Fill Tanks"))
            {
                EditorIntegration.FillTanks();
            }

            //RenderMergeSection(ship);
        }

        private static void RenderBuildRateInputRow(double buildPoints, double rateWithCurEngis)
        {
            if (BuildRateForDisplay == null)
                BuildRateForDisplay = rateWithCurEngis.ToString();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Integration at");

            BuildRateForDisplay = GUILayout.TextField(BuildRateForDisplay, GUILayout.Width(75));
            GUILayout.Label(" BP/s:");

            if (GUILayout.Button(_gcCurBuildRate, GUILayout.ExpandWidth(false)))
            {
                BuildRateForDisplay = rateWithCurEngis.ToString();
            }

            if (GUILayout.Button(_gcMaxBuildRate, GUILayout.ExpandWidth(false)))
            {
                BuildRateForDisplay = EditorIntegration.GetRateWithMaxEngineers(buildPoints).ToString();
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
