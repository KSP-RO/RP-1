using System;
using UniLinq;
using UnityEngine;
using ROUtils;

namespace RP0
{
    /// <summary>
    /// Building and dismantling pads, dismantling launch complexes, and renaming vessels.
    /// </summary>
    public static class LCActions
    {
        public enum PadNameResult { Valid, Empty, Taken }

        public enum DismantleResult
        {
            Dismantled,
            IsHangar,
            /// <summary>
            /// The LC has vessels, rollouts or repairs.
            /// </summary>
            InUse,
            VesselWaitingOnPad,
            LCUnderConstruction,
            PadUnderConstruction,
            /// <summary>
            /// A pad couldn't be dismantled. Pads handled before it are already gone.
            /// </summary>
            PadNotDismantled,
            /// <summary>
            /// The LC's last operational pad can't be dismantled on its own.
            /// </summary>
            LastPad,
        }

        /// <summary>
        /// Max amount of characters in the name of a launch complex, pad or vessel.
        /// </summary>
        public const int MaxNameChars = 40;

        /// <summary>
        /// A name for a launch complex or vessel: not blank, at most <see cref="MaxNameChars"/> long.
        /// </summary>
        public static bool IsValidName(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= MaxNameChars;

        /// <summary>
        /// A pad's new name: a valid name, and either its current one or one no other pad of the LC has.
        /// </summary>
        public static bool IsValidPadRename(LaunchComplex lc, LCLaunchPad pad, string name) =>
            IsValidName(name) && (name == pad.name || ValidateNewPadName(lc, name) == PadNameResult.Valid);

        /// <summary>
        /// A new pad's name: a valid name that no pad of the LC has.
        /// </summary>
        public static bool IsValidNewPadName(LaunchComplex lc, string name) =>
            IsValidName(name) && ValidateNewPadName(lc, name) == PadNameResult.Valid;

        /// <summary>
        /// Pads are built and the LC dismantled at a pad LC, outside the editor.
        /// </summary>
        public static bool CanManagePads(LaunchComplex lc) => lc.LCType == LaunchComplexType.Pad && !HighLogic.LoadedSceneIsEditor;

        /// <summary>
        /// A pad's launch site is chosen outside the editor: listing the launch sites switches the editor's facility.
        /// </summary>
        public static bool CanPickPadSite => !HighLogic.LoadedSceneIsEditor;

        public static NewPadQuote GetNewPadQuote(LaunchComplex lc)
        {
            var quote = new NewPadQuote();

            // If the LC is being modified, the new pad will end up at the post-modify stats
            quote.Stats = lc.KSC.LCConstructions.Find(c => c.isModify && c.lcID == lc.ID)?.lcData ?? lc.Stats;

            quote.FractionalLevel = quote.Stats.GetPadFracLevel();
            quote.Stats.GetCostStats(out double curPadCost, out _, out _);
            curPadCost *= Database.SettingsSC.AdditionalPadCostMult;
            quote.Cost = curPadCost;

            if (curPadCost > 0)
                quote.BuildTime = ConstructionProject.CalculateBuildTime(curPadCost, 0d, SpaceCenterFacility.LaunchPad);

            return quote;
        }

        /// <summary>
        /// A pad's name must not be empty, and must differ from the names of the LC's other pads, ignoring case.
        /// </summary>
        public static PadNameResult ValidateNewPadName(LaunchComplex lc, string name)
        {
            if (string.IsNullOrEmpty(name))
                return PadNameResult.Empty;

            for (int i = 0; i < lc.LaunchPads.Count; i++)
            {
                var lp = lc.LaunchPads[i];
                if (string.Equals(lp.name, name, StringComparison.OrdinalIgnoreCase))
                    return PadNameResult.Taken;
            }

            return PadNameResult.Valid;
        }

        /// <summary>
        /// Adds a pad to the LC. In career games this starts its construction, otherwise it is ready at once.
        /// </summary>
        public static void BuildPad(LaunchComplex lc, string name)
        {
            NewPadQuote quote = GetNewPadQuote(lc);

            Guid id = Guid.NewGuid();
            if (!KSPUtils.CurrentGameIsCareer())
            {
                RP0Debug.Log("Building new launchpad!");
                lc.LaunchPads.Add(new LCLaunchPad(id, name, quote.FractionalLevel)
                {
                    isOperational = true
                });
            }
            else
            {
                RP0Debug.Log("Building new launchpad!");
                var lp = new LCLaunchPad(id, name, quote.FractionalLevel);
                lc.LaunchPads.Add(lp);

                var padConstr = new PadConstructionProject
                {
                    id = id,
                    cost = quote.Cost,
                    name = name
                };
                padConstr.SetBP(quote.Cost, 0d);
                lc.PadConstructions.Add(padConstr);

                try
                {
                    SCMEvents.OnPadConstructionQueued?.Fire(padConstr, lp);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public static void RenameVessel(Guid vesselID, string newName)
        {
            VesselProject b = KCTUtilities.FindVPByID(null, vesselID);
            b.shipName = newName; //Change the name from our point of view
        }

        /// <summary>
        /// Dismantles the LC with its pads, and scraps the vessels in its storage.
        /// </summary>
        /// <param name="failedPad">With PadNotDismantled, the pad that failed</param>
        /// <param name="failReason">With PadNotDismantled, why the pad failed</param>
        public static DismantleResult DismantleLC(LaunchComplex lc, out LCLaunchPad failedPad, out string failReason)
        {
            failedPad = null;
            failReason = null;

            if (lc.LCType == LaunchComplexType.Hangar)
                return DismantleResult.IsHangar;

            if (!lc.CanDismantle)
                return DismantleResult.InUse;

            bool hasVesselOnPad = lc.LaunchPads.Any(lp => lp.HasVesselWaitingToBeLaunched(out Vessel foundVessel));
            if (hasVesselOnPad)
                return DismantleResult.VesselWaitingOnPad;

            foreach (var cons in lc.KSC.LCConstructions)
            {
                if (cons.lcID == lc.ID)
                    return DismantleResult.LCUnderConstruction;
            }

            if (lc.PadConstructions.Count > 0)
                return DismantleResult.PadUnderConstruction;

            for (int i = lc.LaunchPads.Count - 1; i >= 0; --i)
            {
                LCLaunchPad lpToDel = lc.LaunchPads[i];
                if (!lpToDel.Delete(out string err))
                {
                    failedPad = lpToDel;
                    failReason = err;
                    return DismantleResult.PadNotDismantled;
                }
            }
            for (int i = lc.Warehouse.Count; i-- > 0;)
            {
                KCTUtilities.ScrapVessel(lc.Warehouse[i]);
            }
            LCSpaceCenter ksc = lc.KSC;
            if (lc == ksc.ActiveLC)
                ksc.SwitchToPrevLaunchComplex();
            lc.Delete();

            try
            {
                SCMEvents.OnLCDismantled?.Fire(lc);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }

            return DismantleResult.Dismantled;
        }

        /// <summary>
        /// Dismantles the LC's active pad.
        /// </summary>
        /// <param name="failReason">With PadNotDismantled, why the pad failed</param>
        public static DismantleResult DismantlePad(LaunchComplex lc, out string failReason) => DismantlePad(lc, lc.ActiveLPInstance, out failReason);

        /// <summary>
        /// Dismantles one of the LC's pads.
        /// </summary>
        /// <param name="failReason">With PadNotDismantled, why the pad failed</param>
        public static DismantleResult DismantlePad(LaunchComplex lc, LCLaunchPad lpToDel, out string failReason)
        {
            failReason = null;
            if (lc.LaunchPadCount < 2)
                return DismantleResult.LastPad;

            if (!lpToDel.Delete(out failReason))
                return DismantleResult.PadNotDismantled;

            return DismantleResult.Dismantled;
        }
    }

    /// <summary>
    /// What an additional pad for an LC costs.
    /// </summary>
    public struct NewPadQuote
    {
        /// <summary>
        /// Stats the pad is built for: the LC's, or those of its renovation if it is being modified.
        /// </summary>
        public LCData Stats;
        public float FractionalLevel;

        /// <summary>
        /// Cost without currency modifiers.
        /// </summary>
        public double Cost;

        /// <summary>
        /// Construction time at 100% work rate. Only set when Cost is above 0.
        /// </summary>
        public double BuildTime;

        /// <summary>
        /// Cost after currency modifiers.
        /// </summary>
        public double ModifiedCost => -CurrencyUtils.Funds(TransactionReasonsRP0.StructureConstructionLC, -Cost);
    }
}
