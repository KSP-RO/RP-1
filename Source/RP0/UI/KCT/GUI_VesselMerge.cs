using System.Linq;
using UnityEngine;

namespace RP0
{
    public static partial class KCT_GUI
    {
        private static Vector2 _activeLCMergeScroll;
        private static bool _showMergeSelectionList = false;

        private static void RenderMergeSection(VesselProject ship)
        {
            if (!_showMergeSelectionList && SpaceCenterManagement.Instance.MergingAvailable && GUILayout.Button("Merge Built Vessel"))
            {
                _showMergeSelectionList = true;
            }

            if (_showMergeSelectionList && SpaceCenterManagement.Instance.MergingAvailable)
            {
                if (GUILayout.Button("Hide Merge Selection"))
                {
                    _showMergeSelectionList = false;
                }

                GUILayout.BeginVertical();
                GUILayout.Label("Choose a vessel");

                _activeLCMergeScroll = GUILayout.BeginScrollView(_activeLCMergeScroll, GUILayout.Height(5 * 26 + 5), GUILayout.MaxHeight(1 * Screen.height / 4));

                LaunchComplex lc = SpaceCenterManagement.EditorShipEditingMode ? SpaceCenterManagement.Instance.EditedVessel.LC : SpaceCenterManagement.Instance.ActiveSC.ActiveLC;
                bool flagRecompute = false;
                foreach (VesselProject vessel in lc.Warehouse)
                {
                    if (vessel.shipID != ship.shipID && vessel.IsFinished && !lc.Recon_Rollout.Any(rr => rr.AssociatedIdAsGuid == vessel.shipID && rr.RRType != ReconRolloutProject.RolloutReconType.Reconditioning))
                    {
                        int index = SpaceCenterManagement.Instance.MergedVessels.FindIndex(x => x.shipID == vessel.shipID);
                        if (index == -1 && GUILayout.Button(vessel.shipName))
                        {
                            vessel.RecalculateFromNode();
                            ShipConstruct mergedShip = vessel.CreateShipConstructAndRelease();
                            if (mergedShip == null || mergedShip.parts.Count == 0)
                            {
                                RP0Debug.LogError($"Could not load {vessel.shipName} for merging");
                                ScreenMessages.PostScreenMessage($"{vessel.shipName} could not be loaded, so it was not merged.", 4f, ScreenMessageStyle.UPPER_CENTER);
                            }
                            else
                            {
                                EditorLogic.fetch.SpawnConstruct(mergedShip);

                                SpaceCenterManagement.Instance.MergedVessels.Add(vessel);
                                SpaceCenterManagement.Instance.MergedRootParts[vessel.shipID] = mergedShip.parts[0].persistentId;
                                flagRecompute = true;
                            }
                        }
                        else if (index != -1)
                        {
                            // Unmerging must take the spawned parts with it. Once attached, the player
                            // deletes them like any other part and the merge is dropped on recalculation.
                            Part held = EditorLogic.SelectedPart;
                            bool isHeld = held != null && SpaceCenterManagement.Instance.MergedRootParts.TryGetValue(vessel.shipID, out uint rootId) && held.persistentId == rootId;
                            if (isHeld && GUILayout.Button($"Merging: {vessel.shipName} (click to cancel)", _greenButton))
                            {
                                EditorLogic.fetch.DestroySelectedPart();
                                SpaceCenterManagement.Instance.MergedVessels.RemoveAt(index);
                                SpaceCenterManagement.Instance.MergedRootParts.Remove(vessel.shipID);
                                flagRecompute = true;
                            }
                            else if (!isHeld)
                            {
                                GUILayout.Label(new GUIContent($"Merged: {vessel.shipName}", "Delete its parts to unmerge"));
                            }
                        }
                    }
                }
                SpaceCenterManagement.Instance.IsEditorRecalcuationRequired |= flagRecompute;
                GUILayout.EndScrollView();
                GUILayout.EndVertical();
            }
        }
    }
}
