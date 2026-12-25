using RealFuels.Tanks;
using ROUtils;
using System;
using System.Collections.Generic;
using System.Reflection;
using UniLinq;
using UnityEngine;
using UnityEngine.Profiling;
using static RP0.ProceduralAvionics.ProceduralAvionicsUtils;

namespace RP0.ProceduralAvionics
{
    public partial class ModuleProceduralAvionics : ModuleAvionics, IPartMassModifier, IPartCostModifier
    {
        private const string KwFormat = "{0:0.##}";
        private const string WFormat = "{0:0}";
        private const float FloatTolerance = 1.00001f;

        #region Fields and properties

        [KSPField(isPersistant = true, guiName = "Contr. Mass", guiActiveEditor = true, guiUnits = "\u2009t", groupName = PAWGroup, groupDisplayName = PAWGroup),
         UI_FloatEdit(scene = UI_Scene.Editor, minValue = 0f, incrementLarge = 10f, incrementSmall = 1f, incrementSlide = 0.05f, sigFigs = 3, unit = "\u2009t")]
        public float controllableMass = -1;

        [KSPField(isPersistant = true, guiActiveEditor = true, guiName = "Configuration", groupName = PAWGroup, groupDisplayName = PAWGroup), UI_ChooseOption(scene = UI_Scene.Editor)]
        public string avionicsConfigName = string.Empty;

        [KSPField(isPersistant = true)]
        public string avionicsTechLevel = string.Empty;

        [KSPField(guiActiveEditor = true, guiName = "Avionics Utilization", groupName = PAWGroup)]
        public string utilizationDisplay;

        [KSPField(guiActiveEditor = true, guiName = "Power Requirements", groupName = PAWGroup)]
        public string powerRequirementsDisplay;

        [KSPField(guiActiveEditor = true, guiName = "Avionics Mass", groupName = PAWGroup)]
        public string massDisplay;

        [KSPField(guiActiveEditor = true, guiName = "Avionics Cost", groupName = PAWGroup)]
        public string costDisplay;

        [KSPField(guiActiveEditor = true, guiName = "Configure", groupName = PAWGroup)]
        [UI_Toggle(enabledText = "Hide GUI", disabledText = "Show GUI")]
        [NonSerialized]
        public bool showGUI;

        [KSPField]
        public string info1Text = string.Empty;
        [KSPField]
        public string info3Text = string.Empty;

        private static bool _configsLoaded = false;

        private bool _started = false;
        private float _cachedVolume = float.MaxValue;

        private PartModule _procPartPM;
        private PartModule _roTankPM;
        private ModuleFuelTanks _rfPM;
        private MethodInfo _seekVolumeMethod;
        private FieldInfo _procPartMinVolumeField;
        private PropertyInfo _procPartCurShapeProp;
        private PropertyInfo _procPartVolumeProp;
        private PropertyInfo _roTankVolumeProp;

        private ProceduralAvionicsWindow _window;

        public ProceduralAvionicsConfig CurrentProceduralAvionicsConfig { get; internal set; }

        public ProceduralAvionicsTechNode CurrentProceduralAvionicsTechNode
        {
            get
            {
                if (CurrentProceduralAvionicsConfig != null && avionicsTechLevel != null && CurrentProceduralAvionicsConfig.TechNodes.ContainsKey(avionicsTechLevel))
                {
                    return CurrentProceduralAvionicsConfig.TechNodes[avionicsTechLevel];
                }
                return new ProceduralAvionicsTechNode();
            }
        }

        public bool IsScienceCore => CurrentProceduralAvionicsTechNode.IsScienceCore;

        public float Utilization => GetAvionicsMass() / MaxAvionicsMass;

        private float MaxAvionicsMass => (_cachedVolume - CurrentProceduralAvionicsTechNode.reservedRFTankVolume) * 
                                         CurrentProceduralAvionicsTechNode.avionicsDensity;

        public bool CanSeekVolume => _seekVolumeMethod != null && _seekVolumeMethod.GetParameters().Length == 2;

        #endregion

        #region Get Utilities
        protected override float GetInternalMassLimit() => !IsScienceCore ? controllableMass : 0;

