using System;
using System.Collections.Generic;
using UniLinq;

namespace RP0
{
    /// <summary>
    /// Groups tooling database types into the buckets the player browses toolings by.
    /// Avionics types are grouped by category letter (all tech levels of "Avionics-N*" share one bucket).
    /// Tank types are grouped by construction (Conventional, Isogrid, Balloon, Fuselage, Service Module...),
    /// so a player can find an existing tooled diameter without picking the material first.
    /// Other types each get a bucket of their own.
    /// </summary>
    public static class ToolingBuckets
    {
        // Tank bucket keys keep the "Tank-" prefix so Parameters.GetParametersForToolingType gives them
        // the diameter/length parameters, like the database's own "Tank-*" keys.
        // Conventional, Isogrid and Fuselage each have a non-HP and an HP bucket; the rest have no HP variant.
        private const string TankConventional   = "Tank-Conventional";
        private const string TankConventionalHP = "Tank-ConventionalHP";
        private const string TankIsogrid        = "Tank-Isogrid";
        private const string TankIsogridHP      = "Tank-IsogridHP";
        private const string TankBalloon        = "Tank-Balloon";
        private const string TankFuselage       = "Tank-Fuselage";
        private const string TankFuselageHP     = "Tank-FuselageHP";
        private const string TankServiceModule  = "Tank-ServiceModule";
        private const string TankShieldedKey    = "Tank-Shielded";
        private const string TankCryogenic      = "Tank-Cryogenic";
        private const string TankOther          = "Tank-Other";

        // Every title starts with "Tank (" so the tank buckets sort together, and HP / Non-HP comes first
        // inside the brackets so the HP buckets sort next to each other, as do the Non-HP ones.
        private static readonly Dictionary<string, string> _titles = new Dictionary<string, string>
        {
            { TankConventional,   "Tank (Non-HP Conventional)" },
            { TankConventionalHP, "Tank (HP Conventional)"     },
            { TankIsogrid,        "Tank (Non-HP Isogrid)"      },
            { TankIsogridHP,      "Tank (HP Isogrid)"          },
            { TankBalloon,        "Tank (Balloon)"             },
            { TankFuselage,       "Tank (Non-HP Fuselage)"     },
            { TankFuselageHP,     "Tank (HP Fuselage)"         },
            { TankServiceModule,  "Tank (Service Module)"      },
            { TankShieldedKey,    "Tank (Shielded)"            },
            { TankCryogenic,      "Tank (Cryogenic)"           },
            { TankOther,          "Tank (Other)"               },
        };

        private static int _bucketsGeneration = -1;
        private static List<KeyValuePair<string, List<string>>> _buckets;

        private static string _entriesKey;
        private static int _entriesGeneration = -1;
        private static List<ToolingEntry> _entries;

        /// <summary>
        /// The buckets that have toolings, sorted by title, each with the database types it covers.
        /// Rebuilt only when the tooling database changes.
        /// </summary>
        public static List<KeyValuePair<string, List<string>>> GetBuckets()
        {
            int gen = ToolingDatabase.Generation;
            if (_buckets == null || _bucketsGeneration != gen)
            {
                _buckets = BuildBuckets();
                _bucketsGeneration = gen;
            }
            return _buckets;
        }

        /// <summary>
        /// The toolings of a bucket, merged over all the database types it covers. Null if the bucket has none.
        /// </summary>
        public static List<ToolingEntry> GetEntries(string bucketKey)
        {
            int gen = ToolingDatabase.Generation;
            if (_entriesKey != bucketKey || _entriesGeneration != gen)
            {
                List<string> types = GetBuckets().FirstOrDefault(b => b.Key == bucketKey).Value;
                _entries = types == null ? null : ToolingDatabase.GetMergedEntries(types);
                _entriesKey = bucketKey;
                _entriesGeneration = gen;
            }
            return _entries;
        }

        /// <summary>
        /// The title of a bucket, falling back to the tooling definition's title.
        /// </summary>
        public static string GetTitle(string bucketKey)
            => _titles.TryGetValue(bucketKey, out string t) ? t : ToolingManager.Instance.GetTitleForTooling(bucketKey);

        /// <summary>
        /// The bucket of the part's tank type, if it has toolings. Null otherwise.
        /// </summary>
        public static string GetBucketOfPart(Part p)
        {
            string tankType = ToolingPartResizer.CurrentTankType(p);
            if (string.IsNullOrEmpty(tankType))
                return null;

            string key = GetBucketKey(tankType);
            return GetBuckets().Any(b => b.Key == key) ? key : null;
        }

        /// <summary>
        /// Whether a part's tank type belongs to the bucket. Refits only change materials within one bucket.
        /// </summary>
        public static bool IsPartInBucket(Part p, string bucketKey, out string tankType)
        {
            tankType = ToolingPartResizer.CurrentTankType(p);
            return tankType != null && GetBucketKey(tankType) == bucketKey;
        }

        /// <summary>
        /// Short material names for the database types of a tooling entry, in display order.
        /// </summary>
        public static IEnumerable<string> GetMaterialLabels(IEnumerable<string> sourceTypes)
        {
            return sourceTypes.OrderBy(ExtractTrailingInt)
                              .ThenBy(MaterialLabel)
                              .Select(MaterialLabel);
        }

