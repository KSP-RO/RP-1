using System.Collections.Generic;

namespace RP0
{
    /// <summary>
    /// The launch complex design that the New and Modify Launch Complex windows edit, and what the windows show for it.
    /// One design for the game session: both UIs edit the same one.
    /// </summary>
    public static class LCDesignSession
    {
        public static readonly LCDesign Design = new LCDesign();

        static LCDesignSession()
        {
            // the stats of the first design of a game session: the smallest pad LC
            Design.Data.massMax = 1f;
            Design.Data.sizeMax = new UnityEngine.Vector3(2f, 10f, 2f);
        }

        /// <summary>A New or Modify Launch Complex window is open.</summary>
        public static bool IsOpen => KCT_GUI.GUIStates.ShowNewLC || KCT_GUI.GUIStates.ShowModifyLC;

        /// <summary>The design changes the active LC, rather than building a new one.</summary>
        public static bool IsModify => KCT_GUI.GUIStates.ShowModifyLC;

        /// <summary>The LC that is modified. Null for a new LC.</summary>
        public static LaunchComplex ExistingLC => IsModify ? SpaceCenterManagement.Instance?.ActiveSC?.ActiveLC : null;

        /// <summary>The hangar is modified: its tonnage is fixed and it is always human-rated.</summary>
        public static bool IsHangar => ExistingLC != null && ExistingLC.LCType == LaunchComplexType.Hangar;

        /// <summary>Human rating can be chosen: for a new LC and for a pad LC.</summary>
        public static bool CanSetHumanRated => !IsHangar;

        /// <summary>The design has launch pads, and so a cost for each extra pad.</summary>
        public static bool HasPads => !IsHangar;

        /// <summary>The stats can be set to fit only the vessel in the editor: when modifying a pad LC.</summary>
        public static bool CanClean => IsModify && !IsHangar;

        /// <summary>The supported resources can be cleared in one go: outside the editor.</summary>
        public static bool CanClearResources => !HighLogic.LoadedSceneIsEditor;

        /// <summary>The vessel in the editor would not fit an LC with the design's stats. Always false outside the editor.</summary>
        public static bool IsIncompatibleWithEditorVessel => Design.IsIncompatibleWithEditorVessel();

        /// <summary>Refreshes the resource list and the costs after the stats changed.</summary>
        public static void Refresh()
        {
            Design.RefreshResourceNames();
            Design.Update(ExistingLC, true);
        }

        /// <summary>Sets the stats to fit only the vessel in the editor, keeping the LC's type and upgrade limits.</summary>
        public static void Clean()
        {
            if (CanClean)
                Design.SetFromVessel(SpaceCenterManagement.Instance.EditorVessel, ExistingLC);
        }

        /// <summary>Sets the stats back to those of the LC that is modified.</summary>
        public static void ResetToExisting()
        {
            if (ExistingLC != null)
                Design.SetFrom(ExistingLC);
        }

        /// <summary>Removes the support of every resource the design's LC type lists.</summary>
        public static void ClearResources()
        {
            if (!CanClearResources)
                return;
            IReadOnlyList<string> names = Design.ResourceNames;
            for (int i = 0; i < names.Count; i++)
                Design.SetResourceAmount(names[i], 0d);
        }

        public static LCDesign.ValidationResult Validate() => Design.Validate(ExistingLC);

        /// <summary>
        /// Builds the new LC or starts the modification, with the costs of the last <see cref="Refresh"/>.
        /// Closes the windows unless the result is <see cref="LCDesign.CommitResult.VesselsUnsupported"/>.
        /// </summary>
        public static LCDesign.CommitResult Commit(out List<VesselProject> unsupportedVessels)
        {
            LCDesign.CommitResult result = Design.Commit(ExistingLC, out unsupportedVessels);
            if (result != LCDesign.CommitResult.VesselsUnsupported)
                KCT_GUI.CloseNewLC();
            return result;
        }
    }
}
