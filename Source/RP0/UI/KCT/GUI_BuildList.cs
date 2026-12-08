using System;
using System.Collections.Generic;
using UniLinq;
using UnityEngine;
using ROUtils.DataTypes;
using ROUtils;
using RP0.ModIntegrations;

namespace RP0
{
    public static partial class KCT_GUI
    {
        public enum RenameType { None, Vessel, Pad, LaunchComplex };

        public static Rect BuildListWindowPosition = new Rect(Screen.width - 400, 40, 500, 1);
        public static Rect EditorBuildListWindowPosition = new Rect(Screen.width - 400, 40, 500, 1);

        private static List<string> _launchSites = new List<string>();
        private static int _mouseOnRolloutButton = -1;
        private static int _mouseOnAirlaunchButton = -1;
        private static bool _isIntegrationSelected, _isConstructionSelected, _isResearchSelected, _isCombinedSelected;
        private static Vector2 _launchSiteScrollView;
        private static Guid _selectedVesselId = new Guid();
        private static bool _isSelectingLaunchSiteForVessel = true;

        private static readonly NextProjectInfo _nextProject = new NextProjectInfo();
        private static readonly ConstructionListReport _constructionReport = new ConstructionListReport();
        private static readonly ResearchQueueReport _researchReport = new ResearchQueueReport();
        private static readonly CombinedProjectList _combinedList = new CombinedProjectList();
        private static readonly IntegrationListReport _integrationReport = new IntegrationListReport();

        private static GUIStyle _redText, _yellowText, _greenText, _blobText, _yellowButton, _redButton, _greenButton, _boldLabel;
        private static GUIContent _emptyTexture, _settingsTexture, _planeTexture, _rocketTexture, _techTexture, _constructTexture, 
            _reconTexture, _rolloutTexture, _rollbackTexture, _airlaunchTexture, _recoveryTexture, _hangarTexture, _repairTexture;
        private const int _width1 = 120;
        private const int _width2 = 100;
        private const int _butW = 20;

        public static void SelectList(string list)
        {
            BuildListWindowPosition.height = EditorBuildListWindowPosition.height = 1;
            switch (list)
            {
                case "Integration":
                    _isIntegrationSelected = !_isIntegrationSelected;
                    _isConstructionSelected = false;
                    _isResearchSelected = false;
                    _isCombinedSelected = false;
                    break;
                case "Construction":
                    _isIntegrationSelected = false;
                    _isConstructionSelected = !_isConstructionSelected;
                    _isResearchSelected = false;
                    _isCombinedSelected = false;
                    break;
                case "Research":
                    _isIntegrationSelected = false;
                    _isConstructionSelected = false;
                    _isResearchSelected = !_isResearchSelected;
                    _isCombinedSelected = false;
                    break;
                case "Combined":
                    _isCombinedSelected = !_isCombinedSelected;
                    _isIntegrationSelected = false;
                    _isConstructionSelected = false;
                    _isResearchSelected = false;
                    break;
                default:
                    _isIntegrationSelected = _isConstructionSelected = _isResearchSelected = _isCombinedSelected = false;
                    break;
            }
        }

        public static void ResetBLWindow(bool deselectList = true)
        {
            BuildListWindowPosition.height = EditorBuildListWindowPosition.height = 1;
            BuildListWindowPosition.width = EditorBuildListWindowPosition.width = 500;
            //if (deselectList)
            //    SelectList("None");
        }

        public static void InitBuildListVars()
        {
            RP0Debug.Log("InitBuildListVars");
            _redText = new GUIStyle(GUI.skin.label);
            _redText.normal.textColor = XKCDColors.KSPNotSoGoodOrange;
            _yellowText = new GUIStyle(GUI.skin.label);
            _yellowText.normal.textColor = XKCDColors.KSPMellowYellow;
            _greenText = new GUIStyle(GUI.skin.label);
            _greenText.normal.textColor = Color.green;
            _blobText = new GUIStyle(GUI.skin.label);
            _blobText.fontSize = 30;
            _blobText.fixedHeight = 20;
            _blobText.alignment = TextAnchor.MiddleCenter;
            // A bullet wider than the label would wrap onto a second line.
            _blobText.wordWrap = false;

            _yellowButton = new GUIStyle(GUI.skin.button);
            _yellowButton.normal.textColor = XKCDColors.KSPMellowYellow;
            _yellowButton.hover.textColor = XKCDColors.KSPMellowYellow;
            _yellowButton.active.textColor = XKCDColors.KSPMellowYellow;
            _redButton = new GUIStyle(GUI.skin.button);
            _redButton.normal.textColor = XKCDColors.KSPNotSoGoodOrange;
            _redButton.hover.textColor = XKCDColors.KSPNotSoGoodOrange;
            _redButton.active.textColor = XKCDColors.KSPNotSoGoodOrange;

            _greenButton = new GUIStyle(GUI.skin.button);
            _greenButton.normal.textColor = Color.green;
            _greenButton.hover.textColor = Color.green;
            _greenButton.active.textColor = Color.green;

            _boldLabel = new GUIStyle(GUI.skin.label);
            _boldLabel.fontStyle = FontStyle.Bold;

            _airlaunchTexture = new GUIContent(GameDatabase.Instance.GetTexture("RP-1/Resources/KCT_airlaunch16", false));
            _constructTexture = new GUIContent(GameDatabase.Instance.GetTexture("RP-1/Resources/KCT_construct16", false));
            _planeTexture = new GUIContent(GameDatabase.Instance.GetTexture("RP-1/Resources/KCT_flight16", false));
            _hangarTexture = new GUIContent(GameDatabase.Instance.GetTexture("RP-1/Resources/KCT_hangar16", false));
            _recoveryTexture = new GUIContent(GameDatabase.Instance.GetTexture("RP-1/Resources/KCT_landing16", false));
            _reconTexture = new GUIContent(GameDatabase.Instance.GetTexture("RP-1/Resources/KCT_recon16", false));
            _rocketTexture = new GUIContent(GameDatabase.Instance.GetTexture("RP-1/Resources/KCT_rocket16", false));
            _rollbackTexture = new GUIContent(GameDatabase.Instance.GetTexture("RP-1/Resources/KCT_rollback16", false));
            _rolloutTexture = new GUIContent(GameDatabase.Instance.GetTexture("RP-1/Resources/KCT_rollout16", false));
            _settingsTexture = new GUIContent(GameDatabase.Instance.GetTexture("RP-1/Resources/KCT_settings16", false));
            _techTexture = new GUIContent(GameDatabase.Instance.GetTexture("RP-1/Resources/KCT_tech16", false));
            _repairTexture = new GUIContent(GameDatabase.Instance.GetTexture("RP-1/Resources/KCT_repair", false));
            _emptyTexture = new GUIContent("");
        }

        public static void DrawBuildListWindow(int windowID)
        {
            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Next:", _windowSkin.label);
            _nextProject.Update();
            ISpaceCenterProject nextThing = _nextProject.Project;
            double timeLeft = _nextProject.TimeLeft;
            if (nextThing != null)
            {
                string txt = _nextProject.Name;
                string locTxt = _nextProject.Location;
                GUILayout.Label(txt);
                GUILayout.Label(locTxt, _windowSkin.label);
                GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(timeLeft, txt+locTxt+nextThing.GetItemName()));

                if (!HighLogic.LoadedSceneIsEditor && TimeWarp.CurrentRateIndex == 0)
                {
                    string tooltip = timeLeft > 86400d * 365.25 * 5 ? null : $"√ Gain/Loss:\n{(SpaceCenterManagement.Instance.GetBudgetDelta(timeLeft)):N0}";
                    if (GUILayout.Button(new GUIContent($"Warp to{Environment.NewLine}Complete", tooltip)))
                        KCTWarpController.Create(null); // warp to next item
                }
                else if (!HighLogic.LoadedSceneIsEditor && TimeWarp.CurrentRateIndex > 0 && GUILayout.Button($"Stop{Environment.NewLine}Warp"))
                {
                    KCTWarpController.StopAnyWarp();
                }
            }
            else
            {
                GUILayout.Label("No Active Projects");
            }
            GUILayout.EndHorizontal();
            _nextProject.UpdateAlarm();

            GUILayout.BeginHorizontal();


            bool integrationSelectedNew = GUILayout.Toggle(_isIntegrationSelected, "Integration", GUI.skin.button);
            if (integrationSelectedNew != _isIntegrationSelected)
                SelectList("Integration");

