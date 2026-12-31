using System;
using System.Collections.Generic;
using UnityEngine;

namespace RP0.Programs
{
    /// <summary>
    /// A real small body that exists while its program is active. Only asteroids are supported so far. Defined by SPACEOBJECT nodes in RP0_PROGRAM.
    /// </summary>
    public class ProgramSpaceObject
    {
        private const string PartName = "PotatoRoid";
        private const double EpochJD = 2433647.5; // UT 0 = 1951-01-01 00:00 in both RSS and Sol
        private const double Obliquity = 23.4392911; // J2000 ecliptic to ICRF
        private const double SecPerDay = 86400d;
        private const double SecPerYear = 365.25d * SecPerDay;
        private const double KeepDistance = 100000d;

        [Persistent]
        public string name;

        /// <summary>
        /// Fixes the shape and identifies the object. Must be unique and above 100,000,000, the highest seed stock picks.
        /// </summary>
        [Persistent]
        public int seed;

        /// <summary>
        /// In meters
        /// </summary>
        [Persistent]
        public float diameter;

        [Persistent]
        public UntrackedObjectClass sizeClass = UntrackedObjectClass.E;

        // Heliocentric J2000 ecliptic elements, one set per Earth flyby, oldest first:
        // epoch (JD), SMA (km), eccentricity, inclination, LAN, argument of periapsis, mean anomaly (degrees)
        private readonly List<double[]> _orbits = new List<double[]>();

        public ProgramSpaceObject(ConfigNode node)
        {
            ConfigNode.LoadObjectFromConfig(this, node);
            foreach (string s in node.GetValues("orbit"))
            {
                string[] parts = s.Split(',');
                var elements = new double[7];
                bool valid = parts.Length == elements.Length;
                for (int i = 0; valid && i < elements.Length; ++i)
                    valid = double.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out elements[i]);

                if (valid)
                    _orbits.Add(elements);
                else
                    RP0Debug.LogError($"Invalid orbit for program space object {name}: {s}");
            }
        }

        public static ProgramSpaceObject Find(int seed)
        {
            if (ProgramHandler.Programs == null)
                return null;

            foreach (Program p in ProgramHandler.Programs)
            {
                foreach (ProgramSpaceObject a in p.spaceObjects)
                {
                    if (a.seed == seed)
                        return a;
                }
            }
            return null;
        }

        public void Spawn()
        {
            if (_orbits.Count == 0 || FindVessel() != null)
                return;

            ConfigNode partNode = ProtoVessel.CreatePartNode(PartName, ShipConstruction.GetUniqueFlightID(HighLogic.CurrentGame.flightState));
            ConfigNode moduleNode = partNode.AddNode("MODULE");
            moduleNode.AddValue("name", nameof(ModuleAsteroid));
            moduleNode.AddValue("isEnabled", true);
            moduleNode.AddValue("seed", seed);
            moduleNode.AddValue("AsteroidName", name);

            ConfigNode vesselNode = ProtoVessel.CreateVesselNode(name, VesselType.SpaceObject, GetOrbit(), 0, new[] { partNode },
                new ConfigNode("ACTIONGROUPS"),
                ProtoVessel.CreateDiscoveryNode(DiscoveryLevels.Unowned, sizeClass, double.PositiveInfinity, double.PositiveInfinity));

            ProtoVessel pv = HighLogic.CurrentGame.AddVessel(vesselNode);
            GameEvents.onAsteroidSpawned.Fire(pv.vesselRef);
            RP0Debug.Log($"Spawned program space object {name}");
        }

        /// <summary>
        /// Removes the object unless something is attached to it or close by.
        /// </summary>
        public void Remove()
        {
            Vessel v = FindVessel();
            if (v == null)
                return;

            if (v.protoVessel.protoPartSnapshots.Count > 1 || HasVisitor(v))
            {
                RP0Debug.Log($"Keeping program space object {name} since it is in use");
                return;
            }

            v.Die();
            RP0Debug.Log($"Removed program space object {name}");
        }