        internal bool ClampControllableMass()
        {
            var maxControllableMass = GetMaximumControllableMass();
            if (controllableMass > maxControllableMass * FloatTolerance)
            {
                // In the editor, round down to the PAW slider precision. The slider rounds to nearest when the PAW gets rebuilt.
                // A value that gets rounded above the limit would be clamped again, which rebuilds the PAW again, every frame.
                // There is no slider outside the editor, so keep the exact limit there.
                float newMass = HighLogic.LoadedSceneIsEditor
                    ? FloorToPrecision(maxControllableMass, GetSliderIncrement(GetControllableMassSliderMax()))
                    : maxControllableMass;
                Log($"Resetting procedural mass limit to {newMass}, was {controllableMass}");
                controllableMass = newMass;
                UpdateControllableMassInWindow();
                MonoUtilities.RefreshContextWindows(part);
                return true;
            }
            return false;
        }

        private float GetControllableMass(float avionicsMass) 
        {
            float res = GetInversePolynomial(avionicsMass * 1000, CurrentProceduralAvionicsTechNode.massExponent, CurrentProceduralAvionicsTechNode.massConstant, CurrentProceduralAvionicsTechNode.massFactor);
            if (float.IsNaN(res) || float.IsInfinity(res)) return 0;
            return (float)Math.Round(res, 3);   // Round to the nearest kg since that is the smallest increment on slider
        }
//        private float GetMaximumControllableMass() => FloorToSliderIncrement(GetControllableMass(MaxAvionicsMass));
        private float GetMaximumControllableMass() => GetControllableMass(MaxAvionicsMass);

        private float GetAvionicsMass() => GetAvionicsMass(GetInternalMassLimit());
        private float GetAvionicsMass(float controllableMass) => GetPolynomial(controllableMass, CurrentProceduralAvionicsTechNode.massExponent, CurrentProceduralAvionicsTechNode.massConstant, CurrentProceduralAvionicsTechNode.massFactor) / 1000f;
        private static float GetAvionicsMass(ProceduralAvionicsTechNode techNode, float controllableMass) => GetPolynomial(controllableMass, techNode.massExponent, techNode.massConstant, techNode.massFactor) / 1000f;
        private float GetAvionicsCost() => GetAvionicsCost(GetInternalMassLimit(), CurrentProceduralAvionicsTechNode);
        private static float GetAvionicsCost(float massLimit, ProceduralAvionicsTechNode techNode) => GetPolynomial(massLimit, techNode.costExponent, techNode.costConstant, techNode.costFactor);
        internal float GetAvionicsVolume() => GetAvionicsMass() / CurrentProceduralAvionicsTechNode.avionicsDensity;
        private float GetShieldedAvionicsMass() => GetShieldedAvionicsMass(GetInternalMassLimit());
        internal float GetShieldedAvionicsMass(float controllableMass)
        {
            var avionicsMass = GetAvionicsMass(controllableMass);
            return avionicsMass + GetShieldingMass(avionicsMass);
        }

        private float GetShieldingMass(float avionicsMass) => Mathf.Pow(avionicsMass, 2f / 3) * CurrentProceduralAvionicsTechNode.shieldingMassFactor; // use ^(2/3) to convert volume into surface
        private static float GetShieldingMass(ProceduralAvionicsTechNode techNode, float avionicsMass) => Mathf.Pow(avionicsMass, 2f / 3) * techNode.shieldingMassFactor;

        protected override float GetEnabledkW() => GetEnabledkW(CurrentProceduralAvionicsTechNode, GetInternalMassLimit());
        internal static float GetEnabledkW(ProceduralAvionicsTechNode techNode, float controllableMass) => GetPolynomial(controllableMass, techNode.powerExponent, techNode.powerConstant, techNode.powerFactor) / 1000f;
        protected override float GetDisabledkW() => GetEnabledkW() * CurrentProceduralAvionicsTechNode.disabledPowerFactor;

        private static float GetPolynomial(float value, float exponent, float constant, float factor) => (Mathf.Pow(value, exponent) + constant) * factor;
        private static float GetInversePolynomial(float value, float exponent, float constant, float factor) => Mathf.Pow(value / factor - constant, 1 / exponent);

        protected override bool GetToggleable() => !dead && CurrentProceduralAvionicsTechNode.disabledPowerFactor > 0;

        protected override string GetTonnageString() => "This part can be configured to allow control of vessels up to any mass.";

