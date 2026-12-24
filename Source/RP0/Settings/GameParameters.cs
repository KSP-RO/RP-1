using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace RP0
{
    [KSPAddon(KSPAddon.Startup.AllGameScenes, false)]
    public class GameVariablesCorrector : MonoBehaviour
    {
        public void Update()
        {
            GameVariables.Instance.contractPrestigeTrivial = 1f;
            GameVariables.Instance.contractPrestigeSignificant = 1f;
            GameVariables.Instance.contractPrestigeExceptional = 1f;

            Destroy(this);
        }
    }

    public class RP0Settings : GameParameters.CustomParameterNode
    {
        public override string Title { get { return "General Settings"; } }
        public override GameParameters.GameMode GameMode { get { return GameParameters.GameMode.ANY; } }
        public override string Section { get { return "RP-1"; } }
        public override string DisplaySection { get { return "RP-1"; } }
        public override int SectionOrder { get { return 1; } }
        public override bool HasPresets { get { return true; } }

        [GameParameters.CustomParameterUI("Include craft files", toolTip = "", newGameOnly = true)]
        public bool IncludeCraftFiles = true;

        [GameParameters.CustomParameterUI("Crews require proficiency training", toolTip = "Astronauts must complete lengthy proficiency training prior to their first launch in each cockpit or capsule.", gameMode = GameParameters.GameMode.SANDBOX | GameParameters.GameMode.CAREER)]
        public bool IsTrainingEnabled = true;

        [GameParameters.CustomParameterUI("Crews require mission training", toolTip = "Crews also require shorter mission-specific training prior to each launch.", gameMode = GameParameters.GameMode.SANDBOX | GameParameters.GameMode.CAREER)]
        public bool IsMissionTrainingEnabled = true;

        [GameParameters.CustomParameterUI("Enable crew retirement", toolTip = "Re-enabling this option can cause some of the older crewmembers to instantly retire.", gameMode = GameParameters.GameMode.SANDBOX | GameParameters.GameMode.CAREER)]
        public bool IsRetirementEnabled = true;

        [GameParameters.CustomParameterUI("Downtime post mission", toolTip = "Enable crew downtime post mission, crew will be unavailable for flight/training.")]
        public bool IsCrewRnREnabled = true;

        [GameParameters.CustomFloatParameterUI("Starting Confidence", minValue = 0f, maxValue = 1000f, stepCount = 21, displayFormat = "N0", gameMode = GameParameters.GameMode.CAREER)]
        public float StartingConfidence = 500f;

        [GameParameters.CustomFloatParameterUI("Starting Unlock Credit", minValue = 0f, maxValue = 100000f, stepCount = 21, displayFormat = "N0", gameMode = GameParameters.GameMode.CAREER)]
        public float StartingUnlockCredit = 25000f;

        [GameParameters.CustomFloatParameterUI("Build/Integration Rate", minValue = 0.1f, maxValue = 1.5f, stepCount = 15, displayFormat = "N1", gameMode = GameParameters.GameMode.CAREER)]
        public float BuildRate = 1f;

        [GameParameters.CustomFloatParameterUI("Research Rate", minValue = 0.1f, maxValue = 1.5f, stepCount = 15, displayFormat = "N1", gameMode = GameParameters.GameMode.CAREER)]
        public float ResearchRate = 1f;

        [GameParameters.CustomFloatParameterUI("Unlock Credit rate", minValue = 0.1f, maxValue = 2f, stepCount = 20, displayFormat = "N1", gameMode = GameParameters.GameMode.CAREER)]
        public float UnlockCredRate = 1f;

        [GameParameters.CustomFloatParameterUI("Crew Proficiency training rate", minValue = 0.5f, maxValue = 5f, stepCount = 46, displayFormat = "N1", gameMode = GameParameters.GameMode.CAREER, toolTip = "Value of 0.5 means training takes twice as long; 2 means training is twice as fast as normal.")]
        public float ProfTrainRate = 1f;

        [GameParameters.CustomFloatParameterUI("Crew Mission training rate", minValue = 0.5f, maxValue = 5f, stepCount = 46, displayFormat = "N1", gameMode = GameParameters.GameMode.CAREER, toolTip = "Value of 0.5 means training takes twice as long; 2 means training is twice as fast as normal.")]
        public float MissionTrainRate = 1f;

        [GameParameters.CustomFloatParameterUI("Kerbal Death Fixed Rep Loss", minValue = 20f, maxValue = 200f, stepCount = 31, displayFormat = "N0", gameMode = GameParameters.GameMode.CAREER)]
        public float RepLossNautDeathFixed = 50f;

        [GameParameters.CustomFloatParameterUI("Kerbal Death Percent Rep Loss", minValue = 0.05f, maxValue = 0.5f, stepCount = 46, displayFormat = "P0", gameMode = GameParameters.GameMode.CAREER)]
        public float RepLossNautDeathPercent = 0.1f;

        [GameParameters.CustomParameterUI("Enable career progress logging", gameMode = GameParameters.GameMode.CAREER)]
        public bool CareerLogEnabled = true;

        [GameParameters.CustomParameterUI("Kerbalism resource handling for avionics", toolTip = "Use Kerbalism (enabled) or Stock (disabled) rules for resource consumption during the flight scene.")]
        public bool AvionicsUseKerbalism = false;

        [GameParameters.CustomParameterUI("Procedural avionics window auto opens", toolTip = "When enabled, the Procedural Avionics configuration window is automatically opened when you right click on a part with Proc Avionics.")]
        public bool IsProcAvionicsAutoShown = true;

        [GameParameters.CustomParameterUI("Show tooling reminders", toolTip = "When enabled, a warning is shown on integration when the vessel has untooled parts.", gameMode = GameParameters.GameMode.CAREER)]
        public bool ShowToolingReminders = true;

        [GameParameters.CustomParameterUI("Make firing cooldown alarm", toolTip = "When enabled, an alarm will be automatically created when a leader is recruited that shows when that leader can be removed with a penalty.", gameMode = GameParameters.GameMode.CAREER)]
        public bool MakeAlarmCooldownOver = false; // TODO this should be changed to MakeFiringCooldownOver on a save breaking update

        [GameParameters.CustomParameterUI("Make hiring cooldown alarm", toolTip = "When enabled, an alarm will be automatically created when a leader is removed that shows when the leader can be re-hired.", gameMode = GameParameters.GameMode.CAREER)]
        public bool MakeAlarmHiringCooldownOver = true;

        [GameParameters.CustomParameterUI("Make free to remove alarm", toolTip = "When enabled, an alarm will be automatically created when a leader is recruited that shows when that leader can be removed without penalties.", gameMode = GameParameters.GameMode.CAREER)]
        public bool MakeAlarmFreeRemove = true;

        //[GameParameters.CustomParameterUI("Make retirement alarm", toolTip = "When enabled, an alarm will be automatically created when a leader is recruited that shows when that leader will retire on their own.")]
        // retirement of leaders is not used anymore, uncomment this if it is added back
        public bool MakeAlarmRetirement = true;

        [GameParameters.CustomParameterUI("Make program complete alarm", toolTip = "When enabled, an alarm will be automatically created when a program is activated that shows when that program must be completed by to avoid penalties.", gameMode = GameParameters.GameMode.CAREER)]
        public bool MakeAlarmProgramComplete = true;

        [GameParameters.CustomParameterUI("Enable no active contract warning", toolTip = "When enabled, a warning will be shown when launching a craft while you have no active contracts (excluding auto-accepted contracts).", gameMode = GameParameters.GameMode.CAREER)]
        public bool NoActiveContractWarning = true;

        [GameParameters.CustomIntParameterUI("Backup saves to keep", minValue = 0, maxValue = 20, gameMode = GameParameters.GameMode.CAREER, toolTip = "A backup save is made before each launch and before accepting a program. This is how many of each kind are kept. They are listed at the bottom of the Load Game dialog. Set to 0 to disable.")]
        public int BackupSavesToKeep = 5;

        // The following values are persisted to the savegame but are not shown in the difficulty settings UI
        public int CommsPayload = ContractGUI.MinPayload;
        public int WeatherPayload = ContractGUI.MinPayload;
        public string NewspaperTitle = "Space Gazette";
        public bool UseLastScreenshot = false;

        public bool AirlaunchTipShown = false;
        public bool Avionics_InterplanetaryWarningShown = false;
        public bool AvionicsWindow_ShowInfo1 = true;
        public bool AvionicsWindow_ShowInfo2 = true;
        public bool AvionicsWindow_ShowInfo3 = true;
        public bool NeverShowUntrainedReminders = false;
        public bool NeverShowHSFProgramReminders = false;

        public string CareerLog_URL;
        public string CareerLog_Token;

        public override void SetDifficultyPreset(GameParameters.Preset preset)
        {
            bool isCareer = MainMenu.newGameMode == Game.Modes.CAREER;
            IsTrainingEnabled = IsMissionTrainingEnabled = IsCrewRnREnabled = IsRetirementEnabled = isCareer;
            CareerLogEnabled = isCareer;
            ShowToolingReminders = isCareer;
            NoActiveContractWarning = isCareer;

            switch (preset)
            {
                case GameParameters.Preset.Easy:
                    IncludeCraftFiles = true;
                    RepLossNautDeathFixed = 50f;
                    RepLossNautDeathPercent = 0.1f;
                    StartingConfidence = 750f;
                    StartingUnlockCredit = 75000f;
                    BuildRate = 1.5f;
                    ResearchRate = 1.5f;
                    UnlockCredRate = 1f;
                    ProfTrainRate = 1f;
                    MissionTrainRate = 1f;
                    break;
                case GameParameters.Preset.Normal:
                    IncludeCraftFiles = true;
                    RepLossNautDeathFixed = 50f;
                    RepLossNautDeathPercent = 0.1f;
                    StartingConfidence = 500f;
                    StartingUnlockCredit = 50000f;
                    BuildRate = 1.2f;
                    ResearchRate = 1.2f;
                    UnlockCredRate = 1f;
                    ProfTrainRate = 1f;
                    MissionTrainRate = 1f;
                    break;
                case GameParameters.Preset.Moderate:
                    IncludeCraftFiles = false;
                    RepLossNautDeathFixed = 50f;
                    RepLossNautDeathPercent = 0.1f;
                    StartingConfidence = 500f;
                    StartingUnlockCredit = 25000f;
                    BuildRate = 1f;
                    ResearchRate = 1f;
                    UnlockCredRate = 1f;
                    ProfTrainRate = 1f;
                    MissionTrainRate = 1f;
                    break;
                case GameParameters.Preset.Hard:
                    IncludeCraftFiles = false;
                    RepLossNautDeathFixed = 50f;
                    RepLossNautDeathPercent = 0.2f;
                    StartingConfidence = 350f;
                    StartingUnlockCredit = 15000f;
                    BuildRate = 1f;
                    ResearchRate = 1f;
                    UnlockCredRate = 1f;
                    ProfTrainRate = 1f;
                    MissionTrainRate = 1f;
                    break;
            }
        }

        public override bool Interactible(MemberInfo member, GameParameters parameters)
        {
            if (member.Name == "IsMissionTrainingEnabled")
            {
                IsMissionTrainingEnabled &= IsTrainingEnabled;
                return IsTrainingEnabled;
            }

            return base.Interactible(member, parameters);
        }
    }
}
