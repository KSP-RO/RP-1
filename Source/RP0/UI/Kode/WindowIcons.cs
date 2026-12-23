using System;
using UnityEngine;

namespace RP0.Views
{
    /// <summary>The icons of the title bar buttons: white shapes drawn in code, tinted by the button.</summary>
    internal static class WindowIcons
    {
        private const int Pixels = 64;

        private static Sprite _vessel, _spaceCenter, _crew, _budget, _settings, _expand, _compact;

        // a sprite destroyed by Unity is made again
        /// <summary>A rocket.</summary>
        public static Sprite Vessel => _vessel != null ? _vessel : _vessel = Make(Rocket);

        /// <summary>A tall building next to a low one.</summary>
        public static Sprite SpaceCenter => _spaceCenter != null ? _spaceCenter : _spaceCenter = Make(Buildings);

        /// <summary>A person.</summary>
        public static Sprite Crew => _crew != null ? _crew : _crew = Make(Person);

        /// <summary>The symbol of KSP's funds.</summary>
        public static Sprite Budget => _budget != null ? _budget : _budget = Make(Funds);

        /// <summary>A gear.</summary>
        public static Sprite Settings => _settings != null ? _settings : _settings = Make(Gear);

        /// <summary>Two chevrons pointing away from each other.</summary>
        public static Sprite Expand => _expand != null ? _expand : _expand = Make(p => Chevrons(p, 0.43f, 0.18f));

        /// <summary>Two chevrons pointing at each other.</summary>
        public static Sprite Compact => _compact != null ? _compact : _compact = Make(p => Chevrons(p, 0.18f, 0.43f));

        // The shapes: the distance of a point to the shape's edge, negative inside. The square is 1 x 1, y goes up.

        private static float Rocket(Vector2 p)
        {
            p.x = Mathf.Abs(p.x - 0.5f);
            // two discs of which the overlap is pointed at both ends, cut off at the bottom
            float body = Mathf.Max((p - new Vector2(-0.434f, 0.54f)).magnitude - 0.624f, 0.2f - p.y);
            float fin = Triangle(p, new Vector2(0.10f, 0.20f), new Vector2(0.36f, 0.04f), new Vector2(0.14f, 0.54f));
            float window = Disc(p, 0, 0.62f, 0.085f);
            return Mathf.Max(Mathf.Min(body, fin), -window);
        }

        private static float Buildings(Vector2 p)
        {
            float tall = Mathf.Max(Box(p, 0.08f, 0.08f, 0.52f, 0.94f), -Mathf.Min(Box(p, 0.21f, 0.64f, 0.39f, 0.76f), Box(p, 0.21f, 0.38f, 0.39f, 0.50f)));
            float low = Box(p, 0.62f, 0.08f, 0.94f, 0.54f);
            return Mathf.Min(tall, low);
        }

        private static float Person(Vector2 p)
        {
            float head = Disc(p, 0.5f, 0.73f, 0.21f);
            float shoulders = Mathf.Max(Disc(p, 0.5f, 0.06f, 0.40f), 0.06f - p.y);
            return Mathf.Min(head, shoulders);
        }

        private static float Funds(Vector2 p)
        {
            const float width = 0.13f;
            float root = Mathf.Min(Line(p, 0.07f, 0.50f, 0.20f, 0.50f, width), Line(p, 0.20f, 0.50f, 0.34f, 0.10f, width));
            root = Mathf.Min(root, Line(p, 0.34f, 0.10f, 0.50f, 0.90f, width));
            float bars = Mathf.Min(Line(p, 0.50f, 0.90f, 0.93f, 0.90f, width), Line(p, 0.46f, 0.56f, 0.82f, 0.56f, width));
            return Mathf.Min(root, bars);
        }

        private static float Gear(Vector2 p)
        {
            p -= new Vector2(0.5f, 0.5f);
            float r = p.magnitude;
            // the angle from the middle of the closest of the eight teeth
            const float step = Mathf.PI / 4;
            float angle = Mathf.Atan2(p.y, p.x);
            angle -= Mathf.Round(angle / step) * step;
            float tooth = Box(new Vector2(r * Mathf.Cos(angle), r * Mathf.Sin(angle)), 0.2f, -0.085f, 0.47f, 0.085f);
            return Mathf.Max(Mathf.Min(r - 0.34f, tooth), 0.15f - r);
        }

        private static float Chevrons(Vector2 p, float point, float ends)
        {
            const float width = 0.14f;
            // the left and right halves and the top and bottom halves mirror each other
            p = new Vector2(Mathf.Abs(p.x - 0.5f), Mathf.Abs(p.y - 0.5f));
            return Line(p, point, 0, ends, 0.28f, width);
        }

        private static float Disc(Vector2 p, float x, float y, float radius) => (p - new Vector2(x, y)).magnitude - radius;

        private static float Box(Vector2 p, float left, float bottom, float right, float top) =>
            Mathf.Max(Mathf.Max(left - p.x, p.x - right), Mathf.Max(bottom - p.y, p.y - top));

        private static float Line(Vector2 p, float ax, float ay, float bx, float by, float width)
        {
            var a = new Vector2(ax, ay);
            Vector2 ab = new Vector2(bx, by) - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude - width / 2;
        }

        // the corners go counter-clockwise
        private static float Triangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c) => Mathf.Max(Edge(p, a, b), Mathf.Max(Edge(p, b, c), Edge(p, c, a)));

        private static float Edge(Vector2 p, Vector2 from, Vector2 to)
        {
            Vector2 e = (to - from).normalized;
            return Vector2.Dot(p - from, new Vector2(e.y, -e.x));
        }

        private static Sprite Make(Func<Vector2, float> distance)
        {
            // the icons are shown a few times smaller than they are drawn, which needs mipmaps to stay smooth
            var texture = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var pixels = new Color32[Pixels * Pixels];
            for (int y = 0; y < Pixels; y++)
            {
                for (int x = 0; x < Pixels; x++)
                {
                    float d = distance(new Vector2((x + 0.5f) / Pixels, (y + 0.5f) / Pixels));
                    pixels[y * Pixels + x] = new Color(1, 1, 1, Mathf.Clamp01(0.5f - d * Pixels));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return Sprite.Create(texture, new Rect(0, 0, Pixels, Pixels), new Vector2(0.5f, 0.5f), 100);
        }
    }
}
