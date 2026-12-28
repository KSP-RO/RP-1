using ClickThroughFix;
using RealFuels.Tanks;
using ROUtils;
using System;
using System.Collections.Generic;
using UnityEngine;
using UniLinq;
using static RP0.ProceduralAvionics.ProceduralAvionicsUtils;

namespace RP0.ProceduralAvionics
{
    public class ProceduralAvionicsWindow : MonoBehaviour
    {
        private static readonly int _windowId = "RP0ProcAviWindow".GetHashCode();

        private Rect _windowRect = new Rect(267, 104, 400, 300);
        private GUIContent _gc;
        private string[] _avionicsConfigNames;
        private string[] _availColoredConfigNames;
        private int _selectedConfigIndex = 0;
        private float _newControlMass;
        private string _sECAmount = "400";
        private string _sExtraVolume = "0";
        private bool _showInfo1, _showInfo2, _showInfo3;
        private bool _showROTankSizeWarning;
        private bool _showSizeWarning;
        private bool _shouldResetUIHeight;
        private Dictionary<string, string> _tooltipTexts;
        private ModuleProceduralAvionics _module;
        private ModuleFuelTanks _rfPM;
        private FuelTank _ecTank;

        public string ControllableMass { get; set; }

        public void ShowForModule(ModuleProceduralAvionics module)
        {
            _module = module;
            ControllableMass = $"{module.controllableMass:0.###}";

            FetchRFModule(_module, out ModuleFuelTanks rfPM, out FuelTank ecTank);
            _rfPM = rfPM;
            _ecTank = ecTank;

            var settings = HighLogic.CurrentGame.Parameters.CustomParams<RP0Settings>();
            _showInfo1 = settings.AvionicsWindow_ShowInfo1;
            _showInfo2 = settings.AvionicsWindow_ShowInfo2;
            _showInfo3 = settings.AvionicsWindow_ShowInfo3;

            RefreshDisplays();
        }

        public void OnTankDefinitionChanged()
        {
            // RF will regenerate all the FuelTank instances if Tank Definition is changed.
            // Thus need to refetch EC tank.
            FetchRFModule(_module, out ModuleFuelTanks rfPM, out FuelTank ecTank);
            _rfPM = rfPM;
            _ecTank = ecTank;
        }

        public void RefreshDisplays()
        {
            _sECAmount = $"{_ecTank.maxAmount:F0}";
            _sExtraVolume = $"{_rfPM.AvailableVolume:0.#}";
        }

        public void OnGUI()
        {
            if (_module != null && _module.showGUI)
            {
                if (_avionicsConfigNames == null)
                {
                    _avionicsConfigNames = ProceduralAvionicsTechManager.GetAllConfigs().ToArray();
                    _selectedConfigIndex = _avionicsConfigNames.IndexOf(_module.avionicsConfigName);
                    _tooltipTexts = new Dictionary<string, string>();

                    if (ProceduralAvionicsTechManager.TechIsEnabled)
                    {
                        _availColoredConfigNames = ProceduralAvionicsTechManager.AllAvionicsConfigs.Select(c => c.IsAvailable ? c.name : $"<color=orange>{c.name}</color>").ToArray();
                    }
                    else
                    {
                        _availColoredConfigNames = _avionicsConfigNames;
                    }
                }

                if (_shouldResetUIHeight && Event.current.type == EventType.Layout)
                {
                    _windowRect.height = 300;
                    _shouldResetUIHeight = false;
                }
                _windowRect = ClickThruBlocker.GUILayoutWindow(_windowId, _windowRect, WindowFunction, "Configure Procedural Avionics", HighLogic.Skin.window);
                Tooltip.Instance.ShowTooltip(_windowId, contentAlignment: TextAnchor.MiddleLeft);
            }
        }

