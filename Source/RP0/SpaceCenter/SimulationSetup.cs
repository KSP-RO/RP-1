using System;
using System.Collections.Generic;
using ROUtils;

namespace RP0
{
    public enum SimInputState { Blank, Invalid, Valid }

    /// <summary>
    /// A number typed in a text field of the simulation configuration.
    /// </summary>
    public struct SimInputNumber
    {
        public SimInputState State;

        /// <summary>
        /// Only set when the state is Valid.
        /// </summary>
        public double Value;

        public bool IsValid => State == SimInputState.Valid;

        public static SimInputNumber Blank => new SimInputNumber { State = SimInputState.Blank };
        public static SimInputNumber Invalid => new SimInputNumber { State = SimInputState.Invalid };
        public static SimInputNumber FromValue(double value) => new SimInputNumber { State = SimInputState.Valid, Value = value };
    }

    /// <summary>
    /// What the player entered in the simulation configuration, parsed but not checked yet.
    /// Fields that don't apply to the chosen orbit mode are ignored.
    /// </summary>
    public struct SimulationInput
    {
        /// <summary>
        /// Circular orbit altitude, km.
        /// </summary>
        public SimInputNumber OrbitAltitude;

        /// <summary>
        /// Elliptical orbit periapsis and apoapsis, km.
        /// </summary>
        public SimInputNumber OrbitPe, OrbitAp;

        /// <summary>
        /// Hyperbolic approach: insertion ΔV at the target body, m/s.
        /// </summary>
        public SimInputNumber HypInsertionDV;

        /// <summary>
        /// Hyperbolic approach: periapsis altitude, km.
        /// </summary>
        public SimInputNumber HypPeAlt;

        /// <summary>
        /// Hyperbolic approach: transfer duration from the origin body, seconds.
        /// </summary>
        public SimInputNumber HypTransferTime;

        /// <summary>
        /// Hyperbolic approach: seconds before periapsis at which to place the vessel.
        /// </summary>
        public SimInputNumber HypTimeToPe;

        /// <summary>
        /// Degrees.
        /// </summary>
        public SimInputNumber Inclination, LAN, ArgPe;

        /// <summary>
        /// Radians.
        /// </summary>
        public SimInputNumber MeanAnomaly;

        /// <summary>
        /// Null when the field isn't a whole number.
        /// </summary>
        public int? AutostageTarget, DelaySeconds;

        /// <summary>
        /// Seconds to warp forward when FromNow is set, otherwise the UT to start at. Blank means now.
        /// </summary>
        public SimInputNumber Time;

        /// <summary>
        /// The time text contains '-' or ':', as dates and clock times do.
        /// </summary>
        public bool TimeLooksLikeDate;

        public bool FromNow;
    }

    /// <summary>
    /// Rules for configuring, starting and leaving a simulation.
    /// </summary>
    public static class SimulationSetup
    {
        public enum StartResult
        {
            Started,
            AlreadyInSimulation,
            NoVessel,
            NoOriginBody,
            InvalidTransferTime,
            DateWithFromNow,
            InvalidTime,
            BeforeGameStart,
            BackwardsWithPrincipia,
        }

        /// <summary>
        /// The simulation parameters of the game, created if missing. The body defaults to Home.
        /// </summary>
        public static SimulationParams GetParams()
        {
            SpaceCenterManagement scm = SpaceCenterManagement.Instance;
            if (scm.SimulationParams == null) scm.SimulationParams = new SimulationParams();
            if (scm.SimulationParams.SimulationBody == null) scm.SimulationParams.SimulationBody = Planetarium.fetch.Home;
            return scm.SimulationParams;
        }

        /// <summary>
        /// Part failures can only be turned off with TestFlight or TestLite installed.
        /// </summary>
        public static bool CanTogglePartFailures => ModUtils.IsTestFlightInstalled || ModUtils.IsTestLiteInstalled;

