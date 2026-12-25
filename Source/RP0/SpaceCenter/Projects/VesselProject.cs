using KSP.UI;
using KSP.UI.Screens;
using ROUtils;
using ROUtils.DataTypes;
using System;
using System.Collections.Generic;
using UniLinq;
using UnityEngine;
using UnityEngine.Profiling;

namespace RP0
{
    public class VesselProject : ConfigNodePersistenceBase, ISpaceCenterProject, IConfigNode
    {
        public enum ClampsState
        {
            Untested,
            NoClamps,
            HasClamps,
        }

        public class TagsToEC: ConfigNodePersistenceBase, ICloneable
        {
            [Persistent] public PersistentListValueType<string> tags = new PersistentListValueType<string>();
            [Persistent] public double ec;

            public bool SameTags(List<string> b)
            {
                int iC = tags.Count;
                if (b.Count != iC)
                    return false;
                for (int i = iC; i-- > 0;)
                    if (tags[i] != b[i])
                        return false;

                return true;
            }

            public object Clone()
            {
                var ret = new TagsToEC();
                ret.tags.AddRange(tags);
                ret.ec = ec;
                return ret;
            }
        }

        private class ECCalculationState
        {
            public Dictionary<string, double> ResourceAmounts = new Dictionary<string, double>();
            public HashSet<string> GlobalTags = new HashSet<string>();
            public List<TagsToEC> TagEffectiveCosts = new List<TagsToEC>();
            public bool HumanRated;
            public double EngineWearEC;
        }

        [Persistent]
        public double progress;
        [Persistent]
        public double effectiveCost;
        [Persistent]
        public double buildPoints;
        /// <summary>Wear on already-fired engines, as effective cost. Raises refurbishment only.</summary>
        [Persistent]
        public double engineWearEC;
        [Persistent]
        public string launchSite;
        [Persistent]
        public string flag;
        [Persistent]
        public string shipName;
        [Persistent]
        public int launchSiteIndex = -1;
        [Persistent]
        public ProjectType Type = ProjectType.None;
        [Persistent]
        public Guid shipID;
        [Persistent]
        public bool humanRated;
        [Persistent]
        public float cost = 0;
        [Persistent]
        public float mass = 0;
        [Persistent]
        public float kscDistance = 0;
        [Persistent]
        public int numStages = 0;
        [Persistent]
        public int numStageParts = 0;
        [Persistent]
        public double stagePartCost = 0;
        [Persistent]
        public float emptyCost = 0;
        [Persistent]
        public float emptyMass = 0;
        [Persistent]
        public ClampsState clampState = ClampsState.Untested;
        [Persistent]
        public EditorFacility FacilityBuiltIn;
        [Persistent]
        public string KCTPersistentID;
        [Persistent]
        public Vector3 ShipSize = Vector3.zero;
        [Persistent]
        public PersistentDictionaryValueTypes<string, double> resourceAmounts = new PersistentDictionaryValueTypes<string, double>();
        [Persistent]
        public PersistentHashSetValueType<string> globalTags = new PersistentHashSetValueType<string>();
        [Persistent]
        public PersistentList<TagsToEC> tagEffectiveCosts = new PersistentList<TagsToEC>();
        [Persistent]
        private bool tanksFull = true;
        [Persistent]
        private bool isCrewable = false;
        [Persistent]
        private PersistentHashSetValueType<string> partNames = new PersistentHashSetValueType<string>();
        [Persistent]
        private PersistentCompressedCraftNode ShipNodeCompressed = new PersistentCompressedCraftNode();
        [Persistent]
        public string LandedAt = "";
        [Persistent]
        public bool Splashed = false;
        /// <summary>Recovered before launching, e.g. after a scrub</summary>
        [Persistent]
        public bool NeverLaunched = false;
        /// <summary>Went through refurbishment after recovery; edits use the reflight edit penalty.</summary>
        [Persistent]
        public bool refurbished = false;

        private double _buildRate = -1d;
        private double _leaderEffect = -1d;
        public double LeaderEffect => _leaderEffect < 0 ? UpdateLeaderEffect() : _leaderEffect;
        private double _modifiedEC = -1d;
        public double ModifiedEC 
        { 
            get
            {
                if (_modifiedEC < 0) UpdateLeaderEffect();
                return _modifiedEC;
            } 
        }

        internal ShipConstruct _ship;

        // Temporary helper collections used during EC calculations
        private static readonly Dictionary<string, double> _tempResourceAmounts = new Dictionary<string, double>();
        private static List<string> _tempTags = null;

        public double BuildRate => _lc.CanIntegrate ? ( (_buildRate < 0 ? UpdateBuildRate() : _buildRate)
            * (LC == null ? 1d : _lc.Efficiency * _lc.RushRate) ) : 0d;

        public bool IsValid => Type != ProjectType.None;

        public List<ConfigNode> ExtractedPartNodes
        {
            get
            {
                if (ShipNodeCompressed.Node == null && _ship != null)
                    StoreShipConstruct(_ship);
                return ShipNodeCompressed.Node?.GetNodes("PART").ToList() ?? new List<ConfigNode>();
            }
        }

        public bool IsFinished => progress >= buildPoints;

        public LCSpaceCenter KSC
        {
            get
            {
                if (LC == null)
                    return null;

                return LC.KSC;
            }
        }

        [Persistent]
        private Guid _lcID = Guid.Empty;
        public Guid LCID
        {
            get
            {
                return _lcID;
            }
            set
            {
                _lcID = value;
                if (_lcID == Guid.Empty)
                    _lc = null;
                else
                    _lc = SpaceCenterManagement.Instance.LC(_lcID);
            }
        }

        private LaunchComplex _lc = null;
        public LaunchComplex LC
        {
            get
            {
                if (_lc == null)
                {
                    _lc = SpaceCenterManagement.Instance.LC(_lcID);
                }
                return _lc;
            }
            set
            {
                _lc = value;
                if (_lc == null)
                    _lcID = Guid.Empty;
                else
                    _lcID = _lc.ID;
            }
        }

        private bool? _allPartsValid;
        public bool AllPartsValid
        {
            get
            {
                if (_allPartsValid == null)
                    _allPartsValid = AreAllPartsValid();
                return (bool)_allPartsValid;
            }
        }

        // Built fresh on every read: landing site, LC and tech multipliers all change after creation.
        public FormulaInputs inputs
        {
            get
            {
                return new FormulaInputs(
                    effectiveCost: effectiveCost,
                    cost: cost,
                    buildPoints: buildPoints,
                    mass: mass,
                    kscDistance: kscDistance,
                    humanRated: humanRated,
                    isSPH: Type == ProjectType.SPH,
                    splashed: Splashed,
                    atKSC: LandedAt != null && (LandedAt.Contains("Runway") || LandedAt.Contains("LaunchPad")),
                    lcIsHumanRated: LC != null ? LC.IsHumanRated : false,
                    lcIsPad: LC != null ? (LC.LCType == LaunchComplexType.Pad) : false,
                    lcMassMax: LC != null ? LC.MassMax : 0,
                    settings: Formula.CurrentSettings(),
                    engineWearEC: engineWearEC,
                    neverLaunched: NeverLaunched);
            }
        }

