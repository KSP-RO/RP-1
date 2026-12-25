using System.Collections.Generic;
using UniLinq;
using UnityEngine;
using FitResult = RP0.AirlaunchTechLevel.FitResult;

namespace RP0
{
    /// <summary>
    /// Which carrier aircraft the airlaunch windows list.
    /// </summary>
    public static class AirlaunchCarriers
    {
        /// <summary>
        /// Lists also show carriers superseded by a better one, e.g. to launch on the cheaper B-50 once the NB-52 is bought.
        /// Kept for the KSP session.
        /// </summary>
        public static bool IncludeSuperseded;

        /// <summary>
        /// Some available carriers are superseded by a better one, so <see cref="IncludeSuperseded"/> changes the list.
        /// </summary>
        public static bool HasSuperseded(bool forSim) =>
            AirlaunchTechLevel.GetAvailable(forSim, true).Count != AirlaunchTechLevel.GetAvailable(forSim).Count;

        /// <summary>
        /// Carriers available for a simulation or a real launch, in config order.
        /// </summary>
        public static IReadOnlyList<AirlaunchTechLevel> GetListed(bool forSim) => AirlaunchTechLevel.GetAvailable(forSim, IncludeSuperseded);

        /// <summary>
        /// Cheapest listed carrier for real launches that can lift the vessel. Null when none can.
        /// </summary>
        public static AirlaunchTechLevel GetCheapestFitting(VesselProject vessel) =>
            GetListed(false).Where(c => c.CheckFit(vessel) == FitResult.Fits).OrderBy(c => c.CostMultiplier).FirstOrDefault();

        /// <summary>
        /// The mount project of the vessel, when the vessel is mounted on its carrier.
        /// </summary>
        public static ReconRolloutProject FindCompletedMount(VesselProject vessel)
        {
            string vpID = vessel.shipID.ToString();
            ReconRolloutProject mount = vessel.LC?.Recon_Rollout.Find(r => r.associatedID == vpID && r.RRType == ReconRolloutProject.RolloutReconType.AirlaunchMount);
            return mount != null && mount.IsComplete() ? mount : null;
        }
    }

    /// <summary>
    /// Choice of a carrier for a vessel: the carriers that can lift it, the selected one and the release speed and
    /// altitude entered.
    /// </summary>
    public class AirlaunchCarrierGrid
    {
        private readonly List<AirlaunchTechLevel> _fitting = new List<AirlaunchTechLevel>();
        private readonly List<AirlaunchTechLevel> _tooLarge = new List<AirlaunchTechLevel>();
        private readonly List<AirlaunchTechLevel> _tooHeavy = new List<AirlaunchTechLevel>();

        /// <summary>
        /// Tonnes.
        /// </summary>
        public double VesselMass { get; private set; }

        /// <summary>
        /// Metres: width, height, length.
        /// </summary>
        public Vector3 VesselSize { get; private set; }

        public AirlaunchTechLevel Selected { get; private set; }

        /// <summary>
        /// Goes up each time a carrier is picked automatically and the release speed and altitude are set to its maximums.
        /// </summary>
        public int SelectionVersion { get; private set; }

        /// <summary>
        /// Release speed in m/s. Only meaningful when <see cref="VelocityValid"/> is set.
        /// </summary>
        public double Velocity { get; private set; }

        /// <summary>
        /// Release altitude in m. Only meaningful when <see cref="AltitudeValid"/> is set.
        /// </summary>
        public double Altitude { get; private set; }

        public bool VelocityValid { get; private set; }
        public bool AltitudeValid { get; private set; }
        public bool ReleaseValid => VelocityValid && AltitudeValid;

        /// <summary>
        /// Listed carriers that can lift the vessel, as of the last <see cref="Refresh"/>.
        /// </summary>
        public IReadOnlyList<AirlaunchTechLevel> Fitting => _fitting;

        /// <summary>
        /// Listed carriers that the vessel is too large for, as of the last <see cref="Refresh"/>.
        /// </summary>
        public IReadOnlyList<AirlaunchTechLevel> TooLarge => _tooLarge;

