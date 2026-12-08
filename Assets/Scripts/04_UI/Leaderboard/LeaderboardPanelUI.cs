using System.Collections.Generic;
using GalaxyStrike.Leaderboard;
using TMPro;
using UnityEngine;

/// <summary>
/// Binds the leaderboard data service to the scene-authored leaderboard layout.
/// The visual hierarchy is built in the editor so it is visible and editable in
/// Leaderboard_Panel even while the panel is inactive.
/// </summary>
public sealed class LeaderboardPanelUI : MonoBehaviour
{
    private const int VisibleRowCount = 7;
    private const string ProfileAvatarPath = "Canvas/SafeArea_Container/TopBar_Panel/PlayerProfile_Block/Avatar";

    [Tooltip("Avatar của người chơi hiện tại. Để trống thì lấy avatar trên thanh profile của Home.")]
    [SerializeField] private Sprite playerAvatar;
    [Tooltip("Hình minh hoạ trạng thái offline (Art/UI/Leaderboard/LB_Offline)")]
    [SerializeField] private Sprite offlineArt;
    [Tooltip("Nút SIGN IN ở trạng thái offline (nút đặc màu, chữ vẽ bằng code)")]
    [SerializeField] private Sprite signInButtonSprite;
    private GameObject offlineExtras;

    /// <summary>
    /// Vị trí khung avatar vẽ sẵn trong từng sprite dòng (toạ độ chuẩn hoá, gốc dưới-trái).
    /// Avatar của người chơi được đặt đè đúng chỗ này để dòng của họ và ô "YOUR RANK"
    /// dùng chung một avatar thay vì avatar trang trí khác nhau của từng hạng.
    /// </summary>
    private static readonly Dictionary<string, Rect> AvatarSlots = new Dictionary<string, Rect>
    {
        { "YourRankPanel", Rect.MinMaxRect(0.344f, 0.242f, 0.431f, 0.748f) },
        { "RowTop1", Rect.MinMaxRect(0.227f, 0.227f, 0.321f, 0.752f) },
        { "RowTop2", Rect.MinMaxRect(0.240f, 0.229f, 0.330f, 0.761f) },
        { "RowTop3", Rect.MinMaxRect(0.238f, 0.214f, 0.328f, 0.735f) },
        { "RowRank4", Rect.MinMaxRect(0.268f, 0.222f, 0.346f, 0.753f) },
        { "RowRank5", Rect.MinMaxRect(0.271f, 0.222f, 0.348f, 0.753f) },
        { "RowRank6", Rect.MinMaxRect(0.268f, 0.212f, 0.346f, 0.751f) },
        { "RowRank7", Rect.MinMaxRect(0.268f, 0.222f, 0.346f, 0.753f) },
    };

    private readonly List<RowView> rows = new List<RowView>(VisibleRowCount);
    private TextMeshProUGUI statusText;
    private TextMeshProUGUI yourRankName;
    private TextMeshProUGUI yourRankScore;
    private TextMeshProUGUI yourRankNumber;
    private GameObject yourRankAvatar;
    private bool isBound;
    private LeaderboardScope scope = LeaderboardScope.Global;
    private int requestId;

    private static readonly (string name, LeaderboardScope scope)[] Tabs =
    {
        ("Tab_Global", LeaderboardScope.Global),
        ("Tab_Friends", LeaderboardScope.Friends),
        ("Tab_Weekly", LeaderboardScope.Weekly),
    };
    private readonly List<(UnityEngine.UI.Button button, LeaderboardScope scope)> tabButtons =
        new List<(UnityEngine.UI.Button, LeaderboardScope)>();

    private readonly struct RowView
    {
        public readonly GameObject Root;
        public readonly TextMeshProUGUI Name;
        public readonly TextMeshProUGUI Score;
        public readonly GameObject PlayerAvatar;

        public RowView(GameObject root, TextMeshProUGUI name, TextMeshProUGUI score, GameObject playerAvatar)
        {
            Root = root;
            Name = name;
            Score = score;
            PlayerAvatar = playerAvatar;
        }
    }

    private void OnEnable()
    {
        BindSceneLayout();

        LeaderboardService service = LeaderboardService.Instance;
        if (service != null)
        {
            service.OnSignInChanged += HandleSignInChanged;
            service.OnLeaderboardLoaded += HandleLeaderboardLoaded;
        }

        RequestRefresh();
    }