        /// <summary>
        /// The default crew to use when assigning crew
        /// </summary>
        public List<string> desiredManifest { set; get; } = new List<string>();

        public VesselProject() { }

        public VesselProject(ShipConstruct s, string ls, string flagURL, bool storeConstruct)
        {
            Profiler.BeginSample("RP0BuildListVessel ctor");
            _ship = s;
            CacheClamps(s.parts);

            StorePartNames(s.parts);
            // Override KSP sizing of the ship construct
            ShipSize = KCTUtilities.GetShipSize(s, true, false);

            if (storeConstruct)
                StoreShipConstruct(s);

            shipName = s.shipName;
            cost = KCTUtilities.GetTotalVesselCost(s.parts, true);
            emptyCost = KCTUtilities.GetTotalVesselCost(s.parts, false);
            mass = KCTUtilities.GetShipMass(s, true, out emptyMass, out _);
            tanksFull = AreTanksFull(s.parts);
            isCrewable = IsCrewable(s.parts);

            RecalculateEffectiveCost(s.parts);
            buildPoints = Formula.GetVesselBuildPoints(effectiveCost);

            HashSet<int> stages = new HashSet<int>();
            numStageParts = 0;
            stagePartCost = 0d;

            Profiler.BeginSample("RP0StageCosts");
            foreach (Part p in s.Parts)
            {
                if (p.stagingOn)
                {
                    stages.Add(p.inverseStage);
                    ++numStageParts;
                    stagePartCost += p.GetModuleCosts(p.partInfo.cost, ModifierStagingSituation.CURRENT) + p.partInfo.cost;
                }
            }
            numStages = stages.Count;
            Profiler.EndSample();

            launchSite = ls;
            progress = 0;
            flag = flagURL;
            // This is always called from within the editor, so the shipconstruct will have a facility.
            if (s.shipFacility == EditorFacility.SPH)
            {
                Type = ProjectType.SPH;
                FacilityBuiltIn = EditorFacility.SPH;
                LC = SpaceCenterManagement.Instance.ActiveSC.Hangar;
            }
            else
            {
                Type = ProjectType.VAB;
                FacilityBuiltIn = EditorFacility.VAB;
                LC = SpaceCenterManagement.Instance.ActiveSC.ActiveLC;
                if (_lc.LCType == LaunchComplexType.Hangar)
                {
                    RP0Debug.LogError($"ERROR: Tried to link vessel {shipName} to LC {_lc.Name} but vessel is type VAB!");
                }
            }

            if(_lc != null && !_lc.IsOperational)
                RP0Debug.LogError($"ERROR: Tried to add vessel {shipName} to LC {_lc.Name} but LC is not operational!");

            shipID = Guid.NewGuid();
            KCTPersistentID = Guid.NewGuid().ToString("N");

            //get the crew from the editorlogic
            desiredManifest = new List<string>();
            if (CrewAssignmentDialog.Instance?.GetManifest()?.CrewCount > 0)
            {
                foreach (ProtoCrewMember crew in CrewAssignmentDialog.Instance.GetManifest().GetAllCrew(true) ?? new List<ProtoCrewMember>())
                {
                    desiredManifest.Add(crew?.name ?? string.Empty);
                }
            }

            Profiler.EndSample();
        }

        public VesselProject(string name, string ls, double effCost, double bP, string flagURL, float spentFunds, EditorFacility editorFacility, bool isHuman)
        {
            launchSite = ls;
            shipName = name;
            effectiveCost = effCost;
            buildPoints = bP;
            progress = 0;
            flag = flagURL;
            humanRated = isHuman;
            Type = editorFacility == EditorFacility.VAB ? ProjectType.VAB : ProjectType.SPH;
            cost = spentFunds;
            FacilityBuiltIn = editorFacility;
        }

        /// <summary>
        /// For recovered vessels
        /// </summary>
        /// <param name="vessel"></param>
        /// <param name="listType"></param>
        /// <param name="storeCraft">Should be false if you only want an estimate, since saving the craft moves and rotates the live vessel</param>
        public VesselProject(Vessel vessel, ProjectType listType, bool storeCraft = true)
        {
            shipID = Guid.NewGuid();
            KCTPersistentID = Guid.NewGuid().ToString("N");
            shipName = vessel.vesselName;
            StorePartNames(vessel.parts);
            // don't compress and release, we need to make later changes
            if (storeCraft)
                ShipNodeCompressed.Node = FromInFlightVessel(vessel, listType);
            LandedAt = vessel.landedAt;
            Splashed = vessel.Splashed;
            NeverLaunched = vessel.situation == Vessel.Situations.PRELAUNCH;
            Type = listType;
            FacilityBuiltIn = listType == ProjectType.SPH ? EditorFacility.SPH : EditorFacility.VAB;

            CacheClamps(vessel.parts);
            cost = KCTUtilities.GetTotalVesselCost(vessel.parts);
            emptyCost = KCTUtilities.GetTotalVesselCost(vessel.parts, false);
            mass = 0;
            emptyMass = 0;
            tanksFull = AreTanksFull(vessel.parts);
            isCrewable = IsCrewable(vessel.parts);

            HashSet<int> stages = new HashSet<int>();

            foreach (ProtoPartSnapshot p in vessel.protoVessel.protoPartSnapshots)
            {
                stages.Add(p.inverseStageIndex);

                if (p.IsClampOrChild())
                    continue;

                mass += p.mass;
                emptyMass += p.mass;

                foreach (ProtoPartResourceSnapshot rsc in p.resources)
                {
                    PartResourceDefinition def = PartResourceLibrary.Instance.GetDefinition(rsc.resourceName);
                    if (def != null)
                        mass += def.density * (float)rsc.amount;
                }
            }
            numStages = stages.Count;
            // FIXME ignore stageable part count and cost - it'll be fixed when we put this back in the editor.

            RecalculateEffectiveCost(vessel.parts);
            buildPoints = Formula.GetVesselBuildPoints(effectiveCost);
            flag = HighLogic.CurrentGame.flagURL;

            kscDistance = (float)SpaceCenter.Instance.GreatCircleDistance(SpaceCenter.Instance.cb.GetRelSurfaceNVector(vessel.latitude, vessel.longitude));

            progress = buildPoints;
        }

        public override string ToString() => $"{Type}: {shipName}";

