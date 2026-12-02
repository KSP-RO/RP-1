using UnityEngine;

namespace RP0
{
    public class ContractGUI : UIBase
    {
        private RP0Settings _settings;

        protected override void OnStart()
        {
            _settings = HighLogic.CurrentGame.Parameters.CustomParams<RP0Settings>();
        }

        public void RenderContractsTab()
        {
            GUILayout.BeginVertical();
            try
            {
                GUILayout.Label($"Use this tab to set the required payload amount for contracts.", BoldLabel);
                GUILayout.Space(10f);

                GUILayout.Label($"CommSat Payload: {ContractPayloads.CommsPayload}", HighLogic.Skin.label, GUILayout.Width(250));
                float commsAmnt = GUILayout.HorizontalSlider(ContractPayloads.CommsPayload, ContractPayloads.MinPayload, ContractPayloads.MaxPayload, HighLogic.Skin.horizontalSlider, HighLogic.Skin.horizontalSliderThumb);
                ContractPayloads.SetCommsPayload(commsAmnt);
                GUILayout.Space(5f);
                GUILayout.Label($"WeatherSat Payload: {ContractPayloads.WeatherPayload}", HighLogic.Skin.label, GUILayout.Width(250));
                float weatherAmnt = GUILayout.HorizontalSlider(ContractPayloads.WeatherPayload, ContractPayloads.MinPayload, ContractPayloads.MaxPayload, HighLogic.Skin.horizontalSlider, HighLogic.Skin.horizontalSliderThumb);
                ContractPayloads.SetWeatherPayload(weatherAmnt);
            }
            finally
            {
                GUILayout.EndVertical();
            }

            GUILayout.BeginVertical();
            try
            {
                GUILayout.Space(10f);
                GUILayout.Space(10f);
                GUILayout.Label($"Use this area to change the name of the Newspaper Title.", BoldLabel);
                GUILayout.Space(10f);

                GUILayout.Label($"Newspaper Title: (18 characters max)", HighLogic.Skin.label, GUILayout.Width(250));
                _settings.NewspaperTitle = GUILayout.TextField(_settings.NewspaperTitle, HighLogic.Skin.textField);
            }
            finally
            {
                GUILayout.EndVertical();
            }

            GUILayout.BeginVertical();
            try
            {
                GUILayout.Space(10f);
                GUILayout.Space(10f);
                GUILayout.Label($"Use this area to set how the automatic newspaper images are created. Not selected will take an automatic screenshot.", BoldLabel);
                GUILayout.Space(10f);
                _settings.UseLastScreenshot = GUILayout.Toggle(_settings.UseLastScreenshot, "Use last screenshot instead of auto screenshot for Newspaper");
            }
            finally
            {
                GUILayout.EndVertical();
            }
        }
    }
}
