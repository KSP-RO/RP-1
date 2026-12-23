using System;
using System.IO;
using KodeKit;
using KodeUI;

namespace RP0.Views
{
    /// <summary>The Settings window's Career Log tab: exports the career log to a file or a web server.</summary>
    public class CareerLogPanel : RP1Panel
    {
        private string _fileStatus = "";
        private string _webStatus = "";
        private string _serverUrl;
        private string _token;

        public override void Build(KodeWindow w, Layout page)
        {
            if (_serverUrl == null)
                CareerLog.GetWebExportSettings(out _serverUrl, out _token);

            KodeWindow.Header(page, "Export to a file", true);
            Layout files = KodeWindow.Row(page);
            KodeWindow.NameButton(KodeWindow.Button(files, "Export to CSV", ExportCsv), "exportCsv");
            KodeWindow.NameButton(KodeWindow.Button(files, "Export to JSON", ExportJson), "exportJson");
            KodeWindow.FlexibleSpace(files);
            w.Wrap(w.BoundLabel(page, () => _fileStatus, true));

            KodeWindow.Header(page, "Export to the web", true);
            KodeWindow.PropertyGrid g = w.Properties(page);
            Layout url = g.Row();
            KodeWindow.Label(url, "Server URL");
            EditFields.Field(w, url, () => _serverUrl ?? "", s => _serverUrl = s, 360, kind: FieldKind.Text);
            Layout token = g.Row();
            KodeWindow.Label(token, "Token");
            EditFields.Field(w, token, () => _token ?? "", s => _token = s, 360, kind: FieldKind.Text);
            Layout web = KodeWindow.Row(page);
            KodeWindow.NameButton(KodeWindow.Button(web, "Export to web", ExportWeb), "exportWeb");
            KodeWindow.FlexibleSpace(web);
            w.Wrap(w.BoundLabel(page, () => _webStatus, true));
        }

        public override void OnSceneEnd()
        {
            _serverUrl = null;
            _token = null;
            _fileStatus = "";
            _webStatus = "";
        }

        private void ExportCsv()
        {
            try
            {
                string path = CareerLog.CsvExportPath;
                CareerLog.Instance.ExportToFile(path);
                _fileStatus = $"Career progress exported to {Path.GetFullPath(path)}";
            }
            catch (Exception ex)
            {
                _fileStatus = $"Export failed: {ex.Message}";
            }
        }

        private void ExportJson()
        {
            try
            {
                string path = CareerLog.JsonExportPath;
                CareerLog.Instance.ExportToJsonFile(path);
                _fileStatus = $"Career log exported to {Path.GetFullPath(path)}";
            }
            catch (Exception ex)
            {
                _fileStatus = $"Export failed: {ex.Message}";
            }
        }

        private void ExportWeb()
        {
            try
            {
                CareerLog.SaveWebExportSettings(_serverUrl, _token);
                _webStatus = "Exporting…";
                CareerLog.Instance.ExportToWeb(_serverUrl, _token,
                    () => _webStatus = "Career progress exported to web.",
                    error => _webStatus = $"Career progress export failed. {error}");
            }
            catch (Exception ex)
            {
                RP0Debug.LogError($"{ex}");
                _webStatus = $"Export failed: {ex.Message}";
            }
        }
    }
}
