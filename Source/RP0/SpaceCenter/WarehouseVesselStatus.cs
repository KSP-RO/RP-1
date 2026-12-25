using System.Collections.Generic;
using UniLinq;

namespace RP0
{
    public enum WarehouseVesselState
    {
        InStorage,
        RollingOut,
        AtPad,
        RollingBack,
        Recovering,

        /// <summary>
        /// Mounting on the carrier plane or unmounting from it.
        /// </summary>
        AirlaunchPrep,

        /// <summary>
        /// Mounted on the carrier plane.
        /// </summary>
        AirlaunchReady
    }

    /// <summary>
    /// What the launch button of a vessel that is at a pad shows.
    /// </summary>
    public enum PadLaunchState { Ready, NoPad, RepairsRequired, Reconditioning }

    public static class PadLaunchStateExtensions
    {
        /// <summary>
        /// The launch can be tried: the pad is ready, or reconditioning, which the launch check reports with its time left.
        /// </summary>
        public static bool CanTryLaunch(this PadLaunchState s) => s == PadLaunchState.Ready || s == PadLaunchState.Reconditioning;
    }

    public enum RolloutResult
    {
        Started,

        /// <summary>
        /// Several pads are free. Nothing started; the player picks one for <see cref="WarehouseVesselStatus.RolloutToPad"/>.
        /// </summary>
        ChoosePad,

        FailedFacilityChecks,

        /// <summary>
        /// A vessel that was rolled out earlier still waits on the pad in the flight scene.
        /// </summary>
        PadOccupied,

        PadDestroyed,
        PadReconditioning,

        /// <summary>
        /// Other vessels roll out to, roll back from or stand on all pads.
        /// </summary>
        PadsBusy
    }

    public enum LaunchCheckResult { Ok, FailedFacilityChecks, PadReconditioning, RunwayDestroyed }

    public enum LaunchResult
    {
        Launched,

        /// <summary>
        /// The vessel can carry crew. The player assigns the crew, then the vessel launches.
        /// </summary>
        NeedsCrew,

        /// <summary>
        /// The vessel is mounted on the carrier plane. The player sets the airlaunch parameters.
        /// </summary>
        Airlaunch,

        /// <summary>
        /// Other vessels are at the launch site and must be cleared first.
        /// </summary>
        SiteOccupied
    }

    /// <summary>
    /// What a vessel in storage is doing, and its rollout and launch actions.
    /// Make a new one for each refresh: the rollout preview is the project the rollout adds, and the cheapest airlaunch
    /// carrier is looked up once.
    /// </summary>
    public class WarehouseVesselStatus
    {
        public VesselProject Vessel { get; }
        public LaunchComplex LC { get; }

        /// <summary>
        /// The vessel is stored at a launch complex that isn't the hangar of the active site.
        /// </summary>
        public bool IsPad { get; }

        /// <summary>
        /// For a pad LC, the name of the pad the vessel rolls out to. Otherwise the vessel's launch site.
        /// </summary>
        public string LaunchSite { get; }

        public ReconRolloutProject Rollout { get; }
        public ReconRolloutProject Rollback { get; }
        public ReconRolloutProject Recovery { get; }

        /// <summary>
        /// Another vessel that rolls out to this vessel's pad.
        /// </summary>
        public ReconRolloutProject OtherRolloutToPad { get; }

        /// <summary>
        /// The first LC operation of the vessel in the hangar, normally the airlaunch prep. Null at pad LCs.
        /// </summary>
        public ReconRolloutProject AirlaunchPrep { get; }

        public WarehouseVesselState State { get; }

        /// <summary>
        /// The project whose icon stands for the vessel: its rollout, rollback, recovery or airlaunch prep, else the vessel.
        /// </summary>
        public ISpaceCenterProject IconProject { get; }

        /// <summary>
        /// The vessel options are available. They aren't while the vessel is only being recovered,
        /// or while its launch complex is being built or modified.
        /// </summary>
        public bool HasOptions { get; }

        /// <summary>
        /// A free pad to roll out to. Only looked for at pad LCs, when the vessel isn't being recovered, rolled out
        /// or rolled back.
        /// </summary>
        public LCLaunchPad FreePad { get; }

