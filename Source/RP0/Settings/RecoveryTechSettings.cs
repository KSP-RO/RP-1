using System;
using System.Collections.Generic;

namespace RP0
{
    /// <summary>
    /// Holds raw cfg data from SCMREFURBTECHS and SCMRECOVERYTECHS nodes.
    /// </summary>
    public class RecoveryTechSettings
    {
        // Used when a cfg value is missing. Keep these equal to the BASE nodes in SCMData.
        public double RefurbishmentRateBase { get; private set; } = 1.0d;
        public double RefurbishmentCostBase { get; private set; } = 1.0d;
        public double VABCostSurchargeBase { get; private set; } = 2.0d;
        public double SplashdownPenaltyMultBase { get; private set; } = 1.5d;
        public double ReflightEditPenaltyBase { get; private set; } = 0.10d;
        public double RecoveryRateBase { get; private set; } = 10d;
        public double RecoveryCostBase { get; private set; } = 0.000001d;

        public struct RefurbTechEntry
        {
            public string techID;
            /// <summary>PARTUPGRADE that must be purchased for this tier to apply. Optional.</summary>
            public string upgrade;
            public double rateRefurbishment;
            public double costRefurbishment;
            public double vabCostSurcharge;
            public double splashdownPenaltyMult;
            public double reflightEditPenalty;
        }

        public struct RecoveryTechEntry
        {
            public string techID;
            /// <summary>PARTUPGRADE that must be purchased for this tier to apply. Optional.</summary>
            public string upgrade;
            public double rateRecovery;
            public double costRecovery;
        }

        public List<RefurbTechEntry> RefurbEntries { get; } = new List<RefurbTechEntry>();
        public List<RecoveryTechEntry> RecoveryEntries { get; } = new List<RecoveryTechEntry>();

        public double RecoveryRateMult { get; private set; }
        public double RecoveryCostMult { get; private set; }
        public double RefurbishmentRateMult { get; private set; }
        public double RefurbishmentCostMult { get; private set; }
        /// <summary>Extra refurbishment cost for rockets, as a share of the normal cost. Later tiers bring it down to 0.</summary>
        public double VABCostSurcharge { get; private set; }
        public double SplashdownPenaltyMult { get; private set; }
        /// <summary>Replaces PartAdditionTimePenalty when editing a vessel that went through refurbishment.</summary>
        public double ReflightEditPenalty { get; private set; }

        public RecoveryTechSettings()
        {
            ResetToBase();
        }

        public void LoadRefurb(ConfigNode refurbNode)
        {
            RefurbEntries.Clear();
            if (refurbNode == null) return;

            if (refurbNode.HasNode("BASE"))
            {
                var b = refurbNode.GetNode("BASE");
                double tempBase = RefurbishmentRateBase;
                if (b.TryGetValue("RateRefurbishment", ref tempBase))
                    RefurbishmentRateBase = tempBase;
                if (b.TryGetValue("CostRefurbishment", ref tempBase))
                    RefurbishmentCostBase = tempBase;
                if (b.TryGetValue("VABCostSurcharge", ref tempBase))
                    VABCostSurchargeBase = tempBase;
                if (b.TryGetValue("SplashdownPenaltyMult", ref tempBase))
                    SplashdownPenaltyMultBase = tempBase;
                if (b.TryGetValue("ReflightEditPenalty", ref tempBase))
                    ReflightEditPenaltyBase = tempBase;
            }

            foreach (ConfigNode tech in refurbNode.GetNodes("TECH"))
            {
                var e = new RefurbTechEntry();
                e.techID = tech.GetValue("id");
                e.upgrade = tech.GetValue("upgrade");

                double tRate = 1.0d;
                double tCost = 1.0d;
                double tSurcharge = 1.0d;
                double tSplash = 1.0d;
                double tEdit = 1.0d;

                tech.TryGetValue("RateRefurbishment", ref tRate);
                tech.TryGetValue("CostRefurbishment", ref tCost);
                tech.TryGetValue("VABCostSurcharge", ref tSurcharge);
                tech.TryGetValue("SplashdownPenaltyMult", ref tSplash);
                tech.TryGetValue("ReflightEditPenalty", ref tEdit);

                e.rateRefurbishment = tRate;
                e.costRefurbishment = tCost;
                e.vabCostSurcharge = tSurcharge;
                e.splashdownPenaltyMult = tSplash;
                e.reflightEditPenalty = tEdit;

                if (!string.IsNullOrEmpty(e.techID))
                    RefurbEntries.Add(e);
            }
        }

