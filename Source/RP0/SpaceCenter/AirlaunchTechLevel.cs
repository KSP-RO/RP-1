using System.Collections.Generic;
using UniLinq;
using UnityEngine;
using ROUtils.DataTypes;

namespace RP0
{
    /// <summary>
    /// An airlaunch carrier aircraft. Loaded into <see cref="Database.AirlaunchCarriers"/> on game start.
    /// </summary>
    public class AirlaunchTechLevel : ConfigNodePersistenceBase, IConfigNode
    {
        public enum FitResult { Fits, TooHeavy, TooLarge }

        /// <summary>
        /// Stable id, persisted in saves.
        /// </summary>
        [Persistent]
        public string name;

        /// <summary>
        /// Display name.
        /// </summary>
        [Persistent]
        public string title;

        [Persistent]
        public string TechRequired;

        [Persistent]
        public string Supersedes; // Carrier this one replaces/improves

        [Persistent]
        public double MinAltitude; // Minimum altitude (m)

        [Persistent]
        public double MaxAltitude; // Maximum altitude (m)

        [Persistent]
        public double MaxKscDistance; // Maximum Distance from KSC (m)

        [Persistent]
        public double MinVelocity; // Minimum velocity (m/s)

        [Persistent]
        public double MaxVelocity; // Maximum velocity (m/s)

        [Persistent]
        public double MinDropAngle; // Minimum flight path angle at release (deg, negative = nose down)

        [Persistent]
        public double MaxDropAngle; // Maximum flight path angle at release (deg)

        [Persistent]
        public bool ParachuteDrop; // Payload is extracted and descends under parachutes; the drop angle is then its pitch, not its flight path angle

        [Persistent]
        public double MaxMass; // Maximum mass (t)

        [Persistent]
        public Vector3 MaxSize; // Size in m*m*m

        [Persistent]
        public double CostMultiplier = 1d; // Multiplier to mounting cost

        [Persistent]
        public double TimeMultiplier = 1d; // Multiplier to mounting time

        // Carrier lists are queried for every hangar vessel on every OnGUI event, so they're built once per frame.
        // Callers must not modify the returned lists.
        private static int _cacheFrame = -1;
        private static readonly Dictionary<(bool forSim, bool includeSuperseded), List<AirlaunchTechLevel>> _availableCache = new();
        private static List<AirlaunchTechLevel> _purchasableCache;

        public AirlaunchTechLevel() { }

        public AirlaunchTechLevel(ConfigNode n)
        {
            Load(n);
            if (string.IsNullOrEmpty(name))
                name = TechRequired;
            if (string.IsNullOrEmpty(title))
                title = name;
        }

        public override string ToString()
        {
            return $"{name};Alt:{MaxAltitude};Vel:{MaxVelocity}";
        }

        /// <param name="mass">Vessel mass in tonnes</param>
        /// <param name="dimensions">Vessel size in m (width, height, length)</param>
        public FitResult CheckFit(double mass, Vector3 dimensions)
        {
            if (mass > MaxMass)
                return FitResult.TooHeavy;
            if (dimensions.x > MaxSize.x | dimensions.y > MaxSize.y | dimensions.z > MaxSize.z)
                return FitResult.TooLarge;
            return FitResult.Fits;
        }

        public FitResult CheckFit(VesselProject vessel) => CheckFit(vessel.GetTotalMass(), vessel.GetShipSize());

        public bool CanLaunchVessel(VesselProject vessel, out string reason)
        {
            double mass = vessel.GetTotalMass();
            Vector3 dimensions = vessel.GetShipSize();
            reason = CheckFit(mass, dimensions) switch
            {
                FitResult.TooHeavy => $"mass {mass:0.#} t > {MaxMass:0.#} t max",
                FitResult.TooLarge => $"size {dimensions.x:0.#} x {dimensions.y:0.#} x {dimensions.z:0.#} m > {MaxSize.x:0.#} x {MaxSize.y:0.#} x {MaxSize.z:0.#} m max",
                _ => null
            };
            return reason == null;
        }

        public double ClampDropAngle(double angle) => System.Math.Max(MinDropAngle, System.Math.Min(MaxDropAngle, angle));

        /// <summary>
        /// Carriers that can only release within a few degrees of level always release level, so the angle isn't worth asking for.
        /// </summary>
        public bool HasNoticeableDropAngle => System.Math.Max(-MinDropAngle, MaxDropAngle) > 5d;

        public bool EnvelopeContains(double velocity, double altitude) =>
            velocity >= MinVelocity && velocity <= MaxVelocity && altitude >= MinAltitude && altitude <= MaxAltitude;

        /// <summary>
        /// Name of the PARTUPGRADE that has to be purchased in R&D to use this carrier.
        /// </summary>
        public string UpgradeName => "Airlaunch-" + name;

        public bool IsTechResearched => ResearchAndDevelopment.GetTechnologyState(TechRequired) == RDTech.State.Available;

        /// <summary>
        /// True if the carrier's upgrade has been purchased, or if there is no upgrade defined for it.
        /// </summary>
        public bool IsPurchased => PartUpgradeManager.Handler.GetUpgrade(UpgradeName) == null || PartUpgradeManager.Handler.IsUnlocked(UpgradeName);

        /// <summary>
        /// Usable for real launches: tech researched and upgrade purchased.
        /// </summary>
        public bool IsUnlocked => IsTechResearched && IsPurchased;