        /// <summary>
        /// Free when a pad is free, else the best state among the pads. None when <see cref="FreePad"/> isn't looked for.
        /// </summary>
        public LaunchPadState PadState { get; }

        /// <summary>
        /// The rollout can be started, or its button tells why not.
        /// </summary>
        public bool ShowsRollout => PadState > LaunchPadState.Nonoperational;

        /// <summary>
        /// A rollback can be turned around unless the vessel or another one rolls out to the pad.
        /// </summary>
        public bool CanReverseRollback => Rollout == null && OtherRolloutToPad == null;

        public bool CanLaunchFromRunway => AirlaunchPrep == null || AirlaunchPrep.IsComplete();

        public bool CanPrepareAirlaunch => AirlaunchPrep == null && AirlaunchTechLevel.AnyTechResearched();

        private static bool InEditor => HighLogic.LoadedSceneIsEditor;
        private static bool InTrackingStation => HighLogic.LoadedScene == GameScenes.TRACKSTATION;

        /// <summary>
        /// The vessel's LC is operational and the vessel isn't being recovered: its row can offer an action.
        /// </summary>
        private bool CanAct => LC.IsOperational && Recovery == null;

        /// <summary>
        /// The row offers a rollout: a pad LC, the vessel in storage with a pad better than non-operational, outside the editor.
        /// </summary>
        public bool OffersRollout => CanAct && IsPad && ShowsRollout && !InEditor;

        /// <summary>
        /// A rollout would start: a pad is free and the vessel fits the LC. Otherwise <see cref="StartRollout"/> tells why not.
        /// </summary>
        public bool RolloutReady => PadState == LaunchPadState.Free && MeetsFacilityRequirements;

        /// <summary>
        /// The rollout runs and can be turned into a rollback.
        /// </summary>
        public bool OffersRolloutReversal => CanAct && IsPad && !InEditor && Rollback == null && Rollout != null && !Rollout.IsComplete();

        /// <summary>
        /// The rollback runs and can be turned back into a rollout.
        /// </summary>
        public bool OffersRollbackReversal => CanAct && IsPad && !InEditor && Rollback != null && !Rollback.IsComplete() && CanReverseRollback;

        /// <summary>
        /// The vessel is at its pad and the scene can launch it.
        /// </summary>
        public bool OffersPadLaunch => CanAct && IsPad && State == WarehouseVesselState.AtPad && !InEditor && !InTrackingStation;

        /// <summary>
        /// The vessel is at its pad and can be rolled back.
        /// </summary>
        public bool OffersRollbackFromPad => CanAct && IsPad && State == WarehouseVesselState.AtPad && !InEditor;

        /// <summary>
        /// The row offers the airlaunch prep: a hangar vessel without an LC operation, once a carrier tech is researched.
        /// </summary>
        public bool OffersAirlaunchPrep => CanAct && !IsPad && CanPrepareAirlaunch;

        /// <summary>
        /// The airlaunch prep window has a carrier for the vessel: a purchased one that can lift it, or one for sale.
        /// </summary>
        public bool CanOpenAirlaunchPrep => CheapestCarrier != null || CanBuyFittingCarrier;

        /// <summary>
        /// The vessel is being mounted, unmounted or is mounted: the prep can be turned around.
        /// </summary>
        public bool OffersAirlaunchPrepReversal => CanAct && !IsPad && AirlaunchPrep != null;

        /// <summary>
        /// The hangar vessel can launch from the runway in this scene.
        /// </summary>
        public bool OffersRunwayLaunch => CanAct && !IsPad && CanLaunchFromRunway && !InEditor && !InTrackingStation;

        private List<string> _failedFacilityChecks;
        private bool _meetsFacilityRequirements;
        private ReconRolloutProject _rolloutPreview;
        private ReconRolloutProject _airlaunchPrepPreview;
        private bool _cheapestCarrierFound;
        private AirlaunchTechLevel _cheapestCarrier;

