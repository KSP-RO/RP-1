using KodeKit;
using KodeUI;

namespace RP0.Views
{
    /// <summary>The RP-1 window's Settings tab: contract payloads and the newspaper, saved with the game.</summary>
    public class GameSettingsPanel : RP1Panel
    {
        private static RP0Settings Settings => HighLogic.CurrentGame?.Parameters.CustomParams<RP0Settings>();

        public override void Build(KodeWindow w, Layout page)
        {
            KodeWindow.Header(page, "Contract payloads", true);
            KodeWindow.Paragraph(page, "The payload the repeatable satellite contracts ask for. A change withdraws the offered contracts of that kind, so they come back with the new payload.");
            Payload(w, page, "CommSat payload", () => ContractPayloads.CommsPayload, ContractPayloads.SetCommsPayload);
            Payload(w, page, "WeatherSat payload", () => ContractPayloads.WeatherPayload, ContractPayloads.SetWeatherPayload);

            KodeWindow.Header(page, "Newspaper", true);
            Layout title = KodeWindow.Row(page);
            KodeWindow.Label(title, "Title (18 characters max)");
            EditFields.Field(w, title, () => Settings?.NewspaperTitle ?? "", SetTitle, 200, kind: FieldKind.Text);
            w.SwitchRow(page, "Use the last screenshot instead of an automatic one", () => Settings?.UseLastScreenshot ?? false, SetUseLastScreenshot);
        }

        private static void Payload(KodeWindow w, UIObject parent, string label, System.Func<int> get, System.Action<float> set)
        {
            Layout row = KodeWindow.Row(parent);
            KodeWindow.Label(row, label);
            w.Slider(row, () => get(), set, ContractPayloads.MinPayload, ContractPayloads.MaxPayload, label);
            int shown = int.MinValue;
            string text = "";
            UIText value = w.BoundLabel(row, "10,000 kg", () =>
            {
                int v = get();
                if (v != shown)
                {
                    shown = v;
                    text = $"{v:N0} kg";
                }
                return text;
            });
            value.tmpText.alignment = TMPro.TextAlignmentOptions.Right;
        }

        private static void SetTitle(string s)
        {
            if (Settings != null)
                Settings.NewspaperTitle = s;
        }

        private static void SetUseLastScreenshot(bool v)
        {
            if (Settings != null)
                Settings.UseLastScreenshot = v;
        }
    }
}
