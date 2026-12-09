using System;
using System.Collections.Generic;
using UnityEngine;

namespace RP0
{
    public static partial class KCT_GUI
    {
        private static readonly GUIContent _extraPadsContent = new GUIContent("Extra Pad Cost:", "Cost to build additional pads past the first once LC is constructed");
        private static readonly GUIContent _cleanButtonContent = new GUIContent("Clean", "Set the LC stats to support only the current vessel, removing support for other vessels to reduce maintenance costs in exchange for a longer renovation time");
        private static readonly GUIContent _existingButtonContent = new GUIContent("Existing", "Set the LC stats to match the currently existing LC");
        private static string _tonnageLimit = "1";
        private static string _heightLimit = "10";
        private static string _widthLimit = "2";
        private static string _lengthLimit = "2";
        private static readonly LCDesign _lcDesign = LCDesignSession.Design;
        // The stats the fields of the window edit
        private static readonly LCData _newLCData = _lcDesign.Data;
        // Text of the amount field of each resource in _lcDesign.ResourceNames
        private static List<string> _allResourceValues = new List<string>();
        private static Vector2 _resourceListScroll = new Vector2();
        private static bool _overrideShowBuildPlans = false;

        private static void SetStrings()
        {
            _tonnageLimit = _newLCData.massMax.ToString("F0");
            _heightLimit = _newLCData.sizeMax.y.ToString("F0");
            _widthLimit = _newLCData.sizeMax.x.ToString("F0");
            _lengthLimit = _newLCData.sizeMax.z.ToString("F0");
        }

        private static void SetResources()
        {
            _lcDesign.RefreshResourceNames();
            IReadOnlyList<string> resourceNames = _lcDesign.ResourceNames;
            _allResourceValues.Clear();
            for (int i = 0; i < resourceNames.Count; i++)
            {
                if (_newLCData.resourcesHandled.TryGetValue(resourceNames[i], out double resourceValue))
                {
                    _allResourceValues.Add(Math.Ceiling(resourceValue).ToString("F0"));
                }
                else
                {
                    _allResourceValues.Add("0");
                }
            }
        }

        private static void SetFieldsFromLC(LaunchComplex LC)
        {
            _lcDesign.SetFrom(LC);
            SetStrings();
            SetResources();
        }

        private static void SetFieldsFromVessel(VesselProject vp, LaunchComplex lc = null)
        {
            _lcDesign.SetFromVessel(vp, lc);
            _newName = _newLCData.Name;
            SetStrings();
            SetResources();
        }

        private static void SetFieldsFromVesselKeepOld(VesselProject vp, LaunchComplex lc)
        {
            if (!_lcDesign.AddVesselSupport(vp, lc))
                return;

            // Reset based on our new values.
            SetStrings();
            SetResources();
        }