        public float GetModuleMass(float defaultMass, ModifierStagingSituation sit) => CurrentProceduralAvionicsTechNode.avionicsDensity > 0 ? GetShieldedAvionicsMass() : 0;
        public ModifierChangeWhen GetModuleMassChangeWhen() => ModifierChangeWhen.FIXED;
        public float GetModuleCost(float defaultCost, ModifierStagingSituation sit) => CurrentProceduralAvionicsTechNode.avionicsDensity > 0 ? GetAvionicsCost() : 0;
        public ModifierChangeWhen GetModuleCostChangeWhen() => ModifierChangeWhen.FIXED;

        #endregion

        #region Callbacks

        public override void OnLoad(ConfigNode node)
        {
            if (HighLogic.LoadedScene == GameScenes.LOADING && !_configsLoaded)
            {
                try
                {
                    Log("Loading Avionics Configs");
                    ProceduralAvionicsTechManager.LoadAvionicsConfigs();
                    _configsLoaded = true;
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }

            base.OnLoad(node);
        }

        public override void OnStart(StartState state)
        {
            Profiler.BeginSample("RP0ProcAvi OnStart");
            Log($"OnStart for {part} in {HighLogic.LoadedScene}");
            LoadPartModulesAndFields();
            SetFallbackConfigForLegacyCraft();
            SetupConfigNameFields();
            SetControllableMassForLegacyCraft();
            AvionicsConfigChanged();
            SetupGUI();
            base.OnStart(state);
            massLimit = controllableMass;
            Profiler.EndSample();
        }

        public override void OnStartFinished(StartState _)
        {
            base.OnStartFinished(_);

            // ProceduralParts and ROTanks will initialize their volume values in OnStart
            _cachedVolume = _procPartVolumeProp != null ? (float)_procPartVolumeProp.GetValue(_procPartPM)
                                                        : (float)_roTankVolumeProp.GetValue(_roTankPM);
            _started = true;
            UpdateMassLimitsAndVolume();
            RefreshDisplays();
        }

        public void Start()
        {
            // Delay SetScienceContainer to Unity.Start() to allow PartModule removal
            if (!HighLogic.LoadedSceneIsEditor)
                SetScienceContainer();
        }

        #endregion

        #region OnStart Utilities

        private void LoadPartModulesAndFields()
        {
            BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
            if (part.Modules.GetModule("ProceduralPart") is PartModule pm)
            {
                _procPartPM = pm;
                _procPartMinVolumeField = _procPartPM.GetType().GetField("volumeMin", flags);
                _procPartCurShapeProp = _procPartPM.GetType().GetProperty("CurrentShape", flags);
                _procPartVolumeProp = _procPartPM.GetType().GetProperty("Volume", flags);
            }
            else if (part.Modules.GetModule("ModuleROTank") is PartModule pm2)
            {
                _roTankPM = pm2;
                _roTankVolumeProp = _roTankPM.GetType().GetProperty("Volume", flags);

                if (_roTankVolumeProp == null)
                {
                    ShowOutdatedROLibWarning();
                }
            }
            else
            {
                RP0Debug.LogError("[RP0ProcAvi] Part needs to be procedural");
            }

            _rfPM = part.Modules.GetModule<ModuleFuelTanks>();
            _seekVolumeMethod = GetSeekVolumeMethod();
        }

        private MethodInfo GetSeekVolumeMethod()
        {
            if (_procPartPM != null)
            {
                BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
                MethodInfo mi = _procPartPM.GetType().GetMethod("SeekVolume", flags);

                return mi;
            }
            return null;
        }

        private void SetFallbackConfigForLegacyCraft()
        {
            if (HighLogic.LoadedSceneIsEditor && !ProceduralAvionicsTechManager.GetAllConfigs().Contains(avionicsConfigName))
            {
                string s = avionicsConfigName;
                avionicsConfigName = ProceduralAvionicsTechManager.GetPurchasedConfigs().First();
                Log($"Current config ({s}) not available, defaulting to {avionicsConfigName}");
            }
            if (string.IsNullOrEmpty(avionicsTechLevel))
            {
                avionicsTechLevel = ProceduralAvionicsTechManager.GetMaxUnlockedTech(avionicsConfigName);
                Log($"Defaulting avionics tech level to {avionicsTechLevel}");
            }
        }

        private void SetControllableMassForLegacyCraft()
        {
            if (controllableMass < 0)
            {
                controllableMass = HighLogic.LoadedSceneIsFlight ? float.MaxValue : 0;
            }
        }

        private void SetupConfigNameFields()
        {
            Fields[nameof(avionicsConfigName)].guiActiveEditor = true;
            var range = Fields[nameof(avionicsConfigName)].uiControlEditor as UI_ChooseOption;
            range.options = ProceduralAvionicsTechManager.GetAllConfigs().ToArray();

            if (ProceduralAvionicsTechManager.TechIsEnabled)
            {
                range.display = ProceduralAvionicsTechManager.AllAvionicsConfigs.Select(c => c.IsAvailable ? c.name : $"<color=orange>{c.name}</color>").ToArray();
            }

            if (string.IsNullOrEmpty(avionicsConfigName))
            {
                avionicsConfigName = range.options[0];
                Log($"Defaulted config to {avionicsConfigName}");
            }
        }

        private void SetupGUI()
        {
            if (!HighLogic.LoadedSceneIsEditor) return;

            Fields[nameof(controllableMass)].uiControlEditor.onFieldChanged = ControllableMassChanged;
            Fields[nameof(avionicsConfigName)].uiControlEditor.onFieldChanged = AvionicsConfigChanged;
            Fields[nameof(showGUI)].uiControlEditor.onFieldChanged = ShowGUIChanged;
            Fields[nameof(massLimit)].guiActiveEditor = false;
        }

        #endregion

        #region UI Slider Tools

        private int GetSigFigs(float value)
        {
            var smallIncrementExponent = GetSmallIncrementExponent(value);
            return Math.Max(1 - (int)smallIncrementExponent, 0);
        }

        private float CeilingToSmallIncrement(float value)
        {
            var smallIncrement = GetSmallIncrement(value);
            return Mathf.Ceil(value / smallIncrement) * smallIncrement;
        }

        /// <summary>
        /// Rounds value down to a whole multiple of precision.
        /// The quotient is rounded to 3 decimals before flooring to remove float error, e.g. 16.3f / 0.1f gives 162.99998 instead of 163.
        /// Controllable mass is kept to the nearest kg and precision is at least 0.001, so the exact quotient never has more than 3 decimals.
        /// </summary>
        private float FloorToPrecision(float value, float precision) => (float)(Math.Floor(Math.Round((double)value / precision, 3)) * precision);

        private float GetControllableMassSliderMax() => Mathf.Max(GetMaximumControllableMass() * 1.25f, 0.01f);

        private float GetSliderIncrement(float value)
        {
            var smallIncrement = GetSmallIncrement(value);
            return Math.Min(smallIncrement / 10, 1f);
        }

        private float GetSmallIncrement(float value)
        {
            var exponent = GetSmallIncrementExponent(value);
            return (float)Math.Pow(10, exponent);
        }

        private double GetSmallIncrementExponent(float maxValue)
        {
            var log = Math.Log(maxValue, 10);
            return Math.Max(Math.Floor(log - 1.3), -2);
        }

        internal void UpdateControllableMassSlider()
        {
            Fields[nameof(controllableMass)].guiActiveEditor = !IsScienceCore;
            UI_FloatEdit controllableMassEdit = Fields[nameof(controllableMass)].uiControlEditor as UI_FloatEdit;

            if (CurrentProceduralAvionicsConfig != null && CurrentProceduralAvionicsTechNode != null)
            {
                // Formula for controllable mass given avionics mass is Mathf.Pow(1000*avionicsMass / massFactor - massConstant, 1 / massExponent)
                controllableMassEdit.maxValue = GetControllableMassSliderMax();
            }
            else
                controllableMassEdit.maxValue = 0.001f;
            Log($"UpdateControllableMassSlider() MaxCtrlMass: {controllableMassEdit.maxValue}");
            controllableMassEdit.minValue = 0;
            controllableMassEdit.incrementSmall = GetSmallIncrement(controllableMassEdit.maxValue);
            controllableMassEdit.incrementLarge = controllableMassEdit.incrementSmall * 10;
            controllableMassEdit.incrementSlide = GetSliderIncrement(controllableMassEdit.maxValue);
            controllableMassEdit.sigFigs = GetSigFigs(controllableMassEdit.maxValue);
            controllableMassEdit.maxValue = FloorToPrecision(controllableMassEdit.maxValue, controllableMassEdit.incrementSlide);
        }

        #endregion

        #region Events and Change Handlers

        private void ControllableMassChanged(BaseField arg1, object arg2)
        {
            Log($"ControllableMassChanged to {arg1.GetValue(this)} from {arg2}");
            float newVal = controllableMass;
            UpdateInSymmetry((ModuleProceduralAvionics pm) =>
            {
                pm.SetControllableMassTo(newVal);
            });
        }

        private void SetControllableMassTo(float newVal)
        {
            Profiler.BeginSample("RP0ProcAvi ControllableMassChanged");
            controllableMass = newVal;
            if (float.IsNaN(controllableMass))
            {
                RP0Debug.LogError("[RP0ProcAvi] - ControllableMassChanged tried to set to NAN! Resetting to 0.");
                controllableMass = 0;
            }

            UpdateTankWhilePreservingContents(() =>
            {
                // Grows the part if the avionics and current tank contents no longer fit
                SetProcPartVolumeLimit(keepTankContents: true);
                ClampControllableMass();
                SendRemainingVolume();
            });

            massLimit = controllableMass;
            UpdateControllableMassInWindow();
            RefreshDisplays();
            Profiler.EndSample();
        }

        private void AvionicsConfigChanged(BaseField f, object obj)
        {
            string tlName = ProceduralAvionicsTechManager.GetMaxUnlockedTech(avionicsConfigName);
            if (string.IsNullOrEmpty(tlName))
            {
                tlName = ProceduralAvionicsTechManager.GetFirstTech(avionicsConfigName);
                if (string.IsNullOrEmpty(tlName))
                    RP0Debug.LogError("[RP0ProcAvi] AvionicsConfigChanged, trying to set unknown config: " + avionicsConfigName);
            }

            UpdateInSymmetry((ModuleProceduralAvionics pm) =>
            {
                pm.avionicsTechLevel = tlName;
                pm.AvionicsConfigChanged();
            });
        }

        internal void ShowGUIChanged(BaseField f, object obj)
        {
            if (showGUI && _window == null)
            {
                _window = gameObject.AddComponent<ProceduralAvionicsWindow>();
                _window.ShowForModule(this);
            }
            else if (!showGUI && _window != null)
            {
                Destroy(_window);
                _window = null;
            }
        }

        internal void AvionicsConfigChanged()
        {
            Profiler.BeginSample("RP0ProcAvi AvionicsConfigChanged");
            CurrentProceduralAvionicsConfig = ProceduralAvionicsTechManager.GetProceduralAvionicsConfig(avionicsConfigName);
            Log($"Avionics Config changed to: {avionicsConfigName}. Tech: {avionicsTechLevel}");
            interplanetary = CurrentProceduralAvionicsTechNode.interplanetary;
            allowAxial = CurrentProceduralAvionicsTechNode.allowAxial;
            if (_started && HighLogic.LoadedSceneIsEditor)
            {
                // Don't fire these if cachedVolume isn't known yet.
                UpdateTankWhilePreservingContents(() =>
                {
                    // Resize first so that controllable mass only gets clamped if the part can't grow
                    SetProcPartVolumeLimit(keepTankContents: true);
                    UpdateMassLimitsAndVolume();
                });
                massLimit = controllableMass;
            }
            if (!GetToggleable())
                systemEnabled = true;
            SetActionsAndGui();
            RefreshDisplays();
            if (HighLogic.LoadedSceneIsEditor)
            {
                UpdateControllableMassInWindow();
                if (_started)
                    GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
            }
            Profiler.EndSample();
        }

        [KSPEvent]
        public void OnResourceInitialChanged(BaseEventDetails eventData)
        {
            if (_rfPM?.part != null && eventData.Get<PartResource>("resource")?.part == _rfPM.part)
                RefreshDisplays();
        }

        [KSPEvent]
        public void OnPartVolumeChanged(BaseEventDetails eventData)
        {
            if (!HighLogic.LoadedSceneIsEditor || !_started) return;

            Profiler.BeginSample("RP0ProcAvi OnPartVolumeChanged");
            float volume = (float)eventData.Get<double>("newTotalVolume");
            Log($"OnPartVolumeChanged to {volume} from {_cachedVolume}");
            _cachedVolume = volume;

            UpdateMassLimitsAndVolume();
            RefreshDisplays();
            Profiler.EndSample();
        }

        [KSPEvent]
        public void OnTankDefinitionChanged(BaseEventDetails eventData)
        {
            if (!HighLogic.LoadedSceneIsEditor || !_started) return;

            _window?.OnTankDefinitionChanged();
        }

        internal void SendRemainingVolume()
        {
            Profiler.BeginSample("RP0ProcAvi SendRemainingVolume");
            if (_started && _cachedVolume < float.MaxValue)
            {
                Events[nameof(OnPartVolumeChanged)].active = false;
                float availVol = GetAvailableVolume();
                Log($"SendRemainingVolume():  Cached Volume: {_cachedVolume}. AvionicsVolume: {GetAvionicsVolume()}.  AvailableVolume: {availVol}.");
                SendVolumeChangedEvent(availVol);
                _rfPM?.CalculateMass();
                Events[nameof(OnPartVolumeChanged)].active = true;
            }
            Profiler.EndSample();
        }

        public void SendVolumeChangedEvent(double newVolume)
        {
            var data = new BaseEventDetails(BaseEventDetails.Sender.USER);
            data.Set<string>("volName", "Tankage");
            data.Set("newTotalVolume", newVolume);
            part.SendEvent(nameof(OnPartVolumeChanged), data, 0);
        }

        #endregion

        private void UpdateMassLimitsAndVolume()
        {
            if (ClampControllableMass())
                SetProcPartVolumeLimit();
            UpdateControllableMassSlider();
            SendRemainingVolume();
        }

        private void UpdateControllableMassInWindow()
        {
            if (_window != null)
                _window.ControllableMass = $"{controllableMass:0.###}";
        }

        internal float GetAvailableVolume() => Math.Max(_cachedVolume - GetAvionicsVolume(), 0);

        /// <summary>
        /// Part volume in m³ that the current RF tank contents need, taking tank utilization into account.
        /// </summary>
        private float GetTankContentsVolume()
        {
            if (_rfPM == null || _rfPM.utilization <= 0) return 0;
            double usedVolume = GetTanks(_rfPM).Values.Sum(t => t.Volume);
            return (float)(usedVolume / (_rfPM.utilization / 100d) / _rfPM.tankVolumeConversion);
        }

        /// <summary>
        /// Runs an action that changes the avionics volume and then restores the RF tank contents.
        /// Otherwise RF would scale all resources by the ratio of new and old tank volume.
        /// Contents are only scaled down if they no longer fit.
        /// </summary>
        internal void UpdateTankWhilePreservingContents(Action action)
        {
            if (_rfPM == null)
            {
                action();
                return;
            }

            List<FuelTank> tanks = GetTanks(_rfPM).Values.Where(t => t.maxAmount > 0).ToList();
            List<double> maxAmounts = tanks.Select(t => t.maxAmount).ToList();
            double usedVolume = tanks.Sum(t => t.Volume);

            action();

            double scale = usedVolume > _rfPM.volume ? _rfPM.volume / usedVolume : 1;
            for (int i = 0; i < tanks.Count; i++)
            {
                FuelTank tank = tanks[i];
                bool propagate = tank.propagate;
                tank.propagate = false;
                tank.maxAmount = maxAmounts[i] * scale;
                tank.propagate = propagate;
            }
            _rfPM.PartResourcesChanged();
            _rfPM.CalculateMass();
        }

        /// <param name="keepTankContents">Also grow the part to fit the current RF tank contents</param>
        internal bool SetProcPartVolumeLimit(bool keepTankContents = false)
        {
            if (_procPartPM != null && _procPartMinVolumeField != null && _procPartCurShapeProp != null)
            {
                Profiler.BeginSample("RP0ProcAvi SetProcPartVolumeLimit");
                float avionicsVolume = GetAvionicsVolume();
                float reservedVolume = CurrentProceduralAvionicsTechNode.reservedRFTankVolume;
                float minVolume = avionicsVolume + reservedVolume;
                Log($"Setting PP min volume to {minVolume}");

                _procPartMinVolumeField.SetValue(_procPartPM, minVolume);
                var ppShape = _procPartCurShapeProp.GetValue(_procPartPM);

                BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
                MethodInfo mi = ppShape?.GetType().GetMethod("AdjustDimensionBounds", flags);
                mi?.Invoke(ppShape, Array.Empty<object>());

                float targetVolume = keepTankContents ? avionicsVolume + Math.Max(reservedVolume, GetTankContentsVolume()) : minVolume;

                // Only resize if the difference is more than 0.1l
                float diff = targetVolume - _cachedVolume;
                if (diff > 0.0001)
                {
                    Log($"{targetVolume} > {_cachedVolume}, diff {diff}, calling SeekVolume");
                    SeekVolume(targetVolume);
                }
                Profiler.EndSample();

                return true;
            }

            Log("SetProcPartVolumeLimit not supported");
            return false;
        }

        internal void SeekVolume(float targetVolume)
        {
            Profiler.BeginSample("RP0ProcAvi SeekVolume");
            if (_seekVolumeMethod != null)
            {
                Log($"SeekVolume() CurrentAvionicsVolume for max util: {GetAvionicsVolume()}, Desired Volume: {targetVolume}");
                try
                {
                    // New PP has extra argument for specifying in which direction the size should be nudged in case there isn't a precise fit.
                    // -1 = Floor; 0 = Nearest; 1 = Ceil
                    var args = _seekVolumeMethod.GetParameters().Length == 1 ? new object[] { targetVolume } :
                                                                               new object[] { targetVolume, 1 };
                    _seekVolumeMethod.Invoke(_procPartPM, args);
                }
                catch (Exception ex) { RP0Debug.LogError($"{ex?.InnerException.Message ?? ex.Message}"); }
            }
            else
            {
                Log("SeekVolume not supported");
            }
            Profiler.EndSample();
        }

        private void ShowOutdatedROLibWarning()
        {
            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f),
                                         new Vector2(0.5f, 0.5f),
                                         "ShowOutdatedROLibWarning",
                                         "Outdated ROLibrary version",
                                         "RP-1 has detected an outdated version of ROLibrary. The probe core part will be broken unless ROLib is updated to the latest release.",
                                         KSP.Localization.Localizer.GetStringByTag("#autoLOC_190905"),
                                         false,
                                         HighLogic.UISkin).HideGUIsWhilePopup();
        }

