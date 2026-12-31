using HarmonyLib;
using RP0.Programs;
using UnityEngine;

namespace RP0.Harmony
{
    [HarmonyPatch(typeof(ModuleAsteroid))]
    internal class PatchModuleAsteroid
    {
        // The radius multipliers aren't persistent, so give program asteroids their real size every time they load
        [HarmonyPrefix]
        [HarmonyPatch("OnStart")]
        internal static void Prefix_OnStart(ModuleAsteroid __instance)
        {
            ProgramAsteroid asteroid = ProgramAsteroid.Find(__instance.seed);
            if (asteroid == null || asteroid.diameter <= 0f)
                return;

            if (string.IsNullOrEmpty(__instance.prefabBaseURL))
                __instance.prefabBaseURL = "Procedural/PA_" + asteroid.sizeClass;

            var prefab = Resources.Load<ProceduralAsteroid>(__instance.prefabBaseURL);
            if (prefab == null || prefab.radius <= 0f)
                return;

            __instance.minRadiusMultiplier = __instance.maxRadiusMultiplier = asteroid.diameter * 0.5f / prefab.radius;
        }
    }
}
