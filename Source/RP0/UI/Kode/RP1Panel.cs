using KodeKit;
using KodeUI;

namespace RP0.Views
{
    /// <summary>One tab of a <see cref="PanelView"/>, or all of it. Its view state lives as long as the window's view, across rebuilds and scenes.</summary>
    public abstract class RP1Panel
    {
        /// <summary>The window the panel is in.</summary>
        protected RP1View View { get; private set; }

        internal void Attach(RP1View view) => View = view;

        /// <summary>Adds the panel's contents to its tab page. Called the first time the tab shows after each build.</summary>
        public abstract void Build(KodeWindow w, Layout page);

        /// <summary>Per-frame work while the tab is shown, before the bindings run.</summary>
        public virtual void Update() { }

        /// <summary>The tab was left, or the window hidden or destroyed.</summary>
        public virtual void Hide() { }

        /// <summary>The scene is ending: forget objects and values of the current game. See <see cref="RP1View.OnSceneEnd"/>.</summary>
        public virtual void OnSceneEnd() { }
    }
}