        private void WindowFunction(int windowID)
        {
            GUILayout.BeginHorizontal();

            bool oldShowInfo = _showInfo1;
            _showInfo1 = GUILayout.Toggle(_showInfo1, "ⓘ", HighLogic.Skin.button, GUILayout.ExpandWidth(false), GUILayout.Height(20));
            if (oldShowInfo != _showInfo1)
            {
                var settings = HighLogic.CurrentGame.Parameters.CustomParams<RP0Settings>();
                settings.AvionicsWindow_ShowInfo1 = _showInfo1;
                _shouldResetUIHeight = true;
            }

            if (_showInfo1)
                GUILayout.Label(_module.info1Text);
            GUILayout.EndHorizontal();

            GUILayout.BeginVertical(HighLogic.Skin.box);
            GUILayout.Label("Choose the avionics type:", HighLogic.Skin.label);
            int oldConfigIdx = _selectedConfigIndex;
            _selectedConfigIndex = GUILayout.Toolbar(_selectedConfigIndex, _availColoredConfigNames, HighLogic.Skin.button);
            if (oldConfigIdx != _selectedConfigIndex)
            {
                _shouldResetUIHeight = true;
                _tooltipTexts.Clear();
            }

            string curCfgName = _avionicsConfigNames[_selectedConfigIndex];
            ProceduralAvionicsConfig curCfg = ProceduralAvionicsTechManager.GetProceduralAvionicsConfig(curCfgName);

            GUILayout.BeginHorizontal();

            oldShowInfo = _showInfo2;
            _showInfo2 = GUILayout.Toggle(_showInfo2, "ⓘ", HighLogic.Skin.button, GUILayout.ExpandWidth(false), GUILayout.Height(20));
            if (oldShowInfo != _showInfo2)
            {
                var settings = HighLogic.CurrentGame.Parameters.CustomParams<RP0Settings>();
                settings.AvionicsWindow_ShowInfo2 = _showInfo2;
                _shouldResetUIHeight = true;
            }

            if (_showInfo2)
                GUILayout.Label(curCfg.description);
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.Space(7);

            GUILayout.BeginVertical(HighLogic.Skin.box);
            GUILayout.Label("Choose the tech level:", HighLogic.Skin.label);
            foreach (ProceduralAvionicsTechNode techNode in curCfg.TechNodes.Values)
            {
                DrawAvionicsConfigSelector(curCfg, techNode);
            }
            GUILayout.EndVertical();

            GUILayout.Space(7);

            GUILayout.BeginVertical(HighLogic.Skin.box);
            GUILayout.BeginHorizontal();

            oldShowInfo = _showInfo3;
            _showInfo3 = GUILayout.Toggle(_showInfo3, "ⓘ", HighLogic.Skin.button, GUILayout.ExpandWidth(false), GUILayout.Height(20));
            if (oldShowInfo != _showInfo3)
            {
                var settings = HighLogic.CurrentGame.Parameters.CustomParams<RP0Settings>();
                settings.AvionicsWindow_ShowInfo3 = _showInfo3;
                _shouldResetUIHeight = true;
            }

            if (_showInfo3)
                GUILayout.Label(_module.info3Text);
            GUILayout.EndHorizontal();

            if (!_module.IsScienceCore)
            {
                GUILayout.BeginHorizontal();
                GUILayout.BeginHorizontal(GUILayout.Width(250));
                GUILayout.Label("Controllable mass: ", HighLogic.Skin.label, GUILayout.Width(150));
                ControllableMass = GUILayout.TextField(ControllableMass, HighLogic.Skin.textField);
                GUILayout.Label("t", HighLogic.Skin.label);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal(GUILayout.MaxWidth(50));
                float oldControlMass = _newControlMass;
                if (float.TryParse(ControllableMass, out _newControlMass))
                {
                    float avionicsMass = _module.GetShieldedAvionicsMass(_newControlMass);
                    GUILayout.Label($" ({MathUtils.PrintMass(avionicsMass)})", HighLogic.Skin.label, GUILayout.Width(150));
                }

                if (oldControlMass != _newControlMass)
                {
                    _tooltipTexts.Clear();
                }

                GUILayout.EndHorizontal();
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            GUILayout.BeginHorizontal(GUILayout.Width(250));
            GUILayout.Label("EC amount: ", HighLogic.Skin.label, GUILayout.Width(150));
            _sECAmount = GUILayout.TextField(_sECAmount, HighLogic.Skin.textField);
            GUILayout.Label("kJ", HighLogic.Skin.label);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal(GUILayout.MaxWidth(50));
            if (float.TryParse(_sECAmount, out float ecAmount))
            {
                float ekW = ModuleProceduralAvionics.GetEnabledkW(_module.CurrentProceduralAvionicsTechNode, _newControlMass);
                float dkW = _module.CurrentProceduralAvionicsTechNode.disabledPowerFactor * ekW;
                GUILayout.Label($" ({MathUtils.PrintMass(_ecTank.mass * ecAmount / _ecTank.utilization)}, {ModuleProceduralAvionics.BuildPowerString(ekW, dkW)})", HighLogic.Skin.label, GUILayout.Width(150));
            }
            GUILayout.EndHorizontal();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal(GUILayout.Width(250));
            _gc ??= new GUIContent();
            _gc.text = "Additional tank volume: ";
            _gc.tooltip = "Amount of excess tank volume";
            GUILayout.Label(_gc, HighLogic.Skin.label, GUILayout.Width(150));
            GUI.enabled = false;
            _sExtraVolume = GUILayout.TextField(_sExtraVolume, HighLogic.Skin.textField);
            GUI.enabled = true;
            GUILayout.Label("L", HighLogic.Skin.label);
            GUILayout.EndHorizontal();

            if (_showROTankSizeWarning)
            {
                GUILayout.Label("ROTanks does not currently support automatic resizing to correct dimensions. Increase the part size manually until it has sufficient volume.", HighLogic.Skin.label);
            }
            else if (_showSizeWarning)
            {
                GUILayout.Label("Not enough volume to apply parameters. Increase the part size manually until it has sufficient volume.", HighLogic.Skin.label);
            }

            GUILayout.EndVertical();

            GUILayout.BeginHorizontal();
            _gc.text = "Apply (resize to fit)";
            _gc.tooltip = "Applies the parameters above and resizes the part to have the optimal amount of volume";
            if (GUILayout.Button(_gc, HighLogic.Skin.button))
            {
                ApplyAvionicsSettings(shouldSeekVolume: true);
            }

            _gc.text = "Apply (preserve dimensions)";
            _gc.tooltip = "Tries to apply the parameters above but doesn't resize the part even if there isn't enough volume, or if there's extra volume";
            if (GUILayout.Button(_gc, HighLogic.Skin.button))
            {
                ApplyAvionicsSettings(shouldSeekVolume: false);
            }

            if (GUILayout.Button("Close", HighLogic.Skin.button))
            {
                if (!_module.avionicsConfigName.Equals(curCfgName))
                {
                    PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f),
                        new Vector2(0.5f, 0.5f),
                        new MultiOptionDialog(
                            "ConfirmProceduralAvionicsClose",
                            "Your selected avionics type does not match the current tab shown. Close window anyway?",
                            "Avionics Mismatch",
                            HighLogic.UISkin,
                            new Rect(0.5f, 0.5f, 150f, 60f),
                            new DialogGUIFlexibleSpace(),
                            new DialogGUIVerticalLayout(
                                new DialogGUIFlexibleSpace(),
                                new DialogGUIButton("Yes",
                                    () =>
                                    {
                                        // Reset tab
                                        curCfgName = _module.avionicsConfigName;
                                        _selectedConfigIndex = _avionicsConfigNames.IndexOf(curCfgName);
                                        _shouldResetUIHeight = true;

                                        _module.showGUI = false;
                                        _module.ShowGUIChanged(null, null);
                                    }, 140.0f, 30.0f, true),
                                new DialogGUIButton("Cancel", () => { }, 140.0f, 30.0f, true)
                                )),
                        false,
                        HighLogic.UISkin).HideGUIsWhilePopup();
                }
                else
                {
                    _module.showGUI = false;
                    _module.ShowGUIChanged(null, null);
                }
            }
            GUILayout.EndHorizontal();