            bool constructionSelectedNew = false;
            if (KSPUtils.CurrentGameIsCareer())
                constructionSelectedNew = GUILayout.Toggle(_isConstructionSelected, "Construction", GUI.skin.button);
            if (constructionSelectedNew != _isConstructionSelected)
                SelectList("Construction");

            bool techSelectedNew = false;
            if (KSPUtils.CurrentGameHasScience())
                techSelectedNew = GUILayout.Toggle(_isResearchSelected, "Research", GUI.skin.button);
            if (techSelectedNew != _isResearchSelected)
                SelectList("Research");

            bool combinedSelectedNew = GUILayout.Toggle(_isCombinedSelected, "Combined", GUI.skin.button);
            if (combinedSelectedNew != _isCombinedSelected)
                SelectList("Combined");

            //if (GUILayout.Button("Upgrades", AvailablePoints > 0 ? _greenButton : GUI.skin.button))
            //{
            //    GUIStates.ShowUpgradeWindow = true;
            //    GUIStates.ShowBuildList = false;
            //    GUIStates.ShowBLPlus = false;
            //    _LCIndex = KerbalConstructionTimeData.Instance.ActiveKSC.ActiveLaunchComplexID;
            //}
            bool hasIdleEngineers = SpaceCenterManagement.Instance.ActiveSC.HasIdleEngineers;

            if (GUILayout.Button(new GUIContent("Staff", hasIdleEngineers ? "Some engineers are idle!" : (SpaceCenterManagement.Instance.Applicants > 0 ? "Applicants can be hired for free!" : "Hire/fire/reassign staff")),
                hasIdleEngineers ? _yellowButton : (SpaceCenterManagement.Instance.Applicants > 0 ? _greenButton : GUI.skin.button)))
            {
                GUIStates.ShowPersonnelWindow = true;
                //GUIStates.ShowBuildList = false;
                //GUIStates.ShowBLPlus = false;
                _LCIndex = SpaceCenterManagement.Instance.ActiveSC.LCIndex;
                _currentPersonnelHover = PersonnelButtonHover.None;
            }
            if (GUILayout.Button("Plans"))
            {
                GUIStates.ShowBuildPlansWindow = !GUIStates.ShowBuildPlansWindow;
            }
            if (HighLogic.LoadedScene == GameScenes.SPACECENTER)
            {
                if (GUILayout.Button(_settingsTexture, GUILayout.ExpandWidth(false)))
                {
                    GUIStates.ShowBuildList = false;
                    GUIStates.ShowBLPlus = false;
                    ShowSettings();
                }
            }
            GUILayout.EndHorizontal();

            if (_isIntegrationSelected)
            {
                RenderBuildList();
            }
            else if (_isConstructionSelected)
            {
                RenderConstructionList();
            }
            else if (_isResearchSelected)
            {
                RenderTechList();
            }
            else if (_isCombinedSelected)
            {
                RenderCombinedList();
            }

            GUILayout.EndVertical();

            if (!Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
                GUI.DragWindow();

            ref Rect pos = ref (HighLogic.LoadedSceneIsEditor ? ref EditorBuildListWindowPosition : ref BuildListWindowPosition);
            ClampWindow(ref pos, strict: true);
        }

        private static void RenderConstructionList()
        {
            LCSpaceCenter ksc = SpaceCenterManagement.Instance.ActiveSC;

            GUILayout.BeginHorizontal();
            GUILayout.Label("Name:");
            GUILayout.Label("Progress:", GUILayout.Width(_width1 / 2 + 30));
            GUILayout.Label(KCTSettings.Instance.UseDates ? "Completes:" : "Time Left:", GUILayout.Width(_width1));
            GUILayout.Space(20);
            GUILayout.EndHorizontal();
            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(350));

            if (ksc.Constructions.Count == 0)
                GUILayout.Label("No constructions under way at this space center.");

            for (int i = 0; i < ksc.Constructions.Count; i++)
            {
                ConstructionProject constr = ksc.Constructions[i];
                double rCost = constr.RemainingCost;
                GUILayout.BeginHorizontal();

                if (GUILayout.Button("X", GUILayout.Width(_butW)))
                {
                    DialogGUIBase[] options = new DialogGUIBase[2];
                    options[0] = new DialogGUIButton("Yes", () => { constr.CancelIfUnderWay(); });
                    options[1] = new DialogGUIButton("No", () => { });
                    MultiOptionDialog diag = new MultiOptionDialog("cancelConstructionPopup", $"Are you sure you want to stop building {constr.GetItemName()}?\n\nYou have already spent <sprite=\"CurrencySpriteAsset\" name=\"Funds\" tint=1> {constr.spentRushCost:N0} funds on this construction ({(constr.spentCost / constr.cost):P0} of the total).", "Cancel Construction?", null, 300, options);
                    PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), diag, false, HighLogic.UISkin).HideGUIsWhilePopup();
                }

