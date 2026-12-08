using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GalaxyStrike.UI
{
    /// <summary>
    /// Hình minh hoạ "kho còn trống" (thùng hàng mở + drone) đặt ở đáy vùng danh sách khi các ô vật phẩm
    /// chỉ chiếm phần trên, để khoảng trống lớn phía dưới không trông như lỗi. Tự ẩn khi không đủ chỗ.
    /// </summary>
    public static class EmptyStateArt
    {
        private const string SpritePath = "UI/EmptyState/EmptyCargo";
        private const string ObjectName = "Filler_Art";
        private const float MinFreeHeight = 330f;   // chỗ trống tối thiểu để hiện hình + dòng gợi ý
        private const float MaxArtHeight = 300f;
        private const float HintHeight = 70f;

        /// <summary>
        /// Cập nhật hình ở đáy <paramref name="viewport"/> theo chiều cao đang dùng của <paramref name="content"/>.
        /// <paramref name="hint"/> rỗng thì chỉ hiện hình.
        /// </summary>
        public static void Refresh(RectTransform viewport, RectTransform content, bool show, string hint, TMP_FontAsset font,
            float bottomPadding = 0f)
        {
            if (viewport == null || content == null)
                return;

            Transform existing = viewport.Find(ObjectName);
            float free = 0f;
            if (show)
                free = viewport.rect.height - bottomPadding - UsedHeight(viewport, content);
            if (!show || free < MinFreeHeight)
            {
                if (existing != null) existing.gameObject.SetActive(false);
                return;
            }

            RectTransform root = existing != null ? (RectTransform)existing : Build(viewport, font);
            if (root == null)
                return;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            root.anchoredPosition = new Vector2(0f, bottomPadding);

            bool hasHint = !string.IsNullOrEmpty(hint);
            TMP_Text label = root.GetComponentInChildren<TMP_Text>(true);
            label.gameObject.SetActive(hasHint);
            if (hasHint) label.text = hint;

            float artHeight = Mathf.Min(MaxArtHeight, free - (hasHint ? HintHeight : 0f) - 40f);
            var art = (RectTransform)root.Find("Art");
            art.anchoredPosition = new Vector2(0f, (hasHint ? HintHeight : 0f) + 10f);
            art.sizeDelta = new Vector2(artHeight * 1.3f, artHeight);
        }

        /// <summary>
        /// Chiều cao các ô đang hiện, tính từ thông số GridLayoutGroup (không dùng LayoutUtility vì bảng
        /// thường được làm mới khi còn ẩn, lúc đó layout trả về 0).
        /// </summary>
        private static float UsedHeight(RectTransform viewport, RectTransform content)
        {
            int count = 0;
            foreach (Transform child in content)
                if (child.gameObject.activeSelf) count++;
            if (count == 0) return 0f;

            var grid = content.GetComponent<GridLayoutGroup>();
            if (grid == null) return LayoutUtility.GetPreferredHeight(content);

            int columns = grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount
                ? grid.constraintCount
                : Mathf.Max(1, Mathf.FloorToInt((viewport.rect.width - grid.padding.horizontal + grid.spacing.x) / (grid.cellSize.x + grid.spacing.x)));
            int rows = Mathf.CeilToInt(count / (float)Mathf.Max(1, columns));
            return grid.padding.vertical + rows * grid.cellSize.y + (rows - 1) * grid.spacing.y;
        }

        private static RectTransform Build(RectTransform viewport, TMP_FontAsset font)
        {
            Sprite sprite = Resources.Load<Sprite>(SpritePath);
            if (sprite == null)
                return null;

            var root = new GameObject(ObjectName, typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(viewport, false);
            root.anchorMin = new Vector2(0f, 0f);
            root.anchorMax = new Vector2(1f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.offsetMin = root.offsetMax = Vector2.zero;
            root.sizeDelta = new Vector2(0f, MaxArtHeight + HintHeight + 20f);

            var art = new GameObject("Art", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<RectTransform>();
            art.SetParent(root, false);
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0.5f, 0f);
            Image image = art.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.color = new Color(1f, 1f, 1f, 0.9f);

            var label = new GameObject("Hint", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            RectTransform labelRect = label.rectTransform;
            labelRect.SetParent(root, false);
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 0f);
            labelRect.pivot = new Vector2(0.5f, 0f);
            labelRect.offsetMin = new Vector2(30f, 0f);
            labelRect.offsetMax = new Vector2(-30f, 0f);
            labelRect.sizeDelta = new Vector2(labelRect.sizeDelta.x, HintHeight);
            labelRect.anchoredPosition = new Vector2(0f, 6f);
            if (font != null) label.font = font;
            label.fontSize = 30f;
            label.enableAutoSizing = true;
            label.fontSizeMin = 20f;
            label.fontSizeMax = 30f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0.6f, 0.75f, 0.95f, 1f);
            label.raycastTarget = false;
            return root;
        }
    }
}
