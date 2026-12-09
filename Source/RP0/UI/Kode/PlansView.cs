using System.Collections.Generic;
using KodeKit;
using KodeUI;
using TMPro;
using UnityEngine;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// Plans: saved vessels that can be integrated again without loading them in the editor. In the editor the vessel being
    /// built can be added to them.
    /// </summary>
    public class PlansView : RP1View
    {
        private const float RefreshInterval = 0.5f;
        private const float Width = 340;
        private const float ListHeight = 250;
        private const float CostWidth = 90;

        /// <summary>A plan as shown.</summary>
        private class PlanLine
        {
            public VesselProject Plan;
            public string Cost = "";
        }

        private readonly List<VesselProject> _valid = new List<VesselProject>();
        private readonly List<PlanLine> _lines = new List<PlanLine>();
        private VesselPlans.AddCheck _addCheck;
        private int _invalid;
        private float _nextRefresh;
        private int _builtShape;

        protected override string Title => "Plans";
        protected override float MinWidth => Width;
        protected override string AgentName => "RP0.Plans";

        /// <summary>Left of Space Center Management, which opens it; at the top right when that window is closed.</summary>
        protected override Vector2 DefaultPosition
        {
            get
            {
                KodeWindow scm = KodeUIHost.Get<SpaceCenterView>().Window;
                if (scm?.Root != null && scm.Root.gameObject.activeInHierarchy)
                {
                    Vector2 p = scm.Behaviour.ScreenTopLeft;
                    return new Vector2(p.x - ScreenWidth, p.y);
                }
                return new Vector2(Screen.width, 60);
            }
        }

        /// <summary>Open with the legacy Plans window, while the new UI is on.</summary>
        public override bool IsOpen
        {
            get => KCTSettings.UseNewUI && KCT_GUI.GUIStates.ShowBuildPlansWindow;
            set => KCT_GUI.GUIStates.ShowBuildPlansWindow = value;
        }

        /// <summary>Hidden while a window that locks the KSC is open, such as New Launch Complex.</summary>
        public override bool AvailableInScene =>
            SpaceCenterManagement.Instance?.ActiveSC != null && SCMSaveSettings.Instance?.Enabled == true && !Milestones.NewspaperUI.IsOpen &&
            !KCT_GUI.IsKSCLocked &&
            (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedSceneIsEditor || HighLogic.LoadedSceneIsFlight ||
             HighLogic.LoadedScene == GameScenes.TRACKSTATION);

        protected override void BuildContents(KodeWindow w)
        {
            Refresh();
            _builtShape = Shape();
            UIObject root = w.Root;

            if (HighLogic.LoadedSceneIsEditor)
                AddRow(w, root);

            KodeWindow.ScrollList(root, ListHeight, out Layout list, 2);
            foreach (PlanLine line in _lines)
                PlanRow(w, list, line);
            if (_lines.Count == 0)
                Note(w, list, () => HighLogic.LoadedSceneIsEditor ? "No vessels in plans." : "No vessels in plans. Add one in the editor.");

            UIText hidden = Note(w, root, () => _invalid == 1 ? "1 plan is hidden: it uses parts that no longer exist."
                : $"{_invalid} plans are hidden: they use parts that no longer exist.");
            w.Visible(hidden.gameObject, () => _invalid > 0);
        }

        private void AddRow(KodeWindow w, UIObject parent)
        {
            UIButton add = KodeWindow.Button(parent, "Add to plans", VesselPlans.AddEditorVessel, true);
            KodeWindow.NameButton(add, "add");
            Tooltips.Add(add.gameObject, "Save the vessel in the editor as a plan. A plan of the same name is replaced.");
            BindEnabled(w, add, () => _addCheck == VesselPlans.AddCheck.Ok);

            UIText why = Note(w, parent, () => AddProblem(_addCheck));
            w.Visible(why.gameObject, () => _addCheck != VesselPlans.AddCheck.Ok);
        }

        private static string AddProblem(VesselPlans.AddCheck check)
        {
            switch (check)
            {
                case VesselPlans.AddCheck.NoVessel: return "No vessel to add.";
                case VesselPlans.AddCheck.UntitledName: return "Name the vessel first: \"Untitled Space Craft\" can't be a plan.";
                case VesselPlans.AddCheck.EmptyName: return "Name the vessel first.";
                default: return string.Empty;
            }
        }

        private void PlanRow(KodeWindow w, UIObject parent, PlanLine line)
        {
            VesselProject plan = line.Plan;
            string name = plan.shipName;
            Layout r = KodeWindow.Row(parent);

            // a long name is cut with an ellipsis rather than widening the window
            UIText label = KodeWindow.LiveLabel(r, name, true);
            Tooltips.Add(label.gameObject, name);
            UIText cost = w.BoundLabel(Cell(r, CostWidth, true), Funds + "000,000,000", () => line.Cost);
            cost.tmpText.alignment = TextAlignmentOptions.Right;
            Tooltips.Add(cost.gameObject, "Cost to integrate");

            UIButton integrate = KodeWindow.Button(r, "Integrate", () => Integrate(plan));
            KodeWindow.NameButton(integrate, "plan.integrate:" + name);
            Tooltips.Add(integrate.gameObject, "Add a copy to the integration list of the first operational launch complex that can take it: the Hangar for planes");

            UIButton delete = null;
            delete = KodeWindow.IconButton(r, Sprites.Cross, () => Dialogs.Confirm(delete.gameObject, "Delete plan",
                $"Remove {name} from the plans?", "Delete", () =>
                {
                    VesselPlans.Remove(plan);
                    RefreshSoon();
                }));
            KodeWindow.NameButton(delete, "plan.delete:" + name);
            Tooltips.Add(delete.gameObject, "Remove this vessel from the plans");
        }

        private void Integrate(VesselProject plan)
        {
            string message;
            switch (VesselPlans.Integrate(plan))
            {
                case VesselPlans.IntegrateResult.HangarNotOperational:
                    message = "The Hangar is not operational. Wait for it to finish renovating before integrating this vessel.";
                    break;
                case VesselPlans.IntegrateResult.NoCompatibleLC:
                    message = "No operational launch complex can accommodate this vessel. Modify or build a compatible launch complex.";
                    break;
                case VesselPlans.IntegrateResult.NoOperationalLC:
                    message = "No operational launch complex exists. Build a launch complex (or wait for one to finish construction) before integrating this vessel.";
                    break;
                default:
                    return;
            }
            Dialogs.Message(Window.Root.gameObject, "No suitable launch complex", message);
        }

        private static UIText Note(KodeWindow w, UIObject parent, System.Func<string> text)
        {
            UIText t = w.Wrap(w.BoundLabel(parent, text, true));
            KodeWindow.ToneText(t, Tone.Dim);
            return t;
        }

        // ---- refresh ----

        protected override void BeforeSync()
        {
            if (HighLogic.LoadedSceneIsEditor)
                _addCheck = VesselPlans.CanAddEditorVessel();
            if (Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            Refresh();
            if (Shape() != _builtShape)
                RebuildRequested = true;
        }

        /// <summary>Refreshes at the next frame, after an action changed what the window shows.</summary>
        private void RefreshSoon() => _nextRefresh = 0;

        private void Refresh()
        {
            VesselPlans.GetValid(_valid);
            _invalid = VesselPlans.InvalidCount;
            while (_lines.Count < _valid.Count)
                _lines.Add(new PlanLine());
            if (_lines.Count > _valid.Count)
                _lines.RemoveRange(_valid.Count, _lines.Count - _valid.Count);
            for (int i = 0; i < _valid.Count; i++)
            {
                _lines[i].Plan = _valid[i];
                _lines[i].Cost = Funds + VesselPlans.GetCost(_valid[i]).ToString("N0");
            }
        }

        /// <summary>A number for the plans listed: it changes when a plan is added, removed or replaced.</summary>
        private int Shape()
        {
            unchecked
            {
                int h = _lines.Count;
                foreach (PlanLine l in _lines)
                    h = h * 31 + l.Plan.GetHashCode();
                return h;
            }
        }
    }
}
