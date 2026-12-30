using HarmonyLib;

namespace RP0.Harmony
{
    [HarmonyPatch(typeof(RDTech))]
    internal class PatchRDTech
    {
        [HarmonyPrefix]
        [HarmonyPatch("UnlockTech")]
        internal static bool Prefix_UnlockTech(RDTech __instance, bool updateGameState)
        {
            if (!SCMSaveSettings.Instance.Enabled 
                || !SCMSaveSettings.Instance.TechUnlockTimes 
                || !SCMSaveSettings.Instance.BuildTimes)
                return true;

            if (SpaceCenterManagement.Instance.TechListHas(__instance.techID))
                return false;

            var tech = new ResearchProject(__instance);

            SpaceCenterManagement.Instance.TechList.Add(tech);
            tech.UpdateBuildRate(SpaceCenterManagement.Instance.TechList.Count - 1);

            SCMEvents.OnTechQueued.Fire(__instance);

            KCTUtilities.AddNodePartsToExperimental(__instance.techID);

            return false;
        }

        [HarmonyPostfix]
        [HarmonyPatch("UnlockTech")]
        internal static void Postfix_UnlockTech(RDTech __instance)
        {
            if (!ScienceMode.IsActive)
                return;

            ScienceMode.UnlockResearched();

            // The R&D building shows the parts from this list
            foreach (AvailablePart ap in __instance.partsAssigned)
            {
                if (!__instance.partsPurchased.Contains(ap))
                    __instance.partsPurchased.Add(ap);
            }
        }
    }
}
