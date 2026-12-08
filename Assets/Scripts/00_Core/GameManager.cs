using UnityEngine;
using UnityEngine.SceneManagement;
using GalaxyStrike.UI.Loading;
using TMPro;
using GalaxyStrike.Save;
using GalaxyStrike.Leaderboard;
using GalaxyStrike.Data;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("HUD Text")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI coinText;
    [SerializeField] private TextMeshProUGUI levelProgressText; // Tùy chọn: hiển thị ENEMIES: 5/16 trên HUD

    [Header("Game Stats & Level Progress")]
    public int score;
    public int coins;

    [Header("Last Level Reward (Victory Panel)")]
    [SerializeField] private int lastRewardCoins;
    [SerializeField] private int lastRewardGems;
    public int enemiesDefeated;
    [Tooltip("Tổng số quái cần tiêu diệt để hoàn thành màn chơi")]
    public int totalEnemiesInLevel = 16;
    [Tooltip("Tổng lượng máu của toàn bộ quái trong màn chơi")]
    public int totalStageHP = 16;
    public int currentStageHP = 16;

    /// <summary>Text Coin / Kills trên HUD — đích bay của hiệu ứng khi thắng màn.</summary>
    public TMP_Text HudCoinText => coinText;
    public TMP_Text HudKillText => levelProgressText;

    private bool isLevelWon = false;
    private bool isGameOver = false;

    /// <summary>Trận đã kết thúc (thắng hoặc thua).</summary>
    public bool IsRoundOver => isLevelWon || isGameOver;
    public int TotalEnemiesInLevel => totalEnemiesInLevel;
    public bool IsOverForBooster => IsRoundOver;

    [Header("Revive")]
    [Tooltip("Giá Coin lần hồi sinh đầu tiên trong màn")]
    [SerializeField] private int reviveBaseCost = 250;
    [Tooltip("Mỗi lần hồi sinh tiếp theo trong cùng màn cộng thêm chừng này")]
    [SerializeField] private int reviveCostStep = 250;
    [Tooltip("Số giây bất tử sau khi hồi sinh")]
    [SerializeField] private float reviveShieldSeconds = 3f;

    [Header("VFX (để trống thì dùng hiệu ứng sinh bằng code)")]
    [Tooltip("Prefab vụ nổ khi quái/Boss chết")]
    [SerializeField] private GameObject explosionPrefab;
    [Tooltip("Prefab tia lửa khi đạn trúng quái / nhặt item")]
    [SerializeField] private GameObject hitSparkPrefab;

    private int reviveCount;

    /// <summary>
    /// Singleton của bộ điều khiển game trong GameScene.
    /// Awake đảm bảo chỉ có một GameManager; nếu đã tồn tại thì object mới tự hủy.
    /// Đồng thời tự gắn HUD_Panel nếu Scene thiếu.
    /// </summary>
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        // Tự động gắn HUD_Panel nếu trong Scene chưa có
        if (FindFirstObjectByType<HUD_Panel>() == null)
        {
            gameObject.AddComponent<HUD_Panel>();
        }

        EnsureGameplayFxSystems();
    }

    /// <summary>Cấu hình VFX và tự gắn rung camera nếu Scene chưa đặt sẵn.</summary>
    private void EnsureGameplayFxSystems()
    {
        // Cho phép designer gán prefab VFX trong Inspector; để trống thì dùng hiệu ứng code.
        VfxSpawner.Configure(explosionPrefab, hitSparkPrefab);

        // CameraShake phải nằm trên camera để rung đúng.
        if (FindFirstObjectByType<CameraShake>() == null)
        {
            Camera cam = Camera.main;
            if (cam != null && cam.GetComponent<CameraShake>() == null)
                cam.gameObject.AddComponent<CameraShake>();
        }
    }

    /// <summary>
    /// Key PlayerPrefs cũ từng giữ điểm qua mọi lượt chơi (làm điểm cộng dồn vô hạn).
    /// Giờ chỉ còn dùng để xoá dữ liệu cũ.
    /// </summary>
    private const string LegacyScoreKey = "GalaxyStrike_Score";

    /// <summary>
    /// Điểm mang sang màn kế tiếp. Chỉ được gán khi người chơi bấm Next Level sau khi thắng
    /// (một "chuỗi" liên tiếp). Replay, thua, về Home hay vào trận mới đều bắt đầu từ 0.
    /// </summary>
    private static int carriedScore;

    /// <summary>Xoá điểm mang sang khi vào Play Mode (Domain Reload có thể bị tắt).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        carriedScore = 0;
    }

    /// <summary>
    /// Chạy đầu mỗi màn: bỏ dừng thời gian, lấy điểm mang sang (nếu vừa bấm Next Level),
    /// lấy số Coin thật từ SaveManager rồi cập nhật HUD.
    /// </summary>
    private void Start()
    {
        Time.timeScale = 1f;
        isLevelWon = false;
        isGameOver = false;
        reviveCount = 0;

        score = carriedScore;
        carriedScore = 0;
        if (PlayerPrefs.HasKey(LegacyScoreKey))
        {
            PlayerPrefs.DeleteKey(LegacyScoreKey);
            PlayerPrefs.Save();
        }

        coins = SaveManager.Instance.Coins;
        RunStartCoins = coins;

        UpdateUI();

        GalaxyStrike.Telemetry.GameEvents.LevelStart(AnalyticsLevel, AnalyticsChallenge);
    }

    private void Update()
    {
        // Nút Back của Android (Escape trên PC): mở/đóng bảng tạm dừng.
        if (!Input.GetKeyDown(KeyCode.Escape))
            return;

        if (PanelManager.Instance != null && PanelManager.Instance.IsSettingsOpen)
            ResumeGame();
        else
            TryAutoPause();
    }

    /// <summary>App bị đưa xuống nền (nghe điện thoại, về màn hình chính...) -> tự tạm dừng.</summary>
    private void OnApplicationPause(bool paused)
    {
        if (paused)
            TryAutoPause();
    }

    /// <summary>
    /// Mất focus trên thiết bị (kéo thanh thông báo, hộp thoại hệ thống) -> tự tạm dừng.
    /// Bỏ qua trong Editor để click sang cửa sổ khác khi test không làm game dừng.
    /// </summary>
    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && !Application.isEditor)
            TryAutoPause();
    }

    /// <summary>
    /// Mở bảng tạm dừng nếu đang chơi bình thường. Không làm gì khi trận đã kết thúc
    /// hoặc game đã dừng sẵn (Settings / Revive / Victory đang mở).
    /// </summary>
    private void TryAutoPause()
    {
        if (IsRoundOver || Time.timeScale <= 0f)
            return;

        // Không có bảng Settings thì đừng dừng game: người chơi sẽ không có nút để chạy lại.
        if (PanelManager.Instance == null || !PanelManager.Instance.HasSettingsPanel)
            return;

        OpenSettings();
    }

    // --- KHỞI TẠO MÀN CHƠI & THANH HP TỔNG ---

    /// <summary>
    /// Khởi tạo dữ liệu đầu màn: tổng HP, tổng số quái, reset quái đã hạ,
    /// đẩy thanh HP tổng lên HUD và làm mới text điểm.
    /// Tham số null/0 được kẹp tối thiểu là 1 để tránh chia cho 0.
    /// </summary>
    public void InitializeLevel(int totalHP, int totalEnemies)
    {
        totalStageHP = Mathf.Max(1, totalHP);
        currentStageHP = totalStageHP;
        totalEnemiesInLevel = Mathf.Max(1, totalEnemies);
        enemiesDefeated = 0;
        isLevelWon = false;
        isGameOver = false;

        if (HUD_Panel.Instance != null)
        {
            HUD_Panel.Instance.SetStageHP(currentStageHP, totalStageHP);
        }

        UpdateUI();
    }

    // Trừ máu khi quái bị bắn trúng

    /// <summary>
    /// Trừ HP tổng của màn khi một con quái bị bắn trúng (không âm dưới 0)
    /// và đồng bộ lại thanh HP trên HUD. Bỏ qua nếu màn đã thắng.
    /// </summary>
    public void OnEnemyDamaged(int damage)
    {
        if (isLevelWon) return;

        currentStageHP = Mathf.Max(0, currentStageHP - damage);

        if (HUD_Panel.Instance != null)
        {
            HUD_Panel.Instance.SetStageHP(currentStageHP, totalStageHP);
        }
    }

    // --- QUẢN LÝ ĐIỂM, COIN & QUÁI ---

    /// <summary>
    /// Cộng thêm điểm trong màn hiện tại rồi refresh text điểm trên HUD.
    /// </summary>
    public void AddScore(int amount)
    {
        score += amount;
        UpdateUI();
    }

    /// <summary>
    /// Cộng Coin vào biến local VÀ ghi ngay vào SaveManager (ghi bền ngay lập tức),
    /// sau đó cập nhật HUD.
    /// </summary>
    public void AddCoins(int amount)
    {
        coins += amount;

        // Cộng vào save trong bộ nhớ (chưa ghi đĩa để tránh giật khi nhặt coin liên tục).
        // Được ghi khi kết thúc màn (FlushProgress) hoặc khi app bị đưa xuống nền/thoát.
        SaveManager.Instance.AddCoins(amount, false);

        UpdateUI();
    }

    /// <summary>
    /// Đồng bộ số Coin hiển thị theo số dư thật trong SaveManager.
    /// Dùng sau khi Booster (hoặc chỗ khác) tự trừ tiền qua SaveManager.
    /// </summary>
    public void SyncCoinsFromSave()
    {
        coins = SaveManager.Instance.Coins;
        UpdateUI();
    }

    /// <summary>
    /// Gọi mỗi khi hạ được 1 quái: tăng bộ đếm màn, cộng 1 vào tổng kills tích luỹ,
    /// và cập nhật HUD.
    /// Tham số <paramref name="enemy"/> giữ lại để tương thích với chỗ gọi cũ.
    /// </summary>
    public void AddEnemyDefeated(Enemy enemy = null)
    {
        if (IsRoundOver) return;

        enemiesDefeated++;

        // Tổng số quái hạ (tích luỹ mọi màn) — dùng cho bảng xếp hạng.
        SaveManager.Instance.AddTotalKills(1);

        // Nhiệm vụ: quái hạ + Boss hạ (Boss/Mini Boss đều mang BossController).
        SaveManager.Instance.RecordTaskMetric(TaskMetric.EnemiesDestroyed);
        if (enemy != null && enemy.GetComponent<BossController>() != null)
            SaveManager.Instance.RecordTaskMetric(TaskMetric.BossesDefeated);

        UpdateUI();
    }

    /// <summary>
    /// Ghi đè tổng số quái của màn (thường do LevelManager/Spawner truyền vào)
    /// và cập nhật lại text tiến độ trên HUD.
    /// </summary>
    public void SetTotalEnemiesInLevel(int total)
    {
        totalEnemiesInLevel = total;
        UpdateUI();
    }

    /// <summary>
    /// Trả về trạng thái thắng do EnemySpawner xác nhận sau wave cuối.
    /// </summary>
    public bool IsLevelCompleted()
    {
        return isLevelWon;
    }

    // --- KẾT THÚC LEVEL VÀ HIỂN THỊ VICTORY PANEL ---

    /// <summary>
    /// Chốt thắng màn (chỉ chạy 1 lần nhờ cờ isLevelWon):
    /// set HP tổng về 0, lưu điểm, ghi mốc level đã qua, cấp thưởng,
    /// phát âm thắng rồi mở Victory Panel.
    /// </summary>
    public void OnLevelCleared()
    {
        if (IsRoundOver) return;
        isLevelWon = true;

        currentStageHP = 0;
        if (HUD_Panel.Instance != null)
        {
            HUD_Panel.Instance.SetStageHP(0, totalStageHP);
        }

        // Ghi nhận mốc level đã chinh phục (SaveManager).
        // Challenge không tính vào tiến trình chiến dịch.
        int clearedLevel = LevelManager.Instance != null ? LevelManager.Instance.CurrentLevel : 1;
        bool isChallenge = LevelManager.Instance != null && LevelManager.Instance.IsChallengeMode;
        // Phải đọc TRƯỚC ReportLevelCleared: màn này đã từng qua chưa / đã 3 sao chưa.
        bool isReplay = isChallenge || clearedLevel <= SaveManager.Instance.HighestLevel;
        bool wasMastered = !isChallenge &&
            SaveManager.Instance.GetCampaignStars(clearedLevel) >= SaveManager.MaxStageStars;
        if (!isChallenge)
        {
            SaveManager.Instance.ReportLevelCleared(clearedLevel);
        }

        // Nhiệm vụ: một trận kết thúc + một màn đã qua (Challenge cũng tính).
        // Ghi trước GrantLevelReward vì hàm đó flush save.
        SaveManager.Instance.RecordTaskMetric(TaskMetric.BattlesPlayed);
        SaveManager.Instance.RecordTaskMetric(TaskMetric.StagesCleared);

        // Cộng thưởng hoàn thành màn vào ví thật (trước đây chỉ hiển thị trên panel).
        GrantLevelReward(clearedLevel, isReplay, wasMastered);

        AudioManager.Play(SfxCue.Victory);

        Victory();
    }

    /// <summary>
    /// Cộng Coin / Gem / XP thưởng của màn vào SaveManager.
    /// <see cref="coins"/> được tăng tại đây để HUD và Victory Panel hiển thị đúng tổng.
    /// </summary>
    // Chơi lại màn đã qua (hoặc Challenge) vẫn có thưởng nhưng ít hơn lần đầu, để không
    // "cày" một màn dễ thay cho tiến trình. Gem mốc 10 màn chỉ trao ở lần qua đầu tiên.
    public const float ReplayCoinRate = 0.5f;
    public const float MasteredReplayCoinRate = 0.3f;

    /// <summary>Phần trăm thưởng coin của lần thắng gần nhất (100 = đủ, dùng cho UI).</summary>
    public int LastRewardPercent { get; private set; } = 100;

    private void GrantLevelReward(int levelNumber, bool isReplay, bool wasMastered)
    {
        LevelManager.LevelData levelData = LevelManager.Instance != null
            ? LevelManager.Instance.CurrentLevelData
            : null;

        bool goldDungeon = LevelManager.Instance != null && LevelManager.Instance.IsGoldDungeon;
        int baseCoins = goldDungeon ? GoldDungeonCatalog.Reward(levelNumber)
            : levelData != null ? Mathf.Max(0, levelData.rewardCoins) : 50;
        float coinRate = goldDungeon || !isReplay ? 1f : wasMastered ? MasteredReplayCoinRate : ReplayCoinRate;
        int rewardCoins = Mathf.RoundToInt(baseCoins * coinRate);
        int rewardGems = !isReplay && levelNumber % 10 == 0 ? 10 : 0;
        LastRewardPercent = Mathf.RoundToInt(coinRate * 100f);

        if (rewardCoins > 0)
        {
            // AddCoins đã ghi vào SaveManager -> không cộng trực tiếp lần nữa.
            AddCoins(rewardCoins);
        }

        if (rewardGems > 0)
            SaveManager.Instance.AddGems(rewardGems);

        SaveManager.Instance.AddExperience(levelNumber * 20);
        lastRewardCoins = rewardCoins;
        lastRewardGems = rewardGems;

        // Ghi thành tích tích luỹ + điểm cao, rồi gửi lên Play Games.
        SaveManager.Instance.ReportScore(score);
        SaveManager.Instance.FlushProgress();
        LeaderboardService.Instance.SubmitProgress();
    }


    /// <summary>
    /// Cập nhật text điểm / coin / tiến độ quái trên HUD.
    /// Bỏ qua field nào chưa được gán trong Inspector.
    /// </summary>
    private void UpdateUI()
    {
        if (scoreText != null) scoreText.SetText("SCORE: {0}", score);
        if (coinText != null) coinText.text = coins.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        if (levelProgressText != null) levelProgressText.text = enemiesDefeated.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    }

    // --- TRẠNG THÁI GAME & CHUYỂN GIAO DIỆN QUA PANELMANAGER ---

    /// <summary>
    /// Tạm dừng game bằng cách đặt Time.timeScale = 0 (mọi Update/animation theo deltaTime đều đứng).
    /// </summary>
    public void PauseGame()
    {
        Time.timeScale = 0f;
    }

    /// <summary>
    /// Chạy lại game sau khi pause: đóng bảng Settings qua PanelManager
    /// (PanelManager tự set timeScale = 1), nếu không có PanelManager thì tự set.
    /// </summary>
    public void ResumeGame()
    {
        if (PanelManager.Instance != null)
        {
            PanelManager.Instance.CloseSettingsPanel();
        }
        else
        {
            Time.timeScale = 1f;
        }
    }

    /// <summary>
    /// Mở bảng Settings (thường gọi từ nút bấm); PanelManager sẽ tự pause game.
    /// </summary>
    public void OpenSettings()
    {
        if (PanelManager.Instance != null)
        {
            PanelManager.Instance.OpenSettingsPanel();
        }
    }

    /// <summary>
    /// Giá Coin của lần hồi sinh kế tiếp (lũy tiến theo số lần đã hồi trong màn).
    /// </summary>
    public int NextReviveCost => ReviveBaseCost + ReviveCostStep * reviveCount;

    // Remote Config (Firebase) có thể ghi đè giá/khiên hồi sinh; chưa có giá trị từ server thì dùng Inspector.
    private int ReviveBaseCost => GalaxyStrike.Telemetry.FirebaseService.GetInt(
        GalaxyStrike.Telemetry.FirebaseService.KeyReviveBaseCost, reviveBaseCost);
    private int ReviveCostStep => GalaxyStrike.Telemetry.FirebaseService.GetInt(
        GalaxyStrike.Telemetry.FirebaseService.KeyReviveCostStep, reviveCostStep);
    private float ReviveShieldSeconds => GalaxyStrike.Telemetry.FirebaseService.GetFloat(
        GalaxyStrike.Telemetry.FirebaseService.KeyReviveShieldSeconds, reviveShieldSeconds);

    /// <summary>Số màn hiện tại (dùng cho Analytics).</summary>
    private int AnalyticsLevel => LevelManager.Instance != null ? LevelManager.Instance.CurrentLevel : LevelManager.SavedLevel;
    private bool AnalyticsChallenge => LevelManager.Instance != null && LevelManager.Instance.IsChallengeMode;

    /// <summary>
    /// Còn lượt hồi sinh miễn phí / không? Hiện cho phép tối đa 1 lần mỗi màn
    /// (khớp thiết kế level: "Hồi sinh tại chỗ khi Game Over, tối đa 1 lần/màn").
    /// </summary>
    public bool CanRevive => reviveCount < 1 && !isLevelWon;

    /// <summary>Đã phải hồi sinh trong màn này chưa (dùng cho đánh giá sao ở Victory).</summary>
    public bool UsedRevive => reviveCount > 0;

    /// <summary>Số sao (1–3) của lượt thắng gần nhất, tính trong <see cref="Victory"/>.</summary>
    public int LastStageStars { get; private set; }
    public int LastRewardGems => lastRewardGems;
    /// <summary>Số Coin trong ví lúc vào màn; bảng Defeat lấy chênh lệch làm Coin kiếm được.</summary>
    public int RunStartCoins { get; private set; }

    /// <summary>Lượt thắng gần nhất có lập kỷ lục sao mới cho màn chiến dịch không.</summary>
    public bool LastStageStarsIsRecord { get; private set; }

    /// <summary>
    /// Người chơi vừa cạn máu. Nếu còn lượt hồi sinh thì mời hồi sinh,
    /// ngược lại chạy luồng Game Over như cũ.
    /// </summary>
    public void OnPlayerDefeated()
    {
        if (isLevelWon || isGameOver) return;

        if (CanRevive && OpenReviveOffer())
            return;

        GameOver();
    }

    /// <summary>
    /// Mở panel hồi sinh. Trả về false nếu không dựng được panel -> caller hiện Game Over.
    /// </summary>
    private bool OpenReviveOffer()
    {
        if (PanelManager.Instance != null && PanelManager.Instance.TryShowReviveOffer(NextReviveCost, ReviveShieldSeconds))
        {
            Time.timeScale = 0f;
            return true;
        }

        RevivePanelUI panel = RevivePanelUI.EnsureExists();
        if (panel == null)
            return false;

        if (PanelManager.Instance != null)
            PanelManager.Instance.HideHudForModal();

        // Hiện panel TRƯỚC rồi mới dừng thời gian: nếu panel không hiển thị được
        // thì tránh để game kẹt paused mà người chơi không bấm được gì.
        panel.ShowRevive(NextReviveCost, ReviveShieldSeconds);
        Time.timeScale = 0f;
        return true;
    }

    /// <summary>
    /// Người chơi chọn hồi sinh bằng Coin. Trừ tiền nếu đủ, hồi đầy máu + bất tử tạm thời
    /// rồi tiếp tục ván. Trả về true nếu hồi sinh thành công.
    /// </summary>
    public bool TryReviveWithCoins()
    {
        if (!CanRevive) return false;

        // Chỉ hồi sinh khi tàu thực sự đang gục; tránh trừ tiền oan nếu gọi sai lúc.
        PlayerController player = PlayerController.Instance;
        if (player == null || !player.IsDowned)
            return false;

        int cost = NextReviveCost;
        if (!SaveManager.Instance.TrySpendCurrency(CurrencyType.Gold, cost))
            return false;

        // HUD coin hiển thị tổng ví thật sau khi trừ.
        SyncCoinsFromSave();

        bool revived = ApplyRevive();
        if (revived)
            GalaxyStrike.Telemetry.GameEvents.Revive(AnalyticsLevel, "coins", cost);
        return revived;
    }

    /// <summary>
    /// Người chơi chọn hồi sinh bằng Rewarded Ad (miễn phí Coin).
    ///
    /// Trả về true nếu quảng cáo bắt đầu hiện. Chỉ hồi sinh khi LevelPlay báo đã xem đủ để nhận thưởng;
    /// <paramref name="onFinished"/> nhận true khi đã hồi sinh, false khi đóng sớm / lỗi.
    /// </summary>
    public bool TryReviveWithAd(System.Action<bool> onFinished)
    {
        if (!CanRevive) return false;

        PlayerController player = PlayerController.Instance;
        if (player == null || !player.IsDowned)
            return false;

        GalaxyStrike.Ads.AdsService ads = GalaxyStrike.Ads.AdsService.Instance;
        if (ads == null)
            return false;

        return ads.ShowRewarded(rewarded =>
        {
            // Scene có thể đã đổi trong lúc xem quảng cáo.
            if (this == null)
                return;

            PlayerController downed = PlayerController.Instance;
            bool revived = rewarded && CanRevive && downed != null && downed.IsDowned && ApplyRevive();
            if (revived)
                GalaxyStrike.Telemetry.GameEvents.Revive(AnalyticsLevel, "ad", 0);
            onFinished?.Invoke(revived);
        });
    }

    /// <summary>
    /// Thực sự hồi sinh tàu và đóng panel, trả lại quyền điều khiển.
    /// </summary>
    private bool ApplyRevive()
    {
        PlayerController player = PlayerController.Instance;
        if (player == null || !player.Revive(ReviveShieldSeconds))
            return false;

        reviveCount++;

        if (PanelManager.Instance != null)
            PanelManager.Instance.ShowHUDOnly();

        Time.timeScale = 1f;
        return true;
    }

    /// <summary>
    /// Người chơi chọn bỏ qua hồi sinh: đóng panel rồi đi thẳng tới Game Over.
    /// Việc mở Game Over Panel do <see cref="GameOver"/> tự lo (tránh gọi 2 lần).
    /// </summary>
    public void DeclineRevive()
    {
        if (RevivePanelUI.Instance != null)
            RevivePanelUI.Instance.gameObject.SetActive(false);

        GameOver();
    }

    /// <summary>
    /// Xử lý khi người chơi thua: cộng XP theo số quái đã hạ, lưu điểm,
    /// gửi thành tích lên Leaderboard rồi mở màn hình Game Over.
    /// Chỉ chạy đúng MỘT lần nhờ cờ <see cref="isGameOver"/>.
    /// </summary>
    public void GameOver()
    {
        if (isLevelWon || isGameOver) return;
        isGameOver = true;

        if (PanelManager.Instance != null)
            PanelManager.Instance.ShowGameOverPanel();

        // Nếu đang chờ hồi sinh mà người chơi bỏ qua, tàu vẫn còn trong Scene
        // nhưng đã ở trạng thái gục — dọn nó luôn cho nhất quán với luồng cũ.
        if (PlayerController.Instance != null && PlayerController.Instance.IsDowned)
            Destroy(PlayerController.Instance.gameObject);

        // Coin/XP kiếm được trong màn vẫn thuộc về người chơi.
        // Coin đã được cộng vào save ngay khi nhặt (FlushProgress bên dưới ghi đĩa), nhưng XP chỉ cộng khi thắng màn,
        // nên ở đây cấp XP theo số quái đã hạ để không mất công sức.
        if (enemiesDefeated > 0)
            SaveManager.Instance.AddExperience(enemiesDefeated * 2);

        // Gold Dungeon: thua vẫn nhận Coin theo phần quái đã hạ.
        if (LevelManager.Instance != null && LevelManager.Instance.IsGoldDungeon)
        {
            int loot = GoldDungeonCatalog.PartialReward(LevelManager.Instance.CurrentLevel, enemiesDefeated, totalEnemiesInLevel);
            if (loot > 0)
            {
                AddCoins(loot);
                GalaxyStrike.UI.Toast.Show($"GOLD DUNGEON  +{loot:N0} COINS", GalaxyStrike.UI.ToastKind.Success, 3f);
            }
        }

        // Nhiệm vụ "chơi N trận": thua cũng là một trận đã chơi.
        SaveManager.Instance.RecordTaskMetric(TaskMetric.BattlesPlayed);

        AudioManager.Play(SfxCue.Defeat);

        // Thua vẫn ghi thành tích: quái đã hạ + điểm cao (nếu phá kỷ lục).
        SaveManager.Instance.ReportScore(score);
        SaveManager.Instance.FlushProgress();
        LeaderboardService.Instance?.SubmitProgress();

        GalaxyStrike.Telemetry.GameEvents.LevelEnd(AnalyticsLevel, AnalyticsChallenge, false, score, enemiesDefeated, UsedRevive);
    }

    /// <summary>
    /// Hiển thị Victory Panel. PanelManager lo việc bật panel/dừng game,
    /// còn VictoryPanelUI được truyền số level, điểm và phần thưởng của màn vừa qua.
    /// </summary>
    public void Victory()
    {
        isLevelWon = true;
        GalaxyStrike.Telemetry.GameEvents.LevelEnd(AnalyticsLevel, AnalyticsChallenge, true, score, enemiesDefeated, UsedRevive);

        if (PanelManager.Instance != null)
        {
            PanelManager.Instance.ShowVictoryPanel();
        }

        int levelNum = (LevelManager.Instance != null)
            ? LevelManager.Instance.CurrentLevel
            : LevelManager.SavedLevel;

        // Đánh giá sao theo giáp còn lại; màn chiến dịch thì lưu kỷ lục để hiện trên bản đồ.
        PlayerController player = PlayerController.Instance;
        LastStageStars = player != null ? VictoryStars.Rate(player.CurrentHealth, player.MaxHealth, UsedRevive) : 1;
        LastStageStarsIsRecord = false;
        bool isChallenge = LevelManager.Instance != null && LevelManager.Instance.IsChallengeMode;
        if (!isChallenge && SaveManager.Instance != null)
            LastStageStarsIsRecord = SaveManager.Instance.RecordCampaignStars(levelNum, LastStageStars);

        if (!isChallenge && SaveManager.Instance != null && Random.value < GearCatalog.VictoryDropChance)
        {
            GearCatalog.Roll(GearCatalog.VictoryWeights, Random.value, out GearCatalog.Slot slot, out GearCatalog.Rarity rarity);
            SaveManager.Instance.AddGear(slot, rarity);
            GalaxyStrike.UI.Toast.Show("NEW GEAR: " + GearCatalog.ItemName(slot, rarity), GalaxyStrike.UI.ToastKind.Success, 3f);
        }

        if (VictoryPanelUI.Instance != null)
        {
            // Truyền PHẦN THƯỞNG của màn, không phải tổng Coin đang có.
            // lastRewardCoins đã được GrantLevelReward() tính trước đó.
            VictoryPanelUI.Instance.ShowVictory(levelNum, score, lastRewardCoins, enemiesDefeated);
        }
        else
        {
            Time.timeScale = 0f;
        }
    }

    // --- CHUYỂN SCENE & TIẾN TRÌNH LEVEL ---

    /// <summary>
    /// Sang màn kế tiếp: trừ năng lượng, mang điểm sang màn sau, xóa cấp đạn
    /// (mỗi màn bắt đầu lại từ 1 tia), tăng CurrentLevel rồi load lại GameScene.
    /// Nếu đã hết chiến dịch hoặc đang ở chế độ Challenge thì quay về HomeScene.
    /// Không đủ năng lượng thì về Home và mở Shop (giống luồng vào trận ở Home).
    /// </summary>
    public void NextLevel()
    {
        Time.timeScale = 1f;

        // Cấp đạn KHÔNG lưu sang màn mới: mỗi màn luôn bắt đầu với 1 tia.
        PlayerPrefs.DeleteKey("GalaxyStrike_BulletLevel");
        PlayerPrefs.Save();

        LevelManager levels = LevelManager.Instance;
        if (levels.IsChallengeMode || levels.CurrentLevel >= levels.MaxLevels)
        {
            LoadingSceneController.LoadScene("HomeScene");
            return;
        }

        if (!TryPayForNextRun())
        {
            ReturnHomeForEnergy();
            return;
        }

        // Thắng rồi đi tiếp -> giữ chuỗi điểm.
        carriedScore = score;
        levels.AdvanceToNextLevel();
        LoadingSceneController.LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>
    /// Chơi lại đúng màn hiện tại với điểm bắt đầu từ 0. Chiến dịch tốn năng lượng
    /// như khi vào trận từ Home; không đủ năng lượng thì về Home và mở Shop.
    /// </summary>
    public void Replay()
    {
        Time.timeScale = 1f;

        if (!TryPayForNextRun())
        {
            ReturnHomeForEnergy();
            return;
        }

        LoadingSceneController.LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>Thoát về màn hình chính (HomeScene). Điểm của lượt này không mang theo.</summary>
    public void LoadMainMenu()
    {
        Time.timeScale = 1f;
        // Bỏ trận giữa chừng: vẫn lưu số quái đã hạ / tiến độ nhiệm vụ đã ghi trong trận.
        SaveManager.Instance.FlushProgress();
        LoadingSceneController.LoadScene("HomeScene");
    }

    /// <summary>
    /// Trừ năng lượng cho lượt chơi tiếp theo (Chiến dịch và Challenge, khớp luồng ở HomeScene).
    /// </summary>
    private static bool TryPayForNextRun()
    {
        // Challenge cũng tốn năng lượng như Chiến dịch (trước đây miễn phí -> cày vô hạn).
        // Gold Dungeon chơi lại phải tốn vé, không thì Replay cày Coin vô hạn bằng năng lượng.
        return IsGoldDungeonRun
            ? SaveManager.Instance.TryUseGoldDungeonTicket()
            : SaveManager.Instance.TryConsumeEnergy();
    }

    private static bool IsGoldDungeonRun => LevelManager.Instance != null && LevelManager.Instance.IsGoldDungeon;

    private static void ReturnHomeForEnergy()
    {
        if (IsGoldDungeonRun)
        {
            GalaxyStrike.UI.Home.HomeSceneManager.RequestToastOnLoad(
                "No Gold Dungeon tickets left today.", GalaxyStrike.UI.ToastKind.Warning);
            LoadingSceneController.LoadScene("HomeScene");
            return;
        }

        Debug.LogWarning("[GameManager] Không đủ năng lượng để chơi tiếp -> về Home, mở Shop.");
        GalaxyStrike.UI.Home.HomeSceneManager.RequestTabOnLoad("Shop");
        GalaxyStrike.UI.Home.HomeSceneManager.RequestToastOnLoad(
            "Not enough energy to keep playing.\nWait for it to refill or get more in the Store.",
            GalaxyStrike.UI.ToastKind.Warning);
        LoadingSceneController.LoadScene("HomeScene");
    }
}