            GUI.DragWindow();

            Tooltip.Instance.RecordTooltip(_windowId);
        }

        private void DrawAvionicsConfigSelector(ProceduralAvionicsConfig curCfg, ProceduralAvionicsTechNode techNode)
        {
            bool switchedConfig = false;
            int unlockCost = ProceduralAvionicsTechManager.GetUnlockCost(curCfg.name, techNode);

            _gc ??= new GUIContent();
            _gc.tooltip = GetTooltipTextForTechNode(techNode);

            bool isCurrent = techNode == _module.CurrentProceduralAvionicsTechNode;
            if (isCurrent)
            {
                _gc.text = BuildTechName(curCfg, techNode);
                GUILayout.BeginHorizontal();
                GUILayout.Toggle(true, _gc, HighLogic.Skin.button);
                DrawUnlockButton(curCfg.name, techNode, unlockCost);
                GUILayout.EndHorizontal();

                _gc.text = $"Sample container: {BoolToYesNoString(techNode.hasScienceContainer)}";
                _gc.tooltip = "Whether samples can be transferred and stored in the avionics unit.";
                GUILayout.Label(_gc, HighLogic.Skin.label);

                _gc.text = $"Can hibernate: {BoolToYesNoString(techNode.disabledPowerFactor > 0)}";
                _gc.tooltip = "Whether the avionics unit can enter hibernation mode that greatly reduces power consumption.";
                GUILayout.Label(_gc, HighLogic.Skin.label);

                _gc.text = $"Axial control: {BoolToYesNoString(techNode.allowAxial)}";
                _gc.tooltip = "Whether fore-aft translation is allowed despite having insufficient controllable mass or being outside the max range of Near-Earth avionics.";
                GUILayout.Label(_gc, HighLogic.Skin.label);
            }
            else
            {
                _gc.text = $"Switch to {BuildTechName(curCfg, techNode)}";
                GUILayout.BeginHorizontal();
                switchedConfig = GUILayout.Button(_gc, HighLogic.Skin.button);
                switchedConfig |= DrawUnlockButton(curCfg.name, techNode, unlockCost);
                GUILayout.EndHorizontal();
            }

            if (switchedConfig)
            {
                Log("Configuration window changed, updating part window");
                _shouldResetUIHeight = true;
                _showROTankSizeWarning = false;
                _showSizeWarning = false;

                _module.UpdateInSymmetry((ModuleProceduralAvionics pm) =>
                {
                    pm.avionicsTechLevel = techNode.name;
                    pm.CurrentProceduralAvionicsConfig = curCfg;
                    pm.avionicsConfigName = curCfg.name;
                    pm.AvionicsConfigChanged();
                });
                MonoUtilities.RefreshContextWindows(_module.part);
            }
        }

