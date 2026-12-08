using GalaxyStrike.IAP;
using GalaxyStrike.UI.Shop;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GalaxyStrike.UI.Home
{
    public abstract class ShopPacksPopupController : MonoBehaviour
    {
        private const int GemsCategory = 3;
        private const int CoinsCategory = 4;

        [SerializeField] private HomeSceneManager home;
        [SerializeField] private ShopCategoryScroller shop;
        [SerializeField] private IapCatalogAsset catalog;
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private TMP_Text coinPackName;
        [SerializeField] private TMP_Text coinAmount;
        [SerializeField] private TMP_Text gemPackName;
        [SerializeField] private TMP_Text gemAmount;

        private IapProductDefinition coinPack, gemPack;
        private IapPurchaseService subscribedService;

        protected void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                Close();
        }

        private void OnEnable()
        {
            // Giữ service đã đăng ký để huỷ đúng instance (getter có thể tạo object mới khi scene đóng).
            subscribedService = FindFirstObjectByType<IapPurchaseService>();
            if (subscribedService != null)
            {
                subscribedService.OnPurchaseFinished += HandlePurchaseFinished;
                subscribedService.OnStoreReady += RefreshPrices;
            }
        }

        private void OnDisable()
        {
            if (subscribedService == null) return;
            subscribedService.OnPurchaseFinished -= HandlePurchaseFinished;
            subscribedService.OnStoreReady -= RefreshPrices;
            subscribedService = null;
        }

        public void Open()
        {
            transform.SetAsLastSibling();
            coinPack = SelectPack(catalog.catalog.coinPacks);
            gemPack = SelectPack(catalog.catalog.gemPacks);
            ShowPack(coinPack, "COINS", "Coin Packs", coinPackName, coinAmount);
            ShowPack(gemPack, "GEMS", "Gem Packs", gemPackName, gemAmount);
            RefreshPrices();
            Transform hint = coinPackName.transform.parent.parent.Find("Hint");
            if (hint != null && hint.TryGetComponent(out TMP_Text hintText))
                hintText.text = "Tap a pack to buy it.";
            gameObject.SetActive(true);
            closeButton.Select();
        }

        public void Close()
        {
            PopupTransition.Close(gameObject);
            openButton.Select();
        }

        // Tên giữ nguyên vì nút trong scene gọi tới: có gói thì mua luôn, không có thì mở Shop.
        public void ViewCoins() => BuyOrView(coinPack, CoinsCategory);

        public void ViewGems() => BuyOrView(gemPack, GemsCategory);

        private void BuyOrView(IapProductDefinition pack, int category)
        {
            IapPurchaseService service = IapPurchaseService.Instance;
            if (pack == null || service == null)
            {
                ViewCategory(category);
                return;
            }
            service.Purchase(pack.productId);
        }

        private void HandlePurchaseFinished(string productId, bool success, string message)
        {
            IapProductDefinition pack = productId == coinPack?.productId ? coinPack
                : productId == gemPack?.productId ? gemPack : null;
            if (pack == null) return;
            if (success)
            {
                string unit = pack.rewardType == IapRewardType.Gems ? "Gems"
                    : pack.rewardType == IapRewardType.Energy ? "Energy" : "Coins";
                Toast.Show($"Purchase complete!  +{pack.rewardAmount:N0} {unit}", ToastKind.Success);
                Close();
            }
            else
            {
                bool soft = message != null && (message.Contains("cancelled") || message.Contains("pending"));
                Toast.Show(message, soft ? ToastKind.Info : ToastKind.Warning);
            }
        }

        private void RefreshPrices()
        {
            ShowPrice(coinPack, coinPackName);
            ShowPrice(gemPack, gemPackName);
        }

        /// <summary>Ô "&gt;" cũ thành nhãn giá; tên/số lượng thu hẹp để chừa chỗ.</summary>
        private static void ShowPrice(IapProductDefinition pack, TMP_Text name)
        {
            Transform card = name.transform.parent;
            if (card.Find("Arrow") is not RectTransform arrow || !arrow.TryGetComponent(out TMP_Text price))
                return;
            if (pack == null)
            {
                price.text = ">";
                return;
            }
            foreach (string child in new[] { "Name", "Amount" })
                if (card.Find(child) is RectTransform label)
                {
                    label.anchoredPosition = new Vector2(-10f, label.anchoredPosition.y);
                    label.sizeDelta = new Vector2(300f, label.sizeDelta.y);
                    if (label.TryGetComponent(out TMP_Text labelText))
                    {
                        // Ô hẹp lại: co chữ thay vì xuống dòng ("Small Coin / Pack").
                        labelText.textWrappingMode = TextWrappingModes.NoWrap;
                        labelText.fontSizeMax = labelText.fontSize;
                        labelText.fontSizeMin = labelText.fontSize * 0.6f;
                        labelText.enableAutoSizing = true;
                    }
                }
            arrow.anchoredPosition = new Vector2(225f, 0f);
            arrow.sizeDelta = new Vector2(150f, 80f);
            price.enableAutoSizing = true;
            price.fontSizeMin = 22f;
            price.fontSizeMax = 40f;
            price.color = new Color(1f, 0.85f, 0.25f);
            IapPurchaseService service = IapPurchaseService.Instance;
            string localized = service != null ? service.GetLocalizedPrice(pack.productId) : null;
            price.text = !string.IsNullOrEmpty(localized) ? localized : "BUY";
            ShowBadge(card, pack.badge);
        }

        private static void ShowBadge(Transform card, string badge)
        {
            Transform existing = card.Find("Badge");
            if (string.IsNullOrWhiteSpace(badge))
            {
                if (existing != null) existing.gameObject.SetActive(false);
                return;
            }
            if (existing == null)
            {
                var go = new GameObject("Badge", typeof(RectTransform), typeof(Image));
                existing = go.transform;
                var rect = (RectTransform)existing;
                rect.SetParent(card, false);
                rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
                rect.anchoredPosition = new Vector2(-90f, -2f);
                rect.sizeDelta = new Vector2(190f, 44f);
                rect.localRotation = Quaternion.Euler(0f, 0f, -6f);
                go.GetComponent<Image>().color = new Color(0.92f, 0.15f, 0.2f);
                var textGo = new GameObject("Text", typeof(RectTransform));
                var textRect = (RectTransform)textGo.transform;
                textRect.SetParent(rect, false);
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.sizeDelta = Vector2.zero;
                var text = textGo.AddComponent<TextMeshProUGUI>();
                text.fontStyle = FontStyles.Bold;
                text.alignment = TextAlignmentOptions.Center;
                text.enableAutoSizing = true;
                text.fontSizeMin = 14f;
                text.fontSizeMax = 28f;
                text.raycastTarget = false;
                go.GetComponent<Image>().raycastTarget = false;
            }
            existing.gameObject.SetActive(true);
            existing.GetComponentInChildren<TMP_Text>().text = badge.Trim().ToUpperInvariant();
        }

        protected abstract IapProductDefinition SelectPack(IapProductDefinition[] packs);

        private void ViewCategory(int category)
        {
            gameObject.SetActive(false);
            home.OnTabSelected("Shop");
            shop.SelectCategory(category);
        }

        private static void ShowPack(
            IapProductDefinition pack, string unit, string sectionName, TMP_Text name, TMP_Text amount)
        {
            name.text = pack != null ? pack.displayName : sectionName;
            amount.text = pack != null ? $"{pack.rewardAmount:N0} {unit}" : "VIEW IN SHOP";
        }
    }
}