        private ConfigNode FromInFlightVessel(Vessel VesselToSave, ProjectType listType)
        {
            //This code is taken from InflightShipSave by Claw, using the CC-BY-NC-SA license.
            //This code thus is licensed under the same license, despite the GPLv3 license covering original KCT code
            //See https://github.com/ClawKSP/InflightShipSave

            string ShipName = VesselToSave.vesselName;
            ShipConstruct ConstructToSave = new ShipConstruct(ShipName, "", VesselToSave.parts[0]);

            Quaternion OriginalRotation = VesselToSave.vesselTransform.rotation;
            Vector3 OriginalPosition = VesselToSave.vesselTransform.position;

            if (listType == ProjectType.SPH)
            {
                VesselToSave.SetRotation(new Quaternion((float)Math.Sqrt(0.5), 0, 0, (float)Math.Sqrt(0.5)));
            }
            else
            {
                VesselToSave.SetRotation(new Quaternion(0, 0, 0, 1));
            }
            Vector3 ShipSize = ShipConstruction.CalculateCraftSize(ConstructToSave);
            VesselToSave.SetPosition(new Vector3(0, Math.Min(ShipSize.y + 2, 15), 0));    //Try to limit the max height we put the ship at

            ConfigNode cn = ConstructToSave.SaveShip();
            SanitizeShipNode(cn);
            // override KSP sizing of the ship construct
            cn.SetValue("size", KSPUtil.WriteVector(KCTUtilities.GetShipSize(ConstructToSave, true, true)));
            // These are actually needed, do not comment them out
            VesselToSave.SetRotation(OriginalRotation);
            VesselToSave.SetPosition(OriginalPosition);
            //End of Claw's code. Thanks Claw!
            return cn;
        }

        private void StoreShipConstruct(ShipConstruct s)
        {
            if (s == null)
            {
                RP0Debug.LogError("VP: Tried to store a null shipconstruct. Probably copying a vessel outside the editor and the source had a null shipnode.");
                return;
            }

            Profiler.BeginSample("RP0SaveShip");
            ShipNodeCompressed.Node = s.SaveShip();
            Profiler.EndSample();
            ShipNodeCompressed.Node.SetValue("size", KSPUtil.WriteVector(ShipSize));
        }

        public void RecalculateFromNode()
        {
            RecalculateEffectiveCost(ExtractedPartNodes);
            buildPoints = Formula.GetVesselBuildPoints(effectiveCost);
        }

        private ConfigNode SanitizeShipNode(ConfigNode node)
        {
            //PART, MODULE -> clean experiments, repack chutes, disable engines
            string filePath = $"{KSPUtil.ApplicationRootPath}GameData/RP-1/KCT/KCT_ModuleTemplates.cfg";
            ConfigNode ModuleTemplates = GameDatabase.Instance.GetConfigNodes("SCMModuleTemplates").FirstOrDefault();
            if (ModuleTemplates == null)
                return node;

            ConfigNode[] templates = ModuleTemplates.GetNodes("MODULE");

            foreach(ConfigNode part in node.GetNodes("PART"))
            {
                foreach(ConfigNode module in part.GetNodes("MODULE"))
                {
                    SanitizeNode(KCTUtilities.GetPartNameFromNode(part), module, templates);
                }

                // Remove all waste resources
                var resList = part.GetNodes("RESOURCE");
                foreach (var res in resList)
                {
                    if ((Database.ResourceInfo.LCResourceTypes.ValueOrDefault(res.GetValue("name")) & LCResourceType.Waste) != 0)
                    {
                        res.SetValue("amount", 0);
                    }
                }
            }
            return node;
        }

        private void SanitizeNode(string partName, ConfigNode module, ConfigNode[] templates)
        {
            string name = module.GetValue("name");

            if (module.HasNode("ScienceData"))
            {
                module.RemoveNodes("ScienceData");
            }
            if (name == "Log")
                module.ClearValues();

            ConfigNode template = templates.FirstOrDefault(t => t.GetValue("name") == name && (!t.HasValue("parts") || t.GetValue("parts").Split(',').Contains(partName)));
            if (template == null) return;

            foreach (ConfigNode.Value val in template.values)
            {
                module.SetValue(val.name, val.value);
            }

            foreach (ConfigNode node in template.GetNodes())    //This should account for nested nodes, like RealChutes' PARACHUTE node
            {
                if (module.HasNode(node.name))
                {
                    for (int i1 = node.values.Count - 1; i1 >= 0; i1--)
                    {
                        ConfigNode.Value val = node.values[i1];
                        module.GetNode(node.name).SetValue(val.name, val.value);
                    }
                }
            }

            foreach (ConfigNode node in module.GetNodes("MODULE"))
                SanitizeNode(partName, node, templates);
        }

        public VesselProject CreateCopy()
        {
            VesselProject ret = new VesselProject(shipName, launchSite, effectiveCost, buildPoints, flag, cost, FacilityBuiltIn, humanRated);
            // The constructor derives Type from FacilityBuiltIn, which can be None for recovered vessels.
            ret.Type = Type;
            ret.clampState = clampState;
            ret._lc = _lc;
            ret._lcID = _lcID;
            ret.globalTags = globalTags.Clone() as PersistentHashSetValueType<string>;
            ret.tagEffectiveCosts = tagEffectiveCosts.Clone() as PersistentList<TagsToEC>;
            ret.partNames = partNames.Clone() as PersistentHashSetValueType<string>;
            ret.resourceAmounts = resourceAmounts.Clone() as PersistentDictionaryValueTypes<string, double>;
            if (ShipNodeCompressed.IsEmpty)
                ret.StoreShipConstruct(EditorLogic.fetch?.ship);
            else
                ret.ShipNodeCompressed.Copy(ShipNodeCompressed);
            ret.shipID = Guid.NewGuid();
            ret.KCTPersistentID = Guid.NewGuid().ToString("N");
            ret.mass = mass;
            ret.emptyMass = emptyMass;
            ret.cost = cost;
            ret.emptyCost = emptyCost;
            ret.numStageParts = numStageParts;
            ret.numStages = numStages;
            ret.stagePartCost = stagePartCost;
            ret.ShipSize = ShipSize;
            ret.tanksFull = tanksFull;
            ret.isCrewable = isCrewable;
            ret.engineWearEC = engineWearEC;

            ret.ShipNodeCompressed.CompressAndRelease();

            // Safe to always do these, they're cheap.
            ret.buildPoints = Formula.GetVesselBuildPoints(ret.effectiveCost);

            return ret;
        }

        public EditorFacilities GetEditorFacility()
        {
            return Type == ProjectType.SPH ? EditorFacilities.SPH : EditorFacilities.VAB;
        }