        private bool DrawUnlockButton(string curCfgName, ProceduralAvionicsTechNode techNode, int unlockCost)
        {
            bool switchedConfig = false;
            if (unlockCost <= 0) return switchedConfig;
            var cmq = CurrencyModifierQueryRP0.RunQuery(TransactionReasonsRP0.PartOrUpgradeUnlock, -unlockCost, 0d, 0d);
            double trueCost = -cmq.GetTotal(CurrencyRP0.Funds, false);
            double creditToUse = Math.Min(trueCost, UnlockCreditHandler.Instance.TotalCredit);
            cmq.AddPostDelta(CurrencyRP0.Funds, creditToUse, true);
            GUI.enabled = techNode.IsAvailable && cmq.CanAfford();
            _gc.text = $"Unlock ({BuildCostString(Math.Max(0d, trueCost - creditToUse), trueCost)})";
            string tooltip = string.Empty;
            if (trueCost > 0) tooltip = $"Base cost: {BuildCostString(trueCost, trueCost)}\nCredit Applied: {BuildCostString(creditToUse, -1)}";
            if(techNode.IsAvailable) tooltip += (tooltip != string.Empty ? "\n" : string.Empty) + $"Needs tech: {techNode.TechNodeTitle}";
            _gc.tooltip = tooltip;
            if (GUILayout.Button(_gc, HighLogic.Skin.button, GUILayout.Width(120)))
            {
                switchedConfig = ModuleProceduralAvionics.PurchaseConfig(curCfgName, techNode);
            }
            GUI.enabled = true;

            return switchedConfig;
        }