        public void LoadRecovery(ConfigNode recNode)
        {
            RecoveryEntries.Clear();
            if (recNode == null) return;

            if (recNode.HasNode("BASE"))
            {
                var b = recNode.GetNode("BASE");
                double tRate = RecoveryRateBase;
                double tCost = RecoveryCostBase;

                b.TryGetValue("RateRecovery", ref tRate);
                b.TryGetValue("CostRecovery", ref tCost);

                RecoveryRateBase = tRate;
                RecoveryCostBase = tCost;
            }

            foreach (ConfigNode tech in recNode.GetNodes("TECH"))
            {
                var e = new RecoveryTechEntry();
                e.techID = tech.GetValue("id");
                e.upgrade = tech.GetValue("upgrade");

                double tRate = 1.0d;
                double tCost = 1.0d;

                tech.TryGetValue("RateRecovery", ref tRate);
                tech.TryGetValue("CostRecovery", ref tCost);

                e.rateRecovery = tRate;
                e.costRecovery = tCost;

                if (!string.IsNullOrEmpty(e.techID))
                    RecoveryEntries.Add(e);
            }
        }

        /// <summary>
        /// Goes back to the base values. Called when leaving a save, so the next one doesn't start with its tiers.
        /// </summary>
        public void ResetToBase()
        {
            RecalculateAndApply((techID, upgrade) => false);
        }

        public void RecalculateAndApply()
        {
            // Too early to read the tiers. SCMEvents.OnGameStateLoad runs this again once R&D has loaded.
            if (HighLogic.CurrentGame == null) return;
            if (HighLogic.CurrentGame.Mode != Game.Modes.SANDBOX && ResearchAndDevelopment.Instance == null) return;

            RecalculateAndApply(IsTierActive);
        }

        /// <summary>
        /// A tier applies once its tech is researched and, if it names an upgrade, that
        /// upgrade has been purchased in R&amp;D.
        /// </summary>
        private static bool IsTierActive(string techID, string upgrade)
        {
            if (ResearchAndDevelopment.GetTechnologyState(techID) != RDTech.State.Available)
                return false;

            return string.IsNullOrEmpty(upgrade) || PartUpgradeManager.Handler.IsUnlocked(upgrade);
        }

        /// <summary>
        /// Recomputes the recovery/refurbishment multipliers from the loaded entries. isActive
        /// gets the tech and upgrade of a tier and decides whether it applies.
        /// </summary>
        private void RecalculateAndApply(Func<string, string, bool> isActive)
        {
            // Refurbishment
            double refurbRate = RefurbishmentRateBase;
            double refurbCost = RefurbishmentCostBase;
            double vabSurcharge = VABCostSurchargeBase;
            double splashdown = SplashdownPenaltyMultBase;
            double editPenalty = ReflightEditPenaltyBase;

            foreach (var e in RefurbEntries)
            {
                if (isActive(e.techID, e.upgrade))
                {
                    refurbRate *= e.rateRefurbishment;
                    refurbCost *= e.costRefurbishment;
                    vabSurcharge *= e.vabCostSurcharge;
                    splashdown *= e.splashdownPenaltyMult;
                    editPenalty *= e.reflightEditPenalty;
                }
            }

            // Rates divide BP: a zero or negative rate from a bad cfg would make projects never finish
            RefurbishmentRateMult  = PositiveOrOne(refurbRate, "refurbishment rate");
            RefurbishmentCostMult  = refurbCost;
            VABCostSurcharge       = Math.Max(0d, vabSurcharge);   // 0 is valid: no surcharge
            SplashdownPenaltyMult  = PositiveOrOne(splashdown, "splashdown penalty");
            ReflightEditPenalty    = Math.Max(0d, editPenalty);    // 0 is valid: no penalty at all

            // Recovery
            double recRate = RecoveryRateBase;
            double recCost = RecoveryCostBase;

            foreach (var e in RecoveryEntries)
            {
                if (isActive(e.techID, e.upgrade))
                {
                    recRate *= e.rateRecovery;
                    recCost *= e.costRecovery;
                }
            }

            RecoveryRateMult = PositiveOrOne(recRate, "recovery rate");
            RecoveryCostMult = recCost;
        }

        private static double PositiveOrOne(double value, string what)
        {
            if (value > 0d)
                return value;

            RP0Debug.LogError($"Invalid {what} multiplier {value} from SCMREFURBTECHS/SCMRECOVERYTECHS, using 1");
            return 1d;
        }
    }
}
