using System.Globalization;
using GalaxyStrike.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Panel mời hồi sinh khi phi thuyền cạn máu.
///
/// Có 2 cách dùng:
///  1. Author trong Scene (gán 3 Button + 2 Text) rồi bật panel như bình thường.
///  2. Không author gì: <see cref="EnsureExists"/> tự dựng panel bằng code
///     (Canvas riêng, nút Coin/Ad/Bỏ qua) để tính năng Revive vẫn chạy được.
///
/// Chỉ hoạt động khi <see cref="GameManager.CanRevive"/> còn lượt.
/// </summary>
public sealed class RevivePanelUI : MonoBehaviour
{
    public static RevivePanelUI Instance { get; private set; }

    [Header("UI References (để trống thì tự dựng)")]
    [SerializeField] private Button reviveCoinButton;
    [SerializeField] private Button reviveAdButton;
    [SerializeField] private Button declineButton;
    [SerializeField] private TextMeshProUGUI costText;
    [SerializeField] private TextMeshProUGUI shieldText;
    [Tooltip(">0: nút Coin và nút Ad đặt cạnh nhau (x = ±giá trị này); không có quảng cáo thì nút Coin ra giữa.")]
    [SerializeField] private float pairOffsetX;

    private bool hasOffer;
    private bool adRequestInFlight;

    // Đếm ngược trên nút Skip: hết giờ thì tự bỏ qua để người chơi không bị kẹt ở màn này.
    private const float OfferSeconds = 8f;
    private float timeLeft;
    private TMP_Text declineLabel;
    private string declineBase;
    private int lastShownSeconds = -1;
    private Color costBaseColor, coinBaseColor;
    private bool colorsCaptured;

    // Nút quảng cáo tự nhân bản từ nút Coin (khi Scene chưa có nút Ad) và vị trí gốc để sắp lại bố cục.
    private bool adButtonIsClone;
    private bool layoutCaptured;
    private Vector2 coinOriginalPos, declineOriginalPos, promptOriginalPos, shieldOriginalPos;
    private RectTransform prompt;
    private Vector3 coinOriginalScale, declineOriginalScale;

    private void OnEnable()
    {
        if (GalaxyStrike.Ads.AdsService.Instance != null)
            GalaxyStrike.Ads.AdsService.Instance.OnRewardedAvailabilityChanged += RefreshAdButton;
    }

