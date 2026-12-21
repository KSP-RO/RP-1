using System;
using System.Collections.Generic;

namespace RP0
{
    /// <summary>
    /// What the player typed in the simulation configuration, kept for the KSP session (the parameters themselves are in
    /// <see cref="SimulationParams"/>, stored in the save), and the actions of that window: filling the hyperbolic fields
    /// from a KAC alarm, the autostage preview in the editor and starting the simulation.
    /// </summary>
    public static class SimulationForm
    {
        public static string OrbitAltitude = "", OrbitPe = "", OrbitAp = "", Inclination = "", LAN = "", MeanAnomaly = "", ArgPe = "";
        public static string HypInsertionDV = "", HypPeAlt = "", HypTimeToPe = "", HypTransferTime = "";
        public static string AutostageTarget = "", Delay = "0", Time = "";

        /// <summary>The time field is a span to warp forward, not a date or a UT.</summary>
        public static bool FromNow = true;

        // ---- fields ----

        public static bool IsNumberOrBlank(string s) => string.IsNullOrWhiteSpace(s) || double.TryParse(s, out _);

        public static bool IsWholeNumberOrBlank(string s) => string.IsNullOrWhiteSpace(s) || int.TryParse(s, out _);

        /// <summary>Accepts "180d", "1y 2d 3h" or plain seconds.</summary>
        public static bool IsDurationOrBlank(string s) => ParseDuration(s).State != SimInputState.Invalid;

        /// <summary>The time field as <see cref="Start"/> reads it: blank, a span with From Now, else a date or a UT.</summary>
        public static bool IsTimeValid => ParseTime().State != SimInputState.Invalid && !(FromNow && TimeLooksLikeDate);

        private static bool TimeLooksLikeDate => Time.Contains("-") || Time.Contains(":");

        // Only parses the text fields. Defaults for blank fields and the checks are up to SimulationSetup.Start.
        private static SimulationInput Parse()
        {
            return new SimulationInput
            {
                OrbitAltitude = ParseNumber(OrbitAltitude),
                OrbitPe = ParseNumber(OrbitPe),
                OrbitAp = ParseNumber(OrbitAp),
                HypInsertionDV = ParseNumber(HypInsertionDV),
                HypPeAlt = ParseNumber(HypPeAlt),
                HypTransferTime = ParseDuration(HypTransferTime),
                HypTimeToPe = ParseDuration(HypTimeToPe),
                Inclination = ParseNumber(Inclination),
                LAN = ParseNumber(LAN),
                ArgPe = ParseNumber(ArgPe),
                MeanAnomaly = ParseNumber(MeanAnomaly),
                AutostageTarget = ParseInt(AutostageTarget),
                DelaySeconds = ParseInt(Delay),
                Time = ParseTime(),
                TimeLooksLikeDate = TimeLooksLikeDate,
                FromNow = FromNow,
            };
        }

        private static SimInputNumber ParseNumber(string s)
        {
            if (string.IsNullOrWhiteSpace(s))
                return SimInputNumber.Blank;
            return double.TryParse(s, out double value) ? SimInputNumber.FromValue(value) : SimInputNumber.Invalid;
        }

        private static SimInputNumber ParseDuration(string s)
        {
            if (string.IsNullOrWhiteSpace(s))
                return SimInputNumber.Blank;
            if (ROUtils.DTUtils.TryParseTimeString(s, isTimespan: true, out double value) || double.TryParse(s, out value))
                return SimInputNumber.FromValue(value);
            return SimInputNumber.Invalid;
        }

        private static int? ParseInt(string s) => int.TryParse(s, out int value) ? value : (int?)null;

        // With "From Now" the time field is a time span, otherwise a date or a UT.
        private static SimInputNumber ParseTime()
        {
            if (string.IsNullOrWhiteSpace(Time))
                return SimInputNumber.Blank;
            // Invalid when the string has HH:mm but no YYYY-MM-DD, or fails TryParseTimeString
            if ((Time.Contains(":") && !System.Text.RegularExpressions.Regex.IsMatch(Time, @"^\d{4}-\d{2}-\d{2}")) ||
                !ROUtils.DTUtils.TryParseTimeString(Time, isTimespan: !FromNow, out double ut))
                return SimInputNumber.Invalid;
            return SimInputNumber.FromValue(ut);
        }

