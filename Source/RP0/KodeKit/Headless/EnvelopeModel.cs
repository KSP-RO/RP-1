#if !CSHARP_7_3
#nullable disable
#endif
using System;
using System.Collections.Generic;
using System.Text;

namespace KodeKit.Headless
{
    /// <summary>
    /// An item's size against an envelope's, without Unity: a vessel's height, width and mass in a launch complex's limits, for
    /// KodeKit's <c>Envelope</c> diagram. It reads the values through delegates and never writes.
    /// <list type="bullet">
    /// <item><see cref="Sync"/> reads the six values; it returns true, and moves <see cref="Version"/>, only when one changed by more
    /// than <see cref="Tolerance"/> (relative), so the diagram redraws only then.</item>
    /// <item>A limit that is not finite or not above 0 is no limit (<see cref="HasHeightLimit"/>, <see cref="HasWidthLimit"/>,
    /// <see cref="HasMassLimit"/>): nothing is over it, and the diagram draws the item against its own size instead.</item>
    /// <item>There is an item while its height and width are finite and above 0 (<see cref="HasItem"/>); its mass may be missing
    /// (not finite), and is then never over the limit.</item>
    /// <item>An item is over a limit when its value is above the limit by more than <see cref="Tolerance"/> (relative): a vessel built
    /// to the limit fits. <see cref="Fits"/> is true when there is an item and it is over no limit.</item>
    /// <item>The item's box is drawn as a fraction of the envelope's frame on each axis (<see cref="BoxHeight"/>,
    /// <see cref="BoxWidth"/>): the value over the limit, at least <see cref="MinBox"/> so a thin item stays visible, at most
    /// <see cref="MaxBox"/> so an item over the limit shows past the frame without leaving the diagram. With no limit on an axis the
    /// box fills the frame on it.</item>
    /// <item>Its part: one figure, labelled by <see cref="Label"/>, Invalid while the item is over a limit.</item>
    /// </list>
    /// </summary>
    public sealed class EnvelopeModel : IDescribeParts
    {
        readonly Func<double> maxHeight, maxWidth, maxMass, height, width, mass;

        /// <param name="maxHeight">The envelope's height limit.</param>
        /// <param name="maxWidth">The envelope's width limit.</param>
        /// <param name="maxMass">The envelope's mass limit (null: none).</param>
        /// <param name="height">The item's height (null or not finite: no item).</param>
        /// <param name="width">The item's width (null or not finite: no item).</param>
        /// <param name="mass">The item's mass (null or not finite: unknown).</param>
        public EnvelopeModel(Func<double> maxHeight, Func<double> maxWidth, Func<double> maxMass = null,
            Func<double> height = null, Func<double> width = null, Func<double> mass = null)
        {
            this.maxHeight = maxHeight ?? throw new ArgumentNullException(nameof(maxHeight));
            this.maxWidth = maxWidth ?? throw new ArgumentNullException(nameof(maxWidth));
            this.maxMass = maxMass;
            this.height = height;
            this.width = width;
            this.mass = mass;
            Read();
        }

        /// <summary>What the envelope is called (the item's name, or the envelope's when there is no item), as shown.</summary>
        public string Label { get; set; }

        /// <summary>How far a value may be over its limit and still fit, and how far one must move to count as a change: a fraction.</summary>
        public double Tolerance { get; set; } = 1e-4;

        /// <summary>The smallest box drawn, as a fraction of the frame.</summary>
        public const double MinBox = 0.04;

        /// <summary>The largest box drawn, as a fraction of the frame: an item over the limit shows past the frame by this much at most.</summary>
        public const double MaxBox = 1.12;

        public double MaxHeight { get; private set; }
        public double MaxWidth { get; private set; }
        public double MaxMass { get; private set; }
        public double Height { get; private set; }
        public double Width { get; private set; }
        public double Mass { get; private set; }

        /// <summary>Moves each time <see cref="Sync"/> sees a change.</summary>
        public int Version { get; private set; }

        public bool HasHeightLimit => IsLimit(MaxHeight);
        public bool HasWidthLimit => IsLimit(MaxWidth);
        public bool HasMassLimit => IsLimit(MaxMass);

        /// <summary>Whether there is an item: its height and width are finite and above 0.</summary>
        public bool HasItem => IsLimit(Height) && IsLimit(Width);

        /// <summary>Whether the item's mass is known.</summary>
        public bool HasMass => HasItem && IsLimit(Mass);

        public bool TooTall => HasItem && HasHeightLimit && Over(Height, MaxHeight);
        public bool TooWide => HasItem && HasWidthLimit && Over(Width, MaxWidth);
        public bool TooHeavy => HasMass && HasMassLimit && Over(Mass, MaxMass);