        /// <summary>
        /// Maps a tooling database type to the key of its bucket.
        /// </summary>
        public static string GetBucketKey(string toolingType)
        {
            string avionicsPrefix = ModuleToolingProcAvionics.MainToolingType + "-";
            if (toolingType.StartsWith(avionicsPrefix) && toolingType.Length > avionicsPrefix.Length)
                return toolingType.Substring(0, avionicsPrefix.Length + 1);

            if (!IsTankTooling(toolingType)) return toolingType;

            // Buckets without HP variants in the data.
            if (IsServiceModuleTank(toolingType)) return TankServiceModule;
            if (IsShieldedTank(toolingType))      return TankShieldedKey;
            if (IsCryoTank(toolingType))          return TankCryogenic;
            if (IsBalloonTank(toolingType))       return TankBalloon;

            bool hp = toolingType.EndsWith("-HP");
            if (IsIsogridTank(toolingType))      return hp ? TankIsogridHP      : TankIsogrid;
            if (IsFuselageTank(toolingType))     return hp ? TankFuselageHP     : TankFuselage;
            if (IsConventionalTank(toolingType)) return hp ? TankConventionalHP : TankConventional;
            return TankOther;  // legacy RF types that fit no bucket: Default, ElectricPropulsion, etc.
        }

        private static List<KeyValuePair<string, List<string>>> BuildBuckets()
        {
            var groups = new Dictionary<string, List<string>>();
            var order = new List<string>();
            foreach (string type in ToolingDatabase.toolings.Keys)
            {
                string key = GetBucketKey(type);
                if (!groups.TryGetValue(key, out List<string> list))
                {
                    list = new List<string>();
                    groups[key] = list;
                    order.Add(key);
                }
                list.Add(type);
            }
            order.Sort((a, b) => string.Compare(GetTitle(a), GetTitle(b), StringComparison.OrdinalIgnoreCase));
            var result = new List<KeyValuePair<string, List<string>>>(order.Count);
            foreach (string key in order)
                result.Add(new KeyValuePair<string, List<string>>(key, groups[key]));
            return result;
        }

        private static bool IsServiceModuleTank(string t) => t == "ServiceModule" || t.StartsWith("SM-");
        private static bool IsShieldedTank(string t)      => t == "TankShielded";
        private static bool IsCryoTank(string t)          => t == "Cryogenic" || t == "BalloonCryo";
        private static bool IsIsogridTank(string t)       => t.StartsWith("Tank-Iso-");
        private static bool IsBalloonTank(string t)       => t.StartsWith("Tank-Balloon-") || t == "Balloon";
        private static bool IsFuselageTank(string t)      => t == "Fuselage";
        private static bool IsConventionalTank(string t)  => t.StartsWith("Tank-Sep-");

        // RF TANK_DEFINITION names that RP-1 patches (see GameData/RP-1/ProcCosts.cfg), plus the RP-1
        // tank tooling families. Anything else is not a tank, so the Conventional fallback doesn't take
        // ProcAvionics, PayloadFairing, Structural, Battery, CrewTube and the like.
        // "Structural" is left out on purpose: it is the tooling type of proceduralStructural,
        // proceduralNoseCone and ROT-ModularCargoBay (and the legacy RF Structural tank type), and gets
        // a bucket of its own so structural skin toolings can be found without picking a material first.
        private static bool IsTankTooling(string toolingType)
        {
            if (toolingType.StartsWith("Tank-") || toolingType.StartsWith("SM-")) return true;
            switch (toolingType)
            {
                case "Default":
                case "Cryogenic":
                case "Fuselage":
                case "ServiceModule":
                case "Balloon":
                case "BalloonCryo":
                case "ElectricPropulsion":
                case "TankShielded":
                    return true;
                default:
                    return false;
            }
        }

        // Drops the construction part of Tank-* keys, since the bucket title already says it.
        // SM-* keeps its numeral suffix. Other dashed keys (Avionics-N3) drop the prefix; plain names stay.
        //   "Tank-Sep-Al"      -> "Al"
        //   "Tank-Iso-AlCu-HP" -> "AlCu"   (the bucket title says HP)
        //   "SM-II"            -> "SM-II"  (a bare numeral would be ambiguous)
        //   "Avionics-N3"      -> "N3"
        //   "Cryogenic"        -> "Cryogenic"
        private static string MaterialLabel(string sourceType)
        {
            if (sourceType.StartsWith("Tank-"))
            {
                string rest = sourceType.Substring(5);
                int dash = rest.IndexOf('-');
                string material = dash >= 0 ? rest.Substring(dash + 1) : rest;
                if (material.EndsWith("-HP")) material = material.Substring(0, material.Length - 3);
                return material;
            }
            if (sourceType.StartsWith("SM-")) return sourceType;
            int dashG = sourceType.IndexOf('-');
            return dashG >= 0 ? sourceType.Substring(dashG + 1) : sourceType;
        }

        // The trailing number of a key, so "Avionics-N3" sorts before "Avionics-N10".
        private static int ExtractTrailingInt(string s)
        {
            int i = s.Length;
            while (i > 0 && char.IsDigit(s[i - 1])) i--;
            return i < s.Length && int.TryParse(s.Substring(i), out int n) ? n : 0;
        }
    }
}