        /// <summary>
        /// Cheapest purchased carrier that can lift the vessel, out of the listed ones. The build list shows the prep
        /// cost and time for it. Null when none can.
        /// </summary>
        public AirlaunchTechLevel CheapestCarrier
        {
            get
            {
                if (!_cheapestCarrierFound)
                {
                    _cheapestCarrier = AirlaunchCarriers.GetCheapestFitting(Vessel);
                    _cheapestCarrierFound = true;
                }
                return _cheapestCarrier;
            }
        }

        /// <summary>
        /// A carrier that can lift the vessel is researched but not bought yet.
        /// </summary>
        public bool CanBuyFittingCarrier => AirlaunchTechLevel.GetPurchasable().Any(c => c.CheckFit(Vessel) == AirlaunchTechLevel.FitResult.Fits);

        /// <summary>
        /// First carrier in the config that can lift the vessel, whatever its unlock state. Null when none can.
        /// </summary>
        public AirlaunchTechLevel NeededCarrier => AirlaunchTechLevel.GetFirstFittingConfig(Vessel);

        /// <summary>
        /// Whether the vessel fits the launch complex it is stored at.
        /// </summary>
        public bool MeetsFacilityRequirements
        {
            get
            {
                CheckFacilityRequirements();
                return _meetsFacilityRequirements;
            }
        }

        public List<string> FailedFacilityChecks
        {
            get
            {
                CheckFacilityRequirements();
                return _failedFacilityChecks;
            }
        }

        /// <summary>
        /// The rollout that <see cref="StartRollout"/> adds, for its cost and time.
        /// </summary>
        public ReconRolloutProject RolloutPreview => _rolloutPreview ?? (_rolloutPreview = new ReconRolloutProject(Vessel, ReconRolloutProject.RolloutReconType.Rollout, Vessel.shipID.ToString(), LaunchSite));

        /// <summary>
        /// Cost of the rollout after modifiers.
        /// </summary>
        public double RolloutCost => -CurrencyUtils.Funds(TransactionReasonsRP0.RocketRollout, -RolloutPreview.cost);

        /// <summary>
        /// The airlaunch prep on <see cref="CheapestCarrier"/>, for its cost and time.
        /// </summary>
        public ReconRolloutProject AirlaunchPrepPreview => _airlaunchPrepPreview ?? (_airlaunchPrepPreview = new ReconRolloutProject(Vessel, ReconRolloutProject.RolloutReconType.AirlaunchMount, Vessel.shipID.ToString(), carrier: CheapestCarrier));

        /// <summary>
        /// Cost of the airlaunch prep after modifiers.
        /// </summary>
        public double AirlaunchPrepCost => -CurrencyUtils.Funds(TransactionReasonsRP0.AirLaunchRollout, -AirlaunchPrepPreview.cost);

