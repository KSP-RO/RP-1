using System;
using System.Collections.Generic;
using UniLinq;
using ROUtils;

namespace RP0
{
    /// <summary>
    /// Whether the active launch complex suits the editor, and if not, what the player can switch to.
    /// </summary>
    public enum EditorLCState
    {
        /// <summary>
        /// A rocket LC is active in the VAB, or the Hangar in the SPH.
        /// </summary>
        RightType,
        /// <summary>
        /// The Hangar is active in the VAB and a rocket LC is operational.
        /// </summary>
        CanSwitchToLC,
        /// <summary>
        /// The Hangar is active in the VAB and the Hangar is the only launch complex.
        /// </summary>
        NoLC,
        /// <summary>
        /// The Hangar is active in the VAB, other launch complexes exist but none of them is operational.
        /// </summary>
        NoLCSomeConstructing,
        /// <summary>
        /// A rocket LC is active in the SPH and the Hangar is operational.
        /// </summary>
        CanSwitchToHangar,
        /// <summary>
        /// A rocket LC is active in the SPH and the Hangar is being modified.
        /// </summary>
        HangarUnavailable
    }

    /// <summary>
    /// Actions and shared figures of the Integration Info window in the editor.
    /// </summary>
    public static class EditorIntegration
    {
        private static double _rolloutRateLeader = -1;

        /// <summary>
        /// Leader effect on the rollout rate. Read once and kept until ResetRolloutRateLeader, so that it doesn't
        /// change while the Integration Info window is open.
        /// </summary>
        public static double RolloutRateLeader
        {
            get
            {
                if (_rolloutRateLeader < 0)
                    _rolloutRateLeader = CurrencyUtils.Rate(TransactionReasonsRP0.RateRollout);
                return _rolloutRateLeader;
            }
        }

        public static void ResetRolloutRateLeader()
        {
            _rolloutRateLeader = -1;
        }

        /// <summary>
        /// The integration rate in BP/s that the Integration Info window shows times for, as the player typed it. Null
        /// until <see cref="ParseRate"/> fills it with the rate with the current engineers.
        /// </summary>
        public static string RateText { get; set; }

        /// <summary>
        /// Goes back to the rate with the current engineers, e.g. after the engineers, the LC or the vessel changed.
        /// </summary>
        public static void ResetRate() => RateText = null;

        /// <summary>
        /// The rate typed, after filling a cleared one with <paramref name="rateWithCurrentEngineers"/>. Null when the text
        /// isn't a number.
        /// </summary>
        public static double? ParseRate(double rateWithCurrentEngineers)
        {
            if (RateText == null)
                SetRate(rateWithCurrentEngineers);
            // a rate filled in by the game is used exactly; its text is rounded for display only
            if (RateText == _setRateText)
                return _setRate;
            return double.TryParse(RateText, out double rate) ? rate : (double?)null;
        }

        /// <summary>
        /// Shows the times for the rate the active LC would have with as many engineers as the vessel can use.
        /// </summary>
        public static void UseMaxEngineersRate(double buildPoints) => SetRate(GetRateWithMaxEngineers(buildPoints));

        private static double _setRate;
        private static string _setRateText;

        private static void SetRate(double rate)
        {
            _setRate = rate;
            _setRateText = RateText = RateToText(rate);
        }

        // four significant digits, without an exponent
        private static string RateToText(double rate)
        {
            string text = rate.ToString("G4");
            return text.IndexOf('E') < 0 ? text : rate.ToString("0.##########");
        }

        /// <summary>
        /// Integration rate of the editor vessel at the active launch complex if it had as many engineers as the vessel
        /// can use.
        /// </summary>
        public static double GetRateWithMaxEngineers(double buildPoints)
        {
            var ship = SpaceCenterManagement.Instance.EditorVessel;
            LaunchComplex lc = SpaceCenterManagement.Instance.ActiveSC.ActiveLC;
            var deltaToMaxEngineers = int.MaxValue - lc.Engineers;
            return KCTUtilities.GetBuildRate(lc, ship.mass, buildPoints, ship.humanRated, deltaToMaxEngineers)
                * lc.Efficiency;
        }