        /// <summary>
        /// For Kerbalism integration
        /// </summary>
        /// <returns></returns>
        public new static string BackgroundUpdate(Vessel v,
            ProtoPartSnapshot part_snapshot, ProtoPartModuleSnapshot module_snapshot,
            PartModule proto_part_module, Part proto_part,
            Dictionary<string, double> availableResources, List<KeyValuePair<string, double>> resourceChangeRequest,
            double elapsed_s) => ModuleAvionics.BackgroundUpdate(v, part_snapshot, module_snapshot, proto_part_module, proto_part, availableResources, resourceChangeRequest, elapsed_s);

        internal void RefreshDisplays()
        {
            RefreshPowerDisplay();
            massDisplay = MathUtils.FormatMass(CurrentProceduralAvionicsTechNode.avionicsDensity > 0 ? GetShieldedAvionicsMass() : 0);
            costDisplay = $"{Mathf.Round(CurrentProceduralAvionicsTechNode.avionicsDensity > 0 ? GetAvionicsCost() : 0)}";
            utilizationDisplay = $"{Utilization * 100:0.#}%";
            Log($"RefreshDisplays() Controllable mass: {controllableMass}, mass: {massDisplay} cost: {costDisplay}, Utilization: {utilizationDisplay}");
            _window?.RefreshDisplays();
        }

