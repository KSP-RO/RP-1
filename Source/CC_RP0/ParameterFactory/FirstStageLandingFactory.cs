using Contracts;

namespace ContractConfigurator.RP0
{
    public class FirstStageLandingFactory : PrecisionLandingFactory
    {
        public override ContractParameter Generate(Contract contract)
        {
            return SetUp(new FirstStageLanding(title));
        }
    }
}