        /// <summary>
        /// Listed carriers that the vessel is too heavy for, as of the last <see cref="Refresh"/>.
        /// </summary>
        public IReadOnlyList<AirlaunchTechLevel> TooHeavy => _tooHeavy;

        /// <summary>
        /// Lowest and highest release speed among the fitting carriers that can also reach the entered altitude.
        /// Only meaningful when <see cref="HasSpeedRange"/> is set.
        /// </summary>
        public double MinSpeed { get; private set; }
        public double MaxSpeed { get; private set; }
        public bool HasSpeedRange { get; private set; }

        /// <summary>
        /// Lowest and highest release altitude among the fitting carriers that can also reach the entered speed.
        /// Only meaningful when <see cref="HasAltitudeRange"/> is set.
        /// </summary>
        public double MinAltitude { get; private set; }
        public double MaxAltitude { get; private set; }
        public bool HasAltitudeRange { get; private set; }

        public bool IsInRange(AirlaunchTechLevel c) => ReleaseValid && c.EnvelopeContains(Velocity, Altitude);

        /// <summary>
        /// A carrier is selected and the entered speed and altitude are within its envelope.
        /// </summary>
        public bool SelectedInRange => Selected != null && IsInRange(Selected);

        public FitResult CheckFit(AirlaunchTechLevel c) => c.CheckFit(VesselMass, VesselSize);

        public void SetVessel(double mass, Vector3 size)
        {
            VesselMass = mass;
            VesselSize = size;
        }

        /// <summary>
        /// Selects the preferred carrier if it can lift the vessel, otherwise the first one that can, and sets the
        /// release speed and altitude to that carrier's maximums.
        /// </summary>
        public void Select(IEnumerable<AirlaunchTechLevel> carriers, AirlaunchTechLevel preferred)
        {
            List<AirlaunchTechLevel> fitting = carriers.Where(c => CheckFit(c) == FitResult.Fits).ToList();
            Selected = fitting.Contains(preferred) ? preferred : fitting.FirstOrDefault();
            Velocity = Selected?.MaxVelocity ?? 0d;
            Altitude = Selected?.MaxAltitude ?? 0d;
            VelocityValid = AltitudeValid = true;
            SelectionVersion++;
        }

        /// <summary>
        /// The player picked a carrier from the fitting ones. The entered speed and altitude stay.
        /// </summary>
        public void Pick(AirlaunchTechLevel c)
        {
            Selected = c;
        }

        /// <summary>
        /// Sorts the carriers by whether they can lift the vessel. When the selected carrier no longer fits or is no
        /// longer listed, for example after buying a carrier or hiding superseded ones, the first fitting one is selected.
        /// </summary>
        public void Refresh(IReadOnlyList<AirlaunchTechLevel> carriers)
        {
            _fitting.Clear();
            _tooLarge.Clear();
            _tooHeavy.Clear();
            foreach (AirlaunchTechLevel c in carriers)
            {
                switch (CheckFit(c))
                {
                    case FitResult.Fits: _fitting.Add(c); break;
                    case FitResult.TooLarge: _tooLarge.Add(c); break;
                    case FitResult.TooHeavy: _tooHeavy.Add(c); break;
                }
            }

            if (!_fitting.Contains(Selected))
                Select(_fitting, null);
            UpdateRanges();
        }

        /// <summary>
        /// Sets the entered release speed, keeping the altitude.
        /// </summary>
        public void SetVelocity(double velocity) => SetRelease(velocity, AltitudeValid ? Altitude : (double?)null);

        /// <summary>
        /// Sets the entered release altitude, keeping the speed.
        /// </summary>
        public void SetAltitude(double altitude) => SetRelease(VelocityValid ? Velocity : (double?)null, altitude);

        /// <summary>
        /// Sets the entered release speed and altitude, null for a value that isn't a number, and works out the
        /// ranges the fitting carriers allow.
        /// </summary>
        public void SetRelease(double? velocity, double? altitude)
        {
            VelocityValid = velocity.HasValue;
            AltitudeValid = altitude.HasValue;
            if (velocity.HasValue)
                Velocity = velocity.Value;
            if (altitude.HasValue)
                Altitude = altitude.Value;
            UpdateRanges();
        }

