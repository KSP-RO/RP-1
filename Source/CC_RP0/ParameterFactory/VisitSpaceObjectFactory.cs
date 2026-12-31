using Contracts;

namespace ContractConfigurator.RP0
{
    public class VisitSpaceObjectFactory : ParameterFactory
    {
        protected double distance;
        protected string differentFrom;
        protected float updateFrequency;

        public override bool Load(ConfigNode configNode)
        {
            bool valid = base.Load(configNode);

            valid &= ConfigNodeUtil.ParseValue<double>(configNode, "distance", x => distance = x, this, 500, x => Validation.GT(x, 0.0));
            valid &= ConfigNodeUtil.ParseValue<string>(configNode, "differentFrom", x => differentFrom = x, this, string.Empty);
            valid &= ConfigNodeUtil.ParseValue<float>(configNode, "updateFrequency", x => updateFrequency = x, this, VisitSpaceObject.DEFAULT_UPDATE_FREQUENCY, x => Validation.GT(x, 0.0f));

            return valid;
        }

        public override ContractParameter Generate(Contract contract)
        {
            return new VisitSpaceObject(distance, differentFrom, title, updateFrequency);
        }
    }
}
