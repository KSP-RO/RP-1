using UnityEngine;
using ROUtils;

namespace RP0
{
    public static partial class KCT_GUI
    {
        private static Rect _personnelPosition = new Rect((Screen.width - 450) / 2, Screen.height / 4, 450, 1);
        private static int _personnelWindowHolder = 0;
        private static double _fundsCost = int.MinValue;
#pragma warning disable CS0414 // Only reset by ResetFormulaRateHolders, nothing reads it
        private static double _nodeRate = int.MinValue;
#pragma warning restore CS0414
        private static int _buyModifier;
        public static int _LCIndex = 0;
        private static GUIStyle _cannotAffordStyle;
        private static readonly int[] _buyModifierMultsPersonnel = { 1, 10, 100, Staffing.MaxStep };
        private enum PersonnelButtonHover { None, Hire, Fire, Assign, Unassign };
        private static PersonnelButtonHover _currentPersonnelHover = PersonnelButtonHover.None;
        private static readonly IntegrationRatePreview _integrationRatePreview = new IntegrationRatePreview();
        private static readonly ResearchRatePreview _researchRatePreview = new ResearchRatePreview();

        /// <summary>
        /// Opens the Staffing window on <paramref name="lc"/> of the active space center, or on its active LC.
        /// </summary>
        public static void OpenStaffing(LaunchComplex lc = null)
        {
            LCSpaceCenter ksc = SpaceCenterManagement.Instance.ActiveSC;
            int index = lc == null ? -1 : ksc.LaunchComplexes.IndexOf(lc);
            GUIStates.ShowPersonnelWindow = true;
            _LCIndex = index >= 0 ? index : ksc.LCIndex;
            _currentPersonnelHover = PersonnelButtonHover.None;
        }

        /// <summary>
        /// Closes the Staffing window. It opens on the active LC again next time.
        /// </summary>
        public static void CloseStaffing()
        {
            GUIStates.ShowPersonnelWindow = false;
            if (SpaceCenterManagement.Instance?.ActiveSC != null)
                _LCIndex = SpaceCenterManagement.Instance.ActiveSC.LCIndex;
        }

