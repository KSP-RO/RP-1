using System;
using System.IO;
using UnityEngine;

namespace RP0
{
    public class CareerLogGUI : UIBase
    {
        private string _exportStatus;
        private string _exportStatusWeb;
        private string _serverUrl;
        private string _token;

        protected override void OnStart()
        {
            base.OnStart();
            CareerLog.GetWebExportSettings(out _serverUrl, out _token);
        }

        public void RenderTab()
        {
            GUILayout.BeginVertical();
            if (GUILayout.Button("Export to CSV", HighLogic.Skin.button, GUILayout.ExpandWidth(false), GUILayout.Height(30), GUILayout.Width(125)))
            {
                try
                {
                    string path = CareerLog.CsvExportPath;
                    CareerLog.Instance.ExportToFile(path);
                    _exportStatus = $"Career progress exported to {Path.GetFullPath(path)}";
                }
                catch (Exception ex)
                {
                    _exportStatus = $"Export failed: {ex.Message}";
                }
            }
            if (GUILayout.Button("Export to JSON", HighLogic.Skin.button, GUILayout.ExpandWidth(false), GUILayout.Height(30), GUILayout.Width(150)))
            {
                try
                {
                    string path = CareerLog.JsonExportPath;
                    CareerLog.Instance.ExportToJsonFile(path);
                    _exportStatus = $"Career log exported to {Path.GetFullPath(path)}";
                }
                catch (Exception ex)
                {
                    _exportStatus = $"Export failed: {ex.Message}";
                }
            }
            GUILayout.Label(_exportStatus);

            GUILayout.Label("Server URL:");
            _serverUrl = GUILayout.TextField(_serverUrl, HighLogic.Skin.textField);

            GUILayout.Label("Token:");
            _token = GUILayout.TextField(_token, HighLogic.Skin.textField);

            if (GUILayout.Button("Export to web", HighLogic.Skin.button, GUILayout.ExpandWidth(false), GUILayout.Height(30),
                GUILayout.Width(125)))
            {
                try
                {
                    CareerLog.SaveWebExportSettings(_serverUrl, _token);

                    _exportStatusWeb = null;
                    CareerLog.Instance.ExportToWeb(_serverUrl, _token, () =>
                    {
                        _exportStatusWeb = "Career progress exported to web.";
                    }, (errorMsg) =>
                    {
                        _exportStatusWeb = $"Career progress export failed. {errorMsg}";
                    });
                }
                catch (Exception ex)
                {
                    RP0Debug.LogError($"{ex}");
                    _exportStatusWeb = $"Export failed: {ex.Message}";
                }
            }
            GUILayout.Label(_exportStatusWeb);

            GUILayout.EndVertical();
        }
    }
}
