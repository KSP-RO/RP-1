using System.Collections.Generic;

namespace RP0
{
    /// <summary>
    /// The vessel plans (SpaceCenterManagement.BuildPlans): saved vessels the player can integrate again without
    /// loading them in the editor.
    /// </summary>
    public static class VesselPlans
    {
        public enum AddCheck { Ok, NoVessel, UntitledName, EmptyName }

        public enum IntegrateResult { Ok, HangarNotOperational, NoOperationalLC, NoCompatibleLC }

        /// <summary>
        /// Whether the vessel in the editor can be added to the plans.
        /// </summary>
        public static AddCheck CanAddEditorVessel()
        {
            if (EditorLogic.fetch.ship == null || EditorLogic.fetch.ship.Parts == null || EditorLogic.fetch.ship.Parts.Count == 0)
                return AddCheck.NoVessel;
            if (EditorLogic.fetch.ship.shipName == "Untitled Space Craft")
                return AddCheck.UntitledName;
            if (EditorLogic.fetch.ship.shipName == "")
                return AddCheck.EmptyName;
            return AddCheck.Ok;
        }

        // Following is mostly duplicating the AddVesselToBuildList set of methods
        /// <summary>
        /// Adds the vessel in the editor to the plans, after the part checks.
        /// </summary>
        public static void AddEditorVessel()
        {
            AddEditorVessel(EditorLogic.fetch.launchSiteName);
        }

        public static void AddEditorVessel(string launchSite)
        {
            if (string.IsNullOrEmpty(launchSite))
            {
                launchSite = EditorLogic.fetch.launchSiteName;
            }
            VesselProject vp = new VesselProject(EditorLogic.fetch.ship, launchSite, EditorLogic.FlagURL, true)
            {
                shipName = EditorLogic.fetch.shipNameField.text,
                LCID = System.Guid.Empty
            };

            var v = new VesselBuildValidator
            {
                SuccessAction = Add,
                CheckAvailableFunds = false,
                BypassFacilityRequirements = true
            };
            v.ProcessVessel(vp);
        }

        /// <summary>
        /// Adds a vessel to the plans. Replaces a plan of the same name.
        /// </summary>
        public static void Add(VesselProject vp)
        {
            ScreenMessage message;
            if (SpaceCenterManagement.Instance.BuildPlans.ContainsKey(vp.shipName))
            {
                SpaceCenterManagement.Instance.BuildPlans.Remove(vp.shipName);
                message = new ScreenMessage($"Replacing previous plan for {vp.shipName} in the Plans list.", 4f, ScreenMessageStyle.UPPER_CENTER);
                ScreenMessages.PostScreenMessage(message);
            }
            SpaceCenterManagement.Instance.BuildPlans.Add(vp.shipName, vp);

            RP0Debug.Log($"Added {vp.shipName} to plans list at KSC {SpaceCenterManagement.Instance.ActiveSC.KSCName}. Cost: {vp.cost}");
            RP0Debug.Log($"Launch site is {vp.launchSite}");
            string text = $"Added {vp.shipName} to plans list.";
            message = new ScreenMessage(text, 4f, ScreenMessageStyle.UPPER_CENTER);
            ScreenMessages.PostScreenMessage(message);
        }

        /// <summary>
        /// Fills <paramref name="into"/> with the plans whose parts all still exist, sorted by name.
        /// </summary>
        public static void GetValid(List<VesselProject> into)
        {
            into.Clear();
            IList<VesselProject> plans = SpaceCenterManagement.Instance.BuildPlans.Values;
            for (int i = 0; i < plans.Count; i++)
            {
                if (plans[i].AllPartsValid)
                    into.Add(plans[i]);
            }
        }

        /// <summary>
        /// How many plans use parts that no longer exist. They are kept but can't be listed or integrated.
        /// </summary>
        public static int InvalidCount
        {
            get
            {
                int n = 0;
                IList<VesselProject> plans = SpaceCenterManagement.Instance.BuildPlans.Values;
                for (int i = 0; i < plans.Count; i++)
                {
                    if (!plans[i].AllPartsValid)
                        n++;
                }
                return n;
            }
        }

        /// <summary>
        /// Removes the plan from the plans list.
        /// </summary>
        public static void Remove(VesselProject plan)
        {
            var plans = SpaceCenterManagement.Instance.BuildPlans;
            if (plans.TryGetValue(plan.shipName, out VesselProject stored) && stored == plan)
                plans.Remove(plan.shipName);
        }

        /// <summary>
        /// Cost of a plan after currency modifiers.
        /// </summary>
        public static double GetCost(VesselProject plan)
        {
            return -CurrencyUtils.Funds(TransactionReasonsRP0.VesselPurchase, -plan.cost);
        }

        /// <summary>
        /// Adds a copy of the plan to the integration list of the first operational launch complex that can take it:
        /// the Hangar for planes, else the first rocket LC that meets the vessel's requirements. The usual integration
        /// checks follow, except the part checks.
        /// </summary>
        public static IntegrateResult Integrate(VesselProject plan)
        {
            var copy = plan.CreateCopy();
            IntegrateResult result = FindCompatibleLC(copy, out LaunchComplex targetLC);
            if (targetLC != null)
                KCTUtilities.TryAddVesselToBuildList(copy, skipPartChecks: true, targetLC);
            return result;
        }

        private static IntegrateResult FindCompatibleLC(VesselProject vp, out LaunchComplex targetLC)
        {
            targetLC = null;
            LCSpaceCenter sc = SpaceCenterManagement.Instance.ActiveSC;

            if (vp.Type == ProjectType.SPH)
            {
                if (!sc.Hangar.IsOperational)
                    return IntegrateResult.HangarNotOperational;

                targetLC = sc.Hangar;
                return IntegrateResult.Ok;
            }

            bool anyOperational = false;
            for (int i = 0; i < sc.LaunchComplexes.Count; i++)
            {
                LaunchComplex lc = sc.LaunchComplexes[i];
                if (lc.LCType != LaunchComplexType.Pad || !lc.IsOperational)
                    continue;

                anyOperational = true;
                if (vp.MeetsFacilityRequirements(lc.Stats, null))
                {
                    targetLC = lc;
                    return IntegrateResult.Ok;
                }
            }

            return anyOperational ? IntegrateResult.NoCompatibleLC : IntegrateResult.NoOperationalLC;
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
