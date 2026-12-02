using System;
using UnityEngine;

namespace RP0
{
    public class MaintenanceGUI : UIBase
    {
        private Vector2 _nautListScroll = new Vector2();
        private readonly GUIContent _infoBtnContent = new GUIContent("ⓘ", "View details");

        private readonly BudgetSummary _summary = new BudgetSummary();
        private readonly FacilityUpkeepReport _facilities = new FacilityUpkeepReport();
        private readonly IntegrationSalaryReport _integration = new IntegrationSalaryReport();
        private readonly ConstructionCostReport _construction = new ConstructionCostReport();
        private readonly ProgramFundingReport _programs = new ProgramFundingReport();
        private readonly AstronautUpkeepReport _astronauts = new AstronautUpkeepReport();

        private string warpToFundsString;
        private bool includeCredit;

        private static MaintenancePeriod SelectedPeriod => MaintenanceHandler.Instance.guiSelectedPeriod;

        private static double PeriodDays => SelectedPeriod.Days();

        private string PeriodDispFormat => SelectedPeriod == MaintenancePeriod.Day ? "N1" : "N0";

        private string FormatCost(double cost)
        {
            if (cost < 0)
                return $"({(-cost).ToString(PeriodDispFormat)})";
            else if (cost > 0)
                return $"+{cost.ToString(PeriodDispFormat)}";
            else
                return cost.ToString(PeriodDispFormat);
        }

        private static bool TryUpdate(Action<double> update)
        {
            try
            {
                update(PeriodDays);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                return false;
            }
        }

        private void RenderPeriodSelector()
        {
            GUILayout.BeginHorizontal();

            if (RenderToggleButton("Day", SelectedPeriod == MaintenancePeriod.Day))
                MaintenanceHandler.Instance.guiSelectedPeriod = MaintenancePeriod.Day;
            if (RenderToggleButton("Month", SelectedPeriod == MaintenancePeriod.Month))
                MaintenanceHandler.Instance.guiSelectedPeriod = MaintenancePeriod.Month;
            if (RenderToggleButton("Year", SelectedPeriod == MaintenancePeriod.Year))
                MaintenanceHandler.Instance.guiSelectedPeriod = MaintenancePeriod.Year;

            GUILayout.EndHorizontal();
        }

        private void RenderPeriodHeader(string title)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(title, HighLogic.Skin.label);
            RenderPeriodSelector();
            GUILayout.Label(")", HighLogic.Skin.label);
            GUILayout.EndHorizontal();
        }

