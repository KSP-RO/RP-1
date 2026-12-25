using System;
using System.Collections.Generic;
using UnityEngine;
using ROUtils;

namespace RP0
{
    /// <summary>
    /// The stats the player picks for a new launch complex, or for modifying an existing one, and what building them
    /// costs. Call Update after changing the stats to refresh the costs.
    /// </summary>
    public class LCDesign
    {
        // Cap the amount of characters that can be entered into the fields below. Without a limit the
        // resulting costs (and thus construction times) can grow large enough to break the date formatting.
        public const int MaxTonnageChars = 6;
        public const int MaxSizeChars = 4;
        public const int MaxResourceChars = 7;

        /// <summary>
        /// Smallest amount of a resource that a design sized for a vessel supports.
        /// </summary>
        private const double MinResourceVolume = 250d;

        public enum ValidationResult { Valid, NoSize, InvalidTonnage, AboveUpgradeLimit, BelowDowngradeLimit, LCBusy, NoName, NameTaken }

        public enum CommitResult
        {
            /// <summary>
            /// The LC was built at once, outside career games.
            /// </summary>
            Built,
            /// <summary>
            /// The LC was modified at once, outside career games.
            /// </summary>
            Modified,
            ConstructionStarted,
            /// <summary>
            /// The LC is being modified. Its engineers were unassigned.
            /// </summary>
            RenovationStarted,
            /// <summary>
            /// Nothing was done: the LC has vessels that the new stats don't support.
            /// </summary>
            VesselsUnsupported,
        }

        public readonly LCData Data = new LCData();

        /// <summary>
        /// Assign free engineers to the LC when its construction or renovation completes.
        /// </summary>
        public bool AssignEngineersOnComplete = true;

        /// <summary>
        /// Tonnage needed by the vessel the design was last fitted to on an existing LC. Lighter vessels added later
        /// can't lower the design below it.
        /// </summary>
        private float _requiredTonnage = 0;

        private readonly List<string> _resourceNames = new List<string>();
        private LaunchComplexType _resourceNamesLCType;

        /// <summary>
        /// Resources that an LC of the design's type can support. Updated by RefreshResourceNames.
        /// </summary>
        public IReadOnlyList<string> ResourceNames => _resourceNames;

        /// <summary>
        /// Smallest vessel mass the design supports. 0 when the stats aren't valid numbers or for the hangar.
        /// </summary>
        public float MinTonnage { get; private set; }

        /// <summary>
        /// Cost of building the design, or of the modification. Without currency modifiers.
        /// </summary>
        public double TotalCost { get; private set; }

        /// <summary>
        /// Cost of the LC that is modified, 0 for a new LC.
        /// </summary>
        public double OldTotalCost { get; private set; }

        // Only set when TotalCost is above 0.
        public double BuildTime { get; private set; }
        /// <summary>
        /// Cost of building the design after currency modifiers.
        /// </summary>
        public double BuildCost { get; private set; }
        public double BuildCostPerDay { get; private set; }
        /// <summary>
        /// Cost of each pad past the first, without currency modifiers.
        /// </summary>
        public double AdditionalPadCost { get; private set; }
        public bool HasUpkeep { get; private set; }
        /// <summary>
        /// Upkeep of the LC with the design's stats, after currency modifiers.
        /// </summary>
        public double DailyUpkeep { get; private set; }

        /// <summary>
        /// Cost of each pad past the first after currency modifiers. Only valid when TotalCost is above 0.
        /// </summary>
        public double AdditionalPadBuildCost => -CurrencyUtils.Funds(TransactionReasonsRP0.StructureConstructionLC, -AdditionalPadCost);

        // The pads of a modified LC that are still being built get this cost
        private double _padConstructionCost;

        public int MaxEngineers => LaunchComplex.MaxEngineersCalc(Data.massMax, Data.sizeMax, Data.isHumanRated);

        public bool IsAboveUpgradeLimit => (int)Data.MaxPossibleMass < Data.massMax;
        public bool IsBelowDowngradeLimit => (int)Data.MinPossibleMass > Data.massMax;

