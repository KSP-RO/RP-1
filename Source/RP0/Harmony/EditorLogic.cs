using HarmonyLib;
using System;

namespace RP0.Harmony
{
    [HarmonyPatch(typeof(EditorLogic))]
    internal class PatchEditorLogic
    {
        [HarmonyPrefix]
        [HarmonyPatch("goForLaunch")]
        internal static void Prefix_goForLaunch()
        {
            if (SCMSaveSettings.Instance?.Enabled != true) return;

            SpaceCenterManagement.Instance.LaunchedVessel = new VesselProject(EditorLogic.fetch.ship, EditorLogic.fetch.launchSiteName, EditorLogic.FlagURL, false);
            SpaceCenterManagement.Instance.LaunchedVessel.LCID = SpaceCenterManagement.Instance.ActiveSC.ActiveLC.ID;
        }

        // KSP launches through either of these, depending on whether a launch site was picked
        [HarmonyPrefix]
        [HarmonyPatch("launchVessel", new Type[] { })]
        internal static bool Prefix_launchVessel() => CanLaunch();

        [HarmonyPrefix]
        [HarmonyPatch("launchVessel", new Type[] { typeof(string) })]
        internal static bool Prefix_launchVesselFromSite() => CanLaunch();

        private static bool CanLaunch()
        {
            // Career games do this when the vessel gets added to the build list
            return !ScienceMode.IsActive || new VesselBuildValidator().CheckResearch(EditorLogic.fetch.ship);
        }
    }
}