        /// <summary>
        /// Lowest circular orbit altitude shown to the player, km.
        /// </summary>
        public static double GetMinOrbitAltitudeKm(CelestialBody body) => body.atmosphereDepth / 1000;

        /// <summary>
        /// Highest circular orbit altitude shown to the player, km.
        /// </summary>
        public static double GetMaxOrbitAltitudeKm(CelestialBody body) => Math.Floor((body.sphereOfInfluence - body.Radius) / 1000);

        /// <summary>
        /// Orbit altitude used when the player enters none, m.
        /// </summary>
        public static double GetDefaultAltitude(CelestialBody body)
        {
            return body.atmosphere ? body.atmosphereDepth + 30000 : 30000;
        }

        /// <summary>
        /// Keeps an orbit altitude above the atmosphere and inside the sphere of influence.
        /// </summary>
        public static double ClampOrbitAltitude(double altitudeMeters, CelestialBody body)
        {
            return Math.Min(Math.Max(altitudeMeters, body.atmosphereDepth), body.sphereOfInfluence - body.Radius - 1000);
        }

        /// <summary>
        /// A negative autostage target turns autostage off.
        /// </summary>
        public static bool IsAutostageOn(int autostageTarget) => autostageTarget >= 0;

        /// <summary>
        /// Whether autostage sheds the part at sim start. Shed parts and the vessels they form are destroyed.
        /// </summary>
        public static bool IsShedByAutostage(Part p, int autostageTarget) => p.inverseStage > autostageTarget;