        public bool IsEditorVesselBelowMinTonnage => HighLogic.LoadedSceneIsEditor && SpaceCenterManagement.Instance.EditorVessel.mass < MinTonnage;

        /// <summary>
        /// Daily upkeep of an existing LC after currency modifiers. Pads that are still being built don't count.
        /// </summary>
        public static double GetDailyUpkeep(LaunchComplex lc)
        {
            bool isHangar = lc.LCType == LaunchComplexType.Hangar;
            lc.Stats.GetCostStats(out double padCost, out double vabCost, out double resCost);
            double padCount = isHangar ? 0d : lc.LaunchPadCount;
            double upkeep = Math.Max(0d, MaintenanceHandler.Instance.ComputeDailyMaintenanceCost(vabCost + resCost + padCost * padCount, isHangar ? FacilityMaintenanceType.Hangar : FacilityMaintenanceType.LC));
            return -CurrencyUtils.Funds(TransactionReasonsRP0.StructureRepairLC, -upkeep);
        }

        public void SetFrom(LaunchComplex lc)
        {
            Data.SetFrom(lc);
        }

        /// <summary>
        /// Sets the stats to fit the vessel. Without an LC this designs a new pad LC, otherwise the LC's type and
        /// its upgrade limits are kept.
        /// </summary>
        public void SetFromVessel(VesselProject vp, LaunchComplex lc = null)
        {
            Data.sizeMax.z = Mathf.Ceil(vp.ShipSize.z * 1.2f);
            Data.sizeMax.x = Mathf.Ceil(vp.ShipSize.x * 1.2f);
            Data.sizeMax.y = Mathf.Ceil(vp.ShipSize.y * 1.1f);
            Data.isHumanRated = vp.humanRated;
            if (lc == null)
            {
                Data.massMax = Mathf.Ceil(vp.mass * 1.1f);
                if (vp.mass < 1f) // special case
                    Data.massMax = 1f;

                Data.Name = $"Launch Complex {(SpaceCenterManagement.Instance.ActiveSC.LaunchComplexes.Count)}";
                Data.massOrig = Data.massMax;
                Data.lcType = LaunchComplexType.Pad;
            }
            else
            {
                Data.Name = lc.Name;
                Data.massOrig = lc.Stats.massOrig;
                Data.lcType = lc.LCType;
                if (Data.lcType != LaunchComplexType.Pad)
                {
                    Data.massMax = lc.Stats.massMax;
                }
                else
                {
                    Data.massMax = Mathf.Ceil(vp.mass * 1.1f);

                    if (Data.massMax > Data.MaxPossibleMass)
                    {
                        if (vp.mass <= Data.MaxPossibleMass)
                            Data.massMax = Data.MaxPossibleMass;
                    }
                    else if (Data.massMax < Data.MinPossibleMass)
                    {
                        Data.massMax = lc.MassMax;
                        if (vp.mass < Data.MassMin)
                        {
                            Data.massMax = Data.MinPossibleMass;
                            if (vp.mass < Data.MassMin)
                            {
                                // oh well. Set what we want, and let the user see the validate fail.
                                Data.massMax = Mathf.Ceil((float)(vp.mass * 1.1d));
                            }
                        }
                    }
                    if (vp.mass < 1f) // special case
                        Data.massMax = 1f;
                }
            }

            Data.resourcesHandled.Clear();
            foreach (var kvp in vp.resourceAmounts)
            {
                if (kvp.Value * PartResourceLibrary.Instance.GetDefinition(kvp.Key).density > vp.GetTotalMass() * Formula.ResourceValidationRatioOfVesselMassMin)
                    Data.resourcesHandled.Add(kvp.Key, Math.Max(MinResourceVolume, Math.Ceiling(kvp.Value * 1.1d)));
            }
        }