        /// <summary>
        /// Finds a program space object within the given distance of the vessel, or captured by it.
        /// </summary>
        public static ProgramSpaceObject FindNear(Vessel vessel, double distance, int excludedSeed = 0)
        {
            Vector3d pos = vessel.GetWorldPos3D();
            foreach (Vessel v in FlightGlobals.Vessels)
            {
                if (v != vessel && (v.GetWorldPos3D() - pos).sqrMagnitude > distance * distance)
                    continue;

                foreach (int s in GetSeeds(v))
                {
                    ProgramSpaceObject a = s == excludedSeed ? null : Find(s);
                    if (a != null)
                        return a;
                }
            }
            return null;
        }

        private Vessel FindVessel() => FlightGlobals.Vessels.Find(v => GetSeeds(v).Contains(seed));

        private static List<int> GetSeeds(Vessel v)
        {
            var seeds = new List<int>();
            if (v.loaded)
            {
                foreach (ModuleAsteroid m in v.FindPartModulesImplementing<ModuleAsteroid>())
                    seeds.Add(m.seed);
            }
            else if (v.protoVessel != null)
            {
                foreach (ProtoPartSnapshot pps in v.protoVessel.protoPartSnapshots)
                {
                    int s = 0;
                    if (pps.partName == PartName && pps.FindModule(nameof(ModuleAsteroid)) is ProtoPartModuleSnapshot m && m.moduleValues.TryGetValue("seed", ref s))
                        seeds.Add(s);
                }
            }
            return seeds;
        }

        private static bool HasVisitor(Vessel spaceObject)
        {
            Vector3d pos = spaceObject.GetWorldPos3D();
            foreach (Vessel v in FlightGlobals.Vessels)
            {
                if (v == spaceObject || v.vesselType <= VesselType.Unknown)
                    continue;

                if ((v.GetWorldPos3D() - pos).sqrMagnitude < KeepDistance * KeepDistance)
                    return true;
            }
            return false;
        }

        private Orbit GetOrbit()
        {
            // Elements are 180 days before a flyby. Use the first flyby at least a year away, which leaves time to prepare.
            double minEpochUT = Planetarium.GetUniversalTime() + SecPerYear - 180d * SecPerDay;
            double[] el = _orbits.Find(o => (o[0] - EpochJD) * SecPerDay >= minEpochUT) ?? _orbits[_orbits.Count - 1];

            CelestialBody home = FlightGlobals.GetHomeBody();
            double inc = el[3], lan = el[4], argPe = el[5];
            // RSS (and Sol if set to ICRF) use Earth's equator as the reference plane instead of the ecliptic
            if (home.orbit.inclination > 10d)
                EclipticToEquatorial(ref inc, ref lan, ref argPe);

            return new Orbit(inc, el[2], el[1] * 1000d, lan, argPe, el[6] * UtilMath.Deg2Rad, (el[0] - EpochJD) * SecPerDay, home.orbit.referenceBody);
        }

        public static void EclipticToEquatorial(ref double inc, ref double lan, ref double argPe)
        {
            double i = inc * UtilMath.Deg2Rad, l = lan * UtilMath.Deg2Rad, w = argPe * UtilMath.Deg2Rad;
            var normal = new Vector3d(Math.Sin(i) * Math.Sin(l), -Math.Sin(i) * Math.Cos(l), Math.Cos(i));
            var periapsis = new Vector3d(
                Math.Cos(l) * Math.Cos(w) - Math.Sin(l) * Math.Sin(w) * Math.Cos(i),
                Math.Sin(l) * Math.Cos(w) + Math.Cos(l) * Math.Sin(w) * Math.Cos(i),
                Math.Sin(w) * Math.Sin(i));

            normal = RotateX(normal);
            periapsis = RotateX(periapsis);

            var node = new Vector3d(-normal.y, normal.x, 0d).normalized;
            inc = Math.Acos(normal.z) * UtilMath.Rad2Deg;
            lan = Wrap(Math.Atan2(node.y, node.x) * UtilMath.Rad2Deg);
            argPe = Wrap(Math.Atan2(Vector3d.Dot(Vector3d.Cross(node, periapsis), normal), Vector3d.Dot(node, periapsis)) * UtilMath.Rad2Deg);
        }

        private static Vector3d RotateX(Vector3d v)
        {
            double c = Math.Cos(Obliquity * UtilMath.Deg2Rad), s = Math.Sin(Obliquity * UtilMath.Deg2Rad);
            return new Vector3d(v.x, v.y * c - v.z * s, v.y * s + v.z * c);
        }

        private static double Wrap(double deg) => deg < 0d ? deg + 360d : deg;
    }
}