        public static void DrawNewLCWindow(int windowID)
        {
            LaunchComplex activeLC = SpaceCenterManagement.Instance.ActiveSC.ActiveLC;

            bool isModify = GUIStates.ShowModifyLC;
            bool isHangar = isModify && activeLC.LCType == LaunchComplexType.Hangar;

            GUILayout.BeginVertical();
            if (isModify)
            {
                GUILayout.Label(activeLC.Name);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Tonnage limits:");
                GUILayout.Label(activeLC.SupportedMassAsPrettyText, GetLabelRightAlignStyle(), GUILayout.ExpandWidth(false));
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Size limits:");
                GUILayout.Label(activeLC.SupportedSizeAsPrettyText, GetLabelRightAlignStyle(), GUILayout.ExpandWidth(false));
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Human Rated:");
                GUILayout.Label(activeLC.IsHumanRated ? "Yes" : "No", GetLabelRightAlignStyle(), GUILayout.ExpandWidth(false));
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Max Engineers:", GUILayout.ExpandWidth(false));
                GUILayout.Label($"{activeLC.MaxEngineers:N0}", GetLabelRightAlignStyle());
                GUILayout.EndHorizontal();

                double oldMaintenance = LCDesign.GetDailyUpkeep(activeLC);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Yearly Upkeep:", GUILayout.ExpandWidth(false));
                GUILayout.Label(new GUIContent($"√{(oldMaintenance * 365.25d):N0}", $"Daily: √{oldMaintenance:N1}"), GetLabelRightAlignStyle());
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Name:", GUILayout.ExpandWidth(false));
                _newLCData.Name = GUILayout.TextField(_newLCData.Name, _MaxNameChars);
                GUILayout.EndHorizontal();
            }

            GUILayout.Label(isModify ? "New Limits" : "Launch Complex Limits:");

            // A failed parse sets the stat to 0 and skips the stats after it. The hangar's tonnage can't be changed.
            bool parsedTonnage = true;
            if (!isHangar)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Maximum tonnage:", GUILayout.ExpandWidth(false));
                _tonnageLimit = GUILayout.TextField(_tonnageLimit, LCDesign.MaxTonnageChars, GetTextFieldRightAlignStyle()).Replace(",", string.Empty).Replace(".", string.Empty).Replace("-", string.Empty);
                parsedTonnage = float.TryParse(_tonnageLimit, out _newLCData.massMax);
                GUILayout.EndHorizontal();
            }

            bool parsedLimits = parsedTonnage &&
                float.TryParse(_lengthLimit, out _newLCData.sizeMax.z) &&
                float.TryParse(_widthLimit, out _newLCData.sizeMax.x) &&
                float.TryParse(_heightLimit, out _newLCData.sizeMax.y);
            _lcDesign.Update(isModify ? activeLC : null, parsedLimits);