        /// <summary>
        /// Widens the stats so that they also support the vessel. With an LC, starts from that LC's stats.
        /// Without one, adds to the current stats, and skips a vessel too light for them if fitting it would
        /// go below the tonnage needed by the vessel the design was last fitted to on an LC.
        /// </summary>
        /// <returns>False if the vessel was skipped and nothing changed</returns>
        public bool AddVesselSupport(VesselProject vp, LaunchComplex lc)
        {
            if (lc == null)
            {
                if (vp.mass < Data.MassMin && LCData.CalcMassMaxFromMin(vp.mass) < _requiredTonnage)
                    return false;
                Data.isHumanRated |= vp.humanRated;
            }
            else
            {
                SetFrom(lc);
            }

            if (Data.sizeMax.z < vp.ShipSize.z)
                Data.sizeMax.z = Mathf.Ceil(vp.ShipSize.z * 1.1f);
            if (Data.sizeMax.x < vp.ShipSize.x)
                Data.sizeMax.x = Mathf.Ceil(vp.ShipSize.x * 1.1f);
            if (Data.sizeMax.y < vp.ShipSize.y)
                Data.sizeMax.y = Mathf.Ceil(vp.ShipSize.y * 1.1f);

            if (Data.massMax < vp.mass)
            {
                float desiredMass = Mathf.Ceil(vp.mass * 1.1f);
                Data.massMax = Math.Min(desiredMass, Data.MaxPossibleMass);
                // If we still fail, just set it.
                if (Data.massMax < vp.mass)
                    Data.massMax = desiredMass;
            }
            else if (Data.MassMin > vp.mass)
            {
                Data.massMax = Math.Max(Data.MinPossibleMass, LCData.CalcMassMaxFromMin(vp.mass * 0.9f));
                if (vp.mass < Data.MassMin)
                {
                    Data.massMax = Data.MinPossibleMass;
                    if (vp.mass < Data.MassMin)
                    {
                        // oh well. Set what we want, and let the user see the validate fail.
                        Data.massMax = Mathf.Ceil((float)(vp.mass * 1.1d));
                    }
                }
            }

            if (lc != null)
                _requiredTonnage = Data.massMax;

            Data.isHumanRated |= vp.humanRated;
            foreach (var kvp in vp.resourceAmounts)
            {
                if (kvp.Value * PartResourceLibrary.Instance.GetDefinition(kvp.Key).density > vp.GetTotalMass() * Formula.ResourceValidationRatioOfVesselMassMin)
                {
                    Data.resourcesHandled.TryGetValue(kvp.Key, out double oldAmount);
                    if (oldAmount < kvp.Value)
                        Data.resourcesHandled[kvp.Key] = Math.Max(MinResourceVolume, Math.Ceiling(kvp.Value * 1.1d));
                }
            }
            return true;
        }

        /// <summary>
        /// Rebuilds the resource list if it is empty or was built for another LC type.
        /// The ignored resources differ between hangars and pads.
        /// </summary>
        /// <returns>True if the list was rebuilt</returns>
        public bool RefreshResourceNames()
        {
            if (_resourceNames.Count > 0 && _resourceNamesLCType == Data.lcType)
                return false;

            _resourceNames.Clear();
            _resourceNamesLCType = Data.lcType;

            LCResourceType ignoredResType = Data.lcType == LaunchComplexType.Hangar ? LCResourceType.HangarIgnore : LCResourceType.PadIgnore;
            foreach (var kvp in Database.ResourceInfo.LCResourceTypes)
            {
                if ((kvp.Value & LCResourceType.Fuel) != 0 && (kvp.Value & ignoredResType) == 0)
                    _resourceNames.Add(kvp.Key);
            }
            return true;
        }

        /// <summary>
        /// Sets the supported amount of a resource, rounded up. An amount that isn't above 0 removes the support.
        /// </summary>
        public void SetResourceAmount(string resourceName, double amount)
        {
            if (amount > 0d)
                Data.resourcesHandled[resourceName] = Math.Ceiling(amount);
            else
                Data.resourcesHandled.Remove(resourceName);
        }