        private void UpdateRanges()
        {
            // Each range only counts carriers that can also reach the other entered value
            var forSpeed = AltitudeValid ? _fitting.Where(c => Altitude >= c.MinAltitude && Altitude <= c.MaxAltitude).ToList() : _fitting;
            HasSpeedRange = forSpeed.Count > 0;
            MinSpeed = HasSpeedRange ? forSpeed.Min(c => c.MinVelocity) : 0d;
            MaxSpeed = HasSpeedRange ? forSpeed.Max(c => c.MaxVelocity) : 0d;

            var forAltitude = VelocityValid ? _fitting.Where(c => Velocity >= c.MinVelocity && Velocity <= c.MaxVelocity).ToList() : _fitting;
            HasAltitudeRange = forAltitude.Count > 0;
            MinAltitude = HasAltitudeRange ? forAltitude.Min(c => c.MinAltitude) : 0d;
            MaxAltitude = HasAltitudeRange ? forAltitude.Max(c => c.MaxAltitude) : 0d;
        }
    }

    /// <summary>
    /// A researched carrier that hasn't been bought, priced after strategies and unlock credit.
    /// </summary>
    public class AirlaunchCarrierPurchase
    {
        public AirlaunchTechLevel Carrier { get; }

        /// <summary>
        /// Cost before unlock credit.
        /// </summary>
        public double PreCreditCost { get; }

        /// <summary>
        /// Funds paid after the unlock credit is spent.
        /// </summary>
        public double PostCreditCost { get; }

        /// <summary>
        /// Unlock credit spent on the purchase.
        /// </summary>
        public double Credit { get; }

        public bool CanAfford { get; }

        public AirlaunchCarrierPurchase(AirlaunchTechLevel carrier)
        {
            Carrier = carrier;
            UnlockCreditHandler.Instance.GetPrePostCostAndAffordability(carrier.PurchaseCost, TransactionReasonsRP0.PartOrUpgradeUnlock,
                out double preCreditCost, out double postCreditCost, out double credit, out bool canAfford);
            PreCreditCost = preCreditCost;
            PostCreditCost = postCreditCost;
            Credit = credit;
            CanAfford = canAfford;
        }
    }

    /// <summary>
    /// Mounting a vessel in the hangar on a carrier aircraft: the choice of carrier, the carriers that can be bought
    /// for it and the mount project.
    /// </summary>
    public class AirlaunchPrepSetup
    {
        private readonly List<AirlaunchCarrierPurchase> _purchases = new List<AirlaunchCarrierPurchase>();

        /// <summary>
        /// Null when no prep is being set up.
        /// </summary>
        public VesselProject Vessel { get; private set; }

        public AirlaunchCarrierGrid Grid { get; } = new AirlaunchCarrierGrid();

        /// <summary>
        /// Carriers that can lift the vessel and can be bought. Priced on open and after each purchase.
        /// </summary>
        public IReadOnlyList<AirlaunchCarrierPurchase> Purchases => _purchases;

        public static IReadOnlyList<AirlaunchTechLevel> GetCarriers() => AirlaunchCarriers.GetListed(false);

        /// <summary>
        /// Starts with the carrier the build list priced: the cheapest one that can lift the vessel.
        /// </summary>
        public void Open(VesselProject vessel)
        {
            Vessel = vessel;
            Grid.SetVessel(vessel.GetTotalMass(), vessel.GetShipSize());
            Grid.Select(GetCarriers(), AirlaunchCarriers.GetCheapestFitting(vessel));
            RefreshPurchases();
        }

        public void Close()
        {
            Vessel = null;
            _purchases.Clear();
        }

        private void RefreshPurchases()
        {
            _purchases.Clear();
            foreach (AirlaunchTechLevel c in AirlaunchTechLevel.GetPurchasable())
            {
                if (Grid.CheckFit(c) == FitResult.Fits)
                    _purchases.Add(new AirlaunchCarrierPurchase(c));
            }
        }

        /// <summary>
        /// Buys the carrier and prices the remaining purchases again.
        /// </summary>
        public bool Buy(AirlaunchCarrierPurchase purchase)
        {
            if (!purchase.Carrier.Purchase())
                return false;

            RefreshPurchases();
            return true;
        }

