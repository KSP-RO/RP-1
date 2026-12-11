using KodeKit;
using KodeUI;
using UnityEngine;
using UnityEngine.UI;
using Tone = KodeKit.KodeWindow.Tone;

namespace RP0.Views
{
    /// <summary>
    /// The mark of a research rate band, in the band's colour, so the bands differ by more than their colour: a chevron up
    /// (catching up), a dot (state-of-the-art), a chevron down (bleeding edge), two chevrons down (speculative). KSP's font
    /// has no arrows or shapes, so the marks are KodeUI's sprites.
    /// </summary>
    internal sealed class RateMark
    {
        public readonly Layout Root;
        private readonly Image _first, _second;
        private readonly LayoutElement _firstSize;
        private Theme _theme;
        private Tone _tone = (Tone)(-1);

        public RateMark(UIObject parent, Tone tone)
        {
            Root = parent.Add<Layout>("RateMark");
            Root.Vertical().ControlChildSize(true, true).ChildForceExpand(false, false).ChildAlignment(TextAnchor.MiddleCenter);
            Root.Finish();
            _first = Icon(Root.gameObject, out _firstSize);
            _second = Icon(Root.gameObject, out _);
            KodeWindow.Styled(Root.gameObject, th =>
            {
                _theme = th;
                Apply();
            });
            Set(tone);
        }

        public void Set(Tone tone)
        {
            if (tone == _tone)
                return;
            _tone = tone;
            Apply();
        }

        private void Apply()
        {
            if (_theme == null || (int)_tone < 0)
                return;
            float size = Mathf.Round(_theme.FontSize * 0.9f);
            bool dot = _tone == Tone.Warn;
            _first.sprite = _tone == Tone.Good ? Sprites.ChevronUp : dot ? Sprites.Circle : Sprites.ChevronDown;
            _second.sprite = Sprites.ChevronDown;
            _second.gameObject.SetActive(_tone == Tone.Bad);
            // the disc fills its square, the chevrons don't: a smaller disc looks as big as a chevron
            float first = dot ? Mathf.Round(size * 0.6f) : size;
            _firstSize.minWidth = _firstSize.preferredWidth = _firstSize.minHeight = _firstSize.preferredHeight = first;
            LayoutElement second = _second.GetComponent<LayoutElement>();
            second.minWidth = second.preferredWidth = second.minHeight = second.preferredHeight = size;
            // the two chevrons of speculative R&D overlap, one above the other, so the mark keeps about one line's height
            Root.GetComponent<VerticalLayoutGroup>().spacing = -Mathf.Round(size * 0.6f);
            Color c = _theme.ToneColor(_tone, _theme.Text);
            _first.color = c;
            _second.color = c;
        }

        private static Image Icon(GameObject parent, out LayoutElement le)
        {
            var go = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement)) { layer = parent.layer };
            go.transform.SetParent(parent.transform, false);
            var img = go.GetComponent<Image>();
            // the tooltip's target
            img.raycastTarget = true;
            img.preserveAspect = true;
            le = go.GetComponent<LayoutElement>();
            return img;
        }

        /// <summary>The tone of a rate band, and its name and tooltip.</summary>
        public static string Band(double mult, out Tone tone, out string tip)
        {
            string band;
            switch (ResearchQueue.GetRateBand(mult))
            {
                case ResearchRateBand.Speculative:
                    tone = Tone.Bad;
                    band = "Speculative R&D";
                    break;
                case ResearchRateBand.BleedingEdge:
                    tone = Tone.Caution;
                    band = "Bleeding edge R&D";
                    break;
                case ResearchRateBand.CatchingUp:
                    tone = Tone.Good;
                    band = "Catching up with competition";
                    break;
                default:
                    tone = Tone.Warn;
                    band = "State-of-the-art R&D";
                    break;
            }
            tip = $"{band}\nResearch rate: {mult:F2}x";
            return band;
        }
    }
}
