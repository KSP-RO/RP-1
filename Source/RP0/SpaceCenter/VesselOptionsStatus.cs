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

        /// <summary>
        /// The options are available. They aren't for a stored vessel that is only being recovered, or whose launch
        /// complex is being built or modified.
        /// </summary>
        public bool HasOptions { get; }

        private readonly bool _isRollingOut;
        private readonly bool _isRollingBack;

        private static bool InEditor => HighLogic.LoadedSceneIsEditor;

        /// <summary>
        /// Only planes choose their launch site. Rockets use whatever location is set for their pad.
        /// Not in the editor: listing the launch sites switches the editor's facility.
        /// </summary>
        public bool CanSelectLaunchSite => HasOptions && Vessel.Type == ProjectType.SPH && !HasLCOperation && !InEditor;

        public bool CanScrap => HasOptions && !HasLCOperation;

        /// <summary>
        /// Not in the editor: editing a vessel loads it into an editor.
        /// </summary>
        public bool CanEdit => HasOptions && !HasLCOperation && !InEditor;

        public bool CanRename => HasOptions;

        public bool CanDuplicate => HasOptions;

        public bool CanAddToPlans => HasOptions;

        public bool CanWarpTo => HasOptions && !Vessel.IsFinished && Vessel.BuildRate > 0 && !InEditor;

        public bool CanMoveToTop => HasOptions && !_isRollingOut && !_isRollingBack && !Vessel.IsFinished;

        public VesselOptionsStatus(VesselProject b)
        {
            Vessel = b;
            HasOptions = !b.IsFinished || new WarehouseVesselStatus(b).HasOptions;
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