        /// <summary>
        /// Checks the input, stores it in the simulation parameters and starts the simulation of the vessel in the editor.
        /// Values that weren't entered get defaults and out of range altitudes are clamped.
        /// Stops at the first problem found; the parameters checked before it are already stored then.
        /// </summary>
        /// <param name="timeToPeIgnored">Set when the time to periapsis couldn't be read and the earliest time inside the SOI is used</param>
        public static StartResult Start(SimulationParams simParams, SimulationInput input, out bool timeToPeIgnored)
        {
            timeToPeIgnored = false;

            if (SpaceCenterManagement.Instance.IsSimulatedFlight)
                return StartResult.AlreadyInSimulation;

            if (EditorLogic.fetch.ship.Count == 0)
                return StartResult.NoVessel;

            CelestialBody body = simParams.SimulationBody;
            bool isHyperbolic = simParams.SimOrbitMode == SimOrbitMode.Hyperbolic;

            if (body != Planetarium.fetch.Home || isHyperbolic)
                simParams.SimulateInOrbit = true;

            if (isHyperbolic && simParams.SimOriginBody == null)
                return StartResult.NoOriginBody;

            if (simParams.SimulateInOrbit)
            {
                if (simParams.SimOrbitMode == SimOrbitMode.Circular)
                {
                    if (!input.OrbitAltitude.IsValid)
                        simParams.SimOrbitAltitude = GetDefaultAltitude(body);
                    else
                        simParams.SimOrbitAltitude = ClampOrbitAltitude(1000 * input.OrbitAltitude.Value, body);

                    simParams.SimOrbitPe = simParams.SimOrbitAp = 0;
                }
                else if (simParams.SimOrbitMode == SimOrbitMode.Elliptical)
                {
                    simParams.SimOrbitPe = input.OrbitPe.IsValid ? input.OrbitPe.Value : GetDefaultAltitude(body);
                    simParams.SimOrbitAp = input.OrbitAp.IsValid ? input.OrbitAp.Value : GetDefaultAltitude(body);

                    simParams.SimOrbitAp = ClampOrbitAltitude(1000 * simParams.SimOrbitAp, body);
                    simParams.SimOrbitPe = Math.Min(1000 * simParams.SimOrbitPe, simParams.SimOrbitAp);

                    simParams.SimOrbitAltitude = 0;
                }
                else // Hyperbolic
                {
                    // Insertion ΔV is optional: blank/0 (e.g. a TWP flyby plan) means "no capture burn", and
                    // the approach speed is taken from the transfer solve instead.
                    simParams.SimHyperbolicInsertionDV = input.HypInsertionDV.IsValid ? input.HypInsertionDV.Value : 0;
                    if (simParams.SimHyperbolicInsertionDV < 0)
                        simParams.SimHyperbolicInsertionDV = 0;
                    // Periapsis altitude: blank/0 (a flyby plan reports Pe=0) falls back to a default.
                    simParams.SimHyperbolicPeAlt = input.HypPeAlt.IsValid ? input.HypPeAlt.Value : 0;
                    if (!input.HypPeAlt.IsValid || simParams.SimHyperbolicPeAlt <= 0)
                        simParams.SimHyperbolicPeAlt = GetDefaultAltitude(body) / 1000.0;  // km
                    // For hyperbolic insertion we deliberately allow periapsis BELOW the atmosphere
                    // so the user can simulate aerobraking. Only cap the upper bound at the SOI.
                    simParams.SimHyperbolicPeAlt = Math.Min(
                        Math.Max(1000.0 * simParams.SimHyperbolicPeAlt, 1000.0),
                        body.sphereOfInfluence - body.Radius - 1000.0);
                    simParams.SimOrbitAltitude = simParams.SimOrbitPe = simParams.SimOrbitAp = 0;

                    // Transfer time orients the approach: departure UT = arrival UT − transfer time, used
                    // to Lambert-solve the arrival v∞. Required (the geometry can't be solved without it).
                    simParams.SimHypTransferTime = input.HypTransferTime.IsValid ? input.HypTransferTime.Value : 0;
                    if (!input.HypTransferTime.IsValid || simParams.SimHypTransferTime <= 0)
                        return StartResult.InvalidTransferTime;
                }

                if (isHyperbolic)
                {
                    // Hyperbolic: a blank inclination/LAN is derived from the transfer (signalled by NaN);
                    // a supplied value overrides that axis of the approach plane.
                    simParams.SimInclination = input.Inclination.IsValid ? input.Inclination.Value % 360 : double.NaN;
                    simParams.SimLAN = input.LAN.IsValid ? input.LAN.Value % 360 : double.NaN;
                }
                else
                {
                    simParams.SimInclination = input.Inclination.IsValid ? input.Inclination.Value % 360 : 0;

                    if (input.LAN.State == SimInputState.Blank)
                        simParams.SimLAN = double.NaN;  // SetSimOrbit treats NaN as 0
                    else if (!input.LAN.IsValid)
                        simParams.SimLAN = 0;
                    else
                        simParams.SimLAN = input.LAN.Value % 360;
                }

                if (isHyperbolic)
                {
                    // SimMNA is computed from SimHypTimeToPe inside SetSimOrbit (needs sma and μ).
                    // NaN signals "use the earliest time still inside the target's SOI".
                    simParams.SimMNA = 0;
                    simParams.SimArgPe = 0;
                    if (input.HypTimeToPe.State == SimInputState.Blank)
                    {
                        simParams.SimHypTimeToPe = double.NaN;
                    }
                    else if (!input.HypTimeToPe.IsValid)
                    {
                        timeToPeIgnored = true;
                        simParams.SimHypTimeToPe = double.NaN;
                    }
                    else
                    {
                        simParams.SimHypTimeToPe = input.HypTimeToPe.Value;
                    }
                }
                else
                {
                    if (!input.MeanAnomaly.IsValid)
                        simParams.SimMNA = Math.PI; // apoapsis, good for safety
                    else
                        simParams.SimMNA = input.MeanAnomaly.Value % (2 * Math.PI);

                    simParams.SimArgPe = input.ArgPe.IsValid ? input.ArgPe.Value % 360 : 0;
                }

                simParams.SimAutostageTarget = input.AutostageTarget ?? -1;
            }

            double currentUT = Planetarium.GetUniversalTime();
            // Prevents the player from entering 1960-12-31, accidentally selecting "From Now", and then warping 1960 years forward
            if (input.FromNow && input.TimeLooksLikeDate)
                return StartResult.DateWithFromNow;

            if (input.Time.State == SimInputState.Invalid)
                return StartResult.InvalidTime;

            double ut = input.Time.IsValid ? input.Time.Value : 0;
            simParams.DelayMoveSeconds = 0;
            if (input.FromNow)
            {
                simParams.SimulationUT = ut != 0 ? currentUT + ut : 0;
            }
            else
            {
                simParams.SimulationUT = ut;
            }

            // Hyperbolic: the Time field is the DEPARTURE date. Shift the sim epoch to arrival
            // (departure + transfer time) so the vessel is placed at the target at arrival, and the
            // Lambert solve in SetSimOrbit samples origin@departure / target@arrival correctly.
            if (isHyperbolic)
            {
                double departureUT = simParams.SimulationUT > 0 ? simParams.SimulationUT : currentUT;
                simParams.SimulationUT = departureUT + simParams.SimHypTransferTime;
            }

            if (simParams.SimulationUT < 0)
                return StartResult.BeforeGameStart;

            if (ModUtils.IsPrincipiaInstalled && simParams.SimulationUT != 0 && simParams.SimulationUT < currentUT + 0.5)
                return StartResult.BackwardsWithPrincipia;

            simParams.DelayMoveSeconds = input.DelaySeconds ?? 0;
            if (simParams.SimulationUT < 0)
                simParams.SimulationUT = currentUT;

            LaunchEditorVessel(simParams);
            return StartResult.Started;
        }