        private void RenderCostRow(string label, double cost, UITab? detailsTab = null)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, HighLogic.Skin.label, GUILayout.Width(160));
            GUILayout.Label(FormatCost(cost), RightLabel, GUILayout.Width(160));
            if (detailsTab.HasValue && GUILayout.Button(_infoBtnContent, InfoButton))
                TopWindow.SwitchTabTo(detailsTab.Value);
            GUILayout.EndHorizontal();
        }

        private void RenderTotalRow(string label, double cost)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, BoldLabel, GUILayout.Width(160));
            GUILayout.Label(FormatCost(cost), BoldRightLabel, GUILayout.Width(160));
            GUILayout.EndHorizontal();
        }

        public void RenderSummaryTab()
        {
            if (SpaceCenterManagement.Instance == null || !TryUpdate(_summary.Update))
                return;

            RenderPeriodHeader("Budget (per ");

            RenderCostRow("Facilities", _summary.Facilities, UITab.Facilities);
            RenderCostRow("Integration Teams", _summary.IntegrationTeams, UITab.Integration);
            RenderCostRow("Research Teams", _summary.ResearchTeams);
            RenderCostRow("Astronauts", _summary.Astronauts, UITab.AstronautCosts);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Avg. Subsidy", HighLogic.Skin.label, GUILayout.Width(160));
            // NOT formatcost since it is not, strictly speaking, a fund gain.
            GUILayout.Label(_summary.AverageSubsidy.ToString(PeriodDispFormat), RightLabel, GUILayout.Width(160));
            GUILayout.EndHorizontal();

            RenderTotalRow("Net (after subsidy)", _summary.NetAfterSubsidy);
            RenderCostRow("Rollout/Airlaunch Prep", _summary.RolloutPrep);
            RenderCostRow("Constructions", _summary.Constructions, UITab.Construction);
            RenderCostRow("Program Budget", _summary.ProgramFunding, UITab.Programs);
            RenderTotalRow("Balance", _summary.Balance);
            RenderCostRow("Unlock Credit", _summary.UnlockCredit);

            if (HighLogic.LoadedScene == GameScenes.SPACECENTER &&
                GUILayout.Button(new GUIContent("Warp to Fund Target", "Warps to the fund target you specify in the resulting dialog"), HighLogic.Skin.button))
            {
                ShowWarpToFundsDlg();
            }
        }

        private void ShowWarpToFundsDlg()
        {
            InputLockManager.SetControlLock(ControlTypes.KSC_ALL, "warptofunds");
            UIHolder.Instance.HideWindow();
            if (!SpaceCenterManagement.Instance.CanSetFundTarget)
            {
                string msg = "This functionality cannot be used while there's automatic staff hiring in progress.";
                PopupDialog dlg = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new MultiOptionDialog("warpToFunds", msg, "Warp To Funds", HighLogic.UISkin,
                        new DialogGUIButton("Understood", CloseWarpToFundsDlg)
                    ), false, HighLogic.UISkin);
                dlg.OnDismiss = CloseWarpToFundsDlg;
            }
            else
            {
                PopupDialog dlg = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new MultiOptionDialog("warpToFunds", $"Current Funds: {Funding.Instance?.Funds ?? 0d:N0}\nCurrent Funds + Unlock Credit: {FundTargetProject.GetCurrentFunds(true):N0}\nEnter Target:", "Warp To Funds", HighLogic.UISkin,
                        new DialogGUITextInput(warpToFundsString, false, 64, (string n) =>
                        {
                            warpToFundsString = n;
                            return warpToFundsString;
                        }, 24f),
                        new DialogGUIToggle(includeCredit, "Include Unlock Credit", (bool val) => { includeCredit = val; }),
                        new DialogGUIButton("Estimate Time", ShowConfirmWarpDialog),
                        new DialogGUIButton("Cancel", CloseWarpToFundsDlg)
                    ), false, HighLogic.UISkin);
                dlg.OnDismiss = CloseWarpToFundsDlg;
            }
        }

        private void CloseWarpToFundsDlg()
        {
            UIHolder.Instance.ShowWindow();
            InputLockManager.RemoveControlLock("warptofunds");
        }

        private void CancelWarpToFunds()
        {
            SpaceCenterManagement.Instance.fundTarget.Clear();
            CloseWarpToFundsDlg();
        }

        private void ShowConfirmWarpDialog()
        {
            if (!double.TryParse(warpToFundsString, out double fundTarget))
            {
                PopupDialog dlg = PopupDialog.SpawnPopupDialog(new MultiOptionDialog("warpToFundsConfirmFail",
                    "Failed to parse funds!",
                    "Error",
                    HighLogic.UISkin,
                    300,
                    new DialogGUIButton("Understood", CloseWarpToFundsDlg)), false, HighLogic.UISkin);
                dlg.OnDismiss = CloseWarpToFundsDlg;
                return;
            }

            switch (FundTargetProject.Plan(fundTarget, includeCredit, out FundTargetProject target, out double time))
            {
                case FundTargetProject.PlanResult.AlreadyReached:
                    {
                        PopupDialog dlg = PopupDialog.SpawnPopupDialog(new MultiOptionDialog("warpToFundsConfirmAtFunds",
                            "Already at this funding!",
                            "No Warp Needed",
                            HighLogic.UISkin,
                            300,
                            new DialogGUIButton("Understood", CancelWarpToFunds)), false, HighLogic.UISkin);
                        dlg.OnDismiss = CancelWarpToFunds;
                        break;
                    }
                case FundTargetProject.PlanResult.NoTimeFound:
                    {
                        PopupDialog dlg = PopupDialog.SpawnPopupDialog(new MultiOptionDialog("warpToFundsConfirmFail",
                            $"Failed to find a time to warp to, with a limit of {RP0DTUtils.PrintDateDeltaCompact(FundTargetProject.MaxTime, false, false)}",
                            "Error",
                            HighLogic.UISkin,
                            300,
                            new DialogGUIButton("Understood", CancelWarpToFunds)), false, HighLogic.UISkin);
                        dlg.OnDismiss = CancelWarpToFunds;
                        break;
                    }
                default:
                    {
                        var options = new DialogGUIBase[] {
                            new DialogGUIButton("Yes, Warp", () =>
                            {
                                SpaceCenterManagement.Instance.WarpToFundTarget(target);
                                CloseWarpToFundsDlg();
                            }),
                            new DialogGUIButton("Add Warp Target", () =>
                            {
                                SpaceCenterManagement.Instance.SetFundTarget(target);
                                CloseWarpToFundsDlg();
                            }),
                            new DialogGUIButton("Cancel", CancelWarpToFunds)
                        };
                        var dialog = new MultiOptionDialog("warpToFundsConfirm", $"Warp? Estimated to take {RP0DTUtils.PrintDateDelta(time, false, false)} and finish on {RP0DTUtils.PrintDate(Planetarium.GetUniversalTime() + time, false)}", "Confirm Warp", HighLogic.UISkin, 300, options);
                        PopupDialog dlg = PopupDialog.SpawnPopupDialog(dialog, false, HighLogic.UISkin);
                        dlg.OnDismiss = CancelWarpToFunds;
                        break;
                    }
            }
        }

        public void RenderFacilitiesTab()
        {
            if (SpaceCenterManagement.Instance == null || !TryUpdate(_facilities.Update))
                return;

            RenderPeriodHeader("Facilities costs (per ");

            foreach (SiteUpkeep site in _facilities.Sites)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(KSCSwitcherInterop.GetSiteDisplayName(site.KSC.KSCName), BoldLabel, GUILayout.Width(160));
                GUILayout.EndHorizontal();

                foreach (LCUpkeepRow row in site.LaunchComplexes)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"   {row.LC.Name}{GetStatusSuffix(row.Status)}", HighLogic.Skin.label, GUILayout.Width(160));
                    GUILayout.Label(FormatCost(row.Cost), RightLabel, GUILayout.Width(160));
                    GUILayout.EndHorizontal();
                }

                RenderTotalRow(" Total", site.Total);
            }

            foreach (FacilityUpkeepRow row in _facilities.Facilities)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(ScenarioUpgradeableFacilities.GetFacilityName(row.Facility), HighLogic.Skin.label, GUILayout.Width(200));
                GUILayout.Label(FormatCost(row.Cost), RightLabel, GUILayout.Width(120));
                GUILayout.EndHorizontal();
            }

            RenderTotalRow("Grand Total", _facilities.GrandTotal);
        }

        private static string GetStatusSuffix(LCUpkeepStatus status)
        {
            return status switch
            {
                LCUpkeepStatus.Constructing => " (constructing)",
                LCUpkeepStatus.Modifying => " (modifying)",
                _ => string.Empty,
            };
        }

        public void RenderIntegrationTab()
        {
            if (SpaceCenterManagement.Instance == null || !TryUpdate(_integration.Update))
                return;

            RenderPeriodHeader("Integration Teams Cost (per ");

            foreach (SiteSalaryRow row in _integration.Sites)
                RenderCostRow(KSCSwitcherInterop.GetSiteDisplayName(row.KSCName), row.Cost);

            RenderTotalRow("Total", _integration.Total);
        }

        public void RenderConstructionTab()
        {
            if (SpaceCenterManagement.Instance == null || !TryUpdate(_construction.Update))
                return;

            RenderPeriodHeader("Construction Cost (per ");

            foreach (SiteConstructionCost site in _construction.Sites)
            {
                RenderCostRow(KSCSwitcherInterop.GetSiteDisplayName(site.KSC.KSCName), site.Total);

                for (int i = 0; i < site.Constructions.Count; ++i)
                {
                    ConstructionCostRow row = site.Constructions[i];
                    KCTUtilities.GetConstructionTooltip(row.Project, i, out string tooltip, out _);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(new GUIContent($"  {row.Project.GetItemName()}", tooltip), HighLogic.Skin.label, GUILayout.Width(200));
                    GUILayout.Label(FormatCost(row.Cost), RightLabel, GUILayout.Width(120));
                    GUILayout.EndHorizontal();
                }
            }

            RenderTotalRow("Total", _construction.Total);
        }

        public void RenderProgramTab()
        {
            if (Programs.ProgramHandler.Instance == null || !TryUpdate(_programs.Update))
                return;

            RenderPeriodHeader("Active Programs (per ");

            foreach (ProgramFundingRow row in _programs.Programs)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(row.Program.title, BoldLabel);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label(" Nominal Deadline:", HighLogic.Skin.label, GUILayout.Width(160));
                GUILayout.Label(RP0DTUtils.PrintDate(row.Program.deadlineUT, false), RightLabel, GUILayout.Width(160));
                GUILayout.EndHorizontal();

                RenderCostRow(" Funding:", row.Funding);
            }

            RenderTotalRow("Total", _programs.Total);
        }

        private void RenderNautList()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Space(20);
            GUILayout.Label("Name", HighLogic.Skin.label, GUILayout.Width(144));
            GUILayout.Label("Retires NET", HighLogic.Skin.label, GUILayout.Width(120));
            GUILayout.Label("Upkeep", HighLogic.Skin.label, GUILayout.Width(50));
            GUILayout.EndHorizontal();

            bool retirementEnabled = Crew.CrewHandler.Instance.RetirementEnabled;
            foreach (AstronautUpkeepRow row in _astronauts.Astronauts)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(20);
                GUILayout.Label(row.Kerbal.displayName, HighLogic.Skin.label, GUILayout.Width(144));
                GUILayout.Label(retirementEnabled ? RP0DTUtils.PrintDate(row.RetireTime, false) : "(n/a)", HighLogic.Skin.label, GUILayout.Width(120));
                GUILayout.Label(FormatCost(row.Upkeep), RightLabel, GUILayout.Width(50));
                GUILayout.EndHorizontal();
            }
        }

        public void RenderAstronautsTab()
        {
            if (!TryUpdate(_astronauts.Update))
                return;

            bool isCareer = HighLogic.CurrentGame.Mode == Game.Modes.CAREER;
            if (isCareer)
                RenderPeriodHeader("Astronaut costs (per ");

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Corps: {_astronauts.CorpsSize:N0} astronauts", HighLogic.Skin.label, GUILayout.Width(160));
            GUILayout.EndHorizontal();

            _nautListScroll = GUILayout.BeginScrollView(_nautListScroll, GUILayout.Width(360), GUILayout.Height(280));
            RenderNautList();
            GUILayout.EndScrollView();

            if (isCareer)
            {
                RenderCostRow("Astronaut base cost", _astronauts.BaseUpkeep);
                RenderCostRow("Astronaut operational cost", _astronauts.OperationalUpkeep);
                RenderCostRow("Astronaut training cost", _astronauts.TrainingUpkeep);
                RenderTotalRow("Total", _astronauts.Total);
            }
        }
    }
}
