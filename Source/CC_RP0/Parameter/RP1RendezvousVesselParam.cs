using ContractConfigurator.Parameters;
using Contracts;
using RP0;
using KSP.Localization;
using UnityEngine;

namespace ContractConfigurator.RP0
{
    public class RP1Rendezvous : VesselParameter
    {
        protected string vessel { get; set; }
        protected double distance { get; set; }
        protected double relativeSpeed { get; set; }
        protected float updateFrequency { get; set; }

        private float lastUpdate = 0.0f;
        private VesselWaypoint vesselWaypoint;
        internal const float DEFAULT_UPDATE_FREQUENCY = 0.50f;

        public RP1Rendezvous()
            : base(null)
        {
        }

        public RP1Rendezvous(string vessel, double distance, double relativeSpeed, string title, float updateFrequency)
            : base(title)
        {
            this.vessel = vessel;
            this.distance = distance;
            this.relativeSpeed = relativeSpeed;
            this.title = title;
            this.updateFrequency = updateFrequency;
            disableOnStateChange = true;
        }

        protected override string GetParameterTitle()
        {
            string output;
            if (string.IsNullOrEmpty(title))
            {
                output = Localizer.Format("#cc.param.Rendezvous.1", string.IsNullOrEmpty(vessel) ? Localizer.GetStringByTag("#cc.param.vessel.Any") : ContractVesselTracker.GetDisplayName(vessel));
            }
            else
            {
                output = title;
            }
            return output;
        }

        protected override void OnRegister()
        {
            base.OnRegister();

            if (!string.IsNullOrEmpty(vessel))
            {
                vesselWaypoint = new VesselWaypoint(Root, vessel);
                vesselWaypoint.Register();
            }
        }

        protected override void OnUnregister()
        {
            base.OnUnregister();

            vesselWaypoint?.Unregister();
            vesselWaypoint = null;
        }

        protected override void OnParameterSave(ConfigNode node)
        {
            base.OnParameterSave(node);

            node.AddValue("updateFrequency", updateFrequency);
            node.AddValue("distance", distance);
            node.AddValue("relativeSpeed", relativeSpeed);
            if (!string.IsNullOrEmpty(vessel))
            {
                node.AddValue("vessel", vessel);
            }
        }

        protected override void OnParameterLoad(ConfigNode node)
        {
            base.OnParameterLoad(node);
            updateFrequency = ConfigNodeUtil.ParseValue<float>(node, "updateFrequency", DEFAULT_UPDATE_FREQUENCY);
            distance = ConfigNodeUtil.ParseValue<double>(node, "distance");
            relativeSpeed = ConfigNodeUtil.ParseValue<double>(node, "relativeSpeed");
            vessel = ConfigNodeUtil.ParseValue<string>(node, "vessel", null);
        }

        protected override void OnUpdate()
        {
            base.OnUpdate();

            if (Time.fixedTime - lastUpdate < updateFrequency) return;

            lastUpdate = Time.fixedTime;

            if (FlightGlobals.VesselsLoaded.Count < 2) return;

            Vessel v1 = FlightGlobals.ActiveVessel;
            if (!IsValidVessel(v1)) return;

            Vessel target = null;
            if (!string.IsNullOrEmpty(vessel))
            {
                target = ContractVesselTracker.Instance.GetAssociatedVessel(vessel);
                if (target == null || target == v1)
                {
                    return;
                }
            }

            string id1 = v1.GetVesselLaunchId();
            bool forceStateChange = false;
            bool rendezvous = false;
            foreach (Vessel v2 in FlightGlobals.VesselsLoaded)
            {
                if (v2 != v1 && (target == null || v2 == target) && IsValidVessel(v2) && id1 != v2.GetVesselLaunchId())
                {
                    float distance = Vector3.Distance(v1.transform.position, v2.transform.position);
                    double relSpeed = (v1.obt_velocity - v2.obt_velocity).magnitude;
                    if (distance < this.distance && (this.relativeSpeed <= 0 || relSpeed < this.relativeSpeed))
                    {
                        rendezvous = true;
                        forceStateChange |= SetState(v1, ParameterState.Complete);
                        if (target == null)
                        {
                            forceStateChange |= SetState(v2, ParameterState.Complete);
                        }
                    }
                }
            }

            if (rendezvous)
            {
                CheckVessel(FlightGlobals.ActiveVessel, forceStateChange);
            }
        }

        protected override bool VesselMeetsCondition(Vessel vessel)
        {
            return GetState(vessel) == ParameterState.Complete;
        }

        private static bool IsValidVessel(Vessel v)
        {
            return v != null && !v.isEVA && v.vesselType != VesselType.Debris && v.vesselType != VesselType.Flag;
        }
    }
}