        private static void LaunchEditorVessel(SimulationParams simParams)
        {
            string tempFile = KSPUtil.ApplicationRootPath + "saves/" + HighLogic.SaveFolder + "/Ships/temp.craft";
            KCTUtilities.MakeSimulationSave();

            // Create the LaunchedVessel fresh instead of cloning the EditorVessel, since it's possible that the player
            // may have changed the vessel slightly since the last time the coroutine updated the EditorVessel.
            SpaceCenterManagement.Instance.LaunchedVessel = new VesselProject(EditorLogic.fetch.ship, EditorLogic.fetch.launchSiteName, EditorLogic.FlagURL, true);
            // Just in case, let's set the LCID
            SpaceCenterManagement.Instance.LaunchedVessel.LCID = SpaceCenterManagement.EditorShipEditingMode ? SpaceCenterManagement.Instance.EditedVessel.LCID : SpaceCenterManagement.Instance.ActiveSC.ActiveLC.ID;
            simParams.VesselMass = SpaceCenterManagement.Instance.LaunchedVessel.GetTotalMass();
            simParams.VesselSize = SpaceCenterManagement.Instance.LaunchedVessel.GetShipSize();

            VesselCrewManifest manifest = KSP.UI.CrewAssignmentDialog.Instance.GetManifest();
            if (manifest == null)
            {
                manifest = HighLogic.CurrentGame.CrewRoster.DefaultCrewForVessel(EditorLogic.fetch.ship.SaveShip(), null, true);
            }
            EditorLogic.fetch.ship.SaveShip().Save(tempFile);
            SpaceCenterManagement.Instance.IsSimulatedFlight = true;
            // EditorLogic.fetch.launchSiteName will always default to LaunchPad or Runway when entering the editor, and can only be changed to a different launch site in the editor,
            // So we can use SpaceCenterManagement.Instance.ActiveSC.ActiveLC.ActiveLPInstance.launchSiteName if it isn't changed
            // If it is changed inside of the editor, then SpaceCenterManagement.Instance.ActiveSC.ActiveLC.ActiveLPInstance.launchSiteName might not match it,
            // So we use EditorLogic.fetch.launchSiteName to align with expected behavior (launch at the site the user picks)

            // There also exists a seemingly stock bug where if a vessel is loaded automatically in one editor after entering it,
            // Then the user switches to the other editor, EditorLogic.fetch.launchSiteName won't run ValidLaunchSite() and will stay stuck as what it was before,
            // So we need to check for ValidLaunchSite() as well.
            // SpaceCenterManagement.Instance.ActiveSC.ActiveLC.ActiveLPInstance.launchSiteName is always valid, but that only applies to the VAB of course
            string launchSiteName = EditorLogic.fetch.launchSiteName;
            if ((launchSiteName == "LaunchPad" || !EditorDriver.ValidLaunchSite(launchSiteName)) && SpaceCenterManagement.Instance.ActiveSC.ActiveLC.LCType == LaunchComplexType.Pad)
            {
                launchSiteName = SpaceCenterManagement.Instance.ActiveSC.ActiveLC.ActiveLPInstance.launchSiteName;
            }
            else if (!EditorDriver.ValidLaunchSite(launchSiteName) && SpaceCenterManagement.Instance.ActiveSC.ActiveLC.LCType == LaunchComplexType.Hangar)
            {
                // If some mechanic is added to select a different default launch site for the SPH, then this will need to be updated to reflect that
                // For now, we can just use "Runway", since that's what the SPH always defaults to when one enters it
                launchSiteName = "Runway";
            }
            SpaceCenterManagement.Instance.StartCoroutine(CallbackUtil.DelayedCallback(1, delegate
            {
                FlightDriver.StartWithNewLaunch(tempFile, EditorLogic.FlagURL, launchSiteName, manifest);
            }));
        }

