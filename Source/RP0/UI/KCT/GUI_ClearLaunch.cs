using UnityEngine;

namespace RP0
{
    public static partial class KCT_GUI
    {
        // Launch site that was found occupied when the clear launch window was opened.
        private static string _launchSiteToClear;

        public static void ShowClearLaunchWindow(string occupiedSite)
        {
            _launchSiteToClear = occupiedSite;
            GUIStates.ShowBuildList = false;
            GUIStates.ShowClearLaunch = true;
        }

        public static void DrawClearLaunch(int windowID)
        {
            GUILayout.BeginVertical();
            if (GUILayout.Button("Recover Flight and Proceed"))
            {
                ProceedClearLaunch();
            }

            if (GUILayout.Button("Cancel"))
            {
                CancelClearLaunch();
            }
            GUILayout.EndVertical();
            CenterWindow(ref _centralWindowPosition);
        }

        /// <summary>
        /// The launch site the clear launch window asks about.
        /// </summary>
        public static string LaunchSiteToClear => _launchSiteToClear;

        /// <summary>
        /// Recovers the vessels at the launch site, then goes on with the launch: the airlaunch window, the crew windows
        /// or the launch itself.
        /// </summary>
        public static void ProceedClearLaunch()
        {
            GUIStates.ShowClearLaunch = false;

            PendingLaunch.ClearLaunchSite(_launchSiteToClear);

            if (GUIStates.ShowAirlaunch)
            {
                // Will be shown automatically as soon as GUIStates.showClearLaunch is set to false
            }
            else
            {
                if (!SpaceCenterManagement.Instance.LaunchedVessel.IsCrewable())
                {
                    SpaceCenterManagement.Instance.LaunchedVessel.Launch();
                }
                else
                {
                    AssignInitialCrew();
                    GUIStates.ShowShipRoster = true;
                }
            }
            _centralWindowPosition.height = 1;
        }

        /// <summary>
        /// Drops the launch and goes back to Space Center Management.
        /// </summary>
        public static void CancelClearLaunch()
        {
            PendingLaunch.Cancel();
            GUIStates.ShowClearLaunch = false;
            GUIStates.ShowAirlaunch = false;
            GUIStates.ShowBuildList = true;
            _centralWindowPosition.height = 1;
        }
    }
}