        /// <summary>
        /// Adds the editor vessel to the integration list of the active launch complex, after the usual checks.
        /// </summary>
        public static void Integrate()
        {
            KCTUtilities.TryAddVesselToBuildList();
            SpaceCenterManagement.Instance.IsEditorRecalcuationRequired = true;
        }

        /// <summary>
        /// The Integrate button is shown: the launch button doesn't integrate already.
        /// </summary>
        public static bool ShowIntegrate => !KCTSettings.Instance.OverrideLaunchButton;

        /// <summary>
        /// The debug toolbar is open, so the window also shows the vessel's build points and effective cost.
        /// </summary>
        public static bool ShowDebugFigures => KSP.UI.Screens.DebugToolbar.DebugScreenSpawner.Instance?.screen?.isShown ?? false;

        /// <summary>
        /// Leaves the vessel edit without saving and goes back to the Space Center.
        /// </summary>
        public static void CancelEdits()
        {
            RP0Debug.Log("Edits cancelled.");
            SpaceCenterManagement.ClearVesselEditMode();
            HighLogic.LoadScene(GameScenes.SPACECENTER);
        }

        /// <summary>
        /// Some fuel tank of the vessel being edited isn't full.
        /// </summary>
        public static bool CanFillTanks => !SpaceCenterManagement.Instance.EditorVessel.AreTanksFull();

        /// <summary>
        /// Makes the edited vessel, as it is in the editor, the vessel to simulate.
        /// </summary>
        public static void SetLaunchedVesselFromEdit(VesselProject editedVessel)
        {
            SpaceCenterManagement.Instance.LaunchedVessel = new VesselProject(EditorLogic.fetch.ship, EditorLogic.fetch.launchSiteName, EditorLogic.FlagURL, true);
            SpaceCenterManagement.Instance.LaunchedVessel.LCID = editedVessel.LC.ID; // should already be correct, but just in case.
        }

        /// <summary>
        /// Fills the fuel tanks of the editor vessel: procedural parts to capacity, other parts to the amounts of
        /// the part prefab.
        /// </summary>
        public static void FillTanks()
        {
            foreach (Part p in EditorLogic.fetch.ship.parts)
            {
                //fill as part prefab would be filled?
                if (KCTUtilities.PartIsProcedural(p))
                {
                    foreach (PartResource rsc in p.Resources)
                    {
                        if ((Database.ResourceInfo.LCResourceTypes.ValueOrDefault(rsc.resourceName) & LCResourceType.Fuel) != 0 && rsc.flowState)
                        {
                            rsc.amount = rsc.maxAmount;
                        }
                    }
                }
                else
                {
                    foreach (PartResource rsc in p.Resources)
                    {
                        if ((Database.ResourceInfo.LCResourceTypes.ValueOrDefault(rsc.resourceName) & LCResourceType.Fuel) != 0 && rsc.flowState)
                        {
                            PartResource templateRsc = p.partInfo.partPrefab.Resources.FirstOrDefault(r => r.resourceName == rsc.resourceName);
                            if (templateRsc != null)
                                rsc.amount = templateRsc.amount;
                        }
                    }
                }
            }
            GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
        }

        public static EditorLCState GetLCState()
        {
            LCSpaceCenter ksc = SpaceCenterManagement.Instance.ActiveSC;
            if ((EditorDriver.editorFacility == EditorFacility.SPH) == (ksc.ActiveLC.LCType == LaunchComplexType.Hangar))
                return EditorLCState.RightType;

            if (EditorDriver.editorFacility == EditorFacility.VAB)
            {
                if (ksc.LaunchComplexCountPad > 0)
                    return EditorLCState.CanSwitchToLC;

                return ksc.LaunchComplexes.Count > 1 ? EditorLCState.NoLCSomeConstructing : EditorLCState.NoLC;
            }

            return ksc.Hangar.IsOperational ? EditorLCState.CanSwitchToHangar : EditorLCState.HangarUnavailable;
        }