        public static bool CanRestart => FlightDriver.CanRevertToPostInit;

        public static bool CanRevertToEditor => FlightDriver.CanRevertToPrelaunch;

        /// <summary>
        /// Reverts the simulation to its launch.
        /// </summary>
        public static void Restart()
        {
            KCTUtilities.EnableSimulationLocks();
            FlightDriver.RevertToLaunch();
            SpaceCenterManagement.Instance.SimulationParams.Reset();
        }

        /// <summary>
        /// Ends the simulation and goes back to the editor it was started from.
        /// </summary>
        public static void RevertToEditor()
        {
            KCTUtilities.DisableSimulationLocks();
            var facility = ShipConstruction.ShipType; // This uses stock behavior because the LaunchedVessel is no longer valid.
            FlightDriver.RevertToPrelaunch(facility);
        }
    }

    /// <summary>
    /// The bodies a simulation can start at, as a tree: the star, its planets and their moons.
    /// The children of each body are sorted by orbit size.
    /// </summary>
    public class SimBodyTree
    {
        private readonly Dictionary<CelestialBody, List<CelestialBody>> _children = new Dictionary<CelestialBody, List<CelestialBody>>();

        public CelestialBody Root { get; private set; }

        public bool TryGetChildren(CelestialBody body, out List<CelestialBody> children) => _children.TryGetValue(body, out children);

        public static SimBodyTree Build()
        {
            var tree = new SimBodyTree();
            foreach (CelestialBody body in FlightGlobals.Bodies)
            {
                if (body.orbit == null)
                {
                    tree.Root = body;
                }
                else
                {
                    var parent = body.referenceBody;
                    if (!tree._children.TryGetValue(parent, out var list))
                        tree._children[parent] = list = new List<CelestialBody>();
                    list.Add(body);
                }
            }
            foreach (List<CelestialBody> list in tree._children.Values)
            {
                list.Sort((a, b) => a.orbit.semiMajorAxis.CompareTo(b.orbit.semiMajorAxis));
            }
            return tree;
        }
    }

