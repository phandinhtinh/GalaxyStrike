using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GalaxyStrike.UI
{
    public enum ToastKind
    {
        Info,
        Success,
        Warning,
        Error,
        LevelUp
    }

    /// <summary>
    /// Thông báo ngắn ("toast") hiện phía dưới màn hình rồi tự ẩn: không đủ năng lượng / Coin,
    /// mua thành công, lên cấp... Tự tạo một Canvas overlay riêng (sống qua các Scene), chạy bằng
    /// thời gian unscaled nên vẫn hiện khi game đang dừng. Tin trùng đang hiện chỉ được kéo dài
    /// thay vì xếp hàng lặp lại.
    /// </summary>
    public sealed class Toast : MonoBehaviour
    {
        private const float MaxTextWidth = 800f;
        private const string ArtFolder = "UI/Toast/";
        private const float IconSize = 76f;
        private const float PadLeft = 34f;      // mép trái khung -> icon
        private const float IconGap = 18f;      // icon -> chữ
        private const float PadRight = 50f;
        private const float PadVertical = 60f;
        private const float MinHeight = 116f;   // >= tổng viền 9-slice trên + dưới của khung
        private const float FadeIn = 0.18f;
        private const float FadeOut = 0.25f;
        private const int MaxQueued = 3;
        private const float MinVisibleWhenQueued = 0.7f;
        private const float ShopButtonWidth = 170f;
        private const float ShopButtonGap = 24f;

        /// <summary>Màn Home gán hàm mở tab Shop: toast thiếu tiền hiện nút SHOP khi có hàm này.</summary>
        public static System.Action OpenShop;

        private static Toast instance;

        private readonly Queue<(string message, ToastKind kind, float duration, bool shop)> queue =
            new Queue<(string, ToastKind, float, bool)>();

        private RectTransform panel;
        private Image background;
        private Outline outline;
        private Image icon;
        private Sprite fallbackSprite;
        private readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();
        private TextMeshProUGUI label;
        private CanvasGroup group;
        private string currentMessage;
        private float currentHoldUntil;
        private Coroutine routine;
        private Button shopButton;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
        }

        /// <summary>Hiện một thông báo. Gọi được từ bất kỳ Scene nào.</summary>
        public static void Show(string message, ToastKind kind = ToastKind.Info, float duration = 2.2f)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            Ensure().Enqueue(message, kind, Mathf.Max(0.8f, duration), false);
        }

        /// <summary>Báo thiếu tiền: còn thiếu bao nhiêu và chỗ kiếm thêm. Nút mua nên vẫn bấm được để hiện thông báo này.</summary>
        public static void NotEnough(bool gems, int need, int have, string what = null)
        {
            string unit = gems ? "gems" : "coins";
            string head = string.IsNullOrEmpty(what) ? $"Need {need:N0} {unit}" : $"{what} costs {need:N0} {unit}";
            bool shop = OpenShop != null;
            string tail = shop ? $"Tap SHOP to get more {unit}." : $"Get more {unit} in the Shop.";
            Ensure().Enqueue($"Not enough {unit}! {head}, you have {have:N0}. {tail}", ToastKind.Warning, shop ? 3.5f : 2.8f, shop);
        }

        private static Toast Ensure()
        {
            if (instance != null)
                return instance;

            var go = new GameObject("[Toast]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<Toast>();
            instance.Build();
            return instance;
        }

        private void Enqueue(string message, ToastKind kind, float duration, bool shop)
        {
            // Đang hiện đúng tin này -> chỉ kéo dài, không lặp lại.
            if (routine != null && message == currentMessage)
            {
                currentHoldUntil = Time.unscaledTime + duration;
                return;
            }

            foreach (var queued in queue)
            {
                if (queued.message == message)
                    return;
            }

            if (queue.Count >= MaxQueued)
                queue.Dequeue();
            queue.Enqueue((message, kind, duration, shop));

            if (routine == null)
                routine = StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            while (queue.Count > 0)
            {
                var (message, kind, duration, shop) = queue.Dequeue();
                Apply(message, kind, shop);
                currentMessage = message;
                currentHoldUntil = Time.unscaledTime + FadeIn + duration;

                if (kind == ToastKind.Warning || kind == ToastKind.Error || kind == ToastKind.LevelUp)
                    Haptics.Light();
                if (kind == ToastKind.Warning || kind == ToastKind.Error)
                    AudioManager.Play(SfxCue.Denied);

                for (float t = 0f; t < FadeIn; t += Time.unscaledDeltaTime)
                {
                    float k = t / FadeIn;
                    group.alpha = k;
                    panel.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, 1f - (1f - k) * (1f - k));
                    yield return null;
                }
                group.alpha = 1f;
                panel.localScale = Vector3.one;

                // Có tin mới đang chờ (người chơi bấm liên tiếp) -> chỉ giữ tin hiện tại đủ để đọc lướt
                // rồi nhường chỗ, tránh tin mới phải đợi hết vài giây mới hiện.
                float shownAt = Time.unscaledTime;
                while (Time.unscaledTime < currentHoldUntil &&
                       !(queue.Count > 0 && Time.unscaledTime >= shownAt + MinVisibleWhenQueued))
                    yield return null;

                for (float t = 0f; t < FadeOut; t += Time.unscaledDeltaTime)
                {
                    group.alpha = 1f - t / FadeOut;
                    yield return null;
                }
                group.alpha = 0f;
                group.blocksRaycasts = group.interactable = false;
            }

            currentMessage = null;
            routine = null;
        }

        private void Apply(string message, ToastKind kind, bool shop)
        {
            Color accent;
            string panelName;
            switch (kind)
            {
                case ToastKind.Success: accent = new Color(0.35f, 1f, 0.55f); panelName = "Success"; break;
                case ToastKind.LevelUp: accent = new Color(1f, 0.86f, 0.3f); panelName = "Success"; break;
                case ToastKind.Warning: accent = new Color(1f, 0.78f, 0.25f); panelName = "Warning"; break;
                case ToastKind.Error: accent = new Color(1f, 0.38f, 0.38f); panelName = "Error"; break;
                default: accent = new Color(0.35f, 0.88f, 1f); panelName = "Info"; break;
            }

            // Khung + icon vẽ sẵn (Resources/UI/Toast). Thiếu ảnh thì quay về khung bo góc sinh bằng code.
            Sprite panelSprite = LoadArt("Panel_" + panelName);
            if (panelSprite != null)
            {
                background.sprite = panelSprite;
                background.color = Color.white;
                outline.enabled = false;
            }
            else
            {
                background.sprite = fallbackSprite;
                background.color = new Color(0.03f, 0.09f, 0.22f, 0.94f);
                outline.enabled = true;
                outline.effectColor = accent;
            }

            Sprite iconSprite = LoadArt("Icon_" + kind);
            icon.sprite = iconSprite;
            icon.gameObject.SetActive(iconSprite != null);
            float iconSpace = iconSprite != null ? IconSize + IconGap : 0f;

            label.color = kind == ToastKind.LevelUp ? Color.Lerp(Color.white, accent, 0.45f) : Color.white;
            label.text = message;

            Vector2 size = label.GetPreferredValues(message, MaxTextWidth, 0f);
            size.x = Mathf.Min(size.x, MaxTextWidth);
            label.rectTransform.sizeDelta = size;

            shopButton.gameObject.SetActive(shop);
            group.blocksRaycasts = group.interactable = shop; // chỉ chặn bấm khi có nút
            float shopSpace = shop ? ShopButtonGap + ShopButtonWidth : 0f;
            float width = PadLeft + iconSpace + size.x + shopSpace + PadRight;
            float height = Mathf.Max(MinHeight, size.y + PadVertical);
            panel.sizeDelta = new Vector2(width, height);

            // Chữ nằm giữa phần còn lại bên phải icon.
            float textCenter = PadLeft + iconSpace + size.x * 0.5f - width * 0.5f;
            label.rectTransform.anchoredPosition = new Vector2(textCenter, 0f);
            icon.rectTransform.anchoredPosition = new Vector2(PadLeft + IconSize * 0.5f - width * 0.5f, 0f);
            shopButton.image.rectTransform.anchoredPosition = new Vector2(width * 0.5f - PadRight - ShopButtonWidth * 0.5f, 0f);
        }

        private Sprite LoadArt(string name)
        {
            if (!art.TryGetValue(name, out Sprite sprite))
            {
                sprite = Resources.Load<Sprite>(ArtFolder + name);
                art[name] = sprite;
            }
            return sprite;
        }

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            panel = new GameObject("Toast_Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<RectTransform>();
            panel.SetParent(transform, false);
            // Ngay trên thanh điều hướng dưới, dưới hàng nút Campaign/Challenge của Home.
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.17f);
            panel.pivot = new Vector2(0.5f, 0.5f);

            background = panel.GetComponent<Image>();
            fallbackSprite = CreateRoundedSprite();
            background.sprite = fallbackSprite;
            background.type = Image.Type.Sliced;
            background.color = new Color(0.03f, 0.09f, 0.22f, 0.94f);
            background.raycastTarget = false;
            outline = panel.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(3f, -3f);

            group = panel.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            icon = new GameObject("Toast_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
            icon.rectTransform.SetParent(panel, false);
            icon.rectTransform.sizeDelta = new Vector2(IconSize, IconSize);
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            label = new GameObject("Toast_Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(panel, false);
            label.fontSize = 38f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;

            shopButton = new GameObject("Toast_Shop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button)).GetComponent<Button>();
            shopButton.image.rectTransform.SetParent(panel, false);
            shopButton.image.rectTransform.sizeDelta = new Vector2(ShopButtonWidth, 84f);
            shopButton.image.sprite = fallbackSprite;
            shopButton.image.type = Image.Type.Sliced;
            shopButton.image.color = new Color(1f, 0.72f, 0.12f);
            var shopLabel = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            shopLabel.rectTransform.SetParent(shopButton.transform, false);
            shopLabel.rectTransform.anchorMin = Vector2.zero;
            shopLabel.rectTransform.anchorMax = Vector2.one;
            shopLabel.rectTransform.offsetMin = shopLabel.rectTransform.offsetMax = Vector2.zero;
            shopLabel.text = "SHOP";
            shopLabel.fontSize = 38f;
            shopLabel.fontStyle = FontStyles.Bold;
            shopLabel.alignment = TextAlignmentOptions.Center;
            shopLabel.color = new Color(0.25f, 0.1f, 0f);
            shopLabel.raycastTarget = false;
            shopButton.onClick.AddListener(() =>
            {
                currentHoldUntil = 0f; // ẩn toast ngay
                OpenShop?.Invoke();
            });
            shopButton.gameObject.SetActive(false);
        }

        /// <summary>Sprite bo góc 9-slice sinh bằng code (không phụ thuộc asset UI mặc định của Editor).</summary>
        private static Sprite CreateRoundedSprite()
        {
            const int size = 64;
            const float radius = 26f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                    float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius + 2, radius + 2, radius + 2, radius + 2));
        }
    }
}