    private void OnDisable()
    {
        LeaderboardService service = FindFirstObjectByType<LeaderboardService>();
        if (service != null)
        {
            service.OnSignInChanged -= HandleSignInChanged;
            service.OnLeaderboardLoaded -= HandleLeaderboardLoaded;
        }
    }

    private void BindSceneLayout()
    {
        if (isBound)
            return;

        isBound = true;
        rows.Clear();

        Transform frame = transform.Find("Leaderboard_Frame");
        Transform content = frame != null
            ? frame.Find("Leaderboard_ScrollView/Viewport/Content")
            : null;

        if (content == null)
        {
            Debug.LogError("[LeaderboardPanelUI] The scene-authored leaderboard content is missing.", this);
            return;
        }

        for (int rank = 1; rank <= VisibleRowCount; rank++)
        {
            Transform row = content.Find($"Row_{rank}");
            if (row == null)
                continue;

            TextMeshProUGUI name = row.Find("DataMask/Player_Name")?.GetComponent<TextMeshProUGUI>();
            TextMeshProUGUI score = row.Find("DataMask/Score")?.GetComponent<TextMeshProUGUI>();
            rows.Add(new RowView(row.gameObject, name, score, CreateAvatarOverlay(row)));
        }

        statusText = frame.Find("Leaderboard_ScrollView/Viewport/Leaderboard_Status")
            ?.GetComponent<TextMeshProUGUI>();

        Transform yourRank = frame.Find("Your_Rank_Panel");
        yourRankName = yourRank != null
            ? yourRank.Find("DataMask/Player_Name")?.GetComponent<TextMeshProUGUI>()
            : null;
        yourRankScore = yourRank != null
            ? yourRank.Find("DataMask/Score")?.GetComponent<TextMeshProUGUI>()
            : null;
        // Huy hiệu hạng của ô "YOUR RANK" (sprite không còn vẽ sẵn số "2").
        yourRankNumber = yourRank != null
            ? yourRank.Find("Rank_Number")?.GetComponent<TextMeshProUGUI>()
            : null;
        if (yourRankNumber != null)
            yourRankNumber.text = "-";
        yourRankAvatar = yourRank != null ? CreateAvatarOverlay(yourRank) : null;

        BindTabs();
    }

