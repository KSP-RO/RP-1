using UnityEngine;

namespace RP0
{
    public static partial class KCT_GUI
    {
        private static Rect _buildPlansWindowPosition = new Rect(Screen.width - 300, 40, 300, 1);
        private static Vector2 _buildPlansScrollPos;

        private static int _planToDelete;

        private static void DrawBuildPlansWindow(int id)
        {
            int butW = 20;
            bool lcMode = GUIStates.ShowNewLC || GUIStates.ShowModifyLC;
            GUILayout.BeginVertical();
            if (lcMode)
            {
                GUILayout.Space(10);
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                GUILayout.Label("Add LC Support For:");
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            else
            {
                if (HighLogic.LoadedSceneIsEditor)
                {
                    VesselPlans.AddCheck addCheck = VesselPlans.CanAddEditorVessel();
                    if (addCheck == VesselPlans.AddCheck.NoVessel)
                    {
                        GUILayout.Button("No vessel available", GUILayout.Height(2 * 22));
                    }
                    else if (addCheck != VesselPlans.AddCheck.Ok)
                    {
                        if (GUILayout.Button("Cannot Add a Plan Without a Valid Name", GUILayout.Height(2 * 22)))
                        {
                            if (addCheck == VesselPlans.AddCheck.UntitledName)
                            {
                                var message = new ScreenMessage("Vessel must have a name other than 'Untitled Space Craft'.", 4f, ScreenMessageStyle.UPPER_CENTER);
                                ScreenMessages.PostScreenMessage(message);
                            }
                            else
                            {
                                var message = new ScreenMessage("Vessel must have a name", 4f, ScreenMessageStyle.UPPER_CENTER);
                                ScreenMessages.PostScreenMessage(message);
                            }
                        }
                    }
                    else
                    {
                        GUILayout.BeginHorizontal();
                        if (GUILayout.Button("Add To Plans", GUILayout.Height(2 * 22)))
                        {
                            VesselPlans.AddEditorVessel();
                        }
                        GUILayout.EndHorizontal();
                    }
                }
                GUILayout.Space(10);
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                GUILayout.Label("Available Vessels");
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();

            GUILayout.EndHorizontal();
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Name:");
                GUILayout.EndHorizontal();
                _buildPlansScrollPos = GUILayout.BeginScrollView(_buildPlansScrollPos, GUILayout.Height(250));

                if (SpaceCenterManagement.Instance.BuildPlans.Count == 0)
                {
                    GUILayout.Label("No vessels in plans.");
                }
                for (int i = 0; i < SpaceCenterManagement.Instance.BuildPlans.Count; i++)
                {
                    VesselProject b = SpaceCenterManagement.Instance.BuildPlans.Values[i];
                    if (!b.AllPartsValid)
                        continue;
                    GUILayout.BeginHorizontal();
                    {
                        if (lcMode)
                        {
                            GUILayout.Label("", GUILayout.Width(butW));
                        }
                        else if (GUILayout.Button("X", _redButton, GUILayout.Width(butW)))
                        {
                            _planToDelete = i;
                            _selectedVesselId = b.shipID;
                            DialogGUIBase[] options = new DialogGUIBase[2];
                            options[0] = new DialogGUIButton("Yes", () => VesselPlans.RemoveAt(_planToDelete));
                            options[1] = new DialogGUIButton("No", () => { });
                            MultiOptionDialog diag = new MultiOptionDialog("scrapVesselPopup", "Are you sure you want to remove this vessel from the plans?", "Delete plan", null, options: options);
                            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), diag, false, HighLogic.UISkin).HideGUIsWhilePopup();
                        }

                        if (GUILayout.Button(new GUIContent(b.shipName, $"Cost: √{VesselPlans.GetCost(b):N0}")))
                        {
                            if (lcMode)
                            {
                                SetFieldsFromVesselKeepOld(b, null);
                            }
                            else
                            {
                                ShowIntegratePlanResult(VesselPlans.Integrate(b));
                            }
                        }
                    }

                    GUILayout.EndHorizontal();
                }
                GUILayout.EndScrollView();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Close"))
                {
                    GUIStates.ShowBuildPlansWindow = false;
                }
            }

            GUILayout.EndVertical();
            GUI.DragWindow();
        }

        public static void AddVesselToPlansList(VesselProject vp) => VesselPlans.Add(vp);

        private static void ShowIntegratePlanResult(VesselPlans.IntegrateResult result)
        {
            string msg;
            switch (result)
            {
                case VesselPlans.IntegrateResult.HangarNotOperational:
                    msg = "The Hangar is not operational. Wait for it to finish renovating before integrating this vessel.";
                    break;
                case VesselPlans.IntegrateResult.NoCompatibleLC:
                    msg = "No operational launch complex can accommodate this vessel. Modify or build a compatible launch complex.";
                    break;
                case VesselPlans.IntegrateResult.NoOperationalLC:
                    msg = "No operational launch complex exists. Build a launch complex (or wait for one to finish construction) before integrating this vessel.";
                    break;
                default:
                    return;
            }

            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), "buildPlansNoLCPopup",
                "No Suitable Launch Complex!", msg,
                "Acknowledged", false, HighLogic.UISkin).HideGUIsWhilePopup();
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
