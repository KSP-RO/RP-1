using HarmonyLib;
using System;
using System.Collections.Generic;
using UniLinq;
using System.Reflection;

namespace RP0.Harmony
{
    [HarmonyPatch(typeof(RealFuels.ModuleEngineConfigsBase))]
    internal class RFMECBPatcher
    {
        [HarmonyPrefix]
        [HarmonyPatch("ResolveValidationError")]
        internal static void Prefix_ResolveValidationError(RealFuels.ModuleEngineConfigsBase __instance)
        {
            ConfigNode node = __instance.configs.FirstOrDefault(cn => cn.GetValue("name") == __instance.configuration);
            if (node != null)
            {
                string techID = node.GetValue("techRequired");
                if (techID != null)
                {
                    RFECMPatcher.techNode = techID;
                }
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch("ResolveValidationError")]
        internal static void Postfix_ResolveValidationError(RealFuels.ModuleEngineConfigsBase __instance)
        {
            RFECMPatcher.techNode = null;
        }

        [HarmonyPrefix]
        [HarmonyPatch("DrawSelectButton")]
        internal static void Prefix_DrawSelectButton(RealFuels.ModuleEngineConfigsBase __instance, ConfigNode node)
        {
            RFECMPatcher.techNode = node.GetValue("techRequired");
        }

        [HarmonyPostfix]
        [HarmonyPatch("DrawSelectButton")]
        internal static void Postfix_DrawSelectButton(RealFuels.ModuleEngineConfigsBase __instance, ConfigNode node)
        {
            RFECMPatcher.techNode = null;
        }

        [HarmonyPostfix]
        [HarmonyPatch("SetConfiguration", new Type[] { typeof(ConfigNode), typeof(bool) })]
        internal static void Postfix_SetConfiguration(RealFuels.ModuleEngineConfigsBase __instance, ConfigNode newConfig)
        {
            if (HighLogic.LoadedSceneIsEditor && SpaceCenterManagement.Instance != null)
            {
                SpaceCenterManagement.Instance.IsEditorRecalcuationRequired = true;
            }
            if (HighLogic.LoadedScene != GameScenes.LOADING && __instance.part != null)
            {
                foreach (var m in __instance.part.modules)
                {
                    if (m is ModuleTagList mtl)
                    {
                        mtl.UpdateEngineTags(newConfig);
                        break;
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(RealFuels.Tanks.ModuleFuelTanks))]
    internal class RFMFTPatcher
    {
        [HarmonyPostfix]
        [HarmonyPatch("RaiseTankDefinitionChanged")]
        internal static void Postfix_RaiseTankDefinitionChanged(RealFuels.Tanks.ModuleFuelTanks __instance)
        {
            if (HighLogic.LoadedSceneIsEditor && SpaceCenterManagement.Instance != null)
            {
                SpaceCenterManagement.Instance.IsEditorRecalcuationRequired = true;
            }
            if (HighLogic.LoadedScene != GameScenes.LOADING && __instance.part != null)
            {
                foreach (var m in __instance.part.modules)
                {
                    if (m is ModuleTagList mtl)
                    {
                        mtl.UpdateTankTags(__instance.type);
                        break;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Nothing has to be bought in Science games, so configs are unlocked as soon as they are researched.
    /// </summary>
    [HarmonyPatch]
    internal class RFUnlockedConfigPatcher
    {
        // The method was moved to EngineConfigTechLevels in RealFuels 15.13
        internal static MethodBase TargetMethod() =>
            AccessTools.Method(AccessTools.TypeByName("RealFuels.EngineConfigTechLevels") ?? typeof(RealFuels.ModuleEngineConfigsBase), "UnlockedConfig");

        [HarmonyPostfix]
        internal static void Postfix_UnlockedConfig(ConfigNode config, ref bool __result)
        {
            if (!ScienceMode.IsActive || config == null)
                return;

            string techRequired = config.GetValue("techRequired");
            __result = techRequired == null || ResearchAndDevelopment.GetTechnologyState(techRequired) == RDTech.State.Available;
        }
    }

    [HarmonyPatch(typeof(RealFuels.EntryCostManager))]
    internal class RFECMPatcher
    {
        internal static string techNode = null;
        internal static MethodInfo updateAll = typeof(RealFuels.EntryCostDatabase).GetMethod("UpdateEntryCosts", AccessTools.all);

        internal static bool PatchedPurchaseConfig(RealFuels.EntryCostManager __instance, string cfgName)
        {
            // RealFuels buys free configs when switching to them, even if they haven't been researched.
            // Everything is free in Science games, so don't let it.
            if (ScienceMode.IsActive || __instance.ConfigUnlocked(cfgName))
            {
                return false;
            }

            double cfgCost = __instance.ConfigEntryCost(cfgName);

            if (!HighLogic.CurrentGame.Parameters.Difficulty.BypassEntryPurchaseAfterResearch)
            {
                var cmq = CurrencyModifierQueryRP0.RunQuery(TransactionReasonsRP0.PartOrUpgradeUnlock, -cfgCost, 0d, 0d);
                double postCMQcost = -cmq.GetTotal(CurrencyRP0.Funds, false);
                double invertCMQop = cfgCost / postCMQcost;
                double credit = UnlockCreditHandler.Instance.TotalCredit;
                // we don't bother with Min() because we're never touching this cmq again.
                cmq.AddPostDelta(CurrencyRP0.Funds, credit, true);
                if (!cmq.CanAfford())
                {
                    return false;
                }

                double excessCost = UnlockCreditHandler.Instance.SpendCredit(postCMQcost, TransactionReasonsRP0.PartOrUpgradeUnlock);
                if (excessCost > 0d)
                {
                    Funding.Instance.AddFunds(-excessCost * invertCMQop, TransactionReasonsRP0.PartOrUpgradeUnlock.Stock());
                }
            }

            RealFuels.EntryCostDatabase.SetUnlocked(cfgName);
            updateAll.Invoke(null, new object[] { });
            techNode = null;

            if (HighLogic.LoadedSceneIsEditor)
                SpaceCenterManagement.Instance.IsEditorRecalcuationRequired = true;

            return true;
        }

        [HarmonyPrefix]
        [HarmonyPatch("PurchaseConfig")]
        [HarmonyPatch(new Type[] { typeof(string), typeof(string) })]
        internal static bool Prefix_PurchaseConfigNew(RealFuels.EntryCostManager __instance, string cfgName, ref bool __result)
        {
            if (techNode == null)
                return true;

            __result = PatchedPurchaseConfig(__instance, cfgName);
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch("PurchaseConfig")]
        [HarmonyPatch(new Type[] { typeof(string), })]
        internal static bool Prefix_PurchaseConfigOld(RealFuels.EntryCostManager __instance, string cfgName, ref bool __result)
        {
            if (techNode == null)
                return true;

            __result = PatchedPurchaseConfig(__instance, cfgName);
            return false;
        }

        [HarmonyPostfix]
        [HarmonyPatch("TLUnlocked")]
        internal static void Postfix_TLUnlocked(ref int __result)
        {
            // Tech levels don't have to be bought in Science games. RealFuels itself makes sure that they are researched.
            if (ScienceMode.IsActive)
                __result = int.MaxValue;
        }

        [HarmonyPostfix]
        [HarmonyPatch("ConfigEntryCost")]
        [HarmonyPatch(new Type[] { typeof(string) })]
        internal static void Postfix_ConfigEntryCost(ref double __result)
        {
            if (ScienceMode.IsActive)
                __result = 0d;
        }

        [HarmonyPostfix]
        [HarmonyPatch("ConfigEntryCost")]
        [HarmonyPatch(new Type[] { typeof(IEnumerable<string>) })]
        internal static void Postfix_ConfigEntryCostSum(ref double __result)
        {
            if (ScienceMode.IsActive)
                __result = 0d;
        }
    }
}