    /// <summary>
    /// Finds the Kerbal Alarm Clock transfer-window alarm for the target and origin body of a hyperbolic simulation.
    /// </summary>
    public class SimTransferWindowLookup
    {
        // The result is cached per (target, origin) pair, hits and misses alike, keyed on the CelestialBody
        // references so the common unchanged path allocates nothing. The cache is invalidated by Invalidate,
        // when KAC reports an alarm state change, and when KAC (re)initialises its API instance.
        private CelestialBody _target, _origin;
        private object _subscribedInstance;      // the KACAPI instance we're subscribed to (re-init aware)
        private ModIntegrations.KacTransferWindow _window;

        public bool HasWindow { get; private set; }

        public ModIntegrations.KacTransferWindow Window => _window;

        /// <summary>
        /// Time from the last scan to the alarm's departure, seconds. NaN when there's no window or no departure date.
        /// </summary>
        public double TimeToDeparture { get; private set; }

        /// <summary>
        /// The departure date and transfer time drive the whole solve. False when the alarm notes lack either.
        /// </summary>
        public bool HasTransferTimes => !double.IsNaN(_window.DepartureUT) && !double.IsNaN(_window.TransferSeconds);

        /// <summary>
        /// Scans KAC again when the bodies changed or the cache was invalidated.
        /// </summary>
        /// <returns>Whether it scanned</returns>
        public bool Refresh(CelestialBody target, CelestialBody origin)
        {
            // (Re)subscribe to the alarm-change event, re-subscribing if KACWrapper swapped its KAC instance
            // (e.g. across a scene load); an unrecognised instance also forces a re-scan (handles late KAC load).
            if (KACWrapper.APIReady && !ReferenceEquals(KACWrapper.KAC, _subscribedInstance))
            {
                if (_subscribedInstance is KACWrapper.KACAPI prev) prev.onAlarmStateChanged -= OnKacAlarmsChanged;
                KACWrapper.KAC.onAlarmStateChanged += OnKacAlarmsChanged;
                _subscribedInstance = KACWrapper.KAC;
                Invalidate();
            }

            // Cheap reference guard so the common (unchanged) path does no work or allocation each frame.
            if (ReferenceEquals(target, _target) && ReferenceEquals(origin, _origin)) return false;
            _target = target;
            _origin = origin;

            // Acceptable alarm targets: the selected body plus its parents up to the planet that orbits the
            // star, so a moon target (Titan) matches the interplanetary alarm to its parent planet
            // (Earth->Saturn). targetNames[0] stays the selected body so the helper can tell a parent match
            // from a direct one. Home is excluded from the parents: a transfer "to Home" is never the window
            // for a sim, and would otherwise let a moon-of-Home match Earth-return alarms.
            List<string> targetNames = null;
            if (target != null)
            {
                CelestialBody home = Planetarium.fetch.Home;
                targetNames = new List<string>();
                foreach (CelestialBody b in KCTUtilities.AncestorChainToPlanet(target))
                {
                    if (b != target && b == home) break;
                    targetNames.Add(b.bodyName);
                }
            }
            string originName = origin == null ? null : origin.bodyName;
            HasWindow = targetNames != null &&
                ModIntegrations.AlarmHelper.TryGetTransferWindowToTarget(targetNames, originName, out _window);
            TimeToDeparture = HasWindow && !double.IsNaN(_window.DepartureUT)
                ? _window.DepartureUT - Planetarium.GetUniversalTime()
                : double.NaN;
            return true;
        }

        public void Invalidate() => _target = _origin = null;

        /// <summary>
        /// Sets the origin body of the found alarm on the simulation, when the game has a body of that name.
        /// </summary>
        public void ApplyOrigin(SimulationParams simParams)
        {
            CelestialBody origin = string.IsNullOrEmpty(_window.OriginBodyName) ? null : FlightGlobals.GetBodyByName(_window.OriginBodyName);
            if (origin != null) simParams.SimOriginBody = origin;
        }

        private void OnKacAlarmsChanged(KACWrapper.KACAPI.AlarmStateChangedEventArgs e) => Invalidate();
    }
}