        /// <summary>
        /// Applies the fixed stats of the design and refreshes the costs.
        /// A new LC is always a pad LC. The hangar keeps its tonnage and is always human-rated.
        /// </summary>
        /// <param name="existingLC">The LC to modify, null for a new LC</param>
        /// <param name="limitsParsed">Whether the tonnage and size limits are valid numbers. If not, the costs are 0.</param>
        public void Update(LaunchComplex existingLC, bool limitsParsed)
        {
            bool isModify = existingLC != null;
            bool isHangar = isModify && existingLC.LCType == LaunchComplexType.Hangar;
            if (!isModify)
                Data.lcType = LaunchComplexType.Pad;
            if (isHangar)
            {
                Data.isHumanRated = true;
                Data.massMax = existingLC.MassMax;
            }

            double oldVABCost = 0, oldPadCost = 0, lpMult = 1;
            if (isModify)
            {
                existingLC.Stats.GetCostStats(out oldPadCost, out oldVABCost, out _); // we'll compute resource cost delta ourselves
                lpMult = isHangar ? 0d : existingLC.LaunchPadCount; // i.e. skip pads that are building, since we'll change their PadConstructions
            }

            double curPadCost = 0;
            double curVABCost = 0;
            double curResCost = 0;
            MinTonnage = 0f;
            if (limitsParsed)
            {
                Data.GetCostStats(out curPadCost, out curVABCost, out curResCost);

                if (!isHangar)
                    MinTonnage = Data.MassMin;
            }

            if (!isHangar)
                Data.massOrig = isModify ? existingLC.MassOrig : Data.massMax;

            double totalCost = 0;
            if (!isHangar)
            {
                if (curPadCost > oldPadCost)
                    totalCost = curPadCost - oldPadCost;
                else
                    totalCost = (oldPadCost - curPadCost) * 0.5d;
                // Modify case: Additional pads cost less to build, so cost less to modify.
                if (lpMult > 1)
                    totalCost *= 1d + (lpMult - 1d) * Database.SettingsSC.AdditionalPadCostMult;
            }

            double oldTotalCost;
            if (isModify)
            {
                // Enforce a min cost for pad size changes
                const double minPadModifyCost = 1000d;
                if (!isHangar && !Mathf.Approximately(existingLC.MassMax, Data.massMax) && totalCost < minPadModifyCost)
                    totalCost = minPadModifyCost;

                double heightAbs = Math.Abs(Data.sizeMax.y - existingLC.SizeMax.y);
                double costScalingFactor = isHangar ? 500d : UtilMath.LerpUnclamped(100d, 1000d, UtilMath.InverseLerp(10d, 55d, UtilMath.Clamp(Data.massOrig, 10d, 50d)));
                double renovateCost = Math.Abs(curVABCost - oldVABCost)
                    + heightAbs * costScalingFactor
                    + Math.Abs(Data.sizeMax.x - existingLC.SizeMax.x) * costScalingFactor * 0.5d
                    + Math.Abs(Data.sizeMax.z - existingLC.SizeMax.z) * costScalingFactor * 0.5d;

                //// moving the roof
                //if (heightAbs > 0.1d)
                //    renovateCost += 3000d;

                if (curVABCost < oldVABCost)
                    renovateCost *= 0.5d;

                if (curVABCost > oldVABCost && renovateCost > curVABCost)
                    renovateCost = curVABCost;

                totalCost += renovateCost + Data.ResModifyCost(existingLC.Stats);
                oldTotalCost = existingLC.Stats.GetCostStats(out _, out _, out _);
            }
            else
            {
                totalCost += curVABCost + curResCost;
                oldTotalCost = 0d;
            }

            TotalCost = totalCost;
            OldTotalCost = oldTotalCost;
            _padConstructionCost = curPadCost;
            BuildTime = 0d;
            BuildCost = 0d;
            BuildCostPerDay = 0d;
            AdditionalPadCost = 0d;
            HasUpkeep = false;
            DailyUpkeep = 0d;
            if (totalCost > 0)
            {
                double totalCostForMaintenance = curVABCost + curResCost;
                if (!isHangar)
                    totalCostForMaintenance += curPadCost * lpMult;

                // Additional pads cost less
                curPadCost *= Database.SettingsSC.AdditionalPadCostMult;
                AdditionalPadCost = curPadCost;
                _padConstructionCost = curPadCost;

                BuildTime = ConstructionProject.CalculateBuildTime(totalCost, oldTotalCost, SpaceCenterFacility.LaunchPad, null);
                BuildCost = -CurrencyUtils.Funds(TransactionReasonsRP0.StructureConstructionLC, -totalCost);
                BuildCostPerDay = BuildCost * 86400d / BuildTime;

                double projectedMaintenance = MaintenanceHandler.Instance?.ComputeDailyMaintenanceCost(totalCostForMaintenance, isHangar ? FacilityMaintenanceType.Hangar : FacilityMaintenanceType.LC) ?? 0;
                if (projectedMaintenance > 0d)
                {
                    HasUpkeep = true;
                    DailyUpkeep = -CurrencyUtils.Funds(TransactionReasonsRP0.StructureRepairLC, -projectedMaintenance);
                }
            }
        }