        /// <summary>
        /// The LC can be modified for the vessel in the editor: it is the active LC and of the editor's type.
        /// </summary>
        public static bool CanModifyLC(LaunchComplex lc) =>
            HighLogic.LoadedSceneIsEditor && lc != null && lc == SpaceCenterManagement.Instance?.ActiveSC?.ActiveLC &&
            GetLCState() == EditorLCState.RightType;

        /// <summary>
        /// Whether the player can step through the rocket LCs in the editor.
        /// </summary>
        public static bool CanCycleLCs()
        {
            return EditorDriver.editorFacility == EditorFacility.VAB && SpaceCenterManagement.Instance.ActiveSC.LaunchComplexCountPad > 1;
        }

        /// <summary>
        /// <see cref="CanCycleLCs"/>, and no Modify Launch Complex window is open for the active LC.
        /// </summary>
        public static bool CanCycleLCsNow => CanCycleLCs() && !KCT_GUI.GUIStates.ShowModifyLC;

        /// <summary>
        /// Makes the next or the previous rocket LC the active one, and shows the times for its engineers.
        /// </summary>
        public static void CycleLC(bool next)
        {
            if (next)
                SpaceCenterManagement.Instance.ActiveSC.SwitchToNextLaunchComplex();
            else
                SpaceCenterManagement.Instance.ActiveSC.SwitchToPrevLaunchComplex();
            ResetRate();
        }

        /// <summary>
        /// Leaves the Hangar for a rocket LC, with <see cref="EditorLCState.CanSwitchToLC"/>.
        /// </summary>
        public static void SwitchToLC() => SpaceCenterManagement.Instance.ActiveSC.SwitchToNextLaunchComplex();

        public static void SwitchToHangar()
        {
            LCSpaceCenter ksc = SpaceCenterManagement.Instance.ActiveSC;
            ksc.SwitchLaunchComplex(ksc.LaunchComplexes.IndexOf(ksc.Hangar));
        }

        /// <summary>
        /// A new LC can be sized for the vessel: it is a VAB vessel.
        /// </summary>
        public static bool CanBuildNewLC => EditorLogic.fetch?.ship != null && EditorLogic.fetch.ship.shipFacility == EditorFacility.VAB;

        /// <summary>
        /// Brings the editor vessel figures up to date, as they can lag behind a ship that was just loaded.
        /// </summary>
        /// <returns>Whether the editor holds a vessel to size a launch complex for</returns>
        public static bool UpdateVesselForLC()
        {
            SpaceCenterManagement.Instance.EditorRecalculation();
            return EditorLogic.fetch.ship.parts.Count > 0;
        }
    }

    /// <summary>
    /// Integration figures of a new vessel in the editor, at the active launch complex.
    /// </summary>
    public class EditorBuildReport
    {
        public enum LCCheckResult { NoParts, Ok, WrongLCType, RequirementsNotMet }

        private readonly List<string> _requiredTechTitles = new List<string>();
        private readonly List<string> _failedChecks = new List<string>();
        private int _engineersUsed;

        public double BuildPoints { get; private set; }
        public double EffectiveCost { get; private set; }

        /// <summary>
        /// Integration rate multiplier from leaders.
        /// </summary>
        public double LeaderEffect { get; private set; }
        public bool HasLeaderEffect => Math.Abs(LeaderEffect - 1) > 0.001d;

        public double Efficiency { get; private set; }
        public double RateWithCurrentEngineers { get; private set; }

        public bool ShowEngineerCap { get; private set; }
        public int EngineerCap { get; private set; }