            if (!isHangar)
            {
                bool isMinBad = _lcDesign.IsEditorVesselBelowMinTonnage;
                GUILayout.BeginHorizontal();
                if (isMinBad)
                    GUILayout.Label("Minimum tonnage:", GetLabelStyleYellow());
                else
                    GUILayout.Label("Minimum tonnage:");
                GUILayout.Label(_lcDesign.MinTonnage.ToString("N0"),
                    (isMinBad
                    ? GetLabelRightAlignStyleYellow()
                    : GetLabelRightAlignStyle()), GUILayout.ExpandWidth(false));
                GUILayout.EndHorizontal();

                if (isModify)
                {
                    int maxMax = (int)_newLCData.MaxPossibleMass;
                    int maxMin = (int)_newLCData.MinPossibleMass;
                    bool isAboveMax = _lcDesign.IsAboveUpgradeLimit;
                    bool isBelowMin = _lcDesign.IsBelowDowngradeLimit;
                    GUILayout.BeginHorizontal();
                    if (isAboveMax)
                        GUILayout.Label("Upgrade Limit for max tng:", GetLabelStyleYellow());
                    else
                        GUILayout.Label("Upgrade Limit for max tng:");
                    GUILayout.Label($"{maxMax:N0}",
                        isAboveMax ? GetLabelRightAlignStyleYellow() : GetLabelRightAlignStyle(),
                        GUILayout.ExpandWidth(false));
                    GUILayout.EndHorizontal();

                    GUILayout.BeginHorizontal();
                    if (isBelowMin)
                        GUILayout.Label("Downgrade Limit for max tng:", GetLabelStyleYellow());
                    else
                        GUILayout.Label("Downgrade Limit for max tng:");
                    GUILayout.Label($"{maxMin:N0}",
                        isBelowMin ? GetLabelRightAlignStyleYellow() : GetLabelRightAlignStyle(),
                        GUILayout.ExpandWidth(false));
                    GUILayout.EndHorizontal();
                }
                else
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Upgrade Limit for max tng:");
                    GUILayout.Label($"{_newLCData.MaxPossibleMass:N0}", GetLabelRightAlignStyle(), GUILayout.ExpandWidth(false));
                    GUILayout.EndHorizontal();

                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Downgrade Limit for max tng:");
                    GUILayout.Label($"{_newLCData.MinPossibleMass:N0}", GetLabelRightAlignStyle(), GUILayout.ExpandWidth(false));
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Length limit:", GUILayout.ExpandWidth(false));
            _lengthLimit = GUILayout.TextField(_lengthLimit, LCDesign.MaxSizeChars, GetTextFieldRightAlignStyle()).Replace(",", string.Empty).Replace(".", string.Empty).Replace("-", string.Empty);
            GUILayout.Label("m", GetLabelRightAlignStyle(), GUILayout.ExpandWidth(false));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Width limit:", GUILayout.ExpandWidth(false));
            _widthLimit = GUILayout.TextField(_widthLimit, LCDesign.MaxSizeChars, GetTextFieldRightAlignStyle()).Replace(",", string.Empty).Replace(".", string.Empty).Replace("-", string.Empty);
            GUILayout.Label("m", GetLabelRightAlignStyle(), GUILayout.ExpandWidth(false));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Height limit:", GUILayout.ExpandWidth(false));
            _heightLimit = GUILayout.TextField(_heightLimit, LCDesign.MaxSizeChars, GetTextFieldRightAlignStyle()).Replace(",", string.Empty).Replace(".", string.Empty).Replace("-", string.Empty);
            GUILayout.Label("m", GetLabelRightAlignStyle(), GUILayout.ExpandWidth(false));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Show/Hide Resources", GUILayout.ExpandWidth(false)))
            {
                GUIStates.ShowLCResources = !GUIStates.ShowLCResources;
            }
            if (!isModify || activeLC.LCType == LaunchComplexType.Pad)
            {
                GUILayout.Label(" ");
                _newLCData.isHumanRated = GUILayout.Toggle(_newLCData.isHumanRated, "Human-Rated", GUILayout.ExpandWidth(false));
            }
            GUILayout.EndHorizontal();

            if (_lcDesign.TotalCost > 0)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Max Engineers:", GUILayout.ExpandWidth(false));
                GUILayout.Label($"{_lcDesign.MaxEngineers:N0}", GetLabelRightAlignStyle());
                GUILayout.EndHorizontal();

                GUILayout.Label(" ");

                string sBuildTime = RP0DTUtils.PrintDateDelta(_lcDesign.BuildTime, includeTime: false);
                string costString = isModify ? "Modify Cost:" : "Build Cost:";
                GUILayout.BeginHorizontal();
                GUILayout.Label(costString, GUILayout.ExpandWidth(false));
                GUILayout.Label(new GUIContent($"√{_lcDesign.BuildCost:N0}", $"Daily: √{_lcDesign.BuildCostPerDay:N1}"), GetLabelRightAlignStyle());
                GUILayout.EndHorizontal();
                if (!isModify || _newLCData.lcType == LaunchComplexType.Pad)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(_extraPadsContent, GUILayout.ExpandWidth(false));
                    GUILayout.Label($"√{_lcDesign.AdditionalPadBuildCost:N0}", GetLabelRightAlignStyle());
                    GUILayout.EndHorizontal();
                }
                GUILayout.BeginHorizontal();
                GUILayout.Label("Est. construction time:", GUILayout.ExpandWidth(false));
                GUILayout.Label(new GUIContent(sBuildTime, "At 100% work rate"), GetLabelRightAlignStyle());
                GUILayout.EndHorizontal();

                if (_lcDesign.HasUpkeep)
                {
                    double projectedMaintenance = _lcDesign.DailyUpkeep;
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Est. Yearly Upkeep:", GUILayout.ExpandWidth(false));
                    GUILayout.Label(new GUIContent($"√{(projectedMaintenance * 365.25d):N0}", $"Daily: √{projectedMaintenance:N1}"), GetLabelRightAlignStyle());
                    GUILayout.EndHorizontal();
                }
            }

