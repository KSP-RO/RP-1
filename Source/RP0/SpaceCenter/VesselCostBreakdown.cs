using KSPCommunityFixes;
using RealFuels;
using System.Collections.Generic;
using UniLinq;

namespace RP0
{
    /// <summary>
    /// Effective cost of each part of a vessel. Identical parts share one entry.
    /// </summary>
    public class VesselCostBreakdown
    {
        public struct Entry
        {
            public string Name;

            /// <summary>
            /// Effective cost of one part, without global modifiers.
            /// </summary>
            public double EffectiveCost;

            /// <summary>
            /// Leader effects on the part's effective cost that come from its tags.
            /// </summary>
            public double EffectiveCostModifier;
        }

        private readonly Dictionary<Entry, int> _entryCounts = new Dictionary<Entry, int>();
        private readonly Dictionary<Part, Entry> _partEntries = new Dictionary<Part, Entry>();
        private readonly List<KeyValuePair<Entry, int>> _sortedEntries = new List<KeyValuePair<Entry, int>>();
        private readonly List<Part> _singlePart = new List<Part>(); // reused for GetEffectiveCost, to avoid allocations
        private ILookup<Entry, Part> _entryParts;

        /// <summary>
        /// Entries with their part count, most expensive first.
        /// </summary>
        public IReadOnlyList<KeyValuePair<Entry, int>> SortedEntries => _sortedEntries;

        public bool IsEmpty => _entryCounts.Count == 0;

        public bool TryGetEntry(Part p, out Entry entry) => _partEntries.TryGetValue(p, out entry);

        public IEnumerable<Part> GetParts(Entry entry) => _entryParts?[entry] ?? Enumerable.Empty<Part>();

        public void Update(ShipConstruct ship)
        {
            List<Part> parts = ship?.Parts;
            _entryCounts.Clear();
            _partEntries.Clear();
            _sortedEntries.Clear();
            _entryParts = null;
            if (!(parts?.Count > 0))
                return;

            for (int i = parts.Count - 1; i >= 0; --i)
            {
                Part p = parts[i];
                var entry = new Entry { Name = GetPartDisplayName(p) };
                _singlePart.Clear();
                _singlePart.Add(p);
                entry.EffectiveCost = VesselProject.GetEffectiveCost(_singlePart);
                List<string> tags = ModuleTagList.GetTags(p);
                if (tags?.Count > 0)
                    entry.EffectiveCostModifier = Leaders.LeaderUtils.GetPartEffectiveCostEffect(tags);
                else
                    entry.EffectiveCostModifier = 1;
                if (_entryCounts.TryGetValue(entry, out int value))
                    _entryCounts[entry] = value + 1;
                else
                    _entryCounts.Add(entry, 1);
                _partEntries[p] = entry;
            }
            _sortedEntries.AddRange(_entryCounts.OrderByDescending(kvp => kvp.Key.EffectiveCost * kvp.Key.EffectiveCostModifier * kvp.Value));
            _entryParts = _partEntries.ToLookup(p => p.Value, p => p.Key);
        }

        private static string GetPartDisplayName(Part p)
        {
            var toolingModule = p.FindModuleImplementingFast<ModuleTooling>();
            if (toolingModule != null)
                // for single-tooling module parts we can insert this info to help disambiguate
                return $"{p.partInfo?.title} ({toolingModule.ToolingTypeTitle}) {toolingModule.GetToolingParameterInfo()}";

            var engineModule = p.FindModuleImplementingFast<ModuleEngineConfigsBase>();
            if (engineModule != null)
                return $"{p.partInfo?.title} ({engineModule.configurationDisplay})";

            return (p.partInfo?.title == null) ? "(unknown)" : p.partInfo.title;
        }
    }
}