    private void OnDisable()
    {
        if (GalaxyStrike.Ads.AdsService.Instance != null)
            GalaxyStrike.Ads.AdsService.Instance.OnRewardedAvailabilityChanged -= RefreshAdButton;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        if (reviveCoinButton != null)
            reviveCoinButton.onClick.AddListener(OnClickReviveWithCoins);

        if (reviveAdButton != null)
            reviveAdButton.onClick.AddListener(OnClickReviveWithAd);

        if (declineButton != null)
            declineButton.onClick.AddListener(OnClickDecline);

        if (!hasOffer)
            gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>
    /// Bảo đảm có một panel hồi sinh dùng được: đã author thì dùng luôn,
    /// chưa có thì dựng bằng code trên Canvas hiện có.
    /// </summary>
    public static RevivePanelUI EnsureExists()
    {
        if (Instance != null)
            return Instance;

        Canvas canvas = Object.FindFirstObjectByType<Canvas>()?.rootCanvas; // có thể trả về canvas lồng (vd TopBar_Panel)
        if (canvas == null)
            return null;

        return BuildRuntime(canvas);
    }

    /// <summary>
    /// Chuẩn bị panel với giá của lượt hồi sinh kế tiếp. GameManager gọi ngay trước khi hiện.
    /// </summary>
    public void ShowRevive(int coinCost, float shieldSeconds)
    {
        hasOffer = true;

        if (costText != null)
            costText.text = Mathf.Max(0, coinCost).ToString("N0", CultureInfo.InvariantCulture) + " COINS";

        if (shieldText != null)
            shieldText.text = $"{Mathf.RoundToInt(Mathf.Max(0f, shieldSeconds))}s shield after revive";

        adRequestInFlight = false;
        SetButtonsInteractable(true);
        timeLeft = OfferSeconds;
        lastShownSeconds = -1;
        if (declineLabel == null && declineButton != null)
        {
            declineLabel = declineButton.GetComponentInChildren<TMP_Text>(true);
            if (declineLabel != null) declineBase = declineLabel.text;
        }
        ShowAffordability(coinCost);
        EnsureAdButton();
        RefreshAdButton();

        GalaxyStrike.UI.PopupTransition.Attach(gameObject);
        gameObject.SetActive(true);
    }

    private void Update()
    {
        if (adRequestInFlight) return; // đang xem quảng cáo: dừng đồng hồ
        timeLeft -= Time.unscaledDeltaTime;
        int seconds = Mathf.CeilToInt(Mathf.Max(0f, timeLeft));
        if (declineLabel != null && seconds != lastShownSeconds)
        {
            declineLabel.text = $"{declineBase} ({seconds})";
            lastShownSeconds = seconds;
        }
        if (timeLeft <= 0f)
            OnClickDecline();
    }

    /// <summary>Không đủ Coin: giá đỏ + nút Coin tối đi (vẫn bấm được để hiện toast giải thích).</summary>
    private void ShowAffordability(int coinCost)
    {
        if (reviveCoinButton == null) return;
        Image coinImage = reviveCoinButton.image;
        if (!colorsCaptured)
        {
            if (costText != null) costBaseColor = costText.color;
            if (coinImage != null) coinBaseColor = coinImage.color;
            colorsCaptured = true;
        }
        var save = GalaxyStrike.Save.SaveManager.Instance;
        bool affordable = save == null || save.Coins >= coinCost;
        if (costText != null) costText.color = affordable ? costBaseColor : new Color(1f, 0.35f, 0.3f, 1f);
        if (coinImage != null) coinImage.color = affordable ? coinBaseColor : coinBaseColor * new Color(0.55f, 0.55f, 0.55f, 1f);
    }

    /// <summary>True khi LevelPlay đã tải xong một rewarded ad và có thể hiện ngay.</summary>
    private static bool AdsAvailable =>
        GalaxyStrike.Ads.AdsService.Instance != null && GalaxyStrike.Ads.AdsService.Instance.IsRewardedReady;

    /// <summary>
    /// Scene chưa có nút quảng cáo: nhân bản nút Coin (cùng khung, cùng icon hồi sinh)
    /// rồi đổi chữ thành WATCH AD.
    /// </summary>
    private void EnsureAdButton()
    {
        if (reviveAdButton != null || reviveCoinButton == null)
            return;

        GameObject clone = Instantiate(reviveCoinButton.gameObject, reviveCoinButton.transform.parent);
        clone.name = "Revive_Ad";
        reviveAdButton = clone.GetComponent<Button>();
        reviveAdButton.onClick = new Button.ButtonClickedEvent();
        reviveAdButton.onClick.AddListener(OnClickReviveWithAd);

        // Chữ đầu tiên là nhãn chính, các chữ còn lại (giá Coin) đổi thành mô tả miễn phí.
        TMP_Text[] texts = clone.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
            texts[i].text = i == 0 ? "WATCH AD" : "FREE REVIVE";

        adButtonIsClone = true;
    }

    /// <summary>Hiện/ẩn nút quảng cáo theo trạng thái LevelPlay và sắp lại bố cục cho vừa khung.</summary>
    private void RefreshAdButton()
    {
        if (reviveAdButton == null || this == null)
            return;

        bool show = AdsAvailable || adRequestInFlight;
        reviveAdButton.gameObject.SetActive(show);

        if (adButtonIsClone)
            ApplyAdLayout(show);
        else if (pairOffsetX > 0f && reviveCoinButton != null)
        {
            var coin = (RectTransform)reviveCoinButton.transform;
            coin.anchoredPosition = new Vector2(show ? -pairOffsetX : 0f, coin.anchoredPosition.y);
            var ad = (RectTransform)reviveAdButton.transform;
            ad.anchoredPosition = new Vector2(pairOffsetX, ad.anchoredPosition.y);
        }
    }

    private void ApplyAdLayout(bool withAdButton)
    {
        RectTransform coin = reviveCoinButton != null ? reviveCoinButton.transform as RectTransform : null;
        RectTransform decline = declineButton != null ? declineButton.transform as RectTransform : null;
        RectTransform ad = reviveAdButton.transform as RectTransform;
        if (coin == null || ad == null)
            return;

        if (!layoutCaptured)
        {
            coinOriginalPos = coin.anchoredPosition;
            coinOriginalScale = coin.localScale;
            if (decline != null)
            {
                declineOriginalPos = decline.anchoredPosition;
                declineOriginalScale = decline.localScale;
            }
            prompt = coin.parent != null ? coin.parent.Find("Revive_Prompt") as RectTransform : null;
            if (prompt != null) promptOriginalPos = prompt.anchoredPosition;
            if (shieldText != null) shieldOriginalPos = shieldText.rectTransform.anchoredPosition;
            layoutCaptured = true;
        }

        if (!withAdButton)
        {
            coin.anchoredPosition = coinOriginalPos;
            coin.localScale = coinOriginalScale;
            if (decline != null)
            {
                decline.anchoredPosition = declineOriginalPos;
                decline.localScale = declineOriginalScale;
            }
            if (prompt != null) prompt.anchoredPosition = promptOriginalPos;
            if (shieldText != null) shieldText.rectTransform.anchoredPosition = shieldOriginalPos;
            return;
        }

        // Ba nút xếp dọc phải nằm trên mép dưới dày của khung: đẩy dòng hỏi + dòng khiên lên,
        // rồi xếp Coin / Ad / Skip sát nhau và thu nhỏ để Skip không đè lên viền khung.
        if (prompt != null) prompt.anchoredPosition = promptOriginalPos + new Vector2(0f, 55f);
        if (shieldText != null) shieldText.rectTransform.anchoredPosition = shieldOriginalPos + new Vector2(0f, 70f);
        coin.anchoredPosition = coinOriginalPos + new Vector2(0f, 137f);
        coin.localScale = coinOriginalScale * 0.75f;
        ad.anchoredPosition = coinOriginalPos + new Vector2(0f, -67f);
        ad.localScale = coinOriginalScale * 0.75f;
        if (decline != null)
        {
            decline.anchoredPosition = declineOriginalPos + new Vector2(0f, -8f);
            decline.localScale = declineOriginalScale * 0.72f;
        }
    }

    private void SetButtonsInteractable(bool interactable)
    {
        if (reviveCoinButton != null) reviveCoinButton.interactable = interactable;
        if (reviveAdButton != null) reviveAdButton.interactable = interactable;
        if (declineButton != null) declineButton.interactable = interactable;
    }

    private void OnClickReviveWithCoins()
    {
        if (GameManager.Instance != null && GameManager.Instance.TryReviveWithCoins())
        {
            gameObject.SetActive(false);
            return;
        }

        // Không đủ Coin -> giữ panel mở để người chơi chọn quảng cáo hoặc bỏ qua.
        PlayInsufficientFeedback();
        if (GameManager.Instance != null)
        {
            var save = GalaxyStrike.Save.SaveManager.Instance;
            GalaxyStrike.UI.Toast.Show(
                $"Not enough coins! Revive costs {GameManager.Instance.NextReviveCost:N0}, you have {(save != null ? save.Coins : 0):N0}.",
                GalaxyStrike.UI.ToastKind.Warning);
        }
    }

    private void OnClickReviveWithAd()
    {
        if (adRequestInFlight || GameManager.Instance == null)
            return;

        // Khoá các nút trong lúc xem quảng cáo để không bấm Coin/Skip chồng lên.
        adRequestInFlight = true;
        SetButtonsInteractable(false);

        bool started = GameManager.Instance.TryReviveWithAd(OnAdReviveFinished);
        if (!started)
        {
            adRequestInFlight = false;
            SetButtonsInteractable(true);
            RefreshAdButton();
            GalaxyStrike.UI.Toast.Show("No ad available right now. Try again in a moment.", GalaxyStrike.UI.ToastKind.Warning);
        }
    }

    private void OnAdReviveFinished(bool revived)
    {
        if (this == null)
            return;

        adRequestInFlight = false;
        SetButtonsInteractable(true);

        if (revived)
        {
            gameObject.SetActive(false);
            return;
        }

        RefreshAdButton();
        GalaxyStrike.UI.Toast.Show("Watch the whole ad to revive.", GalaxyStrike.UI.ToastKind.Warning);
    }

    private void OnClickDecline()
    {
        gameObject.SetActive(false);
        GameManager.Instance?.DeclineRevive();
    }

    /// <summary>Phản hồi nhẹ khi không đủ Coin.</summary>
    private void PlayInsufficientFeedback()
    {
        Haptics.Light();
        if (AudioManager.Instance != null && AudioManager.Instance.buttonClickSFX != null)
            AudioManager.Instance.PlaySFX(AudioManager.Instance.buttonClickSFX, 0.4f);
    }

    // =====================================================================
    // DỰNG PANEL BẰNG CODE (dùng khi Scene chưa author)
    // =====================================================================
    private static RevivePanelUI BuildRuntime(Canvas baseCanvas)
    {
        // Canvas riêng với sortingOrder cao để panel luôn nằm trên HUD/Booster,
        // tránh trường hợp canvas gốc bị che và người chơi không bấm được.
        var canvasGo = new GameObject("Revive_Canvas",
            typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        Canvas overlay = canvasGo.GetComponent<Canvas>();
        overlay.renderMode = baseCanvas != null ? baseCanvas.renderMode : RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 500;   // trên HUD/Booster/Settings
        if (overlay.renderMode == RenderMode.ScreenSpaceCamera && baseCanvas != null)
            overlay.worldCamera = baseCanvas.worldCamera;

        var rootGo = new GameObject("Revive_Panel_Runtime", typeof(RectTransform));
        rootGo.SetActive(false);
        RectTransform rootRect = rootGo.GetComponent<RectTransform>();
        rootRect.SetParent(canvasGo.transform, false);
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        Image dimmer = rootGo.AddComponent<Image>();
        dimmer.color = new Color(0f, 0f, 0f, 0.72f);

        RectTransform box = CreateRect(rootRect, "Box", new Vector2(0.5f, 0.5f), new Vector2(640f, 560f));
        box.gameObject.AddComponent<PopupFrameFitter>();
        Image boxImage = box.gameObject.AddComponent<Image>();
        boxImage.color = new Color(0.06f, 0.10f, 0.18f, 0.96f);

        CreateLabel(box, "Title", "SHIP DESTROYED", 44f, new Vector2(0f, 170f), new Vector2(600f, 60f), Color.white);
        CreateLabel(box, "Description", "Continue fighting from the current wave?", 24f, new Vector2(0f, 110f), new Vector2(600f, 40f), new Color(0.75f, 0.82f, 0.9f, 1f));

        TextMeshProUGUI costText = CreateLabel(box, "Cost", "900", 40f, new Vector2(0f, 40f), new Vector2(600f, 56f), new Color(1f, 0.82f, 0.3f, 1f));
        TextMeshProUGUI shieldText = CreateLabel(box, "Shield", "3", 22f, new Vector2(0f, -6f), new Vector2(600f, 34f), new Color(0.55f, 0.85f, 1f, 1f));

        Button coinBtn = CreateButton(box, "Button_Coin", "REVIVE (COINS)", new Vector2(0f, -80f), new Color(0.10f, 0.55f, 0.95f, 1f));
        Button adBtn = CreateButton(box, "Button_Ad", "WATCH AD", new Vector2(0f, -160f), new Color(0.15f, 0.65f, 0.35f, 1f));
        Button declineBtn = CreateButton(box, "Button_Skip", "SKIP", new Vector2(0f, AdsAvailable ? -240f : -160f), new Color(0.3f, 0.32f, 0.36f, 1f));

        RevivePanelUI panel = rootGo.AddComponent<RevivePanelUI>();
        panel.reviveCoinButton = coinBtn;
        panel.reviveAdButton = adBtn;
        panel.declineButton = declineBtn;
        panel.costText = costText;
        panel.shieldText = shieldText;
        return panel;
    }

    private static RectTransform CreateRect(Transform parent, string name, Vector2 pivot, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = pivot;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = Vector2.zero;
        return rect;
    }

    private static TextMeshProUGUI CreateLabel(RectTransform parent, string name, string text,
        float fontSize, Vector2 pos, Vector2 size, Color color)
    {
        RectTransform rect = CreateRect(parent, name, new Vector2(0.5f, 0.5f), size);
        rect.anchoredPosition = pos;

        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

    private static Button CreateButton(RectTransform parent, string name, string text, Vector2 pos, Color color)
    {
        RectTransform rect = CreateRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(460f, 64f));
        rect.anchoredPosition = pos;

        Image bg = rect.gameObject.AddComponent<Image>();
        bg.color = color;

        Button button = rect.gameObject.AddComponent<Button>();

        TextMeshProUGUI label = CreateLabel(rect, "Label", text, 26f, Vector2.zero, new Vector2(440f, 60f), Color.white);
        label.raycastTarget = false;

        return button;
    }
}