            if (!isHangar)
            {
                LCEfficiencyPreview effic = _lcDesign.GetEfficiencyPreview();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Closest Existing LC:", GUILayout.ExpandWidth(false));
                GUILayout.Label(effic.Closeness > 0 ? effic.Closest.FirstLCName() : "None", GetLabelRightAlignStyle());
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Commonality:");
                GUILayout.Label(effic.Closeness.ToString("P0"), GetLabelRightAlignStyle());
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                if (effic.IsShared)
                {
                    const string sharedEfficTooltip = "Increases in efficiency will be fully shared between these two LCs.";
                    GUILayout.Label(new GUIContent("Uses shared efficiency:", sharedEfficTooltip));
                    GUILayout.Label(new GUIContent(effic.StartingEfficiency.ToString("P1"), sharedEfficTooltip), GetLabelRightAlignStyle());
                }
                else
                {
                    const string startingEffTooltip = "Based on current efficiency of the closest LC, if any, and the current tech level. Will be recalculated when this LC becomes operational.";
                    GUILayout.Label(new GUIContent("Starting Efficiency:", startingEffTooltip));
                    GUILayout.Label(new GUIContent(effic.StartingEfficiency.ToString("P1"), startingEffTooltip), GetLabelRightAlignStyle());
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            _lcDesign.AssignEngineersOnComplete = GUILayout.Toggle(_lcDesign.AssignEngineersOnComplete, new GUIContent((isModify ? "Reassign free engineers on complete" : "Assign free engineers on complete"),
                (isModify ? $"If selected, any unassigned engineers will be reassigned to this facility when reconstruction completes, up to a maximum of {activeLC.Engineers}"
                : "If selected, unassigned engineers will be assigned to this facility when construction completes, up to the facility's maximum capacity")));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(isModify ? "Modify" : "Build") && ValidateLCCreationParameters(isModify ? activeLC : null))
            {
                if (_lcDesign.IsIncompatibleWithEditorVessel())
                {
                    PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new MultiOptionDialog("LCModifyVesselConfirm",
                        "The specified mass, size, and/or supported resources are incompatible with the current vessel in the editor. Are you sure you wish to commence construction?",
                        "Are You Sure?", HighLogic.UISkin,
                    new DialogGUIButton("#autoLOC_190905", () =>
                    {
                        ProcessNewLC(isModify);
                    }),
                    new DialogGUIButton("#autoLOC_191154", () => { })
                    ), false, HighLogic.UISkin).HideGUIsWhilePopup();
                }
                else
                {
                    ProcessNewLC(isModify);
                }
            }
            //if (HighLogic.LoadedSceneIsEditor)
            //{
            //    if (GUILayout.Button(new GUIContent("Vessels", "Show/hide the Plans list. Clicking on a vessel there will merge the current LC stats with those needed to support that vessel, if possible.")))
            //    {
            //        _overrideShowBuildPlans = !_overrideShowBuildPlans;
            //    }
            //}
            if (isModify && !isHangar && GUILayout.Button(_cleanButtonContent))
            {
                SetFieldsFromVessel(SpaceCenterManagement.Instance.EditorVessel, activeLC);
            }
            if (isModify && GUILayout.Button(_existingButtonContent))
            {
                SetFieldsFromLC(activeLC);
            }
            if (GUILayout.Button("Cancel"))
            {
                CloseNewLC();
                _centralWindowPosition.width = 150;
                _centralWindowPosition.x = (Screen.width - 150) / 2;
            }

            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            //CenterWindow(ref _centralWindowPosition);
            if (!Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
                GUI.DragWindow();
        }