        /// <summary>
        /// Funds the mount on the carrier costs after modifiers, and its duration in seconds.
        /// </summary>
        public void GetPrepEstimate(AirlaunchTechLevel carrier, out double cost, out double time)
        {
            var prep = new ReconRolloutProject(Vessel, ReconRolloutProject.RolloutReconType.AirlaunchMount, Vessel.shipID.ToString(), carrier: carrier);
            cost = -CurrencyUtils.Funds(TransactionReasonsRP0.AirLaunchRollout, -prep.cost);
            time = prep.GetTimeLeft();
        }

        /// <summary>
        /// Starts mounting the vessel on the selected carrier, with the entered release speed and altitude.
        /// Nothing starts when the vessel got prepped, scrapped or moved meanwhile.
        /// </summary>
        public void StartPrep()
        {
            VesselProject b = Vessel;
            string vpID = b.shipID.ToString();
            if (b.LC != null && b.LC.Warehouse.Contains(b) && !b.LC.Recon_Rollout.Exists(r => r.associatedID == vpID))
            {
                b.LC.Recon_Rollout.Add(new ReconRolloutProject(b, ReconRolloutProject.RolloutReconType.AirlaunchMount, vpID, carrier: Grid.Selected)
                {
                    airlaunchVelocity = Grid.Velocity,
                    airlaunchAltitude = Grid.Altitude
                });
            }
        }
    }

    /// <summary>
    /// The airlaunch of the launched vessel: its carrier and release parameters.
    /// </summary>
    public class AirlaunchLaunchSetup
    {
        public enum RefreshResult
        {
            Unchanged,

            /// <summary>
            /// New parameters were made: for the first launch, or because the launch switched between simulation and
            /// real, to another vessel or to another carrier.
            /// </summary>
            Reset,

            /// <summary>
            /// The vessel isn't mounted on a carrier, for example because it got unmounted or scrapped meanwhile.
            /// </summary>
            NotMounted
        }

        private string _key;

        public bool IsSim { get; private set; }

        /// <summary>
        /// Completed mount project of the vessel. Null in simulations.
        /// </summary>
        public ReconRolloutProject Mount { get; private set; }

        /// <summary>
        /// Null until the first <see cref="Refresh"/>, and after <see cref="Clear"/>.
        /// </summary>
        public AirlaunchParams Params { get; private set; }

        /// <summary>
        /// Simulations have no prep step, so the carrier and release speed and altitude are picked here.
        /// </summary>
        public AirlaunchCarrierGrid SimGrid { get; } = new AirlaunchCarrierGrid();

        public static IReadOnlyList<AirlaunchTechLevel> GetSimCarriers() => AirlaunchCarriers.GetListed(true);

        /// <summary>
        /// Looks up the mount of the launched vessel and makes new parameters when needed.
        /// </summary>
        public RefreshResult Refresh()
        {
            IsSim = SpaceCenterManagement.Instance.IsSimulatedFlight;
            Mount = null;
            if (!IsSim)
            {
                Mount = AirlaunchCarriers.FindCompletedMount(SpaceCenterManagement.Instance.LaunchedVessel);
                if (Mount == null)
                    return RefreshResult.NotMounted;
            }

            string key = IsSim ? "sim" + FlightGlobals.ActiveVessel?.id : Mount.associatedID + "|" + Mount.airlaunchCarrier;
            if (Params != null && _key == key)
                return RefreshResult.Unchanged;

            _key = key;
            Params = new AirlaunchParams(SpaceCenterManagement.Instance.AirlaunchParams);
            if (IsSim)
            {
                // Start on the last used carrier if it can lift this vessel
                SimulationParams simParams = SpaceCenterManagement.Instance.SimulationParams;
                SimGrid.SetVessel(simParams.VesselMass, simParams.VesselSize);
                SimGrid.Select(GetSimCarriers(), Params.Carrier);
                Params.CarrierName = SimGrid.Selected?.name ?? string.Empty;
            }
            else
            {
                // Start from the carrier, speed and altitude chosen at prep time
                Params.CarrierName = Mount.airlaunchCarrier;
                Params.Velocity = Mount.airlaunchVelocity;
                Params.Altitude = Mount.airlaunchAltitude;
            }
            // Keep the last used distance
            if (Params.KscDistance <= 0)
                Params.KscDistance = Params.Carrier?.MaxKscDistance ?? 0d;

            return RefreshResult.Reset;
        }

