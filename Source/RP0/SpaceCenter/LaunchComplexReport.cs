using System.Collections.Generic;

namespace RP0
{
    public struct PadRow
    {
        public LCLaunchPad Pad;
        public LaunchPadState State;

        /// <summary>
        /// The construction of the pad while it is being built, else null.
        /// </summary>
        public PadConstructionProject Construction;

        /// <summary>
        /// The vessel at the pad or rolling out to it, else null.
        /// </summary>
        public VesselProject Occupant;
    }

    /// <summary>
    /// What the Launch Complex Management window shows of one launch complex: its construction, its integration list,
    /// its stored vessels and its pads. Vessels with invalid parts are left out.
    /// </summary>
    public class LaunchComplexReport
    {
        private readonly List<WarehouseVesselStatus> _storage = new List<WarehouseVesselStatus>();
        private readonly List<PadRow> _pads = new List<PadRow>();
        private readonly List<ReconRolloutProject> _reconditionings = new List<ReconRolloutProject>();
        private readonly List<VesselRepairProject> _repairs = new List<VesselRepairProject>();

        public LaunchComplex LC { get; private set; }

        /// <summary>
        /// The construction or modification of the launch complex, else null.
        /// </summary>
        public LCConstructionProject Construction { get; private set; }

        public IntegrationListReport Integration { get; } = new IntegrationListReport();

        public IReadOnlyList<WarehouseVesselStatus> Storage => _storage;

        public IReadOnlyList<PadRow> Pads => _pads;

        /// <summary>
        /// The pads being reconditioned after a launch.
        /// </summary>
        public IReadOnlyList<ReconRolloutProject> Reconditionings => _reconditionings;

        /// <summary>
        /// The vessels being repaired at the LC's pads.
        /// </summary>
        public IReadOnlyList<VesselRepairProject> Repairs => _repairs;

        /// <summary>
        /// The integration list's first vessel, which finishes first. Null when the list is empty.
        /// </summary>
        public IntegrationRow? FirstInLine => Integration.Rows.Count > 0 ? Integration.Rows[0] : (IntegrationRow?)null;

        public void Update(LaunchComplex lc)
        {
            LC = lc;
            Construction = null;
            foreach (LCConstructionProject c in lc.KSC.LCConstructions)
            {
                if (c.lcID == lc.ID)
                {
                    Construction = c;
                    break;
                }
            }

            Integration.Update(lc);

            _storage.Clear();
            foreach (VesselProject vp in lc.Warehouse)
            {
                if (vp.AllPartsValid)
                    _storage.Add(new WarehouseVesselStatus(vp));
            }

            _reconditionings.Clear();
            foreach (ReconRolloutProject rr in lc.Recon_Rollout)
            {
                if (rr.RRType == ReconRolloutProject.RolloutReconType.Reconditioning)
                    _reconditionings.Add(rr);
            }

            _repairs.Clear();
            foreach (VesselRepairProject r in lc.VesselRepairs)
                _repairs.Add(r);

            _pads.Clear();
            foreach (LCLaunchPad pad in lc.LaunchPads)
            {
                // the pads of a launch complex being built or modified are not usable yet
                var row = new PadRow { Pad = pad, State = lc.IsOperational ? pad.State : LaunchPadState.Nonoperational };
                foreach (PadConstructionProject pc in lc.PadConstructions)
                {
                    if (pc.id == pad.id)
                    {
                        row.Construction = pc;
                        break;
                    }
                }
                foreach (WarehouseVesselStatus s in _storage)
                {
                    if (s.Rollout != null && s.Rollout.launchPadID == pad.name)
                    {
                        row.Occupant = s.Vessel;
                        break;
                    }
                }
                _pads.Add(row);
            }
        }
    }
}