        public WarehouseVesselStatus(VesselProject b)
        {
            Vessel = b;
            LaunchComplex vesselLC = b.LC;
            LC = vesselLC;
            bool isPad = vesselLC != SpaceCenterManagement.Instance.ActiveSC.Hangar;
            IsPad = isPad;

            string launchSite = b.launchSite;
            if (launchSite == "LaunchPad" && isPad)
            {
                if (b.launchSiteIndex >= 0 && b.launchSiteIndex < b.LC.LaunchPads.Count)
                    launchSite = b.LC.LaunchPads[b.launchSiteIndex].name;
                else
                    launchSite = b.LC.ActiveLPInstance.name;
            }
            LaunchSite = launchSite;

            ReconRolloutProject rollout = null, rollback = null, recovery = null, padRollout = null;
            string vpID = b.shipID.ToString();
            foreach (var rr in vesselLC.Recon_Rollout)
            {
                if (rr.associatedID == vpID)
                {
                    switch (rr.RRType)
                    {
                        case ReconRolloutProject.RolloutReconType.Recovery: recovery = rr; break;
                        case ReconRolloutProject.RolloutReconType.Rollback: rollback = rr; break;
                        case ReconRolloutProject.RolloutReconType.Rollout: rollout = rr; break;
                        // any other type is wrong
                    }
                }
                else if (isPad && rr.RRType == ReconRolloutProject.RolloutReconType.Rollout && rr.launchPadID == launchSite)
                    padRollout = rr;    // something else is being rolled out to this launchsite
            }
            ReconRolloutProject airlaunchPrep = !isPad ? vesselLC.Recon_Rollout.FirstOrDefault(r => r.associatedID == vpID) : null;
            Rollout = rollout;
            Rollback = rollback;
            Recovery = recovery;
            OtherRolloutToPad = padRollout;
            AirlaunchPrep = airlaunchPrep;

            ISpaceCenterProject typeIcon = rollout ?? rollback ?? recovery ?? null;
            typeIcon = typeIcon ?? airlaunchPrep;
            typeIcon = typeIcon ?? b;
            IconProject = typeIcon;

            // A recovery hides the options unless the vessel also rolls out, or rolls back from a pad.
            bool recovering = recovery != null;
            if (isPad && rollback != null)
                recovering = false;
            if (rollout != null)
                recovering = false;
            HasOptions = b.LC.IsOperational && !recovering;

            WarehouseVesselState state = WarehouseVesselState.InStorage;
            if (rollout != null)
                state = rollout.IsComplete() ? WarehouseVesselState.AtPad : WarehouseVesselState.RollingOut;
            else if (rollback != null)
                state = WarehouseVesselState.RollingBack;
            else if (recovery != null)
                state = WarehouseVesselState.Recovering;
            else if (airlaunchPrep != null)
                state = airlaunchPrep.IsComplete() ? WarehouseVesselState.AirlaunchReady : WarehouseVesselState.AirlaunchPrep;
            State = state;

            PadState = LaunchPadState.None;
            if (isPad && recovery == null && rollout == null && rollback == null)
            {
                FreePad = vesselLC.LaunchPads.Find(lp => lp.State == LaunchPadState.Free);
                PadState = FreePad != null ? LaunchPadState.Free : vesselLC.GetBestLaunchPadState();
            }
        }

        private void CheckFacilityRequirements()
        {
            if (_failedFacilityChecks != null)
                return;

            _failedFacilityChecks = new List<string>();
            _meetsFacilityRequirements = Vessel.MeetsFacilityRequirements(_failedFacilityChecks);
        }

        /// <summary>
        /// Starts the rollout to the free pad. When several pads are free, it starts nothing and gives them in freePads.
        /// </summary>
        /// <param name="waitingVessel">For PadOccupied, the vessel that waits on the pad</param>
        public RolloutResult StartRollout(out List<LCLaunchPad> freePads, out Vessel waitingVessel)
        {
            freePads = null;
            waitingVessel = null;
            if (FreePad != null && PadState == LaunchPadState.Free)
            {
                bool meetsChecks = FailedFacilityChecks == null || FailedFacilityChecks.Count == 0;
                if (!meetsChecks)
                    return RolloutResult.FailedFacilityChecks;

                freePads = LC.LaunchPads.FindAll(lp => lp.State == LaunchPadState.Free);
                if (freePads != null && freePads.Count > 1)
                    return RolloutResult.ChoosePad;

                return RolloutToPad(FreePad, out waitingVessel);
            }

            if (PadState == LaunchPadState.Destroyed)
                return RolloutResult.PadDestroyed;

            if (PadState == LaunchPadState.Reconditioning)
                return RolloutResult.PadReconditioning;

            return RolloutResult.PadsBusy;
        }

        /// <summary>
        /// Starts the rollout to the given pad, unless a vessel that was rolled out earlier still waits on it.
        /// </summary>
        public RolloutResult RolloutToPad(LCLaunchPad pad, out Vessel waitingVessel)
        {
            if (pad.HasVesselWaitingToBeLaunched(out waitingVessel))
                return RolloutResult.PadOccupied;

            Vessel.launchSiteIndex = LC.LaunchPads.IndexOf(pad);
            RolloutPreview.launchPadID = pad.name;
            LC.Recon_Rollout.Add(RolloutPreview);
            return RolloutResult.Started;
        }

