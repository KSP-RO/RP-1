using UnityEngine;

namespace RP0
{
    public static partial class KCT_GUI
    {
        private static string _newName = "Launch Complex 1";
        private static RenameType _renameType = RenameType.None;

        public static void DrawNewPadWindow(int windowID)
        {
            LaunchComplex curLC = SpaceCenterManagement.Instance.ActiveSC.ActiveLC;
            NewPadQuote quote = LCActions.GetNewPadQuote(curLC);
            LCData stats = quote.Stats;

            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Name:", GUILayout.ExpandWidth(false));
            _newName = GUILayout.TextField(_newName, _MaxNameChars);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Maximum tonnage:", GUILayout.ExpandWidth(false));
            GUILayout.Label($"{stats.massMax:N0}", GetLabelRightAlignStyle());
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Minimum tonnage:", GUILayout.ExpandWidth(false));
            GUILayout.Label($"{stats.MassMin:N0}", GetLabelRightAlignStyle());
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Size Limits:", GUILayout.ExpandWidth(false));
            GUILayout.Label(LaunchComplex.SupportedSizeAsPrettyTextCalc(stats.sizeMax), GetLabelRightAlignStyle());
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Human Rated:");
            GUILayout.Label(stats.isHumanRated ? "Yes" : "No", GetLabelRightAlignStyle(), GUILayout.ExpandWidth(false));
            GUILayout.EndHorizontal();

            if (quote.Cost > 0)
            {
                string sBuildTime = RP0DTUtils.PrintDateDelta(quote.BuildTime, includeTime: false);

                GUILayout.BeginHorizontal();
                GUILayout.Label("Cost:", GUILayout.ExpandWidth(false));
                GUILayout.Label($"√{quote.ModifiedCost:N0}", GetLabelRightAlignStyle());
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Est. construction time:", GUILayout.ExpandWidth(false));
                GUILayout.Label(sBuildTime, GetLabelRightAlignStyle());
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Build") && ValidatePadCreationParameters(curLC))
            {

                GUIStates.ShowNewPad = false;
                _centralWindowPosition.height = 1;
                _centralWindowPosition.width = 150;
                _centralWindowPosition.x = (Screen.width - 150) / 2;
                GUIStates.ShowBuildList = true;

                LCActions.BuildPad(curLC, _newName);
            }

            if (GUILayout.Button("Cancel"))
            {
                _centralWindowPosition.height = 1;
                _centralWindowPosition.width = 150;
                _centralWindowPosition.x = (Screen.width - 150) / 2;
                GUIStates.ShowNewPad = false;
                GUIStates.ShowBuildList = true;
            }

            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            CenterWindow(ref _centralWindowPosition);
        }

        public static void DrawRenameWindow(int windowID)
        {
            GUILayout.BeginVertical();
            GUILayout.Label("Name:");
            _newName = GUILayout.TextField(_newName, _MaxNameChars);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save"))
            {
                switch (_renameType)
                {
                    case RenameType.Vessel:
                    {
                        LCActions.RenameVessel(_selectedVesselId, _newName);
                        break;
                    }
                    case RenameType.Pad:
                    {
                        LCLaunchPad lp = SpaceCenterManagement.Instance.ActiveSC.ActiveLC.ActiveLPInstance;
                        lp.Rename(_newName);
                        break;
                    }
                    case RenameType.LaunchComplex:
                    {
                        LaunchComplex lc = SpaceCenterManagement.Instance.ActiveSC.ActiveLC;
                        lc.Rename(_newName);
                        break;
                    }
                }
                GUIStates.ShowRename = false;
                _centralWindowPosition.width = 150;
                _centralWindowPosition.x = (Screen.width - 150) / 2;
                GUIStates.ShowBuildList = true;
            }
            if (GUILayout.Button("Cancel"))
            {
                _centralWindowPosition.width = 150;
                _centralWindowPosition.x = (Screen.width - 150) / 2;
                GUIStates.ShowRename = false;
                GUIStates.ShowBuildList = true;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            CenterWindow(ref _centralWindowPosition);
        }
        private static bool ValidatePadCreationParameters(LaunchComplex lc)
        {
            switch (LCActions.ValidateNewPadName(lc, _newName))
            {
                case LCActions.PadNameResult.Empty:
                    ScreenMessages.PostScreenMessage("Enter a name for the new launchpad");
                    return false;
                case LCActions.PadNameResult.Taken:
                    ScreenMessages.PostScreenMessage("Another launchpad with the same name already exists");
                    return false;
                default:
                    return true;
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
