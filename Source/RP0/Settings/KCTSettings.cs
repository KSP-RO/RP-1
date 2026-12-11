using System.IO;
using UnityEngine;
using ROUtils;

namespace RP0
{
    public class KCTSettings : HostedSingleton
    {
        private const string _fileName = "KCT_Config.txt";
        private readonly string _directory = KSPUtil.ApplicationRootPath + "GameData/RP-1/PluginData/";

        public static new KCTSettings Instance { get; private set; }

        [Persistent]
        public int MaxTimeWarp;
        [Persistent]
        public bool DisableAllMessages;
        [Persistent]
        public bool ShowSimWatermark;
        [Persistent]
        public bool AutoAlarms;
        [Persistent]
        public bool OverrideLaunchButton;
        [Persistent]
        public bool PreferBlizzyToolbar;
        [Persistent]
        public bool RandomizeCrew;
        [Persistent]
        public int WindowMode = 1;
        [Persistent]
        public bool CleanUpKSCDebris;
        [Persistent]
        public bool UseDates;
        [Persistent]
        public bool InPlaceEdit;
        [Persistent]
        public bool DebugLogging;
        [Persistent]
        public bool LegacyUI;
        [Persistent]
        public bool NewUI;
        [Persistent]
        public bool CompactSpaceCenter;

        /// <summary>The windows drawn with IMGUI are shown. On while the settings aren't loaded.</summary>
        public static bool UseLegacyUI => Instance == null || Instance.LegacyUI;

        /// <summary>The windows drawn with KodeKit are shown, for each window that has one.</summary>
        public static bool UseNewUI => Instance != null && Instance.NewUI;

        /// <summary>Space Center Management shows only its lists, without the properties of the selected item.</summary>
        public static bool IsSpaceCenterCompact => Instance != null && Instance.CompactSpaceCenter;

        public static void SetSpaceCenterCompact(bool compact)
        {
            if (Instance == null || Instance.CompactSpaceCenter == compact)
                return;
            Instance.CompactSpaceCenter = compact;
            Instance.Save();
        }

        public KCTSettings(SingletonHost host) : base(host)
        {
            DisableAllMessages = true;
            ShowSimWatermark = true;
            OverrideLaunchButton = true;
            AutoAlarms = false;
            PreferBlizzyToolbar = false;
            CleanUpKSCDebris = true;
            UseDates = true;
            InPlaceEdit = false;
            DebugLogging = false;
            LegacyUI = true;
            NewUI = false;
        }

        public override void Awake()
        {
            Instance = this;
        }

        public void Load()
        {
            if (TimeWarp.fetch != null)
            {
                MaxTimeWarp = TimeWarp.fetch.warpRates.Length - 1;
            }

            if (File.Exists(Path.Combine(_directory, _fileName)))
            {
                ConfigNode cnToLoad = ConfigNode.Load(Path.Combine(_directory, _fileName));
                ConfigNode.LoadObjectFromConfig(this, cnToLoad);

                KCT_GUI.AssignRandomCrew = RandomizeCrew;
            }

            if (!LegacyUI && !NewUI)
                LegacyUI = true;
        }

        public void Save()
        {
            Directory.CreateDirectory(_directory);
            ConfigNode cnTemp = ConfigNode.CreateConfigFromObject(this, new ConfigNode());
            cnTemp.Save(Path.Combine(_directory, _fileName));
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
