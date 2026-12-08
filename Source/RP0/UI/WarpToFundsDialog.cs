using System;
using UnityEngine;

namespace RP0
{
    /// <summary>
    /// The stock dialogs that ask for a fund target, estimate when it is reached and then warp to it or add it as a target.
    /// KSC clicks are locked while a dialog of the flow is open.
    /// </summary>
    public class WarpToFundsDialog
    {
        private const string LockID = "warptofunds";

        private string _targetText;
        private bool _includeCredit;
        private Action _onClose;

        /// <summary>
        /// Opens the first dialog. <paramref name="onOpen"/> runs now and <paramref name="onClose"/> when a dialog of the flow
        /// closes; the caller hides and shows its window with them.
        /// </summary>
        public void Show(Action onOpen, Action onClose)
        {
            _onClose = onClose;
            InputLockManager.SetControlLock(ControlTypes.KSC_ALL, LockID);
            onOpen?.Invoke();
            if (!SpaceCenterManagement.Instance.CanSetFundTarget)
            {
                string msg = "This functionality cannot be used while there's automatic staff hiring in progress.";
                PopupDialog dlg = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new MultiOptionDialog("warpToFunds", msg, "Warp To Funds", HighLogic.UISkin,
                        new DialogGUIButton("Understood", Close)
                    ), false, HighLogic.UISkin);
                dlg.OnDismiss = Close;
            }
            else
            {
                PopupDialog dlg = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new MultiOptionDialog("warpToFunds", $"Current Funds: {Funding.Instance?.Funds ?? 0d:N0}\nCurrent Funds + Unlock Credit: {FundTargetProject.GetCurrentFunds(true):N0}\nEnter Target:", "Warp To Funds", HighLogic.UISkin,
                        new DialogGUITextInput(_targetText, false, 64, (string n) =>
                        {
                            _targetText = n;
                            return _targetText;
                        }, 24f),
                        new DialogGUIToggle(_includeCredit, "Include Unlock Credit", (bool val) => { _includeCredit = val; }),
                        new DialogGUIButton("Estimate Time", ShowConfirmDialog),
                        new DialogGUIButton("Cancel", Close)
                    ), false, HighLogic.UISkin);
                dlg.OnDismiss = Close;
            }
        }

        private void Close()
        {
            _onClose?.Invoke();
            InputLockManager.RemoveControlLock(LockID);
        }

        private void Cancel()
        {
            SpaceCenterManagement.Instance.fundTarget.Clear();
            Close();
        }

        private void ShowConfirmDialog()
        {
            if (!double.TryParse(_targetText, out double fundTarget))
            {
                PopupDialog dlg = PopupDialog.SpawnPopupDialog(new MultiOptionDialog("warpToFundsConfirmFail",
                    "Failed to parse funds!",
                    "Error",
                    HighLogic.UISkin,
                    300,
                    new DialogGUIButton("Understood", Close)), false, HighLogic.UISkin);
                dlg.OnDismiss = Close;
                return;
            }

            switch (FundTargetProject.Plan(fundTarget, _includeCredit, out FundTargetProject target, out double time))
            {
                case FundTargetProject.PlanResult.AlreadyReached:
                    {
                        PopupDialog dlg = PopupDialog.SpawnPopupDialog(new MultiOptionDialog("warpToFundsConfirmAtFunds",
                            "Already at this funding!",
                            "No Warp Needed",
                            HighLogic.UISkin,
                            300,
                            new DialogGUIButton("Understood", Cancel)), false, HighLogic.UISkin);
                        dlg.OnDismiss = Cancel;
                        break;
                    }
                case FundTargetProject.PlanResult.NoTimeFound:
                    {
                        PopupDialog dlg = PopupDialog.SpawnPopupDialog(new MultiOptionDialog("warpToFundsConfirmFail",
                            $"Failed to find a time to warp to, with a limit of {RP0DTUtils.PrintDateDeltaCompact(FundTargetProject.MaxTime, false, false)}",
                            "Error",
                            HighLogic.UISkin,
                            300,
                            new DialogGUIButton("Understood", Cancel)), false, HighLogic.UISkin);
                        dlg.OnDismiss = Cancel;
                        break;
                    }
                default:
                    {
                        var options = new DialogGUIBase[] {
                            new DialogGUIButton("Yes, Warp", () =>
                            {
                                SpaceCenterManagement.Instance.WarpToFundTarget(target);
                                Close();
                            }),
                            new DialogGUIButton("Add Warp Target", () =>
                            {
                                SpaceCenterManagement.Instance.SetFundTarget(target);
                                Close();
                            }),
                            new DialogGUIButton("Cancel", Cancel)
                        };
                        var dialog = new MultiOptionDialog("warpToFundsConfirm", $"Warp? Estimated to take {RP0DTUtils.PrintDateDelta(time, false, false)} and finish on {RP0DTUtils.PrintDate(Planetarium.GetUniversalTime() + time, false)}", "Confirm Warp", HighLogic.UISkin, 300, options);
                        PopupDialog dlg = PopupDialog.SpawnPopupDialog(dialog, false, HighLogic.UISkin);
                        dlg.OnDismiss = Cancel;
                        break;
                    }
            }
        }
    }
}