        /// <summary>
        /// Use this only within the Editor scene. Otherwise it can cause issues with other mods
        /// because initializing the ShipConstruct will cause the OnLoad for Parts and PartModules to be called.
        /// Some mods (like FAR for example) assume that this can only happen during the LoadScreen or Editor scene
        /// and freak out.
        /// </summary>
        /// <returns></returns>
        public ShipConstruct GetShip()
        {
            if (_ship?.Parts?.Count > 0)    //If the parts are there, then the ship is loaded
            {
                return _ship;
            }
            else if (HighLogic.LoadedSceneIsEditor)
            {
                RP0Debug.LogError("VP tried to get ShipConstruct from within editor but _ship was null! Returning EditorLogic's shipconstruct.");
                return EditorLogic.fetch.ship;
            }
            return _ship;
        }

        public void UpdateNodeAndSave(string file, bool release = true)
        {
            ShipNodeCompressed.Node.SetValue("ship", shipName);
            ShipNodeCompressed.Node.Save(file);
            if (release)
                ShipNodeCompressed.CompressAndRelease();
        }

        public bool UpgradeShipNode()
        {
            return ShipNodeCompressed.GetAndUpgradeNode();
        }

        public void Launch(bool fillFuel = false)
        {
            BackupSaves.Create(BackupSaves.Kind.Launch, shipName);

            HighLogic.CurrentGame.editorFacility = GetEditorFacility() == EditorFacilities.VAB ? EditorFacility.VAB : EditorFacility.SPH;

            LaunchComplex lc = SpaceCenterManagement.Instance.FindLCFromID(_lcID);
            if (lc == null)
                lc = SpaceCenterManagement.Instance.ActiveSC.ActiveLC;
            else
                SpaceCenterManagement.Instance.ActiveSC.SwitchLaunchComplex(SpaceCenterManagement.Instance.ActiveSC.LaunchComplexes.IndexOf(lc));

            string tempFile = $"{KSPUtil.ApplicationRootPath}saves/{HighLogic.SaveFolder}/Ships/temp.craft";
            UpdateRFTanks();
            if (fillFuel)
                FillUnlockedFuelTanks();
            UpdateNodeAndSave(tempFile);
            string launchSiteName = launchSite;
            if (launchSiteName == "LaunchPad")
            {
                if (launchSiteIndex >= 0)
                    lc.SwitchLaunchPad(launchSiteIndex);

                LCLaunchPad pad = lc.ActiveLPInstance;
                
                launchSiteName = pad.launchSiteName;
            }

            KCTUtilities.CleanupDebris(launchSiteName);
            SpaceCenterManagement.Instance.AirlaunchParams.KSPVesselId = Guid.Empty;
            SpaceCenterManagement.Instance.StartCoroutine(CallbackUtil.DelayedCallback(1, delegate
            {
                FlightDriver.StartWithNewLaunch(tempFile, flag, launchSiteName, new VesselCrewManifest());
            }));
        }

        public bool ResourcesOK(LCData stats, List<string> failedReasons = null, bool shortReasons = false)
        {
            bool pass = true;
            LCResourceType ignoreType = stats.lcType == LaunchComplexType.Hangar ? LCResourceType.HangarIgnore : LCResourceType.PadIgnore;
            double massMin = Math.Max(Formula.ResourceValidationAbsoluteMassMin, Formula.ResourceValidationRatioOfVesselMassMin * mass);

            foreach (var kvp in resourceAmounts)
            {
                var type = Database.ResourceInfo.LCResourceTypes.ValueOrDefault(kvp.Key);
                if ((type & ignoreType) != 0 || (type & LCResourceType.Fuel) == 0)
                    continue;

                if (stats.resourcesHandled.TryGetValue(kvp.Key, out double lcAmount) && lcAmount >= kvp.Value)
                    continue;

                if (PartResourceLibrary.Instance.GetDefinition(kvp.Key).density * kvp.Value <= massMin)
                    continue;

                if (failedReasons == null)
                    return false;

                pass = false;
                failedReasons.Add(shortReasons
                    ? $"{kvp.Key}: {kvp.Value:N0} / {lcAmount:N0}"
                    : $"Insufficient {kvp.Key} at LC: {kvp.Value:N0} required, {lcAmount:N0} available. Modify {(stats.lcType == LaunchComplexType.Pad ? "LC" : "the Hangar")}.");
            }

            return pass;
        }

        public bool MeetsFacilityRequirements(List<string> failedReasons)
        {
            // Use vp's existing LC if available, else use active complex
            LaunchComplex selectedLC;
            if (LC == null)
            {
                selectedLC = Type == ProjectType.VAB ? SpaceCenterManagement.Instance.ActiveSC.ActiveLC : SpaceCenterManagement.Instance.ActiveSC.Hangar;
            }
            else
            {
                selectedLC = LC;
            }

            return MeetsFacilityRequirements(selectedLC.Stats, failedReasons);
        }

        /// <summary>
        ///   Checks that this vessel can be integrated at the selected LC
        /// </summary>
        /// <param name="stats">The LC's stats used to verify compatibility</param>
        /// <param name="failedReasons">
        ///     An initially empty list or <c>null</c> - each unmet requirement will
        ///     add a string error description to that list (it it isn't <c>null</c>)
        /// </param>
        /// <param name="shortReasons">When <c>true</c>, write shorter error messages
        ///     in <paramref name="failedReasons"/>, used to display warning in
        ///     the narrow KCT editor GUI. <c>false</c> by default, for warnings
        ///     that appear in a popup window when attempting to build the vessel
        /// </param>
        /// <returns>
        ///     <c>true</c> if the vessel can be integrated at the specified LC (in which
        ///     case <paramref name="failedReasons"/> remains empty), <c>false</c>
        ///     otherwise.
        /// </returns>
        public bool MeetsFacilityRequirements(LCData stats, List<string> failedReasons, bool shortReasons = false)
        {
            if (!KSPUtils.CurrentGameIsCareer())
                return true;

            double totalMass = GetTotalMass();
            if (totalMass > stats.massMax)
            {
                if (failedReasons == null)
                    return false;

                failedReasons.Add(shortReasons
                    ? $"Too heavy for LC ({totalMass:N0}t)"
                    : $"Mass limit exceeded, currently at {totalMass:N} tons, max {stats.massMax:N}");
            }
            if (totalMass < stats.MassMin)
            {
                if (failedReasons == null)
                    return false;

                failedReasons.Add(shortReasons
                    ? $"Too light for LC ({totalMass:N0}t)"
                    : $"Mass minimum exceeded, currently at {totalMass:N} tons, min {stats.MassMin:N}");
            }

            // Facility doesn't matter here.
            Vector3 size = GetShipSize();
            if (size.x > stats.sizeMax.x || size.y > stats.sizeMax.y || size.z > stats.sizeMax.z)
            {
                if (failedReasons == null)
                    return false;

                failedReasons.Add("Size limits exceeded");
            }

            if (humanRated && !stats.isHumanRated)
            {
                if (failedReasons == null)
                    return false;

                failedReasons.Add(shortReasons
                    ? "LC is not human-rated"
                    : "Vessel is human-rated but launch complex is not");
            }

            if (HasClamps() && stats.lcType == LaunchComplexType.Hangar)
            {
                if (failedReasons == null)
                    return false;

                failedReasons.Add(shortReasons ? "Launch clamps/GSE in hangar"
                    :"Has launch clamps/GSE but is launching from runway");
            }

            if (!ResourcesOK(stats, failedReasons, shortReasons) && failedReasons == null)
                return false;

            return failedReasons == null || failedReasons.Count == 0;
        }

