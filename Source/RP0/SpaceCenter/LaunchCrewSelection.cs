using System.Collections.Generic;
using UniLinq;

namespace RP0
{
    /// <summary>
    /// A crewable part of the vessel about to launch, with its seats and the crew that can take them.
    /// </summary>
    public class CrewedPartRow
    {
        public int PartIndex;
        public Part Part;

        /// <summary>
        /// The part's entry in SpaceCenterManagement.LaunchedCrew. Can be shorter than the part's crew capacity.
        /// </summary>
        public List<CrewMemberAssignment> Seats;

        /// <summary>
        /// Unassigned crew that are trained for both the vessel and this part.
        /// </summary>
        public readonly List<ProtoCrewMember> PossibleCrew = new List<ProtoCrewMember>();

        /// <summary>
        /// The assignment of a seat, or null when the seat is empty.
        /// </summary>
        public CrewMemberAssignment SeatAt(int seatIndex)
        {
            CrewMemberAssignment seat = seatIndex < Seats.Count ? Seats[seatIndex] : null;
            return seat?.PCM != null ? seat : null;
        }

        /// <summary>
        /// Whether an empty seat of this part can be filled from PossibleCrew.
        /// </summary>
        public bool CanAdd(int seatIndex) => SeatAt(seatIndex) == null && PossibleCrew.Count > 0;

        /// <summary>
        /// Whether Fill has crew to fill this part's empty seats with.
        /// </summary>
        public bool CanFill => PossibleCrew.Count > 0;
    }

    /// <summary>
    /// Picks the crew of the vessel about to launch (SpaceCenterManagement.LaunchedVessel). The picks live in
    /// SpaceCenterManagement.LaunchedCrew, one entry per part of the vessel.
    /// </summary>
    public class LaunchCrewSelection
    {
        public enum LaunchResult { Launched, CrewInTraining }

        public const string JetpackPartName = "evaJetpack";
        public const string ChutePartName = "evaChute";

        private readonly List<Part> _parts = new List<Part>();
        private readonly List<CrewedPartRow> _rows = new List<CrewedPartRow>();
        private List<ProtoCrewMember> _availableCrew;
        private readonly List<ProtoCrewMember> _possibleCrewForParts = new List<ProtoCrewMember>();
        private readonly List<ProtoCrewMember> _possibleCrewForPart = new List<ProtoCrewMember>();
        private readonly System.Random _rand = new System.Random();

        /// <summary>
        /// Part prefabs of the vessel, in craft order, with craftID set to the part's id in the craft.
        /// </summary>
        public IReadOnlyList<Part> Parts => _parts;

        /// <summary>
        /// The crewable parts. Filled by Update.
        /// </summary>
        public IReadOnlyList<CrewedPartRow> Rows => _rows;

        /// <summary>
        /// Whether any seat is taken or any crewable part has crew that could take a seat. Set by Update.
        /// </summary>
        public bool HasAssignableCrew { get; private set; }

        /// <summary>
        /// Whether the vessel's tanks can be filled on launch.
        /// </summary>
        public bool CanFillTanks
        {
            get
            {
                VesselProject vessel = SpaceCenterManagement.Instance.LaunchedVessel;
                return vessel.IsValid && !vessel.AreTanksFull();
            }
        }

        /// <summary>
        /// The row of the part at <paramref name="partIndex"/>, or null when it has none. Rows are refreshed by Update.
        /// </summary>
        public CrewedPartRow RowOf(int partIndex)
        {
            foreach (CrewedPartRow row in _rows)
                if (row.PartIndex == partIndex)
                    return row;
            return null;
        }

        /// <summary>
        /// Whether the crew member can still take a seat of the part at <paramref name="partIndex"/>.
        /// </summary>
        public bool CanAssign(int partIndex, ProtoCrewMember crew) => RowOf(partIndex)?.PossibleCrew.Contains(crew) == true;

        public bool ChutePartAvailable { get; private set; }
        public bool JetpackPartAvailable { get; private set; }

        /// <summary>
        /// Starts a crew selection for SpaceCenterManagement.LaunchedVessel and fills every crewable part with
        /// trained crew.
        /// </summary>
        /// <returns>Whether any crew was found for any seat</returns>
        public bool AssignInitialCrew(bool random)
        {
            RefreshInventoryAvailability();
            SpaceCenterManagement.Instance.LaunchedCrew.Clear();
            List<PseudoPart> pseudoParts = SpaceCenterManagement.Instance.LaunchedVessel.GetPseudoParts();
            _parts.Clear();
            foreach (PseudoPart pp in pseudoParts)
            {
                Part p = KCTUtilities.GetAvailablePartByName(pp.Name).partPrefab;
                p.craftID = pp.Uid;
                _parts.Add(p);
                SpaceCenterManagement.Instance.LaunchedCrew.Add(new PartCrewAssignment(pp.Uid, new List<CrewMemberAssignment>()));
            }

            //get all available crew from the roster and then fill all crewable parts with 'nauts that finished proficiency and mission training
            _availableCrew = GetAvailableCrew();
            return FillAllPods(random);
        }