        public static string BuildPowerString(float enabledkW, float disabledkW)
        {
            var powerConsumptionBuilder = StringBuilderCache.Acquire();
            powerConsumptionBuilder.Append(KERBALISM.Lib.HumanOrSIRate(enabledkW, KERBALISM.Lib.ECResID));
            if (disabledkW > 0)
            {
                powerConsumptionBuilder.Append(" / ");
                powerConsumptionBuilder.Append(KERBALISM.Lib.HumanOrSIRate(disabledkW, KERBALISM.Lib.ECResID));
            }
            return powerConsumptionBuilder.ToStringAndRelease();
        }

        private void RefreshPowerDisplay()
        {
            powerRequirementsDisplay = BuildPowerString(GetEnabledkW(), GetDisabledkW());
        }

        private void SetScienceContainer()
        {
            if (!CurrentProceduralAvionicsTechNode.hasScienceContainer)
            {
                if (part.FindModuleImplementing<ModuleScienceContainer>() is ModuleScienceContainer module)
                    part.RemoveModule(module);
            }
            Log($"Setting science container to {(CurrentProceduralAvionicsTechNode.hasScienceContainer ? "enabled." : "disabled.")}");
        }

        public virtual bool Validate(out string validationError, out bool canBeResolved, out float costToResolve, out string techToResolve)
        {
            validationError = null;
            canBeResolved = false;
            costToResolve = 0;
            techToResolve = null;

            if (CurrentProceduralAvionicsConfig == null && !string.IsNullOrEmpty(avionicsConfigName))
                CurrentProceduralAvionicsConfig = ProceduralAvionicsTechManager.GetProceduralAvionicsConfig(avionicsConfigName);

            if (Utilization > 1.001)
            {
                validationError = $"increase part size until avionics utilization is 100% or less";
                return false;
            }

            techToResolve = CurrentProceduralAvionicsTechNode.TechNodeName;

            if (!CurrentProceduralAvionicsTechNode.IsAvailable)
            {
                validationError = $"unlock tech {CurrentProceduralAvionicsTechNode.TechNodeTitle}";
                return false;
            }

            int unlockCost = ProceduralAvionicsTechManager.GetUnlockCost(CurrentProceduralAvionicsConfig.name, CurrentProceduralAvionicsTechNode);
            if (unlockCost == 0) return true;

            canBeResolved = true;
            costToResolve = unlockCost;
            validationError = $"purchase config {CurrentProceduralAvionicsTechNode.dispName}";

            return false;
        }

