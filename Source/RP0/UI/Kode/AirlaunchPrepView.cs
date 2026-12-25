using System.Collections.Generic;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using UnityEngine;

namespace RP0.Views
{
    /// <summary>
    /// Prep for Airlaunch: picks the carrier aircraft a vessel in the hangar is mounted on, and buys carriers that can lift it.
    /// </summary>
    public class AirlaunchPrepView : RP1View
    {
        private const float RefreshInterval = 0.5f;
        private const float BuyWidth = 230;

        private readonly CarrierGridPanel _grid = new CarrierGridPanel(KCT_GUI.AirlaunchPrep.Grid, AirlaunchPrepSetup.GetCarriers, KCT_GUI.AirlaunchPrep);
        private float _nextRefresh;
        private int _builtShape;
        private bool _hasSuperseded;
        private string _prepText = "";

        protected override string Title => "Prep for Airlaunch";
        protected override float MinWidth => 420;
        protected override string AgentName => "RP0.AirlaunchPrep";
        protected override Vector2 DefaultPosition => new Vector2(Screen.width / 2f - 300, Screen.height / 4f);

        private static AirlaunchPrepSetup Prep => KCT_GUI.AirlaunchPrep;

        /// <summary>Open with the legacy Prep for Airlaunch window, while the new UI is on.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.GUIStates.ShowAirlaunchPrep;
            set
            {
                if (!value && IsOpen)
                    KCT_GUI.CloseAirlaunchPrepWindow();
            }
        }

        /// <summary>The legacy window isn't drawn while the new UI is on.</summary>
        public override bool HasLegacyWindow => false;

        public override bool AvailableInScene =>
            SpaceCenterManagement.Instance != null && SCMSaveSettings.Instance?.Enabled == true && !Milestones.NewspaperUI.IsOpen &&
            (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedSceneIsEditor);

        protected override void BuildContents(KodeWindow w)
        {
            if (!Refresh())
                return;
            _builtShape = Shape();
            UIObject root = w.Root;
            VesselProject vessel = Prep.Vessel;

            Layout top = KodeWindow.Row(root);
            KodeWindow.Label(top, $"<b>{vessel.shipName}</b> ({vessel.GetTotalMass():0.#} t)", true);
            CarrierGridPanel.SupersededToggle(w, top, () => _hasSuperseded);

            _grid.Build(w, root, true);
            Purchases(w, root);

            Layout buttons = KodeWindow.Row(root);
            UIButton prep = KodeWindow.Button(buttons, "Select a carrier", StartPrep, ButtonRole.Primary, true);
            KodeWindow.NameButton(prep, "prep");
            BindText(w, prep, () => _prepText);
            BindEnabled(w, prep, () => Prep.Grid.SelectedInRange);
            Tooltips.Add(prep.gameObject, "Mount the vessel on the selected carrier");
            UIButton cancel = KodeWindow.Button(buttons, "Cancel", () => IsOpen = false, true);
            KodeWindow.NameButton(cancel, "cancel");
        }

        private void Purchases(KodeWindow w, UIObject root)
        {
            IReadOnlyList<AirlaunchCarrierPurchase> purchases = Prep.Purchases;
            if (purchases.Count == 0)
                return;

            KodeWindow.Label(root, "<b>Purchase carrier</b>");
            foreach (AirlaunchCarrierPurchase p in purchases)
            {
                Layout row = KodeWindow.Row(root);
                CarrierGridPanel.TitleCell(row, p.Carrier.title);
                CarrierGridPanel.Limits(row, p.Carrier);
                UIButton buy = KodeWindow.Button(Cell(row, BuyWidth, true), BuyText(p), () => Buy(p));
                KodeWindow.NameButton(buy, "buy:" + p.Carrier.name);
                BindEnabled(w, buy, () => p.CanAfford);
                Tooltips.Add(buy.gameObject, BuyTooltip(p));
            }
        }

        private static string BuyText(AirlaunchCarrierPurchase p)
        {
            if (p.PostCreditCost > 0d && p.Credit > 0d)
                return $"Buy {Funds}{p.PostCreditCost:N0} + unlock credit";
            if (p.PostCreditCost > 0d)
                return $"Buy {Funds}{p.PostCreditCost:N0}";
            if (p.Credit > 0d)
                return $"Buy ({p.Credit:N0} unlock credit)";
            return "Unlock (free)";
        }

        private static string BuyTooltip(AirlaunchCarrierPurchase p)
        {
            string tooltip = p.Credit > 0d ? $"Spending {p.Credit:N0} unlock credit\n(Base cost {Funds}{p.PreCreditCost:N0})"
                                           : $"Base cost {Funds}{p.PreCreditCost:N0}";
            return p.CanAfford ? tooltip : "Not enough funds\n" + tooltip;
        }

        private void Buy(AirlaunchCarrierPurchase p)
        {
            if (!Prep.Buy(p))
                return;
            Toasts.Show($"Bought the {p.Carrier.title}.", ToastSeverity.Info);
            RequestRebuild();
            RefreshSoon();
        }

        private void StartPrep()
        {
            Prep.StartPrep();
            KCT_GUI.CloseAirlaunchPrepWindow();
        }

        // ---- refresh ----

        protected override void BeforeSync()
        {
            if (Time.unscaledTime < _nextRefresh)
                return;
            if (Refresh() && Shape() != _builtShape)
                RequestRebuild();
        }

        private void RefreshSoon() => _nextRefresh = 0;

        // false when the window closed: no prep is being set up
        private bool Refresh()
        {
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            if (Prep.Vessel == null)
            {
                KCT_GUI.CloseAirlaunchPrepWindow();
                return false;
            }
            _hasSuperseded = AirlaunchCarriers.HasSuperseded(false);
            _grid.Refresh();
            AirlaunchTechLevel carrier = Prep.Grid.Selected;
            _prepText = carrier != null ? $"Prep on {carrier.title}" : "Select a carrier";
            return true;
        }

        // the vessel, the carriers and what can be bought: a change needs a rebuild
        private int Shape()
        {
            int h = (Prep.Vessel?.GetHashCode() ?? 0) * 31 + _grid.Shape();
            foreach (AirlaunchCarrierPurchase p in Prep.Purchases)
                h = h * 31 + p.Carrier.name.GetHashCode();
            return h;
        }
    }
}