        // ---- bodies ----

        private static List<CelestialBody> _bodies;
        private static List<int> _depths;

        /// <summary>
        /// The bodies a simulation can start at: the star, its planets and their moons, each level sorted by orbit size, a
        /// body's moons right after it. Moons of moons aren't listed.
        /// </summary>
        public static IReadOnlyList<CelestialBody> Bodies
        {
            get
            {
                if (_bodies == null)
                    BuildBodies();
                return _bodies;
            }
        }

        /// <summary>0 for the star, 1 for a planet, 2 for a moon.</summary>
        public static int DepthOf(int bodyIndex)
        {
            if (_bodies == null)
                BuildBodies();
            return _depths[bodyIndex];
        }

        private static void BuildBodies()
        {
            _bodies = new List<CelestialBody>();
            _depths = new List<int>();
            SimBodyTree tree = SimBodyTree.Build();
            if (tree.Root == null)
                return;
            _bodies.Add(tree.Root);
            _depths.Add(0);
            if (!tree.TryGetChildren(tree.Root, out var planets))
                return;
            foreach (CelestialBody planet in planets)
            {
                _bodies.Add(planet);
                _depths.Add(1);
                if (!tree.TryGetChildren(planet, out var moons))
                    continue;
                foreach (CelestialBody moon in moons)
                {
                    _bodies.Add(moon);
                    _depths.Add(2);
                }
            }
        }

        // ---- orbit ----

        public static void SetOrbitMode(SimulationParams simParams, SimOrbitMode mode)
        {
            if (simParams.SimOrbitMode == mode)
                return;
            simParams.SimOrbitMode = mode;
            _kacLookup.Invalidate();
        }

        // ---- KAC transfer window ----

        private static readonly SimTransferWindowLookup _kacLookup = new SimTransferWindowLookup();

        /// <summary>
        /// Looks for the KAC transfer-window alarm of the hyperbolic target and origin, again only when they changed, an alarm
        /// changed or the orbit mode changed. Cheap to call every frame.
        /// </summary>
        /// <returns>Whether a matching alarm was found</returns>
        public static bool RefreshKacWindow(SimulationParams simParams)
        {
            if (_kacLookup.Refresh(simParams.SimulationBody, simParams.SimOriginBody))
            {
                double t = _kacLookup.TimeToDeparture;
                KacDepartsIn = double.IsNaN(t) ? "?" : RP0DTUtils.PrintDateDeltaCompact(t, true, false);
            }
            return _kacLookup.HasWindow;
        }

        /// <summary>The alarm found by <see cref="RefreshKacWindow"/>. Only valid while it returns true.</summary>
        public static ModIntegrations.KacTransferWindow KacWindow => _kacLookup.Window;

        /// <summary>Time from the last scan to the alarm's departure, as text. "?" when unknown.</summary>
        public static string KacDepartsIn { get; private set; } = "?";

        /// <summary>
        /// Looks for the alarm again, then fills the origin, departure, transfer time, insertion ΔV and periapsis from it. A
        /// value the alarm lacks leaves its field as it was. Inclination and LAN are cleared, so they come from the transfer.
        /// </summary>
        /// <returns>False when the alarm lacks the departure or the transfer time, which the player must then enter</returns>
        public static bool LoadKacWindow(SimulationParams simParams)
        {
            _kacLookup.Invalidate();
            if (!RefreshKacWindow(simParams))
                return true;

            _kacLookup.ApplyOrigin(simParams);
            var w = _kacLookup.Window;
            if (!double.IsNaN(w.DepartureUT))
            {
                Time = w.DepartureUT.ToString("F0");
                FromNow = false;
            }
            if (!double.IsNaN(w.TransferSeconds))
                HypTransferTime = w.TransferSeconds.ToString("F0");
            if (w.IsParentMatch)
            {
                // A parent (planet) alarm matched a moon target: its insertion ΔV and periapsis are the planet's, not
                // the moon's. The moon sim derives v∞ from the transfer and defaults its periapsis instead.
                HypInsertionDV = "";
                HypPeAlt = "";
            }
            else
            {
                if (!double.IsNaN(w.InsertionDV))
                    HypInsertionDV = w.InsertionDV.ToString("F0");
                if (!double.IsNaN(w.PeriapsisAltKm))
                    HypPeAlt = w.PeriapsisAltKm.ToString("F0");
            }
            // TWP reports no insertion LAN, and the derived inclination already matches its insertion inclination, so
            // filling one but not the other would be inconsistent
            Inclination = "";
            LAN = "";

            RP0Debug.Log($"Loaded KAC window '{w.AlarmName}': origin={w.OriginBodyName} departUT={w.DepartureUT} tof={w.TransferSeconds} insDV={w.InsertionDV} peAlt={w.PeriapsisAltKm}km");
            return _kacLookup.HasTransferTimes;
        }

