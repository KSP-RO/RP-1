using System.Collections.Generic;
using Smooth.Slinq;

namespace RP0
{
    /// <summary>
    /// Tooling of the vessel in the editor.
    /// </summary>
    public static class EditorTooling
    {
        public static void GetUntooledPartsAndCost(out List<ModuleTooling> parts, out float toolingCost)
        {
            parts = EditorLogic.fetch.ship.Parts.Slinq().SelectMany(p => p.FindModulesImplementing<ModuleTooling>().Slinq())
                                                        .Where(mt => !mt.IsUnlocked())
                                                        .ToList();
            toolingCost = ModuleTooling.PurchaseToolingBatch(parts, isSimulation: true);
        }

        /// <summary>
        /// What tooling every untooled part of the vessel costs: the cost line ("nothing" when free), the unlock credit it
        /// spends, and whether the player can afford it.
        /// </summary>
        public static void QuoteToolAll(out string costLine, out double credit, out bool canAfford)
        {
            GetUntooledPartsAndCost(out _, out float toolingCost);
            var cmq = UnlockCreditHandler.Instance.GetPrePostCostAndAffordability(toolingCost, TransactionReasonsRP0.ToolingPurchase, out _, out _, out credit, out canAfford);
            costLine = cmq.GetCostLineOverride(true, false, true, true);
            if (string.IsNullOrEmpty(costLine))
                costLine = "nothing";
        }

        /// <summary>
        /// Buys the toolings of every untooled part of the vessel. Does nothing if the player can't afford them all.
        /// </summary>
        /// <returns>Whether the toolings were bought</returns>
        public static bool ToolAll()
        {
            GetUntooledPartsAndCost(out List<ModuleTooling> untooledParts, out float toolingCost);

            UnlockCreditHandler.Instance.GetPrePostCostAndAffordability(toolingCost, TransactionReasonsRP0.ToolingPurchase, out _, out _, out _, out bool canAfford);
            if (!canAfford)
                return false;

            ModuleTooling.PurchaseToolingBatch(untooledParts);
            untooledParts.ForEach(mt =>
            {
                mt.Events["ToolingEvent"].guiActiveEditor = false;
            });
            GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
            return true;
        }
    }

    public struct UntooledPartRow
    {
        public Part Part;
        public ModuleTooling Tooling;

        /// <summary>
        /// Part title, tooling type and the dimensions to tool.
        /// </summary>
        public string Description;

        // Costs after currency modifiers. A part with several untooled modules has its part costs on one row only.
        public double ToolingCost;
        public double UntooledCost;
        public double TooledCost;
    }

    /// <summary>
    /// The untooled parts of the vessel in the editor, with what tooling them would save.
    /// </summary>
    public class UntooledPartsReport
    {
        private readonly List<UntooledPartRow> _rows = new List<UntooledPartRow>();
        private readonly HashSet<Part> _partsCounted = new HashSet<Part>();

        public IReadOnlyList<UntooledPartRow> Rows => _rows;

        /// <summary>
        /// Vessel cost if all its parts were tooled, after currency modifiers.
        /// </summary>
        public double AllTooledCost { get; private set; }

        public bool Contains(Part p)
        {
            foreach (UntooledPartRow row in _rows)
            {
                if (row.Part == p)
                    return true;
            }
            return false;
        }

        public void Update()
        {
            _rows.Clear();
            float totalUntooledExtraCost = 0;

            ShipConstruct ship = EditorLogic.fetch?.ship;
            if (ship?.Parts.Count > 0)
            {
                for (int i = ship.Parts.Count; i-- > 0;)
                {
                    Part p = ship.Parts[i];
                    for (int j = p.Modules.Count; j-- > 0;)
                    {
                        if (p.Modules[j] is ModuleTooling mT && !mT.IsUnlocked())
                        {
                            float toolingCost = mT.GetToolingCost();
                            float partCost = 0f;
                            if (_partsCounted.Add(p))
                                partCost = p.GetModuleCosts(p.partInfo.cost) + p.partInfo.cost;

                            float untooledExtraCost = toolingCost * mT.untooledMultiplier;
                            totalUntooledExtraCost += untooledExtraCost;
                            _rows.Add(new UntooledPartRow
                            {
                                Part = p,
                                Tooling = mT,
                                Description = $"{p.partInfo.title} ({mT.ToolingTypeTitle}) {mT.GetToolingParameterInfo()}",
                                ToolingCost = -CurrencyUtils.Funds(TransactionReasonsRP0.ToolingPurchase, -toolingCost),
                                UntooledCost = -CurrencyUtils.Funds(TransactionReasonsRP0.VesselPurchase, -partCost),
                                TooledCost = -CurrencyUtils.Funds(TransactionReasonsRP0.VesselPurchase, -(partCost - untooledExtraCost)),
                            });
                        }
                    }
                }
            }

            _partsCounted.Clear();
            float allTooledCost = EditorLogic.fetch.ship.GetShipCosts(out _, out _) - totalUntooledExtraCost;
            AllTooledCost = -CurrencyUtils.Funds(TransactionReasonsRP0.VesselPurchase, -allTooledCost);
        }
    }
}
