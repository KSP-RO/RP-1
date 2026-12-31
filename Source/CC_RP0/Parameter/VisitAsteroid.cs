using ContractConfigurator.Parameters;
using RP0.Programs;
using System.Linq;
using UnityEngine;

namespace ContractConfigurator.RP0
{
    /// <summary>
    /// Parameter for being near one of the asteroids spawned by a program.
    /// </summary>
    public class VisitAsteroid : VesselParameter
    {
        internal const float DEFAULT_UPDATE_FREQUENCY = 0.5f;

        protected double distance { get; set; }
        protected string differentFrom { get; set; }
        protected float updateFrequency { get; set; }

        /// <summary>
        /// Seed of the asteroid that was visited, 0 if none
        /// </summary>
        public int VisitedSeed { get; private set; }

        private float lastUpdate = 0.0f;

        public VisitAsteroid()
            : base(null)
        {
        }

        public VisitAsteroid(double distance, string differentFrom, string title, float updateFrequency)
            : base(title)
        {
            this.distance = distance;
            this.differentFrom = differentFrom;
            this.updateFrequency = updateFrequency;
        }

        protected override string GetParameterTitle()
        {
            string output = string.IsNullOrEmpty(title) ? $"Be within {distance:N0} m of a tracked near-Earth asteroid" : title;
            ProgramAsteroid excluded = ProgramAsteroid.Find(GetExcludedSeed());
            return excluded == null ? output : $"{output} (not {excluded.name})";
        }

        protected override void OnParameterSave(ConfigNode node)
        {
            base.OnParameterSave(node);

            node.AddValue("distance", distance);
            node.AddValue("differentFrom", differentFrom);
            node.AddValue("updateFrequency", updateFrequency);
            node.AddValue("visitedSeed", VisitedSeed);
        }

        protected override void OnParameterLoad(ConfigNode node)
        {
            base.OnParameterLoad(node);

            distance = ConfigNodeUtil.ParseValue<double>(node, "distance");
            differentFrom = ConfigNodeUtil.ParseValue<string>(node, "differentFrom", string.Empty);
            updateFrequency = ConfigNodeUtil.ParseValue<float>(node, "updateFrequency", DEFAULT_UPDATE_FREQUENCY);
            VisitedSeed = ConfigNodeUtil.ParseValue<int>(node, "visitedSeed", 0);
        }

        protected override void OnUpdate()
        {
            base.OnUpdate();

            if (Time.fixedTime - lastUpdate > updateFrequency)
            {
                lastUpdate = Time.fixedTime;
                CheckVessel(FlightGlobals.ActiveVessel);
            }
        }

        protected override bool VesselMeetsCondition(Vessel vessel)
        {
            ProgramAsteroid asteroid = ProgramAsteroid.FindNear(vessel, distance, GetExcludedSeed());
            if (asteroid == null)
                return false;

            // Don't overwrite the visit once the parent parameter is done
            if (!(Parent is Contracts.ContractParameter p) || p.State != Contracts.ParameterState.Complete)
                VisitedSeed = asteroid.seed;

            return true;
        }

        private int GetExcludedSeed()
        {
            if (string.IsNullOrEmpty(differentFrom))
                return 0;

            ConfiguredContract contract = ConfiguredContract.CompletedContracts.FirstOrDefault(c => c.contractType?.name == differentFrom);
            // The last parameter is the stay, which is what counts as a visit
            return contract?.GetAllDescendents().OfType<VisitAsteroid>().LastOrDefault(p => p.VisitedSeed != 0)?.VisitedSeed ?? 0;
        }
    }
}