        private static void DrawPersonnelWindow(int windowID)
        {
            if (Input.GetKey(KeyCode.LeftShift))
            {
                _buyModifier = _buyModifierMultsPersonnel[1];
            }
            else if (Input.GetKey(KeyCode.LeftControl))
            {
                _buyModifier = _buyModifierMultsPersonnel[2];
            }
            else if (GameSettings.MODIFIER_KEY.GetKey())
            {
                _buyModifier = _buyModifierMultsPersonnel[3];
            }
            else
            {
                _buyModifier = _buyModifierMultsPersonnel[0];
            }

            _LCIndex = Staffing.GetValidLCIndex(SpaceCenterManagement.Instance.ActiveSC, _LCIndex);

            GUILayout.BeginVertical();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Applicants:", GUILayout.Width(120));
            GUILayout.Label(SpaceCenterManagement.Instance.Applicants.ToString("N0"), GetLabelRightAlignStyle());
            GUILayout.EndHorizontal();

            if (MaintenanceHandler.Instance != null)
            {
                double salaryE = Staffing.EngineerSalaryPerYear;
                GUILayout.BeginHorizontal();
                GUILayout.Label("Total Engineers:", GUILayout.Width(120));
                GUILayout.Label(SpaceCenterManagement.Instance.TotalEngineers.ToString("N0"), GetLabelRightAlignStyle(), GUILayout.Width(60));
                GUILayout.Label("Salary and Facilities:", GetLabelRightAlignStyle(), GUILayout.Width(150));
                GUILayout.Label($"√{salaryE:N0}", GetLabelRightAlignStyle());
                GUILayout.EndHorizontal();

                double salaryR = Staffing.ResearcherSalaryPerYear;
                GUILayout.BeginHorizontal();
                GUILayout.Label("Total Researchers:", GUILayout.Width(120));
                GUILayout.Label(SpaceCenterManagement.Instance.Researchers.ToString("N0"), GetLabelRightAlignStyle(), GUILayout.Width(60));
                GUILayout.Label("Salary and Facilities:", GetLabelRightAlignStyle(), GUILayout.Width(150));
                GUILayout.Label($"√{salaryR:N0}", GetLabelRightAlignStyle());
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Engineers")) { _personnelWindowHolder = 0; _personnelPosition.height = 1; }
            if (KSPUtils.CurrentGameHasScience() && GUILayout.Button("Researchers")) { _personnelWindowHolder = 2; _personnelPosition.height = 1; }
            GUILayout.EndHorizontal();

            if (_personnelWindowHolder == 0)    //VAB
            {
                RenderEngineersSection();
            }

            if (_personnelWindowHolder == 2)    //R&D
            {
                RenderResearchersSection();
            }

            GUILayout.Label($"Hold LeftShift for x10, LeftCtrl for x100, and {GameSettings.MODIFIER_KEY.primary} for Max Possible", GetLabelCenterAlignStyle());

            if (GUILayout.Button("Close"))
            {
                CloseStaffing();
            }
            GUILayout.EndVertical();
            if (!Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
                GUI.DragWindow();
        }

        private static void RenderEngineersSection()
        {
            LCSpaceCenter KSC = SpaceCenterManagement.Instance.ActiveSC;
            LaunchComplex currentLC = KSC.LaunchComplexes[_LCIndex];

            GUILayout.BeginHorizontal();
            GUILayout.Label("Engineers:", GUILayout.Width(100));
            GUILayout.Label(KSC.Engineers.ToString("N0"), GetLabelRightAlignStyle(), GUILayout.Width(100));
            GUILayout.Label($"Unassigned:", GetLabelRightAlignStyle(), GUILayout.Width(100));
            GUILayout.Label($"{KSC.UnassignedEngineers}", GetLabelRightAlignStyle());
            GUILayout.EndHorizontal();

            RenderHireFire(false, out _, out _);

            GUILayout.BeginHorizontal();
            int lcCount = KSC.LaunchComplexCount;
            if (lcCount > 1)
            {
                int idx = KSC.GetLaunchComplexIdxToSwitchTo(forwardDirection: false, padOnly: false, _LCIndex);
                if (GUILayout.Button($"<<{KSC.LaunchComplexes[idx].Name}", GUILayout.ExpandWidth(false))) { _LCIndex = idx; }
            }
            GUILayout.Label(currentLC.IsRushing ? $"{currentLC.Name} (rushing)" : currentLC.Name, GetLabelCenterAlignStyle());
            if (lcCount > 1)
            {
                int idx = KSC.GetLaunchComplexIdxToSwitchTo(forwardDirection: true, padOnly: false, _LCIndex);
                if (GUILayout.Button($"{KSC.LaunchComplexes[idx].Name}>>", GUILayout.ExpandWidth(false))) { _LCIndex = idx; }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Assigned:");

            int assignAmt = Staffing.GetAssignAmount(currentLC, _buyModifier);
            int unassignAmt = Staffing.GetUnassignAmount(currentLC, _buyModifier);

            if (GUILayout.Button($"-{unassignAmt:N0}", GUILayout.ExpandWidth(false)))
                Staffing.Unassign(currentLC, unassignAmt);

            if (Event.current.type == EventType.Repaint)
            {
                if (GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
                    _currentPersonnelHover = PersonnelButtonHover.Unassign;
                else if (_currentPersonnelHover == PersonnelButtonHover.Unassign)
                    _currentPersonnelHover = PersonnelButtonHover.None;
            }

            GUILayout.Label($"  {currentLC.Engineers:N0}  ", GetLabelCenterAlignStyle(), GUILayout.ExpandWidth(false));

            if (GUILayout.Button($"+{assignAmt:N0}", GUILayout.ExpandWidth(false)))
                Staffing.Assign(currentLC, assignAmt);

            if (Event.current.type == EventType.Repaint)
            {
                if (GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
                    _currentPersonnelHover = PersonnelButtonHover.Assign;
                else if (_currentPersonnelHover == PersonnelButtonHover.Assign)
                    _currentPersonnelHover = PersonnelButtonHover.None;
            }

            GUILayout.Label($"Max: {currentLC.MaxEngineers:N0}", GetLabelRightAlignStyle());
            GUILayout.EndHorizontal();

            // Show the rates as they would be after the hovered assign button is clicked
            int assignDelta = 0;
            if (_currentPersonnelHover == PersonnelButtonHover.Assign)
                assignDelta = assignAmt;
            else if (_currentPersonnelHover == PersonnelButtonHover.Unassign)
                assignDelta = -unassignAmt;

            IntegrationRatePreview preview = _integrationRatePreview;
            preview.Update(currentLC, assignDelta);

            const string HangarEfficTooltip = "The hangar has no specific efficiency, and instead uses the maximum possible efficiency at your current tech level.";
            const string PadEfficTooltip = "LC efficiency increases as the LC is used, proportional to the number of engineers vs the max, and lowers only if the complex is modified. Efficiency will not increase if the LC is rushing.";
            GUILayout.BeginHorizontal();
            if (currentLC.LCType == LaunchComplexType.Hangar)
            {
                GUILayout.Label(new GUIContent("Efficiency:", HangarEfficTooltip));
                GUILayout.Label(new GUIContent(LCEfficiency.MaxEfficiency.ToString("P1"), HangarEfficTooltip), GetLabelRightAlignStyle());
            }
            else
            {
                GUILayout.Label(new GUIContent($"Efficiency: ({LCEfficiency.MinEfficiency:P0} - {LCEfficiency.MaxEfficiency:P0})", PadEfficTooltip));
                GUILayout.Label(new GUIContent(preview.Efficiency.ToString("P1"), PadEfficTooltip), GetLabelRightAlignStyle());
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (preview.HasLeaderEffect)
                GUILayout.Label($"Vessel Rate (with Leaders): {preview.BaseRate:N3} => {preview.Rate:N3} => {preview.Rate * preview.LeaderMultiplier:N3} BP/sec", GetLabelRightAlignStyle());
            else
                GUILayout.Label($"Vessel Rate: {preview.BaseRate:N3} => {preview.Rate:N3} BP/sec", GetLabelRightAlignStyle());
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            switch (preview.WorkKind)
            {
                case StaffedWorkKind.Vessel:
                    GUILayout.Label($"Current Vessel: {preview.Vessel.shipName}");

                    if (preview.HasEngineerCap)
                        GUILayout.Label($"(max of {preview.EngineerCap} eng.)");

                    GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(preview.TimeLeft, "PersonnelVessel"), GetLabelRightAlignStyle());
                    break;
                case StaffedWorkKind.LCProject:
                    LCOpsProject lcp = preview.Project;
                    GUILayout.Label($"Current Project: {lcp.Name} {(lcp.AssociatedVP == null ? string.Empty : lcp.AssociatedVP.shipName)}");

                    if (preview.HasEngineerCap)
                        GUILayout.Label($"(max of {preview.EngineerCap} eng.)");

                    GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(preview.TimeLeft, "PersonnelVessel"), GetLabelRightAlignStyle());
                    break;
                default:
                    GUILayout.Label($"No current projects at {currentLC.Name}");
                    break;
            }
            GUILayout.EndHorizontal();
        }

        private static void RenderResearchersSection()
        {
            if (_currentPersonnelHover == PersonnelButtonHover.Assign
                || _currentPersonnelHover == PersonnelButtonHover.Unassign)
                _currentPersonnelHover = PersonnelButtonHover.None;

            GUILayout.BeginHorizontal();
            GUILayout.Label("Researchers:", GUILayout.Width(90));
            GUILayout.Label(SpaceCenterManagement.Instance.Researchers.ToString("N0"), GetLabelRightAlignStyle());
            GUILayout.EndHorizontal();

            RenderHireFire(true, out int fireAmount, out int hireAmount);

            // Show the rates as they would be after the hovered hire or fire button is clicked
            int delta = 0;
            if (_currentPersonnelHover == PersonnelButtonHover.Hire)
                delta = hireAmount;
            else if (_currentPersonnelHover == PersonnelButtonHover.Fire)
                delta = -fireAmount;

            ResearchRatePreview preview = _researchRatePreview;
            preview.Update(delta);
            double sciPerDay = preview.SciencePerDay;
            double sciPerDayEffic = preview.SciencePerDayWithEfficiency;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Rate: ", GetLabelRightAlignStyle());
            //bool usingPerYear = false;
            if (sciPerDay > 0.1 && sciPerDayEffic > 0.1)
            {
                GUILayout.Label($"{sciPerDay:N3} => {sciPerDayEffic:N3} sci/day", GetLabelRightAlignStyle());
            }
            else
            {
                //Well, looks like we need sci/year instead
                int daysPerYear = KSPUtil.dateTimeFormatter.Year / KSPUtil.dateTimeFormatter.Day;
                GUILayout.Label($"{(sciPerDay * daysPerYear):N3} => {(sciPerDayEffic * daysPerYear):N3} sci/yr", GetLabelRightAlignStyle());
                //usingPerYear = true;
            }
            GUILayout.EndHorizontal();


            GUILayout.BeginHorizontal();
            const string researcherEfficTooltip = "Researching new Electronics Research nodes and gathering more science will increase this";
            GUILayout.Label(new GUIContent("Efficiency:", researcherEfficTooltip));
            GUILayout.Label(new GUIContent($"{preview.Efficiency:P1}", researcherEfficTooltip), GetLabelRightAlignStyle());
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (preview.CurrentResearch != null)
            {
                GUILayout.Label($"Current Research: {preview.CurrentResearch.techName}");
                GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(preview.TimeLeft, "PersonnelTech"), GetLabelRightAlignStyle());
            }
            else
            {
                GUILayout.Label("No current research");
            }
            GUILayout.EndHorizontal();
        }

        /// <param name="fireAmount">The change firing would make, for the hover preview</param>
        /// <param name="hireAmount">The change hiring would make, for the hover preview</param>
        private static void RenderHireFire(bool isResearch, out int fireAmount, out int hireAmount)
        {
            if (KSPUtils.CurrentGameIsCareer())
            {
                GUILayout.BeginHorizontal();

                string title = isResearch ? "Researchers" : "Engineers";
                GUILayout.Label($"Hire/Fire {title}:");

                HireFireQuote quote = HireFireQuote.Get(isResearch, _buyModifier);

                GUIStyle style = quote.CanFire ? GUI.skin.button : GetCannotAffordStyle();
                if (GUILayout.Button($"Fire {quote.FireAmount:N0}", style, GUILayout.ExpandWidth(false)) && quote.CanFire)
                {
                    Staffing.Fire(isResearch, quote.FireAmount);
                }

                if (Event.current.type == EventType.Repaint)
                {
                    if (GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
                        _currentPersonnelHover = PersonnelButtonHover.Fire;
                    else if (_currentPersonnelHover == PersonnelButtonHover.Fire)
                        _currentPersonnelHover = PersonnelButtonHover.None;
                }
                fireAmount = quote.FireDelta;

                _fundsCost = quote.HireCost;
                // Show the result for whatever you're asking for, even if you can't afford it.
                hireAmount = quote.HireAmount;

                style = quote.CanAffordHire ? GUI.skin.button : GetCannotAffordStyle();
                if (GUILayout.Button($"Hire {quote.HireAmount:N0}: √{_fundsCost:N0}", style, GUILayout.ExpandWidth(false)) && quote.CanAffordHire)
                {
                    Staffing.Hire(isResearch, quote.HireAmount);
                    _fundsCost = int.MinValue;
                }

                if (Event.current.type == EventType.Repaint)
                {
                    if (GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
                        _currentPersonnelHover = PersonnelButtonHover.Hire;
                    else if (_currentPersonnelHover == PersonnelButtonHover.Hire)
                        _currentPersonnelHover = PersonnelButtonHover.None;
                }

                RenderHireNButton(isResearch);

                GUILayout.EndHorizontal();
            }
            else
            {
                hireAmount = 0;
                fireAmount = 0;
            }
        }

        private static void RenderHireNButton(bool isResearch)
        {
            LCSpaceCenter ksc = SpaceCenterManagement.Instance.ActiveSC;
            if (!isResearch && ksc.ActiveLC == null)
                return;

            if (GUILayout.Button(new GUIContent("Auto hire", "Schedules staff to be hired over time"), GUILayout.ExpandWidth(false)))
            {
                string dialogName = "warpToStaff";
                string dialogTitle = $"Auto hire {(isResearch ? "researchers" : "engineers")}";

                if (!Staffing.CanAutoHire)
                {
                    string msg = "This functionality cannot be used while there's Warp To Fund Target in progress.";
                    PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new MultiOptionDialog(dialogName, msg, dialogTitle, HighLogic.UISkin,
                            new DialogGUIButton("Understood", () => { })
                        ), false, HighLogic.UISkin).HideGUIsWhilePopup();
                }
                else
                {
                    LaunchComplex currentLC = isResearch ? null : ksc.LaunchComplexes[_LCIndex];
                    int curCount = Staffing.GetStaffCount(currentLC);
                    string sNumStaff = curCount.ToString("N0");
                    string sReserveFunds = Funding.Instance.Funds.ToString("N0");
                    PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new MultiOptionDialog(dialogName, "", dialogTitle, HighLogic.UISkin,
                            isResearch ? new DialogGUISpace(0f) : new DialogGUILabel($"LC: {currentLC.Name}"),
                            new DialogGUILabel($"Final count (current: {curCount}{(isResearch ? ")" : $", max: {currentLC.MaxEngineers:N0})")}"),
                            new DialogGUITextInput(sNumStaff, false, 7, (string n) =>
                            {
                                sNumStaff = n;
                                return sNumStaff;
                            }, 24f),
                            new DialogGUILabel("Reserve funds"),
                            new DialogGUITextInput(sReserveFunds, false, 12, (string n) =>
                            {
                                sReserveFunds = n;
                                return sReserveFunds;
                            }, 24f),
                            new DialogGUIButton("Add", () => { TryAddAutoHire(sNumStaff, sReserveFunds, currentLC); }),
                            new DialogGUIButton("Cancel", () => { })
                        ), false, HighLogic.UISkin).HideGUIsWhilePopup();
                }
            }
        }

        private static void TryAddAutoHire(string sNumStaff, string sReserveFunds, LaunchComplex lc)
        {
            sNumStaff = sNumStaff.Replace(",", "");
            sReserveFunds = sReserveFunds.Replace(",", "");
            bool b1 = int.TryParse(sNumStaff, out int numStaff);
            bool b2 = double.TryParse(sReserveFunds, out double reserveFunds);
            bool b3 = Staffing.IsAutoHireTargetValid(numStaff, lc);

            string errorMessage = (!b1 ? "Failed to parse staff count!\n" : "") + (!b2 ? "Failed to parse reserve funds!\n" : "") + (b1 && !b3 ? "Staff count must be greater than the existing amount!" : "");

            if (!string.IsNullOrEmpty(errorMessage))
            {
                PopupDialog.SpawnPopupDialog(new MultiOptionDialog("warpToStaffConfirmFail",
                    errorMessage.Trim(),
                    "Error",
                    HighLogic.UISkin,
                    300,
                    new DialogGUIButton("Understood", () => { })
                    ), false, HighLogic.UISkin).HideGUIsWhilePopup();
            }
            else
            {
                Staffing.StartAutoHire(numStaff, reserveFunds, lc);
            }
        }

        private static GUIStyle GetCannotAffordStyle()
        {
            if (_cannotAffordStyle == null)
            {
                _cannotAffordStyle = new GUIStyle(GUI.skin.button);
                _cannotAffordStyle.normal.textColor = Color.red;
                _cannotAffordStyle.active.textColor = _cannotAffordStyle.normal.textColor;
                _cannotAffordStyle.hover.textColor = _cannotAffordStyle.normal.textColor;
            }
            return _cannotAffordStyle;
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