        /// <summary>
        /// The existing LC whose efficiency the design is closest to, and the efficiency an LC with the design's
        /// stats would start with.
        /// </summary>
        public LCEfficiencyPreview GetEfficiencyPreview()
        {
            var preview = new LCEfficiencyPreview();
            preview.Closest = LCEfficiency.FindClosest(Data, out preview.Closeness);
            if (preview.IsShared)
                preview.StartingEfficiency = preview.Closest.Efficiency;
            else
                preview.StartingEfficiency = preview.Closeness > 0 ? Math.Max(LCEfficiency.MinEfficiency, preview.Closest.PostClosenessStartingEfficiency(preview.Closeness)) : LCEfficiency.MinEfficiency;
            return preview;
        }

        /// <param name="existingLC">The LC to modify, null for a new LC</param>
        public ValidationResult Validate(LaunchComplex existingLC)
        {
            if (Data.sizeMax == Vector3.zero)
                return ValidationResult.NoSize;

            if (existingLC != null && existingLC.LCType == LaunchComplexType.Hangar)
                return ValidationResult.Valid;

            if (Data.GetPadFracLevel() == -1 || Data.massMax == 0)
            {
                RP0Debug.Log($"Invalid LC tonnage set, fractional: {Data.GetPadFracLevel()}, tonnageLimit {Data.massMax}");
                return ValidationResult.InvalidTonnage;
            }

            if (existingLC != null && !Data.IsMassWithinUpAndDowngradeMargins)
            {
                RP0Debug.Log($"LC tonnage exceeding upgrade margins, fractional: {Data.GetPadFracLevel()}, tonnageLimit {Data.massMax}, orig {(existingLC != null ? existingLC.MassOrig : -1f)}");
                return !Data.IsMassWithinUpgradeMargin ? ValidationResult.AboveUpgradeLimit : ValidationResult.BelowDowngradeLimit;
            }

            if (existingLC != null && !existingLC.CanModifyReal)
            {
                RP0Debug.Log($"Can't modify LC, recon_rollout in progress");
                return ValidationResult.LCBusy;
            }

            // Don't bother with name if it's a modify.
            if (existingLC != null)
                return ValidationResult.Valid;

            if (string.IsNullOrEmpty(Data.Name))
                return ValidationResult.NoName;

            for (int i = 0; i < SpaceCenterManagement.Instance.ActiveSC.LaunchComplexes.Count; i++)
            {
                var lp = SpaceCenterManagement.Instance.ActiveSC.LaunchComplexes[i];
                if (string.Equals(lp.Name, Data.Name, StringComparison.OrdinalIgnoreCase))
                    return ValidationResult.NameTaken;
            }

            return ValidationResult.Valid;
        }

        /// <summary>
        /// Whether the vessel in the editor would not fit an LC with the design's stats. Always false outside the editor.
        /// </summary>
        public bool IsIncompatibleWithEditorVessel()
        {
            return HighLogic.LoadedSceneIsEditor && !SpaceCenterManagement.Instance.EditorVessel.MeetsFacilityRequirements(Data, null);
        }

        /// <summary>
        /// Vessels in the LC's build list and storage that the design's stats don't support.
        /// </summary>
        public List<VesselProject> FindUnsupportedVessels(LaunchComplex lc)
        {
            var vessels = new List<VesselProject>();
            foreach (var vp in lc.BuildList)
            {
                if (!vp.MeetsFacilityRequirements(Data, null))
                    vessels.Add(vp);
            }
            foreach (var vp in lc.Warehouse)
            {
                if (!vp.MeetsFacilityRequirements(Data, null))
                    vessels.Add(vp);
            }

            return vessels;
        }

