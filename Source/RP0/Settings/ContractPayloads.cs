using System;
using UnityEngine;

namespace RP0
{
    /// <summary>
    /// The payload the player asks for in the repeatable CommSat and WeatherSat contracts. Saved in RP0Settings.
    /// </summary>
    public static class ContractPayloads
    {
        public const int MinPayload = 400;
        public const int MaxPayload = 10000;
        public const int Step = 100;

        /// <summary>
        /// Set by CC_RP0. Withdraws the offered contract of a contract type, so it is offered again with the new payload.
        /// </summary>
        public static Func<string, bool> WithdrawContractAction;

        private static readonly string[] _comSatContracts = new[] { "GEORepeatComSats", "TundraRepeatComSats", "MolniyaRepeatComSats" };
        private static readonly string[] _weatherSatContracts = new[] { "GEOWeather" };

        private static RP0Settings Settings => HighLogic.CurrentGame?.Parameters.CustomParams<RP0Settings>();

        public static int CommsPayload => Settings?.CommsPayload ?? MinPayload;
        public static int WeatherPayload => Settings?.WeatherPayload ?? MinPayload;

        /// <summary>
        /// Sets the CommSat payload, rounded to Step. A changed payload withdraws the offered CommSat contracts.
        /// </summary>
        public static void SetCommsPayload(float payload)
        {
            int rounded = Round(payload);
            if (rounded == Settings.CommsPayload)
                return;

            Settings.CommsPayload = rounded;
            Withdraw(_comSatContracts);
        }

        /// <summary>
        /// Sets the WeatherSat payload, rounded to Step. A changed payload withdraws the offered WeatherSat contracts.
        /// </summary>
        public static void SetWeatherPayload(float payload)
        {
            int rounded = Round(payload);
            if (rounded == Settings.WeatherPayload)
                return;

            Settings.WeatherPayload = rounded;
            Withdraw(_weatherSatContracts);
        }

        internal static int Round(float payload) => Mathf.RoundToInt(payload / Step) * Step;

        private static void Withdraw(string[] contractNames)
        {
            foreach (string contractName in contractNames)
                WithdrawContractAction?.Invoke(contractName);
        }
    }
}