        // Costs after currency modifiers
        public bool HasLaunchCost { get; private set; }
        public double RolloutCost { get; private set; }
        public double ReconditionCost { get; private set; }
        public bool HasUnlockCost { get; private set; }
        public double UnlockCost { get; private set; }
        public bool HasToolingCost { get; private set; }
        public double ToolingCost { get; private set; }
        public bool ShowUnlockCredit => HasUnlockCost || HasToolingCost;
        public double UnlockCredit { get; private set; }

        /// <summary>
        /// Titles of the techs still needed by the parts of the vessel.
        /// </summary>
        public IReadOnlyList<string> RequiredTechTitles => _requiredTechTitles;

        public bool IsHangar { get; private set; }
        public LCCheckResult LCCheck { get; private set; }

        /// <summary>
        /// Short reasons why the active LC can't integrate the vessel, with LCCheck RequirementsNotMet.
        /// </summary>
        public IReadOnlyList<string> FailedChecks => _failedChecks;

        /// <summary>
        /// The hangar editor offers the list of carrier aircraft that can airlaunch the vessel.
        /// </summary>
        public bool ShowAirlaunchCapability { get; private set; }

        // Set by UpdateRate
        public bool HasRate { get; private set; }
        public double Rate { get; private set; }
        public bool HasPositiveRate => Rate > 0d;
        public double IntegrationTime { get; private set; }

        /// <summary>
        /// Predicted LC efficiency once the integration is complete.
        /// </summary>
        public double EfficiencyAfterIntegration { get; private set; }
        public bool HasRollout { get; private set; }
        public double RolloutTime { get; private set; }

        /// <summary>
        /// The extra salary paid above the idle rate for the engineers integrating the vessel.
        /// </summary>
        public bool HasNetSalary { get; private set; }
        public double NetSalary { get; private set; }

        /// <summary>
        /// Updates every figure that doesn't depend on the integration rate the player entered.
        /// </summary>
        public void Update()
        {
            SpaceCenterManagement scm = SpaceCenterManagement.Instance;
            VesselProject vessel = scm.EditorVessel;
            LaunchComplex lc = scm.ActiveSC.ActiveLC;

            BuildPoints = vessel.buildPoints;
            EffectiveCost = vessel.effectiveCost;
            LeaderEffect = vessel.LeaderEffect * lc.StrategyRateMultiplier;
            Efficiency = lc.Efficiency;
            RateWithCurrentEngineers = KCTUtilities.GetBuildRate(lc, vessel.mass, vessel.buildPoints, vessel.humanRated, 0)
                * Efficiency;
            _engineersUsed = Math.Min(
                lc.MaxEngineersFor(vessel.mass, vessel.buildPoints, vessel.humanRated),
                lc.Engineers
            );

            ShowEngineerCap = EditorDriver.editorFacility == EditorFacility.SPH || (lc.LCType == LaunchComplexType.Pad && lc.IsHumanRated && !vessel.humanRated);
            if (ShowEngineerCap)
                EngineerCap = (EditorDriver.editorFacility == EditorFacility.SPH ? scm.ActiveSC.Hangar : lc).MaxEngineersFor(vessel);

            HasLaunchCost = SpaceCenterManagement.EditorRolloutCost > 0;
            if (HasLaunchCost)
            {
                RolloutCost = -CurrencyUtils.Funds(TransactionReasonsRP0.RocketRollout, -SpaceCenterManagement.EditorRolloutCost);
                ReconditionCost = -CurrencyUtils.Funds(TransactionReasonsRP0.StructureRepair, -SpaceCenterManagement.EditorReconditionCost);
            }

            HasUnlockCost = SpaceCenterManagement.EditorUnlockCosts > 0;
            UnlockCost = SpaceCenterManagement.EditorUnlockCosts;

            HasToolingCost = SpaceCenterManagement.EditorToolingCosts > 0;
            if (HasToolingCost)
                ToolingCost = -CurrencyUtils.Funds(TransactionReasonsRP0.ToolingPurchase, -SpaceCenterManagement.EditorToolingCosts);

            if (ShowUnlockCredit)
                UnlockCredit = UnlockCreditHandler.Instance.TotalCredit;

            _requiredTechTitles.Clear();
            foreach (string techId in SpaceCenterManagement.EditorRequiredTechs)
                _requiredTechTitles.Add(ResearchAndDevelopment.GetTechnologyTitle(techId));

            // Check that the vessel can be built at the current LC
            _failedChecks.Clear();
            IsHangar = EditorDriver.editorFacility == EditorFacility.SPH;
            if (EditorLogic.fetch.ship.Parts.Count == 0)
                LCCheck = LCCheckResult.NoParts;
            else if (IsHangar != (lc.LCType == LaunchComplexType.Hangar))
                LCCheck = LCCheckResult.WrongLCType;
            else if (!vessel.MeetsFacilityRequirements(lc.Stats, _failedChecks, true))
                LCCheck = LCCheckResult.RequirementsNotMet;
            else
                LCCheck = LCCheckResult.Ok;

            ShowAirlaunchCapability = IsHangar && LCCheck != LCCheckResult.NoParts && Database.AirlaunchCarriers.Count > 0;
        }