        /// <summary>
        /// Builds a new LC with the design's stats, or modifies existingLC to them, using the costs of the last Update.
        /// In career games this starts a construction, otherwise it happens at once.
        /// </summary>
        /// <param name="existingLC">The LC to modify, null for a new LC. Must be the active LC.</param>
        /// <param name="unsupportedVessels">With VesselsUnsupported, the vessels the new stats don't support</param>
        public CommitResult Commit(LaunchComplex existingLC, out List<VesselProject> unsupportedVessels)
        {
            bool isModify = existingLC != null;
            unsupportedVessels = null;
            if (isModify)
            {
                unsupportedVessels = FindUnsupportedVessels(existingLC);
                if (unsupportedVessels.Count > 0)
                    return CommitResult.VesselsUnsupported;
            }

            SpaceCenterManagement.Instance.StarterLCBuilding |= !isModify;

            if (!KSPUtils.CurrentGameIsCareer())
            {
                RP0Debug.Log($"Building/Modifying launch complex {Data.Name}");
                if (isModify)
                {
                    existingLC.Modify(Data, Guid.NewGuid());
                    return CommitResult.Modified;
                }

                SpaceCenterManagement.Instance.ActiveSC.LaunchComplexes.Add(new LaunchComplex(Data, SpaceCenterManagement.Instance.ActiveSC)
                {
                    IsOperational = true
                });
                return CommitResult.Built;
            }

            RP0Debug.Log($"Building/Modifying launch complex {Data.Name}");
            LaunchComplex lc;
            int engineers = isModify ? existingLC.Engineers : LaunchComplex.MaxEngineersCalc(Data.massMax, Data.sizeMax, Data.isHumanRated);
            if (isModify)
            {
                lc = existingLC;
                if (SpaceCenterManagement.Instance.staffTarget.LCID == lc.ID)
                    SpaceCenterManagement.Instance.staffTarget.Clear();
                KCTUtilities.ChangeEngineers(lc, -engineers);
                SpaceCenterManagement.Instance.ActiveSC.SwitchToPrevLaunchComplex();

                // We have to update any ongoing pad constructions too
                foreach (var pc in lc.PadConstructions)
                {
                    pc.SetBP(_padConstructionCost, 0d);
                    pc.cost = _padConstructionCost;
                }
                lc.IsOperational = false;
                lc.RecalculateBuildRates();
            }
            else
            {
                lc = new LaunchComplex(Data, SpaceCenterManagement.Instance.ActiveSC);
                lc.IsOperational = false;
                SpaceCenterManagement.Instance.ActiveSC.LaunchComplexes.Add(lc);
            }

            var modData = new LCData();
            modData.SetFrom(Data);
            var lcConstr = new LCConstructionProject
            {
                lcID = lc.ID,
                cost = TotalCost,
                name = Data.Name,
                isModify = isModify,
                modId = isModify ? Guid.NewGuid() : lc.ModID,
                lcData = modData
            };
            lcConstr.SetBP(TotalCost, OldTotalCost);
            if (AssignEngineersOnComplete)
                lcConstr.engineersToReadd = engineers;
            SpaceCenterManagement.Instance.ActiveSC.LCConstructions.Add(lcConstr);

            try
            {
                SCMEvents.OnLCConstructionQueued?.Fire(lcConstr, lc);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }

            return isModify ? CommitResult.RenovationStarted : CommitResult.ConstructionStarted;
        }
    }

    public struct LCEfficiencyPreview
    {
        /// <summary>
        /// Efficiency of the existing LCs closest to the design. Null when none is close at all.
        /// </summary>
        public LCEfficiency Closest;

        /// <summary>
        /// How close the design is to Closest, 0 to 1.
        /// </summary>
        public double Closeness;

        /// <summary>
        /// The design would share the efficiency of Closest, gains included.
        /// </summary>
        public bool IsShared => Closeness == 1d;

        public double StartingEfficiency;
    }
}