        private void ApplyAvionicsSettings(bool shouldSeekVolume)
        {
            if (!float.TryParse(ControllableMass, out float newControlMass) || newControlMass < 0)
            {
                ScreenMessages.PostScreenMessage("Invalid controllable mass value");
                ControllableMass = $"{_module.controllableMass:0.###}";
                return;
            }

            if (!float.TryParse(_sECAmount, out float ecAmount) || ecAmount <= 0)
            {
                ScreenMessages.PostScreenMessage("EC amount needs to be larger than 0");
                _sECAmount = $"{_ecTank.maxAmount:F0}";
                return;
            }

            _module.UpdateInSymmetry((ModuleProceduralAvionics pm) =>
            {
                FetchRFModule(pm, out ModuleFuelTanks rfPM, out FuelTank ecTank);
                pm.controllableMass = newControlMass;

                if (shouldSeekVolume && pm.CanSeekVolume)
                {
                    pm.UpdateTankWhilePreservingContents(() =>
                    {
                        pm.SetProcPartVolumeLimit();
                        ApplyCorrectProcTankVolume(pm, rfPM, ecTank, 0, ecAmount);
                        // The part won't fire a volume change event if its dimensions stayed the same
                        pm.UpdateControllableMassSlider();
                        pm.SendRemainingVolume();
                    });
                }
                else
                {
                    bool isOverVolumeLimit = false;
                    pm.UpdateTankWhilePreservingContents(() =>
                    {
                        isOverVolumeLimit = pm.ClampControllableMass();
                        if (isOverVolumeLimit)
                            pm.SetProcPartVolumeLimit();

                        pm.UpdateControllableMassSlider();
                        pm.SendRemainingVolume();
                    });

                    // ROTank probe cores do not support SeekVolume()
                    _showROTankSizeWarning = isOverVolumeLimit && shouldSeekVolume && !pm.CanSeekVolume;
                    _showSizeWarning = isOverVolumeLimit && !shouldSeekVolume;

                    _shouldResetUIHeight = true;

                    // In this case need to clamp EC amount to ensure that it stays within the available volume
                    float avVolume = pm.GetAvionicsVolume();
                    float m3AvailVol = pm.GetAvailableVolume();
                    double m3CurVol = avVolume + rfPM.totalVolume / 1000;    // l to m³, assume 100% RF utilization
                    double m3MinVol = GetNeededProcTankVolume(pm, rfPM, ecTank, 0, ecAmount);
                    double m3MissingVol = m3MinVol - m3CurVol;
                    if (m3MissingVol > 1e-6)
                    {
                        float maxECAmount = 1;    // Never remove the EC resource entirely
                        if (m3AvailVol > 0)
                        {
                            maxECAmount = Math.Max(GetECAmountForVolume(rfPM, ecTank, m3AvailVol), maxECAmount);
                        }
                        ecAmount = Math.Min(ecAmount, maxECAmount);
                    }
                }

                pm.massLimit = pm.controllableMass;
                Log($"Applying RF tank amount values to {ecAmount}, currently has {ecTank.amount}/{ecTank.maxAmount}, volume {rfPM.AvailableVolume}");
                ecTank.maxAmount = ecAmount;
                ecTank.amount = ecAmount;
                rfPM.PartResourcesChanged();
                rfPM.CalculateMass();
                pm.RefreshDisplays();
            });

            MonoUtilities.RefreshContextWindows(_module.part);
            GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
        }

        private void ApplyCorrectProcTankVolume(ModuleProceduralAvionics pm, ModuleFuelTanks rfPM, FuelTank ecTank, float extraVolumeLiters, float ecAmount)
        {
            float m3TotalVolume = GetNeededProcTankVolume(pm, rfPM, ecTank, extraVolumeLiters, ecAmount);
            float avVolume = pm.GetAvionicsVolume();
            Log($"Applying volume {m3TotalVolume}; avionics: {avVolume * 1000}l; tanks: {(m3TotalVolume - avVolume) * 1000}l");
            pm.SeekVolume(m3TotalVolume);
        }

