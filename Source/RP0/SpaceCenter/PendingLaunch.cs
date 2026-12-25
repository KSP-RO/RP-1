using System.Collections.Generic;

namespace RP0
{
    /// <summary>
    /// The vessel the player chose to launch (SpaceCenterManagement.LaunchedVessel), before it actually launches.
    /// </summary>
    public static class PendingLaunch
    {
        /// <summary>
        /// Recovers every vessel landed at the launch site, so that the launch can go ahead.
        /// </summary>
        public static void ClearLaunchSite(string launchSite)
        {
            List<ProtoVessel> list = ShipConstruction.FindVesselsLandedAt(HighLogic.CurrentGame.flightState, launchSite);
            foreach (ProtoVessel pv in list)
                ShipConstruction.RecoverVesselFromFlight(pv, HighLogic.CurrentGame.flightState);
        }

        /// <summary>
        /// The names of the vessels landed at the launch site.
        /// </summary>
        public static List<string> VesselsAt(string launchSite)
        {
            var names = new List<string>();
            foreach (ProtoVessel pv in ShipConstruction.FindVesselsLandedAt(HighLogic.CurrentGame.flightState, launchSite))
                names.Add(pv.vesselName);
            return names;
        }

        /// <summary>
        /// Drops the vessel chosen for launch.
        /// </summary>
        public static void Cancel()
        {
            SpaceCenterManagement.Instance.LaunchedVessel = new VesselProject();
        }
    }
}
