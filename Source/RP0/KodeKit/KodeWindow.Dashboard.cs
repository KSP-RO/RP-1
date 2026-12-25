using System;
using KodeUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KodeKit
{
    /// <summary>
    /// Dashboard widgets: an accordion of sections, a stat tile (a big figure), a pill progress bar and an envelope diagram (an item's
    /// size in a limit's). LAYOUTS.md, "Dashboard widgets".
    /// </summary>
    public partial class KodeWindow
    {
        // ---- accordion ----

        /// <summary>An accordion's handle: its model, and <see cref="Section"/> to add its sections in order.</summary>
        public sealed class AccordionGroup
        {
            readonly KodeWindow w;

            /// <summary>The layout the sections go in, one under the other.</summary>
            public Layout List { get; }

            /// <summary>Which section is open (at most one).</summary>
            public Headless.AccordionModel Model { get; }

            internal AccordionGroup(KodeWindow w, Layout list, Headless.AccordionModel model)
            {
                this.w = w;
                List = list;
                Model = model;
            }

            /// <summary>
            /// Adds a section: a bar with <paramref name="title"/>, the <paramref name="summary"/> line while it is folded (cut with "…"),
            /// and a chevron; a click on the bar opens it and folds the open one. Returns its panel, under the bar, whose contents
            /// <paramref name="build"/> makes the first time the section opens. Its state is remembered for the session under
            /// <paramref name="key"/> (the title when null), as a <see cref="Section(UIObject, string, bool, string)"/>'s; a section
            /// added open while another is open is folded (the first open one wins). The summary's getter is called every frame while the
            /// section is folded: return cached strings.
            /// </summary>
            public Layout Section(string title, string key, bool open, Action<Layout> build, Func<string> summary = null) =>
                w.AccordionSection(this, title, key, open, build, summary);
        }

        /// <summary>The accordion's model on its layout, for a host and tests.</summary>
        public sealed class AccordionHandle : MonoBehaviour
        {
            public Headless.AccordionModel Model;
        }

        /// <summary>Folding sections of which at most one is open (<see cref="Headless.AccordionModel"/>). Add them with <see cref="AccordionGroup.Section"/>.</summary>
        public AccordionGroup Accordion(UIObject parent, string label = null) => Accordion(parent, label, out _);

        /// <summary><see cref="Accordion(UIObject, string)"/> that also hands out its model.</summary>
        public AccordionGroup Accordion(UIObject parent, string label, out Headless.AccordionModel model)
        {
            model = new Headless.AccordionModel { Label = label == null ? null : ShownLabel(label) };
            Headless.AccordionModel m = model;
            if (label != null && label.Length > 1 && label[0] == '#') Behaviour.AddRelocalize(() => m.Label = ShownLabel(label));
            Layout list = parent.Add<Layout>("Accordion");
            list.Vertical().ControlChildSize(true, true).ChildForceExpand(true, false).Spacing(4);
            list.FlexibleLayout(true, false);
            list.Finish();
            list.gameObject.AddComponent<AccordionHandle>().Model = model;
            return new AccordionGroup(this, list, model);
        }

        Layout AccordionSection(AccordionGroup group, string title, string key, bool open, Action<Layout> build, Func<string> summary)
        {
            var fold = new Headless.FoldModel(sectionState, key ?? title, open) { Label = ShownLabel(title) };
            if (title != null && title.Length > 1 && title[0] == '#') Behaviour.AddRelocalize(() => fold.Label = ShownLabel(title));
            group.Model.Add(fold);

            LayoutPanel bar = group.List.Add<LayoutPanel>("AccordionHeader");
            bar.Horizontal().ControlChildSize(true, true).ChildForceExpand(false, false).Spacing(6).Padding(8, 8, 4, 4).ChildAlignment(TextAnchor.MiddleLeft);
            bar.FlexibleLayout(true, false);
            bar.Finish();
            UIText label = Label(bar, title);
            UIText summaryText = null;
            if (summary != null)
            {
                // the title keeps its width and the summary takes the rest, never widening the window
                summaryText = BoundLabel(bar, summary, true);
                summaryText.tmpText.alignment = TextAlignmentOptions.Right;
            }
            else
            {
                FlexibleSpace(bar);
            }
            GameObject chevGo = Child(bar.transform, "Chevron", typeof(Image), typeof(LayoutElement));
            var chevron = chevGo.GetComponent<Image>();
            chevron.raycastTarget = false;
            var cle = chevGo.GetComponent<LayoutElement>();

            Layout content = Panel(group.List);
            content.gameObject.SetActive(fold.IsOpen);

            // the bar's look is the skin's (accordion-header): On while its section is open
            Image ground = bar.BackGround;
            ground.enabled = true;
            ground.raycastTarget = true;
            ground.type = Image.Type.Sliced;
            StyledPart part = StyledPart.Add(bar.gameObject, Headless.StyleParts.AccordionHeader, ground, null, new[] { label.tmpText }, new[] { chevron });
            new Headless.PartBinder(fold, expandedAs: Headless.StyleFlags.On).Bind(0, 0, part);

            void Look(Theme th)
            {
                label.tmpText.fontSize = Mathf.Round(th.FontSize * 1.15f);
                cle.minWidth = cle.preferredWidth = cle.minHeight = cle.preferredHeight = Mathf.Round(th.FontSize * 0.9f);
                if (summaryText != null) summaryText.tmpText.color = th.Dim;
            }

            void Shape(bool o)
            {
                chevron.sprite = o ? Sprites.ChevronUp : Sprites.ChevronDown;
                if (summaryText != null) CellOf(summaryText).SetActive(!o);
            }

            fold.Changed += (o, source) =>
            {
                content.gameObject.SetActive(o);
                Shape(o);
                ReportFold(bar, title, o, source);
            };
            Styled(bar.gameObject, Look);
            Shape(fold.IsOpen);

            void Flip() => fold.Toggle(Pointer);

            // for a host that folds sections (the agent bridge): view state, no commit
            Disclosure d = bar.gameObject.AddComponent<Disclosure>();
            d.Title = title;
            d.Content = content.gameObject;
            d.Model = fold;
            d.Flip = Flip;
            bar.gameObject.AddComponent<ClickHandler>().Click = Flip;
            BuildWhenShown(content, build);
            return content;
        }

        // ---- stat tile ----

        /// <summary>A stat tile's handle: its panel, its value's text, and <see cref="Foot"/> for the pairs at its foot.</summary>
        public sealed class StatTileHandle : MonoBehaviour
        {
            internal KodeWindow Window;
            Layout foot;

            /// <summary>The tile: rows added here go under its caption.</summary>
            public LayoutPanel Panel;

            /// <summary>The big value's text.</summary>
            public TMP_Text Value;

            /// <summary>
            /// A value over its dim label at the tile's foot ("x1.0" over "Tech"); pairs share the foot's row left to right, the last one
            /// at the right edge. The getter is called every frame: return cached strings. <paramref name="tone"/> colours the value.
            /// </summary>
            public UIText Foot(string label, Func<string> value, string template, Func<Tone> tone = null)
            {
                if (foot == null)
                {
                    foot = Panel.Add<Layout>("Foot");
                    foot.Horizontal().ControlChildSize(true, true).ChildForceExpand(true, false).Spacing(8).ChildAlignment(TextAnchor.LowerLeft);
                    foot.FlexibleLayout(true, false);
                    foot.Finish();
                }
                Layout pair = foot.Add<Layout>("Pair");
                pair.Vertical().ControlChildSize(true, true).ChildForceExpand(false, false).Spacing(0);
                pair.Finish();
                UIText v = Window.BoundLabel(pair, template, value);
                Big(v, 1.3f, template);
                if (tone != null) Window.ToneText(v, tone);
                ToneText(KodeWindow.Label(pair, label), Tone.Dim);
                return v;
            }
        }

        /// <summary>
        /// A tile of one figure: a dim <paramref name="title"/>, the value in a large font (<paramref name="scale"/> times the text's), a
        /// dim <paramref name="caption"/> under it, and the pairs added with <see cref="StatTileHandle.Foot"/>. The value's cell is sized
        /// from <paramref name="template"/> at the large size, so a new value never moves the layout. The getter is called every frame:
        /// return cached strings. Tiles side by side go in a <see cref="UniformGrid"/>, which gives them one size. The agent bridge
        /// reads the value as a read-out.
        /// </summary>
        public StatTileHandle StatTile(UIObject parent, string title, Func<string> value, string template, string caption = null,
            Func<Tone> tone = null, float scale = 2.4f)
        {
            LayoutPanel box = Box(parent);
            box.Spacing(0).Padding(6);
            StatTileHandle h = box.gameObject.AddComponent<StatTileHandle>();
            h.Window = this;
            h.Panel = box;
            ToneText(Label(box, title), Tone.Dim);
            UIText v = BoundLabel(box, template, value);
            Big(v, scale, template);
            if (tone != null) ToneText(v, tone);
            h.Value = v.tmpText;
            if (caption != null) ToneText(Label(box, caption), Tone.Dim);
            return h;
        }

        // a bound label's text and cell at scale times the theme's font size, the cell sized from the template at that size
        static void Big(UIText t, float scale, string template)
        {
            GameObject cell = CellOf(t);
            var le = cell.GetComponent<LayoutElement>();
            Styled(cell, th =>
            {
                t.tmpText.fontSize = Mathf.Round(th.FontSize * scale);
                Vector2 size = TextMeasure.Measure(template, th) * scale;
                le.preferredHeight = Mathf.Ceil(size.y);
                le.preferredWidth = Mathf.Ceil(size.x) + 8;
            });
        }

        // ---- pill progress ----

        /// <summary>
        /// A rounded bar with its value as text in the middle (<see cref="Headless.GaugeModel"/>, as a <see cref="Meter"/> without a
        /// label): the fill is the accent, or the rating's colour when the gauge has bounds; while <paramref name="running"/> says so,
        /// diagonal stripes move over the fill (work in progress); a stalled bar has none. The text is the gauge's value (sized from
        /// <paramref name="template"/>), "n/a" with no value. The tooltip is the gauge's sentence; the agent bridge lists it as a meter.
        /// The gauge and <paramref name="running"/> are read every frame while the bar is shown, and the bar is written only when what it
        /// shows changed.
        /// </summary>
        public MeterHandle PillProgress(UIObject parent, Headless.GaugeModel model, string template = "100.0 %", Func<bool> running = null,
            string label = null)
        {
            UIEmpty bar = parent.Add<UIEmpty>("PillProgress");
            bar.Finish();
            LayoutElement le = bar.gameObject.GetComponent<LayoutElement>() ?? bar.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1;
            Image track = Overlay(bar, "Track", Vector2.zero, Vector2.one, Vector2.zero);
            track.raycastTarget = true; // the tooltip's target
            Image fill = Overlay(bar, "Fill", Vector2.zero, new Vector2(0, 1), Vector2.zero);
            var stripesGo = new GameObject("Stripes", typeof(RectTransform), typeof(RawImage), typeof(StripeScroll));
            stripesGo.layer = bar.gameObject.layer;
            stripesGo.transform.SetParent(fill.transform, false);
            var srt = (RectTransform)stripesGo.transform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = srt.offsetMax = Vector2.zero;
            var stripes = stripesGo.GetComponent<RawImage>();
            stripes.texture = StripeTexture;
            stripes.raycastTarget = false;
            stripesGo.SetActive(false);

            UIEmpty cell = bar.Add<UIEmpty>("Value");
            UIText t = cell.Add<UIText>();
            t.Text("").Anchor(AnchorPresets.StretchAll);
            t.Finish();
            cell.Finish();
            var crt = (RectTransform)cell.transform;
            crt.anchorMin = Vector2.zero;
            crt.anchorMax = Vector2.one;
            crt.offsetMin = crt.offsetMax = Vector2.zero;
            (cell.gameObject.GetComponent<LayoutElement>() ?? cell.gameObject.AddComponent<LayoutElement>()).ignoreLayout = true;
            t.tmpText.enableWordWrapping = false;
            t.tmpText.alignment = TextAlignmentOptions.Center;
            t.tmpText.overflowMode = TextOverflowModes.Overflow;
            t.tmpText.raycastTarget = false;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            var text = new CharText(t.tmpText);

            MeterHandle h = bar.gameObject.AddComponent<MeterHandle>();
            h.Model = model;
            h.Label = label ?? model.Label;
            h.Fill = fill.rectTransform;
            h.Text = t.tmpText;
            Tooltips.Add(track.gameObject, h.Describe);

            Headless.GaugeRating shownRating = model.Rating;
            bool shownRunning = false;

            void Look(Theme th)
            {
                th.ApplyText(t.tmpText);
                t.tmpText.fontSize = Mathf.Round(th.FontSize * 0.85f);
                t.tmpText.fontStyle = FontStyles.Bold;
                Vector2 size = TextMeasure.Measure(template, th);
                float height = Mathf.Max(Mathf.Ceil(size.y * 0.85f) + 4, Mathf.Round(th.FontSize * 1.2f));
                le.minWidth = Mathf.Ceil(size.x) + 16;
                le.preferredWidth = Mathf.Ceil(size.x) + 40;
                le.minHeight = le.preferredHeight = height;
                // the pill's ends are half its height (the sliced sprite's two ends drawn at the bar's height)
                foreach (Image img in new[] { track, fill })
                {
                    img.sprite = Sprites.Pill;
                    img.type = Image.Type.Sliced;
                    Vector4 border = img.sprite.border;
                    float ends = border.y + border.w;
                    img.pixelsPerUnitMultiplier = ends > 0 ? Mathf.Max(1, ends / height) : 1;
                }
                track.color = Alpha(th.Text, 0.14f);
                fill.color = RatingColor(th, shownRating);
                stripes.color = new Color(1, 1, 1, 0.22f);
                t.tmpText.color = th.Text;
            }

            void Draw()
            {
                fill.rectTransform.anchorMax = new Vector2((float)model.Fraction, 1);
                model.FormatValue(text.Chars);
                if (!model.Available) text.Append(MeterWords.Missing);
                text.Commit();
                if (model.Rating == shownRating) return;
                shownRating = model.Rating;
                Look(Th);
            }

            Styled(bar.gameObject, Look);
            model.Sync();
            Draw();
            GameObject go = bar.gameObject;
            syncs.Add(() =>
            {
                if (!go.activeInHierarchy) return;
                bool r = running != null && running();
                if (r != shownRunning)
                {
                    shownRunning = r;
                    stripesGo.SetActive(r);
                }
                if (model.Sync()) Draw();
            });
            return h;
        }

        static Texture2D stripeTexture;

        // diagonal white stripes on a clear ground, repeated across a running pill
        static Texture2D StripeTexture
        {
            get
            {
                if (stripeTexture != null) return stripeTexture;
                const int n = 16;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Repeat(x + y, n) / n;
                    float a = Mathf.Clamp01(1 - Mathf.Abs(d - 0.25f) * 8);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
                tex.Apply(false, true);
                stripeTexture = tex;
                return tex;
            }
        }

        /// <summary>Moves a running pill's stripes: its texture's offset follows the clock, its tiling the bar's shape (no garbage).</summary>
        sealed class StripeScroll : MonoBehaviour
        {
            RawImage img;
            RectTransform rt;

            void Awake()
            {
                img = GetComponent<RawImage>();
                rt = (RectTransform)transform;
            }

            void Update()
            {
                Rect r = rt.rect;
                float h = Mathf.Max(1, r.height);
                img.uvRect = new Rect(-Time.unscaledTime * 0.6f % 1f, 0, r.width / h, 1);
            }
        }

        // ---- envelope diagram ----

        /// <summary>An envelope diagram's model, for the agent bridge and tests.</summary>
        public sealed class EnvelopeHandle : MonoBehaviour
        {
            public Headless.EnvelopeModel Model;

            /// <summary>The diagram's sentence in the current language (allocates).</summary>
            public string Describe() => Model.Sentence(EnvelopeWords);
        }

        static Headless.EnvelopeWords envelopeWords;
        static string envelopeWordsLanguage;

        /// <summary>The words of the envelope diagrams, from the localization keys (<c>Envelope_*</c>), read again after a language switch.</summary>
        public static Headless.EnvelopeWords EnvelopeWords
        {
            get
            {
                string language = KSP.Localization.Localizer.CurrentLanguage;
                if (envelopeWords != null && language == envelopeWordsLanguage) return envelopeWords;
                Headless.EnvelopeWords d = Headless.EnvelopeModel.DefaultWords;
                envelopeWords = new Headless.EnvelopeWords
                {
                    In = EnvelopeTag("In", d.In), Fits = EnvelopeTag("Fits", d.Fits), TooHeavy = EnvelopeTag("TooHeavy", d.TooHeavy),
                    TooTall = EnvelopeTag("TooTall", d.TooTall), TooWide = EnvelopeTag("TooWide", d.TooWide),
                    Unlimited = EnvelopeTag("Unlimited", d.Unlimited), Max = EnvelopeTag("Max", d.Max), Metres = EnvelopeTag("Metres", d.Metres),
                    Tonnes = EnvelopeTag("Tonnes", d.Tonnes)
                };
                envelopeWordsLanguage = language;
                return envelopeWords;
            }
        }

        static string EnvelopeTag(string name, string fallback) =>
            KSP.Localization.Localizer.TryGetStringByTag(KodeKitHost.LocPrefix + "Envelope_" + name, out string s) && !string.IsNullOrEmpty(s) ? s : fallback;

        /// <summary>
        /// An item's size in an envelope's (<see cref="Headless.EnvelopeModel"/>), drawn as a blueprint sheet <paramref name="height"/>
        /// tall: a grid on the theme's blueprint blue, the height limit as an arrow up the left side and the width limit as an arrow
        /// along the bottom, each with "MAX" and its value, and the item as a box standing on the bottom line, centred, scaled to the
        /// limits on each axis (an axis with no limit: the box fills it). The box turns the bad colour, and the over value's label
        /// too, when the item is over a limit; with no item only the limits show. The axes are scaled each on its own: the drawing
        /// compares, it is not to scale. The tooltip and the agent bridge read the model's sentence. The model is read every frame
        /// while the sheet is shown and the drawing is written only when a value changed.
        /// </summary>
        public EnvelopeHandle Envelope(UIObject parent, Headless.EnvelopeModel model, float height = 150)
        {
            UIEmpty sheet = parent.Add<UIEmpty>("Envelope");
            sheet.Finish();
            LayoutElement le = sheet.gameObject.GetComponent<LayoutElement>() ?? sheet.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1;
            le.minWidth = 110;
            le.minHeight = le.preferredHeight = height;

            Image ground = Overlay(sheet, "Ground", Vector2.zero, Vector2.one, Vector2.zero);
            ground.raycastTarget = true; // the tooltip's target
            var gridGo = new GameObject("Grid", typeof(RectTransform), typeof(RawImage), typeof(GridTiling));
            gridGo.layer = sheet.gameObject.layer;
            gridGo.transform.SetParent(sheet.transform, false);
            Stretch((RectTransform)gridGo.transform, 0, 0, 0, 0);
            var grid = gridGo.GetComponent<RawImage>();
            grid.texture = GridTexture;
            grid.raycastTarget = false;

            // the frame of the limits: room on the left for the height's label and at the bottom for the width's
            const float left = 30, bottom = 22, top = 16, right = 14;
            RectTransform frame = Plain(sheet.transform, "Frame");
            Stretch(frame, left, right, bottom, top);

            Image vAxis = Line(frame, "HeightAxis", new Vector2(0, 0), new Vector2(0, 1), 2, true);
            Image hAxis = Line(frame, "WidthAxis", new Vector2(0, 0), new Vector2(1, 0), 2, false);
            Image vHead = Arrow(frame, "HeightArrow", Sprites.Direction.Up, new Vector2(0, 1));
            Image hHead = Arrow(frame, "WidthArrow", Sprites.Direction.Right, new Vector2(1, 0));

            RectTransform boxRt = Plain(frame, "Item");
            Image boxFill = boxRt.gameObject.AddComponent<Image>();
            boxFill.raycastTarget = false;
            Image boxEdge = Overlay(boxRt.gameObject, "Edge", Sprites.Outline);
            boxEdge.type = Image.Type.Sliced;

            UIText hLabel = SheetText(sheet, "HeightLabel", new Vector2(0, 0.5f), TextAlignmentOptions.Left);
            UIText wLabel = SheetText(sheet, "WidthLabel", new Vector2(0.5f, 0), TextAlignmentOptions.Center);
            UIText mLabel = SheetText(sheet, "MassLabel", new Vector2(1, 1), TextAlignmentOptions.Right);

            EnvelopeHandle h = sheet.gameObject.AddComponent<EnvelopeHandle>();
            h.Model = model;
            Tooltips.Add(ground.gameObject, h.Describe);

            void Look(Theme th)
            {
                ground.sprite = Sprites.Rounded;
                ground.type = Image.Type.Sliced;
                ground.color = th.Blueprint;
                grid.color = new Color(1, 1, 1, 0.16f);
                vAxis.color = hAxis.color = vHead.color = hHead.color = Color.white;
                float arrow = Mathf.Round(th.FontSize * 0.9f);
                vHead.rectTransform.sizeDelta = hHead.rectTransform.sizeDelta = new Vector2(arrow, arrow);
                foreach (UIText l in new[] { hLabel, wLabel, mLabel })
                {
                    th.ApplyText(l.tmpText, Color.white);
                    l.tmpText.fontSize = Mathf.Round(th.FontSize * 0.8f);
                    l.tmpText.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
                }
                Draw(th);
            }

            void Draw(Theme th)
            {
                Headless.EnvelopeWords words = EnvelopeWords;
                hLabel.tmpText.text = words.Max + "\n" + Length(model.MaxHeight, model.HasHeightLimit, words);
                wLabel.tmpText.text = words.Max + " " + Length(model.MaxWidth, model.HasWidthLimit, words);
                hLabel.tmpText.color = model.TooTall ? th.Bad : Color.white;
                wLabel.tmpText.color = model.TooWide ? th.Bad : Color.white;
                string mass = model.HasMassLimit ? Number(model.MaxMass) + " " + words.Tonnes : "";
                if (model.HasMass && model.HasMassLimit) mass = Number(model.Mass) + " / " + mass;
                mLabel.tmpText.text = mass;
                mLabel.tmpText.color = model.TooHeavy ? th.Bad : Color.white;

                bool item = model.HasItem;
                if (boxRt.gameObject.activeSelf != item) boxRt.gameObject.SetActive(item);
                if (!item) return;
                float bw = (float)model.BoxWidth, bh = (float)model.BoxHeight;
                boxRt.anchorMin = new Vector2(0.5f - bw / 2, 0);
                boxRt.anchorMax = new Vector2(0.5f + bw / 2, bh);
                boxRt.offsetMin = boxRt.offsetMax = Vector2.zero;
                Color c = model.Fits ? Color.white : th.Bad;
                boxFill.color = Alpha(c, 0.28f);
                boxEdge.color = c;
            }

            Styled(sheet.gameObject, Look);
            GameObject go = sheet.gameObject;
            syncs.Add(() =>
            {
                if (!go.activeInHierarchy) return;
                if (model.Sync()) Draw(Th);
            });
            return h;
        }

        static string Number(double v) => v.ToString(v < 10 ? "0.#" : "0", System.Globalization.CultureInfo.InvariantCulture);

        static string Length(double v, bool limited, Headless.EnvelopeWords words) => limited ? Number(v) + " " + words.Metres : words.Unlimited;

        static RectTransform Plain(Transform parent, string name)
        {
            GameObject go = Child(parent, name);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform rt, float left, float right, float bottom, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        static Image Line(RectTransform frame, string name, Vector2 from, Vector2 to, float width, bool vertical)
        {
            GameObject go = Child(frame, name, typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.anchorMin = from;
            rt.anchorMax = to;
            rt.pivot = vertical ? new Vector2(0.5f, 0) : new Vector2(0, 0.5f);
            rt.sizeDelta = vertical ? new Vector2(width, 0) : new Vector2(0, width);
            rt.anchoredPosition = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        static Image Arrow(RectTransform frame, string name, Sprites.Direction d, Vector2 at)
        {
            GameObject go = Child(frame, name, typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = at;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = Sprites.Arrow(d);
            img.raycastTarget = false;
            return img;
        }

        // a text on the sheet anchored at a point of it, outside the layout
        static UIText SheetText(UIObject sheet, string name, Vector2 at, TextAlignmentOptions align)
        {
            UIText t = sheet.Add<UIText>(name);
            t.Finish();
            (t.gameObject.GetComponent<LayoutElement>() ?? t.gameObject.AddComponent<LayoutElement>()).ignoreLayout = true;
            RectTransform rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = at;
            rt.pivot = at;
            rt.sizeDelta = new Vector2(120, 32);
            rt.anchoredPosition = new Vector2(at.x == 0 ? 4 : at.x == 1 ? -4 : 0, at.y == 0 ? 2 : at.y == 1 ? -1 : 0);
            t.tmpText.enableWordWrapping = false;
            t.tmpText.alignment = align;
            t.tmpText.overflowMode = TextOverflowModes.Overflow;
            t.tmpText.raycastTarget = false;
            return t;
        }

        static Texture2D gridTexture;

        // a blueprint's grid cell: a faint line along its left and bottom edges, repeated over the sheet
        static Texture2D GridTexture
        {
            get
            {
                if (gridTexture != null) return gridTexture;
                const int n = 16;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    tex.SetPixel(x, y, new Color(1, 1, 1, x == 0 || y == 0 ? 1 : 0));
                tex.Apply(false, true);
                gridTexture = tex;
                return tex;
            }
        }

        /// <summary>Repeats the grid every 16 units, whatever the sheet's size (set when its size changes, not per frame).</summary>
        sealed class GridTiling : MonoBehaviour
        {
            void OnRectTransformDimensionsChange()
            {
                var img = GetComponent<RawImage>();
                if (img == null) return;
                Rect r = ((RectTransform)transform).rect;
                img.uvRect = new Rect(0, 0, r.width / 16f, r.height / 16f);
            }
        }
    }
}