        public virtual bool ResolveValidationError()
        {
            return PurchaseConfig(avionicsConfigName, CurrentProceduralAvionicsTechNode);
        }

        internal static bool PurchaseConfig(string curCfgName, ProceduralAvionicsTechNode techNode)
        {
            bool success = false;
            if (!HighLogic.CurrentGame.Parameters.Difficulty.BypassEntryPurchaseAfterResearch)
            {
                success = ProceduralAvionicsTechManager.PurchaseConfig(curCfgName, techNode);
            }

            if (success)
            {
                ProceduralAvionicsTechManager.SetMaxUnlockedTech(curCfgName, techNode.name);
            }

            return success;
        }

        internal static float GetStatsForTechNode(ProceduralAvionicsTechNode techNode, float controllableMass, out float massKG, out float cost, out float powerWatts)
        {
            if (techNode.IsScienceCore)
                controllableMass = 0f;
            else if (controllableMass <= 0)
                controllableMass = techNode.interplanetary ? 0.5f : 100f;

            float avionicsMass = GetAvionicsMass(techNode, controllableMass);
            massKG = (avionicsMass + GetShieldingMass(techNode, avionicsMass))*1000;
            cost = GetAvionicsCost(controllableMass, techNode);
            powerWatts = GetEnabledkW(techNode, controllableMass) * 1000;
            return controllableMass;
        }