        /// <summary>
        /// Simulations: the parameters use the carrier selected in <see cref="SimGrid"/>, and its release speed and
        /// altitude when they are numbers.
        /// </summary>
        public void ApplySimCarrier()
        {
            Params.CarrierName = SimGrid.Selected?.name ?? string.Empty;
            if (SimGrid.VelocityValid)
                Params.Velocity = SimGrid.Velocity;
            if (SimGrid.AltitudeValid)
                Params.Altitude = SimGrid.Altitude;
        }

        /// <summary>
        /// Drops the parameters, so that the next <see cref="Refresh"/> makes new ones.
        /// </summary>
        public void Clear()
        {
            Params = null;
        }

        /// <summary>
        /// Starts the airlaunch with <see cref="AirlaunchParams.PrepareLaunch"/>. A simulation launches with the carrier,
        /// speed and altitude <see cref="SimGrid"/> has now. Once the parameters are taken for a real launch they are
        /// dropped here.
        /// </summary>
        public AirlaunchParams.LaunchResult PrepareLaunch(out string errorMsg)
        {
            if (IsSim)
                ApplySimCarrier();
            AirlaunchParams.LaunchResult result = Params.PrepareLaunch(out errorMsg);
            if (result == AirlaunchParams.LaunchResult.ReadyForLaunch)
                Params = null;
            return result;
        }
    }

    /// <summary>
    /// The carriers that can and can't airlaunch the vessel in the hangar editor.
    /// </summary>
    public class AirlaunchCapabilityReport
    {
        private readonly List<AirlaunchTechLevel> _fitting = new List<AirlaunchTechLevel>();
        private readonly List<KeyValuePair<AirlaunchTechLevel, string>> _notFitting = new List<KeyValuePair<AirlaunchTechLevel, string>>();

        /// <summary>
        /// Tonnes.
        /// </summary>
        public double VesselMass { get; private set; }

        /// <summary>
        /// Metres: width, height, length.
        /// </summary>
        public Vector3 VesselSize { get; private set; }

        /// <summary>
        /// Listed carriers for real launches.
        /// </summary>
        public IReadOnlyList<AirlaunchTechLevel> Carriers { get; private set; }

        public IReadOnlyList<AirlaunchTechLevel> Fitting => _fitting;

        /// <summary>
        /// Listed carriers that can't lift the vessel, with the reason.
        /// </summary>
        public IReadOnlyList<KeyValuePair<AirlaunchTechLevel, string>> NotFitting => _notFitting;

        /// <summary>
        /// When no listed carrier can lift the vessel: the first carrier in the config that can, whatever its unlock
        /// state. Null when none can.
        /// </summary>
        public AirlaunchTechLevel NeededCarrier { get; private set; }

        /// <summary>
        /// The report applies to the vessel in the hangar editor only.
        /// </summary>
        public static VesselProject GetVessel()
        {
            VesselProject vessel = SpaceCenterManagement.Instance.EditorVessel;
            return vessel != null && EditorDriver.editorFacility == EditorFacility.SPH ? vessel : null;
        }

        public void Update(VesselProject vessel)
        {
            VesselMass = vessel.GetTotalMass();
            VesselSize = vessel.GetShipSize();
            Carriers = AirlaunchCarriers.GetListed(false);

            _fitting.Clear();
            _notFitting.Clear();
            foreach (AirlaunchTechLevel c in Carriers)
            {
                if (c.CanLaunchVessel(vessel, out string reason))
                    _fitting.Add(c);
                else
                    _notFitting.Add(new KeyValuePair<AirlaunchTechLevel, string>(c, reason));
            }

            NeededCarrier = _fitting.Count == 0 ? AirlaunchTechLevel.GetFirstFittingConfig(vessel) : null;
        }
    }
}
