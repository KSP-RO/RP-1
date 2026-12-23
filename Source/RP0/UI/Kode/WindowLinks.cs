using System;
using KodeKit;
using KodeKit.Headless;
using KodeUI;
using UnityEngine;
using UnityEngine.UI;

namespace RP0.Views
{
    /// <summary>Title bar icons that open and close another window. They look selected while the other window is open.</summary>
    internal static class WindowLinks
    {
        /// <summary>The icon of a detail window, shown while the scene and the game have the window.</summary>
        public static UIButton Detail<T>(KodeWindow w) where T : DetailView, new() => Detail<T>(w, () => true);

        /// <summary>
        /// The icon of a detail window, shown while the scene and the game have the window and <paramref name="visible"/> is true.
        /// </summary>
        public static UIButton Detail<T>(KodeWindow w, Func<bool> visible) where T : DetailView, new()
        {
            T view = KodeUIHost.Get<T>();
            UIButton b = Window(w, view.LinkIcon, "open:" + view.LinkName, view.LinkTip, () => view.IsOpen, KodeUIHost.Toggle<T>);
            w.Visible(b.gameObject, () => view.AvailableInScene && visible());
            return b;
        }

        /// <summary>An icon that opens and closes a window. <paramref name="name"/>: its id for the agent bridge.</summary>
        public static UIButton Window(KodeWindow w, Sprite icon, string name, string tip, Func<bool> isOpen, Action toggle)
        {
            UIButton b = Icon(w, icon, name, tip, toggle);
            var part = b.GetComponent<StyledPart>();
            w.AddSync(() => part.Part = isOpen() ? StyleParts.ButtonSelected : StyleParts.TitleIcon);
            return b;
        }

        /// <summary>A title bar icon. The tooltip is also its entry in the title's context menu.</summary>
        public static UIButton Icon(KodeWindow w, Sprite icon, string name, string tip, Action onClick)
        {
            UIButton b = w.TitleIcon(icon, tip, onClick);
            KodeWindow.NameButton(b, name);
            // bigger than KodeKit's title bar icons: these shapes have more detail than a cross
            var box = b.GetComponent<LayoutElement>();
            var image = b.Content.transform.Find("Icon").GetComponent<LayoutElement>();
            KodeWindow.Styled(b.gameObject, th =>
            {
                SetSize(box, th.FontSize + 6);
                SetSize(image, th.FontSize + 1);
            });
            return b;
        }

        private static void SetSize(LayoutElement e, float size) => e.minWidth = e.preferredWidth = e.minHeight = e.preferredHeight = size;
    }
}