        /// <summary>
        /// Refreshes the rows: frees seats of crew that became inactive, and finds the crew that can take a seat.
        /// </summary>
        public void Update()
        {
            EnsureAvailableCrew();

            HasAssignableCrew = false;
            int rowCount = 0;
            for (int j = 0; j < _parts.Count; j++)
            {
                Part p = _parts[j];
                if (p.CrewCapacity == 0) continue;

                List<CrewMemberAssignment> launchedCrew = SpaceCenterManagement.Instance.LaunchedCrew[j]?.CrewList;
                if (launchedCrew == null)
                {
                    launchedCrew = new List<CrewMemberAssignment>();
                    SpaceCenterManagement.Instance.LaunchedCrew.Add(new PartCrewAssignment(p.craftID, launchedCrew));
                }

                for (int i = 0; i < p.CrewCapacity && i < launchedCrew.Count; i++)
                {
                    if (launchedCrew[i].PCM == null)
                        continue;

                    // Clear the slot if the assigned crew member started training after being assigned
                    if (launchedCrew[i].PCM.inactive)
                    {
                        launchedCrew[i].PCM = null;
                        _availableCrew = GetAvailableCrew();
                    }
                    else
                    {
                        HasAssignableCrew = true;
                    }
                }

                if (rowCount == _rows.Count)
                    _rows.Add(new CrewedPartRow());
                CrewedPartRow row = _rows[rowCount++];
                row.PartIndex = j;
                row.Part = p;
                row.Seats = launchedCrew;
            }
            _rows.RemoveRange(rowCount, _rows.Count - rowCount);

            _possibleCrewForParts.Clear();
            foreach (ProtoCrewMember pcm in _availableCrew)
                if (Crew.CrewHandler.CanCrewLaunchOnVessel(pcm, _parts))
                    _possibleCrewForParts.Add(pcm);

            foreach (CrewedPartRow row in _rows)
            {
                row.PossibleCrew.Clear();
                foreach (ProtoCrewMember pcm in _possibleCrewForParts)
                    if (Crew.CrewHandler.CheckCrewForPart(pcm, row.Part.partInfo.name, false, true))
                        row.PossibleCrew.Add(pcm);

                HasAssignableCrew |= row.PossibleCrew.Count > 0;
            }
        }

        /// <summary>
        /// Fills the empty seats of every crewable part with trained crew.
        /// </summary>
        /// <returns>Whether any crew was found for any seat</returns>
        public bool FillAllPods(bool random)
        {
            EnsureAvailableCrew();
            bool anyFound = false;
            _possibleCrewForParts.Clear();
            foreach (ProtoCrewMember pcm in _availableCrew)
                if (Crew.CrewHandler.CanCrewLaunchOnVessel(pcm, _parts))
                    _possibleCrewForParts.Add(pcm);

            for (int j = 0; j < _parts.Count; j++)
            {
                Part p = _parts[j];
                if (p.CrewCapacity > 0)
                {
                    _possibleCrewForPart.Clear();
                    foreach (ProtoCrewMember pcm in _possibleCrewForParts)
                        if (Crew.CrewHandler.CheckCrewForPart(pcm, p.partInfo.name, false, true))
                            _possibleCrewForPart.Add(pcm);

                    anyFound |= FillSeats(SpaceCenterManagement.Instance.LaunchedCrew[j].CrewList, p.CrewCapacity, _possibleCrewForPart, random);
                }
            }

            return anyFound;
        }

        /// <summary>
        /// Empties every seat of the vessel.
        /// </summary>
        public void RemoveAllCrewFromPods()
        {
            foreach (PartCrewAssignment cp in SpaceCenterManagement.Instance.LaunchedCrew)
            {
                cp.CrewList.Clear();
            }
            ClearPossibleCrew();
            _availableCrew = GetAvailableCrew();
        }

        /// <summary>
        /// Fills the empty seats of one part with crew from its PossibleCrew.
        /// </summary>
        public void FillPart(CrewedPartRow row, bool random)
        {
            FillSeats(row.Seats, row.Part.CrewCapacity, row.PossibleCrew, random);
        }

        /// <summary>
        /// Empties every seat of one part.
        /// </summary>
        public void ClearPart(CrewedPartRow row)
        {
            row.Seats.Clear();
            ClearPossibleCrew();
            _availableCrew = GetAvailableCrew();
        }

