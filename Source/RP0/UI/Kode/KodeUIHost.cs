using System;
using System.Collections.Generic;
using KodeKit;
using UnityEngine;

namespace RP0.Views
{
    /// <summary>
    /// Creates, syncs and destroys RP-1's KodeKit windows in every game scene, and runs the KodeKit agent bridge when KSP was
    /// started with it.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.AllGameScenes, false)]
    public class KodeUIHost : MonoBehaviour
    {
        // one view per type for the game session, so a window's open state and view state survive a scene change
        private static readonly Dictionary<Type, RP1View> _views = new Dictionary<Type, RP1View>();

        private readonly HashSet<RP1View> _failedSync = new HashSet<RP1View>();
        private readonly HashSet<RP1View> _failedBuild = new HashSet<RP1View>();
        private bool _uiHidden;

        public static T Get<T>() where T : RP1View, new()
        {
            if (!_views.TryGetValue(typeof(T), out RP1View v))
            {
                v = new T();
                _views[typeof(T)] = v;
            }
            return (T)v;
        }

        public static void Toggle<T>() where T : RP1View, new()
        {
            T v = Get<T>();
            v.IsOpen = !v.IsOpen;
        }

        private void Start()
        {
            // views that open on their own (the open state follows a legacy window) must exist before anything asks for them
            Get<NewLCView>();
            Get<CrewSelectView>();
            Get<AirlaunchView>();
            Get<AirlaunchPrepView>();
            Get<AirlaunchCapabilityView>();
            Get<ClearLaunchView>();
            Get<FirstRunView>();
            Get<SpaceCenterView>();
            Get<PlansView>();
            Get<IntegrationInfoView>();
            // after the main windows: windows shown in the same frame stack in this order
            Get<VesselView>();
            Get<CrewView>();
            Get<BudgetView>();
            Get<SimConfigView>();
            Get<SimulationView>();
            Get<SettingsView>();

            Theme.Set(Theme.Flat(Theme.KspStock()));
            // the Space Center has KSP's toolbar in the bottom-right corner
            Toasts.Corner = HighLogic.LoadedScene == GameScenes.SPACECENTER ? ToastCorner.TopRight : ToastCorner.BottomRight;
            KodeKit.Agent.AgentServer.StartFromLaunch();
            GameEvents.onHideUI.Add(OnHideUI);
            GameEvents.onShowUI.Add(OnShowUI);
        }

        private void OnDestroy()
        {
            KodeKit.Agent.AgentServer.HostGone();
            GameEvents.onHideUI.Remove(OnHideUI);
            GameEvents.onShowUI.Remove(OnShowUI);
            foreach (RP1View v in _views.Values)
            {
                v.Destroy();
                v.OnSceneEnd();
                // a scene change closes stock dialogs without their callbacks
                v.Suspended = false;
            }
            KodeWindow.Focus.Forget();
        }

        private void OnHideUI() => _uiHidden = true;

        private void OnShowUI() => _uiHidden = false;

        private void Update()
        {
            if (KodeKit.Headless.CommitPath.ResetScopes())
                RP0Debug.LogWarning("A KodeKit source scope was left open; closed");
            if (KodeKit.Agent.AgentServer.Running)
                KodeKit.Agent.AgentServer.Pump();
            KodeWindow.Focus.Expire();

            foreach (RP1View v in _views.Values)
            {
                bool want = v.IsOpen && !v.Suspended && !_uiHidden && v.AvailableInScene;
                // a window that failed to build is tried again the next time it opens
                if (!want)
                    _failedBuild.Remove(v);
                else if (_failedBuild.Contains(v))
                    continue;
                if (want && (v.Window == null || (v.RebuildRequested && !v.HasOpenDialog)))
                {
                    if (v.Window != null)
                    {
                        v.Destroy(true);
                        _failedSync.Remove(v);
                    }
                    if (!TryBuild(v))
                        continue;
                }
                if (v.Window == null)
                    continue;

                v.SetVisible(want);
                if (!want)
                    continue;

                try
                {
                    v.Sync();
                }
                catch (Exception e)
                {
                    if (!_failedSync.Add(v))
                        continue;
                    RP0Debug.LogError($"The update of the {v.GetType().Name} window threw (logged once, the other windows still update):");
                    Debug.LogException(e);
                }
            }
        }

        private bool TryBuild(RP1View v)
        {
            try
            {
                v.Build((RectTransform)Overlay.Root.transform);
                return true;
            }
            catch (Exception e)
            {
                v.Destroy();
                _failedBuild.Add(v);
                // Closing a view can cancel what it was open for (a launch, an LC design). Only do that when no legacy
                // window can show it instead, so the player isn't left with a locked KSC and no window.
                if (!v.HasLegacyWindow)
                    v.IsOpen = false;
                RP0Debug.LogError($"The {v.GetType().Name} window could not be built:");
                Debug.LogException(e);
                return false;
            }
        }
    }
}
