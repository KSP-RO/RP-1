using System.Collections.Generic;
using UniLinq;
using ROUtils.DataTypes;

namespace RP0
{
    public class LCSpaceCenter : IConfigNode
    {
        [Persistent]
        public string KSCName;
        [Persistent]
        public int Engineers = 0;
        public int UnassignedEngineers => Engineers - LaunchComplexes.Sum(lc => lc.Engineers);
        [Persistent(name = "ActiveLaunchComplexIndex")]
        public int LCIndex = 0;

        [Persistent]
        public PersistentList<LaunchComplex> LaunchComplexes = new PersistentList<LaunchComplex>();
        [Persistent]
        public PersistentObservableList<LCConstructionProject> LCConstructions = new PersistentObservableList<LCConstructionProject>();
        [Persistent]
        public PersistentObservableList<FacilityUpgradeProject> FacilityUpgrades = new PersistentObservableList<FacilityUpgradeProject>();

        public List<ConstructionProject> Constructions = new List<ConstructionProject>();

        private bool _allowRecalcConstructions = true;

        public const int HangarIndex = 0;
        public LaunchComplex Hangar => LaunchComplexes[HangarIndex];

        public string AssociatedGroundStation => KSCSwitcherInterop.GetGroundStationForKSC(KSCName);

        void added(int idx, ConstructionProject item) { Constructions.Add(item); }
        void removed(int idx, ConstructionProject item) { Constructions.Remove(item); }
        void updated()
        {
            if (_allowRecalcConstructions) RecalculateBuildRates(false);
            MaintenanceHandler.Instance?.ScheduleMaintenanceUpdate();
        }

        private void AddListeners()
        {
            LCConstructions.Added += added;
            LCConstructions.Removed += removed;
            LCConstructions.Updated += updated;
            FacilityUpgrades.Added += added;
            FacilityUpgrades.Removed += removed;
            FacilityUpgrades.Updated += updated;
        }

        public LCSpaceCenter()
        {
            AddListeners();
        }

        public LCSpaceCenter(string name)
        {
            KSCName = name;

            AddListeners();
        }

        public LaunchComplex ActiveLC => LaunchComplexes.Count > LCIndex ? LaunchComplexes[LCIndex] : null;

        public int LaunchComplexCount
        {
            get
            {
                int count = 0;
                foreach (LaunchComplex lc in LaunchComplexes)
                    if (lc.IsOperational) 
                        ++count;
                return count;
            }
        }

        public int LaunchComplexCountPad
        {
            get
            {
                int count = 0;
                foreach (LaunchComplex lc in LaunchComplexes)
                    if (lc.IsOperational && lc.LCType == LaunchComplexType.Pad)
                        ++count;
                return count;
            }
        }

        public bool IsAnyLCOperational
        {
            get
            {
                {
                    for (int i = LaunchComplexes.Count; i-- > 1;)
                        if (LaunchComplexes[i].IsOperational)
                            return true;

                    return false;
                }
            }
        }

        public bool IsEmpty => !FacilityUpgrades.Any() && !LCConstructions.Any() && LaunchComplexes.Count == 1 && Hangar.IsEmpty;

        public override string ToString() => KSCName;

        public void EnsureStartingLaunchComplexes()
        {
            if (LaunchComplexes.Count > 0) return;

            LaunchComplex sph = new LaunchComplex(LCData.StartingHangar, this);
            sph.IsOperational = true;
            LaunchComplexes.Add(sph);
        }

        public void RecalculateBuildRates(bool all = true)
        {
            if(all)
                foreach (LaunchComplex lc in LaunchComplexes)
                    lc.RecalculateBuildRates();

            for (int j = 0; j < Constructions.Count; j++)
                Constructions[j].UpdateBuildRate(j);
        }

        public void SwitchToPrevLaunchComplex(bool padOnly = false) => SwitchLaunchComplex(false, padOnly);
        public void SwitchToNextLaunchComplex(bool padOnly = false) => SwitchLaunchComplex(true, padOnly);

        public int SwitchLaunchComplex(bool forwardDirection, bool padOnly, int startIndex = -1)
        {
            if (LaunchComplexCount < 2) return startIndex < 0 ? LCIndex : startIndex;

            startIndex = GetLaunchComplexIdxToSwitchTo(forwardDirection, padOnly, startIndex);
            SwitchLaunchComplex(startIndex);

            return startIndex;
        }

