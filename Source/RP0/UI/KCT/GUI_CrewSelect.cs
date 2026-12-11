using System.Collections.Generic;
using UnityEngine;

namespace RP0
{
    public static partial class KCT_GUI
    {
        public static bool AssignRandomCrew;

        private static Rect _crewListWindowPosition = new Rect((Screen.width - 400) / 2, (Screen.height / 4), 400, 1);
        private static readonly LaunchCrewSelection _crewSelection = new LaunchCrewSelection();
        private static int _partIndexToCrew;
        private static int _indexToCrew;
        private static List<ProtoCrewMember> _rosterForCrewSelect;

        private static readonly string[] _sortNames = { "Name", "Type", "Level" };
        private static readonly CrewSortOrder _crewSortOrder = new CrewSortOrder();

        // Find out if the Community Trait Icons are installed
        private static readonly bool _useCTI = CTIWrapper.initCTIWrapper() && CTIWrapper.CTI.Loaded;

        public static void DrawShipRoster(int windowID)
        {
            // This window can stay alive during scene transition
            if (SpaceCenterManagement.Instance == null)
                return;

            GUILayout.BeginVertical(GUILayout.ExpandHeight(true), GUILayout.MaxHeight(Screen.height / 2));
            GUILayout.BeginHorizontal();
            AssignRandomCrew = GUILayout.Toggle(AssignRandomCrew, " Randomize Filling");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();

            if (GUILayout.Button("Fill All"))
            {
                _crewSelection.FillAllPods(AssignRandomCrew);
            }

            if (GUILayout.Button("Clear All"))
            {
                _crewSelection.RemoveAllCrewFromPods();
            }
            GUILayout.EndHorizontal();
            int numberItems = 0;
            IReadOnlyList<Part> parts = _crewSelection.Parts;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                Part p = parts[i];
                if (p.CrewCapacity > 0)
                {
                    numberItems += 1 + p.CrewCapacity;
                }
            }

            _crewSelection.Update();

            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(numberItems * 25 + 10), GUILayout.MaxHeight(Screen.height / 2));

