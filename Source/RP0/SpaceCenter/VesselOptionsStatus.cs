namespace RP0
{
    /// <summary>
    /// Which actions the vessel options window offers for a vessel in integration or in storage.
    /// </summary>
    public class VesselOptionsStatus
    {
        public VesselProject Vessel { get; }

        /// <summary>
        /// The vessel has a rollout, rollback, recovery or airlaunch prep, running or done.
        /// </summary>
        public bool HasLCOperation { get; }

        /// <summary>
        /// The vessel's rollout, running or done. It can be turned into a rollback.
        /// </summary>
        public ReconRolloutProject Rollout { get; }

        private readonly bool _isRollingOut;
        private readonly bool _isRollingBack;

        /// <summary>
        /// Only planes choose their launch site. Rockets use whatever location is set for their pad.
        /// </summary>
        public bool CanSelectLaunchSite => Vessel.Type == ProjectType.SPH && !HasLCOperation;

        public bool CanScrap => !HasLCOperation;

        public bool CanEdit => !HasLCOperation;

        public bool CanWarpTo => !Vessel.IsFinished && Vessel.BuildRate > 0;

        public bool CanMoveToTop => !_isRollingOut && !_isRollingBack && !Vessel.IsFinished;

        public VesselOptionsStatus(VesselProject b)
        {
            Vessel = b;
            string launchSite = b.launchSite;

            if (launchSite == "LaunchPad")
            {
                if (b.launchSiteIndex >= 0 && b.launchSiteIndex < b.LC.LaunchPads.Count)
                    launchSite = b.LC.LaunchPads[b.launchSiteIndex].name;
                else
                    launchSite = b.LC.ActiveLPInstance.name;
            }
            string vpID = b.shipID.ToString();
            ReconRolloutProject rollout = b.LC.GetReconRollout(ReconRolloutProject.RolloutReconType.Rollout, launchSite);
            ReconRolloutProject rollback = rollout == null ? b.LC.GetReconRollout(ReconRolloutProject.RolloutReconType.Rollback, launchSite) : null;
            _isRollingOut = rollout != null && rollout.associatedID == vpID;
            _isRollingBack = rollback != null && rollback.associatedID == vpID;
            HasLCOperation = b.LC.Recon_Rollout.Exists(a => a.associatedID == vpID);
            Rollout = b.LC.Recon_Rollout.Find(rr => rr.RRType == ReconRolloutProject.RolloutReconType.Rollout && rr.associatedID == vpID);
        }
    }
}
