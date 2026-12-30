using HarmonyLib;
using KSP.UI.Screens;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace RP0.Harmony
{
    /// <summary>
    /// The launch pad and runway launch saved craft without loading the parts first, so there is no way to check their configs.
    /// Space Center Management replaces this dialog, but it isn't available in Science games.
    /// </summary>
    [HarmonyPatch]
    internal class PatchVesselSpawnDialog
    {
        internal static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(VesselSpawnDialog), "ButtonLaunch");
            yield return AccessTools.Method(typeof(VesselSpawnDialog), "ConfirmLaunch");
            yield return AccessTools.Method(typeof(VesselSpawnDialog), "LaunchSelectedVessel");
        }

        [HarmonyPrefix]
        internal static bool Prefix()
        {
            if (!ScienceMode.IsActive)
                return true;

            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f),
                                         new Vector2(0.5f, 0.5f),
                                         "launchFromEditorPopup",
                                         "Launch from the VAB or SPH",
                                         "This craft may use configs that haven't been researched yet, which can only be checked in the editor. Open it there to launch it.",
                                         "Understood",
                                         false,
                                         HighLogic.UISkin);
            return false;
        }
    }
}