            foreach (CrewedPartRow row in _crewSelection.Rows)
            {
                Part p = row.Part;
                List<CrewMemberAssignment> launchedCrew = row.Seats;

                GUILayout.BeginHorizontal();
                GUILayout.Label(p.partInfo.title.Length <= 25 ? p.partInfo.title : p.partInfo.title.Substring(0, 25));
                if (GUILayout.Button("Fill", GUILayout.Width(75)))
                {
                    _crewSelection.FillPart(row, AssignRandomCrew);
                }

                if (GUILayout.Button("Clear", GUILayout.Width(75)))
                {
                    _crewSelection.ClearPart(row);
                }
                GUILayout.EndHorizontal();

                for (int i = 0; i < p.CrewCapacity; i++)
                {
                    GUILayout.BeginHorizontal();
                    if (i < launchedCrew.Count && launchedCrew[i].PCM != null)
                    {
                        ProtoCrewMember kerbal = launchedCrew[i].PCM;
                        GUILayout.Label($"{kerbal.name}, {kerbal.experienceTrait.Title} {kerbal.experienceLevel}");    //Display the kerbal currently in the seat, followed by occupation and level

                        if (_crewSelection.ChutePartAvailable)
                        {
                            launchedCrew[i].HasChute = GUILayout.Toggle(launchedCrew[i].HasChute, new GUIContent("Chute", "Include Parachute"), GUILayout.ExpandWidth(false), GUILayout.Height(20));
                        }

                        if (_crewSelection.JetpackPartAvailable)
                        {
                            launchedCrew[i].HasJetpack = GUILayout.Toggle(launchedCrew[i].HasJetpack, new GUIContent("EVA", "Include EVA pack"), GUILayout.ExpandWidth(false), GUILayout.Height(20));
                        }

                        if (GUILayout.Button("Remove", GUILayout.Width(120)))
                        {
                            _crewSelection.RemoveFromSeat(row, i);
                        }
                    }
                    else
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label("Empty");
                        if (row.PossibleCrew.Count > 0 && GUILayout.Button("Add", GUILayout.Width(120)))
                        {
                            GUIStates.ShowShipRoster = false;
                            GUIStates.ShowCrewSelect = true;
                            _rosterForCrewSelect = _crewSelection.GetCrewForSeat(row);
                            _partIndexToCrew = row.PartIndex;
                            _indexToCrew = i;
                            _crewListWindowPosition.height = 1;
                        }
                        GUILayout.EndHorizontal();
                    }
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndScrollView();

            if (!_crewSelection.HasAssignableCrew)
            {
                if (_orangeText == null)
                {
                    _orangeText = new GUIStyle(GUI.skin.label);
                    _orangeText.normal.textColor = XKCDColors.Orange;
                }
                GUILayout.Label("No trained crew found for this vessel. Check proficiency and mission training status of your astronauts.", _orangeText);
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Launch"))
            {
                CheckTanksAndLaunch(false);
            }
            if (SpaceCenterManagement.Instance.LaunchedVessel.IsValid && !SpaceCenterManagement.Instance.LaunchedVessel.AreTanksFull())
            {
                if (GUILayout.Button("Fill Tanks & Launch"))
                {
                    CheckTanksAndLaunch(true);
                }
            }

            if (GUILayout.Button("Cancel"))
            {
                CancelCrewSelect();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            CenterWindow(ref _crewListWindowPosition);
        }

        /// <summary>
        /// The crew selection of the vessel being launched, shared by the legacy and the new crew windows.
        /// </summary>
        public static LaunchCrewSelection CrewSelection => _crewSelection;

        /// <summary>
        /// The sort order of the crew picker, shared by the legacy and the new crew windows.
        /// </summary>
        public static CrewSortOrder CrewSortOrder => _crewSortOrder;

        /// <summary>
        /// Drops the vessel being launched and its crew, closes the crew windows and goes back to Space Center Management.
        /// </summary>
        public static void CancelCrewSelect()
        {
            GUIStates.ShowShipRoster = false;
            GUIStates.ShowCrewSelect = false;
            GUIStates.ShowBuildList = true;
            _crewSelection.Cancel();
            _crewListWindowPosition.height = 1;

            KCTSettings.Instance.RandomizeCrew = AssignRandomCrew;
        }

        /// <summary>
        /// Launches the vessel with the chosen crew and closes the crew windows. Refused while a seated crew member is in
        /// training: <paramref name="crewInTraining"/> is that crew member.
        /// </summary>
        public static LaunchCrewSelection.LaunchResult LaunchWithCrew(bool fillTanks, out ProtoCrewMember crewInTraining)
        {
            LaunchCrewSelection.LaunchResult result = _crewSelection.Launch(fillTanks, out crewInTraining);
            if (result != LaunchCrewSelection.LaunchResult.Launched)
                return result;

            KCTSettings.Instance.RandomizeCrew = AssignRandomCrew;

            GUIStates.ShowShipRoster = false;
            GUIStates.ShowCrewSelect = false;
            _crewListWindowPosition.height = 1;
            return result;
        }

        public static void DrawCrewSelect(int windowID)
        {
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.MaxHeight(Screen.height / 2));
            GUILayout.BeginHorizontal(GUILayout.ExpandWidth(true));

            GUILayout.Label("Sort:");

            if (GUILayout.Button("▲", GUILayout.Width(20)))
            {
                _crewSortOrder.PreviousFirst();
                _crewSortOrder.Sort(_rosterForCrewSelect);
            }
            GUILayout.Label(_sortNames[(int)_crewSortOrder.First]);
            if (GUILayout.Button("▼", GUILayout.Width(20)))
            {
                _crewSortOrder.NextFirst();
                _crewSortOrder.Sort(_rosterForCrewSelect);
            }
            GUILayout.Space(10);
            if (GUILayout.Button("▲", GUILayout.Width(20)))
            {
                _crewSortOrder.PreviousSecond();
                _crewSortOrder.Sort(_rosterForCrewSelect);
            }
            GUILayout.Label(_sortNames[(int)_crewSortOrder.Second]);
            if (GUILayout.Button("▼", GUILayout.Width(20)))
            {
                _crewSortOrder.NextSecond();
                _crewSortOrder.Sort(_rosterForCrewSelect);
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(_rosterForCrewSelect.Count * 28 * 2 + 35), GUILayout.MaxHeight(Screen.height / 2));

            float cWidth = 80;

            GUILayout.BeginHorizontal();
            GUILayout.Label("Name:");
            GUILayout.Label("Courage:", GUILayout.Width(cWidth));
            GUILayout.Label("Stupidity:", GUILayout.Width(cWidth));
            //GUILayout.Space(cWidth/2);
            GUILayout.EndHorizontal();


            var oldBtnAlignment = GUI.skin.button.alignment;
            foreach (ProtoCrewMember crew in _rosterForCrewSelect)
            {
                GUILayout.BeginHorizontal();
                //GUILayout.Label(crew.name);

                // Use Community Trait Icons if available
                string traitInfo = $"{crew.experienceTrait.Title} ({crew.experienceLevel}) {new string('★', crew.experienceLevel)}";
                string name = crew.name;

                float traitWidth = GetStringSize(traitInfo);
                while (GetStringSize(name) < traitWidth)
                    name += " ";

                string btnTxt = name + "\n" + traitInfo;


                bool clickedNautButton;
                GUIContent gc;
                if (_useCTI)
                {
                    var t = CTIWrapper.CTI.getTrait(crew.experienceTrait﻿.Config.Name﻿);
                    if (t != null)
                        gc = new GUIContent(btnTxt, t.Icon);
                    else
                        gc = new GUIContent(btnTxt);

                    GUI.skin.button.alignment = TextAnchor.MiddleLeft;
                    clickedNautButton = GUILayout.Button(gc, GUILayout.Height(56));
                    GUI.skin.button.alignment = oldBtnAlignment;
                }
                else
                {
                    gc = new GUIContent(btnTxt);
                    clickedNautButton = GUILayout.Button(gc, GUILayout.Height(56));
                }


                if (clickedNautButton)
                {
                    _crewSelection.AssignToSeat(_partIndexToCrew, _indexToCrew, crew);
                    _rosterForCrewSelect.Remove(crew);
                    GUIStates.ShowCrewSelect = false;
                    GUIStates.ShowShipRoster = true;
                    _crewListWindowPosition.height = 1;
                    break;
                }
                GUILayout.HorizontalSlider(crew.courage, 0, 1, HighLogic.Skin.horizontalSlider, HighLogic.Skin.horizontalSliderThumb, GUILayout.Width(cWidth));
                GUILayout.HorizontalSlider(crew.stupidity, 0, 1, HighLogic.Skin.horizontalSlider, HighLogic.Skin.horizontalSliderThumb, GUILayout.Width(cWidth));

                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            if (GUILayout.Button("Cancel"))
            {
                GUIStates.ShowCrewSelect = false;
                GUIStates.ShowShipRoster = true;
                _crewListWindowPosition.height = 1;
            }
            GUILayout.EndVertical();
            CenterWindow(ref _crewListWindowPosition);
        }

        public static Texture2D GetKerbalIcon(ProtoCrewMember pcm)
        {
            string type = "suit";
            switch (pcm.type)
            {
                case (ProtoCrewMember.KerbalType.Applicant):
                    type = "recruit";
                    break;
                case (ProtoCrewMember.KerbalType.Tourist):
                    type = "tourist";
                    break;
                default:
                    if (pcm.rosterStatus == ProtoCrewMember.RosterStatus.Assigned && pcm.KerbalRef.InVessel.vesselType == VesselType.EVA)
                        type = "eva";
                    else if (pcm.veteran)
                        type += "_orange";
                    break;
            }
            string textureName = "kerbalicon_" + type + (pcm.gender == ProtoCrewMember.Gender.Female ? "_female" : string.Empty);

            string suffix = pcm.GetKerbalIconSuitSuffix();
            if (string.IsNullOrEmpty(suffix))
                return AssetBase.GetTexture(textureName);
            else
                return Expansions.Missions.MissionsUtils.METexture("Kerbals/Textures/kerbalIcons/" + textureName + suffix + ".tif");
        }

        private static float GetStringSize(string s)
        {
            GUIContent content = new GUIContent(s);

            GUIStyle style = GUI.skin.box;
            style.alignment = TextAnchor.MiddleLeft;

            // Compute how large the button needs to be.
            Vector2 size = style.CalcSize(content);

            return size.x;
        }

        /// <summary>
        /// Assigns the initial crew to the roster, based on desired roster in the editor
        /// </summary>
        public static void AssignInitialCrew()
        {
            bool anyFound = _crewSelection.AssignInitialCrew(AssignRandomCrew);
            // Only bother to test for no trained crew if we weren't able to assign any--if we were,
            // then obviously we had crew trained.
            if (!anyFound)
            {
                SpaceCenterManagement.Instance.StartCoroutine(CallbackUtil.DelayedCallback(0.001f, ShowUntrainedTip));
            }
        }

        private static void ShowUntrainedTip()
        {
            GameplayTips.Instance.ShowUntrainedTip(new List<Part>(_crewSelection.Parts));
        }

        private static void CheckTanksAndLaunch(bool fillTanks)
        {
            if (LaunchWithCrew(fillTanks, out ProtoCrewMember crewInTraining) == LaunchCrewSelection.LaunchResult.CrewInTraining)
            {
                PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), "crewInTrainingPopup", "Cannot Launch!",
                    $"{crewInTraining.name} is currently in training and cannot be launched. Please remove them from the crew manifest.",
                    "OK", false, HighLogic.UISkin);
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