        private static void ProcessNewLC(bool isModify)
        {
            LaunchComplex activeLC = SpaceCenterManagement.Instance.ActiveSC.ActiveLC;

            LCDesign.CommitResult result = _lcDesign.Commit(isModify ? activeLC : null, out List<VesselProject> unsupportedVessels);
            if (result == LCDesign.CommitResult.VesselsUnsupported)
            {
                string failedVessels = string.Empty;
                foreach (VesselProject vp in unsupportedVessels)
                    failedVessels += "\n" + vp.shipName;

                PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f),
                                         new Vector2(0.5f, 0.5f),
                                         "LCModifyFail",
                                         "Can't Modify",
                                         "The new limits and supported resources for this complex are incompatible with the following vessels:" + failedVessels + "\nEither scrap the vessels in question or choose settings that still support them too.",
                                         KSP.Localization.Localizer.GetStringByTag("#autoLOC_190905"),
                                         true,
                                         HighLogic.UISkin).HideGUIsWhilePopup();
                return;
            }

            CloseNewLC();
            _centralWindowPosition.width = 300;
            _centralWindowPosition.x = (Screen.width - 300) / 2;

            if (result == LCDesign.CommitResult.RenovationStarted)
            {
                PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f),
                                     new Vector2(0.5f, 0.5f),
                                     "LCModifyStart",
                                     "Renovation Begun",
                                     $"All engineers at {_newLCData.Name} have been unassigned. "
                                     + (_lcDesign.AssignEngineersOnComplete ? "They will be reassigned if available when renovation completes."
                                     : $"Remember to reassign engineers to {_newLCData.Name} when it finishes renovation."),
                                     KSP.Localization.Localizer.GetStringByTag("#autoLOC_190905"),
                                     true,
                                     HighLogic.UISkin).HideGUIsWhilePopup();
            }
        }

        // set when the Launch Complex Management window gave the screen to the New or Modify LC window
        private static bool _reopenLCManagement;

        /// <summary>
        /// Closes the New or Modify Launch Complex window and shows again the window it was opened from.
        /// </summary>
        public static void CloseNewLC()
        {
            _overrideShowBuildPlans = false;
            _centralWindowPosition.height = 1;
            GUIStates.ShowNewLC = false;
            GUIStates.ShowModifyLC = false;
            GUIStates.ShowLCResources = false;
            if (!HighLogic.LoadedSceneIsEditor || _wasShowBuildList)
                GUIStates.ShowBuildList = true;
            if (_reopenLCManagement)
            {
                GUIStates.ShowLCManagement = true;
                _reopenLCManagement = false;
            }
        }

        public static void DrawLCResourcesWindow(int windowID)
        {
            //LCItem activeLC = KerbalConstructionTimeData.Instance.ActiveKSC.ActiveLaunchComplexInstance;
            //bool isModify = GUIStates.ShowModifyLC;

            // Only on Layout, so that the control count stays the same until Repaint.
            if (Event.current.type == EventType.Layout && _lcDesign.RefreshResourceNames())
                SetResources();

            Rect parentPos = _centralWindowPosition;
            _lcResourcesPosition.width = 250;
            _lcResourcesPosition.yMin = parentPos.yMin;
            _lcResourcesPosition.height = parentPos.height;
            _lcResourcesPosition.xMin = parentPos.xMin - _lcResourcesPosition.width;

            float scrollHeight = parentPos.height - 40 - GUI.skin.label.lineHeight * 1;
            _resourceListScroll = GUILayout.BeginScrollView(_resourceListScroll, GUILayout.Width(215), GUILayout.Height(scrollHeight));

            GUILayout.BeginHorizontal();
            GUILayout.Label("Resource");
            GUILayout.Label("Amount", GetLabelRightAlignStyle());
            GUILayout.EndHorizontal();

            IReadOnlyList<string> resourceNames = _lcDesign.ResourceNames;
            for (int i = 0; i < resourceNames.Count; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(resourceNames[i]);
                _allResourceValues[i] = GUILayout.TextField(_allResourceValues[i], LCDesign.MaxResourceChars, GetTextFieldRightAlignStyle(), GUILayout.Width(90)).Replace(",", string.Empty).Replace(".", string.Empty).Replace("-", string.Empty);

                // An empty field or one that isn't a number counts as 0, which removes the resource
                double amount = 0d;
                if (!string.IsNullOrEmpty(_allResourceValues[i]) && double.TryParse(_allResourceValues[i], out double resValue))
                    amount = resValue;
                _lcDesign.SetResourceAmount(resourceNames[i], amount);


                GUILayout.EndHorizontal();
            }

            GUILayout.EndScrollView();

            //GUILayout.BeginHorizontal();
            //if (isModify)
            //{
            //    if (GUILayout.Button(new GUIContent("Combine with LC", "Combines these resources with complex's existing resource support")))
            //    {
            //        for (int i = 0; i < _resourceCount; i++)
            //        {
            //            if (activeLC.ResourcesHandled.TryGetValue(_allResourceKeys[i], out double oldVal))
            //            {
            //                if (string.IsNullOrEmpty(_allResourceValues[i]) || (double.TryParse(_allResourceValues[i], out double newVal) && newVal < oldVal))
            //                {
            //                    _allResourceValues[i] = Math.Ceiling(oldVal).ToString("F0");
            //                }
            //            }
            //        }
            //    }
            //}
            //else
            //{
            //    GUILayout.Label(string.Empty);
            //}
            //GUILayout.EndHorizontal();

            //GUILayout.BeginHorizontal();
            //if (HighLogic.LoadedSceneIsEditor)
            //{
            //    if (GUILayout.Button(new GUIContent("Add Craft Resources", "Combines these resources with the loaded craft's resources")))
            //    {
            //        for (int i = 0; i < _resourceCount; i++)
            //        {
            //            if (KerbalConstructionTimeData.Instance.EditorVessel.resourceAmounts.TryGetValue(_allResourceKeys[i], out double oldVal))
            //            {
            //                if (string.IsNullOrEmpty(_allResourceValues[i]) || (double.TryParse(_allResourceValues[i], out double newVal) && newVal < oldVal))
            //                {
            //                    _allResourceValues[i] = Math.Ceiling(oldVal).ToString("F0");
            //                }
            //            }
            //        }
            //    }
            //}
            //else
            //{
            //    GUILayout.Label(string.Empty);
            //}
            //GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (HighLogic.LoadedSceneIsEditor)
            {
                GUILayout.Label("");
            }
            else if (GUILayout.Button("Clear Resources"))
            {
                for (int i = 0; i < _allResourceValues.Count; i++)
                {
                    _allResourceValues[i] = "0";
                }
            }
            GUILayout.EndHorizontal();
            GUI.DragWindow();
        }

        private static bool ValidateLCCreationParameters(LaunchComplex existingLC)
        {
            switch (_lcDesign.Validate(existingLC))
            {
                case LCDesign.ValidationResult.NoSize:
                    ScreenMessages.PostScreenMessage("Please enter a valid size");
                    return false;
                case LCDesign.ValidationResult.InvalidTonnage:
                    ScreenMessages.PostScreenMessage("Please enter a valid tonnage limit");
                    return false;
                case LCDesign.ValidationResult.AboveUpgradeLimit:
                    ScreenMessages.PostScreenMessage($"Cannot upgrade tonnage above the limit of {_newLCData.MaxPossibleMass}t");
                    return false;
                case LCDesign.ValidationResult.BelowDowngradeLimit:
                    ScreenMessages.PostScreenMessage($"Cannot downgrade tonnage below the limit of {_newLCData.MinPossibleMass}t");
                    return false;
                case LCDesign.ValidationResult.LCBusy:
                    ScreenMessages.PostScreenMessage("Please wait for any rollout, rollback, or recovery to complete");
                    return false;
                case LCDesign.ValidationResult.NoName:
                    ScreenMessages.PostScreenMessage("Enter a name for the new launch complex");
                    return false;
                case LCDesign.ValidationResult.NameTaken:
                    ScreenMessages.PostScreenMessage("Another launch complex with the same name already exists");
                    return false;
                default:
                    return true;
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