        private bool HasClamps()
        {
            return clampState == ClampsState.HasClamps;
        }

        private void CacheClamps(List<Part> parts)
        {
            Profiler.BeginSample("RP0CacheClamps");
            clampState = ClampsState.NoClamps;

            foreach (var p in parts)
            {
                if (KCTUtilities.IsClamp(p))
                {
                    clampState = ClampsState.HasClamps;
                    break;
                }
            }
            Profiler.EndSample();
        }

        private void UpdateRFTanks()
        {
            foreach (var cn in ShipNodeCompressed.Node.GetNodes("PART"))
            {
                foreach (var module in cn.GetNodes("MODULE"))
                {
                    if (module.GetValue("name") == "ModuleFuelTanks")
                    {
                        if (module.HasValue("timestamp"))
                        {
                            RP0Debug.Log("Updating RF timestamp on a part");
                            module.SetValue("timestamp", Planetarium.GetUniversalTime().ToString());
                        }
                    }
                }
            }
        }

        private bool AreTanksFull(List<Part> parts)
        {
            Profiler.BeginSample("RP0AreTanksFull");
            foreach (var p in parts)
            {
                foreach (var r in p.Resources)
                {
                    if (r.flowState && (Database.ResourceInfo.LCResourceTypes.ValueOrDefault(r.resourceName) & LCResourceType.Fuel) != 0 &&
                        Math.Abs(r.amount - r.maxAmount) >= 1)
                    {
                        Profiler.EndSample();
                        return false;
                    }
                }
            }

            Profiler.EndSample();
            return true;
        }

        public bool AreTanksFull() => tanksFull;

        private void FillUnlockedFuelTanks()
        {
            foreach (ConfigNode p in ShipNodeCompressed.Node.GetNodes("PART"))
            {
                var resList = p.GetNodes("RESOURCE");
                foreach (var res in resList)
                {
                    if ((Database.ResourceInfo.LCResourceTypes.ValueOrDefault(res.GetValue("name")) & LCResourceType.Fuel) != 0 &&
                        bool.Parse(res.GetValue("flowState")))
                    {
                        var maxAmt = res.GetValue("maxAmount");
                        res.SetValue("amount", maxAmt);
                    }
                }
            }
        }

        private void StorePartNames(List<Part> parts)
        {
            Profiler.BeginSample("RP0StorePartNames");
            partNames.Clear();
            foreach (var p in parts)
                partNames.Add(p.partInfo.name);
            Profiler.EndSample();
        }

        public bool IsCrewable() => isCrewable;

        private bool IsCrewable(List<Part> parts)
        {
            foreach (var p in parts)
                if (p.CrewCapacity > 0)
                    return true;

            return false;
        }

        public double GetTotalMass()
        {
            return mass;
        }

        public Vector3 GetShipSize()
        {
            if (ShipSize.sqrMagnitude > 0)
                return ShipSize;

            if (ShipNodeCompressed.Node is null) // true when first loading VAB
                return Vector3.zero;
            ShipTemplate template = new ShipTemplate();
            template.LoadShip(ShipNodeCompressed.Node);
            ShipSize = template.GetShipSize();
            ShipNodeCompressed.CompressAndRelease();
            
            return ShipSize;
        }

        public double GetTotalCost()
        {
            if (cost == 0 || emptyCost == 0)
            {
                cost = KCTUtilities.GetTotalVesselCost(ShipNodeCompressed.Node);
                emptyCost = KCTUtilities.GetTotalVesselCost(ShipNodeCompressed.Node, false);
                ShipNodeCompressed.CompressAndRelease();
            }

            return cost;
        }

        public double GetRushEfficiencyCost()
        {
            double effic = LC.Efficiency;
            double newEffic = effic * 0.9d;
            return effic - newEffic;
        }

        public bool RemoveFromBuildList(out int oldIndex)
        {
            bool removed = false;
            oldIndex = -1;
            if (LC == null)
            {
                RP0Debug.Log("Could not find the LC to remove vessel!");
                return false;
            }
            else
            {
                oldIndex = _lc.Warehouse.IndexOf(this);
                if (oldIndex >= 0)
                {
                    removed = true;
                    _lc.Warehouse.RemoveAt(oldIndex);
                    oldIndex = -1; // report notfound for removed from warehouse
                }
                if (!removed)
                {
                    oldIndex = _lc.BuildList.IndexOf(this);
                    if (oldIndex >= 0)
                    {
                        removed = true;
                        _lc.BuildList.RemoveAt(oldIndex);
                        _lc.RecalculateBuildRates();
                    }
                }
            }
            RP0Debug.Log($"Removing {shipName} from {_lc.Name} storage/list.");
            if (!removed)
            {
                // This will happen when we launch the vessel (or we remove an edited vessel)
                // because the VP instance is not the same instance as what's stored in the LC, just a copy.
                // We could try to be smarter, but eh. At least we're going to check warehouse first
                // since launching is the usual case.
                RP0Debug.Log("Failed to remove ship from list! Performing direct comparison of ids...");

                for (int i = _lc.Warehouse.Count; i-- > 0;)
                {
                    VesselProject vp = _lc.Warehouse[i];
                    if (vp.shipID == shipID)
                    {
                        RP0Debug.Log("Ship found in Warehouse list. Removing...");
                        oldIndex = -1; // report notfound for removed from warehouse
                        removed = true;
                        _lc.Warehouse.RemoveAt(i);
                        break;
                    }
                }
                if (!removed)
                {
                    for (int i = _lc.BuildList.Count; i-- > 0;)
                    {
                        VesselProject vp = _lc.BuildList[i];
                        if (vp.shipID == shipID)
                        {
                            RP0Debug.Log("Ship found in BuildList. Removing...");
                            removed = true;
                            _lc.BuildList.RemoveAt(i);
                            oldIndex = i;
                            _lc.RecalculateBuildRates();
                            break;
                        }
                    }
                }
            }

            if (removed)
                RP0Debug.Log("Sucessfully removed vessel from LC.");
            else 
                RP0Debug.Log("Still couldn't remove ship!");

            return removed;
        }

