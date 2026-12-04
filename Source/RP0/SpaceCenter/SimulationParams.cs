using UniLinq;
using ROUtils.DataTypes;

namespace RP0
{
    public enum SimOrbitMode { Circular, Elliptical, Hyperbolic }

    public class SimulationParams : ConfigNodePersistenceBase, IConfigNode
    {
        public CelestialBody SimulationBody
        {
            get
            {
                if (_simulationBody == null)
                {
                    if (simulationBodyName != null && simulationBodyName != string.Empty)
                        _simulationBody = FlightGlobals.Bodies.FirstOrDefault(b => b.bodyName == simulationBodyName);
                }
                return _simulationBody;
            }
            set
            {
                _simulationBody = value;
                simulationBodyName = value.bodyName;
            }
        }

        private CelestialBody _simulationBody = null;

        [Persistent]
        private string simulationBodyName = string.Empty;

        public CelestialBody SimOriginBody
        {
            get
            {
                if (_simOriginBody == null && !string.IsNullOrEmpty(simOriginBodyName))
                    _simOriginBody = FlightGlobals.Bodies.FirstOrDefault(b => b.bodyName == simOriginBodyName);
                return _simOriginBody;
            }
            set
            {
                _simOriginBody = value;
                simOriginBodyName = value == null ? string.Empty : value.bodyName;
            }
        }

        private CelestialBody _simOriginBody = null;

        [Persistent]
        private string simOriginBodyName = string.Empty;

        [Persistent]
        public bool SimulateInOrbit, DisableFailures;
        public bool IsVesselMoved;
        [Persistent]
        public double SimulationUT, SimOrbitAltitude, SimOrbitPe, SimOrbitAp, SimInclination, SimLAN, SimMNA, SimArgPe;
        [Persistent]
        public int DelayMoveSeconds;

        [Persistent]
        public SimOrbitMode SimOrbitMode = SimOrbitMode.Circular;

        // Hyperbolic-approach parameters.
        // SimHyperbolicInsertionDV: Insertion ΔV at the target body (m/s), as reported by a transfer
        //   window planner. Internally translated to v∞ using the periapsis altitude.
        // SimHyperbolicPeAlt: periapsis altitude above the target body, in meters.
        // SimHypTimeToPe: seconds before periapsis at which the vessel is placed on the approach.
        // SimHypTransferTime: heliocentric transfer duration (seconds) from the origin body to the
        //   target. Departure UT = arrival UT − this; used to Lambert-solve the arrival v∞ direction,
        //   which orients the approach hyperbola. Arrival UT is the sim's SimulationUT.
        [Persistent]
        public double SimHyperbolicInsertionDV, SimHyperbolicPeAlt, SimHypTimeToPe, SimHypTransferTime;

        // Autostage: -1 disables. Otherwise shed (decouple) every stage above SimAutostageTarget at sim start.
        [Persistent]
        public int SimAutostageTarget = -1;

        // RealAntennas ground station tech level. -1 uses the level from the current Tracking Station.
        [Persistent]
        public int SimGroundStationTechLevel = -1;

        [Persistent]
        public double VesselMass; // tons
        [Persistent]
        public UnityEngine.Vector3 VesselSize; // size of sim vessel in editor

        public void Reset()
        {
            IsVesselMoved = false;
        }

        /// <summary>
        /// Sets whether the sim starts in orbit. A sim at a body other than Home always starts in orbit.
        /// </summary>
        public void SetStartInOrbit(bool startInOrbit)
        {
            bool prev = SimulateInOrbit;
            SimulateInOrbit = startInOrbit;
            if (prev && !SimulateInOrbit)
            {
                // "Start in orbit" can only be turned off for a pad start at Home. A non-Home target or a
                // hyperbolic approach both require being in orbit, so reset those to a Home circular start.
                SimulationBody = Planetarium.fetch.Home;
                SimOrbitMode = SimOrbitMode.Circular;
            }
            else if (SimulationBody != Planetarium.fetch.Home)
            {
                // A non-Home body always implies starting in orbit (there's no pad to launch from there).
                SimulateInOrbit = true;
            }
        }

        /// <summary>
        /// A sim at a body other than Home, or on a hyperbolic approach, starts in orbit. Sets SimulateInOrbit for those.
        /// </summary>
        /// <returns>Whether the sim starts in orbit</returns>
        public bool UpdateStartInOrbit()
        {
            if (SimulationBody != Planetarium.fetch.Home || SimulateInOrbit || SimOrbitMode == SimOrbitMode.Hyperbolic)
            {
                SimulateInOrbit = true;
                return true;
            }
            return false;
        }

        /// <summary>
        /// The ground station tech level the sim uses: the chosen one, or the one the Tracking Station gives.
        /// </summary>
        public int GroundStationTechLevel => SimGroundStationTechLevel < 0 ? KCTUtilities.GetRAGroundStationTechLevelFromFacility() : SimGroundStationTechLevel;

        /// <summary>
        /// Whether the sim uses the ground station tech level the Tracking Station gives.
        /// </summary>
        public bool IsGroundStationTechLevelFromFacility => SimGroundStationTechLevel < 0;

        /// <summary>
        /// Sets the ground station tech level for the sim, clamped to the RealAntennas levels.
        /// The level the Tracking Station gives is stored as -1.
        /// </summary>
        public void SetGroundStationTechLevel(int techLevel)
        {
            int curLevel = KCTUtilities.GetRAGroundStationTechLevelFromFacility();
            techLevel = UnityEngine.Mathf.Clamp(techLevel, 0, RealAntennas.RACommNetScenario.MaxTL);
            SimGroundStationTechLevel = techLevel == curLevel ? -1 : techLevel;
        }
    }
}
