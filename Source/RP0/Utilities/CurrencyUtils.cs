using System.Collections.Generic;

namespace RP0
{
    public static class CurrencyUtils
    {
        public static TransactionReasons Stock(this TransactionReasonsRP0 reason) => (long)reason <= uint.MaxValue ? (TransactionReasons)reason : TransactionReasons.None;
        // The stock enum is signed, so without the uint bit 31 would drag all the rate and time reasons along
        public static TransactionReasonsRP0 RP0(this TransactionReasons reason) => (TransactionReasonsRP0)(uint)reason;

        public static Currency Stock(this CurrencyRP0 c) => (Currency)c;
        public static CurrencyRP0 RP0(this Currency c) => (CurrencyRP0)c;

        public static double Funds(TransactionReasonsRP0 reason, double funds, bool includeHidden = false) => CurrencyModifierQueryRP0.RunQueryForTotal(CurrencyRP0.Funds, includeHidden, reason, funds, 0d, 0d, 0d, 0d);
        public static double Science(TransactionReasonsRP0 reason, double sci, bool includeHidden = false) => CurrencyModifierQueryRP0.RunQueryForTotal(CurrencyRP0.Science, includeHidden, reason, 0d, sci, 0d, 0d, 0d);
        public static double Rep(TransactionReasonsRP0 reason, double rep, bool includeHidden = false) => CurrencyModifierQueryRP0.RunQueryForTotal(CurrencyRP0.Reputation, includeHidden, reason, 0d, 0d, rep, 0d, 0d);
        public static double Conf(TransactionReasonsRP0 reason, double conf, bool includeHidden = false) => CurrencyModifierQueryRP0.RunQueryForTotal(CurrencyRP0.Confidence, includeHidden, reason, 0d, 0d, 0d, conf, 0d);
        public static double Rate(TransactionReasonsRP0 reason, bool includeHidden = false) => CurrencyModifierQueryRP0.RunQueryForTotal(CurrencyRP0.Rate, includeHidden, reason, 0d, 0d, 0d, 0d, 0d);
        public static double Time(TransactionReasonsRP0 reason, double time, bool includeHidden = false) => CurrencyModifierQueryRP0.RunQueryForTotal(CurrencyRP0.Time, includeHidden, reason, 0d, 0d, 0d, 0d, time);

        public static void ProcessCurrency(TransactionReasonsRP0 reason, Dictionary<CurrencyRP0, double> dict, bool invert = false)
        {
            var stockReason = reason.Stock();
            double mul = invert ? -1d : 1d;
            foreach (var kvp in dict)
            {
                switch (kvp.Key)
                {
                    case CurrencyRP0.Funds:
                        Funding.Instance?.AddFunds(kvp.Value * mul, stockReason);
                        break;
                    case CurrencyRP0.Science:
                        ResearchAndDevelopment.Instance?.AddScience((float)(kvp.Value * mul), stockReason);
                        break;
                    case CurrencyRP0.Reputation:
                        Reputation.Instance?.AddReputation((float)(kvp.Value * mul), stockReason);
                        break;
                    case CurrencyRP0.Confidence:
                        Confidence.Instance?.AddConfidence((float)(kvp.Value * mul), stockReason);
                        break;
                }
            }
        }

        /// <summary>
        /// Returns the fraction (0..1) of an already-run fund cost query that the player can currently afford.
        /// Uses the query's processed total including hidden post-multiplier deltas (the same basis CanAfford
        /// uses), so leader/strategy modifiers are respected. Returns 1 when the cost is fully covered (or is a
        /// gain) and 0 when no funds are available. Intended for advancing a project as far as funds allow,
        /// spending down to ~0 without ever going negative.
        /// </summary>
        public static double GetAffordableFundsFraction(CurrencyModifierQuery query)
        {
            double effectiveCost = query is CurrencyModifierQueryRP0 cmq
                ? -cmq.GetTotal(CurrencyRP0.Funds, includeHidden: true)
                : -query.GetTotal(Currency.Funds);
            if (effectiveCost <= 0d)
                return 1d;
            double fraction = Funding.Instance.Funds / effectiveCost;
            return fraction < 0d ? 0d : (fraction > 1d ? 1d : fraction);
        }
    }
}
