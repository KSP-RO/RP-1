using System.Collections.Generic;

namespace RP0
{
    /// <summary>
    /// Science games have no funds and no unlock credit, so there is nothing to buy parts and configs with.
    /// Researching a tech is all it takes to use everything in it.
    /// </summary>
    public static class ScienceMode
    {
        public static bool IsActive => HighLogic.CurrentGame != null && HighLogic.CurrentGame.Mode == Game.Modes.SCIENCE_SANDBOX;

        /// <summary>
        /// Unlocks all parts and part upgrades of the techs that have been researched.
        /// Tank types, heat shields, avionics and the tech levels of antennas and solar panels are part upgrades too.
        /// Does nothing outside of Science games.
        /// </summary>
        public static void UnlockResearched()
        {
            if (!IsActive || ResearchAndDevelopment.Instance == null)
                return;

            Dictionary<string, ProtoTechNode> techs = ResearchAndDevelopment.Instance.protoTechNodes;
            foreach (AvailablePart ap in PartLoader.LoadedPartsList)
            {
                if (!string.IsNullOrEmpty(ap.TechRequired) &&
                    techs.TryGetValue(ap.TechRequired, out ProtoTechNode tech) &&
                    tech.state == RDTech.State.Available &&
                    !tech.partsPurchased.Contains(ap))
                {
                    tech.partsPurchased.Add(ap);
                }
            }

            foreach (PartUpgradeHandler.Upgrade upgrade in PartUpgradeManager.Handler)
            {
                if (!string.IsNullOrEmpty(upgrade.techRequired) &&
                    ResearchAndDevelopment.GetTechnologyState(upgrade.techRequired) == RDTech.State.Available &&
                    !PartUpgradeManager.Handler.IsUnlocked(upgrade.name))
                {
                    PartUpgradeManager.Handler.SetUnlocked(upgrade.name, true);
                }
            }
        }
    }
}
