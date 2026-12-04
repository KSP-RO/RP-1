using System;
using ROUtils.DataTypes;

namespace RP0
{
    public class AirlaunchParams : ConfigNodePersistenceBase, IConfigNode
    {
        [Persistent]
        public Guid KCTVesselId = Guid.Empty;
        [Persistent]
        public Guid KSPVesselId = Guid.Empty;
        [Persistent]
        public string CarrierName = string.Empty;
        [Persistent]
        public double Altitude;
        [Persistent]
        public double KscAzimuth = 90d;
        [Persistent]
        public double KscDistance;
        [Persistent]
        public double LaunchAzimuth = 270d;
        [Persistent]
        public double Velocity;

        public AirlaunchParams() { }
        public AirlaunchParams(AirlaunchParams src)
        {
            // Leave these empty
            //KCTVesselId = src.KCTVesselId;
            //KSPVesselId = src.KSPVesselId;

            CarrierName = src.CarrierName;
            Altitude = src.Altitude;
            KscAzimuth = src.KscAzimuth;
            LaunchAzimuth = src.LaunchAzimuth;
            KscDistance = src.KscDistance;
            Velocity = src.Velocity;
        }

        public enum LaunchResult { Invalid, SimAirlaunchStarted, ReadyForLaunch }

        public AirlaunchTechLevel Carrier => AirlaunchTechLevel.GetByName(CarrierName);

        /// <summary>
        /// Sets distance, altitude and velocity to the maximums of the carrier.
        /// </summary>
        public void ResetToMax()
        {
            AirlaunchTechLevel lvl = Carrier;
            if (lvl != null)
            {
                KscDistance = lvl.MaxKscDistance;
                Altitude = lvl.MaxAltitude;
                Velocity = lvl.MaxVelocity;
            }
        }

        /// <summary>
        /// Validates the parameters for the vessel being launched. In a simulation the airlaunch of the active vessel
        /// starts right away. Otherwise the parameters become the ones of the next launch, which the caller then starts.
        /// </summary>
        public LaunchResult PrepareLaunch(out string errorMsg)
        {
            bool isSim = SpaceCenterManagement.Instance.IsSimulatedFlight;
            KCTVesselId = isSim ? FlightGlobals.ActiveVessel.id : SpaceCenterManagement.Instance.LaunchedVessel.shipID;

            // Mass and size were checked when picking the carrier: at prep time, or in the sim carrier grid
            if (!Validate(out errorMsg))
                return LaunchResult.Invalid;

            if (isSim)
            {
                SpaceCenterManagement.Instance.StartCoroutine(AirlaunchUtils.DoAirlaunchRoutine(this, KCTVesselId, skipCountdown: true));
                return LaunchResult.SimAirlaunchStarted;
            }

            SpaceCenterManagement.Instance.AirlaunchParams = this;
            return LaunchResult.ReadyForLaunch;
        }

        /// <summary>
        /// Validates the release parameters against the selected carrier's envelope. Mass and size are checked when the carrier is picked.
        /// </summary>
        public bool Validate(out string errorMsg)
        {
            AirlaunchTechLevel lvl = Carrier;
            if (lvl == null)
            {
                errorMsg = "No carrier aircraft selected";
                return false;
            }

            double minKscDist = 0;

            if (KscAzimuth >= 360 || KscAzimuth < 0)
                errorMsg = "Invalid KSC azimuth";
            else if (LaunchAzimuth >= 360 || LaunchAzimuth < 0)
                errorMsg = "Invalid Launch azimuth";
            else if (Altitude > lvl.MaxAltitude || Altitude < lvl.MinAltitude)
                errorMsg = $"Altitude needs to be between {lvl.MinAltitude} and {lvl.MaxAltitude} m";
            else if (Velocity > lvl.MaxVelocity || Velocity < lvl.MinVelocity)
                errorMsg = $"Velocity needs to be between {lvl.MinVelocity} and {lvl.MaxVelocity} m/s";
            else if (KscDistance > lvl.MaxKscDistance || KscDistance < minKscDist)
                errorMsg = $"Distance from Space Center needs to be between {minKscDist / 1000:0.#} and {lvl.MaxKscDistance / 1000:0.#} km";
            else
                errorMsg = null;
            return errorMsg == null;
        }
    }
}