        // ---- autostage preview ----

        // Parts with inverseStage above the autostage target are shed (and the shed vessels destroyed) when the sim
        // begins: they are highlighted red, the parts that remain blue.
        private static int _previewTarget = int.MinValue;
        private static readonly HashSet<Part> _highlightedParts = new HashSet<Part>();
        // fairings faded out during the preview so the highlighted payload inside is visible
        private static readonly HashSet<Part> _fadedParts = new HashSet<Part>();

        /// <summary>
        /// Highlights the editor vessel for the autostage field: red for the parts autostage sheds, blue for the rest. Does
        /// nothing while the field is unchanged; clears the highlights when it is blank, invalid or negative.
        /// </summary>
        public static void UpdateAutostagePreview()
        {
            int target = ParseInt(AutostageTarget) ?? -1;
            if (!SimulationSetup.IsAutostageOn(target))
                target = -1;

            if (target == _previewTarget)
                return;
            _previewTarget = target;

            RemoveHighlights();
            if (!SimulationSetup.IsAutostageOn(target) || EditorLogic.fetch == null || EditorLogic.fetch.ship == null)
                return;

            foreach (Part p in EditorLogic.fetch.ship.parts)
            {
                p.highlightType = Part.HighlightType.AlwaysOn;
                p.SetHighlightColor(SimulationSetup.IsShedByAutostage(p, target) ? XKCDColors.Red : XKCDColors.Blue);
                p.SetHighlight(true, false);
                if (p.highlighter != null)
                    p.highlighter.SeeThroughOn();
                _highlightedParts.Add(p);

                if (IsOccludingPart(p))
                {
                    p.SetOpacity(0.15f);
                    _fadedParts.Add(p);
                }
            }
        }

        /// <summary>Removes the autostage highlights from the editor vessel.</summary>
        public static void ClearAutostagePreview()
        {
            RemoveHighlights();
            _previewTarget = int.MinValue;
        }

        private static void RemoveHighlights()
        {
            foreach (Part p in _highlightedParts)
            {
                if (p != null)
                    p.SetHighlightDefault();
            }
            _highlightedParts.Clear();
            foreach (Part p in _fadedParts)
            {
                if (p != null)
                    p.SetOpacity(1f);
            }
            _fadedParts.Clear();
        }

        // fairings (by module name, whichever mod they come from) and stock cargo bays, service bays included
        private static bool IsOccludingPart(Part p)
        {
            foreach (PartModule m in p.Modules)
            {
                if (m is ModuleCargoBay)
                    return true;
                string n = m.moduleName;
                if (!string.IsNullOrEmpty(n) && n.IndexOf("Fairing", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        // ---- start ----

        /// <summary>
        /// Checks the fields and starts the simulation. The autostage preview is cleared first.
        /// </summary>
        /// <param name="timeToPeIgnored">The time to periapsis couldn't be read: the vessel starts at the earliest point in the SOI</param>
        public static SimulationSetup.StartResult Start(SimulationParams simParams, out bool timeToPeIgnored)
        {
            ClearAutostagePreview();
            return SimulationSetup.Start(simParams, Parse(), out timeToPeIgnored);
        }
    }
}