    private void BindTabs()
    {
        tabButtons.Clear();
        Transform root = transform.Find("TabButtons");
        if (root == null)
            return;

        foreach (var (name, tabScope) in Tabs)
        {
            Transform tab = root.Find(name);
            UnityEngine.UI.Button button = tab != null ? tab.GetComponent<UnityEngine.UI.Button>() : null;
            if (button == null)
                continue;

            button.interactable = true; // the layout builder left Friends/Weekly disabled
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => SelectTab(tabScope));
            tabButtons.Add((button, tabScope));
        }
        PaintTabs();
    }

    private void SelectTab(LeaderboardScope next)
    {
        if (next == scope)
            return;

        scope = next;
        if (AudioManager.Instance != null && AudioManager.Instance.buttonClickSFX != null)
            AudioManager.Instance.PlaySFX(AudioManager.Instance.buttonClickSFX);
        PaintTabs();
        RequestRefresh();
    }

    // Only Global has a "selected" sprite, so the active tab is shown by brightness and size.
    private void PaintTabs()
    {
        foreach (var (button, tabScope) in tabButtons)
        {
            bool active = tabScope == scope;
            button.image.color = active ? Color.white : new Color(0.55f, 0.6f, 0.72f, 1f);
            button.transform.localScale = active ? new Vector3(1.06f, 1.06f, 1f) : Vector3.one;
        }
    }

    /// <summary>
    /// Tạo (một lần) Image avatar của người chơi đè lên khung avatar vẽ sẵn trong sprite dòng.
    /// Trả null nếu không biết vị trí khung hoặc không có avatar để hiển thị.
    /// </summary>
    private GameObject CreateAvatarOverlay(Transform row)
    {
        Transform existing = row.Find("Player_Avatar");
        if (existing != null)
            return existing.gameObject;

        UnityEngine.UI.Image rowImage = row.GetComponent<UnityEngine.UI.Image>();
        Sprite avatar = ResolvePlayerAvatar();
        if (rowImage == null || rowImage.sprite == null || avatar == null ||
            !AvatarSlots.TryGetValue(rowImage.sprite.name, out Rect slot))
            return null;

        var go = new GameObject("Player_Avatar", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(row, false);
        rect.anchorMin = slot.min;
        rect.anchorMax = slot.max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;

        var image = go.GetComponent<UnityEngine.UI.Image>();
        image.sprite = avatar;
        image.preserveAspect = true;
        image.raycastTarget = false;
        go.SetActive(false);
        return go;
    }

    /// <summary>Avatar = chân dung phi công đang chọn (NOVA/LYRA/REX/BOLT), đổi theo lựa chọn hiện tại.</summary>
    private void ShowPilot(GameObject avatar)
    {
        if (!avatar.TryGetComponent(out UnityEngine.UI.Image image))
            return;
        Sprite portrait = ResolvePlayerAvatar();
        if (portrait != null)
            image.sprite = portrait;
        image.preserveAspect = true;
    }

    private Sprite ResolvePlayerAvatar()
    {
        GalaxyStrike.Save.SaveManager save = GalaxyStrike.Save.SaveManager.Instance;
        Sprite portrait = save != null ? GalaxyStrike.Data.PilotArtSO.Load()?.Portrait(save.SelectedPilot) : null;
        if (portrait != null)
            return portrait;
        if (playerAvatar == null)
        {
            GameObject profile = GameObject.Find(ProfileAvatarPath);
            if (profile != null && profile.TryGetComponent(out UnityEngine.UI.Image image))
                playerAvatar = image.sprite;
        }
        return playerAvatar;
    }

    private void RequestRefresh()
    {
        LeaderboardService service = LeaderboardService.Instance;
        if (service == null)
            return;

        // Font LiberationSans không có dấu tiếng Việt nên thông báo dùng tiếng Anh như phần còn lại của UI.
        SetStatus("LOADING RANKINGS...");

        // Switching tabs quickly: only the latest request may render.
        int id = ++requestId;
        service.Fetch(LeaderboardType.HighScore, scope, (entries, isOnline) =>
        {
            if (id == requestId)
                RenderEntries(entries, isOnline);
        });
    }

    private void RenderEntries(LeaderboardEntry[] entries, bool isOnline)
    {
        if (rows.Count == 0)
            BindSceneLayout();

        if (entries == null || entries.Length == 0)
        {
            for (int i = 0; i < rows.Count; i++)
                rows[i].Root.SetActive(false);

            SetStatus(isOnline ? EmptyMessage() : OfflineMessage);
            return;
        }

        int count = Mathf.Min(entries.Length, rows.Count);
        LeaderboardEntry? currentPlayer = null;

        for (int i = 0; i < rows.Count; i++)
        {
            RowView row = rows[i];
            bool hasEntry = i < count;
            row.Root.SetActive(hasEntry);
            if (!hasEntry)
                continue;

            LeaderboardEntry entry = entries[i];
            if (row.Name != null)
                row.Name.text = entry.PlayerName;
            if (row.Score != null)
                row.Score.text = entry.Score.ToString("N0");
            if (row.PlayerAvatar != null)
            {
                row.PlayerAvatar.SetActive(entry.IsCurrentPlayer);
                ShowPilot(row.PlayerAvatar);
            }

            if (entry.IsCurrentPlayer)
                currentPlayer = entry;
        }

        if (yourRankAvatar != null)
        {
            yourRankAvatar.SetActive(true);
            ShowPilot(yourRankAvatar);
        }

        if (currentPlayer.HasValue)
        {
            if (yourRankName != null)
                yourRankName.text = currentPlayer.Value.PlayerName;
            if (yourRankScore != null)
                yourRankScore.text = currentPlayer.Value.Score.ToString("N0");
            if (yourRankNumber != null)
                yourRankNumber.text = currentPlayer.Value.Rank > 0 ? currentPlayer.Value.Rank.ToString() : "-";
        }

        // Offline chỉ có thành tích của chính người chơi: giải thích vì sao bảng trống phía dưới.
        if (!isOnline)
        {
            SetStatus(OfflineMessage);
            ShowOfflineExtras(true);
        }
        else if (scope == LeaderboardScope.Friends && entries.Length == 1 && entries[0].IsCurrentPlayer)
            SetStatus(EmptyMessage());
        else if (statusText != null)
            statusText.gameObject.SetActive(false);
    }

    private const string OfflineMessage =
        "OFFLINE MODE\nSign in to Google Play Games to compete with pilots worldwide.";

    private void HandleSignInChanged(bool signedIn)
    {
        RequestRefresh();
    }

    private string EmptyMessage()
    {
        switch (scope)
        {
            case LeaderboardScope.Friends: return "NO FRIENDS ON THE BOARD YET\nInvite friends on Google Play Games.";
            case LeaderboardScope.Weekly: return "NO SCORES THIS WEEK\nPlay a battle to take the top spot.";
            default: return "NO SCORES YET\nPlay a battle to set the first record.";
        }
    }

    private void HandleLeaderboardLoaded(LeaderboardType type, LeaderboardEntry[] entries, bool isOnline)
    {
        if (type == LeaderboardType.HighScore && scope == LeaderboardScope.Global)
            RenderEntries(entries, isOnline);
    }

    /// <summary>
    /// Màn offline trống trơn chỉ có 1 dòng chữ: thêm hình minh hoạ phía trên và nút SIGN IN
    /// phía dưới (con của statusText nên ẩn/hiện theo nó). Nút chỉ hiện khi bản build có GPGS.
    /// </summary>
    private void ShowOfflineExtras(bool show)
    {
        if (statusText == null)
            return;
        if (offlineExtras == null && statusText.transform.Find("Offline_Extras") is Transform baked)
        {
            // Bản dựng sẵn trong scene (để chỉnh bố cục): dùng luôn, chỉ gắn hành động cho nút.
            offlineExtras = baked.gameObject;
            if (baked.Find("SignIn_Button") is Transform signIn && signIn.TryGetComponent(out UnityEngine.UI.Button bakedButton))
                bakedButton.onClick.AddListener(() => LeaderboardService.Instance?.SignIn());
        }
        if (offlineExtras == null && show)
        {
            offlineExtras = new GameObject("Offline_Extras", typeof(RectTransform));
            var root = (RectTransform)offlineExtras.transform;
            root.SetParent(statusText.transform, false);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = Vector2.zero;

            var art = new GameObject("Art", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var artRect = (RectTransform)art.transform;
            artRect.SetParent(root, false);
            artRect.anchoredPosition = new Vector2(0f, 250f);
            artRect.sizeDelta = new Vector2(340f, 340f);
            var artImage = art.GetComponent<UnityEngine.UI.Image>();
            artImage.sprite = offlineArt;
            artImage.preserveAspect = true;
            artImage.raycastTarget = false;
            art.SetActive(offlineArt != null);

            var button = new GameObject("SignIn_Button", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            var buttonRect = (RectTransform)button.transform;
            buttonRect.SetParent(root, false);
            buttonRect.anchoredPosition = new Vector2(0f, -190f);
            buttonRect.sizeDelta = new Vector2(420f, 125f);
            var buttonImage = button.GetComponent<UnityEngine.UI.Image>();
            buttonImage.sprite = signInButtonSprite;
            if (signInButtonSprite == null) buttonImage.color = new Color(0.2f, 0.75f, 0.3f);
            button.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() => LeaderboardService.Instance?.SignIn());
            var label = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(buttonRect, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.sizeDelta = Vector2.zero;
            label.font = statusText.font;
            label.text = "SIGN IN";
            label.fontSize = 46f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
        }
        if (offlineExtras == null)
            return;
        offlineExtras.SetActive(show);
        LeaderboardService service = LeaderboardService.Instance;
        offlineExtras.transform.Find("SignIn_Button").gameObject.SetActive(service != null && service.IsOnlineMode);
    }

    private void SetStatus(string message)
    {
        ShowOfflineExtras(false);
        if (statusText == null)
            return;

        statusText.text = message;
        statusText.textWrappingMode = TextWrappingModes.Normal;
        statusText.enableAutoSizing = true;
        statusText.fontSizeMin = 20f;
        statusText.fontSizeMax = 34f;
        statusText.gameObject.SetActive(true);
    }
}