                double buildRate = constr.GetBuildRate();
                DrawTypeIcon(constr);
                KCTUtilities.GetConstructionTooltip(constr, i, out string costTooltip, out string identifier);
                GUILayout.Label(new GUIContent(constr.GetItemName(), "name" + costTooltip));
                GUILayout.Label(new GUIContent($"{constr.GetFractionComplete():P2}", "progress" + costTooltip), GetLabelRightAlignStyle(), GUILayout.Width(_width1 / 2));
                if (buildRate > 0d)
                {
                    double seconds = constr.GetTimeLeft();
                    GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(seconds, identifier), GetLabelRightAlignStyle(), GUILayout.Width(_width1));
                }
                else
                {
                    GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(double.MaxValue, identifier), GetLabelRightAlignStyle(), GUILayout.Width(_width1));
                }

                if (!HighLogic.LoadedSceneIsEditor)
                {
                    // Always draw the button, disabled when there is no progress, so that
                    // dragging the work rate slider to 0 does not change the control IDs
                    // of the sliders below it.
                    bool canWarp = buildRate > 0d;
                    GUI.enabled = canWarp;
                    string warpTooltip = canWarp ? $"√ Gain/Loss:\n{SpaceCenterManagement.Instance.GetBudgetDelta(constr.GetTimeLeft()):N0}" : null;
                    if (GUILayout.Button(new GUIContent("Warp", warpTooltip), GUILayout.Width(45)) && canWarp)
                    {
                        KCTWarpController.Create(constr);
                    }
                    GUI.enabled = true;
                }
                else
                {
                    GUILayout.Space(45);
                }
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("     Work rate:", GUILayout.Width(90));
                GUILayout.Label(new GUIContent(constr.workRate.ToString("P0"), $"rate{identifier}¶Daily cost multiplier: {constr.RushMultiplier:P0}"), GetLabelRightAlignStyle(), GUILayout.Width(40));
                
                float newWorkRate = GUILayout.HorizontalSlider((float)constr.workRate, 0f, 1.5f, GUILayout.Width(150));
                constr.SetWorkRate(newWorkRate);

                GUILayout.Label("Remaining Cost:", GUILayout.Width(100));
                GUILayout.Label($"√{rCost:N0}", GetLabelRightAlignStyle());

                
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            // After the rows, so that the totals follow the work rate sliders
            _constructionReport.Update(ksc);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Cost/day:");
            GUILayout.Label($"√{_constructionReport.CostPerDay:N0}", GetLabelRightAlignStyle());
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Remaining cost of all constructions:");
            GUILayout.Label($"√{_constructionReport.RemainingCost:N0}", GetLabelRightAlignStyle());
            GUILayout.EndHorizontal();
        }

        private static void RenderTechList()
        {
            PersistentObservableList<ResearchProject> techList = SpaceCenterManagement.Instance.TechList;
            _researchReport.Update();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Name:");
            GUILayout.Label("Progress:", GUILayout.Width(_width1 / 2));
            GUILayout.Label(KCTSettings.Instance.UseDates ? "Completes:" : "Time Left:", GUILayout.Width(_width1));
            GUILayout.Space(70);
            GUILayout.EndHorizontal();
            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(350));

            if (techList.Count == 0)
                GUILayout.Label("No tech nodes are being researched!\nBegin research by unlocking tech in the R&D building.");
            for (int i = 0; i < _researchReport.Rows.Count; i++)
            {
                ResearchQueueRow row = _researchReport.Rows[i];
                ResearchProject t = row.Tech;
                GUILayout.BeginHorizontal();

                if (GUILayout.Button("X", GUILayout.Width(_butW)))
                {
                    DialogGUIBase[] options = new DialogGUIBase[2];
                    options[0] = new DialogGUIButton("Yes", () => { ResearchQueue.Cancel(t); });
                    options[1] = new DialogGUIButton("No", () => { });
                    MultiOptionDialog diag = new MultiOptionDialog("cancelNodePopup", $"Are you sure you want to stop researching {t.techName}?\n\nThis will also cancel any dependent techs."
                        + (Crew.CrewHandler.Instance?.GetTrainingCoursesForTech(t.techID) ?? string.Empty), "Cancel Node?", null, 300, options);
                    PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), diag, false, HighLogic.UISkin).HideGUIsWhilePopup();
                    SpaceCenterManagement.Instance.UpdateTechTimes();
                }

                if (row.ShowMoveUp)
                {
                    GUI.enabled = row.CanMoveUp;
                    if (GUILayout.Button("^", GUILayout.Width(_butW)))
                        ResearchQueue.MoveUp(i, GameSettings.MODIFIER_KEY.GetKey());
                    GUI.enabled = true;
                }

                if (row.ShowMoveDown)
                {
                    GUI.enabled = row.CanMoveDown;
                    if (GUILayout.Button("v", GUILayout.Width(_butW)))
                        ResearchQueue.MoveDown(i, GameSettings.MODIFIER_KEY.GetKey());
                    GUI.enabled = true;
                }

                DrawTypeIcon(t);
                GUILayout.Label(t.techName);
                GUILayout.Label($"{t.GetFractionComplete():P2}", GetLabelRightAlignStyle(), GUILayout.Width(_width1 / 2));
                DrawYearBasedMult(row.RateMult);
                switch (row.State)
                {
                    case ResearchRowState.Researching:
                        GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(row.TimeLeft, t.GetItemName()), GetLabelRightAlignStyle(), GUILayout.Width(_width1));
                        break;
                    case ResearchRowState.WaitingForPrereq:
                        GUILayout.Label("Waiting for PreReq", GUILayout.Width(_width1));
                        break;
                    default:
                        GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(row.TimeLeft, t.GetItemName(), row.TimeBefore, true), GetLabelRightAlignStyle(), GUILayout.Width(_width1));
                        break;
                }
                if (row.State == ResearchRowState.Researching)
                {
                    if (!HighLogic.LoadedSceneIsEditor && GUILayout.Button("Warp", GUILayout.Width(45)))
                    {
                        KCTWarpController.Create(t);
                    }
                    else if (HighLogic.LoadedSceneIsEditor)
                        GUILayout.Space(45);
                }
                else
                    GUILayout.Space(45);

                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            if (techList.Count > 0)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Work rate:", GUILayout.Width(90));
                GUILayout.Label(techList[0].workRate.ToString("P0"), GetLabelRightAlignStyle(), GUILayout.Width(40));
                float newWorkRate = GUILayout.HorizontalSlider((float)techList[0].workRate, 0f, 1f, GUILayout.Width(150));
                ResearchQueue.SetWorkRate(newWorkRate);
                GUILayout.EndHorizontal();
            }
        }

        private static void RenderCombinedList()
        {
            _combinedList.Update();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Name:", GUILayout.Width(250));
            GUILayout.Label("Progress:");
            GUILayout.Space(18);
            GUILayout.Label(KCTSettings.Instance.UseDates ? "Completes:" : "Time Left:", GUILayout.Width(_width2));
            GUILayout.EndHorizontal();
            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(350 - GUI.skin.label.lineHeight * 5));

            for (int i = 0; i < _combinedList.Rows.Count; i++)
            {
                CombinedProjectRow row = _combinedList.Rows[i];
                ISpaceCenterProject t = row.Project;
                if (row.IsComplete)
                    continue;

                GUILayout.BeginHorizontal();
                if ((t is HireStaffProject || t is FundTargetProject) &&
                    GUILayout.Button("X", GUILayout.Width(_butW)))
                {
                    (t as HireStaffProject)?.Clear();
                    (t as FundTargetProject)?.Clear();
                }

                DrawTypeIcon(t);
                VesselProject vp;
                if (t is ReconRolloutProject r)
                {
                    if (r.RRType == ReconRolloutProject.RolloutReconType.Reconditioning)
                        GUILayout.Label($"{r.LC.Name}: {r.GetItemName()} {r.launchPadID}");
                    else if ((vp = r.AssociatedVP) != null)
                    {
                        if (r.RRType == ReconRolloutProject.RolloutReconType.Rollout)
                            GUILayout.Label($"{vp.LC.Name}: Rollout {vp.shipName} to {r.launchPadID}");
                        else if(r.RRType == ReconRolloutProject.RolloutReconType.AirlaunchMount || r.RRType == ReconRolloutProject.RolloutReconType.AirlaunchUnmount)
                            GUILayout.Label($"{r.GetItemName()}: {vp.shipName}");
                        else
                            GUILayout.Label($"{vp.LC.Name}: {r.GetItemName()} {vp.shipName}");
                    }
                    else
                        GUILayout.Label(r.GetItemName());
                }
                else if (t is VesselRepairProject)
                {
                    GUILayout.Label(t.GetItemName());
                }
                else if (t is VesselProject b)
                    GUILayout.Label($"{b.LC.Name}: {b.GetItemName()}");
                else if (t is ConstructionProject constr)
                {
                    KCTUtilities.GetConstructionTooltip(constr, i, out string costTooltip, out string identifier);
                    GUILayout.Label(new GUIContent(t.GetItemName(), "name" + costTooltip));
                }
                else if (t is Crew.TrainingCourse course)
                {
                    var sb = StringBuilderCache.Acquire();
                    sb.Append("Astronauts:");
                    foreach (var pcm in course.Students)
                        sb.Append("\n").Append(pcm.displayName);
                    GUILayout.Label(new GUIContent(course.GetItemName(), sb.ToStringAndRelease()));
                }
                else
                    GUILayout.Label(t.GetItemName());

                GUILayout.Label($"{t.GetFractionComplete():P2}", GetLabelRightAlignStyle(), GUILayout.Width(_width1 / 2));

                if (t is ResearchProject)
                    DrawYearBasedMult(row.RateMult);
                else
                    GUILayout.Space(18);

                switch (row.TimeState)
                {
                    case CombinedRowTimeState.Running:
                        GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(row.TimeLeft, "combined" + i), GetLabelRightAlignStyle(), GUILayout.Width(_width1));
                        break;
                    case CombinedRowTimeState.WaitingForPrereq:
                        GUILayout.Label("Waiting for PreReq", GUILayout.Width(_width1));
                        break;
                    case CombinedRowTimeState.SiteReconstructing:
                        GUILayout.Label("(site reconstructing)", GetLabelRightAlignStyle(), GUILayout.Width(_width1));
                        break;
                    case CombinedRowTimeState.PartNotPurchased:
                        GUILayout.Label("(part not purchased)", GetLabelRightAlignStyle(), GUILayout.Width(_width1));
                        break;
                    default:
                        GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(row.TimeLeft, "combined" + i, row.TimeBefore, true), GetLabelRightAlignStyle(), GUILayout.Width(_width1));
                        break;
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.EndScrollView();

            GUILayout.Label("__________________________________________________");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Storage");
            GUILayout.EndHorizontal();

            _scrollPos2 = GUILayout.BeginScrollView(_scrollPos2, GUILayout.Height(GUI.skin.label.lineHeight * 5));

            int idx = 0;
            foreach (var lc in SpaceCenterManagement.Instance.ActiveSC.LaunchComplexes)
            {
                foreach (var b in lc.Warehouse)
                    RenderWarehouseRow(b, idx++);
            }
            if(idx == 0)
                GUILayout.Label("No vessels in storage!");

            GUILayout.EndScrollView();
        }

        private static void DrawYearBasedMult(double mult)
        {
            string rateDesc;
            switch (ResearchQueue.GetRateBand(mult))
            {
                case ResearchRateBand.Speculative:
                    _blobText.normal.textColor = Color.red;
                    rateDesc = "Speculative R&D";
                    break;
                case ResearchRateBand.BleedingEdge:
                    _blobText.normal.textColor = XKCDColors.Orange;
                    rateDesc = "Bleeding edge R&D";
                    break;
                case ResearchRateBand.CatchingUp:
                    _blobText.normal.textColor = Color.green;
                    rateDesc = "Catching up with competition";
                    break;
                default:
                    _blobText.normal.textColor = Color.yellow;
                    rateDesc = "State-of-the art R&D";
                    break;
            }

            string txt = $"{rateDesc}\nResearch rate: {mult:F2}x";
            GUILayout.Label(new GUIContent("•", txt), _blobText, GUILayout.Width(15));
        }

        private static GUIContent GetTypeIcon(ISpaceCenterProject b)
        {
            switch (b.GetProjectType())
            {
                case ProjectType.VAB:
                    return _rocketTexture;

                case ProjectType.SPH:
                    return _planeTexture;

                case ProjectType.Reconditioning:
                    if (b is ReconRolloutProject r)
                    {
                        switch (r.RRType)
                        {
                            case ReconRolloutProject.RolloutReconType.Reconditioning:
                                return _reconTexture;
                            case ReconRolloutProject.RolloutReconType.Recovery:
                                return _recoveryTexture;
                            case ReconRolloutProject.RolloutReconType.Rollback:
                                return _rollbackTexture;
                            case ReconRolloutProject.RolloutReconType.Rollout:
                                return _rolloutTexture;
                        }
                    }
                    return _rocketTexture;

                case ProjectType.AirLaunch:
                    if (b is ReconRolloutProject a && a.RRType == ReconRolloutProject.RolloutReconType.AirlaunchMount)
                        return _airlaunchTexture;
                    return _hangarTexture;

                case ProjectType.KSC:
                    return _constructTexture;

                case ProjectType.TechNode:
                    return _techTexture;

                case ProjectType.VesselRepair:
                    return _repairTexture;

                case ProjectType.CrewRnR:
                    return _emptyTexture;   // TODO: add a custom texture
            }

            return _emptyTexture;
        }

        private static void DrawTypeIcon(ISpaceCenterProject b)
        {
            GUILayout.Label(GetTypeIcon(b), GUILayout.ExpandWidth(false));
        }

        private static void RenderBuildList()
        {
            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(450));

            if (HighLogic.LoadedSceneIsFlight)
            {
                // Recover button shown once at the top in flight, not per LC
                if (KCTUtilities.CanRecoverActiveVesselToStorage(ProjectType.VAB) &&
                    GUILayout.Button("Recover Active Vessel To Warehouse"))
                {
                    if (!KCTUtilities.RecoverActiveVesselToStorage(ProjectType.VAB))
                        PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), "vesselRecoverErrorPopup", "Error!", "There was an error while recovering the ship. Sometimes reloading the scene and trying again works. Sometimes a vessel just can't be recovered this way and you must use the stock recover system.", KSP.Localization.Localizer.GetStringByTag("#autoLOC_190905"), false, HighLogic.UISkin).HideGUIsWhilePopup();
                }
                else if (KCTUtilities.CanRecoverActiveVesselToStorage(ProjectType.SPH) &&
                    GUILayout.Button("Recover Active Vessel To Warehouse"))
                {
                    if (!KCTUtilities.RecoverActiveVesselToStorage(ProjectType.SPH))
                        PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), "vesselRecoverErrorPopup", "Error!", "There was an error while recovering the ship. Sometimes reloading the scene and trying again works. Sometimes a vessel just can't be recovered this way and you must use the stock recover system.", KSP.Localization.Localizer.GetStringByTag("#autoLOC_190905"), false, HighLogic.UISkin).HideGUIsWhilePopup();
                }
            }

            LCSpaceCenter ksc = SpaceCenterManagement.Instance.ActiveSC;
            int warehouseIdx = 0;
            bool anyContent = false;
            bool firstLC = true;
            foreach (LaunchComplex lc in ksc.LaunchComplexes)
            {
                if (!lc.IsOperational) continue;
                if (!firstLC)
                    GUILayout.Label("__________________________________________________");
                firstLC = false;
                RenderLCHeader(lc);
                bool lcHasContent = lc.BuildList.Count > 0 || lc.Warehouse.Count > 0
                    || lc.Recon_Rollout.Count > 0 || lc.VesselRepairs.Count > 0;
                if (lcHasContent)
                {
                    anyContent = true;
                    if (lc.LCType == LaunchComplexType.Pad)
                    {
                        RenderRepairs(lc);
                        RenderRollouts(lc);
                    }
                    if (lc.BuildList.Count > 0)
                        RenderVesselsBeingBuilt(lc);
                    if (lc.Warehouse.Count > 0)
                        warehouseIdx = RenderWarehouseSection(lc, warehouseIdx);
                }
            }
            if (!anyContent)
                GUILayout.Label("No vessels integrating or in storage. Go to the VAB or SPH to start building.");

            GUILayout.EndScrollView();
            RenderLCManagementRow();
        }

        private static void RenderLCHeader(LaunchComplex lc)
        {
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Label(lc.LCType == LaunchComplexType.Pad ? _rocketTexture : _hangarTexture, GUILayout.ExpandWidth(false));
            GUILayout.Label($"{lc.Name} ({lc.SupportedMassAsPrettyText})", _boldLabel, GUILayout.Width(BuildListWindowPosition.width * 0.6f));
            GUILayout.Label(new GUIContent($"{lc.Engineers}/{lc.MaxEngineers} eng", "Engineers assigned / max"), GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            bool rushing = GUILayout.Toggle(lc.IsRushing, new GUIContent("Rush",
                $"Enable rush integration.\nRate: {Database.SettingsSC.RushRateMult:N1}x\nSalary cost: {Database.SettingsSC.RushSalaryMult:N1}x{(lc.LCType == LaunchComplexType.Pad ? "\nLC will not gain efficiency" : string.Empty)}"),
                GUILayout.ExpandWidth(false));
            lc.SetRushing(rushing);
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// Opens the New Launch Complex window, and closes the Launch Complexes window.
        /// </summary>
        public static void OpenNewLC()
        {
            if (HighLogic.LoadedSceneIsEditor)
                SpaceCenterManagement.Instance.EditorRecalculation();
            GUIStates.ShowNewLC = true;
            GUIStates.ShowModifyLC = false;
            GUIStates.ShowLCManagement = false;
            _centralWindowPosition.width = 300;
            _centralWindowPosition.height = 1;
            _newLCData.Name = $"Launch Complex {SpaceCenterManagement.Instance.ActiveSC.LaunchComplexes.Count}";
        }

        private static void RenderLCManagementRow()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("New LC", "Design and build a new Launch Complex"), GUILayout.ExpandWidth(false)))
                OpenNewLC();
            LCSpaceCenter ksc = SpaceCenterManagement.Instance.ActiveSC;
            if (ksc.LaunchComplexes.Count > 1 &&
                GUILayout.Button(new GUIContent("Manage LCs", "View, reorder, and manage all Launch Complexes"), GUILayout.ExpandWidth(false)))
            {
                GUIStates.ShowLCManagement = !GUIStates.ShowLCManagement;
                if (GUIStates.ShowLCManagement)
                {
                    Rect parentPos = BuildListWindowPosition;
                    _manageLCWindowPosition.x = parentPos.center.x - _manageLCWindowPosition.width / 2f;
                    _manageLCWindowPosition.y = parentPos.center.y;
                    _manageLCWindowPosition.height = 1;
                }
            }
            GUILayout.EndHorizontal();
        }

        private static void RenderRollouts(LaunchComplex lc)
        {
            foreach (ReconRolloutProject reconditioning in lc.Recon_Rollout.FindAll(r => r.RRType == ReconRolloutProject.RolloutReconType.Reconditioning))
            {
                GUILayout.BeginHorizontal();
                double tLeft = reconditioning.GetTimeLeft();
                if (!HighLogic.LoadedSceneIsEditor && reconditioning.GetBuildRate() > 0 &&
                    GUILayout.Button(new GUIContent("Warp To", $"√ Gain/Loss:\n{SpaceCenterManagement.Instance.GetBudgetDelta(tLeft):N0}"), GUILayout.Width((_butW + 4) * 3)))
                {
                    KCTWarpController.Create(reconditioning);
                }
                DrawTypeIcon(reconditioning);
                GUILayout.Label($"Reconditioning: {reconditioning.launchPadID}");
                GUILayout.Label($"{reconditioning.GetFractionComplete():P2}", GetLabelRightAlignStyle(), GUILayout.Width(_width1 / 2));
                GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(tLeft, "recon" + reconditioning.launchPadID), GetLabelRightAlignStyle(), GUILayout.Width(_width2));

                GUILayout.EndHorizontal();
            }
        }

        private static void RenderRepairs(LaunchComplex lc)
        {
            foreach (VesselRepairProject repair in lc.VesselRepairs)
            {
                GUILayout.BeginHorizontal();
                double tLeft = repair.GetTimeLeft();
                if (!HighLogic.LoadedSceneIsEditor && repair.GetBuildRate() > 0 &&
                    GUILayout.Button(new GUIContent("Warp To", $"√ Gain/Loss:\n{SpaceCenterManagement.Instance.GetBudgetDelta(tLeft):N0}"), GUILayout.Width((_butW + 4) * 3)))
                {
                    KCTWarpController.Create(repair);
                }

                if (GUILayout.Button("X", GUILayout.Width(_butW)))
                {
                    DialogGUIBase[] options = new DialogGUIBase[2];
                    options[0] = new DialogGUIButton("Yes", () => lc.CancelVesselRepair(repair));
                    options[1] = new DialogGUIButton("No", () => { });
                    MultiOptionDialog diag = new MultiOptionDialog("scrapVesselPopup", $"Are you sure you want to cancel this repair?",
                        "Cancel Repair", null, options: options);
                    PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), diag, false, HighLogic.UISkin).HideGUIsWhilePopup();
                }

                DrawTypeIcon(repair);
                GUILayout.Label($"Repair: {repair.shipName}");
                GUILayout.Label($"{repair.GetFractionComplete():P2}", GetLabelRightAlignStyle(), GUILayout.Width(_width1 / 2));
                GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(tLeft, "repair" + repair.associatedID), GetLabelRightAlignStyle(), GUILayout.Width(_width2));

                GUILayout.EndHorizontal();
            }
        }

        private static void RenderVesselsBeingBuilt(LaunchComplex lc)
        {
            _integrationReport.Update(lc);
            if (lc.BuildList.Count == 0)
            {
                if (HighLogic.LoadedSceneIsEditor)
                    GUILayout.Label("No vessels integrating!");
                else
                    GUILayout.Label($"No vessels integrating! Go to the {(SpaceCenterManagement.Instance.ActiveSC.ActiveLC.LCType == LaunchComplexType.Pad ? "VAB" : "SPH")} to add more.");
            }
            foreach (IntegrationRow row in _integrationReport.Rows)
            {
                VesselProject b = row.Vessel;
                GUILayout.BeginHorizontal();

                if (HighLogic.LoadedSceneIsEditor)
                {
                    if (GUILayout.Button("X", GUILayout.Width(_butW)))
                    {
                        _selectedVesselId = b.shipID;
                        DialogGUIBase[] options = new DialogGUIBase[2];
                        options[0] = new DialogGUIButton("Yes", ScrapSelectedVessel);
                        options[1] = new DialogGUIButton("No", () => { });
                        MultiOptionDialog diag = new MultiOptionDialog("scrapVesselPopup", $"Are you sure you want to scrap this vessel? You will regain "
                            + KCTUtilities.GetScrapRefund(b).GetCostLineOverride(false, false) +".",
                            "Scrap Vessel", null, options: options);
                        PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), diag, false, HighLogic.UISkin).HideGUIsWhilePopup();
                    }
                }
                else
                {
                    if (GUILayout.Button("*", GUILayout.Width(_butW)))
                    {
                        if (_selectedVesselId == b.shipID)
                            GUIStates.ShowBLPlus = !GUIStates.ShowBLPlus;
                        else
                            GUIStates.ShowBLPlus = true;
                        _selectedVesselId = b.shipID;
                    }
                }

                if (row.CanMoveUp && GUILayout.Button("^", GUILayout.Width(_butW)))
                {
                    lc.MoveUpInBuildList(row.Index, GameSettings.MODIFIER_KEY.GetKey());
                }

                if (row.CanMoveDown && GUILayout.Button("v", GUILayout.Width(_butW)))
                {
                    lc.MoveDownInBuildList(row.Index, GameSettings.MODIFIER_KEY.GetKey());
                }

                DrawTypeIcon(b);
                GUILayout.Label(b.shipName);
                GUILayout.Label($"{b.GetFractionComplete():P2}", GetLabelRightAlignStyle(), GUILayout.Width(_width1 / 2));
                if (!row.IsEstimate)
                    GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(row.TimeLeft, b.shipID.ToString()), GetLabelRightAlignStyle(), GUILayout.Width(_width2));
                else
                    GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(row.TimeLeft, b.shipID.ToString(), row.TimeBefore, true), GetLabelRightAlignStyle(), GUILayout.Width(_width2));
                GUILayout.EndHorizontal();
            }
        }

        private static int RenderWarehouseSection(LaunchComplex lc, int startIdx = 0)
        {
            if (lc.Warehouse.Count == 0)
            {
                GUILayout.Label("No vessels in storage!\nThey will be stored here when they are complete.");
            }

            for (int i = 0; i < lc.Warehouse.Count; i++)
            {
                RenderWarehouseRow(lc.Warehouse[i], startIdx + i);
            }
            return startIdx + lc.Warehouse.Count;
        }

        private static void RenderWarehouseRow(VesselProject b, int listIdx)
        {
            if (!b.AllPartsValid)
                return;

            var status = new WarehouseVesselStatus(b);
            string launchSite = status.LaunchSite;
            string vpID = b.shipID.ToString();

            GUIStyle textColor = GUI.skin.label;
            string statusText = "In Storage";
            switch (status.State)
            {
                case WarehouseVesselState.RollingOut:
                    statusText = $"Rolling Out to {launchSite}";
                    textColor = _yellowText;
                    break;
                case WarehouseVesselState.AtPad:
                    statusText = $"At {launchSite}";
                    textColor = _greenText;
                    break;
                case WarehouseVesselState.RollingBack:
                    statusText = $"Rolling Back from {launchSite}";
                    textColor = _yellowText;
                    break;
                case WarehouseVesselState.Recovering:
                    statusText = "Recovering";
                    textColor = _redText;
                    break;
                case WarehouseVesselState.AirlaunchReady:
                    statusText = "Ready";
                    textColor = _greenText;
                    break;
                case WarehouseVesselState.AirlaunchPrep:
                    statusText = status.AirlaunchPrep.GetItemName();
                    textColor = _yellowText;
                    break;
            }
            if (!b.LC.IsOperational)
                textColor = _redText;

            GUILayout.BeginHorizontal();
            if (status.HasOptions && !HighLogic.LoadedSceneIsEditor)
            {
                if (GUILayout.Button("*", GUILayout.Width(_butW)))
                {
                    if (_selectedVesselId == b.shipID)
                        GUIStates.ShowBLPlus = !GUIStates.ShowBLPlus;
                    else
                        GUIStates.ShowBLPlus = true;
                    _selectedVesselId = b.shipID;
                }
            }
            else
                GUILayout.Space(_butW + 4);

            DrawTypeIcon(status.IconProject);
            GUILayout.Label(b.shipName, textColor);

            if (!b.LC.IsOperational)
            {
                GUILayout.Label("(site reconstructing)", GetLabelRightAlignStyle(), GUILayout.ExpandWidth(false));
                GUILayout.EndHorizontal();
                return;
            }

            GUILayout.Label($"{statusText}   ", textColor, GUILayout.ExpandWidth(false));

            ReconRolloutProject rollout = status.Rollout;
            ReconRolloutProject rollback = status.Rollback;
            if (status.Recovery != null)
            {
                GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(status.Recovery.GetTimeLeft(), "recovery"+ vpID), GetLabelRightAlignStyle(), GUILayout.ExpandWidth(false));
            }
            else
            {
                if (status.IsPad)
                {
                    if (!HighLogic.LoadedSceneIsEditor && status.ShowsRollout) //rollout if the pad isn't busy
                    {
                        LaunchPadState lpState = status.PadState;
                        GUIStyle btnColor = _greenButton;
                        if (lpState == LaunchPadState.Destroyed)
                            btnColor = _redButton;
                        else if (lpState <  LaunchPadState.Free)
                            btnColor = _yellowButton;
                        else if (!status.MeetsFacilityRequirements)
                            btnColor = _yellowButton;
                        if (status.RolloutPreview.cost > 0d)
                            GUILayout.Label($"√{status.RolloutCost:N0}");
                        GUIContent rolloutText = listIdx == _mouseOnRolloutButton ? RP0DTUtils.GetColonFormattedTimeWithTooltip(status.RolloutPreview.GetTimeLeft(), "rollout"+ vpID) : new GUIContent("Rollout");
                        if (GUILayout.Button(rolloutText, btnColor, GUILayout.ExpandWidth(false)))
                        {
                            ProcessRollout(status);
                        }
                        if (Event.current.type == EventType.Repaint)
                            if (GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
                                _mouseOnRolloutButton = listIdx;
                            else if (listIdx == _mouseOnRolloutButton)
                                _mouseOnRolloutButton = -1;
                    }
                    else if (!HighLogic.LoadedSceneIsEditor && rollback == null && rollout != null && !rollout.IsComplete() &&
                             GUILayout.Button(RP0DTUtils.GetColonFormattedTimeWithTooltip(rollout.GetTimeLeft(), "rollout"+ vpID), GUILayout.ExpandWidth(false)))    //swap rollout to rollback
                    {
                        rollout.SwitchDirection();
                    }
                    else if (!HighLogic.LoadedSceneIsEditor && rollback != null && !rollback.IsComplete())
                    {
                        if (status.CanReverseRollback)
                        {
                            if (GUILayout.Button(RP0DTUtils.GetColonFormattedTimeWithTooltip(rollback.GetTimeLeft(), "rollback"+ vpID), GUILayout.ExpandWidth(false)))    //switch rollback back to rollout
                                rollback.SwitchDirection();
                        }
                        else
                        {
                            GUILayout.Label(RP0DTUtils.GetColonFormattedTimeWithTooltip(rollback.GetTimeLeft(), "rollback"+ vpID), GetLabelRightAlignStyle(), GUILayout.ExpandWidth(false));
                        }
                    }
                    else if (HighLogic.LoadedScene != GameScenes.TRACKSTATION &&
                             rollout != null && rollout.IsComplete())
                    {
                        PadLaunchState padLaunchState = status.GetPadLaunchState(out LCLaunchPad pad);
                        GUIStyle btnColor = _greenButton;
                        string launchTxt = "Launch";
                        switch (padLaunchState)
                        {
                            case PadLaunchState.NoPad:
                                launchTxt = "No Pad";
                                btnColor = _redButton;
                                break;
                            case PadLaunchState.RepairsRequired:
                                launchTxt = "Repairs Required";
                                btnColor = _redButton;
                                break;
                            case PadLaunchState.Reconditioning:
                                launchTxt = "Reconditioning";
                                btnColor = _yellowButton;
                                break;
                        }

                        if (GameSettings.MODIFIER_KEY.GetKey() && GUILayout.Button("Roll Back", GUILayout.ExpandWidth(false)))
                        {
                            rollout.SwitchDirection();
                        }
                        else if (!HighLogic.LoadedSceneIsEditor && HighLogic.LoadedScene != GameScenes.TRACKSTATION &&
                                 !GameSettings.MODIFIER_KEY.GetKey() &&
                                 GUILayout.Button(launchTxt, btnColor, GUILayout.ExpandWidth(false)))
                        {
                            ProcessRocketLaunch(status, pad);
                        }
                    }
                }
                else
                {
                    RenderMountUnmountAirlaunch(status, listIdx);

                    string launchBtnText = status.AirlaunchPrep != null ? "Airlaunch" : "Launch";
                    if (!HighLogic.LoadedSceneIsEditor && HighLogic.LoadedScene != GameScenes.TRACKSTATION && status.CanLaunchFromRunway &&
                        GUILayout.Button(launchBtnText, GUILayout.ExpandWidth(false)))
                    {
                        ProcessPlaneLaunch(status);
                    }
                }
            }

            GUILayout.EndHorizontal();
        }

        private static void ShowFailedFacilityChecksPopup(List<string> failedFacilityChecks, string lcText)
        {
            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), "cannotLaunchEditorChecksPopup", "Cannot Launch!", $"Warning! This vessel did not pass the editor checks! Until you upgrade this launch complex{lcText} it cannot be launched. Listed below are the failed checks:\n" + string.Join("\n", failedFacilityChecks.Select(s => $"• {s}").ToArray()), "Acknowledged", false, HighLogic.UISkin).HideGUIsWhilePopup();
        }

        private static void ShowPadOccupiedPopup(Vessel waitingVessel)
        {
            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), "cannotRollOutVesselOnPad", "Cannot Roll out!", $"{waitingVessel.vesselName} is already waiting on the launch pad.", "Acknowledged", false, HighLogic.UISkin).HideGUIsWhilePopup();
        }

        private static void ProcessRollout(WarehouseVesselStatus status)
        {
            switch (status.StartRollout(out List<LCLaunchPad> freePads, out Vessel waitingVessel))
            {
                case RolloutResult.ChoosePad:
                    {
                        // Multiple free pads — let the player pick one
                        List<DialogGUIBase> opts = new List<DialogGUIBase>();
                        foreach (LCLaunchPad pad in freePads)
                        {
                            LCLaunchPad capturedPad = pad;
                            opts.Add(new DialogGUIButton(capturedPad.name, () =>
                            {
                                if (status.RolloutToPad(capturedPad, out Vessel padVessel) == RolloutResult.PadOccupied)
                                    ShowPadOccupiedPopup(padVessel);
                            }));
                        }
                        opts.Add(new DialogGUIButton("Cancel", () => { }));
                        PopupDialog.SpawnPopupDialog(new MultiOptionDialog("padPickerPopup", "Select a launch pad to roll out to:", "Roll Out", null, opts.ToArray()), false, HighLogic.UISkin).HideGUIsWhilePopup();
                        break;
                    }
                case RolloutResult.PadOccupied:
                    ShowPadOccupiedPopup(waitingVessel);
                    break;
                case RolloutResult.FailedFacilityChecks:
                    ShowFailedFacilityChecksPopup(status.FailedFacilityChecks, string.Empty);
                    break;
                case RolloutResult.PadDestroyed:
                    PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), "cannotRollOutDestroyedPopup", "Cannot Roll out!", "You must repair the launchpad before you can roll out to it!", "Acknowledged", false, HighLogic.UISkin).HideGUIsWhilePopup();
                    break;
                case RolloutResult.PadReconditioning:
                    PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), "cannotRollOutReconditioningPopup", "Cannot Roll out!", "You must finish reconditioning at least one pad before you can roll out to it!", "Acknowledged", false, HighLogic.UISkin).HideGUIsWhilePopup();
                    break;
                case RolloutResult.PadsBusy:
                    PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), "cannotRollOutBusyPopup", "Cannot Roll out!", "All pads are in use by other vessels", "Acknowledged", false, HighLogic.UISkin).HideGUIsWhilePopup();
                    break;
            }
        }

        /// <summary>
        /// Opens the crew assignment of the vessel being launched, and closes the Space Center Management window.
        /// </summary>
        public static void ShowCrewAssignment()
        {
            GUIStates.ShowBuildList = false;
            SpaceCenterManagement.ToolbarControl?.SetFalse();
            _centralWindowPosition.height = 1;
            AssignInitialCrew();
            GUIStates.ShowShipRoster = true;
        }

        private static void ProcessRocketLaunch(WarehouseVesselStatus status, LCLaunchPad pad)
        {
            switch (status.PrepareRocketLaunch(pad, out List<string> facilityChecks, out ReconRolloutProject recon))
            {
                case LaunchCheckResult.FailedFacilityChecks:
                    ShowFailedFacilityChecksPopup(facilityChecks, string.Empty);
                    return;
                case LaunchCheckResult.PadReconditioning:
                    ScreenMessage message = new ScreenMessage($"Cannot launch while launch pad is being reconditioned. It will be finished in {RP0DTUtils.GetFormattedTime(recon.GetTimeLeft(), 0, false)}", 4f, ScreenMessageStyle.UPPER_CENTER);
                    ScreenMessages.PostScreenMessage(message);
                    return;
            }
            GameplayTips.Instance.ShowNoActiveContractWarning(pass =>
            {
                if (!pass) return;

                switch (status.LaunchFromPad(pad))
                {
                    case LaunchResult.Launched:
                        GUIStates.ShowBLPlus = false;
                        break;
                    case LaunchResult.NeedsCrew:
                        GUIStates.ShowBLPlus = false;
                        ShowCrewAssignment();
                        break;
                    case LaunchResult.SiteOccupied:
                        ShowClearLaunchWindow(pad.launchSiteName);
                        break;
                }
            });
        }

        /// <summary>
        /// Opens the Airlaunch window for the vessel being launched, and closes the Space Center Management window.
        /// </summary>
        public static void ShowAirlaunchWindow()
        {
            GUIStates.ShowBuildList = false;
            GUIStates.ShowAirlaunch = true;
        }

        private static void ProcessPlaneLaunch(WarehouseVesselStatus status)
        {
            switch (status.CheckRunwayLaunch(out List<string> facilityChecks))
            {
                case LaunchCheckResult.FailedFacilityChecks:
                    ShowFailedFacilityChecksPopup(facilityChecks, " (the Hangar)");
                    return;
                case LaunchCheckResult.RunwayDestroyed:
                    ScreenMessages.PostScreenMessage("You must repair the runway prior to launch!", 4f, ScreenMessageStyle.UPPER_CENTER);
                    return;
            }
            GameplayTips.Instance.ShowNoActiveContractWarning(pass =>
            {
                if (!pass) return;

                GUIStates.ShowBLPlus = false;
                switch (status.LaunchFromRunway())
                {
                    case LaunchResult.Airlaunch:
                        ShowAirlaunchWindow();
                        break;
                    case LaunchResult.NeedsCrew:
                        ShowCrewAssignment();
                        break;
                    case LaunchResult.SiteOccupied:
                        ShowClearLaunchWindow("Runway");
                        GUIStates.ShowAirlaunch = status.AirlaunchPrep != null;
                        break;
                }
            });
        }

        private static void RenderMountUnmountAirlaunch(WarehouseVesselStatus status, int listIdx)
        {
            const float prepButtonWidth = 125f;
            ReconRolloutProject airlaunchPrep = status.AirlaunchPrep;
            if (status.CanPrepareAirlaunch)
            {
                string vpID = status.Vessel.shipID.ToString();
                if (status.CheapestCarrier == null)
                {
                    // No owned carrier fits, but the prep window can buy one that does
                    bool canBuy = status.CanBuyFittingCarrier;
                    string tooltip = "No purchased carrier can lift this vessel.";
                    if (!canBuy)
                    {
                        AirlaunchTechLevel needed = status.NeededCarrier;
                        tooltip = needed != null ? $"No current carrier aircraft can lift this vessel. Needs {needed.UnlockHint}."
                                                 : "No carrier aircraft can lift this vessel.";
                    }
                    GUI.enabled = canBuy;
                    if (GUILayout.Button(new GUIContent("Prep for airlaunch", tooltip), GUILayout.Width(prepButtonWidth)))
                        OpenAirlaunchPrepWindow(status.Vessel);
                    GUI.enabled = true;
                    return;
                }

                // Show the cost and time of the cheapest carrier that fits; the prep window shows all of them.
                if (status.AirlaunchPrepPreview.cost > 0d)
                    GUILayout.Label($"√{status.AirlaunchPrepCost:N0}", GUILayout.ExpandWidth(false));
                GUIContent airlaunchText = listIdx == _mouseOnAirlaunchButton ? RP0DTUtils.GetColonFormattedTimeWithTooltip(status.AirlaunchPrepPreview.GetTimeLeft(), "airlaunch" + vpID) : new GUIContent("Prep for airlaunch");
                if (GUILayout.Button(airlaunchText, GUILayout.Width(prepButtonWidth)))
                {
                    OpenAirlaunchPrepWindow(status.Vessel);
                }
                if (Event.current.type == EventType.Repaint)
                    if (GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
                        _mouseOnAirlaunchButton = listIdx;
                    else if (listIdx == _mouseOnAirlaunchButton)
                        _mouseOnAirlaunchButton = -1;
            }
            else if (airlaunchPrep != null)
            {
                GUIContent btnText = airlaunchPrep.IsComplete() ? new GUIContent("Unmount") : RP0DTUtils.GetColonFormattedTimeWithTooltip(airlaunchPrep.GetTimeLeft(), "airlaunch" + airlaunchPrep.associatedID);
                if (GUILayout.Button(btnText, GUILayout.ExpandWidth(false)))
                {
                    airlaunchPrep.SwitchDirection();
                }
            }
        }


        public static void DrawLCManagentWindow(int id)
        {
            LCSpaceCenter ksc = SpaceCenterManagement.Instance.ActiveSC;
            int count = ksc.LaunchComplexes.Count;

            GUILayout.BeginVertical();
            for (int i = 0; i < count; i++)
            {
                LaunchComplex lc = ksc.LaunchComplexes[i];
                bool isHangar = i == LCSpaceCenter.HangarIndex;

                GUILayout.BeginHorizontal();

                GUI.enabled = ksc.CanMoveLaunchComplexUp(i);
                if (GUILayout.Button("▲", GUILayout.Width(22)))
                    ksc.SwapLaunchComplexes(i, i - 1);

                GUI.enabled = ksc.CanMoveLaunchComplexDown(i);
                if (GUILayout.Button("▼", GUILayout.Width(22)))
                    ksc.SwapLaunchComplexes(i, i + 1);

                GUI.enabled = lc.IsOperational;
                string lcText = $"{lc.Name} ({lc.SupportedMassAsPrettyText})";
                string lcTooltip = $"Size limit: {lc.SupportedSizeAsPrettyText}\nHuman-Rated: {(lc.IsHumanRated ? "Yes" : "No")}";
                GUILayout.Label(new GUIContent(lcText, lcTooltip));

                GUI.enabled = true;
                if (GUILayout.Button(new GUIContent("Rename", "Rename this Launch Complex"), GUILayout.ExpandWidth(false)))
                {
                    ksc.SwitchLaunchComplex(i);
                    _renameType = RenameType.LaunchComplex;
                    _newName = lc.Name;
                    GUIStates.ShowDismantlePad = false;
                    GUIStates.ShowModifyLC = false;
                    GUIStates.ShowDismantleLC = false;
                    GUIStates.ShowNewPad = false;
                    GUIStates.ShowNewLC = false;
                    GUIStates.ShowLCResources = false;
                    GUIStates.ShowLCManagement = false;
                    GUIStates.ShowRename = true;
                    GUIStates.ShowBuildList = false;
                    GUIStates.ShowBLPlus = false;
                    _centralWindowPosition.width = 300;
                }

                bool canDismantle = !isHangar && lc.LCType == LaunchComplexType.Pad && !HighLogic.LoadedSceneIsEditor;
                if (canDismantle)
                {
                    bool canDismantleNow = lc.CanDismantle;
                    const string dismantleFailTooltip = "Currently in use! No projects can be underway or vessels at pads/airlaunching.";
                    if (GUILayout.Button(new GUIContent("Dismantle", canDismantleNow ? "Dismantle this Launch Complex." : dismantleFailTooltip),
                        canDismantleNow ? GUI.skin.button : _redButton, GUILayout.ExpandWidth(false)))
                    {
                        if (canDismantleNow)
                        {
                            ksc.SwitchLaunchComplex(i);
                            GUIStates.ShowDismantlePad = false;
                            GUIStates.ShowModifyLC = false;
                            GUIStates.ShowDismantleLC = true;
                            GUIStates.ShowNewPad = false;
                            GUIStates.ShowNewLC = false;
                            GUIStates.ShowLCResources = false;
                            GUIStates.ShowLCManagement = false;
                            GUIStates.ShowRename = false;
                            GUIStates.ShowBuildList = false;
                            GUIStates.ShowBLPlus = false;
                            _centralWindowPosition.width = 300;
                            _centralWindowPosition.height = 1;
                        }
                        else
                        {
                            PopupDialog.SpawnPopupDialog(new MultiOptionDialog("KCTCantModify", dismantleFailTooltip, "Can't Dismantle", null,
                                new DialogGUIButton(KSP.Localization.Localizer.GetStringByTag("#autoLOC_190905"), () => { })), false, HighLogic.UISkin).HideGUIsWhilePopup();
                        }
                    }
                }

                if (!isHangar && lc.LCType == LaunchComplexType.Pad && !HighLogic.LoadedSceneIsEditor &&
                    GUILayout.Button(new GUIContent("New Pad", "Build an additional launch pad for this LC"), GUILayout.ExpandWidth(false)))
                {
                    ksc.SwitchLaunchComplex(i);
                    _newName = $"LaunchPad {(lc.LaunchPads.Count + 1)}";
                    GUIStates.ShowDismantlePad = false;
                    GUIStates.ShowModifyLC = false;
                    GUIStates.ShowDismantleLC = false;
                    GUIStates.ShowNewPad = true;
                    GUIStates.ShowNewLC = false;
                    GUIStates.ShowLCResources = false;
                    GUIStates.ShowLCManagement = false;
                    GUIStates.ShowRename = false;
                    GUIStates.ShowBuildList = false;
                    GUIStates.ShowBLPlus = false;
                    _centralWindowPosition.width = 300;
                    _centralWindowPosition.height = 1;
                }

                GUILayout.EndHorizontal();

                if (lc.LCType == LaunchComplexType.Pad)
                {
                    for (int j = 0; j < lc.LaunchPads.Count; j++)
                    {
                        LCLaunchPad pad = lc.LaunchPads[j];
                        GUILayout.BeginHorizontal();
                        GUILayout.Space(44); // indent under LC name
                        string padLabel = pad.HasCustomLaunchSite ?$"{pad.name} ({pad.launchSiteName})" : pad.name;
                        GUILayout.Label(padLabel, GUILayout.ExpandWidth(true));

                        if (GUILayout.Button(new GUIContent("Rename", "Rename this launch pad"), GUILayout.ExpandWidth(false)))
                        {
                            ksc.SwitchLaunchComplex(i);
                            lc.SwitchLaunchPad(j);
                            _renameType = RenameType.Pad;
                            _newName = pad.name;
                            GUIStates.ShowDismantlePad = false;
                            GUIStates.ShowModifyLC = false;
                            GUIStates.ShowDismantleLC = false;
                            GUIStates.ShowNewPad = false;
                            GUIStates.ShowNewLC = false;
                            GUIStates.ShowLCResources = false;
                            GUIStates.ShowLCManagement = false;
                            GUIStates.ShowRename = true;
                            GUIStates.ShowBuildList = false;
                            GUIStates.ShowBLPlus = false;
                        }

                        if (GUILayout.Button(new GUIContent("Location", "Choose KerbalKonstructs launch site"), GUILayout.ExpandWidth(false)))
                        {
                            _launchSites = KCTUtilities.GetLaunchSites(true);
                            if (_launchSites.Any())
                            {
                                ksc.SwitchLaunchComplex(i);
                                lc.SwitchLaunchPad(j);
                                _isSelectingLaunchSiteForVessel = false;
                                GUIStates.ShowLaunchSiteSelector = true;
                                GUIStates.ShowLCManagement = false;
                                _centralWindowPosition.width = 300;
                            }
                            else
                            {
                                PopupDialog.SpawnPopupDialog(new MultiOptionDialog("KCTNoLaunchsites", "No launch sites available!", "No Launch Sites", null,
                                    new DialogGUIButton(KSP.Localization.Localizer.GetStringByTag("#autoLOC_190905"), () => { })), false, HighLogic.UISkin).HideGUIsWhilePopup();
                            }
                        }

                        if (lc.CanDismantlePad(pad) && GUILayout.Button(new GUIContent("Dismantle", "Permanently dismantle this pad"), GUILayout.ExpandWidth(false)))
                        {
                            ksc.SwitchLaunchComplex(i);
                            lc.SwitchLaunchPad(j);
                            _centralWindowPosition.height = 1;
                            GUIStates.ShowDismantlePad = true;
                            GUIStates.ShowModifyLC = false;
                            GUIStates.ShowDismantleLC = false;
                            GUIStates.ShowNewPad = false;
                            GUIStates.ShowNewLC = false;
                            GUIStates.ShowLCResources = false;
                            GUIStates.ShowLCManagement = false;
                            GUIStates.ShowRename = false;
                            GUIStates.ShowBuildList = false;
                            GUIStates.ShowBLPlus = false;
                        }

                        GUILayout.EndHorizontal();
                    }
                }
            }
            if (GUILayout.Button("Close"))
                GUIStates.ShowLCManagement = false;
            GUILayout.EndVertical();

            ClampWindow(ref _manageLCWindowPosition);
            if (!Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
                GUI.DragWindow();
        }

        private static void DrawBLPlusWindow(int windowID)
        {
            Rect parentPos = HighLogic.LoadedSceneIsEditor ? EditorBuildListWindowPosition : BuildListWindowPosition;
            _blPlusPosition.yMin = parentPos.yMin;
            _blPlusPosition.height = 225;
            VesselProject b = KCTUtilities.FindVPByID(SpaceCenterManagement.Instance.ActiveSC.ActiveLC, _selectedVesselId);
            GUILayout.BeginVertical();
            var options = new VesselOptionsStatus(b);

            if (options.CanSelectLaunchSite && GUILayout.Button("Select LaunchSite"))
            {
                _launchSites = KCTUtilities.GetLaunchSites(b.Type == ProjectType.VAB);
                if (_launchSites.Any())
                {
                    GUIStates.ShowBLPlus = false;
                    GUIStates.ShowLaunchSiteSelector = true;
                    _centralWindowPosition.width = 300;
                }
                else
                {
                    PopupDialog.SpawnPopupDialog(new MultiOptionDialog("KCTNoLaunchsites", "No launch sites available to choose from. Try visiting an editor first.", "No Launch Sites", null, new DialogGUIButton(KSP.Localization.Localizer.GetStringByTag("#autoLOC_190905"), () => { })), false, HighLogic.UISkin).HideGUIsWhilePopup();
                }
            }

            if (options.CanScrap && GUILayout.Button("Scrap"))
            {
                GUIStates.ShowBLPlus = false;
                DialogGUIBase[] dialogOptions = new DialogGUIBase[2];
                dialogOptions[0] = new DialogGUIButton("Yes", ScrapSelectedVessel);
                dialogOptions[1] = new DialogGUIButton("No", () => { });
                MultiOptionDialog diag = new MultiOptionDialog("scrapVesselPopup", $"Are you sure you want to scrap this vessel? You will regain "
                            + KCTUtilities.GetScrapRefund(b).GetCostLineOverride(false, false) + ".",
                            "Scrap Vessel", null, options: dialogOptions);
                PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), diag, false, HighLogic.UISkin).HideGUIsWhilePopup();
                ResetBLWindow(false);
            }

            if (options.CanEdit && GUILayout.Button("Edit"))
            {
                GUIStates.ShowBLPlus = false;
                EditorWindowPosition.height = 1;
                KCTUtilities.StartVesselEdit(b);
            }

            if (GUILayout.Button("Rename"))
            {
                _centralWindowPosition.width = 360;
                _centralWindowPosition.x = (Screen.width - 360) / 2;
                _centralWindowPosition.height = 1;
                GUIStates.ShowBuildList = false;
                GUIStates.ShowBLPlus = false;
                GUIStates.ShowNewPad = false;
                GUIStates.ShowNewLC = false;
                GUIStates.ShowLCResources = false;
                GUIStates.ShowRename = true;
                _newName = b.shipName;
                _renameType = RenameType.Vessel;
            }

            if (GUILayout.Button("Duplicate"))
            {
                KCTUtilities.DuplicateVessel(b);
            }

            if (GUILayout.Button("Add to Plans"))
            {
                AddVesselToPlansList(b.CreateCopy());
            }

            if (options.Rollout != null && GUILayout.Button("Rollback"))
            {
                options.Rollout.SwitchDirection();
                GUIStates.ShowBLPlus = false;
            }

            if (options.CanWarpTo && GUILayout.Button(new GUIContent("Warp To", $"√ Gain/Loss:\n{SpaceCenterManagement.Instance.GetBudgetDelta(b.GetTimeLeft()):N0}")))
            {
                KCTWarpController.Create(b);
                GUIStates.ShowBLPlus = false;
            }

            if (options.CanMoveToTop && GUILayout.Button("Move to Top"))
            {
                if (_isIntegrationSelected)
                {
                    b.LC.MoveToTopOfBuildList(b);
                }
            }

            if (GUILayout.Button("Close"))
            {
                GUIStates.ShowBLPlus = false;
            }

            GUILayout.EndVertical();

            float width = _blPlusPosition.width;
            _blPlusPosition.x = parentPos.x - width;
            _blPlusPosition.width = width;
        }

        public static void DrawLaunchSiteChooser(int windowID)
        {
            LaunchComplex activeLC = SpaceCenterManagement.Instance.ActiveSC.ActiveLC;

            GUILayout.BeginVertical();
            _launchSiteScrollView = GUILayout.BeginScrollView(_launchSiteScrollView, GUILayout.Height((float)Math.Min(Screen.height * 0.75, 25 * _launchSites.Count + 10)));

            foreach (string launchsite in _launchSites)
            {
                if (GUILayout.Button(launchsite))
                {
                    if (_isSelectingLaunchSiteForVessel)
                    {
                        //Set the chosen vessel's launch site to the selected site
                        VesselProject vp = KCTUtilities.FindVPByID(null, _selectedVesselId);
                        vp.launchSite = launchsite;
                    }
                    else
                    {
                        activeLC.ActiveLPInstance.launchSiteName = launchsite;
                        _isSelectingLaunchSiteForVessel = true; // reset
                        GUIStates.ShowLCManagement = true;
                    }
                    GUIStates.ShowLaunchSiteSelector = false;
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            CenterWindow(ref _centralWindowPosition);
        }

        private static void ScrapSelectedVessel()
        {
            KCTUtilities.ScrapVessel(_selectedVesselId);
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
