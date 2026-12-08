using System.Collections;
using System.Collections.Generic;
using System.Text;
using GalaxyStrike.Data;
using GalaxyStrike.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GalaxyStrike.UI.Shop
{
    /// <summary>
    /// Mục Loot Box trong Shop: thẻ mua từng loại rương (ShopManager đặt vào grid) và màn mở rương
    /// toàn màn hình có rung, hạt và âm thanh. Ảnh rương lấy từ <see cref="LootBoxArtSO"/>.
    /// </summary>
    public sealed class LootBoxUIController : MonoBehaviour
    {
        private static readonly Color CardColor = new Color(0.04f, 0.08f, 0.2f, 0.97f);
        private static readonly Color FreeColor = new Color(0.2f, 0.85f, 0.35f);
        private static readonly Color LockedColor = new Color(0.3f, 0.34f, 0.42f);
        private static readonly Color[] TierColors =
        {
            new Color(0.3f, 0.85f, 1f), new Color(0.78f, 0.4f, 1f), new Color(1f, 0.72f, 0.15f)
        };

        private readonly List<Button> buyButtons = new List<Button>(3);
        private readonly List<TextMeshProUGUI> buyLabels = new List<TextMeshProUGUI>(3);
        private readonly List<ShopPanelGraphic> buyFrames = new List<ShopPanelGraphic>(3);
        private LootBoxArtSO art;
        private RectTransform overlay;
        private Image glow;
        private Image crate;
        private TextMeshProUGUI resultText;
        private Button collectButton;
        private UIInteractionParticles sparks;
        private bool opening;
        private float nextRefresh;

        private void Awake()
        {
            art = LootBoxArtSO.Load();
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextRefresh && buyButtons.Count > 0 && buyButtons[0] != null &&
                buyButtons[0].gameObject.activeInHierarchy)
                RefreshCards();

            if (overlay != null && overlay.gameObject.activeSelf && !opening && glow != null)
                glow.rectTransform.Rotate(0f, 0f, -30f * Time.unscaledDeltaTime);
        }

        // ---------------------------------------------------------------------
        // Thẻ trong Shop
        // ---------------------------------------------------------------------

        /// <summary>Tạo thẻ cho mọi loại rương vào <paramref name="grid"/> (thẻ cũ do ShopManager xoá).</summary>
        public void BuildCards(Transform grid, Sprite cardSprite)
        {
            buyButtons.Clear();
            buyLabels.Clear();
            buyFrames.Clear();
            for (int i = 0; i < LootBoxCatalog.Boxes.Count; i++)
                BuildCard(grid, i, cardSprite);
            RefreshCards();
        }

        private void BuildCard(Transform grid, int index, Sprite cardSprite)
        {
            LootBoxCatalog.Box box = LootBoxCatalog.Boxes[index];
            Image card = AddImage(grid, "LootBox_" + index, cardSprite != null ? Color.white : CardColor);
            card.sprite = cardSprite;
            card.type = cardSprite != null && cardSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            if (cardSprite == null)
            {
                card.color = Color.clear; // the cartoon frame below draws the card
                ShopPanelGraphic frame = Frame(card.transform, TierColors[index], 24f);
                frame.glowWidth = 5f;
                frame.topColor = Color.Lerp(new Color32(16, 39, 83, 250), TierColors[index], 0.18f);
                Sprite backdrop = art != null ? art.GetCardBackground(index) : null;
                if (backdrop != null)
                {
                    Image bg = AddImage(card.transform, "Card_Bg", Color.white);
                    bg.sprite = backdrop;
                    bg.rectTransform.SetSiblingIndex(1); // above the frame, below crate and texts
                    Anchor(bg.rectTransform, Vector2.zero, Vector2.one);
                    bg.rectTransform.offsetMin = Vector2.one * frame.ContentInset;
                    bg.rectTransform.offsetMax = -Vector2.one * frame.ContentInset;
                }
            }

            Image icon = AddImage(card.transform, "Crate_Art", Color.white);
            Anchor(icon.rectTransform, new Vector2(0.1f, 0.41f), new Vector2(0.9f, 0.95f)); // chừa khe cho tên rương bên dưới
            SetSprite(icon, art != null ? art.Get(index, false) : null, index);

            // White with a dark outline: the tier colour already fills the card backdrop.
            TextMeshProUGUI title = Text(card.transform, box.Name, 34f, Color.white);
            title.outlineWidth = 0.28f;
            title.outlineColor = new Color32(10, 16, 46, 255);
            title.enableAutoSizing = true;
            title.fontSizeMin = 18f;
            title.fontSizeMax = 34f;
            Anchor(title.rectTransform, new Vector2(0.04f, 0.27f), new Vector2(0.96f, 0.38f));

            Button buy = AddButton(card.transform, "Open_Button", TierColors[index]);
            Anchor(buy.image.rectTransform, new Vector2(0.08f, 0.04f), new Vector2(0.92f, 0.25f));
            buy.image.color = Color.clear; // keeps the hit area; the frame shows the state colour
            ShopPanelGraphic buyFrame = Frame(buy.transform, Color.white, 18f);
            buyFrame.borderWidth = 3f;
            buyFrame.glowWidth = 5f;
            buyFrames.Add(buyFrame);
            TextMeshProUGUI label = Text(buy.transform, "", 30f, Color.white);
            label.enableAutoSizing = true;
            label.fontSizeMin = 14f;
            label.fontSizeMax = 30f;
            Anchor(label.rectTransform, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.96f));
            buy.onClick.AddListener(() => OnBuy(index));

            buyButtons.Add(buy);
            buyLabels.Add(label);
        }

        public void RefreshCards()
        {
            nextRefresh = Time.unscaledTime + 1f;
            SaveManager save = SaveManager.Instance;
            for (int i = 0; i < buyButtons.Count; i++)
            {
                if (buyButtons[i] == null)
                    continue;

                LootBoxCatalog.Box box = LootBoxCatalog.Boxes[i];
                bool hasFree = i == LootBoxCatalog.FreeBoxIndex;
                bool free = hasFree && save.LootBoxFreeSecondsLeft == 0;
                bool gem = box.Currency == CurrencyType.Gem;
                bool affordable = free || (gem ? save.Gems : save.Coins) >= box.Price;

                string text = free ? "FREE" : $"{box.Price:N0} {(gem ? "GEMS" : "COINS")}";
                if (hasFree && !free)
                {
                    long s = save.LootBoxFreeSecondsLeft;
                    text += $"\n<size=65%>Free in {s / 3600}:{s / 60 % 60:00}:{s % 60:00}</size>";
                }
                buyLabels[i].text = text;
                buyButtons[i].interactable = !opening; // thiếu tiền vẫn bấm được -> toast báo thiếu bao nhiêu
                Color state = affordable ? (free ? FreeColor : TierColors[i]) : LockedColor;
                buyFrames[i].topColor = Color.Lerp(state, Color.white, 0.15f);
                buyFrames[i].bottomColor = state * new Color(0.8f, 0.8f, 0.8f, 1f);
                buyFrames[i].borderColor = Color.Lerp(state, Color.white, 0.45f);
                buyFrames[i].SetVerticesDirty();
            }
        }

        private void OnBuy(int index)
        {
            if (opening)
                return;

            SaveManager save = SaveManager.Instance;
            bool useFree = index == LootBoxCatalog.FreeBoxIndex && save.LootBoxFreeSecondsLeft == 0;
            if (!save.TryOpenLootBox(index, useFree, Random.value, Random.value, out LootBoxCatalog.Reward reward, out GearItem gear))
            {
                LootBoxCatalog.Box box = LootBoxCatalog.Boxes[index];
                bool gem = box.Currency == CurrencyType.Gem;
                Toast.NotEnough(gem, box.Price, gem ? save.Gems : save.Coins, box.Name);
                RefreshCards();
                return;
            }

            if (overlay == null)
                BuildOverlay();
            StartCoroutine(PlayOpen(index, reward, gear));
        }

        // ---------------------------------------------------------------------
        // Màn mở rương
        // ---------------------------------------------------------------------

        private IEnumerator PlayOpen(int index, LootBoxCatalog.Reward reward, GearItem gear)
        {
            opening = true;
            RefreshCards();
            overlay.gameObject.SetActive(true);
            overlay.SetAsLastSibling();
            collectButton.gameObject.SetActive(false);
            resultText.text = LootBoxCatalog.Boxes[index].Name;
            resultText.color = TierColors[index];
            glow.color = new Color(TierColors[index].r, TierColors[index].g, TierColors[index].b, 0f);
            SetSprite(crate, art != null ? art.Get(index, false) : null, index);

            RectTransform crateRect = crate.rectTransform;
            Vector2 center = crateRect.anchoredPosition;
            float nextRattle = 0f;
            const float shake = 1.2f;
            for (float t = 0f; t < shake; t += Time.unscaledDeltaTime)
            {
                float strength = t / shake;
                crateRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 45f) * 10f * strength);
                crateRect.localScale = Vector3.one * (1f + 0.1f * strength);
                if (t >= nextRattle)
                {
                    AudioManager.Play(SfxCue.ChestRattle);
                    nextRattle = t + Mathf.Lerp(0.3f, 0.12f, strength);
                    sparks.Emit(center, TierColors[index], 4, 120f, 60f, 160f, 6f, 0.3f, 0.6f);
                }
                yield return null;
            }

            // Bật nắp: đổi ảnh, phóng to rồi thu về, bung hạt và chớp quầng sáng.
            crateRect.localRotation = Quaternion.identity;
            SetSprite(crate, art != null ? art.Get(index, true) : null, index);
            AudioManager.Play(SfxCue.ChestOpen);
            Haptics.Light();
            Color gold = new Color(1f, 0.85f, 0.3f);
            sparks.Emit(center, TierColors[index], 70, 60f, 500f, 1100f, 12f, 0.6f, 1.1f);
            sparks.Emit(center, gold, 50, 40f, 250f, 700f, 9f, 0.7f, 1.3f);
            sparks.Emit(center, Color.white, 30, 20f, 150f, 400f, 6f, 0.4f, 0.8f);
            resultText.text = Describe(reward, gear);
            resultText.color = Color.white;

            const float pop = 0.4f;
            for (float t = 0f; t < pop; t += Time.unscaledDeltaTime)
            {
                float k = t / pop;
                crateRect.localScale = Vector3.one * Mathf.Lerp(1.45f, 1f, k);
                glow.color = new Color(glow.color.r, glow.color.g, glow.color.b, Mathf.Lerp(0.9f, 0.35f, k));
                yield return null;
            }
            crateRect.localScale = Vector3.one;

            collectButton.gameObject.SetActive(true);
            opening = false;
            RefreshCards();
        }

        private void Collect()
        {
            if (opening)
                return;
            AudioManager.Play(SfxCue.Reward);
            PopupTransition.Close(overlay.gameObject);
        }

        private static string Describe(LootBoxCatalog.Reward reward, GearItem gear)
        {
            var text = new StringBuilder("<size=60%>YOU GOT</size>\n");
            if (reward.Coins > 0) text.Append($"<color=#FFA309>+{reward.Coins:N0} COINS</color>\n");
            if (reward.Gems > 0) text.Append($"<color=#0AC7FF>+{reward.Gems:N0} GEMS</color>\n");
            if (reward.Energy > 0) text.Append($"<color=#6CFF7A>+{reward.Energy} ENERGY</color>\n");
            if (gear != null)
            {
                var rarity = (GearCatalog.Rarity)gear.rarity;
                text.Append($"<color=#{ColorUtility.ToHtmlStringRGB(GalaxyStrike.UI.Home.EquipmentPanelUI.RarityColor(rarity))}>"
                    + $"{GearCatalog.RarityNames[gear.rarity]} {GearCatalog.ItemName((GearCatalog.Slot)gear.slot, rarity).ToUpperInvariant()}</color>\n");
            }
            return text.ToString().TrimEnd();
        }

        private void BuildOverlay()
        {
            Canvas root = GetComponentInParent<Canvas>();
            root = root != null ? root.rootCanvas : FindFirstObjectByType<Canvas>();

            Transform baked = root.transform.Find("LootBox_Open_Overlay"); // bản nướng sẵn trong scene để chỉnh bố cục
            overlay = Rect(root.transform, "LootBox_Open_Overlay");
            Anchor(overlay, Vector2.zero, Vector2.one);
            // Canvas riêng để đè lên thanh điều hướng và các canvas UI khác của HomeScene.
            Canvas canvas = overlay.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 500;
            overlay.gameObject.AddComponent<GraphicRaycaster>();
            Image dim = overlay.gameObject.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.07f, 0.94f);
            dim.raycastTarget = true;

            glow = AddImage(overlay, "Glow", Color.clear);
            glow.sprite = BuildGlowSprite();
            Place(glow.rectTransform, new Vector2(0f, 200f), new Vector2(900f, 900f));

            crate = AddImage(overlay, "Crate_Art", Color.white);
            Place(crate.rectTransform, new Vector2(0f, 200f), new Vector2(600f, 600f));

            sparks = Rect(overlay, "Sparks").gameObject.AddComponent<UIInteractionParticles>();
            sparks.raycastTarget = false;
            Anchor(sparks.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));

            resultText = Text(overlay, "", 72f, Color.white);
            Place(resultText.rectTransform, new Vector2(0f, -300f), new Vector2(960f, 340f));

            collectButton = AddButton(overlay, "Collect_Button", FreeColor);
            Place(collectButton.image.rectTransform, new Vector2(0f, -600f), new Vector2(480f, 140f));
            Place(Text(collectButton.transform, "COLLECT", 52f, Color.white).rectTransform, Vector2.zero, new Vector2(460f, 130f));
            collectButton.onClick.AddListener(Collect);

            BakedLayout.Apply(baked, overlay);
            PopupTransition.Attach(overlay.gameObject);
            overlay.gameObject.SetActive(false);
        }

        /// <summary>Quầng sáng dạng tia, vẽ bằng code (64x64) nên không cần thêm ảnh.</summary>
        private static Sprite BuildGlowSprite()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float rays = 0.55f + 0.45f * Mathf.Cos(Mathf.Atan2(dy, dx) * 12f);
                float a = Mathf.Clamp01(1f - r) * Mathf.Lerp(rays, 1f, Mathf.Clamp01(1f - r * 2.5f));
                pixels[y * size + x] = new Color(1f, 1f, 1f, a * a);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        // ---------------------------------------------------------------------
        // Tiện ích dựng UI
        // ---------------------------------------------------------------------

        private static void SetSprite(Image image, Sprite sprite, int index)
        {
            image.sprite = sprite;
            image.preserveAspect = true;
            // Chưa có ảnh: hiện khối màu theo cấp rương để vẫn dùng được.
            image.color = sprite != null ? Color.white : TierColors[index];
        }

        private static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Anchor(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static ShopPanelGraphic Frame(Transform parent, Color border, float corner)
        {
            RectTransform rect = Rect(parent, "Frame");
            rect.SetAsFirstSibling();
            Anchor(rect, Vector2.zero, Vector2.one);
            ShopPanelGraphic frame = rect.gameObject.AddComponent<ShopPanelGraphic>();
            frame.borderColor = border;
            frame.cornerCut = corner;
            frame.raycastTarget = false;
            return frame;
        }

        private static Image AddImage(Transform parent, string name, Color color)
        {
            Image image = Rect(parent, name).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Button AddButton(Transform parent, string name, Color color)
        {
            Image image = AddImage(parent, name, color);
            image.raycastTarget = true;
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            return button;
        }

        private static TextMeshProUGUI Text(Transform parent, string value, float size, Color color)
        {
            TextMeshProUGUI text = Rect(parent, "Text").gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.raycastTarget = false;
            if (TMP_Settings.defaultFontAsset != null)
                text.font = TMP_Settings.defaultFontAsset;
            return text;
        }
    }
}