        /// <summary>
        /// For a vessel at a pad: whether the pad it was rolled out to is there and usable.
        /// </summary>
        /// <param name="pad">The pad the vessel was rolled out to. Null when that pad is gone.</param>
        public PadLaunchState GetPadLaunchState(out LCLaunchPad pad)
        {
            pad = LC.LaunchPads.Find(lp => lp.name == Rollout.launchPadID);
            bool operational = pad != null && !pad.IsDestroyed && pad.isOperational;
            if (!operational)
                return pad == null ? PadLaunchState.NoPad : PadLaunchState.RepairsRequired;

            if (KCTUtilities.ReconditioningActive(LC, Rollout.launchPadID))
                return PadLaunchState.Reconditioning;

            return PadLaunchState.Ready;
        }

        /// <summary>
        /// Makes the vessel's pad the active pad of its launch complex, then checks that the vessel can launch.
        /// </summary>
        /// <param name="failedChecks">For FailedFacilityChecks, why the vessel doesn't fit the launch complex</param>
        /// <param name="reconditioning">For PadReconditioning, the reconditioning of the pad</param>
        public LaunchCheckResult PrepareRocketLaunch(LCLaunchPad pad, out List<string> failedChecks, out ReconRolloutProject reconditioning)
        {
            reconditioning = null;
            LaunchComplex vesselLC = pad.LC;
            if (Vessel.launchSiteIndex >= 0)
            {
                vesselLC.SwitchLaunchPad(Vessel.launchSiteIndex);
            }
            Vessel.launchSiteIndex = vesselLC.ActiveLaunchPadIndex;

            failedChecks = new List<string>();
            if (!Vessel.MeetsFacilityRequirements(failedChecks))
                return LaunchCheckResult.FailedFacilityChecks;

            if (vesselLC.GetReconditioning(LaunchSite) is ReconRolloutProject recon)
            {
                reconditioning = recon;
                return LaunchCheckResult.PadReconditioning;
            }

            return LaunchCheckResult.Ok;
        }

        /// <summary>
        /// Launches the vessel from the pad, after <see cref="PrepareRocketLaunch"/> passed.
        /// A vessel that can carry crew isn't launched yet, the crew is assigned first.
        /// </summary>
        public LaunchResult LaunchFromPad(LCLaunchPad pad)
        {
            SpaceCenterManagement.Instance.LaunchedVessel = Vessel;
            if (!IsLaunchSiteClear(pad.launchSiteName))
                return LaunchResult.SiteOccupied;

            if (Vessel.IsCrewable())
                return LaunchResult.NeedsCrew;

            Vessel.Launch();
            return LaunchResult.Launched;
        }

        /// <param name="failedChecks">For FailedFacilityChecks, why the vessel doesn't fit the hangar</param>
        public LaunchCheckResult CheckRunwayLaunch(out List<string> failedChecks)
        {
            failedChecks = new List<string>();
            if (!Vessel.MeetsFacilityRequirements(failedChecks))
                return LaunchCheckResult.FailedFacilityChecks;

            if (!KCTUtilities.IsLaunchFacilityIntact(ProjectType.SPH))
                return LaunchCheckResult.RunwayDestroyed;

            return LaunchCheckResult.Ok;
        }

        /// <summary>
        /// Launches the vessel from the runway, after <see cref="CheckRunwayLaunch"/> passed.
        /// An airlaunch, or a vessel that can carry crew, isn't launched yet: the player sets it up first.
        /// </summary>
        public LaunchResult LaunchFromRunway()
        {
            SpaceCenterManagement.Instance.LaunchedVessel = Vessel;

            // A regular runway launch: drop any airlaunch that was configured earlier but never performed
            // (e.g. crew selection cancelled, then the vessel was unmounted), otherwise it would be applied on flight ready.
            if (AirlaunchPrep == null)
                SpaceCenterManagement.Instance.AirlaunchParams.KCTVesselId = System.Guid.Empty;

            if (!IsLaunchSiteClear("Runway"))
                return LaunchResult.SiteOccupied;

            if (AirlaunchPrep != null)
                return LaunchResult.Airlaunch;

            if (Vessel.IsCrewable())
                return LaunchResult.NeedsCrew;

            Vessel.Launch();
            return LaunchResult.Launched;
        }

        private static bool IsLaunchSiteClear(string launchSiteName)
        {
            return ShipConstruction.FindVesselsLandedAt(HighLogic.CurrentGame.flightState, launchSiteName).Count == 0;
        }
    }
}
