using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GalaxyStrike.Ads
{
    /// <summary>
    /// Hộp thoại hỏi người chơi có cho phép quảng cáo cá nhân hoá không (GDPR consent / CCPA opt-out).
    /// Dựng hoàn toàn bằng code trên Canvas riêng (luôn nằm trên cùng), không cần author trong Scene.
    /// Dùng lại được từ Settings để người chơi đổi ý.
    /// </summary>
    public sealed class AdsConsentPrompt : MonoBehaviour
    {
        private static AdsConsentPrompt current;
        private Action<bool> onChoice;

        /// <summary>Hiện hộp thoại; <paramref name="onDecided"/> nhận true = đồng ý quảng cáo cá nhân hoá.</summary>
        public static void Show(Action<bool> onDecided)
        {
            if (current != null)
                return;

            current = Build();
            current.onChoice = onDecided;
        }

        private void OnDestroy()
        {
            if (current == this)
                current = null;
        }

        private void Choose(bool granted)
        {
            Action<bool> callback = onChoice;
            onChoice = null;
            Destroy(gameObject);
            callback?.Invoke(granted);
        }

        // =====================================================================
        // DỰNG UI
        // =====================================================================
        private static AdsConsentPrompt Build()
        {
            var canvasGo = new GameObject("AdsConsent_Canvas",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(canvasGo);

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            AdsConsentPrompt prompt = canvasGo.AddComponent<AdsConsentPrompt>();

            RectTransform root = (RectTransform)canvasGo.transform;
            Image dimmer = CreateRect(root, "Dimmer", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            dimmer.color = new Color(0f, 0f, 0f, 0.78f);

            RectTransform box = CreateRect(root, "Box", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 980f));
            Image boxImage = box.gameObject.AddComponent<Image>();
            boxImage.color = new Color(0.06f, 0.10f, 0.18f, 0.97f);
            Outline outline = box.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.2f, 0.65f, 1f, 0.9f);
            outline.effectDistance = new Vector2(4f, -4f);

            CreateLabel(box, "Title", "YOUR PRIVACY", 56f, FontStyles.Bold, new Vector2(0f, 390f), new Vector2(820f, 90f), Color.white);
            CreateLabel(box, "Body",
                "Galaxy Strike shows optional reward ads, for example \"watch an ad to revive\".\n\n" +
                "Can our ad partners use your device's advertising ID to show ads that match your interests? " +
                "If you say no, you will still see ads, but they will not be personalized.\n\n" +
                "You can change this any time in Settings.",
                32f, FontStyles.Normal, new Vector2(0f, 110f), new Vector2(800f, 420f), new Color(0.82f, 0.88f, 0.95f, 1f));

            Button allow = CreateButton(box, "Button_Allow", "ALLOW PERSONALIZED ADS", new Vector2(0f, -200f), new Color(0.10f, 0.55f, 0.95f, 1f));
            Button deny = CreateButton(box, "Button_Deny", "NON-PERSONALIZED ONLY", new Vector2(0f, -320f), new Color(0.28f, 0.31f, 0.36f, 1f));

            TextMeshProUGUI link = CreateLabel(box, "PrivacyLink", "<u>Privacy Policy</u>", 30f, FontStyles.Normal,
                new Vector2(0f, -425f), new Vector2(500f, 60f), new Color(0.55f, 0.85f, 1f, 1f));
            link.raycastTarget = true;
            Button linkButton = link.gameObject.AddComponent<Button>();
            linkButton.transition = Selectable.Transition.None;
            linkButton.onClick.AddListener(() => Application.OpenURL(GalaxyStrike.UI.SettingsPanelUI.PrivacyPolicyUrl));

            allow.onClick.AddListener(() => prompt.Choose(true));
            deny.onClick.AddListener(() => prompt.Choose(false));

            return prompt;
        }

        private static RectTransform CreateRect(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static TextMeshProUGUI CreateLabel(RectTransform parent, string name, string text, float fontSize,
            FontStyles style, Vector2 position, Vector2 size, Color color)
        {
            RectTransform rect = CreateRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = fontSize;
            label.fontStyle = style;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = true;
            label.raycastTarget = false;
            return label;
        }

        private static Button CreateButton(RectTransform parent, string name, string text, Vector2 position, Color color)
        {
            RectTransform rect = CreateRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(760f, 96f));
            Image background = rect.gameObject.AddComponent<Image>();
            background.color = color;

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;

            TextMeshProUGUI label = CreateLabel(rect, "Label", text, 34f, FontStyles.Bold, Vector2.zero, new Vector2(720f, 90f), Color.white);
            label.raycastTarget = false;
            return button;
        }
    }
}
