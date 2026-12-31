using ContractConfigurator.Parameters;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContractConfigurator.RP0
{
    public enum LandingLocation
    {
        Anywhere,
        /// <summary>Where the vessel was launched.</summary>
        LaunchPad,
        Runway,
        /// <summary>At a set distance from the launch pad, in any direction.</summary>
        Downrange,
        /// <summary>At a latitude and longitude on the target body.</summary>
        Coordinates
    }

    public enum ParachuteRule
    {
        Allowed,
        Required,
        Forbidden
    }

    /// <summary>
    /// Parameter for checking where and how a vessel lands.
    /// </summary>
    public class PrecisionLanding : VesselParameter
    {
        internal const float DEFAULT_UPDATE_FREQUENCY = 0.5f;
        // The speed changes quickly just before touchdown
        private const float WatchInterval = 0.1f;

        // Limits are not checked if they are 0
        [Persistent] public LandingLocation location;
        [Persistent] public double latitude;
        [Persistent] public double longitude;
        [Persistent] public double distance;
        [Persistent] public double tolerance;
        [Persistent] public bool propulsive;
        [Persistent] public ParachuteRule parachutes;
        [Persistent] public double maxSpeed;
        [Persistent] public double maxDescentAngle;
        [Persistent] public float updateFrequency = DEFAULT_UPDATE_FREQUENCY;

        protected uint launchID;
        [Persistent] protected double padLatitude;
        [Persistent] protected double padLongitude;

        protected readonly Dictionary<Guid, Landing> landings = new Dictionary<Guid, Landing>();
        private readonly Dictionary<Guid, LandingWatcher> watchers = new Dictionary<Guid, LandingWatcher>();
        private float lastWatch;
        private float lastUpdate;

        public PrecisionLanding() : this(null)
        {
        }

        public PrecisionLanding(string title) : base(title)
        {
        }

        protected virtual string TitleStart => "Land";

        protected virtual IEnumerable<Vessel> WatchedVessels => new[] { FlightGlobals.ActiveVessel };

        private CelestialBody Body => location == LandingLocation.Anywhere || location == LandingLocation.Coordinates ? targetBody : FlightGlobals.GetHomeBody();

        protected override void OnParameterSave(ConfigNode node)
        {
            base.OnParameterSave(node);

            ConfigNode.CreateConfigFromObject(this, node);
            node.AddValue("launchID", launchID);
            if (targetBody != null) node.AddValue("targetBody", targetBody.name);
            foreach (KeyValuePair<Guid, Landing> kvp in landings)
            {
                ConfigNode landingNode = node.AddNode("LANDING");
                landingNode.AddValue("vessel", kvp.Key);
                ConfigNode.CreateConfigFromObject(kvp.Value, landingNode);
            }
        }

        protected override void OnParameterLoad(ConfigNode node)
        {
            base.OnParameterLoad(node);

            ConfigNode.LoadObjectFromConfig(this, node);
            launchID = ConfigNodeUtil.ParseValue<uint>(node, "launchID", 0u);
            targetBody = ConfigNodeUtil.ParseValue<CelestialBody>(node, "targetBody", null);
            foreach (ConfigNode landingNode in node.GetNodes("LANDING"))
            {
                var landing = new Landing();
                ConfigNode.LoadObjectFromConfig(landing, landingNode);
                landings[new Guid(landingNode.GetValue("vessel"))] = landing;
            }
        }

        protected override void OnUpdate()
        {
            base.OnUpdate();
            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null) return;

            if (Time.fixedTime - lastWatch > WatchInterval)
            {
                lastWatch = Time.fixedTime;
                foreach (Vessel v in WatchedVessels) Watch(v);
            }

            if (Time.fixedTime - lastUpdate > updateFrequency)
            {
                lastUpdate = Time.fixedTime;
                CheckVessel(FlightGlobals.ActiveVessel);

                // Force a call to GetTitle to update the contracts app
                GetTitle();
            }
        }

        protected virtual void Watch(Vessel vessel)
        {
            if (vessel.situation == Vessel.Situations.PRELAUNCH)
            {
                if (vessel.isActiveVessel) OnPrelaunch(vessel);
                return;
            }

            if (!watchers.TryGetValue(vessel.id, out LandingWatcher watcher))
            {
                watcher = new LandingWatcher();
                watchers[vessel.id] = watcher;
            }

            Landing landing = watcher.Update(vessel);
            if (landing != null && (Body == null || vessel.mainBody == Body)) OnLanded(vessel, landing);
            if (watcher.HasTakenOff(Planetarium.GetUniversalTime())) landings.Remove(vessel.id);
        }

        protected virtual void OnPrelaunch(Vessel vessel)
        {
            launchID = GetLaunchID(vessel);
            padLatitude = vessel.latitude;
            padLongitude = vessel.longitude;
        }

        protected virtual void OnLanded(Vessel vessel, Landing landing)
        {
            landings[vessel.id] = landing;
        }

        /// <summary>
        /// Whether this vessel meets the parameter condition.
        /// </summary>
        /// <param name="vessel">The vessel to check</param>
        /// <returns>Whether the vessel meets the condition</returns>
        protected override bool VesselMeetsCondition(Vessel vessel)
        {
            return landings.TryGetValue(vessel.id, out Landing landing) && IsAccepted(landing) &&
                   (!UsesLaunchPad || GetLaunchID(vessel) == launchID);
        }

        protected bool IsAccepted(Landing landing)
        {
            return IsInPlace(landing) &&
                   (!propulsive || landing.underPower && landing.isUpright) &&
                   (parachutes == ParachuteRule.Allowed || landing.hasParachutes == (parachutes == ParachuteRule.Required)) &&
                   (maxSpeed == 0 || landing.speed <= maxSpeed) &&
                   (maxDescentAngle == 0 || landing.descentAngle <= maxDescentAngle);
        }

        private bool IsInPlace(Landing landing)
        {
            switch (location)
            {
                case LandingLocation.Anywhere:
                    return true;
                case LandingLocation.Runway:
                    return landing.onRunway && (tolerance == 0 || landing.runwayOffset <= tolerance);
                default:
                    // The distance is only set for downrange landings
                    return Math.Abs(GetDistance(landing.latitude, landing.longitude) - distance) <= tolerance;
            }
        }

        private bool UsesLaunchPad => location == LandingLocation.LaunchPad || location == LandingLocation.Downrange;

        /// <returns>Distance from the launch pad or the coordinates in m.</returns>
        private double GetDistance(double lat, double lon)
        {
            Vector3d target = UsesLaunchPad ? Body.GetRelSurfaceNVector(padLatitude, padLongitude) : Body.GetRelSurfaceNVector(latitude, longitude);
            return 2 * Body.Radius * Math.Asin(Math.Min(1, (Body.GetRelSurfaceNVector(lat, lon) - target).magnitude / 2));
        }

        protected override string GetParameterTitle()
        {
            string text = string.IsNullOrEmpty(title) ? GetDefaultTitle() : title;

            Vessel v = FlightGlobals.ActiveVessel;
            bool hasDistance = UsesLaunchPad || location == LandingLocation.Coordinates;
            if (HighLogic.LoadedSceneIsFlight && v != null && v.mainBody == Body && hasDistance && state != Contracts.ParameterState.Complete)
            {
                text += $" (now {FormatDistance(GetDistance(v.latitude, v.longitude))} away)";
            }
            return text;
        }

        private string GetDefaultTitle()
        {
            string text = TitleStart;
            switch (location)
            {
                case LandingLocation.LaunchPad:
                    text += $" within {FormatDistance(tolerance)} of the launch pad";
                    break;
                case LandingLocation.Runway:
                    text += " on the runway";
                    if (tolerance > 0) text += $", within {FormatDistance(tolerance)} of the centre line";
                    break;
                case LandingLocation.Downrange:
                    text += $" {FormatDistance(distance)} (±{FormatDistance(tolerance)}) downrange";
                    break;
                case LandingLocation.Coordinates:
                    text += $" within {FormatDistance(tolerance)} of {Math.Abs(latitude):0.##}° {(latitude < 0 ? "S" : "N")}, {Math.Abs(longitude):0.##}° {(longitude < 0 ? "W" : "E")}";
                    break;
            }

            if (propulsive) text += ", under engine power";
            if (parachutes == ParachuteRule.Required) text += ", with parachutes";
            if (parachutes == ParachuteRule.Forbidden) text += ", without parachutes";
            if (maxDescentAngle > 0) text += $", with a descent angle below {maxDescentAngle:N0}°";
            if (maxSpeed > 0) text += $", at no more than {maxSpeed:0.#} m/s";
            return text;
        }

        private static string FormatDistance(double meters)
        {
            return meters < 1000 ? $"{meters:N0} m" : $"{meters / 1000:#,0.#} km";
        }

        protected static uint GetLaunchID(Vessel v)
        {
            if (v.loaded && v.rootPart != null) return v.rootPart.launchID;
            return v.protoVessel?.protoPartSnapshots?.FirstOrDefault()?.launchID ?? 0;
        }
    }
}