        public bool IsUnderResearch => SpaceCenterManagement.Instance.TechListHas(TechRequired);

        /// <summary>
        /// For sims: if researched/being researched
        /// Real: if unlocked
        /// </summary>
        public bool IsAvailable(bool forSim) => forSim ? IsTechResearched || IsUnderResearch : IsUnlocked;

        /// <summary>
        /// What the player has to do to get this carrier, e.g. "NB-52B (purchase in R&D)".
        /// </summary>
        public string UnlockHint => IsTechResearched ? $"{title} (purchase in R&D)" : $"{title} ({ResearchAndDevelopment.GetTechnologyTitle(TechRequired)})";

        /// <summary>
        /// Marker for carriers that can be simulated but not yet used for real launches.
        /// </summary>
        public string SimAvailabilityTag => IsUnlocked ? string.Empty : IsTechResearched ? " (not purchased)" : " (researching)";

        public static bool AnyUnderResearch() => Database.AirlaunchCarriers.Any(c => c.IsUnderResearch);

        public static bool AnyTechResearched() => Database.AirlaunchCarriers.Any(c => c.IsTechResearched);

        /// <summary>
        /// Entry cost of the carrier's upgrade, including any unpurchased prerequisites from ENTRYCOSTMODS. Before strategies and unlock credit.
        /// </summary>
        public double PurchaseCost => RealFuels.EntryCostManager.Instance != null
            ? RealFuels.EntryCostManager.Instance.ConfigEntryCost(UpgradeName)
            : PartUpgradeManager.Handler.GetUpgrade(UpgradeName)?.entryCost ?? 0d;

        /// <summary>
        /// Buys the carrier's upgrade (and its ECM prerequisites), spending unlock credit first. Same flow as other upgrade purchases outside R&D.
        /// </summary>
        public bool Purchase()
        {
            PartUpgradeHandler.Upgrade up = PartUpgradeManager.Handler.GetUpgrade(UpgradeName);
            if (up == null || IsPurchased || !IsTechResearched || RealFuels.EntryCostManager.Instance == null)
                return false;

            Harmony.RFECMPatcher.techNode = up.techRequired;
            bool success = RealFuels.EntryCostManager.Instance.PurchaseConfig(up.name);
            Harmony.RFECMPatcher.techNode = null;
            if (success)
            {
                ClearCache();
                PartUpgradeManager.Handler.SetUnlocked(up.name, true);
                GameEvents.OnPartUpgradePurchased.Fire(up);
            }
            return success;
        }

        /// <summary>
        /// Names of all carriers superseded by the given ones, following Supersedes chains (B-50 -> B-29 etc.).
        /// </summary>
        private static HashSet<string> GetSuperseded(IEnumerable<AirlaunchTechLevel> carriers)
        {
            var superseded = new HashSet<string>();
            foreach (AirlaunchTechLevel c in carriers)
            {
                string s = c.Supersedes;
                while (!string.IsNullOrEmpty(s) && superseded.Add(s))
                    s = GetByName(s)?.Supersedes;
            }
            return superseded;
        }

        private static void ClearCache()
        {
            _availableCache.Clear();
            _purchasableCache = null;
        }

        private static void ClearCacheOnNewFrame()
        {
            if (_cacheFrame != Time.frameCount)
            {
                _cacheFrame = Time.frameCount;
                ClearCache();
            }
        }

        /// <summary>
        /// Available carriers in config order, without those superseded by another available carrier unless includeSuperseded is set.
        /// </summary>
        public static IReadOnlyList<AirlaunchTechLevel> GetAvailable(bool forSim, bool includeSuperseded = false)
        {
            ClearCacheOnNewFrame();
            if (_availableCache.TryGetValue((forSim, includeSuperseded), out var cached))
                return cached;

            var available = Database.AirlaunchCarriers.Where(c => c.IsAvailable(forSim)).ToList();
            if (!includeSuperseded)
            {
                var superseded = GetSuperseded(available);
                available.RemoveAll(c => superseded.Contains(c.name));
            }
            _availableCache[(forSim, includeSuperseded)] = available;
            return available;
        }

        /// <summary>
        /// Carriers whose tech is researched but whose upgrade isn't purchased yet, without those made redundant by an unlocked carrier.
        /// </summary>
        public static IReadOnlyList<AirlaunchTechLevel> GetPurchasable()
        {
            ClearCacheOnNewFrame();
            if (_purchasableCache == null)
            {
                var superseded = GetSuperseded(Database.AirlaunchCarriers.Where(c => c.IsUnlocked));
                _purchasableCache = Database.AirlaunchCarriers.Where(c => c.IsTechResearched && !c.IsPurchased && !superseded.Contains(c.name)).ToList();
            }
            return _purchasableCache;
        }

        public static AirlaunchTechLevel GetByName(string carrierName)
        {
            if (string.IsNullOrEmpty(carrierName))
                return null;
            return Database.AirlaunchCarriers.FirstOrDefault(c => c.name == carrierName);
        }

        /// <summary>
        /// First carrier in config order (regardless of unlock state) that can lift the vessel.
        /// </summary>
        public static AirlaunchTechLevel GetFirstFittingConfig(VesselProject vessel)
        {
            return Database.AirlaunchCarriers.FirstOrDefault(c => c.CheckFit(vessel) == FitResult.Fits);
        }
    }
}