        /// <summary>
        /// Updates the times and salary for an integration rate in BP/s. Null when the player's input isn't a number.
        /// </summary>
        public void UpdateRate(double? rate)
        {
            HasRate = rate.HasValue;
            double bR = rate ?? 0d;
            Rate = bR;
            HasRollout = false;

            if (HasRate)
            {
                double postEffic = Efficiency;
                IntegrationTime = bR > 0d
                    ? (Efficiency >= LCEfficiency.MaxEfficiency
                        ? BuildPoints / (bR * LeaderEffect)
                        : SpaceCenterManagement.Instance.EditorVessel.CalculateTimeLeftForBuildRate(BuildPoints, bR / Efficiency * LeaderEffect, Efficiency, out postEffic))
                    : 0d;
                EfficiencyAfterIntegration = postEffic;

                HasRollout = SpaceCenterManagement.EditorRolloutBP > 0;
                if (HasRollout)
                {
                    double rolloutBR = bR * EditorIntegration.RolloutRateLeader / Efficiency * postEffic;
                    RolloutTime = SpaceCenterManagement.EditorRolloutBP / rolloutBR;
                }
            }

            HasNetSalary = bR > 0d && RateWithCurrentEngineers > 0d;
            if (HasNetSalary)
            {
                double effectiveEngCount = bR / RateWithCurrentEngineers * _engineersUsed;
                double salaryPerDayAboveIdle = Database.SettingsSC.salaryEngineers * (1d / 365.25d) * (1d - Database.SettingsSC.EngineerIdleSalaryMult);
                double cost = BuildPoints / (bR * LeaderEffect) / 86400d * effectiveEngCount * salaryPerDayAboveIdle;
                NetSalary = -CurrencyUtils.Funds(TransactionReasonsRP0.SalaryEngineers, -cost);
            }
        }
    }

    /// <summary>
    /// Integration figures of a vessel being edited, at the launch complex it is integrated in.
    /// </summary>
    public class EditorEditReport
    {
        private VesselProject _editedVessel;
        private double _newProgressBP;

        /// <summary>
        /// Build points of the vessel as it is in the editor.
        /// </summary>
        public double BuildPoints { get; private set; }

        /// <summary>
        /// Integration rate multiplier from leaders.
        /// </summary>
        public double LeaderEffect { get; private set; }
        public double Efficiency { get; private set; }
        public double RateWithCurrentEngineers { get; private set; }

        /// <summary>
        /// Share of the vessel integrated before the edits, never below 0.
        /// </summary>
        public double OriginalCompletion { get; private set; }

        /// <summary>
        /// Share of the edited vessel that counts as integrated.
        /// </summary>
        public double NewCompletion { get; private set; }

        public bool ShowEngineerCap { get; private set; }
        public int EngineerCap { get; private set; }

