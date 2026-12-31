using System;
using System.Collections.Generic;
using System.Linq;

namespace ContractConfigurator.RP0
{
    /// <summary>
    /// Like PrecisionLanding, but the first stage has to land instead of the vessel that is checked. This way, the same
    /// vessel group can also ask for an orbit. A first stage is any stage with an engine that was running at liftoff.
    /// </summary>
    public class FirstStageLanding : PrecisionLanding
    {
        private class RememberedLanding
        {
            public Guid contract;
            public Guid vessel;
            public double liftoffUT;
            public Landing landing;
        }

        // Some engines take a moment to start or to build up thrust
        private const double LiftoffTime = 5;

        // FMRS goes back to an older save to land the first stage, and then returns to the save with the upper stage.
        // Contract progress is part of the save, so the landing has to be kept here to get it across.
        private static readonly List<RememberedLanding> remembered = new List<RememberedLanding>();

        // Also tells launches apart. The time is a different one if the player reverts and launches again.
        [Persistent] protected double liftoffUT;
        private readonly HashSet<uint> liftoffEngines = new HashSet<uint>();
        private readonly HashSet<Guid> firstStages = new HashSet<Guid>();

        public FirstStageLanding() : this(null)
        {
        }

        public FirstStageLanding(string title) : base(title)
        {
        }

        protected override string TitleStart => "Land the first stage";

        protected override IEnumerable<Vessel> WatchedVessels => FlightGlobals.VesselsLoaded;

        protected override void OnParameterSave(ConfigNode node)
        {
            base.OnParameterSave(node);
            foreach (uint id in liftoffEngines) node.AddValue("liftoffEngine", id);
        }

        protected override void OnParameterLoad(ConfigNode node)
        {
            base.OnParameterLoad(node);
            liftoffEngines.UnionWith(node.GetValues("liftoffEngine").Select(uint.Parse));
        }

        protected override void OnPrelaunch(Vessel vessel)
        {
            base.OnPrelaunch(vessel);
            liftoffUT = 0;
            liftoffEngines.Clear();
            landings.Clear();
        }

        protected override void Watch(Vessel vessel)
        {
            if (vessel.situation != Vessel.Situations.PRELAUNCH)
            {
                if (GetLaunchID(vessel) != launchID) return;
                if (!vessel.LandedOrSplashed) CheckEngines(vessel);
            }
            base.Watch(vessel);
        }

        private void CheckEngines(Vessel vessel)
        {
            double now = Planetarium.GetUniversalTime();
            if (liftoffUT == 0) liftoffUT = now;

            List<ModuleEngines> engines = vessel.FindPartModulesImplementing<ModuleEngines>();
            if (now - liftoffUT < LiftoffTime)
                liftoffEngines.UnionWith(engines.Where(e => e.EngineIgnited && e.finalThrust > 0).Select(e => e.part.flightID));

            if (engines.Any(e => liftoffEngines.Contains(e.part.flightID))) firstStages.Add(vessel.id);
            else firstStages.Remove(vessel.id);
        }

        protected override void OnLanded(Vessel vessel, Landing landing)
        {
            if (!firstStages.Contains(vessel.id)) return;

            base.OnLanded(vessel, landing);
            remembered.Add(new RememberedLanding { contract = Root.ContractGuid, vessel = vessel.id, liftoffUT = liftoffUT, landing = landing });
        }

        /// <summary>
        /// Whether this vessel meets the parameter condition.
        /// </summary>
        /// <param name="vessel">The vessel to check</param>
        /// <returns>Whether the vessel meets the condition</returns>
        protected override bool VesselMeetsCondition(Vessel vessel)
        {
            // Saving rounds the time
            foreach (RememberedLanding r in remembered.Where(r => r.contract == Root.ContractGuid && Math.Abs(r.liftoffUT - liftoffUT) < 0.001))
            {
                landings[r.vessel] = r.landing;
            }

            return GetLaunchID(vessel) == launchID && landings.Any(l => l.Key != vessel.id && IsAccepted(l.Value));
        }
    }
}