        public void RemoveFromSeat(CrewedPartRow row, int seatIndex)
        {
            CrewMemberAssignment seat = row.Seats[seatIndex];
            seat.PCM.rosterStatus = ProtoCrewMember.RosterStatus.Available;
            seat.PCM = null;
            _availableCrew = GetAvailableCrew();
        }

        /// <summary>
        /// The crew the player can pick from for an empty seat of the part.
        /// </summary>
        public List<ProtoCrewMember> GetCrewForSeat(CrewedPartRow row)
        {
            return new List<ProtoCrewMember>(row.PossibleCrew.Where(c => !row.Seats.Any(c2 => c2?.PCM == c)));
        }

        public void AssignToSeat(int partIndex, int seatIndex, ProtoCrewMember crew)
        {
            List<CrewMemberAssignment> activeCrew = SpaceCenterManagement.Instance.LaunchedCrew[partIndex].CrewList;
            // Seats before the selected one must hold empty assignments, never null
            while (activeCrew.Count <= seatIndex)
                activeCrew.Add(new CrewMemberAssignment());
            activeCrew[seatIndex] = new CrewMemberAssignment(crew);
            // Keep the picked kerbal from being offered to other parts
            _availableCrew = GetAvailableCrew();
        }

        /// <summary>
        /// Packs the chosen EVA items into the crew inventories and launches the vessel.
        /// Refuses when any assigned crew member is in training. The inventories of the crew checked before that one
        /// are packed already.
        /// </summary>
        public LaunchResult Launch(bool fillTanks, out ProtoCrewMember crewInTraining)
        {
            crewInTraining = null;
            foreach (PartCrewAssignment crewedPart in SpaceCenterManagement.Instance.LaunchedCrew)
            {
                foreach (CrewMemberAssignment assign in crewedPart.CrewList)
                {
                    ProtoCrewMember pcm = assign?.PCM;
                    if (pcm == null) continue;

                    if (pcm.inactive)
                    {
                        crewInTraining = pcm;
                        return LaunchResult.CrewInTraining;
                    }

                    ModuleInventoryPart inv = pcm.KerbalInventoryModule;
                    inv.storedParts.Clear();

                    if (assign.HasJetpack)
                        AddPartToInventory(JetpackPartName, inv);
                    if (assign.HasChute)
                        AddPartToInventory(ChutePartName, inv);

                    pcm.SaveInventory(pcm.KerbalInventoryModule);
                }
            }

            SpaceCenterManagement.Instance.LaunchedVessel.Launch(fillTanks);
            return LaunchResult.Launched;
        }

        /// <summary>
        /// Drops the vessel about to launch and its crew.
        /// </summary>
        public void Cancel()
        {
            SpaceCenterManagement.Instance.LaunchedVessel = new VesselProject();
            SpaceCenterManagement.Instance.LaunchedCrew.Clear();
            _availableCrew = null;
            ClearPossibleCrew();
        }

        private bool FillSeats(List<CrewMemberAssignment> seats, int crewCapacity, List<ProtoCrewMember> possibleCrew, bool random)
        {
            bool anyFound = false;
            for (int i = 0; i < crewCapacity; i++)
            {
                if (seats.Count > i && seats[i].PCM != null)
                    continue;

                if (possibleCrew.Count == 0)
                    continue;

                anyFound = true;
                int index = random ? _rand.Next(possibleCrew.Count) : 0;
                ProtoCrewMember crewMember = possibleCrew[index];
                if (crewMember == null)
                    continue;

                if (seats.Count <= i)
                    seats.Add(new CrewMemberAssignment(crewMember));
                else
                    seats[i] = new CrewMemberAssignment(crewMember);

                possibleCrew.RemoveAt(index);
                _availableCrew.Remove(crewMember);
                _possibleCrewForParts.Remove(crewMember);
            }

            return anyFound;
        }

        private void EnsureAvailableCrew()
        {
            if (_availableCrew == null)
                _availableCrew = GetAvailableCrew();
        }

        private void ClearPossibleCrew()
        {
            _possibleCrewForParts.Clear();
            _possibleCrewForPart.Clear();
            foreach (CrewedPartRow row in _rows)
                row.PossibleCrew.Clear();
        }

        private void RefreshInventoryAvailability()
        {
            AvailablePart ap = PartLoader.getPartInfoByName(ChutePartName);
            ChutePartAvailable = ResearchAndDevelopment.GetTechnologyState(ap.TechRequired) == RDTech.State.Available;

            ap = PartLoader.getPartInfoByName(JetpackPartName);
            JetpackPartAvailable = ResearchAndDevelopment.GetTechnologyState(ap.TechRequired) == RDTech.State.Available;
        }