        private float GetNeededProcTankVolume(ModuleProceduralAvionics pm, ModuleFuelTanks rfPM, FuelTank ecTank, float extraVolumeLiters, float ecAmount)
        {
            float utilizationPercent = rfPM.utilization;
            float utilization = utilizationPercent / 100;
            float avVolume = pm.GetAvionicsVolume();

            // The amount of final available volume that RF tanks get is calculated in 3 steps:
            // 1) ModuleProceduralAvionics.GetAvailableVolume()
            // 2) RF tank's utilization (the slider in the PAW)
            // 3) RF (internal) tank's per-resource utilization value.
            //    This is currently set at 1000 for EC which means that 1l of volume can hold 1000 units of EC.
            // The code below runs all these but in reversed order.

            float lVolStep3 = ecAmount / ecTank.utilization;
            float lVolStep2 = (lVolStep3 + extraVolumeLiters) / utilization;
            lVolStep2 = Math.Max(lVolStep2, pm.CurrentProceduralAvionicsTechNode.reservedRFTankVolume * 1000);
            float m3VolStep2 = lVolStep2 / 1000;    // RF volumes are in liters but avionics uses m³
            float m3TotalVolume = Math.Max(avVolume + m3VolStep2, m3VolStep2);
            return m3TotalVolume;
        }

        private float GetECAmountForVolume(ModuleFuelTanks rfPM, FuelTank ecTank, float m3Volume)
        {
            float utilizationPercent = rfPM.utilization;
            float utilization = utilizationPercent / 100;

            float step3 = m3Volume * 1000 * utilization;
            float ecAmount = step3 * ecTank.utilization;
            return ecAmount;
        }

        private string GetTooltipTextForTechNode(ProceduralAvionicsTechNode techNode)
        {
            if (!_tooltipTexts.TryGetValue(techNode.name, out string tooltip))
            {
                tooltip = ConstructTooltipForAvionicsTL(techNode);
                _tooltipTexts[techNode.name] = tooltip;
            }

            return tooltip;
        }

        private string BuildTechName(ProceduralAvionicsConfig curCfg, ProceduralAvionicsTechNode techNode)
        {
            // Abbreviation matches the tooling type suffix (see ModuleToolingProcAvionics.ToolingType)
            // so players can cross-reference configure-avionics names with tooling entries.
            string title = $"{techNode.dispName ?? techNode.name} ({curCfg.name[0]}{techNode.techLevel})";
            return techNode.IsAvailable ? title : $"<color=orange>{title}</color>";
        }

        private string BuildCostString(double cost, double baseCost) =>
            (baseCost == 0 || HighLogic.CurrentGame.Parameters.Difficulty.BypassEntryPurchaseAfterResearch) ? string.Empty : $"{cost:N0}";

        private string ConstructTooltipForAvionicsTL(ProceduralAvionicsTechNode techNode)
        {
            var sb = StringBuilderCache.Acquire();
            if (!techNode.IsAvailable)
            {
                sb.AppendLine($"<color=orange>This tech level can be used in simulations but will prevent the vessel from being built until {techNode.TechNodeTitle} has been researched.</color>\n");
            }

            float calcMass = ModuleProceduralAvionics.GetStatsForTechNode(techNode, _newControlMass, out float massKG, out _, out float powerWatts);
            string indent = string.Empty;
            if (!techNode.IsScienceCore)
            {
                sb.AppendLine($"At {calcMass:0.##}t controllable mass:");
                indent = "  ";
            }
            sb.AppendLine($"{indent}Avionics mass: {massKG:0.#}kg");
            sb.AppendLine($"{indent}Power consumption: {powerWatts:0.#}W");

            sb.AppendLine($"Axial control: {BoolToYesNoString(techNode.allowAxial)}");
            sb.AppendLine($"Can hibernate: {BoolToYesNoString(techNode.disabledPowerFactor > 0)}");
            sb.Append($"Sample container: {BoolToYesNoString(techNode.hasScienceContainer)}");

            return sb.ToStringAndRelease();
        }

        private static void FetchRFModule(ModuleAvionics pm, out ModuleFuelTanks rfPM, out FuelTank ecTank)
        {
            rfPM = pm.part.FindModuleImplementing<ModuleFuelTanks>();
            ecTank = GetTanks(rfPM)["ElectricCharge"];
        }

        private static string BoolToYesNoString(bool b) => b ? "Yes" : "No";
    }
}