        /// <summary>
        /// Whether a saved copy of this part has the same avionics type, tech level and controllable mass.
        /// </summary>
        /// <param name="savedPart">PART node from a saved craft</param>
        internal bool HasSameAvionics(ConfigNode savedPart)
        {
            ConfigNode saved = savedPart.GetNodes("MODULE").FirstOrDefault(n => n.GetValue("name") == nameof(ModuleProceduralAvionics));
            if (saved == null)
                return false;

            float savedMass = 0f;
            saved.TryGetValue(nameof(controllableMass), ref savedMass);

            return saved.GetValue(nameof(avionicsConfigName)) == avionicsConfigName
                && saved.GetValue(nameof(avionicsTechLevel)) == avionicsTechLevel
                && (IsScienceCore || Math.Abs(controllableMass - savedMass) <= savedMass * 0.001f);
        }

        internal void UpdateInSymmetry(Action<ModuleProceduralAvionics> updateAction)
        {
            updateAction(this);
            foreach (Part p in part.symmetryCounterparts)
            {
                updateAction(p.Modules.GetModule<ModuleProceduralAvionics>());
                if (p.PartActionWindow  != null)
                {
                    p.PartActionWindow.displayDirty = true;
                    p.PartActionWindow.UpdateWindow();
                }
            }
        }
    }
}
