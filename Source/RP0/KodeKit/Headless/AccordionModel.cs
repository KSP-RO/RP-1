#if !CSHARP_7_3
#nullable disable
#endif
using System;
using System.Collections.Generic;

namespace KodeKit.Headless
{
    /// <summary>
    /// Folding sections of which at most one is open, without Unity: an accordion. Each section is a <see cref="FoldModel"/> with its
    /// own header and panel; this model keeps them to one open. KodeKit's <c>Accordion</c> draws it.
    /// <list type="bullet">
    /// <item>The value is the open section's index, -1 while none is (<see cref="Value"/>).</item>
    /// <item>A section that opens, by a click on its header, an agent's flip, <see cref="Open"/> or its own model, closes the open one
    /// with the same source, so a player sees one section turn into another.</item>
    /// <item>Closing the open section leaves none open: a click on the open header folds it, as a lone section's does.</item>
    /// <item>A section added open while another is open is closed (the first open one wins), with the source
    /// <see cref="ChangeSource.Program"/>. A section remembered open from an earlier window therefore loses to one opened before it.</item>
    /// <item><see cref="ValueChanged"/> is raised once per change of the open section, after the sections are tidy (the old one closed,
    /// the new one open), with the source of the section's change and the reason: <see cref="ChangeReason.Programmatic"/> for a program's
    /// change, else <see cref="ChangeReason.ItemPress"/>. A change to the section already open raises nothing.</item>
    /// <item>Its parts (<see cref="IPartProps"/>): the accordion, a group labelled by <see cref="Label"/>. Its sections describe their own
    /// headers and panels.</item>
    /// </list>
    /// </summary>
    public sealed class AccordionModel : IPartProps
    {
        readonly List<FoldModel> sections = new List<FoldModel>();
        int open = -1;
        bool tidying;

        /// <summary>What the accordion is called, for <see cref="IDescribeParts"/>. A new text moves <see cref="PartsVersion"/>.</summary>
        public string Label
        {
            get => label;
            set
            {
                if (string.Equals(label, value, StringComparison.Ordinal)) return;
                label = value;
                clock.Bump();
            }
        }

        string label;

        /// <summary>How many sections there are.</summary>
        public int Count => sections.Count;

        /// <summary>The section at <paramref name="index"/>.</summary>
        public FoldModel this[int index] => sections[index];

        /// <summary>The open section's index; -1 while none is open.</summary>
        public int Value => open;

        /// <summary>The open section as last reported by <see cref="ValueChanged"/> (the same as <see cref="Value"/>: the model has no sync).</summary>
        public int Shown => open;

        /// <summary>An accordion is never turned off as a whole: its sections are always there to open.</summary>
        public bool Enabled => true;

        /// <summary>The source of the last change of the open section.</summary>
        public ChangeSource LastSource { get; private set; } = ChangeSource.Program;

        /// <summary>The reason of the last change of the open section.</summary>
        public ChangeReason LastReason { get; private set; } = ChangeReason.Programmatic;

        /// <summary>The open section changed: the old and new index (-1: none), the source and reason.</summary>
        public event Action<ValueChange<int>> ValueChanged;

        /// <summary>
        /// Adds a section and returns its index. When it is open and another is, it is closed (the first open one wins).
        /// </summary>
        public int Add(FoldModel section)
        {
            if (section == null) throw new ArgumentNullException(nameof(section));
            if (sections.Contains(section)) throw new ArgumentException("the section is in the accordion already", nameof(section));
            int index = sections.Count;
            sections.Add(section);
            section.Changed += (isOpen, source) => Changed(index, isOpen, source);
            if (section.IsOpen)
            {
                if (open < 0)
                {
                    open = index;
                    clock.Bump();
                }
                else
                {
                    section.Close(ChangeSource.Program);
                }
            }
            return index;
        }

        /// <summary>Opens section <paramref name="index"/> and closes the open one; false when it is open already or there is no such section.</summary>
        public bool Open(int index, ChangeSource source) => index >= 0 && index < sections.Count && sections[index].Open(source);

        /// <summary>Closes the open section; false when none is open.</summary>
        public bool Close(ChangeSource source) => open >= 0 && sections[open].Close(source);

        void Changed(int index, bool isOpen, ChangeSource source)
        {
            if (tidying) return;
            int old = open;
            if (isOpen)
            {
                open = index;
                if (old >= 0 && old != index)
                {
                    // the old section closes as part of this change: its own event must not report a second one
                    tidying = true;
                    try
                    {
                        sections[old].Close(source);
                    }
                    finally
                    {
                        tidying = false;
                    }
                }
            }
            else if (index == open)
            {
                open = -1;
            }
            if (open == old) return;
            LastSource = source;
            LastReason = source == ChangeSource.Program ? ChangeReason.Programmatic : ChangeReason.ItemPress;
            clock.Bump();
            ValueChanged?.Invoke(new ValueChange<int>(old, open, source, LastReason));
        }

        /// <summary>The accordion's group (<see cref="PartProps.Describe"/>).</summary>
        public void Describe(List<PartDescription> into) => PartProps.Describe(this, into);

        // ---- part props: the accordion (slot 0) ----

        static readonly PartSlot[] Slots = { new PartSlot("accordion", PartRole.Group) };
        readonly PartsClock clock = new PartsClock();

        /// <summary>Moves when the open section or the label changes.</summary>
        public int PartsVersion => clock.Version;

        /// <summary>Raised when <see cref="PartsVersion"/> moves.</summary>
        public event Action PartsChanged
        {
            add => clock.Changed += value;
            remove => clock.Changed -= value;
        }

        /// <summary>One: the accordion.</summary>
        public int SlotCount => Slots.Length;

        /// <summary>Slot 0 is the accordion.</summary>
        public PartSlot Slot(int slot) => Slots[slot];

        /// <summary>The accordion is always there.</summary>
        public int ItemCount(int slot) => 1;

        /// <summary>The group has no flags.</summary>
        public PartFlags Flags(int slot, int item) => PartFlags.None;

        /// <summary>The accordion's label.</summary>
        public string LabelOf(int slot, int item) => Label;

        /// <summary>The group takes no click (its sections' headers do): false.</summary>
        public bool Press(int slot, int item, ChangeSource source) => false;

        /// <summary>No hover behaviour: false.</summary>
        public bool Hover(int slot, int item, bool inside, ChangeSource source) => false;

        /// <summary>No key: false.</summary>
        public bool Key(int slot, int item, PartKey key, ChangeSource source) => false;
    }
}