        /// <summary>There is an item and it is over no limit.</summary>
        public bool Fits => HasItem && !TooTall && !TooWide && !TooHeavy;

        /// <summary>The item's box height as a fraction of the frame's (0 without an item).</summary>
        public double BoxHeight => Box(Height, MaxHeight);

        /// <summary>The item's box width as a fraction of the frame's (0 without an item).</summary>
        public double BoxWidth => Box(Width, MaxWidth);

        /// <summary>Reads the values; true (and <see cref="Version"/> moves) when one changed.</summary>
        public bool Sync()
        {
            double h0 = MaxHeight, w0 = MaxWidth, m0 = MaxMass, h = Height, w = Width, m = Mass;
            Read();
            if (Same(h0, MaxHeight) && Same(w0, MaxWidth) && Same(m0, MaxMass) && Same(h, Height) && Same(w, Width) && Same(m, Mass))
                return false;
            Version++;
            return true;
        }

        void Read()
        {
            MaxHeight = maxHeight();
            MaxWidth = maxWidth();
            MaxMass = maxMass != null ? maxMass() : double.NaN;
            Height = height != null ? height() : double.NaN;
            Width = width != null ? width() : double.NaN;
            Mass = mass != null ? mass() : double.NaN;
        }

        double Box(double value, double limit)
        {
            if (!HasItem) return 0;
            if (!IsLimit(limit)) return 1;
            double f = value / limit;
            return f < MinBox ? MinBox : f > MaxBox ? MaxBox : f;
        }

        bool Over(double value, double limit) => value > limit * (1 + Tolerance);

        bool Same(double a, double b)
        {
            if (double.IsNaN(a) || double.IsNaN(b)) return double.IsNaN(a) && double.IsNaN(b);
            if (double.IsInfinity(a) || double.IsInfinity(b)) return a.Equals(b);
            return Math.Abs(a - b) <= Tolerance * Math.Max(Math.Abs(a), Math.Abs(b));
        }

        static bool IsLimit(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && v > 0 && v < float.MaxValue;

        /// <summary>
        /// A sentence of the item against the envelope, for the tooltip and the agent bridge ("28.4 t, 21.1 m × 1.8 m in 30 t,
        /// 30 m × 4 m: fits"). <paramref name="number"/> formats a value and its unit (null: 1 decimal). Allocates: never per frame.
        /// </summary>
        public string Sentence(EnvelopeWords words = null, Func<double, string, string> number = null)
        {
            if (words == null) words = DefaultWords;
            if (number == null) number = (v, unit) => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " " + unit;
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(Label)) sb.Append(Label).Append(": ");
            if (HasItem)
            {
                Size(sb, words, number, Mass, Height, Width);
                sb.Append(' ').Append(words.In).Append(' ');
            }
            Size(sb, words, number, MaxMass, MaxHeight, MaxWidth);
            if (!HasItem) return sb.ToString();
            sb.Append(": ");
            if (Fits) return sb.Append(words.Fits).ToString();
            bool first = true;
            if (TooHeavy) { sb.Append(words.TooHeavy); first = false; }
            if (TooTall) { sb.Append(first ? "" : ", ").Append(words.TooTall); first = false; }
            if (TooWide) sb.Append(first ? "" : ", ").Append(words.TooWide);
            return sb.ToString();
        }

        static void Size(StringBuilder sb, EnvelopeWords words, Func<double, string, string> number, double m, double h, double w)
        {
            if (IsLimit(m)) sb.Append(number(m, words.Tonnes)).Append(", ");
            sb.Append(IsLimit(h) ? number(h, words.Metres) : words.Unlimited).Append(" × ").Append(IsLimit(w) ? number(w, words.Metres) : words.Unlimited);
        }

        /// <summary>The English words, the sentence's default.</summary>
        public static readonly EnvelopeWords DefaultWords = new EnvelopeWords();

        static readonly PartKey[] NoKeys = new PartKey[0];

        /// <summary>One part: the figure, labelled, Invalid while the item is over a limit. It takes no focus and handles no key.</summary>
        public void Describe(List<PartDescription> into) =>
            into.Add(new PartDescription
            {
                Name = "envelope", Role = PartRole.Figure, Label = Label, Flags = HasItem && !Fits ? PartFlags.Invalid : PartFlags.None,
                Focusable = false, Keys = NoKeys
            });
    }

    /// <summary>The words of an envelope's sentence: a host replaces them with its own language's.</summary>
    [NotAWidget("data: the words of an envelope's sentence")]
    public sealed class EnvelopeWords
    {
        public string In = "in";
        public string Fits = "fits";
        public string TooHeavy = "too heavy";
        public string TooTall = "too tall";
        public string TooWide = "too wide";
        public string Unlimited = "unlimited";
        public string Max = "max";
        public string Metres = "m";
        public string Tonnes = "t";
    }
}