        public void SwitchLaunchComplex(int LC_index, bool updateDestrNode = true)
        {
            if (LC_index >= 0 && LC_index == LCIndex)
                return;

            // The scene buildings still show the outgoing LC's pad, so save them before the index changes
            if (updateDestrNode)
                ActiveLC?.ActiveLPInstance?.RefreshDestructionNode();

            if (LC_index < 0)
            {
                LC_index = LCIndex;
            }
            else
            {
                LCIndex = LC_index;
            }

            if (HighLogic.LoadedSceneIsEditor)
            {
                if (!SpaceCenterManagement.EditorShipEditingMode)
                    SpaceCenterManagement.Instance.EditorVessel.LCID = SpaceCenterManagement.Instance.ActiveSC.ActiveLC.ID;
                SpaceCenterManagement.Instance.StartCoroutine(CallbackUtil.DelayedCallback(0.02f, Harmony.PatchEngineersReport.UpdateCraftStats));
            }

            LaunchComplexes[LC_index].SwitchLaunchPad(-1, false);
        }

        public int GetLaunchComplexIdxToSwitchTo(bool forwardDirection, bool padOnly, int startIndex = -1)
        {
            if (LaunchComplexCount < 2) return startIndex < 0 ? LCIndex : startIndex;

            if (startIndex < 0)
                startIndex = LCIndex;

            LaunchComplex lc;
            int count = LaunchComplexes.Count;
            do
            {
                if (forwardDirection)
                {
                    ++startIndex;
                    if (startIndex == count)
                        startIndex = 0;
                }
                else
                {
                    if (startIndex == 0)
                        startIndex = count;
                    --startIndex;
                }
                lc = LaunchComplexes[startIndex];
            } while (!lc.IsOperational || (padOnly && lc.LCType != LaunchComplexType.Pad));

            return startIndex;
        }

        public bool SwitchToLaunchComplex(System.Guid lcid, bool skipDisabled = true)
        {
            for (int i = 0; i < LaunchComplexes.Count; ++i)
            {
                if (!LaunchComplexes[i].IsOperational && skipDisabled)
                    continue;

                if (LaunchComplexes[i].ID == lcid)
                {
                    SwitchLaunchComplex(i);
                    return true;
                }
            }

            return false;
        }

        public void SwapLaunchComplexes(int indexA, int indexB)
        {
            if (indexA == indexB) return;
            if (indexA == HangarIndex || indexB == HangarIndex) return;
            var temp = LaunchComplexes[indexA];
            LaunchComplexes[indexA] = LaunchComplexes[indexB];
            LaunchComplexes[indexB] = temp;
            if (LCIndex == indexA) LCIndex = indexB;
            else if (LCIndex == indexB) LCIndex = indexA;
        }

        /// <summary>
        /// The hangar stays first, so the LC right after it can't move up.
        /// </summary>
        public bool CanMoveLaunchComplexUp(int index) => index != HangarIndex && index > HangarIndex + 1;

        public bool CanMoveLaunchComplexDown(int index) => index != HangarIndex && index < LaunchComplexes.Count - 1;

        public bool CanMoveLaunchComplexUp(LaunchComplex lc) => CanMoveLaunchComplexUp(LaunchComplexes.IndexOf(lc));

        public bool CanMoveLaunchComplexDown(LaunchComplex lc) => CanMoveLaunchComplexDown(LaunchComplexes.IndexOf(lc));

        /// <summary>
        /// Moves the LC one place up (-1) or down (+1) in the list, when it can move there.
        /// </summary>
        public void MoveLaunchComplex(LaunchComplex lc, int by)
        {
            int index = LaunchComplexes.IndexOf(lc);
            if (by < 0 ? CanMoveLaunchComplexUp(index) : CanMoveLaunchComplexDown(index))
                SwapLaunchComplexes(index, index + (by < 0 ? -1 : 1));
        }

        /// <summary>
        /// Some engineers are unassigned, or assigned to an operational LC that has nothing to do.
        /// </summary>
        public bool HasIdleEngineers
        {
            get
            {
                // This reimplements FreeEngineers for speed, since we also have to check LCs for idle
                int engCount = Engineers;
                foreach (var lc in LaunchComplexes)
                {
                    if (!lc.IsOperational || lc.Engineers == 0)
                        continue;

                    engCount -= lc.Engineers;

                    if (!lc.IsActive)
                        return true;
                }

                return engCount > 0;
            }
        }

        public void Save(ConfigNode node)
        {
            RP0Debug.Log("Saving KSC " + KSCName);
            ConfigNode.CreateConfigFromObject(this, node);
        }

        public void Load(ConfigNode node)
        {
            _allowRecalcConstructions = false;
            ConfigNode.LoadObjectFromConfig(this, node);
            foreach (var lc in LaunchComplexes)
            {
                // This will link to us
                // and add the padconstructions
                lc.PostLoad(this);
            }
            _allowRecalcConstructions = true;
        }
    }
}

/*
    KerbalConstructionTime (c) by Michael Marvin, Zachary Eck

    KerbalConstructionTime is licensed under a
    Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International License.

    You should have received a copy of the license along with this
    work. If not, see <http://creativecommons.org/licenses/by-nc-sa/4.0/>.
*/
