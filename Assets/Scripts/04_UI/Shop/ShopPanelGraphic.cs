using UnityEngine;
using UnityEngine.UI;

namespace GalaxyStrike.UI.Shop
{
    /// <summary>Resolution-independent 2D-cartoon frame for the store UI: drop shadow, thick navy outline,
    /// accent rim, gradient fill and a glossy top band.</summary>
    [AddComponentMenu("Galaxy Strike/UI/Shop Panel Graphic")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ShopPanelGraphic : MaskableGraphic
    {
        public Color topColor = new Color32(16, 39, 83, 250);
        public Color bottomColor = new Color32(3, 15, 41, 250);
        public Color borderColor = new Color32(0, 190, 255, 255);
        public Color outlineColor = new Color32(10, 16, 46, 255);
        public float cornerCut = 20f;
        public float borderWidth = 2f;
        /// <summary>Kept for old data; now drives the drop-shadow depth.</summary>
        public float glowWidth = 7f;

        private const int CornerSegments = 6;

        private float OutlineWidth => Mathf.Max(3f, borderWidth * 1.6f);
        private float RimWidth => Mathf.Max(2f, borderWidth * 2.2f);

        /// <summary>Distance from the edge to the fill; art placed inside the frame should inset by this.</summary>
        public float ContentInset => OutlineWidth + RimWidth;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float small = Mathf.Min(r.width, r.height);
            float radius = Mathf.Min(cornerCut, small * 0.5f);
            float outline = Mathf.Min(OutlineWidth, small * 0.2f);
            float rim = Mathf.Min(RimWidth, small * 0.12f);
            Color dark = outlineColor;

            if (glowWidth > 0)
            {
                float depth = Mathf.Min(glowWidth * 0.8f, small * 0.12f);
                Rect shadow = new Rect(r.x, r.y - depth, r.width, r.height);
                Fill(vh, RoundRect(shadow, radius), new Color(dark.r, dark.g, dark.b, dark.a * 0.55f));
            }

            Vector2[] outer = RoundRect(r, radius);
            Vector2[] mid = RoundRect(Inset(r, outline), radius - outline);
            Vector2[] inner = RoundRect(Inset(r, outline + rim), radius - outline - rim);
            Ring(vh, outer, mid, dark, dark);
            Ring(vh, mid, inner, borderColor, borderColor); // one flat colour reads cleaner than a gradient

            Rect body = Inset(r, outline + rim);
            int start = vh.currentVertCount;
            Add(vh, body.center, Color.Lerp(bottomColor, topColor, 0.5f));
            foreach (Vector2 p in inner)
                Add(vh, p, Color.Lerp(bottomColor, topColor, Mathf.InverseLerp(body.yMin, body.yMax, p.y)));
            for (int i = 0; i < inner.Length; i++) vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % inner.Length);

            // Glossy top band: a lighter rounded strip across the upper part of the body.
            float pad = Mathf.Min(body.height * 0.08f, 8f);
            Rect gloss = new Rect(body.x + pad, body.yMax - body.height * 0.42f, body.width - pad * 2, body.height * 0.42f - pad);
            // Only on buttons/badges: on big cards the band reads as a grey stripe.
            if (r.height <= 90f && gloss.height > 2 && gloss.width > 2)
                Fill(vh, RoundRect(gloss, Mathf.Max(0, radius - outline - rim - pad)), new Color(1f, 1f, 1f, 0.1f));
        }

        private static Rect Inset(Rect r, float d) => new Rect(r.x + d, r.y + d, Mathf.Max(1, r.width - 2 * d), Mathf.Max(1, r.height - 2 * d));

        private static Vector2[] RoundRect(Rect r, float radius)
        {
            radius = Mathf.Clamp(radius, 0, Mathf.Min(r.width, r.height) * 0.5f);
            var points = new Vector2[4 * (CornerSegments + 1)];
            Vector2[] centers = {
                new Vector2(r.xMax - radius, r.yMax - radius), new Vector2(r.xMax - radius, r.yMin + radius),
                new Vector2(r.xMin + radius, r.yMin + radius), new Vector2(r.xMin + radius, r.yMax - radius) };
            int n = 0;
            for (int c = 0; c < 4; c++)
                for (int s = 0; s <= CornerSegments; s++)
                {
                    float a = (90f - c * 90f - s * 90f / CornerSegments) * Mathf.Deg2Rad;
                    points[n++] = centers[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                }
            return points;
        }

        private void Add(VertexHelper vh, Vector2 p, Color tint) => vh.AddVert(p, tint * color, Vector2.zero);

        private void Fill(VertexHelper vh, Vector2[] poly, Color tint)
        {
            int start = vh.currentVertCount;
            foreach (Vector2 p in poly) Add(vh, p, tint);
            for (int i = 1; i < poly.Length - 1; i++) vh.AddTriangle(start, start + i, start + i + 1);
        }

        private void Ring(VertexHelper vh, Vector2[] a, Vector2[] b, Color ca, Color cb)
        {
            int start = vh.currentVertCount;
            int count = a.Length;
            for (int i = 0; i < count; i++) { Add(vh, a[i], ca); Add(vh, b[i], cb); }
            for (int i = 0; i < count; i++)
            {
                int n = (i + 1) % count;
                vh.AddTriangle(start + i * 2, start + n * 2, start + i * 2 + 1);
                vh.AddTriangle(start + n * 2, start + n * 2 + 1, start + i * 2 + 1);
            }
        }
    }
}