        // Set by UpdateRate
        public bool HasRate { get; private set; }

        /// <summary>
        /// Whether the vessel still is in the integration list. When it is, the time left counts the efficiency
        /// gained by the vessels ahead of it; otherwise it assumes the vessel goes to the head of the list.
        /// </summary>
        public bool IsInIntegrationList { get; private set; }

        /// <summary>
        /// Integration time left after the edits. NaN when the rate isn't positive.
        /// </summary>
        public double RemainingTime { get; private set; }
        public bool HasRollout { get; private set; }
        public double RolloutTime { get; private set; }

        /// <summary>
        /// Predicted LC efficiency when the rollout starts.
        /// </summary>
        public double RolloutEfficiency { get; private set; }

        /// <summary>
        /// Updates every figure that doesn't depend on the integration rate the player entered.
        /// </summary>
        public void Update()
        {
            SpaceCenterManagement scm = SpaceCenterManagement.Instance;
            _editedVessel = scm.EditedVessel;
            BuildPoints = scm.EditorVessel.buildPoints;
            LeaderEffect = scm.EditorVessel.LeaderEffect * _editedVessel.LC.StrategyRateMultiplier;
            Efficiency = _editedVessel.LC.Efficiency;
            KCTUtilities.GetShipEditProgress(_editedVessel, BuildPoints, out _newProgressBP, out double originalCompletionPercent, out double newCompletionPercent);
            OriginalCompletion = Math.Max(0, originalCompletionPercent);
            NewCompletion = newCompletionPercent;

            RateWithCurrentEngineers = KCTUtilities.GetBuildRate(_editedVessel.LC, scm.EditorVessel.mass, scm.EditorVessel.buildPoints, scm.EditorVessel.humanRated, 0)
                * Efficiency;

            VesselProject curVessel = scm.EditorVessel;
            ShowEngineerCap = curVessel.LC != null && (EditorDriver.editorFacility == EditorFacility.SPH || (curVessel.LC.IsHumanRated && !curVessel.humanRated));
            if (ShowEngineerCap)
                EngineerCap = curVessel.LC.MaxEngineersFor(curVessel);
        }

        /// <summary>
        /// Updates the times for an integration rate in BP/s. Null when the player's input isn't a number.
        /// </summary>
        public void UpdateRate(double? rate)
        {
            HasRate = rate.HasValue;
            HasRollout = false;
            if (!HasRate)
                return;

            double bR = rate.Value;
            double effic = Efficiency;
            double startingEff = effic;
            double rolloutEff = effic;
            int idx = _editedVessel.LC.BuildList.IndexOf(_editedVessel);
            if (idx != -1 && bR > 0d && effic < LCEfficiency.MaxEfficiency)
            {
                double brTrue = bR / effic * _editedVessel.LC.StrategyRateMultiplier;
                for (int i = 0; i < idx; ++i)
                {
                    VesselProject ship = _editedVessel.LC.BuildList[i];
                    ship.CalculateTimeLeftForBuildRate(ship.buildPoints - ship.progress, brTrue * ship.LeaderEffect, startingEff, out startingEff);
                }
            }

            double buildPoints = Math.Abs(BuildPoints - _newProgressBP);
            RemainingTime = bR > 0d
                ? (effic >= LCEfficiency.MaxEfficiency
                    ? buildPoints / (bR * LeaderEffect)
                    : _editedVessel.CalculateTimeLeftForBuildRate(buildPoints, bR / effic * LeaderEffect, startingEff, out rolloutEff))
                : double.NaN;
            IsInIntegrationList = idx != -1;
            RolloutEfficiency = rolloutEff;

            HasRollout = SpaceCenterManagement.EditorRolloutBP > 0;
            if (HasRollout)
            {
                double rolloutBR = bR * EditorIntegration.RolloutRateLeader;
                RolloutTime = SpaceCenterManagement.EditorRolloutBP / (rolloutBR / effic * rolloutEff);
            }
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
