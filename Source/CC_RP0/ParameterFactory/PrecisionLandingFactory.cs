using Contracts;

namespace ContractConfigurator.RP0
{
    public class PrecisionLandingFactory : ParameterFactory
    {
        protected LandingLocation location;
        protected double latitude;
        protected double longitude;
        protected double distance;
        protected double tolerance;
        protected bool propulsive;
        protected ParachuteRule parachutes;
        protected double maxSpeed;
        protected double maxDescentAngle;
        protected float updateFrequency;

        public override bool Load(ConfigNode configNode)
        {
            bool valid = base.Load(configNode);

            valid &= ConfigNodeUtil.ParseValue(configNode, "location", x => location = x, this, LandingLocation.Anywhere);
            if (location == LandingLocation.Coordinates)
            {
                valid &= ConfigNodeUtil.ParseValue<double>(configNode, "latitude", x => latitude = x, this);
                valid &= ConfigNodeUtil.ParseValue<double>(configNode, "longitude", x => longitude = x, this);
            }
            if (location == LandingLocation.Downrange)
                valid &= ConfigNodeUtil.ParseValue<double>(configNode, "distance", x => distance = x, this, x => Validation.GT(x, 0));

            if (location == LandingLocation.Anywhere || location == LandingLocation.Runway)
                valid &= ConfigNodeUtil.ParseValue(configNode, "tolerance", x => tolerance = x, this, 0d, x => Validation.GE(x, 0));
            else
                valid &= ConfigNodeUtil.ParseValue<double>(configNode, "tolerance", x => tolerance = x, this, x => Validation.GT(x, 0));

            valid &= ConfigNodeUtil.ParseValue(configNode, "propulsive", x => propulsive = x, this, false);
            valid &= ConfigNodeUtil.ParseValue(configNode, "parachutes", x => parachutes = x, this, ParachuteRule.Allowed);
            valid &= ConfigNodeUtil.ParseValue(configNode, "maxSpeed", x => maxSpeed = x, this, 0d, x => Validation.GE(x, 0));
            valid &= ConfigNodeUtil.ParseValue(configNode, "maxDescentAngle", x => maxDescentAngle = x, this, 0d, x => Validation.GE(x, 0));
            valid &= ConfigNodeUtil.ParseValue(configNode, "updateFrequency", x => updateFrequency = x, this, PrecisionLanding.DEFAULT_UPDATE_FREQUENCY, x => Validation.GT(x, 0.0f));

            return valid;
        }

        public override ContractParameter Generate(Contract contract)
        {
            return SetUp(new PrecisionLanding(title));
        }

        protected PrecisionLanding SetUp(PrecisionLanding parameter)
        {
            parameter.targetBody = targetBody;
            parameter.location = location;
            parameter.latitude = latitude;
            parameter.longitude = longitude;
            parameter.distance = distance;
            parameter.tolerance = tolerance;
            parameter.propulsive = propulsive;
            parameter.parachutes = parachutes;
            parameter.maxSpeed = maxSpeed;
            parameter.maxDescentAngle = maxDescentAngle;
            parameter.updateFrequency = updateFrequency;
            return parameter;
        }
    }
}
