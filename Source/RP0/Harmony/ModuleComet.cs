using HarmonyLib;
using RP0.Programs;

namespace RP0.Harmony
{
    [HarmonyPatch(typeof(ModuleComet))]
    internal class PatchModuleComet
    {
        private const float Density = 0.533f; // t/m^3, 67P from Rosetta (Pätzold et al. 2016)

        [HarmonyPrefix]
        [HarmonyPatch("OnStart")]
        internal static void Prefix_OnStart(ModuleComet __instance)
        {
            if (ProgramSpaceObject.Find(__instance.seed) != null)
                __instance.density = Density;
        }
    }

    [HarmonyPatch(typeof(CometVessel))]
    internal class PatchCometVessel
    {
        // Stock ranges are from the center, which is too short for the real size of a nucleus
        [HarmonyPostfix]
        [HarmonyPatch("SetSituationRanges")]
        internal static void Postfix_SetSituationRanges(CometVessel __instance, VesselRanges.Situation sit)
        {
            ProgramSpaceObject spaceObject = ProgramSpaceObject.Find(__instance.seed);
            if (spaceObject == null)
                return;

            // Nuclei are uneven, so the surface can be well above the mean radius
            float extra = (float)spaceObject.Radius * 1.5f;
            sit.load += extra;
            sit.unload += extra;
            sit.pack += extra;
            sit.unpack += extra;
        }
    }
}