        public List<PseudoPart> GetPseudoParts()
        {
            List<PseudoPart> retList = new List<PseudoPart>();

            foreach (ConfigNode cn in ShipNodeCompressed.Node.GetNodes("PART"))
            {
                string name = cn.GetValue("part");
                string pID;
                if (name != null)
                {
                    string[] split = name.Split('_');
                    name = split[0];
                    pID = split[1];
                }
                else
                {
                    name = cn.GetValue("name");
                    pID = cn.GetValue("uid");
                }

                PseudoPart returnPart = new PseudoPart(name, pID);
                retList.Add(returnPart);
            }
            return retList;
        }

        public bool AreAllPartsValid()
        {
            if (partNames.Count > 0)
            {
                foreach (var s in partNames)
                    if (KCTUtilities.GetAvailablePartByName(s) == null)
                        return false;
            }

            return true;
        }

        public List<string> GetMissingParts()
        {
            List<string> missing = new List<string>();
            foreach(var name in partNames)
            {
                if (KCTUtilities.GetAvailablePartByName(name) == null)
                {
                    //invalid part detected!
                    missing.Add(name);
                }
            }
            return missing;
        }

        public Dictionary<AvailablePart, PartPurchasability> GetPartsWithPurchasability()
        {
            var res = new Dictionary<AvailablePart, PartPurchasability>();

            if (ResearchAndDevelopment.Instance == null)
                return res;

            List<AvailablePart> apList = new List<AvailablePart>();
            foreach (string partName in partNames)
            {
                AvailablePart part = PartLoader.getPartInfoByName(partName);
                apList.Add(part);
            }

            res = KCTUtilities.GetPartsWithPurchasability(apList);
            return res;
        }

        public void RecalculateEffectiveCost(List<Part> parts)
        {
            Profiler.BeginSample("RP0RecalculateEffectiveCost");
            var state = new ECCalculationState();
            effectiveCost = ComputeEffectiveCost(parts, state);
            ApplyCostState(state);
            Profiler.EndSample();
        }

        public void RecalculateEffectiveCost(List<ConfigNode> parts)
        {
            Profiler.BeginSample("RP0RecalculateEffectiveCost");
            var state = new ECCalculationState();
            effectiveCost = ComputeEffectiveCost(parts, state);
            ApplyCostState(state);
            Profiler.EndSample();
        }

        public static double GetEffectiveCost(List<Part> parts)
        {
            Profiler.BeginSample("RP0GetEffectiveCost");
            var state = new ECCalculationState();
            double result = ComputeEffectiveCost(parts, state);
            Profiler.EndSample();
            return result;
        }

        public static double GetEffectiveCost(List<ConfigNode> parts)
        {
            Profiler.BeginSample("RP0GetEffectiveCost");
            var state = new ECCalculationState();
            double result = ComputeEffectiveCost(parts, state);
            Profiler.EndSample();
            return result;
        }

        private static double ComputeEffectiveCost(IEnumerable<object> parts, ECCalculationState state)
        {
            double totalEffectiveCost = 0;
            foreach (object o in parts)
                totalEffectiveCost += GetEffectiveCostInternal(o, state);
            totalEffectiveCost += GetResourceEffectiveCost(state);

            double globalMultiplier = ApplyGlobalCostModifiers(state);
            double multipliedCost = totalEffectiveCost * globalMultiplier;
            state.EngineWearEC *= globalMultiplier;
            RP0Debug.Log($"Total eff cost: {totalEffectiveCost}; global mult: {globalMultiplier}; multiplied cost: {multipliedCost}");

            return multipliedCost;
        }

        private static double GetResourceEffectiveCost(ECCalculationState state)
        {
            double total = 0d;
            foreach (var kvp in state.ResourceAmounts)
            {
                double mult = Database.SettingsSC.GetResourceVariableMult(kvp.Key) - 1d;
                if (mult == 0d)
                    continue;

                total += Database.SettingsSC.EffectiveCostPerLiterPerResourceMult * mult * kvp.Value;
            }
            return total;
        }

        private void ApplyCostState(ECCalculationState state)
        {
            resourceAmounts.Clear();
            foreach (var kvp in state.ResourceAmounts)
                resourceAmounts[kvp.Key] = kvp.Value;

            globalTags.Clear();
            foreach (var tag in state.GlobalTags)
                globalTags.Add(tag);

            tagEffectiveCosts.Clear();
            tagEffectiveCosts.AddRange(state.TagEffectiveCosts);

            humanRated = state.HumanRated;
            engineWearEC = state.EngineWearEC;
        }
        
        // A little silly, but made to mirror ShipConstruction.GetPartCostsAndMass
        public static void GetPartCostsAndMass(Part p, out float dryCost, out float fuelCost, out float dryMass, out float fuelMass, Dictionary<string, double> resources)
        {
            dryCost = (float)GetPartCosts(p, false);
            fuelCost = (float)GetPartCosts(p) - dryCost;
            dryMass = p.mass;
            double fMass = 0;
            for (int i = p.Resources.Count; i-- > 0;)
            {
                PartResource res = p.Resources[i];
                fMass += res.amount * res.info.density;
                resources.TryGetValue(res.resourceName, out double amt);
                amt += res.maxAmount;
                resources[res.resourceName] = amt;
            }
            fuelMass = (float)fMass;
        }

