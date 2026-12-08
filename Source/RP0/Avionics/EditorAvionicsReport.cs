using System.Collections.Generic;

namespace RP0
{
    /// <summary>Whether the avionics of the vessel in the editor can control it.</summary>
    public class EditorAvionicsReport
    {
        /// <summary>The editor has a vessel with parts. The other members are only set then.</summary>
        public bool HasParts { get; private set; }

        /// <summary>The mass the avionics can control, in tonnes.</summary>
        public float SupportedMass { get; private set; }

        public float VesselMass { get; private set; }

        public bool Sufficient { get; private set; } = true;

        public void Update()
        {
            HasParts = false;
            Sufficient = true;
            if (EditorLogic.fetch?.ship?.Parts is List<Part> parts && parts.Count > 0)
            {
                ControlLockerUtils.LockLevel level = ControlLockerUtils.ShouldLock(parts, false, out float maxMass, out float vesselMass, out _);
                SupportedMass = maxMass;
                VesselMass = vesselMass;
                Sufficient = level == ControlLockerUtils.LockLevel.Unlocked;
                HasParts = true;
            }
        }
    }
}
