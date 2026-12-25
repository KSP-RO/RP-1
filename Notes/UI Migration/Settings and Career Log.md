# Settings and Career Log tabs

Feature checklist for porting the Settings and Career Log tabs of the RP-1 window. Taken from the IMGUI code in
`Source/RP0/UI/ContractGUI.cs` and `Source/RP0/UI/CareerLogGUI.cs`, with the logic in
`Source/RP0/Settings/ContractPayloads.cs` and `Source/RP0/CareerLog/CareerLog.cs`.

Both tabs: career games only. Scenes: Space Center, Editor, Flight.

In the new UI both are in the Settings window (`SettingsView`), in the Space Center only. The payloads and the newspaper
are part of the settings draft (`KCTSettingsDraft`), so they change on Save, not while they are edited. The Career Log is a
tab of that window.

## Settings

- [x] "Use this tab to set the required payload amount for contracts."
- [x] "CommSat Payload: N" with a slider from 400 to 10,000 in steps of 100 (`ContractPayloads.SetCommsPayload`).
- [x] "WeatherSat Payload: N", same (`ContractPayloads.SetWeatherPayload`).
- [x] A changed payload withdraws the offered contracts of that kind, so they come back with the new payload
      (CommSat: GEO, Tundra and Molniya repeat contracts; WeatherSat: GEOWeather).
- [x] "Newspaper Title: (18 characters max)" text field, saved in the game settings.
- [x] Toggle "Use last screenshot instead of auto screenshot for Newspaper", saved in the game settings.

## Career Log

- [x] "Export to CSV" and "Export to JSON": write to the KSP folder (`CareerLog.CsvExportPath`, `JsonExportPath`) and
      show the full path, or the error.
- [x] "Server URL:" and "Token:" fields, filled from the game settings (`CareerLog.GetWebExportSettings`).
- [x] "Export to web": saves the URL and token in the game settings (`CareerLog.SaveWebExportSettings`), posts the log,
      and shows "Career progress exported to web." or the error when the request ends.

## Not in the IMGUI version, to consider in the port

- Localization: every text is hardcoded English.
- The 18 character limit of the newspaper title isn't enforced.
- The token field shows the token in plain text.