        private static double GetEffectiveCostInternal(object o, ECCalculationState state)
        {
            ConfigNode partNode = o as ConfigNode;
            Part partRef = o as Part;
            bool isNode = partNode != null;
            if (!isNode && partRef == null)
                return 0d;

            string name;
            AvailablePart availablePart;
            if (isNode)
            {
                name = KCTUtilities.GetPartNameFromNode(partNode);
                availablePart = KCTUtilities.GetAvailablePartByName(name);
                if (availablePart == null)
                    return 0d;
                partRef = availablePart.partPrefab;
            }
            else
            {
                availablePart = partRef.partInfo;
                if (availablePart == null)
                    return 0d;
                name = availablePart.name;
            }

            float dryCost;
            float fuelCost;
            float dryMass;
            float fuelMass;

            if (isNode)
            {
                ShipConstruction.GetPartCostsAndMass(partNode, availablePart, out dryCost, out fuelCost, out dryMass, out fuelMass);
                foreach (ConfigNode rNode in partNode.nodes)
                {
                    if (rNode.name != "RESOURCE")
                        continue;

                    string rName = rNode.GetValue("name");
                    _tempResourceAmounts[rName] = double.Parse(rNode.GetValue("maxAmount"));
                }
            }
            else
            {
                GetPartCostsAndMass(partRef, out dryCost, out fuelCost, out dryMass, out fuelMass, _tempResourceAmounts);
            }

            float wetMass = dryMass + fuelMass;
            float cost = dryCost + fuelCost;

            double partMultiplier = Database.SettingsSC.GetPartVariable(name);

            // TODO: Add support for upgraded tags here
            double moduleMultiplier = FindApplyTags(o, state);

            foreach (var kvp in _tempResourceAmounts)
            {
                state.ResourceAmounts.TryGetValue(kvp.Key, out double amt);
                amt += kvp.Value;
                state.ResourceAmounts[kvp.Key] = amt;
            }
            
            double effectiveCost = partMultiplier * moduleMultiplier * cost;
            double engineWear = 0d;

            if (partRef.FindModuleImplementing<ModuleEngines>() != null)
            {
                RealFuels.ModuleEngineConfigsBase mecb = partRef.FindModuleImplementing<RealFuels.ModuleEngineConfigsBase>();

                double runTime = 0;
                double ratedBurnTime = 0;
                if (!isNode)
                {
                    foreach (PartModule module in partRef.Modules)
                    {
                        string s = module.moduleName;
                        if (s == "TestFlightReliability_EngineCycle")
                            runTime = Convert.ToDouble(module.Fields.GetValue("engineOperatingTime"));
                        else if (s == "ModuleTestLite")
                            runTime = Convert.ToDouble(module.Fields.GetValue("runTime"));
                        if (runTime > 0)  //There can be more than one TestLite module per part
                            break;
                    }
                    if (mecb != null)
                        mecb.config.TryGetValue("ratedBurnTime", ref ratedBurnTime);
                }
                else
                {
                    bool lacksRBT;
                    string mecbName;
                    if (mecb == null)
                    {
                        lacksRBT = true;
                        mecbName = null;
                    }
                    else
                    {
                        lacksRBT = false;
                        mecbName = mecb.moduleName;
                    }

                    foreach (ConfigNode modNode in partNode.nodes)
                    {
                        if (modNode.name != "MODULE")
                            continue;

                        string s = modNode.GetValue("name");

                        if (s == "TestFlightReliability_EngineCycle")
                            modNode.TryGetValue("engineOperatingTime", ref runTime);
                        else if (s == "ModuleTestLite")
                            modNode.TryGetValue("runTime", ref runTime);
                        else if (s == mecbName)
                        {
                            string config = modNode.GetValue("configuration");
                            // ignore patches/subconfigs for now
                            foreach (var cn in mecb.configs)
                            {
                                if (cn.GetValue("name") == config)
                                {
                                    cn.TryGetValue("ratedBurnTime", ref ratedBurnTime);
                                    break;
                                }
                            }
                        }
                        if (runTime > 0 && (lacksRBT || ratedBurnTime > 0)) //There can be more than one TestLite module per part
                            break;
                    }
                }
                engineWear = Formula.EngineRefurbishmentWear(runTime, ratedBurnTime);
            }

            if (effectiveCost < 0)
                effectiveCost = 0;

            // Used engines keep their full effective cost for integration and edits;
            // their wear only raises refurbishment (BP and cost).
            state.EngineWearEC += engineWear * effectiveCost;

            UpdateTagECs(effectiveCost, state);

            RP0Debug.Log($"Eff cost for {name}: {effectiveCost} (cost: {cost}; dryCost: {dryCost}; wetMass: {wetMass}; dryMass: {dryMass}; partMultiplier: {partMultiplier}; moduleMultiplier: {moduleMultiplier})");

            _tempTags = null;
            _tempResourceAmounts.Clear();

            return effectiveCost;
        }

        private static void UpdateTagECs(double ec, ECCalculationState state)
        {
            if (_tempTags == null)
                return;

            foreach (var t in state.TagEffectiveCosts)
            {
                if (!t.SameTags(_tempTags))
                    continue;

                t.ec += ec;
                return;
            }

            var holder = new TagsToEC();
            holder.tags.AddRange(_tempTags);
            holder.ec = ec;
            state.TagEffectiveCosts.Add(holder);
        }

        public double ApplyGlobalCostModifiers()
        {
            humanRated = false;
            double costMod = 1d;
            foreach (var x in globalTags)
            {
                if (Database.KCTCostModifiers.TryGetValue(x, out var mod))
                {
                    costMod *= mod.globalMult;
                    humanRated |= mod.isHumanRating;
                }
            }
            return costMod;
        }

        private static double ApplyGlobalCostModifiers(ECCalculationState state)
        {
            state.HumanRated = false;
            double costMod = 1d;
            foreach (string x in state.GlobalTags)
            {
                if (Database.KCTCostModifiers.TryGetValue(x, out var mod))
                {
                    costMod *= mod.globalMult;
                    state.HumanRated |= mod.isHumanRating;
                }
            }
            return costMod;
        }

        private static double FindApplyTags(object o, ECCalculationState state)
        {
            double mult = 1;
            _tempTags = ModuleTagList.GetTags(o);
            if (_tempTags == null)
                return mult;

            foreach (var x in _tempTags)
            {
                if (Database.KCTCostModifiers.TryGetValue(x, out var mod))
                {
                    mult *= mod.partMult;
                    if (mod.globalMult != 1d)
                        state.GlobalTags.Add(mod.name);
                }
            }
            return mult;
        }

        public static double GetPartCosts(Part part, bool includeFuel = true)
        {
            double cost = part.partInfo.cost + part.GetModuleCosts(part.partInfo.cost);
            foreach (PartResource rsc in part.Resources)
            {
                PartResourceDefinition def = PartResourceLibrary.Instance.GetDefinition(rsc.resourceName);
                double fuel = includeFuel ? (rsc.maxAmount - rsc.amount) : rsc.maxAmount;
                cost -= fuel * def.unitCost;
            }
            return cost;
        }

        public bool AreAllPartsUnlocked() => GetPartsWithPurchasability().Values.All(v => v.Status == PurchasabilityStatus.Purchased);

        public string GetItemName() => shipName;

        public double GetBuildRate() => BuildRate;

        public double UpdateLeaderEffect()
        {
            _modifiedEC = effectiveCost;
            double globalMult = ApplyGlobalCostModifiers();
            foreach (var t in tagEffectiveCosts)
            {
                double ec = t.ec * Leaders.LeaderUtils.GetPartEffectiveCostEffect(t.tags);
                _modifiedEC += (ec - t.ec) * globalMult;
            }
            _modifiedEC *= Leaders.LeaderUtils.GetGlobalEffectiveCostEffect(globalTags, resourceAmounts);
            double modifiedBP = Formula.GetVesselBuildPoints(_modifiedEC);
            if (modifiedBP < 1d)
                modifiedBP = 1d;

            _leaderEffect = buildPoints / modifiedBP;
            return _leaderEffect;
        }