        /// <summary>
        /// Get all available (not inactive) crew and tourists from the CrewRoster that aren't assigned to a seat yet
        /// </summary>
        private static List<ProtoCrewMember> GetAvailableCrew()
        {
            List<ProtoCrewMember> availableCrew = new List<ProtoCrewMember>();
            List<ProtoCrewMember> roster = HighLogic.CurrentGame.CrewRoster.Crew.ToList();

            foreach (ProtoCrewMember crewMember in roster) //Initialize available crew list
            {
                bool available = true;
                if (crewMember.rosterStatus == ProtoCrewMember.RosterStatus.Available && !crewMember.inactive)
                {
                    foreach (PartCrewAssignment cP in SpaceCenterManagement.Instance.LaunchedCrew)
                    {
                        if (cP.CrewList.Any(c => c?.PCM == crewMember))
                        {
                            available = false;
                            break;
                        }
                    }
                }
                else
                    available = false;
                if (available)
                    availableCrew.Add(crewMember);
            }

            foreach (ProtoCrewMember crewMember in HighLogic.CurrentGame.CrewRoster.Tourist) //Get tourists
            {
                bool available = true;
                if (crewMember.rosterStatus == ProtoCrewMember.RosterStatus.Available && !crewMember.inactive)
                {
                    foreach (PartCrewAssignment cP in SpaceCenterManagement.Instance.LaunchedCrew)
                    {
                        if (cP.CrewList.Any(c => c?.PCM == crewMember))
                        {
                            available = false;
                            break;
                        }
                    }
                }
                else
                    available = false;
                if (available)
                    availableCrew.Add(crewMember);
            }

            return availableCrew;
        }

        private static void AddPartToInventory(string partName, ModuleInventoryPart inv)
        {
            AvailablePart ap = PartLoader.getPartInfoByName(partName);
            var pp = new ProtoPartSnapshot(ap.partPrefab, null);
            int slotIdx = inv.FirstEmptySlot();
            if (slotIdx < 0)
            {
                RP0Debug.LogError($"Part {inv.part.name} does not have inventory space to add {partName}");
                return;
            }

            StoredPart storedPart = new StoredPart(partName, slotIdx)
            {
                snapshot = pp,
                variantName = pp.moduleVariantName,
                quantity = 1,
                stackCapacity = pp.moduleCargoStackableQuantity
            };

            inv.storedParts.Add(storedPart.slotIndex, storedPart);
        }
    }

    /// <summary>
    /// Sort order of the crew list in the crew picker: a first and a second key, never the same.
    /// </summary>
    public class CrewSortOrder
    {
        public enum Key { Name, Type, Level };

        public Key First { get; private set; } = Key.Name;
        public Key Second { get; private set; } = Key.Level;

        /// <summary>
        /// Sets the first key. When it is the second key, the two keys swap.
        /// </summary>
        public void SetFirst(Key key)
        {
            if (key == Second)
                Second = First;
            First = key;
        }

        /// <summary>
        /// Sets the second key. When it is the first key, the two keys swap.
        /// </summary>
        public void SetSecond(Key key)
        {
            if (key == First)
                First = Second;
            Second = key;
        }

        public void PreviousFirst()
        {
            Key old = First;
            First--;
            if (First < 0)
                First = Key.Level;
            if (First == Second)
                Second = old;
        }

        public void NextFirst()
        {
            Key old = First;
            First++;
            if (First > Key.Level)
                First = Key.Name;
            if (First == Second)
                Second = old;
        }

        public void PreviousSecond()
        {
            Second--;
            if (Second < 0)
                Second = Key.Level;
            if (Second == First)
            {
                Second--;
                if (Second < 0)
                    Second = Key.Level;
            }
        }

        public void NextSecond()
        {
            Second++;
            if (Second > Key.Level)
                Second = Key.Name;
            if (Second == First)
            {
                Second++;
                if (Second > Key.Level)
                    Second = Key.Name;
            }
        }

        public void Sort(List<ProtoCrewMember> crew)
        {
            crew.Sort(
                delegate (ProtoCrewMember p1, ProtoCrewMember p2)
                {
                    int c1 = Compare(First, p1, p2);
                    if (c1 == 0)
                        c1 = Compare(Second, p1, p2);
                    return c1;
                }
            );
        }

        private static int Compare(Key key, ProtoCrewMember p1, ProtoCrewMember p2)
        {
            switch (key)
            {
                case Key.Name:
                    return p1.name.CompareTo(p2.name);
                case Key.Level:
                    return p1.experienceLevel.CompareTo(p2.experienceLevel);
                case Key.Type:
                    return p1.experienceTrait.Config.Name.CompareTo(p2.experienceTrait.Config.Name);
            }
            return 0;
        }
    }
}

/*
    KerbalConstructionTime (c) by Michael Marvin, Zachary Eck

    KerbalConstructionTime is licensed under a
    Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International License.

    You should have received a copy of the license along with this
    work. If not, see <http://creativecommons.org/licenses/by-nc-sa/4.0/>.
*/
