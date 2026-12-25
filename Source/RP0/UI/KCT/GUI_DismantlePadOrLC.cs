using UnityEngine;

namespace RP0
{
    public static partial class KCT_GUI
    {
        public static void DrawDismantlePadOrLCWindow(int windowID)
        {
            LaunchComplex activeLC = SpaceCenterManagement.Instance.ActiveSC.ActiveLC;
            bool isLC = GUIStates.ShowDismantleLC;
            GUILayout.BeginVertical();
            GUILayout.Label("Are you sure you want to dismantle the currently selected " + 
                (isLC ? $"launch complex, {activeLC.Name}" : $"launch pad, {activeLC.ActiveLPInstance.name}") + "? This cannot be undone!");
            GUILayout.BeginHorizontal();

            if (GUILayout.Button("Yes"))
            {
                TryDismantlePadOrLC(isLC);
                GUIStates.ShowDismantlePad = false;
                GUIStates.ShowDismantleLC = false;
                GUIStates.ShowBuildList = true;
            }

            if (GUILayout.Button("No"))
            {
                _centralWindowPosition.width = 150;
                _centralWindowPosition.x = (Screen.width - 150) / 2;
                GUIStates.ShowDismantlePad = false;
                GUIStates.ShowDismantleLC = false;
                GUIStates.ShowBuildList = true;
            }

            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            CenterWindow(ref _centralWindowPosition);
        }

        private static void TryDismantlePadOrLC(bool isLC)
        {
            LaunchComplex activeLC = SpaceCenterManagement.Instance.ActiveSC.ActiveLC;
            if (isLC)
            {
                string msg = null;
                switch (LCActions.DismantleLC(activeLC, out LCLaunchPad failedPad, out string err))
                {
                    case LCActions.DismantleResult.IsHangar:
                        msg = "Dismantle failed: can't dismantle the Hangar";
                        break;
                    case LCActions.DismantleResult.InUse:
                        msg = "Dismantle failed: Launch Complex in use";
                        break;
                    case LCActions.DismantleResult.VesselWaitingOnPad:
                        msg = "Dismantle failed: a vessel is currently waiting on the launch pad.";
                        break;
                    case LCActions.DismantleResult.LCUnderConstruction:
                        msg = "Dismantle failed: Launch Complex is currently under construction. Cancel construction first.";
                        break;
                    case LCActions.DismantleResult.PadUnderConstruction:
                        msg = "Dismantle failed: a pad is currently under construction. Cancel construction first.";
                        break;
                    case LCActions.DismantleResult.PadNotDismantled:
                        msg = $"Dismantle failed dismantling pad {failedPad.name}: {err}";
                        break;
                }
                if (msg != null)
                    ScreenMessages.PostScreenMessage(msg, 5f, ScreenMessageStyle.UPPER_CENTER);
            }
            else
            {
                if (LCActions.DismantlePad(activeLC, out string err) == LCActions.DismantleResult.PadNotDismantled)
                    ScreenMessages.PostScreenMessage("Dismantle failed: " + err, 5f, ScreenMessageStyle.UPPER_CENTER);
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