        public double UpdateBuildRate()
        {
            if (LC == null)
                return 0d;

            _buildRate = KCTUtilities.GetBuildRate(this) * LC.StrategyRateMultiplier * UpdateLeaderEffect();
            if (_buildRate < 0d)
                _buildRate = 0d;

            return _buildRate;
        }

        public double GetFractionComplete() => progress / buildPoints;

        public double GetTimeLeft()
        {
            return GetTimeLeft(out _);
        }

        public double GetTimeLeft(out double newEff)
        {
            newEff = LC.Efficiency;
            if (BuildRate > 0)
            {
                double bpLeft = buildPoints - progress;
                if (LC.Efficiency == LCEfficiency.MaxEfficiency)
                    return bpLeft / BuildRate;

                return CalculateTimeLeftForBuildRate(bpLeft, BuildRate / LC.Efficiency, newEff, out newEff);
            }
            else
                return double.PositiveInfinity;
        }

        public double GetTimeLeftEst(double offset)
        {
            return GetTimeLeftEst(offset, LC.Efficiency, out _);
        }

        public double GetTimeLeftEst(double offset, double startingEff, out double newEff)
        {
            if (BuildRate > 0)
            {
                return GetTimeLeft(out newEff);
            }

            newEff = LC.Efficiency;
            double bp = buildPoints;
            double rate = KCTUtilities.GetBuildRate(LC, GetTotalMass(), bp, humanRated) * LC.StrategyRateMultiplier * LeaderEffect * LC.RushRate;
            if (rate == 0)
                return double.PositiveInfinity;

            double bpLeft = bp - progress;
            if (newEff == LCEfficiency.MaxEfficiency)
                return bpLeft / (rate * newEff);

            return CalculateTimeLeftForBuildRate(bpLeft, rate, startingEff, out newEff);
        }

        /// <summary>
        /// Dumb version of this: we'll just see-saw for four iterations
        /// And hope we get reasonably close. If we're less than a day
        /// away, just report the time for the current efficiency with no increase
        /// </summary>
        /// <param name="bp"></param>
        /// <param name="rate"></param>
        /// <returns></returns>
        public double CalculateTimeLeftForBuildRate(double bp, double rate, double startingEff, out double newEff)
        {
            newEff = startingEff;
            double timeLeft = bp / (rate * startingEff);
            if (timeLeft < 86400d)
                return timeLeft;

            if (LC?.EfficiencySource == null)
                return timeLeft;

            double portion = LC.Engineers / (double)LC.MaxEngineers;
            for (int i = 0; i < 4; ++i)
            {
                timeLeft = bp / (rate * LC.EfficiencySource.PredictWeightedEfficiency(LC.IsRushing, timeLeft, portion, out newEff, startingEff));
            }
            return timeLeft;
        }

        public ProjectType GetProjectType() => Type;

        public bool IsComplete() => progress >= buildPoints;

        public double IncrementProgress(double UTDiff)
        {
            double bR = BuildRate;
            if (bR == 0)
                return 0d;

            double toGo = buildPoints - progress;
            double amt = bR * UTDiff;
            progress += bR * UTDiff;
            if (IsComplete())
            {
                MoveVesselToWarehouse();
                if (amt > toGo)
                    return (1d - toGo / amt) * UTDiff;
            }

            return 0d;
        }

        public void MoveVesselToWarehouse()
        {
            SCMEvents.Instance.KCTButtonStockImportant = true;

            // use getter first just in case
            LC.BuildList.Remove(this);
            _lc.Warehouse.Add(this);
            _lc.RecalculateBuildRates();

            RP0Debug.Log($"Moved vessel {shipName} to {KSC.KSCName}'s {LC.Name} storage.");

            KCT_GUI.ResetBLWindow(false);
            if (!KCTSettings.Instance.DisableAllMessages)
            {
                var Message = StringBuilderCache.Acquire();
                Message.AppendLine("The following vessel is complete:");
                Message.AppendLine(shipName);
                Message.AppendLine($"Please check the Storage at {_lc.Name} at {KSC.KSCName} to launch it.");
                var m = new MessageSystem.Message("Vessel Complete!", Message.ToStringAndRelease(), MessageSystemButton.MessageButtonColor.GREEN, MessageSystemButton.ButtonIcons.COMPLETE);
                MessageSystem.Instance.AddMessage(m);
            }

            MaintenanceHandler.Instance?.ScheduleMaintenanceUpdate();
        }

        public void ReleaseShipNode()
        {
            ShipNodeCompressed.CompressAndRelease();
        }

        public void RemoveMissingSymmetry()
        {
            //loop through, find all sym = lines and find the part they reference
            int referencesRemoved = 0;
            foreach (ConfigNode partNode in ShipNodeCompressed.Node.GetNodes("PART"))
            {
                List<string> toRemove = new List<string>();
                foreach (string symPart in partNode.GetValues("sym"))
                {
                    //find the part in the ship
                    if (ShipNodeCompressed.Node.GetNodes("PART").FirstOrDefault(cn => cn.GetValue("part") == symPart) == null)
                        toRemove.Add(symPart);
                }

                foreach (string remove in toRemove)
                {
                    foreach (ConfigNode.Value val in partNode.values)
                    {
                        if (val.value == remove)
                        {
                            referencesRemoved++;
                            partNode.values.Remove(val);
                            break;
                        }
                    }
                }
            }
            RP0Debug.Log($"Removed {referencesRemoved} invalid symmetry references.");
        }

        public ShipConstruct CreateShipConstructAndRelease()
        {
            var sc = new ShipConstruct();
            if (!sc.LoadShip(ShipNodeCompressed.Node))
                sc = null;

            ReleaseShipNode();

            return sc;
        }

        public void LinkToLC(LaunchComplex lc)
        {
            LC = lc;
            if (lc == null)
            {
                _buildRate = 0d;
                return;
            }
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            if (SpaceCenterManagement.Instance.LoadedSaveVersion < SpaceCenterManagement.VERSION)
            {
                if (SpaceCenterManagement.Instance.LoadedSaveVersion < 7)
                {
                    double intPoints = 0d;
                    node.TryGetValue("integrationPoints", ref intPoints);
                    buildPoints += intPoints;
                }
            }
        }
    }

    public class PseudoPart
    {
        public string Name;
        public uint Uid;

        public PseudoPart(string PartName, uint ID)
        {
            Name = PartName;
            Uid = ID;
        }

        public PseudoPart(string PartName, string ID)
        {
            Name = PartName;
            Uid = uint.Parse(ID);
        }
    }

    public enum PurchasabilityStatus { Unavailable = 0, Purchasable = 1, Purchased = 2 }

    public struct PartPurchasability
    {
        public PurchasabilityStatus Status;
        public int PartCount;

        public PartPurchasability(PurchasabilityStatus status, int partCount)
        {
            Status = status;
            PartCount = partCount;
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
