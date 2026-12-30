using HarmonyLib;
using System.Reflection;

namespace RP0.Harmony
{
    [HarmonyPatch(typeof(RealAntennas.ModuleRealAntenna))]
    internal class RAPartModulePatcher
    {
        [HarmonyPrepare]
        internal static bool Prepare()
        {
            var m = AccessTools.Method(typeof(RealAntennas.ModuleRealAntenna), "CanAffordEntryCost", new System.Type[] { typeof(float) });
            return m != null;
        }

        [HarmonyPrefix]
        [HarmonyPatch("CanAffordEntryCost")]
        internal static bool Prefix_CanAffordEntryCost(float cost, ref bool __result)
        {
            var cmq = CurrencyModifierQueryRP0.RunQuery(TransactionReasonsRP0.PartOrUpgradeUnlock, -cost, 0d, 0d);
            double postCMQcost = -cmq.GetTotal(CurrencyRP0.Funds, false);
            double credit = UnlockCreditHandler.Instance.TotalCredit;
            cmq.AddPostDelta(CurrencyRP0.Funds, credit, true);
            __result = cmq.CanAfford();

            return false;
        }
    }

    /// <summary>
    /// RealAntennas only limits tech levels in career games and gives everyone else the highest one.
    /// This makes Science games work like career: new antennas start at the best researched level,
    /// and higher ones can still be selected but are marked and keep the vessel from launching.
    /// </summary>
    [HarmonyPatch(typeof(RealAntennas.ModuleRealAntenna))]
    internal class RATechLevelPatcher
    {
        private static readonly MethodInfo _getBestPurchasableTL = AccessTools.Method(typeof(RealAntennas.ModuleRealAntenna), "GetBestPurchasableTL");
        private static readonly MethodInfo _applyTLColoring = AccessTools.Method(typeof(RealAntennas.ModuleRealAntenna), "ApplyTLColoring");

        // RealAntennas versions before 2.11 don't have what's needed
        [HarmonyPrepare]
        internal static bool Prepare() => _getBestPurchasableTL != null && _applyTLColoring != null;

        [HarmonyPrefix]
        [HarmonyPatch("OnStart")]
        internal static void Prefix_OnStart(ref float ___TechLevel)
        {
            if (ScienceMode.IsActive && ___TechLevel < 0)
                ___TechLevel = GetBestResearchedTL();
        }

        [HarmonyPostfix]
        [HarmonyPatch("OnStart")]
        internal static void Postfix_OnStart(RealAntennas.ModuleRealAntenna __instance, ref int ___actualMaxTechLevel, ref int ___maxPurchasableTechLevel)
        {
            if (!ScienceMode.IsActive || !HighLogic.LoadedSceneIsEditor)
                return;

            ___actualMaxTechLevel = ___maxPurchasableTechLevel = GetBestResearchedTL();
            _applyTLColoring.Invoke(__instance, null);
        }

        private static int GetBestResearchedTL() => (int)_getBestPurchasableTL.Invoke(null, null);
    }
}
