using RP0;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContractConfigurator.RP0
{
    /// <summary>
    /// How and where a vessel landed.
    /// </summary>
    public class Landing
    {
        [Persistent] public double latitude;
        [Persistent] public double longitude;
        [Persistent] public double speed;
        [Persistent] public double descentAngle;
        [Persistent] public double runwayOffset;
        [Persistent] public bool onRunway;
        [Persistent] public bool underPower;
        [Persistent] public bool isUpright;
        [Persistent] public bool hasParachutes;
    }

    /// <summary>
    /// Follows a vessel through its descent and works out how it landed.
    /// </summary>
    public class LandingWatcher
    {
        // Shorter flights are a bounce
        private const double MinFlightTime = 5;
        // Players often cut the engines just before touchdown
        private const double MaxCutoffTime = 3;
        // The vessel could still tip over right after touchdown
        private const double StopTime = 3;
        private const double MaxStoppedSpeed = 1;
        // Waves keep a floating vessel moving
        private const double MaxStoppedSpeedWater = 3;
        private const double MinThrustToWeight = 0.5;
        private const double MaxTilt = 20;

        private static readonly string[] ParachuteModules = { "ModuleParachute", "RealChuteModule", "RealChuteFAR" };

        private bool isFlying;
        private double takeoffUT;
        private double thrustUT = double.MinValue;
        private double movedUT;
        private double speed;
        private double descentAngle;
        // Set at touchdown, until the vessel has stopped
        private Landing pending;

        public bool HasTakenOff(double now) => isFlying && now - takeoffUT > MinFlightTime;

        /// <returns>The landing once the vessel has stopped, otherwise null.</returns>
        public Landing Update(Vessel vessel)
        {
            // The velocity is unreliable on rails
            if (vessel.packed) return null;

            double now = Planetarium.GetUniversalTime();
            if (!vessel.LandedOrSplashed)
            {
                if (!isFlying) takeoffUT = now;
                isFlying = true;
                speed = vessel.srfSpeed;
                descentAngle = Math.Atan2(-vessel.verticalSpeed, vessel.horizontalSrfSpeed) * UtilMath.Rad2Deg;
                if (IsUnderPower(vessel)) thrustUT = now;
                return null;
            }

            if (HasTakenOff(now))
            {
                pending = new Landing { speed = speed, descentAngle = descentAngle, underPower = now - thrustUT < MaxCutoffTime };
                movedUT = now;
            }
            isFlying = false;

            if (vessel.srfSpeed > (vessel.Splashed ? MaxStoppedSpeedWater : MaxStoppedSpeed)) movedUT = now;
            if (pending == null || now - movedUT < StopTime) return null;

            Landing landing = pending;
            pending = null;
            landing.latitude = vessel.latitude;
            landing.longitude = vessel.longitude;
            landing.onRunway = vessel.landedAt?.Contains("Runway") ?? false;
            landing.runwayOffset = landing.onRunway ? GetRunwayOffset(vessel) : 0;
            landing.isUpright = !vessel.Splashed && IsUpright(vessel);
            landing.hasParachutes = vessel.parts.Any(p => p.Modules.Cast<PartModule>().Any(m => ParachuteModules.Contains(m.moduleName)));
            RP0Debug.Log($"LandingWatcher: {vessel.vesselName} landed at {landing.latitude:F4}, {landing.longitude:F4} with {speed:F1} m/s and {descentAngle:F0}°; under power: {landing.underPower}, upright: {landing.isUpright}, parachutes: {landing.hasParachutes}, runway: {landing.onRunway} ({landing.runwayOffset:F0} m)");
            return landing;
        }

        private static bool IsUnderPower(Vessel vessel)
        {
            double thrust = vessel.FindPartModulesImplementing<ModuleEngines>().Where(e => e.EngineIgnited).Sum(e => e.finalThrust);
            return thrust > MinThrustToWeight * vessel.totalMass * vessel.graviticAcceleration.magnitude;
        }

        private static bool IsUpright(Vessel vessel)
        {
            // The forward axis points along the exhaust
            Vector3 down = -(Vector3)vessel.upAxis;
            return vessel.FindPartModulesImplementing<ModuleEngines>().Any(e => e.thrustTransforms.Any(t => Vector3.Angle(t.forward, down) < MaxTilt));
        }

        /// <returns>Distance from the centre line in m.</returns>
        private static double GetRunwayOffset(Vessel vessel)
        {
            // Planes are placed here, facing along the runway
            Transform spawnPoint = PSystemSetup.Instance.GetSpaceCenterFacility("Runway")?.GetSpawnPoint("Runway")?.GetSpawnPointTransform();
            return spawnPoint == null ? 0 : Math.Abs(Vector3.Dot(vessel.CoM - spawnPoint.position, spawnPoint.right));
        }
    }
}
